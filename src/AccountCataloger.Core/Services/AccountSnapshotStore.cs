using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using AccountCataloger.Core.Models;
using AccountCataloger.Core.Parsing;
using AccountCataloger.Core.Serialization;

namespace AccountCataloger.Core.Services
{
    public sealed class AccountSnapshotStore
    {
        private readonly string _directory;
        private readonly object _ioLock = new object();

        public AccountSnapshotStore(string? directory = null)
        {
            _directory = string.IsNullOrWhiteSpace(directory)
                ? Path.Combine(EsoPathDiscovery.AppDataRoot, "account_snapshots")
                : directory!;
        }

        public string DirectoryPath => _directory;

        public IReadOnlyList<AccountCatalogEntry> LoadAll()
        {
            var list = new List<AccountCatalogEntry>();
            lock (_ioLock)
            {
                if (!Directory.Exists(_directory))
                    return list;

                foreach (string file in Directory.GetFiles(_directory, "*.json"))
                {
                    try
                    {
                        string json = File.ReadAllText(file, Encoding.UTF8);
                        var obj = JsonCodec.ParseObject(json);
                        if (!obj.TryGetValue("account", out var accObj) || accObj == null)
                            continue;

                        string account = accObj.ToString() ?? string.Empty;
                        if (string.IsNullOrWhiteSpace(account))
                            continue;

                        string server = obj.TryGetValue("server", out var srvObj) && srvObj != null
                            ? srvObj.ToString() ?? "Default"
                            : "Default";

                        if (!obj.TryGetValue("data", out var dataObj) || dataObj == null)
                            continue;

                        LuaValue data = LuaValue.FromPlainObject(dataObj);
                        if (!data.IsMap)
                            continue;

                        list.Add(new AccountCatalogEntry
                        {
                            Server = string.IsNullOrWhiteSpace(server) ? "Default" : server,
                            Account = account,
                            Data = data,
                        });
                    }
                    catch
                    {
                        // Skip corrupt snapshot files gracefully without affecting remaining accounts
                    }
                }
            }
            return list;
        }

        public void SaveSnapshots(IEnumerable<AccountCatalogEntry>? entries)
        {
            if (entries == null) return;

            lock (_ioLock)
            {
                Directory.CreateDirectory(_directory);
                long nowUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

                foreach (var entry in entries)
                {
                    if (entry == null || string.IsNullOrWhiteSpace(entry.Account) || !entry.Data.IsMap)
                        continue;

                    string server = string.IsNullOrWhiteSpace(entry.Server) ? "Default" : entry.Server;
                    string path = GetSnapshotPath(server, entry.Account);
                    var payload = new Dictionary<string, object?>(StringComparer.Ordinal)
                    {
                        ["server"] = server,
                        ["account"] = entry.Account,
                        ["lastUpdated"] = AccountMergeService.GetEffectiveAccountTimestamp(entry.Data),
                        ["cachedAtUnix"] = nowUnix,
                        ["data"] = entry.Data.ToPlainObject(),
                    };

                    string json = JsonCodec.Serialize(payload, indented: false);
                    string tmp = path + ".tmp";
                    File.WriteAllText(tmp, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
                    File.Copy(tmp, path, overwrite: true);
                    try { File.Delete(tmp); } catch { }
                }
            }
        }

        public void ClearAll()
        {
            lock (_ioLock)
            {
                if (!Directory.Exists(_directory))
                    return;

                foreach (string file in Directory.GetFiles(_directory, "*.json"))
                {
                    try { File.Delete(file); } catch { }
                }
            }
        }

        private string GetSnapshotPath(string server, string account)
        {
            string label = SanitizeSegment(server) + "__" + SanitizeSegment(account);
            string hashInput = $"{server.Trim().ToLowerInvariant()}|{account.Trim().ToLowerInvariant()}";
            string hash;
            using (var sha = SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(hashInput));
                hash = BitConverter.ToString(bytes, 0, 6).Replace("-", "").ToLowerInvariant();
            }
            return Path.Combine(_directory, $"{label}_{hash}.json");
        }

        private static string SanitizeSegment(string s)
        {
            var sb = new StringBuilder(s.Length);
            foreach (char ch in s)
            {
                if (char.IsLetterOrDigit(ch))
                    sb.Append(char.ToLowerInvariant(ch));
                else
                    sb.Append('_');
            }
            string clean = sb.ToString().Trim('_');
            if (clean.Length > 32) clean = clean.Substring(0, 32);
            return string.IsNullOrEmpty(clean) ? "default" : clean;
        }
    }
}
