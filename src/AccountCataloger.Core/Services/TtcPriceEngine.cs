using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using AccountCataloger.Core.Models;
using AccountCataloger.Core.Parsing;

namespace AccountCataloger.Core.Services
{
    public sealed class TtcPriceEngine
    {
        private static readonly Regex EsoSuffixRegex = new Regex(@"\^[a-zA-Z]+", RegexOptions.Compiled);
        private static readonly Regex EsoColorRegex = new Regex(@"\|c[0-9a-fA-F]{6}|\|r", RegexOptions.Compiled);

        private readonly Dictionary<string, Dictionary<int, long>> _nameToSpecTtcIds;
        private readonly Dictionary<long, LuaValue> _priceData = new Dictionary<long, LuaValue>();

        public bool IsLoaded { get; private set; }
        public long TimeStamp { get; private set; }
        public int IndexedItemCount => _priceData.Count;
        public string SourceDirectory { get; private set; } = string.Empty;

        static TtcPriceEngine()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;
        }

        private TtcPriceEngine()
        {
            _nameToSpecTtcIds = new Dictionary<string, Dictionary<int, long>>(StringComparer.OrdinalIgnoreCase);
        }

        private TtcPriceEngine(Dictionary<string, Dictionary<int, long>> sharedLookup)
        {
            _nameToSpecTtcIds = sharedLookup;
        }

        public static TtcPriceEngine Empty => new TtcPriceEngine();

        public static string NormalizeLookupName(string? name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return string.Empty;

            string s = EsoColorRegex.Replace(name!, string.Empty);
            s = EsoSuffixRegex.Replace(s, string.Empty);
            return s.Trim();
        }

        public static TtcPriceEngine LoadFromLuaStrings(string? itemLookupLua, string? priceTableLua)
        {
            var lookupMap = ParseLookupTable(itemLookupLua);
            return BuildFromSharedLookup(lookupMap, priceTableLua);
        }

        private static Dictionary<string, Dictionary<int, long>> ParseLookupTable(string? itemLookupLua)
        {
            var result = new Dictionary<string, Dictionary<int, long>>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(itemLookupLua))
                return result;

            LuaValue lookupRoot = LuaTableParser.ParseTableAssignment(itemLookupLua!, "self.ItemLookUpTable=");
            foreach (var kv in lookupRoot.AsMap())
            {
                var specMap = new Dictionary<int, long>();
                if (kv.Value.IsMap)
                {
                    foreach (var idKv in kv.Value.AsMap())
                    {
                        long ttcId = idKv.Value.AsLong();
                        if (ttcId > 0 && int.TryParse(idKv.Key, NumberStyles.Integer, CultureInfo.InvariantCulture, out int specKey))
                            specMap[specKey] = ttcId;
                        else if (ttcId > 0)
                            specMap[0] = ttcId;
                    }
                }
                else if (kv.Value.IsNumber && kv.Value.AsLong() > 0)
                {
                    specMap[0] = kv.Value.AsLong();
                }

                string norm = NormalizeLookupName(kv.Key);
                if (specMap.Count > 0 && norm.Length > 0)
                    result[norm] = specMap;
            }

            return result;
        }

        private static TtcPriceEngine BuildFromSharedLookup(Dictionary<string, Dictionary<int, long>> lookupMap, string? priceTableLua)
        {
            var engine = new TtcPriceEngine(lookupMap);
            if (!string.IsNullOrWhiteSpace(priceTableLua))
            {
                LuaValue priceRoot = LuaTableParser.ParseTableAssignment(priceTableLua!, "self.PriceTable=");
                engine.TimeStamp = priceRoot.GetLong("TimeStamp");
                LuaValue dataNode = priceRoot.Get("Data");
                if (dataNode.IsMap)
                {
                    foreach (var kv in dataNode.AsMap())
                    {
                        if (long.TryParse(kv.Key, NumberStyles.Integer, CultureInfo.InvariantCulture, out long id) && id > 0)
                            engine._priceData[id] = kv.Value;
                    }
                }
                else if (dataNode.IsList)
                {
                    var list = dataNode.AsList();
                    for (int i = 0; i < list.Count; i++)
                        engine._priceData[i + 1] = list[i];
                }
            }

            engine.IsLoaded = engine._priceData.Count > 0 && engine._nameToSpecTtcIds.Count > 0;
            return engine;
        }

        public static TtcPriceEngine LoadFromDirectory(string? directory, string server = "NA")
        {
            if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
                return Empty;

            string lookupPath = Path.Combine(directory!, "ItemLookUpTable_EN.lua");
            if (!File.Exists(lookupPath))
                return Empty;

            bool isEu = IsEuServer(server);
            string primaryPricePath = Path.Combine(directory!, isEu ? "PriceTableEU.lua" : "PriceTableNA.lua");
            string fallbackPricePath = Path.Combine(directory!, isEu ? "PriceTableNA.lua" : "PriceTableEU.lua");
            string? pricePath = File.Exists(primaryPricePath) ? primaryPricePath :
                                File.Exists(fallbackPricePath) ? fallbackPricePath : null;

            if (pricePath == null)
                return Empty;

            string lookupLua = SavedVarsLoader.ReadFileShared(lookupPath);
            string priceLua = SavedVarsLoader.ReadFileShared(pricePath);
            var engine = LoadFromLuaStrings(lookupLua, priceLua);
            engine.SourceDirectory = directory!;
            return engine;
        }

        public static Dictionary<string, TtcPriceEngine> LoadMultiServerFromDirectory(string? directory, IEnumerable<string> servers)
        {
            var dict = new Dictionary<string, TtcPriceEngine>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
                return dict;

            string lookupPath = Path.Combine(directory!, "ItemLookUpTable_EN.lua");
            if (!File.Exists(lookupPath))
                return dict;

            var lookupMap = ParseLookupTable(SavedVarsLoader.ReadFileShared(lookupPath));
            TtcPriceEngine? naEngine = null;
            TtcPriceEngine? euEngine = null;

            var uniqueServers = servers.Where(s => !string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (uniqueServers.Count == 0)
                uniqueServers.Add("Default");

            foreach (string srv in uniqueServers)
            {
                bool isEu = IsEuServer(srv);
                TtcPriceEngine? selected = isEu ? euEngine : naEngine;
                if (selected == null)
                {
                    string primary = Path.Combine(directory!, isEu ? "PriceTableEU.lua" : "PriceTableNA.lua");
                    string fallback = Path.Combine(directory!, isEu ? "PriceTableNA.lua" : "PriceTableEU.lua");
                    string? path = File.Exists(primary) ? primary : File.Exists(fallback) ? fallback : null;
                    if (path != null)
                    {
                        selected = BuildFromSharedLookup(lookupMap, SavedVarsLoader.ReadFileShared(path));
                        selected.SourceDirectory = directory!;
                    }
                    else
                    {
                        selected = Empty;
                    }

                    if (isEu) euEngine = selected;
                    else naEngine = selected;
                }
                dict[srv] = selected;
            }

            return dict;
        }

        public static bool IsEuServer(string? server) =>
            !string.IsNullOrEmpty(server) && server!.IndexOf("EU", StringComparison.OrdinalIgnoreCase) >= 0;

        public static string SelectSyncDownloadUrl(string? server, bool hasCachedLookupTable)
        {
            string baseHost = IsEuServer(server) ? "https://eu.tamrieltradecentre.com" : "https://us.tamrieltradecentre.com";
            return hasCachedLookupTable
                ? baseHost + "/Download/PriceTableOnly"
                : baseHost + "/Download/PriceTable";
        }

        public static async Task DownloadRegionAsync(
            string targetDirectory,
            string server = "NA",
            bool forceFull = false,
            CancellationToken cancellationToken = default)
        {
            Directory.CreateDirectory(targetDirectory);
            string lookupPath = Path.Combine(targetDirectory, "ItemLookUpTable_EN.lua");
            bool hasLookup = !forceFull && File.Exists(lookupPath) && new FileInfo(lookupPath).Length > 1024;
            string url = SelectSyncDownloadUrl(server, hasLookup);

            string tempZip = Path.Combine(targetDirectory, "ttc_download_" + Guid.NewGuid().ToString("N") + ".zip");
            try
            {
                using (var http = new HttpClient { Timeout = TimeSpan.FromMinutes(3) })
                {
                    http.DefaultRequestHeaders.UserAgent.ParseAdd("ElderAlmanac/2.1 (+https://github.com/karmapocalypse/AccountCataloger)");
                    using (var resp = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false))
                    {
                        resp.EnsureSuccessStatusCode();
                        using (var fs = new FileStream(tempZip, FileMode.Create, FileAccess.Write, FileShare.None))
                        {
                            await resp.Content.CopyToAsync(fs).ConfigureAwait(false);
                        }
                    }
                }

                string fullTargetRoot = Path.GetFullPath(targetDirectory);
                if (!fullTargetRoot.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal))
                    fullTargetRoot += Path.DirectorySeparatorChar;

                using (var archive = ZipFile.OpenRead(tempZip))
                {
                    foreach (var entry in archive.Entries)
                    {
                        if (string.IsNullOrEmpty(entry.Name))
                            continue;
                        if (!entry.Name.EndsWith(".lua", StringComparison.OrdinalIgnoreCase))
                            continue;

                        string destPath = Path.GetFullPath(Path.Combine(targetDirectory, entry.Name));
                        if (!destPath.StartsWith(fullTargetRoot, StringComparison.OrdinalIgnoreCase))
                            throw new InvalidDataException($"Blocked unsafe archive entry '{entry.FullName}'.");

                        entry.ExtractToFile(destPath, overwrite: true);
                    }
                }
            }
            finally
            {
                if (File.Exists(tempZip))
                {
                    try { File.Delete(tempZip); } catch { }
                }
            }
        }

        public static async Task<TtcPriceEngine> DownloadAndLoadAsync(
            string targetDirectory,
            string server = "NA",
            bool forceFull = false,
            CancellationToken cancellationToken = default)
        {
            await DownloadRegionAsync(targetDirectory, server, forceFull, cancellationToken).ConfigureAwait(false);
            return LoadFromDirectory(targetDirectory, server);
        }

        public TtcPriceResult? Lookup(long itemId, string? itemName, int esoQuality, int specializedItemType = 0)
        {
            if (!IsLoaded)
                return null;

            long resolvedId = 0;
            LuaValue qualityMap = LuaValue.Nil;

            string cleanName = NormalizeLookupName(itemName);
            if (!string.IsNullOrEmpty(cleanName) &&
                _nameToSpecTtcIds.TryGetValue(cleanName, out var specMap))
            {
                if (specMap.TryGetValue(specializedItemType, out long exactTtcId) &&
                    _priceData.TryGetValue(exactTtcId, out var exactData))
                {
                    resolvedId = exactTtcId;
                    qualityMap = exactData;
                }
                else
                {
                    foreach (long candId in specMap.Values)
                    {
                        if (_priceData.TryGetValue(candId, out var found))
                        {
                            resolvedId = candId;
                            qualityMap = found;
                            break;
                        }
                    }
                }
            }

            if (qualityMap.IsNil || (!qualityMap.IsMap && !qualityMap.IsList))
                return null;

            int preferredTtcQuality = Math.Max(0, esoQuality - 1);
            string preferredQKey = preferredTtcQuality.ToString(CultureInfo.InvariantCulture);

            LuaValue? bestLeaf = null;
            double bestScore = double.NegativeInfinity;
            int bestMatchedQ = preferredTtcQuality;

            if (qualityMap.IsList)
            {
                var qList = qualityMap.AsList();
                for (int i = 0; i < qList.Count; i++)
                {
                    int qVal = i + 1;
                    double bonus = qVal == preferredTtcQuality ? 1000.0 : -Math.Abs(qVal - preferredTtcQuality) * 50.0;
                    FindBestLeaf(qList[i], qVal, bonus, ref bestLeaf, ref bestScore, ref bestMatchedQ);
                }
            }
            else
            {
                var qEntries = qualityMap.AsMap();
                if (qEntries.TryGetValue(preferredQKey, out var exactQNode) && (exactQNode.IsMap || exactQNode.IsList))
                {
                    FindBestLeaf(exactQNode, preferredTtcQuality, 1000.0, ref bestLeaf, ref bestScore, ref bestMatchedQ);
                }

                if (bestLeaf == null)
                {
                    foreach (var qKv in qEntries)
                    {
                        if (!qKv.Value.IsMap && !qKv.Value.IsList) continue;
                        int qVal = int.TryParse(qKv.Key, NumberStyles.Integer, CultureInfo.InvariantCulture, out int qParsed) ? qParsed : 0;
                        double bonus = qVal == preferredTtcQuality ? 1000.0 : -Math.Abs(qVal - preferredTtcQuality) * 50.0;
                        FindBestLeaf(qKv.Value, qVal, bonus, ref bestLeaf, ref bestScore, ref bestMatchedQ);
                    }
                }
            }

            if (bestLeaf == null)
                return null;

            double avg = bestLeaf.GetDouble("A");
            double sug = bestLeaf.GetDouble("S");
            double salesAvg = bestLeaf.GetDouble("SA");
            double minP = bestLeaf.GetDouble("N");
            double maxP = bestLeaf.GetDouble("X");
            int ec = bestLeaf.GetInt("EC");
            int se = bestLeaf.GetInt("SE");

            double unitPrice;
            if (salesAvg > 0 && se >= 1) unitPrice = salesAvg;
            else if (avg > 0) unitPrice = avg;
            else if (salesAvg > 0) unitPrice = salesAvg;
            else if (sug > 0) unitPrice = sug;
            else return null;

            double? trendPct = null;
            if (avg > 0 && salesAvg > 0)
                trendPct = Math.Round(((salesAvg - avg) / avg) * 100.0, 1);

            return new TtcPriceResult
            {
                ItemId = resolvedId,
                MatchedQuality = bestMatchedQ,
                AvgPrice = Math.Round(avg, 2),
                SuggestedPrice = Math.Round(sug, 2),
                SalesAvg = Math.Round(salesAvg, 2),
                UnitPrice = Math.Round(unitPrice, 2),
                MinPrice = Math.Round(minP, 2),
                MaxPrice = Math.Round(maxP, 2),
                TrendPct = trendPct,
                ListingsCount = ec,
                SalesEntries = se,
            };
        }

        private static void FindBestLeaf(
            LuaValue node,
            int qualityVal,
            double scoreBonus,
            ref LuaValue? bestLeaf,
            ref double bestScore,
            ref int bestMatchedQ)
        {
            if (node.IsList)
            {
                var list = node.AsList();
                for (int i = 0; i < list.Count; i++)
                {
                    string key = (i + 1).ToString(CultureInfo.InvariantCulture);
                    double keyBonus = key == "1" ? 100.0 : 0.0;
                    FindBestLeaf(list[i], qualityVal, scoreBonus + keyBonus, ref bestLeaf, ref bestScore, ref bestMatchedQ);
                }
                return;
            }

            if (!node.IsMap)
                return;

            var map = node.AsMap();
            if (IsLeafNode(map))
            {
                double ec = node.GetDouble("EC");
                double se = node.GetDouble("SE");
                double score = scoreBonus + se * 10.0 + ec;
                if (score > bestScore)
                {
                    bestScore = score;
                    bestLeaf = node;
                    bestMatchedQ = qualityVal;
                }
                return;
            }

            foreach (var kv in map)
            {
                if (!kv.Value.IsMap && !kv.Value.IsList) continue;
                double keyBonus = 0;
                if (kv.Key == "210") keyBonus = 150.0;
                else if (kv.Key == "1") keyBonus = 100.0;
                else if (kv.Key == "-1" || kv.Key == "") keyBonus = 10.0;

                FindBestLeaf(kv.Value, qualityVal, scoreBonus + keyBonus, ref bestLeaf, ref bestScore, ref bestMatchedQ);
            }
        }

        private static bool IsLeafNode(IReadOnlyDictionary<string, LuaValue> map) =>
            map.ContainsKey("A") || map.ContainsKey("S") || map.ContainsKey("SA");
    }
}
