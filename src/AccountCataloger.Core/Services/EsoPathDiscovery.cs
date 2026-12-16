using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace AccountCataloger.Core.Services
{
    public static class EsoPathDiscovery
    {
        public static string AppDataRoot =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AccountCataloger");

        public static string PreferencesFilePath => Path.Combine(AppDataRoot, "preferences.json");
        public static string LocalTtcCacheDirectory => Path.Combine(AppDataRoot, "ttc");
        public static string ImageCacheDirectory => Path.Combine(AppDataRoot, "images");

        public static string GetScopedPreferencesPath(string globalPreferencesPath, string scope)
        {
            string baseDir = Path.GetDirectoryName(globalPreferencesPath) ?? AppDataRoot;
            if (string.IsNullOrWhiteSpace(scope) || string.Equals(scope, "All Accounts", StringComparison.Ordinal))
                return Path.Combine(baseDir, "prefs_all_accounts.json");

            var sb = new System.Text.StringBuilder(scope.Length);
            foreach (char ch in scope)
            {
                if (char.IsLetterOrDigit(ch))
                    sb.Append(char.ToLowerInvariant(ch));
                else
                    sb.Append('_');
            }
            string safe = sb.ToString().Trim('_');
            if (string.IsNullOrEmpty(safe)) safe = "default";
            return Path.Combine(baseDir, $"prefs_{safe}.json");
        }

        public static IReadOnlyList<string> GetDefaultEsoLiveDirectories()
        {
            string myDocs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

            var candidates = new[]
            {
                Path.Combine(myDocs, "Elder Scrolls Online", "live"),
                Path.Combine(userProfile, "OneDrive", "Documents", "Elder Scrolls Online", "live"),
                Path.Combine(userProfile, "Documents", "Elder Scrolls Online", "live"),
                Path.Combine(myDocs, "Elder Scrolls Online", "pts"),
                Path.Combine(userProfile, "OneDrive", "Documents", "Elder Scrolls Online", "pts"),
                Path.Combine(userProfile, "Documents", "Elder Scrolls Online", "pts"),
            };

            return candidates
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        public static string? FindSavedVariablesPath(string? customPath, IEnumerable<string>? candidateEsoDirs = null)
        {
            if (!string.IsNullOrWhiteSpace(customPath) && File.Exists(customPath))
                return Path.GetFullPath(customPath);

            var roots = candidateEsoDirs ?? GetDefaultEsoLiveDirectories();
            foreach (string root in roots)
            {
                if (string.IsNullOrWhiteSpace(root)) continue;
                string svPath = Path.Combine(root, "SavedVariables", "AccountCataloger.lua");
                if (File.Exists(svPath))
                    return Path.GetFullPath(svPath);
            }

            return null;
        }

        public static string? ResolveEsoRootFromSavedVars(string? savedVarsPath)
        {
            if (string.IsNullOrWhiteSpace(savedVarsPath))
                return null;

            string? svDir = Path.GetDirectoryName(savedVarsPath);
            if (string.IsNullOrWhiteSpace(svDir))
                return null;

            string dirName = Path.GetFileName(svDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            if (string.Equals(dirName, "SavedVariables", StringComparison.OrdinalIgnoreCase))
                return Path.GetDirectoryName(svDir);

            return svDir;
        }

        public static string FindTtcDirectory(string? esoRootDir, string? fallbackCacheDir = null)
        {
            string localFallback = string.IsNullOrWhiteSpace(fallbackCacheDir)
                ? LocalTtcCacheDirectory
                : fallbackCacheDir!;

            string? addonDir = null;
            if (!string.IsNullOrWhiteSpace(esoRootDir))
            {
                string candidate = Path.Combine(esoRootDir, "AddOns", "TamrielTradeCentre");
                if (HasTtcFiles(candidate))
                    addonDir = candidate;
            }
            else
            {
                foreach (string root in GetDefaultEsoLiveDirectories())
                {
                    string candidate = Path.Combine(root, "AddOns", "TamrielTradeCentre");
                    if (HasTtcFiles(candidate))
                    {
                        addonDir = candidate;
                        break;
                    }
                }
            }

            if (HasTtcFiles(localFallback))
            {
                if (addonDir == null || NewestTtcWriteUtc(localFallback) >= NewestTtcWriteUtc(addonDir))
                    return localFallback;
            }

            return addonDir ?? localFallback;
        }

        private static DateTime NewestTtcWriteUtc(string dir)
        {
            DateTime max = DateTime.MinValue;
            foreach (string fname in new[] { "PriceTableNA.lua", "PriceTableEU.lua", "ItemLookUpTable_EN.lua" })
            {
                string p = Path.Combine(dir, fname);
                if (File.Exists(p))
                {
                    DateTime wt = File.GetLastWriteTimeUtc(p);
                    if (wt > max) max = wt;
                }
            }
            return max;
        }

        public static bool HasTtcFiles(string? dir)
        {
            if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir))
                return false;

            return File.Exists(Path.Combine(dir, "PriceTableNA.lua")) ||
                   File.Exists(Path.Combine(dir, "PriceTableEU.lua")) ||
                   File.Exists(Path.Combine(dir, "ItemLookUpTable_EN.lua"));
        }

        public static string DefaultExportDirectory(string? savedVarsPath)
        {
            string? svDir = string.IsNullOrWhiteSpace(savedVarsPath) ? null : Path.GetDirectoryName(savedVarsPath);
            if (!string.IsNullOrWhiteSpace(svDir) && Directory.Exists(svDir))
                return Path.Combine(svDir, "AccountCataloger_Exports");

            return Path.Combine(AppDataRoot, "Exports");
        }

        public static IReadOnlyList<string> FindSeedImageCacheFiles(string? savedVarsPath)
        {
            var found = new List<string>();
            void TryAdd(string path)
            {
                if (!string.IsNullOrWhiteSpace(path) && File.Exists(path) && !found.Contains(path, StringComparer.OrdinalIgnoreCase))
                    found.Add(path);
            }

            TryAdd(Path.Combine(ImageCacheDirectory, "eso_image_cache.json"));

            if (!string.IsNullOrWhiteSpace(savedVarsPath))
            {
                string? svDir = Path.GetDirectoryName(savedVarsPath);
                if (!string.IsNullOrWhiteSpace(svDir))
                {
                    TryAdd(Path.Combine(svDir, "eso_image_cache.json"));
                    TryAdd(Path.Combine(svDir, "AccountCataloger_Exports", "eso_image_cache.json"));
                }
            }

            TryAdd(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "eso_image_cache.json"));
            return found;
        }
    }
}
