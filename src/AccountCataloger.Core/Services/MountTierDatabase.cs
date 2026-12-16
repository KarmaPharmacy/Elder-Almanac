using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AccountCataloger.Core.Serialization;

namespace AccountCataloger.Core.Services
{
    public sealed class MountTierDatabase
    {
        private readonly HashSet<string> _radiant = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _apex = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _legendary = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private MountTierDatabase() { }

        public static MountTierDatabase LoadEmbedded()
        {
            var db = new MountTierDatabase();
            var asm = typeof(MountTierDatabase).Assembly;
            string? resName = asm.GetManifestResourceNames()
                .FirstOrDefault(n => n.EndsWith("uesp_mount_tiers.json", StringComparison.OrdinalIgnoreCase));

            if (resName == null)
                return db;

            using (var stream = asm.GetManifestResourceStream(resName))
            {
                if (stream == null) return db;
                using (var reader = new StreamReader(stream))
                {
                    var obj = JsonCodec.ParseObject(reader.ReadToEnd());
                    LoadTierList(obj, "radiant", db._radiant);
                    LoadTierList(obj, "apex", db._apex);
                    LoadTierList(obj, "legendary", db._legendary);
                }
            }

            return db;
        }

        private static void LoadTierList(Dictionary<string, object?> root, string key, HashSet<string> target)
        {
            if (!root.TryGetValue(key, out var raw) || !(raw is System.Collections.IEnumerable list) || raw is string)
                return;

            foreach (var entry in list)
            {
                string? s = entry?.ToString()?.Trim();
                if (!string.IsNullOrEmpty(s))
                    target.Add(s!);
            }
        }

        public string GetMountTier(string? mountName)
        {
            if (string.IsNullOrWhiteSpace(mountName))
                return "Standard";

            string clean = mountName!.Trim();
            if (_radiant.Contains(clean)) return "Radiant Apex";
            if (_apex.Contains(clean)) return "Apex";
            if (_legendary.Contains(clean)) return "Legendary";
            return "Standard";
        }

        public static int GetMountTierRank(string tier)
        {
            switch (tier)
            {
                case "Radiant Apex": return 4;
                case "Apex": return 3;
                case "Legendary": return 2;
                default: return 1;
            }
        }
    }
}
