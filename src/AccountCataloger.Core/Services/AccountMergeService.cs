using System;
using System.Collections.Generic;
using System.Linq;
using AccountCataloger.Core.Models;
using AccountCataloger.Core.Parsing;

namespace AccountCataloger.Core.Services
{
    public enum MergeProtectionReason
    {
        StaleOverwriteBlocked,
        RestoredMissingFromFile,
        MergedNewerSubEntries,
    }

    public sealed class AccountProtectionNotice
    {
        public string Server { get; set; } = string.Empty;
        public string Account { get; set; } = string.Empty;
        public long IncomingTimestamp { get; set; }
        public long KeptTimestamp { get; set; }
        public MergeProtectionReason Reason { get; set; }
        public int RescuedSubEntriesCount { get; set; }
    }

    public sealed class AccountMergeResult
    {
        public IReadOnlyList<AccountCatalogEntry> MergedEntries { get; set; } = Array.Empty<AccountCatalogEntry>();
        public IReadOnlyList<AccountCatalogEntry> UpdatedSnapshots { get; set; } = Array.Empty<AccountCatalogEntry>();
        public IReadOnlyList<AccountProtectionNotice> ProtectedAccounts { get; set; } = Array.Empty<AccountProtectionNotice>();
        public bool HasProtections => ProtectedAccounts.Count > 0;

        public string BuildSummaryNotice()
        {
            if (ProtectedAccounts.Count == 0)
                return string.Empty;

            var parts = ProtectedAccounts.Select(p =>
            {
                string serverTag = string.IsNullOrWhiteSpace(p.Server) || p.Server == "Default"
                    ? ""
                    : $" ({p.Server})";
                return p.Reason switch
                {
                    MergeProtectionReason.StaleOverwriteBlocked => $"{p.Account}{serverTag} kept newer scan",
                    MergeProtectionReason.RestoredMissingFromFile => $"{p.Account}{serverTag} restored from cache",
                    MergeProtectionReason.MergedNewerSubEntries => $"{p.Account}{serverTag} rescued {p.RescuedSubEntriesCount} newer sub-entries",
                    _ => $"{p.Account}{serverTag} protected",
                };
            });

            return "Merge Safety: " + string.Join("; ", parts) + ".";
        }
    }

    /// <summary>
    /// Timestamp-aware multi-account merge engine preventing an ESO client with an older
    /// in-memory SavedVariables snapshot from regressing newer scans of another account.
    /// </summary>
    public static class AccountMergeService
    {
        public static long GetEffectiveAccountTimestamp(LuaValue data)
        {
            if (!data.IsMap) return 0;

            long best = data.GetLong("lastUpdated");

            foreach (var chKv in data.Get("characters").AsMap())
            {
                if (!chKv.Value.IsMap) continue;
                long charTs = chKv.Value.GetLong("lastSeen");
                if (charTs > best) best = charTs;
            }

            foreach (string subKey in new[] { "houseChests", "guildBanks", "guildRosterInfo", "placedFurnishings", "houseLimits", "mailbox" })
            {
                foreach (var subKv in data.Get(subKey).AsMap())
                {
                    if (!subKv.Value.IsMap) continue;
                    long subTs = subKv.Value.GetLong("lastUpdated");
                    if (subTs > best) best = subTs;
                }
            }

            foreach (var glKv in data.Get("tradingListings").AsMap())
            {
                if (!glKv.Value.IsMap) continue;
                long scanTs = glKv.Value.GetLong("scannedAt");
                if (scanTs > best) best = scanTs;
            }

            long seasonTomeTs = data.Get("seasonTomes").GetLong("scannedAt");
            if (seasonTomeTs > best) best = seasonTomeTs;

            long scribingTs = data.Get("scribing").GetLong("scannedAt");
            if (scribingTs > best) best = scribingTs;

            long activitiesTs = data.Get("activities").GetLong("scannedAt");
            if (activitiesTs > best) best = activitiesTs;

            return best;
        }

        public static AccountMergeResult Merge(
            IReadOnlyList<AccountCatalogEntry>? incomingEntries,
            IReadOnlyList<AccountCatalogEntry>? cachedEntries)
        {
            var mergedMap = new Dictionary<string, AccountCatalogEntry>(StringComparer.OrdinalIgnoreCase);
            var incomingMap = CollapseSameKey(incomingEntries);
            var cachedMap = CollapseSameKey(cachedEntries);
            var toSave = new Dictionary<string, AccountCatalogEntry>(StringComparer.OrdinalIgnoreCase);
            var notices = new List<AccountProtectionNotice>();

            foreach (var key in incomingMap.Keys.Union(cachedMap.Keys, StringComparer.OrdinalIgnoreCase))
            {
                bool hasIn = incomingMap.TryGetValue(key, out var inEntry);
                bool hasCache = cachedMap.TryGetValue(key, out var cacheEntry);

                if (hasIn && !hasCache)
                {
                    mergedMap[key] = inEntry!;
                    toSave[key] = inEntry!;
                    continue;
                }

                if (!hasIn && hasCache)
                {
                    mergedMap[key] = cacheEntry!;
                    long keptTs = GetEffectiveAccountTimestamp(cacheEntry!.Data);
                    notices.Add(new AccountProtectionNotice
                    {
                        Server = cacheEntry.Server,
                        Account = cacheEntry.Account,
                        IncomingTimestamp = 0,
                        KeptTimestamp = keptTs,
                        Reason = MergeProtectionReason.RestoredMissingFromFile,
                    });
                    continue;
                }

                long inTs = GetEffectiveAccountTimestamp(inEntry!.Data);
                long cacheTs = GetEffectiveAccountTimestamp(cacheEntry!.Data);

                // Newer or equal valid scan from disk wins; rescue any individually newer sub-maps from cache
                if (inTs > 0 && inTs >= cacheTs)
                {
                    LuaValue mergedData = MergeNewerSubMaps(inEntry.Data, cacheEntry.Data, out int rescued);
                    var winner = new AccountCatalogEntry
                    {
                        Server = inEntry.Server,
                        Account = inEntry.Account,
                        Data = mergedData,
                    };
                    mergedMap[key] = winner;
                    toSave[key] = winner;

                    if (rescued > 0)
                    {
                        notices.Add(new AccountProtectionNotice
                        {
                            Server = winner.Server,
                            Account = winner.Account,
                            IncomingTimestamp = inTs,
                            KeptTimestamp = cacheTs,
                            Reason = MergeProtectionReason.MergedNewerSubEntries,
                            RescuedSubEntriesCount = rescued,
                        });
                    }
                }
                else if (cacheTs > inTs)
                {
                    // Stale overwrite on disk — keep cached account, but still accept any strictly newer sub-entry from disk
                    LuaValue mergedData = MergeNewerSubMaps(cacheEntry.Data, inEntry.Data, out int rescuedFromDisk);
                    var winner = new AccountCatalogEntry
                    {
                        Server = cacheEntry.Server,
                        Account = cacheEntry.Account,
                        Data = mergedData,
                    };
                    mergedMap[key] = winner;
                    if (rescuedFromDisk > 0)
                        toSave[key] = winner;

                    notices.Add(new AccountProtectionNotice
                    {
                        Server = winner.Server,
                        Account = winner.Account,
                        IncomingTimestamp = inTs,
                        KeptTimestamp = cacheTs,
                        Reason = MergeProtectionReason.StaleOverwriteBlocked,
                    });
                }
                else
                {
                    // Both timestamps are 0 (legacy/un-timestamped): accept incoming cleanly without spurious notices
                    mergedMap[key] = inEntry;
                    toSave[key] = inEntry;
                }
            }

            var ordered = mergedMap.Values
                .OrderBy(e => e.Server, StringComparer.OrdinalIgnoreCase)
                .ThenBy(e => e.Account, StringComparer.OrdinalIgnoreCase)
                .ToList();

            return new AccountMergeResult
            {
                MergedEntries = ordered,
                UpdatedSnapshots = toSave.Values.ToList(),
                ProtectedAccounts = notices,
            };
        }

        private static Dictionary<string, AccountCatalogEntry> CollapseSameKey(IReadOnlyList<AccountCatalogEntry>? list)
        {
            var map = new Dictionary<string, AccountCatalogEntry>(StringComparer.OrdinalIgnoreCase);
            if (list == null) return map;

            foreach (var item in list)
            {
                if (item == null || string.IsNullOrWhiteSpace(item.Account))
                    continue;
                string server = string.IsNullOrWhiteSpace(item.Server) ? "Default" : item.Server;
                string key = $"{server}|{item.Account}";
                var normalized = new AccountCatalogEntry
                {
                    Server = server,
                    Account = item.Account,
                    Data = item.Data,
                };

                if (!map.TryGetValue(key, out var existing))
                {
                    map[key] = normalized;
                }
                else
                {
                    long existTs = GetEffectiveAccountTimestamp(existing.Data);
                    long nextTs = GetEffectiveAccountTimestamp(normalized.Data);
                    if (nextTs >= existTs)
                    {
                        LuaValue combined = MergeNewerSubMaps(normalized.Data, existing.Data, out _);
                        map[key] = new AccountCatalogEntry { Server = server, Account = item.Account, Data = combined };
                    }
                    else
                    {
                        LuaValue combined = MergeNewerSubMaps(existing.Data, normalized.Data, out _);
                        map[key] = new AccountCatalogEntry { Server = server, Account = existing.Account, Data = combined };
                    }
                }
            }

            return map;
        }

        private static Dictionary<string, LuaValue> CopyMap(IReadOnlyDictionary<string, LuaValue> src)
        {
            var copy = new Dictionary<string, LuaValue>(src.Count, StringComparer.Ordinal);
            foreach (var kv in src)
                copy[kv.Key] = kv.Value;
            return copy;
        }

        private static LuaValue MergeNewerSubMaps(LuaValue primaryData, LuaValue secondaryData, out int rescuedCount)
        {
            rescuedCount = 0;
            if (!primaryData.IsMap || !secondaryData.IsMap)
                return primaryData;

            Dictionary<string, LuaValue>? updatedRoot = null;

            void MergeSection(string sectionKey, string timestampField, ref int rescued)
            {
                var secSection = secondaryData.Get(sectionKey).AsMap();
                if (secSection.Count == 0) return;

                var primSection = primaryData.Get(sectionKey).AsMap();
                Dictionary<string, LuaValue>? mergedSection = null;

                foreach (var kv in secSection)
                {
                    if (!kv.Value.IsMap) continue;
                    long secTs = kv.Value.GetLong(timestampField);

                    if (!primSection.TryGetValue(kv.Key, out var primChild) || !primChild.IsMap)
                    {
                        mergedSection ??= CopyMap(primSection);
                        mergedSection[kv.Key] = kv.Value;
                        rescued++;
                    }
                    else
                    {
                        long primTs = primChild.GetLong(timestampField);
                        if (secTs > 0 && secTs > primTs)
                        {
                            mergedSection ??= CopyMap(primSection);
                            mergedSection[kv.Key] = kv.Value;
                            rescued++;
                        }
                    }
                }

                if (mergedSection != null)
                {
                    updatedRoot ??= CopyMap(primaryData.AsMap());
                    updatedRoot[sectionKey] = LuaValue.FromMap(mergedSection);
                }
            }

            MergeSection("characters", "lastSeen", ref rescuedCount);
            MergeSection("houseChests", "lastUpdated", ref rescuedCount);
            MergeSection("guildBanks", "lastUpdated", ref rescuedCount);
            MergeSection("guildRosterInfo", "lastUpdated", ref rescuedCount);
            MergeSection("tradingListings", "scannedAt", ref rescuedCount);
            MergeSection("placedFurnishings", "lastUpdated", ref rescuedCount);
            MergeSection("houseLimits", "lastUpdated", ref rescuedCount);
            MergeSection("mailbox", "lastUpdated", ref rescuedCount);

            foreach (string tsRootKey in new[] { "seasonTomes", "scribing", "activities" })
            {
                LuaValue secObj = secondaryData.Get(tsRootKey);
                if (!secObj.IsMap) continue;
                long secTs = secObj.GetLong("scannedAt");
                long primTs = primaryData.Get(tsRootKey).GetLong("scannedAt");
                if (secTs > 0 && secTs > primTs)
                {
                    updatedRoot ??= CopyMap(primaryData.AsMap());
                    updatedRoot[tsRootKey] = secObj;
                    rescuedCount++;
                }
            }

            if (updatedRoot == null)
                return primaryData;

            long secRootTs = GetEffectiveAccountTimestamp(secondaryData);
            long primRootTs = GetEffectiveAccountTimestamp(primaryData);
            if (secRootTs > primRootTs)
                updatedRoot["lastUpdated"] = LuaValue.FromNumber(secRootTs);

            return LuaValue.FromMap(updatedRoot);
        }
    }
}
