using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using AccountCataloger.Core.Models;

namespace AccountCataloger.Core.Parsing
{
    public sealed class AccountCatalogEntry
    {
        public string Server { get; set; } = string.Empty;
        public string Account { get; set; } = string.Empty;
        public LuaValue Data { get; set; } = LuaValue.Nil;
    }

    public static class SavedVarsLoader
    {
        public static string ReadFileShared(string path, int maxRetries = 3)
        {
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("File path cannot be null or empty.", nameof(path));

            int attempts = Math.Max(1, maxRetries);
            for (int attempt = 0; attempt < attempts; attempt++)
            {
                try
                {
                    using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    using (var reader = new StreamReader(fs, Encoding.UTF8, detectEncodingFromByteOrderMarks: true))
                    {
                        return reader.ReadToEnd();
                    }
                }
                catch (IOException) when (attempt + 1 < attempts)
                {
                    Thread.Sleep(200 * (attempt + 1));
                }
            }

            throw new IOException($"Failed to read SavedVariables file '{path}' after {attempts} attempts.");
        }

        public static IReadOnlyList<AccountCatalogEntry> LoadFile(string path)
        {
            string luaText = ReadFileShared(path);
            var parsed = LuaTableParser.ParseFile(luaText);
            return UnwrapAccountCatalogerVars(parsed);
        }

        public static IReadOnlyList<AccountCatalogEntry> UnwrapAccountCatalogerVars(IReadOnlyDictionary<string, LuaValue> root)
        {
            var results = new List<AccountCatalogEntry>();
            if (root == null)
                return results;

            if (!root.TryGetValue("AccountCatalogerVars", out var vars) || !vars.IsMap)
                return results;

            foreach (var topKv in vars.AsMap())
            {
                string topKey = topKv.Key;
                LuaValue topVal = topKv.Value;
                if (!topVal.IsMap)
                    continue;

                if (topKey.StartsWith("@", StringComparison.Ordinal))
                {
                    results.Add(new AccountCatalogEntry
                    {
                        Server = "Default",
                        Account = topKey,
                        Data = UnwrapProfileNode(topVal),
                    });
                }
                else
                {
                    foreach (var accKv in topVal.AsMap())
                    {
                        if (!accKv.Value.IsMap)
                            continue;

                        results.Add(new AccountCatalogEntry
                        {
                            Server = topKey,
                            Account = accKv.Key,
                            Data = UnwrapProfileNode(accKv.Value),
                        });
                    }
                }
            }

            return results;
        }

        private static LuaValue UnwrapProfileNode(LuaValue accountNode)
        {
            var map = accountNode.AsMap();
            if (map.TryGetValue("$AccountWide", out var accountWide) && accountWide.IsMap)
                return accountWide;

            if (map.ContainsKey("characters") || map.ContainsKey("lastUpdated") || map.ContainsKey("bank") || map.ContainsKey("collections"))
                return accountNode;

            foreach (var kv in map)
            {
                if (kv.Value.IsMap)
                    return kv.Value;
            }

            return accountNode;
        }
    }
}
