using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using AccountCataloger.Core.Models;
using AccountCataloger.Core.Serialization;

namespace AccountCataloger.Core.Services
{
    public static class CatalogExporter
    {
        private static readonly Encoding Utf8Bom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);

        public static void ExportFullJson(AlmanacVault vault, string outputPath)
        {
            if (vault == null) throw new ArgumentNullException(nameof(vault));
            if (string.IsNullOrWhiteSpace(outputPath)) throw new ArgumentException("Output path required.", nameof(outputPath));

            string? dir = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrWhiteSpace(dir))
                Directory.CreateDirectory(dir!);

            var servers = new Dictionary<string, Dictionary<string, object?>>(StringComparer.Ordinal);
            foreach (var entry in vault.SourceEntries)
            {
                string srv = string.IsNullOrWhiteSpace(entry.Server) ? "Default" : entry.Server;
                if (!servers.TryGetValue(srv, out var accDict))
                {
                    accDict = new Dictionary<string, object?>(StringComparer.Ordinal);
                    servers[srv] = accDict;
                }
                accDict[entry.Account] = entry.Data.ToPlainObject();
            }

            string json = JsonCodec.Serialize(servers, indented: true);
            File.WriteAllText(outputPath, json, Utf8Bom);
        }

        public static IReadOnlyList<string> ExportAllCsvs(AlmanacVault vault, string outputDirectory)
        {
            if (vault == null) throw new ArgumentNullException(nameof(vault));
            if (string.IsNullOrWhiteSpace(outputDirectory)) throw new ArgumentException("Output directory required.", nameof(outputDirectory));

            Directory.CreateDirectory(outputDirectory);
            string[] allSections =
            {
                "Characters", "Inventory", "Motifs", "Antiquities", "Collectibles",
                "Mounts", "Houses", "Pets", "Achievements", "AchievementCategories",
                "Accounts", "Recipes", "Titles", "Furnishings",
                "SetCollections", "Lorebooks", "AntiquityCodex",
            };

            var written = new List<string>(allSections.Length);
            foreach (string section in allSections)
            {
                (string defaultName, string[] headers, IEnumerable<string?[]> rows) = BuildSectionRows(vault, section, scopeFilter: null);
                string path = Path.Combine(outputDirectory, defaultName);
                ExportSingleCsv(path, headers, rows);
                written.Add(path);
            }

            return written;
        }

        public static void ExportSectionCsv(AlmanacVault vault, string sectionKey, string outputPath, string? scopeFilter = null)
        {
            if (vault == null) throw new ArgumentNullException(nameof(vault));
            (_, string[] headers, IEnumerable<string?[]> rows) = BuildSectionRows(vault, sectionKey, scopeFilter);
            ExportSingleCsv(outputPath, headers, rows);
        }

        private static (string DefaultFilename, string[] Headers, IEnumerable<string?[]> Rows) BuildSectionRows(
            AlmanacVault vault,
            string sectionKey,
            string? scopeFilter)
        {
            bool InScope(string srv, string acc)
            {
                if (string.IsNullOrEmpty(scopeFilter) || scopeFilter == "All Accounts")
                    return true;
                string label = string.IsNullOrEmpty(srv) || srv == "Default" ? acc : $"{acc} ({srv})";
                return string.Equals(label, scopeFilter, StringComparison.Ordinal);
            }

            switch (sectionKey)
            {
                case "Characters":
                    return ("eso_characters.csv",
                        new[] { "Server", "Account", "CharId", "Name", "Level", "CP", "Class", "Race", "Alliance", "AvARank", "Title", "Mundus", "BagUsed", "BagTotal", "Gold", "AP", "TelVar", "WritVouchers", "Skyshards", "UnspentSkillPts", "RidingSpeed", "RidingStamina", "RidingCapacity", "KnownTraits", "KnownMotifs", "LastSeen" },
                        vault.Characters.Where(c => InScope(c.Server, c.Account)).Select(c => new[]
                        {
                            c.Server, c.Account, c.CharId, c.Name, I(c.Level), I(c.ChampionPoints), c.ClassName, c.Race, c.AllianceName, c.AvaRankName,
                            c.CurrentTitle, c.Mundus, I(c.BagUsed), I(c.BagTotal), L(c.Gold), L(c.AlliancePoints), L(c.TelVar), L(c.WritVouchers),
                            I(c.SkyshardsCollected), I(c.UnspentSkillPoints), I(c.RidingSpeed), I(c.RidingStamina), I(c.RidingCapacity),
                            I(c.KnownTraitsTotal), I(c.MotifsKnownCount), c.LastSeenText,
                        }));

                case "Motifs":
                    return ("eso_motifs.csv",
                        new[] { "Server", "Account", "Style", "KnownCount", "TotalChapters", "Complete", "KnownBy", "MissingChapters" },
                        vault.Motifs.Where(m => InScope(m.Server, m.Account)).Select(m => new[]
                        {
                            m.Server, m.Account, m.Name, I(m.KnownCount), I(m.TotalChapters), m.IsComplete ? "Yes" : "No", m.KnownByDisplay, m.MissingChaptersDisplay,
                        }));

                case "Traits":
                    return ("eso_traits.csv",
                        new[] { "Server", "Account", "Character", "CraftType", "ItemLine", "Trait", "Status", "TimeRemaining" },
                        vault.Traits.Where(t => InScope(t.Server, t.Account)).Select(t => new[]
                        {
                            t.Server, t.Account, t.Character, t.CraftType, t.ItemLine, t.Trait, t.Status, t.TimeRemainingText,
                        }));

                case "Antiquities":
                    return ("eso_antiquity_leads.csv",
                        new[] { "Server", "Account", "Id", "Name", "Zone", "Difficulty", "Recovered", "ExpiresAt", "DaysLeft", "Urgency" },
                        vault.Antiquities.Where(l => InScope(l.Server, l.Account)).Select(l => new[]
                        {
                            l.Server, l.Account, L(l.Id), l.Name, l.Zone, l.Difficulty, I(l.NumRecovered), L(l.ExpiresAt),
                            l.DaysLeft.ToString("0.0", CultureInfo.InvariantCulture), l.Urgency,
                        }));

                case "Collectibles":
                    return ("eso_collectibles.csv",
                        new[] { "Server", "Account", "Id", "Name", "Category", "Type", "Nickname", "Favorite", "Active", "Hint" },
                        vault.Collectibles.Where(c => InScope(c.Server, c.Account)).Select(c => new[]
                        {
                            c.Server, c.Account, L(c.Id), c.Name, c.Category, c.CategoryTypeName, c.Nickname,
                            c.IsFavorite ? "Yes" : "No", c.IsActive ? "Yes" : "No", c.Hint,
                        }));

                case "Mounts":
                    return ("eso_mounts.csv",
                        new[] { "Server", "Account", "Id", "Name", "Tier", "Category", "Nickname", "Favorite", "Active" },
                        vault.Mounts.Where(m => InScope(m.Server, m.Account)).Select(m => new[]
                        {
                            m.Server, m.Account, L(m.Id), m.Name, m.Tier, m.Category, m.Nickname,
                            m.IsFavorite ? "Yes" : "No", m.IsActive ? "Yes" : "No",
                        }));

                case "Houses":
                    return ("eso_houses.csv",
                        new[] { "Server", "Account", "Id", "Name", "Tier", "Zone", "Primary", "Category", "Nickname", "PlacedFurnishings", "PlacementLimit" },
                        vault.Houses.Where(h => InScope(h.Server, h.Account)).Select(h => new[]
                        {
                            h.Server, h.Account, L(h.Id), h.Name, h.Tier, h.Zone, h.IsPrimary ? "Yes" : "No", h.Category, h.Nickname,
                            I(h.PlacedFurnishingCount), I(h.PlacementLimit),
                        }));

                case "Pets":
                    return ("eso_pets.csv",
                        new[] { "Server", "Account", "Id", "Name", "Category", "Nickname", "Favorite", "Active" },
                        vault.Pets.Where(p => InScope(p.Server, p.Account)).Select(p => new[]
                        {
                            p.Server, p.Account, L(p.Id), p.Name, p.Category, p.Nickname, p.IsFavorite ? "Yes" : "No", p.IsActive ? "Yes" : "No",
                        }));

                case "Achievements":
                    return ("eso_achievements.csv",
                        new[] { "Server", "Account", "Id", "Name", "Category", "SubCategory", "Points", "Date", "Time", "Description" },
                        vault.Achievements.Where(a => InScope(a.Server, a.Account)).Select(a => new[]
                        {
                            a.Server, a.Account, L(a.Id), a.Name, a.Category, a.SubCategory, I(a.Points), a.Date, a.Time, a.Description,
                        }));

                case "AchievementCategories":
                    return ("eso_achievement_categories.csv",
                        new[] { "Server", "Account", "Category", "EarnedPoints", "TotalPoints", "CompletedCount", "TotalCount", "Percent" },
                        vault.AchievementCategories.Where(c => InScope(c.Server, c.Account)).Select(c => new[]
                        {
                            c.Server, c.Account, c.Name, I(c.EarnedPoints), I(c.TotalPoints), I(c.CompletedCount), I(c.TotalCount),
                            c.Percent.ToString("0.0", CultureInfo.InvariantCulture),
                        }));

                case "Accounts":
                case "Summary":
                    return ("eso_account_currencies.csv",
                        new[] { "Server", "Account", "BankGold", "CharGold", "TotalGold", "BankAP", "BankTelVar", "BankWritVouchers", "TransmuteCrystals", "UndauntedKeys", "CrownGems", "SealsOfEndeavor", "EventTickets", "TradeBars", "TomePoints", "TomeTokens", "TomeChallengeRerolls", "LastUpdated" },
                        vault.Accounts.Where(a => InScope(a.Server, a.Account)).Select(a => new[]
                        {
                            a.Server, a.Account, L(a.BankGold), L(a.CharacterGold), L(a.TotalGold), L(a.BankAlliancePoints), L(a.BankTelVar),
                            L(a.BankWritVouchers), L(a.TransmuteCrystals), L(a.UndauntedKeys), L(a.CrownGems), L(a.SealsOfEndeavor), L(a.EventTickets),
                            L(a.TradeBars), L(a.TomePoints), L(a.TomeTokens), L(a.TomeChallengeRerolls), a.LastUpdatedText,
                        }));

                case "SeasonTomes":
                    return ("eso_season_tome_rewards.csv",
                        new[] { "Server", "Account", "Tome", "Tier", "BonusTier", "Track", "Featured", "Name", "Type", "Quantity", "Quality", "TierCostTP", "RewardCost", "Claimed", "Repeatable" },
                        vault.SeasonTomeRewards.Where(r => InScope(r.Server, r.Account)).Select(r => new[]
                        {
                            r.Server, r.Account, r.TomeName, I(r.Tier), r.IsBonusTier ? "Yes" : "No", r.TrackDisplay,
                            r.IsFeatured ? "Yes" : "No", r.Name, r.RewardType, I(r.Quantity), r.QualityName,
                            L(r.TierCostTp), L(r.RewardCost), r.IsClaimed ? "Yes" : "No", r.IsRepeatable ? "Yes" : "No",
                        }));

                case "Recipes":
                    return ("eso_recipes.csv",
                        new[] { "Server", "Account", "Name", "Type", "Category", "Station", "ResultItemId", "KnownBy", "TtcUnitPrice" },
                        vault.Recipes.Where(r => InScope(r.Server, r.Account)).Select(r => new[]
                        {
                            r.Server, r.Account, r.Name, r.TypeLabel, r.Category, r.Station, L(r.ResultItemId), r.KnownByDisplay, D(r.TtcUnitPrice),
                        }));

                case "Titles":
                    return ("eso_titles.csv",
                        new[] { "Server", "Account", "Index", "Name", "Current" },
                        vault.Titles.Where(t => InScope(t.Server, t.Account)).Select(t => new[]
                        {
                            t.Server, t.Account, I(t.Index), t.Name, t.IsCurrent ? "Yes" : "No",
                        }));

                case "Furnishings":
                    return ("eso_furnishings.csv",
                        new[] { "Server", "Account", "Location", "ItemId", "Name", "Quality", "Count", "Category", "Bound", "TtcUnitPrice", "TtcTotalPrice", "Link" },
                        vault.Furnishings.Concat(vault.PlacedFurnishings).Where(f => InScope(f.Server, f.Account)).Select(f => new[]
                        {
                            f.Server, f.Account, f.Location, L(f.ItemId), f.Name, f.QualityName, I(f.Count), f.Category,
                            f.IsBound ? "Yes" : "No", D(f.TtcUnitPrice), D(f.TtcTotalPrice), f.Link,
                        }));

                case "PlacedFurnishings":
                    return ("eso_placed_furnishings.csv",
                        new[] { "Server", "Account", "House", "Location", "ItemId", "Name", "Quality", "Count", "Category", "Bound", "TtcUnitPrice", "TtcTotalPrice", "Link" },
                        vault.PlacedFurnishings.Where(f => InScope(f.Server, f.Account)).Select(f => new[]
                        {
                            f.Server, f.Account, f.HouseName, f.Location, L(f.ItemId), f.Name, f.QualityName, I(f.Count), f.Category,
                            f.IsBound ? "Yes" : "No", D(f.TtcUnitPrice), D(f.TtcTotalPrice), f.Link,
                        }));

                case "SurveysAndMaps":
                    return ("eso_surveys_and_maps.csv",
                        new[] { "Server", "Account", "Kind", "Zone", "Name", "Location", "Owner", "Qty", "TtcUnitPrice", "TtcTotalPrice" },
                        vault.SurveysAndMaps.Where(s => InScope(s.Server, s.Account)).Select(s => new[]
                        {
                            s.Server, s.Account, s.Kind, s.Zone, s.Name, s.Location, s.Owner, I(s.Count), D(s.TtcUnitPrice), D(s.TtcTotalPrice),
                        }));

                case "ZoneGuide":
                    return ("eso_zone_completion.csv",
                        new[] { "Server", "Account", "Zone", "Story", "Wayshrines", "Delves", "WorldBosses", "Skyshards", "OverallPct", "BestCharacter" },
                        vault.ZoneCompletions.Where(z => InScope(z.Server, z.Account)).Select(z => new[]
                        {
                            z.Server, z.Account, z.ZoneName, z.StoryDisplay, z.WayshrinesDisplay, z.DelvesDisplay, z.BossesDisplay,
                            z.SkyshardsDisplay, z.CompletionPercent.ToString("0.0", CultureInfo.InvariantCulture), z.BestCharacterName,
                        }));

                case "Cadwell":
                    return ("eso_cadwell.csv",
                        new[] { "Server", "Account", "Tier", "Zone", "Done", "Total", "Percent", "BestCharacter" },
                        vault.CadwellZones.Where(c => InScope(c.Server, c.Account)).Select(c => new[]
                        {
                            c.Server, c.Account, c.Tier, c.ZoneName, I(c.Done), I(c.Total), c.Percent.ToString("0.0", CultureInfo.InvariantCulture), c.BestCharacterName,
                        }));

                case "Companions":
                    return ("eso_companions.csv",
                        new[] { "Server", "Account", "Name", "Level", "Rapport", "BestCharacter", "Nickname", "Active" },
                        vault.Companions.Where(c => InScope(c.Server, c.Account)).Select(c => new[]
                        {
                            c.Server, c.Account, c.Name, I(c.Level), I(c.Rapport), c.Character, c.Nickname, c.IsActive ? "Yes" : "No",
                        }));

                case "Scribing":
                    return ("eso_scribing.csv",
                        new[] { "Server", "Account", "Type", "Name", "SlotOrSkillLine", "Unlocked", "Hint" },
                        vault.ScribingEntries.Where(s => InScope(s.Server, s.Account)).Select(s => new[]
                        {
                            s.Server, s.Account, s.EntryType, s.Name, s.SlotOrSkillLine, s.StatusDisplay, s.AcquireHint,
                        }));

                case "SkillLines":
                    return ("eso_skill_lines.csv",
                        new[] { "Server", "Account", "Character", "Category", "SkillLine", "Rank", "Status" },
                        vault.SkillLines.Where(s => InScope(s.Server, s.Account)).Select(s => new[]
                        {
                            s.Server, s.Account, s.Character, s.TypeName, s.Name, I(s.Rank), s.StatusText,
                        }));

                case "ArmoryBuilds":
                    return ("eso_armory_builds.csv",
                        new[] { "Server", "Account", "Character", "Slot", "BuildName", "SkillPoints", "Mundus", "Sets" },
                        vault.ArmoryBuilds.Where(b => InScope(b.Server, b.Account)).Select(b => new[]
                        {
                            b.Server, b.Account, b.Character, I(b.BuildIndex), b.Name, I(b.SkillPointsSpent), b.Mundus, b.SetsSummary,
                        }));

                case "Activities":
                    return ("eso_endeavors.csv",
                        new[] { "Server", "Account", "Kind", "Name", "Progress", "Max", "Reward", "TimeRemaining" },
                        vault.Endeavors.Where(e => InScope(e.Server, e.Account)).Select(e => new[]
                        {
                            e.Server, e.Account, e.Kind, e.Name, I(e.Progress), I(e.MaxProgress), e.RewardDisplay, e.TimeRemainingText,
                        }));

                case "GoldenPursuits":
                    return ("eso_golden_pursuits.csv",
                        new[] { "Server", "Account", "Campaign", "Task", "Progress", "Target", "Status", "Reward", "TimeRemaining" },
                        vault.GoldenPursuits.Where(g => InScope(g.Server, g.Account)).Select(g => new[]
                        {
                            g.Server, g.Account, g.CampaignName, g.ActivityName, I(g.Progress), I(g.Threshold), g.StatusDisplay, g.RewardText, g.TimeRemainingText,
                        }));

                case "DailyLogin":
                    return ("eso_daily_login.csv",
                        new[] { "Server", "Account", "Month", "Day", "Reward", "Qty", "Milestone", "Status" },
                        vault.DailyLoginRewards.Where(d => InScope(d.Server, d.Account)).Select(d => new[]
                        {
                            d.Server, d.Account, I(d.Month), I(d.Day), d.Name, I(d.Quantity), d.IsMilestone ? "Yes" : "No", d.StatusDisplay,
                        }));

                case "Mailbox":
                    return ("eso_mailbox.csv",
                        new[] { "Server", "Account", "Character", "Sender", "Subject", "Gold", "COD", "Attachments", "ExpiresInDays", "Status" },
                        vault.MailItems.Where(m => InScope(m.Server, m.Account)).Select(m => new[]
                        {
                            m.Server, m.Account, m.CharacterName, m.Sender, m.Subject, L(m.AttachedGold), L(m.CodAmount), I(m.NumAttachments),
                            m.ExpiresInDays.ToString("0.#", CultureInfo.InvariantCulture), m.StatusDisplay,
                        }));

                case "Sets":
                case "SetCollections":
                    return ("eso_set_collections.csv",
                        new[] { "Server", "Account", "SetId", "Name", "Category", "UnlockedPieces", "TotalPieces", "Complete", "Percent", "ReconstructCost", "Bonuses" },
                        vault.SetCollections.Where(s => InScope(s.Server, s.Account)).Select(s => new[]
                        {
                            s.Server, s.Account, L(s.Id), s.Name, s.Category, I(s.UnlockedPieces), I(s.TotalPieces),
                            s.IsComplete ? "Yes" : "No", s.CompletionPercent.ToString("0.0", CultureInfo.InvariantCulture), I(s.ReconstructCost), s.BonusesSummary,
                        }));

                case "Lorebooks":
                    return ("eso_lorebooks.csv",
                        new[] { "Server", "Account", "Category", "Collection", "Known", "Total", "Percent", "BestCharacter" },
                        vault.LorebookCollections.Where(l => InScope(l.Server, l.Account)).Select(l => new[]
                        {
                            l.Server, l.Account, l.Category, l.Name, I(l.KnownCount), I(l.TotalCount),
                            l.CompletionPercent.ToString("0.0", CultureInfo.InvariantCulture), l.BestCharacterName,
                        }));

                case "Codex":
                case "AntiquityCodex":
                    return ("eso_antiquity_codex.csv",
                        new[] { "Server", "Account", "Id", "Name", "Zone", "Difficulty", "SetName", "Recovered", "LoreAcquired", "LoreTotal", "Mastered", "ActiveLead" },
                        vault.AntiquityCodex.Where(c => InScope(c.Server, c.Account)).Select(c => new[]
                        {
                            c.Server, c.Account, L(c.Id), c.Name, c.Zone, c.Difficulty, c.SetName,
                            I(c.NumRecovered), I(c.LoreAcquired), I(c.LoreTotal), c.IsMastered ? "Yes" : "No", c.HasActiveLead ? "Yes" : "No",
                        }));

                case "GuildStores":
                case "GuildListings":
                    return ("eso_guild_listings.csv",
                        new[] { "Server", "Account", "Guild", "Kiosk", "Slot", "ItemId", "Name", "Quality", "Stack", "UnitPrice", "TotalPrice", "EstNetGold", "TtcSuggested", "PriceDeltaPct", "PriceStatus", "Urgency", "TimeRemaining", "Link" },
                        vault.GuildListings.Where(l => InScope(l.Server, l.Account)).Select(l => new[]
                        {
                            l.Server, l.Account, l.GuildName, l.KioskName, I(l.SlotIndex), L(l.ItemId), l.Name, l.QualityName,
                            I(l.StackCount), L(l.UnitPrice), L(l.TotalPrice), L(l.EstimatedNetGold), D(l.TtcRefUnit),
                            l.HasTtcRef ? l.PriceDeltaPct.ToString("0.0", CultureInfo.InvariantCulture) : "",
                            l.PriceStatus, l.Urgency, l.TimeRemainingText, l.Link,
                        }));

                case "SellQueue":
                    return ("eso_sell_queue.csv",
                        new[] { "Server", "Account", "Name", "Quality", "Category", "Location", "Owner", "Qty", "TtcUnitPrice", "SuggestedTotal", "EstNetGold", "TtcTrendPct", "MarketListings", "Link" },
                        vault.Items
                            .Where(i => InScope(i.Server, i.Account) && !i.IsBound && !i.IsGuildBank && i.TtcTotalPrice > 0)
                            .OrderByDescending(i => i.TtcTotalPrice)
                            .Select(i => new[]
                            {
                                i.Server, i.Account, i.Name, i.QualityName, i.Category, i.Location, i.Owner,
                                I(i.Count), D(i.TtcUnitPrice), D(i.TtcTotalPrice), D(i.EstimatedNetTotal),
                                i.TtcTrendPct.HasValue ? i.TtcTrendPct.Value.ToString("0.0", CultureInfo.InvariantCulture) : "",
                                I(i.TtcListingsCount), i.Link,
                            }));

                case "Accomplishments":
                    return ("eso_in_progress_achievements.csv",
                        new[] { "Server", "Account", "Id", "Name", "Category", "SubCategory", "Current", "Required", "Percent", "Points", "Description" },
                        vault.InProgressAchievements.Where(a => InScope(a.Server, a.Account)).Select(a => new[]
                        {
                            a.Server, a.Account, L(a.Id), a.Name, a.Category, a.SubCategory, I(a.Current), I(a.Required), I(a.Percent), I(a.Points), a.Description,
                        }));

                default:
                {
                    var items = sectionKey == "CraftBag" ? vault.Items.Where(i => i.IsCraftBag)
                              : sectionKey == "GuildBanks" ? vault.Items.Where(i => i.IsGuildBank)
                              : vault.Items;
                    return ("eso_all_inventory.csv",
                        new[] { "Server", "Account", "Location", "LocationGroup", "Owner", "ItemId", "Name", "Quality", "Count", "Category", "Bound", "GuildBank", "WritVouchers", "TtcUnitPrice", "TtcTotalPrice", "TtcTrendPct", "Link" },
                        items.Where(i => InScope(i.Server, i.Account)).Select(i => new[]
                        {
                            i.Server, i.Account, i.Location, i.LocationGroup, i.Owner, L(i.ItemId), i.Name, i.QualityName,
                            I(i.Count), i.Category, i.IsBound ? "Yes" : "No", i.IsGuildBank ? "Yes" : "No",
                            i.WritVouchers > 0 ? I(i.WritVouchers) : "", D(i.TtcUnitPrice), D(i.TtcTotalPrice),
                            i.TtcTrendPct.HasValue ? i.TtcTrendPct.Value.ToString("0.0", CultureInfo.InvariantCulture) : "", i.Link,
                        }));
                }
            }
        }

        public static void ExportSingleCsv(string filePath, IEnumerable<string> headers, IEnumerable<IEnumerable<string?>> rows)
        {
            if (string.IsNullOrWhiteSpace(filePath))
                throw new ArgumentException("File path required.", nameof(filePath));

            string? dir = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrWhiteSpace(dir))
                Directory.CreateDirectory(dir!);

            using (var fs = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.Read))
            using (var writer = new StreamWriter(fs, Utf8Bom))
            {
                WriteCsvRow(writer, headers);
                foreach (var row in rows)
                    WriteCsvRow(writer, row);
            }
        }

        private static void WriteCsvRow(StreamWriter writer, IEnumerable<string?> fields)
        {
            bool first = true;
            foreach (string? field in fields)
            {
                if (!first) writer.Write(',');
                first = false;
                WriteEscapedField(writer, field ?? string.Empty);
            }
            writer.Write("\r\n");
        }

        private static void WriteEscapedField(StreamWriter writer, string value)
        {
            if (value.IndexOfAny(new[] { ',', '"', '\r', '\n' }) < 0)
            {
                writer.Write(value);
                return;
            }

            writer.Write('"');
            foreach (char ch in value)
            {
                if (ch == '"') writer.Write("\"\"");
                else writer.Write(ch);
            }
            writer.Write('"');
        }

        private static string I(int v) => v.ToString(CultureInfo.InvariantCulture);
        private static string L(long v) => v.ToString(CultureInfo.InvariantCulture);
        private static string D(double v) => v > 0 ? v.ToString("0.##", CultureInfo.InvariantCulture) : "";
    }
}
