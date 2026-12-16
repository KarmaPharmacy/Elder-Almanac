using System;
using System.Globalization;
using AccountCataloger.Core.Models;

namespace AccountCataloger.Core.Services
{
    public static class CatalogClassifier
    {
        public static string GetQualityName(int quality)
        {
            switch (quality)
            {
                case 0: return "Trash";
                case 1: return "Normal";
                case 2: return "Fine";
                case 3: return "Superior";
                case 4: return "Epic";
                case 5: return "Legendary";
                case 6: return "Mythic";
                default: return "Normal";
            }
        }

        public static string GetQualityColorHex(int quality)
        {
            switch (quality)
            {
                case 0: return "#9E9E9E";
                case 1: return "#E6EDF3";
                case 2: return "#2DC50E";
                case 3: return "#3A92FF";
                case 4: return "#A02EF7";
                case 5: return "#EECC33";
                case 6: return "#FF9922";
                default: return "#E6EDF3";
            }
        }

        public static string GetAllianceName(int allianceId)
        {
            switch (allianceId)
            {
                case 1: return "Aldmeri Dominion";
                case 2: return "Ebonheart Pact";
                case 3: return "Daggerfall Covenant";
                default: return string.Empty;
            }
        }

        public static CollectibleBucket ClassifyCollectibleBucket(int categoryType, string? categoryTypeName, string? category = null)
        {
            string lowerType = (categoryTypeName ?? string.Empty).Trim().ToLowerInvariant();
            string lowerCat = (category ?? string.Empty).Trim().ToLowerInvariant();

            // Guard explicit non-house collectible categories (Facial Hair=14, Furnishing=20, Home Storage=25, Fragment=26, Houseguests, Fragments)
            if (categoryType == 14 || categoryType == 20 || categoryType == 25 || categoryType == 26 ||
                lowerType.Contains("fragment") || lowerType.Contains("storage") || lowerType.Contains("furnishing") ||
                lowerType.Contains("houseguest") || lowerType.Contains("facial hair") ||
                lowerCat.Contains("fragment") || lowerCat.Contains("storage") || lowerCat.Contains("houseguest") || lowerCat.StartsWith("furnishings", StringComparison.Ordinal))
            {
                return CollectibleBucket.Other;
            }

            if (categoryType == 19 || lowerType == "house")
                return CollectibleBucket.House;
            if (categoryType == 2 || lowerType == "mount")
                return CollectibleBucket.Mount;
            if (categoryType == 3 || lowerType == "non-combat pet" || lowerType == "noncombatpet" || lowerType == "pet")
                return CollectibleBucket.Pet;
            return CollectibleBucket.Other;
        }

        public static string GetHouseTier(string? category)
        {
            string lower = (category ?? string.Empty).ToLowerInvariant();
            if (lower.Contains("notable")) return "Notable";
            if (lower.Contains("classic")) return "Classic";
            if (lower.Contains("staple")) return "Staple";
            if (lower.Contains("inn") || lower.Contains("apartment")) return "Inn Room";
            return "Standard";
        }

        public static int GetHouseTierRank(string tier)
        {
            switch (tier)
            {
                case "Notable": return 4;
                case "Classic": return 3;
                case "Staple": return 2;
                case "Inn Room": return 1;
                default: return 0;
            }
        }

        public static int GetCollectiblePriority(CollectibleBucket bucket, string? category, string? categoryTypeName)
        {
            if (bucket == CollectibleBucket.Pet)
            {
                string lower = (category ?? string.Empty).ToLowerInvariant();
                if (lower.Contains("collector")) return 4;
                if (lower.Contains("crown")) return 3;
                if (lower.Contains("event")) return 2;
                return 1;
            }

            string cat = (categoryTypeName ?? category ?? string.Empty).ToLowerInvariant();
            if (cat.Contains("assistant")) return 6;
            if (cat.Contains("companion") || cat.Contains("houseguest")) return 5;
            if (cat.Contains("polymorph")) return 4;
            if (cat.Contains("skin")) return 3;
            if (cat.Contains("personality")) return 2;
            return 1;
        }

        public static int GetLeadDifficultyRank(string? difficulty)
        {
            string lower = (difficulty ?? string.Empty).ToLowerInvariant();
            if (lower.Contains("ultimate") || lower.Contains("mythic")) return 5;
            if (lower.Contains("master")) return 4;
            if (lower.Contains("advanced")) return 3;
            if (lower.Contains("intermediate")) return 2;
            if (lower.Contains("simple")) return 1;
            if (lower.Contains("legendary") || lower.Contains("gold")) return 5;
            if (lower.Contains("epic") || lower.Contains("purple")) return 4;
            if (lower.Contains("superior") || lower.Contains("blue")) return 3;
            if (lower.Contains("fine") || lower.Contains("green")) return 2;
            return 0;
        }

        public static bool IsItemBound(string? itemLink, bool explicitBound, bool isEquipped = false, string? category = null)
        {
            if (explicitBound || isEquipped)
                return true;

            if (!string.IsNullOrWhiteSpace(category))
            {
                string c = category!.Trim();
                if (string.Equals(c, "Crown Item", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(c, "Quest Item", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(c, "Disguise", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            if (string.IsNullOrEmpty(itemLink))
                return false;

            string payload = StripLinkTail(itemLink!);
            string[] parts = payload.Split(':');
            if (parts.Length >= 20 && parts[19] == "1")
                return true;

            return false;
        }

        public static int ExtractWritVouchers(string? itemLink, string? itemName, int itemType)
        {
            bool looksLikeWrit = itemType == 60 ||
                                 (!string.IsNullOrEmpty(itemName) && itemName!.IndexOf("writ", StringComparison.OrdinalIgnoreCase) >= 0);

            if (!looksLikeWrit || string.IsNullOrEmpty(itemLink))
                return 0;

            string payload = StripLinkTail(itemLink!);
            string[] parts = payload.Split(':');
            if (parts.Length < 10)
                return 0;

            string last = parts[parts.Length - 1];
            if (long.TryParse(last, NumberStyles.Integer, CultureInfo.InvariantCulture, out long rawVal) && rawVal >= 10000)
                return (int)Math.Round(rawVal / 10000.0);

            return 0;
        }

        public static string FormatTimestamp(long unixSeconds)
        {
            if (unixSeconds <= 0)
                return "—";
            try
            {
                return DateTimeOffset.FromUnixTimeSeconds(unixSeconds).LocalDateTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            }
            catch
            {
                return "—";
            }
        }

        public static string FormatCountdown(long targetUnixSeconds, long nowUnixSeconds)
        {
            if (targetUnixSeconds <= 0)
                return "—";

            long diff = targetUnixSeconds - nowUnixSeconds;
            if (diff <= 0)
                return "Ready / Expired";

            var ts = TimeSpan.FromSeconds(diff);
            if (ts.TotalDays >= 1)
                return $"{(int)ts.TotalDays}d {ts.Hours}h";
            if (ts.TotalHours >= 1)
                return $"{(int)ts.TotalHours}h {ts.Minutes}m";
            return $"{Math.Max(1, ts.Minutes)}m";
        }

        private static readonly System.Text.RegularExpressions.Regex ColorTagRegex =
            new System.Text.RegularExpressions.Regex(@"\|c[0-9a-fA-F]{6}|\|r", System.Text.RegularExpressions.RegexOptions.Compiled);

        public static string StripEsoColorTags(string? text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return string.Empty;
            return ColorTagRegex.Replace(text!, string.Empty).Trim();
        }

        public static bool TryClassifySurveyOrMap(string? itemName, out string kind, out string zone)
        {
            kind = string.Empty;
            zone = string.Empty;
            if (string.IsNullOrWhiteSpace(itemName))
                return false;

            string clean = StripEsoColorTags(itemName);
            int colonIdx = clean.IndexOf(':');

            if (clean.IndexOf("Survey", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                if (colonIdx > 0)
                {
                    kind = clean.Substring(0, colonIdx).Trim();
                    zone = clean.Substring(colonIdx + 1).Trim();
                }
                else
                {
                    kind = "Crafting Survey";
                    zone = clean;
                }
                return true;
            }

            if (clean.IndexOf("Treasure Map", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                kind = "Treasure Map";
                if (colonIdx > 0)
                {
                    zone = clean.Substring(colonIdx + 1).Trim();
                }
                else
                {
                    int idx = clean.IndexOf("Treasure Map", StringComparison.OrdinalIgnoreCase);
                    zone = idx > 0 ? clean.Substring(0, idx).Trim() : clean;
                    zone = zone.Replace("Collector's Edition", "").Trim();
                }
                zone = System.Text.RegularExpressions.Regex.Replace(zone, @"\s+(?:CE|I|II|III|IV|V|VI|\d+)$", string.Empty, System.Text.RegularExpressions.RegexOptions.IgnoreCase).Trim();
                if (string.IsNullOrWhiteSpace(zone))
                    zone = clean;
                return true;
            }

            return false;
        }

        private static string StripLinkTail(string link)
        {
            int pipeH = link.IndexOf("|h", 1, StringComparison.Ordinal);
            return pipeH > 0 ? link.Substring(0, pipeH) : link;
        }
    }
}
