using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AccountCataloger.Core.Parsing;

namespace AccountCataloger.Core.Models
{
    public enum CollectibleBucket
    {
        House,
        Mount,
        Pet,
        Other,
    }

    public sealed class AccountSummary
    {
        public string Server { get; set; } = string.Empty;
        public string Account { get; set; } = string.Empty;
        public string DisplayName => string.IsNullOrEmpty(Server) || Server == "Default"
            ? Account
            : $"{Account} ({Server})";

        public long LastUpdated { get; set; }
        public string LastUpdatedText { get; set; } = string.Empty;

        public long BankGold { get; set; }
        public long BankAlliancePoints { get; set; }
        public long BankTelVar { get; set; }
        public long BankWritVouchers { get; set; }
        public long TransmuteCrystals { get; set; }
        public long UndauntedKeys { get; set; }
        public long CrownGems { get; set; }
        public long SealsOfEndeavor { get; set; }
        public long EventTickets { get; set; }
        public long TradeBars { get; set; }
        public long ArchivalFortunes { get; set; }
        public long Crowns { get; set; }
        public long ImperialFragments { get; set; }
        public long TomePoints { get; set; }
        public long TomeTokens { get; set; }
        public long TomeChallengeRerolls { get; set; }
        public long TomePointCaches { get; set; }

        public long CharacterGold { get; set; }
        public long TotalGold => BankGold + CharacterGold;

        public int CharacterCount { get; set; }
        public int PersonalItemStacks { get; set; }
        public int GuildBankItemStacks { get; set; }
        public double PersonalTtcValue { get; set; }
        public double GuildBankTtcValue { get; set; }
        public int HouseCount { get; set; }
        public int MountCount { get; set; }
        public int PetCount { get; set; }
        public int CollectibleCount { get; set; }
        public int AchievementEarnedPoints { get; set; }
        public int AchievementTotalPoints { get; set; }
        public long TotalPlaytimeSeconds { get; set; }
        public int TributeRank { get; set; }
        public string TributeRankName { get; set; } = string.Empty;
        public int TributeXp { get; set; }
        public int TributeNextRankXp { get; set; }
        public int SetPiecesUnlocked { get; set; }
        public int SetPiecesTotal { get; set; }
        public int CompletedSetsCount { get; set; }
        public int TotalSetsCount { get; set; }
        public int CodexEntriesTotal { get; set; }
        public int CodexEntriesStarted { get; set; }
        public int CodexEntriesMastered { get; set; }
        public int CodexRecoveredTotal { get; set; }
        public int LorebooksKnownHighWater { get; set; }
        public int LorebooksTotal { get; set; }
        public long InboxGoldTotal { get; set; }
        public int UnreadMailCount { get; set; }
    }

    public sealed class CatalogItem
    {
        public string UniqueId { get; set; } = string.Empty;
        public long ItemId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Link { get; set; } = string.Empty;
        public int Count { get; set; }
        public int Quality { get; set; }
        public string QualityName { get; set; } = "Normal";
        public string QualityColor { get; set; } = "#E6EDF3";
        public int ItemType { get; set; }
        public int SpecializedItemType { get; set; }
        public int EquipType { get; set; }
        public string Category { get; set; } = string.Empty;
        public string Location { get; set; } = string.Empty;
        public string LocationGroup { get; set; } = string.Empty;
        public string Owner { get; set; } = string.Empty;
        public string Server { get; set; } = string.Empty;
        public string Account { get; set; } = string.Empty;

        public bool IsBound { get; set; }
        public bool IsGuildBank { get; set; }
        public bool IsCraftBag { get; set; }
        public bool IsEquipped { get; set; }
        public bool IsFurnishing { get; set; }
        public bool IsPlaced { get; set; }
        public string HouseName { get; set; } = string.Empty;
        public int WritVouchers { get; set; }

        public double TtcAvg { get; set; }
        public double TtcSuggested { get; set; }
        public double TtcSalesAvg { get; set; }
        public double TtcUnitPrice { get; set; }
        public double TtcTotalPrice { get; set; }
        public double? TtcTrendPct { get; set; }
        public int TtcListingsCount { get; set; }
        public int TtcSalesEntries { get; set; }
        public string WritDisplay => WritVouchers > 0 ? WritVouchers.ToString(CultureInfo.InvariantCulture) : "—";
        public string TtcPriceLabel => TtcUnitPrice > 0 ? $"{TtcUnitPrice:N0} g" : "—";
        public string TtcTotalLabel => TtcTotalPrice > 0 ? $"{TtcTotalPrice:N0} g" : "—";
        public double EstimatedNetTotal => TtcTotalPrice > 0 ? Math.Round(TtcTotalPrice * 0.93, 0) : 0;
        public string EstimatedNetLabel => EstimatedNetTotal > 0 ? $"{EstimatedNetTotal:N0} g" : "—";
        public string TtcTrendLabel => TtcTrendPct.HasValue
            ? (TtcTrendPct.Value >= 0 ? $"+{TtcTrendPct.Value:0.0}%" : $"{TtcTrendPct.Value:0.0}%")
            : "—";

        public string BoundLabel => IsBound ? "Bound" : "Unbound";
        public string SearchText { get; set; } = string.Empty;
    }

    public sealed class ActiveSetInfo
    {
        public string Name { get; set; } = string.Empty;
        public int Count { get; set; }
        public int Max { get; set; }
    }

    public sealed class CpDisciplineInfo
    {
        public string Name { get; set; } = string.Empty;
        public int Spent { get; set; }
        public int Unspent { get; set; }
    }

    public sealed class CpStarInfo
    {
        public int Slot { get; set; }
        public long Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public int Points { get; set; }
    }

    public sealed class TraitResearchEntry
    {
        public string Character { get; set; } = string.Empty;
        public string Server { get; set; } = string.Empty;
        public string Account { get; set; } = string.Empty;
        public string CraftType { get; set; } = string.Empty;
        public string ItemLine { get; set; } = string.Empty;
        public string Trait { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public long CompletesAt { get; set; }
        public string TimeRemainingText { get; set; } = string.Empty;
    }

    public sealed class CharacterProfile
    {
        public string CharId { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Server { get; set; } = string.Empty;
        public string Account { get; set; } = string.Empty;
        public int Level { get; set; }
        public int ChampionPoints { get; set; }
        public string ClassName { get; set; } = string.Empty;
        public string Race { get; set; } = string.Empty;
        public int AllianceId { get; set; }
        public string AllianceName { get; set; } = string.Empty;
        public int AvaRank { get; set; }
        public string AvaRankName { get; set; } = string.Empty;
        public string CurrentTitle { get; set; } = string.Empty;
        public string Mundus { get; set; } = string.Empty;
        public bool IsVampire { get; set; }
        public bool IsWerewolf { get; set; }
        public bool HasUnreadMail { get; set; }
        public string CompanionName { get; set; } = string.Empty;
        public int CompanionLevel { get; set; }
        public int CompanionRapport { get; set; }
        public long SecondsPlayed { get; set; }
        public string PlaytimeDisplay => SecondsPlayed > 0
            ? $"{SecondsPlayed / 3600}h {(SecondsPlayed % 3600) / 60}m"
            : "—";
        public int LorebooksKnown { get; set; }
        public int LorebooksTotal { get; set; }
        public int SkyshardsCollected { get; set; }
        public int UnspentSkillPoints { get; set; }
        public int TotalSkillPoints { get; set; }

        public int BagUsed { get; set; }
        public int BagTotal { get; set; }
        public int BagFree { get; set; }

        public long Gold { get; set; }
        public long AlliancePoints { get; set; }
        public long TelVar { get; set; }
        public long WritVouchers { get; set; }

        public int HealthAttr { get; set; }
        public int MagickaAttr { get; set; }
        public int StaminaAttr { get; set; }
        public int UnspentAttr { get; set; }
        public int StatHealth { get; set; }
        public int StatMagicka { get; set; }
        public int StatStamina { get; set; }
        public string DisplayMagicka => MagickaAttr > 0 ? $"{MagickaAttr} pts ({StatMagicka:N0})" : $"{StatMagicka:N0}";
        public string DisplayHealth => HealthAttr > 0 ? $"{HealthAttr} pts ({StatHealth:N0})" : $"{StatHealth:N0}";
        public string DisplayStamina => StaminaAttr > 0 ? $"{StaminaAttr} pts ({StatStamina:N0})" : $"{StatStamina:N0}";

        public List<string> FrontBar { get; } = new List<string>();
        public List<string> BackBar { get; } = new List<string>();
        public List<ActiveSetInfo> ActiveSets { get; } = new List<ActiveSetInfo>();
        public int CpTotalEarned { get; set; }
        public List<CpDisciplineInfo> CpDisciplines { get; } = new List<CpDisciplineInfo>();
        public List<CpStarInfo> CpSlottedStars { get; } = new List<CpStarInfo>();

        public int RidingSpeed { get; set; }
        public int RidingMaxSpeed { get; set; }
        public int RidingStamina { get; set; }
        public int RidingMaxStamina { get; set; }
        public int RidingCapacity { get; set; }
        public int RidingMaxCapacity { get; set; }
        public bool RidingReadyToTrain { get; set; }
        public long RidingNextTrainTimestamp { get; set; }

        public Dictionary<string, int> CraftingSkills { get; } = new Dictionary<string, int>(StringComparer.Ordinal);
        public List<TraitResearchEntry> ResearchingTraits { get; } = new List<TraitResearchEntry>();
        public int KnownTraitsTotal { get; set; }
        public long EnlightenedPool { get; set; }
        public string PvpCampaignName { get; set; } = string.Empty;
        public int PvpRewardTier { get; set; }
        public int PvpNextTierProgress { get; set; }
        public int PvpNextTierTotal { get; set; }
        public List<SkillLineEntry> SkillLines { get; } = new List<SkillLineEntry>();
        public List<ArmoryBuildEntry> ArmoryBuilds { get; } = new List<ArmoryBuildEntry>();
        public List<CompanionEntry> CompanionRecords { get; } = new List<CompanionEntry>();
        public string PvpCampaignDisplay => string.IsNullOrEmpty(PvpCampaignName)
            ? "Unassigned"
            : PvpRewardTier > 0 ? $"{PvpCampaignName} (Tier {PvpRewardTier})" : PvpCampaignName;
        public int MotifsKnownCount { get; set; }
        public int RecipesCount { get; set; }
        public int FurnishingPlansCount { get; set; }
        public int WornCount { get; set; }
        public int BackpackCount { get; set; }
        public long LastSeen { get; set; }
        public string LastSeenText { get; set; } = string.Empty;

        public string LevelDisplay => Level >= 50 && ChampionPoints > 0
            ? $"Lv 50 · CP {ChampionPoints:N0}"
            : $"Lv {Level}";

        public string BagDisplay => $"{BagUsed} / {BagTotal}";
        public string RidingDisplay => $"{RidingSpeed}/{RidingMaxSpeed} · {RidingStamina}/{RidingMaxStamina} · {RidingCapacity}/{RidingMaxCapacity}";
    }

    public sealed class CollectibleEntry
    {
        public string UniqueId { get; set; } = string.Empty;
        public long Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public int CategoryType { get; set; }
        public string CategoryTypeName { get; set; } = string.Empty;
        public CollectibleBucket Bucket { get; set; }
        public string Nickname { get; set; } = string.Empty;
        public bool IsFavorite { get; set; }
        public bool IsActive { get; set; }
        public string Hint { get; set; } = string.Empty;
        public bool IsPrimary { get; set; }
        public string Zone { get; set; } = string.Empty;
        public string Tier { get; set; } = string.Empty;
        public int PriorityRank { get; set; }
        public int PlacedFurnishingCount { get; set; }
        public int PlacementLimit { get; set; }
        public string LimitBreakdownText { get; set; } = string.Empty;
        public bool HasPlacementData => PlacementLimit > 0 || PlacedFurnishingCount > 0;
        public string PlacementBudgetText => PlacementLimit > 0
            ? $"{PlacedFurnishingCount:N0} / {PlacementLimit:N0} slots"
            : (PlacedFurnishingCount > 0 ? $"{PlacedFurnishingCount:N0} placed" : string.Empty);
        public string Server { get; set; } = string.Empty;
        public string Account { get; set; } = string.Empty;
    }

    public sealed class AntiquityLeadEntry
    {
        public string UniqueId { get; set; } = string.Empty;
        public long Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Zone { get; set; } = string.Empty;
        public string Difficulty { get; set; } = string.Empty;
        public int DifficultyRank { get; set; }
        public int NumRecovered { get; set; }
        public long ExpiresAt { get; set; }
        public double DaysLeft { get; set; }
        public string Urgency { get; set; } = "Safe";
        public string TimeRemainingText { get; set; } = string.Empty;
        public string Server { get; set; } = string.Empty;
        public string Account { get; set; } = string.Empty;
    }

    public sealed class RecipeEntry
    {
        public string Name { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public long ResultItemId { get; set; }
        public string Station { get; set; } = string.Empty;
        public bool IsFurnishingPlan { get; set; }
        public string TypeLabel => IsFurnishingPlan ? "Furnishing Plan" : "Provisioning";
        public List<string> KnownByCharacters { get; } = new List<string>();
        public string KnownByDisplay => string.Join(", ", KnownByCharacters);
        public double TtcUnitPrice { get; set; }
        public string TtcPriceLabel => TtcUnitPrice > 0 ? $"{TtcUnitPrice:N0} g" : "—";
        public string Server { get; set; } = string.Empty;
        public string Account { get; set; } = string.Empty;
    }

    public sealed class MotifChapterStatus
    {
        public string Name { get; set; } = string.Empty;
        public string ShortCode { get; set; } = string.Empty;
        public bool IsKnown { get; set; }
    }

    public sealed class MotifEntry
    {
        private static readonly (string Name, string ShortCode, string[] Aliases)[] CanonicalChapters =
        {
            ("Axes", "AX", new[] { "axes", "axe" }),
            ("Belts", "BE", new[] { "belts", "belt", "waist" }),
            ("Boots", "BO", new[] { "boots", "boot", "feet", "sabatons" }),
            ("Bows", "BW", new[] { "bows", "bow" }),
            ("Chests", "CH", new[] { "chests", "chest", "cuirass", "jack", "robe" }),
            ("Daggers", "DA", new[] { "daggers", "dagger" }),
            ("Gloves", "GL", new[] { "gloves", "glove", "hands", "gauntlets" }),
            ("Helmets", "HE", new[] { "helmets", "helmet", "head", "heads", "hat" }),
            ("Legs", "LE", new[] { "legs", "leg", "greaves", "guards", "breeches" }),
            ("Maces", "MA", new[] { "maces", "mace", "hammers", "hammer" }),
            ("Shields", "SH", new[] { "shields", "shield" }),
            ("Shoulders", "SO", new[] { "shoulders", "shoulder", "pauldrons" }),
            ("Staves", "ST", new[] { "staves", "staff" }),
            ("Swords", "SW", new[] { "swords", "sword", "greatswords", "greatsword" }),
        };

        private List<MotifChapterStatus>? _chapterChecklist;

        public string Name { get; set; } = string.Empty;
        public int KnownCount { get; set; }
        public int TotalChapters { get; set; }
        public bool IsComplete => TotalChapters > 0 && KnownCount >= TotalChapters;
        public double CompletionPercent => TotalChapters > 0
            ? Math.Min(100.0, Math.Round((KnownCount * 100.0) / TotalChapters, 1))
            : (IsComplete ? 100.0 : 0.0);
        public string AccentColor => IsComplete ? "#3FB950" : "#C89B3C";
        public string ProgressDisplay => TotalChapters > 0 ? $"{KnownCount}/{TotalChapters}" : $"{KnownCount}";
        public List<string> KnownChapters { get; } = new List<string>();
        public List<string> KnownByCharacters { get; } = new List<string>();
        public string KnownByDisplay => string.Join(", ", KnownByCharacters);
        public string Server { get; set; } = string.Empty;
        public string Account { get; set; } = string.Empty;

        public IReadOnlyList<MotifChapterStatus> ChapterChecklist
        {
            get
            {
                if (_chapterChecklist == null)
                    RefreshChapterChecklist();
                return _chapterChecklist!;
            }
        }

        public string MissingChaptersDisplay
        {
            get
            {
                if (IsComplete || ChapterChecklist.All(c => c.IsKnown))
                    return "All 14 chapters mastered";
                var missing = ChapterChecklist.Where(c => !c.IsKnown).Select(c => c.Name).ToList();
                return missing.Count == 0
                    ? "All 14 chapters mastered"
                    : "Missing: " + string.Join(", ", missing);
            }
        }

        public void RefreshChapterChecklist()
        {
            bool allKnown = IsComplete || KnownChapters.Any(c =>
                string.Equals(c?.Trim(), "ALL", StringComparison.OrdinalIgnoreCase));

            var normalizedKnown = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string raw in KnownChapters)
            {
                if (!string.IsNullOrWhiteSpace(raw))
                    normalizedKnown.Add(raw.Trim());
            }

            var list = new List<MotifChapterStatus>(CanonicalChapters.Length);
            int matchedCount = 0;
            foreach (var (chapName, shortCode, aliases) in CanonicalChapters)
            {
                bool known = allKnown ||
                             normalizedKnown.Contains(chapName) ||
                             aliases.Any(a => normalizedKnown.Contains(a));
                if (known) matchedCount++;
                list.Add(new MotifChapterStatus
                {
                    Name = chapName,
                    ShortCode = shortCode,
                    IsKnown = known,
                });
            }

            if (!allKnown && matchedCount > KnownCount && (TotalChapters <= 0 || TotalChapters >= 14))
                KnownCount = matchedCount;

            _chapterChecklist = list;
        }
    }

    public sealed class AchievementCategorySummary
    {
        public string Name { get; set; } = string.Empty;
        public int EarnedPoints { get; set; }
        public int TotalPoints { get; set; }
        public int CompletedCount { get; set; }
        public int TotalCount { get; set; }
        public double Percent => TotalPoints > 0 ? Math.Round((EarnedPoints * 100.0) / TotalPoints, 1) : 0.0;
        public string Server { get; set; } = string.Empty;
        public string Account { get; set; } = string.Empty;
    }

    public sealed class CompletedAchievementEntry
    {
        public long Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public string SubCategory { get; set; } = string.Empty;
        public int Points { get; set; }
        public string Description { get; set; } = string.Empty;
        public string Date { get; set; } = string.Empty;
        public string Time { get; set; } = string.Empty;
        public string Server { get; set; } = string.Empty;
        public string Account { get; set; } = string.Empty;
    }

    public sealed class TitleEntry
    {
        public int Index { get; set; }
        public string Name { get; set; } = string.Empty;
        public bool IsCurrent { get; set; }
        public string Server { get; set; } = string.Empty;
        public string Account { get; set; } = string.Empty;
    }

    public sealed class SetBonusEntry
    {
        public int PiecesRequired { get; set; }
        public string Description { get; set; } = string.Empty;
        public bool IsPerfected { get; set; }
        public string PieceBadge => PiecesRequired > 0
            ? (IsPerfected ? $"({PiecesRequired} items · Perfected)" : $"({PiecesRequired} items)")
            : (IsPerfected ? "Perfected" : "Bonus");
        public string AccentColor => IsPerfected ? "#DFB452" : "#3FB950";
    }

    public sealed class SetCollectionEntry
    {
        public string UniqueId { get; set; } = string.Empty;
        public long Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public int UnlockedPieces { get; set; }
        public int TotalPieces { get; set; }
        public bool IsComplete { get; set; }
        public double CompletionPercent => TotalPieces > 0 ? Math.Round((UnlockedPieces * 100.0) / TotalPieces, 1) : 0.0;
        public string ProgressText => $"{UnlockedPieces} / {TotalPieces}";
        public int ReconstructCost => TotalPieces <= 0
            ? 75
            : Math.Max(25, (int)Math.Round(75.0 - (Math.Min(UnlockedPieces, TotalPieces) / (double)TotalPieces) * 50.0));
        public string ReconstructCostDisplay => $"{ReconstructCost} tc";
        public List<SetBonusEntry> Bonuses { get; } = new List<SetBonusEntry>();
        public bool HasBonuses => Bonuses.Count > 0;
        public string BonusesSummary => HasBonuses
            ? string.Join(" | ", Bonuses.Select(b => $"{b.PieceBadge} {b.Description}"))
            : string.Empty;
        public string Server { get; set; } = string.Empty;
        public string Account { get; set; } = string.Empty;
    }

    public sealed class LorebookCollectionEntry
    {
        public string UniqueId { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public int KnownCount { get; set; }
        public int TotalCount { get; set; }
        public string BestCharacterName { get; set; } = string.Empty;
        public double CompletionPercent => TotalCount > 0 ? Math.Round((KnownCount * 100.0) / TotalCount, 1) : 0.0;
        public string ProgressText => $"{KnownCount} / {TotalCount}";
        public string Server { get; set; } = string.Empty;
        public string Account { get; set; } = string.Empty;
    }

    public sealed class AntiquityCodexEntry
    {
        public string UniqueId { get; set; } = string.Empty;
        public long Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Zone { get; set; } = string.Empty;
        public string Difficulty { get; set; } = string.Empty;
        public int DifficultyRank { get; set; }
        public string SetName { get; set; } = string.Empty;
        public int NumRecovered { get; set; }
        public int LoreAcquired { get; set; }
        public int LoreTotal { get; set; }
        public bool HasActiveLead { get; set; }
        public bool IsDiscovered => NumRecovered > 0 || LoreAcquired > 0 || HasActiveLead;
        public bool IsMastered => (LoreTotal > 0 && LoreAcquired >= LoreTotal) || (LoreTotal == 0 && NumRecovered >= 3);
        public string LoreProgressText => $"{LoreAcquired} / {LoreTotal}";
        public string AccentColor { get; set; } = "#C89B3C";
        public string Server { get; set; } = string.Empty;
        public string Account { get; set; } = string.Empty;
    }

    public sealed class InProgressAchievementEntry
    {
        public long Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public string SubCategory { get; set; } = string.Empty;
        public int Points { get; set; }
        public string Description { get; set; } = string.Empty;
        public int Current { get; set; }
        public int Required { get; set; }
        public int Percent { get; set; }
        public string ProgressText => $"{Current:N0} / {Required:N0} ({Percent}%)";
        public string Server { get; set; } = string.Empty;
        public string Account { get; set; } = string.Empty;
    }

    public sealed class VaultMetrics
    {
        public int VisibleItemStackCount { get; set; }
        public long TotalItemUnits { get; set; }
        public double TotalTtcGoldValue { get; set; }
        public double GuildBankTtcGoldValue { get; set; }
        public long TotalCurrencyGold { get; set; }
        public long TotalAlliancePoints { get; set; }
        public long TotalTelVar { get; set; }
        public long TotalTransmuteCrystals { get; set; }
        public long TotalWritVouchers { get; set; }
        public int CharacterCount { get; set; }
        public int HouseCount { get; set; }
        public int MountCount { get; set; }
        public int PetCount { get; set; }
        public int CollectibleCount { get; set; }
        public int LeadCount { get; set; }
        public long FurnishingUnits { get; set; }
        public long PlacedFurnishingUnits { get; set; }
        public int AchievementPointsEarned { get; set; }
        public int AchievementPointsTotal { get; set; }
        public int SetPiecesUnlocked { get; set; }
        public int SetPiecesTotal { get; set; }
        public int CompletedSetsCount { get; set; }
        public int TotalSetsCount { get; set; }
        public int LorebooksKnown { get; set; }
        public int LorebooksTotal { get; set; }
        public int CodexMasteredCount { get; set; }
        public int CodexStartedCount { get; set; }
        public int CodexTotalCount { get; set; }
        public int InProgressAchievementsCount { get; set; }
        public long TotalPlaytimeSeconds { get; set; }
        public int TitleCount { get; set; }
        public int AccountTributeRank { get; set; }
        public string AccountTributeRankName { get; set; } = string.Empty;
        public int ActiveListingCount { get; set; }
        public long ActiveListedGold { get; set; }
        public int ExpiringListingsCount { get; set; }
        public long TotalTradeBars { get; set; }
        public long TotalTomePoints { get; set; }
        public long TotalTomeTokens { get; set; }
        public long TotalTomeChallengeRerolls { get; set; }
        public long TotalArchivalFortunes { get; set; }
        public long TotalCrowns { get; set; }
        public long TotalInboxGold { get; set; }
        public int TotalMailCount { get; set; }
        public int SurveysAndMapsCount { get; set; }

        public Dictionary<string, double> QualityDistribution { get; } = new Dictionary<string, double>(StringComparer.Ordinal);
        public Dictionary<string, double> LocationDistribution { get; } = new Dictionary<string, double>(StringComparer.Ordinal);
    }

    public sealed class SeasonTomeEntry
    {
        public string UniqueId { get; set; } = string.Empty;
        public long TomeId { get; set; }
        public string Name { get; set; } = string.Empty;
        public long EndTime { get; set; }
        public string TimeRemainingText { get; set; } = "—";
        public int BaseTiers { get; set; }
        public int BonusTiers { get; set; }
        public int TotalTiers { get; set; }
        public bool IsPremiumOwned { get; set; }
        public int FeaturedCount { get; set; }
        public int TotalRewardsCount { get; set; }
        public int ClaimedRewardsCount { get; set; }
        public long ScannedAt { get; set; }
        public string Server { get; set; } = string.Empty;
        public string Account { get; set; } = string.Empty;

        public string TiersDisplay => BonusTiers > 0 ? $"{BaseTiers} base + {BonusTiers} bonus" : $"{TotalTiers} tiers";
        public string TrackOwnershipDisplay => IsPremiumOwned ? "Premium Unlocked" : "Free Track";
        public string ProgressDisplay => ClaimedRewardsCount > 0
            ? $"{ClaimedRewardsCount} / {TotalRewardsCount} claimed"
            : $"{TotalRewardsCount} rewards";
        public string AccentColor => IsPremiumOwned ? "#DFB452" : "#3FB950";
    }

    public sealed class SeasonTomeRewardEntry
    {
        public string UniqueId { get; set; } = string.Empty;
        public long TomeId { get; set; }
        public string TomeName { get; set; } = string.Empty;
        public int Tier { get; set; }
        public string Track { get; set; } = "Primary";
        public bool IsBonusTier { get; set; }
        public bool IsFeatured { get; set; }
        public bool IsRepeatable { get; set; }
        public long RewardId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string RewardType { get; set; } = "Reward";
        public int Quantity { get; set; } = 1;
        public int Quality { get; set; } = 1;
        public string QualityName { get; set; } = "Normal";
        public string QualityColor { get; set; } = "#E6EDF3";
        public long TierCostTp { get; set; }
        public long RewardCost { get; set; }
        public bool IsClaimed { get; set; }
        public bool IsUnlocked { get; set; }
        public string Server { get; set; } = string.Empty;
        public string Account { get; set; } = string.Empty;

        public string TierDisplay => IsBonusTier ? $"Tier {Tier} ★" : $"Tier {Tier}";
        public string TrackDisplay => string.Equals(Track, "Secondary", StringComparison.OrdinalIgnoreCase) ? "Premium" : "Free";
        public string TrackColor => string.Equals(Track, "Secondary", StringComparison.OrdinalIgnoreCase) ? "#DFB452" : "#3FB950";
        public string QuantityDisplay => Quantity > 1 ? $"×{Quantity:N0}" : "1";
        public string TierCostDisplay => TierCostTp > 0 ? $"{TierCostTp:N0} TP" : "—";
        public string RewardCostDisplay => RewardCost > 0 ? $"{RewardCost:N0} Tokens" : "Free";
        public string StatusDisplay => IsClaimed ? "Claimed" : IsUnlocked ? "Ready to Claim" : "Available";
        public string StatusColor => IsClaimed ? "#3FB950" : IsUnlocked ? "#DFB452" : "#9AA5B8";
        public string FeaturedBadge => IsFeatured ? "★ Featured" : (IsBonusTier ? "Bonus Tier" : string.Empty);
    }

    public sealed class GuildStoreSummary
    {
        public string UniqueId { get; set; } = string.Empty;
        public string Server { get; set; } = string.Empty;
        public string Account { get; set; } = string.Empty;
        public long GuildId { get; set; }
        public string GuildName { get; set; } = string.Empty;
        public string KioskName { get; set; } = string.Empty;
        public int MemberCount { get; set; }
        public int UsedSlots { get; set; }
        public int MaxSlots { get; set; } = 30;
        public long ScannedAt { get; set; }
        public string ScannedAtText { get; set; } = string.Empty;
        public long TotalListedValue { get; set; }
        public double TotalTtcValue { get; set; }
        public long NetProceedsAfterCut => (long)Math.Round(TotalListedValue * 0.93, 0);
        public int ExpiringSoonCount { get; set; }
        public int OverpricedCount { get; set; }
        public int UnderpricedCount { get; set; }

        public string KioskDisplay => string.IsNullOrWhiteSpace(KioskName) ? "No Trader Kiosk" : KioskName;
        public string SlotsDisplay => $"{UsedSlots} / {(MaxSlots > 0 ? MaxSlots : 30)}";
        public double SlotFillPercent => MaxSlots > 0 ? Math.Min(100.0, Math.Round((UsedSlots * 100.0) / MaxSlots, 1)) : 0.0;
        public string TotalListedDisplay => TotalListedValue > 0 ? $"{TotalListedValue:N0} g" : "0 g";
        public string AccentColor => string.IsNullOrWhiteSpace(KioskName) ? "#647084" : "#C89B3C";
    }

    public sealed class GuildListingEntry
    {
        public string UniqueId { get; set; } = string.Empty;
        public string Server { get; set; } = string.Empty;
        public string Account { get; set; } = string.Empty;
        public long GuildId { get; set; }
        public string GuildName { get; set; } = string.Empty;
        public string KioskName { get; set; } = string.Empty;
        public int SlotIndex { get; set; }
        public long ItemId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Link { get; set; } = string.Empty;
        public int Quality { get; set; } = 1;
        public string QualityName { get; set; } = "Normal";
        public string QualityColor { get; set; } = "#FFFFFF";
        public int SpecializedItemType { get; set; }
        public string Category { get; set; } = string.Empty;
        public int StackCount { get; set; } = 1;
        public long UnitPrice { get; set; }
        public long TotalPrice { get; set; }
        public long ScannedAt { get; set; }
        public long ExpiresAt { get; set; }
        public double HoursRemaining { get; set; }
        public string TimeRemainingText { get; set; } = string.Empty;
        public string Urgency { get; set; } = "Active";

        public double TtcSuggestedUnit { get; set; }
        public double TtcAvgUnit { get; set; }
        public double TtcMinUnit { get; set; }
        public double? TtcTrendPct { get; set; }
        public int TtcListingsCount { get; set; }
        public double TtcRefUnit => TtcSuggestedUnit > 0 ? TtcSuggestedUnit : TtcAvgUnit;
        public double PriceDeltaPct { get; set; }
        public bool HasTtcRef => TtcRefUnit > 0;
        public string PriceStatus { get; set; } = "No TTC";
        public string PriceStatusColor { get; set; } = "#9AA5B8";
        public long EstimatedNetGold => (long)Math.Round(TotalPrice * 0.93, 0);

        public string UnitPriceDisplay => UnitPrice > 0 ? $"{UnitPrice:N0} g" : "—";
        public string TotalPriceDisplay => TotalPrice > 0 ? $"{TotalPrice:N0} g" : "—";
        public string EstimatedNetDisplay => EstimatedNetGold > 0 ? $"{EstimatedNetGold:N0} g" : "—";
        public string TtcRefDisplay => TtcRefUnit > 0 ? $"{TtcRefUnit:N0} g" : "—";
        public string PriceDeltaDisplay => HasTtcRef
            ? (PriceDeltaPct >= 0 ? $"+{PriceDeltaPct:0}%" : $"{PriceDeltaPct:0}%")
            : "—";
        public string UrgencyColor => Urgency == "Expired" ? "#F85149" : Urgency == "Expiring" ? "#D29922" : "#3FB950";
    }

    public sealed class TtcPriceResult
    {
        public long ItemId { get; set; }
        public int MatchedQuality { get; set; }
        public double AvgPrice { get; set; }
        public double SuggestedPrice { get; set; }
        public double SalesAvg { get; set; }
        public double UnitPrice { get; set; }
        public double MinPrice { get; set; }
        public double MaxPrice { get; set; }
        public double? TrendPct { get; set; }
        public int ListingsCount { get; set; }
        public int SalesEntries { get; set; }
    }

    public sealed class AlmanacVault
    {
        public List<AccountSummary> Accounts { get; } = new List<AccountSummary>();
        public List<CharacterProfile> Characters { get; } = new List<CharacterProfile>();
        public List<CatalogItem> Items { get; } = new List<CatalogItem>();
        public List<CollectibleEntry> Houses { get; } = new List<CollectibleEntry>();
        public List<CollectibleEntry> Mounts { get; } = new List<CollectibleEntry>();
        public List<CollectibleEntry> Pets { get; } = new List<CollectibleEntry>();
        public List<CollectibleEntry> Collectibles { get; } = new List<CollectibleEntry>();
        public List<CollectibleEntry> OutfitStyles { get; } = new List<CollectibleEntry>();
        public List<AntiquityLeadEntry> Antiquities { get; } = new List<AntiquityLeadEntry>();
        public List<CatalogItem> Furnishings { get; } = new List<CatalogItem>();
        public List<CatalogItem> PlacedFurnishings { get; } = new List<CatalogItem>();
        public List<RecipeEntry> Recipes { get; } = new List<RecipeEntry>();
        public List<MotifEntry> Motifs { get; } = new List<MotifEntry>();
        public List<TraitResearchEntry> Traits { get; } = new List<TraitResearchEntry>();
        public List<AchievementCategorySummary> AchievementCategories { get; } = new List<AchievementCategorySummary>();
        public List<CompletedAchievementEntry> Achievements { get; } = new List<CompletedAchievementEntry>();
        public List<InProgressAchievementEntry> InProgressAchievements { get; } = new List<InProgressAchievementEntry>();
        public List<TitleEntry> Titles { get; } = new List<TitleEntry>();
        public List<SetCollectionEntry> SetCollections { get; } = new List<SetCollectionEntry>();
        public List<LorebookCollectionEntry> LorebookCollections { get; } = new List<LorebookCollectionEntry>();
        public List<AntiquityCodexEntry> AntiquityCodex { get; } = new List<AntiquityCodexEntry>();
        public List<GuildStoreSummary> GuildStores { get; } = new List<GuildStoreSummary>();
        public List<GuildListingEntry> GuildListings { get; } = new List<GuildListingEntry>();
        public List<SeasonTomeEntry> SeasonTomes { get; } = new List<SeasonTomeEntry>();
        public List<SeasonTomeRewardEntry> SeasonTomeRewards { get; } = new List<SeasonTomeRewardEntry>();
        public List<ZoneCompletionEntry> ZoneCompletions { get; } = new List<ZoneCompletionEntry>();
        public List<CadwellZoneEntry> CadwellZones { get; } = new List<CadwellZoneEntry>();
        public List<SurveyAndMapEntry> SurveysAndMaps { get; } = new List<SurveyAndMapEntry>();
        public List<CompanionEntry> Companions { get; } = new List<CompanionEntry>();
        public List<SkillLineEntry> SkillLines { get; } = new List<SkillLineEntry>();
        public List<ArmoryBuildEntry> ArmoryBuilds { get; } = new List<ArmoryBuildEntry>();
        public List<ScribingEntry> ScribingEntries { get; } = new List<ScribingEntry>();
        public List<TimedActivityEntry> Endeavors { get; } = new List<TimedActivityEntry>();
        public List<GoldenPursuitEntry> GoldenPursuits { get; } = new List<GoldenPursuitEntry>();
        public List<DailyLoginRewardEntry> DailyLoginRewards { get; } = new List<DailyLoginRewardEntry>();
        public List<InfiniteArchiveSummary> InfiniteArchiveStats { get; } = new List<InfiniteArchiveSummary>();
        public List<MailItemEntry> MailItems { get; } = new List<MailItemEntry>();

        public IReadOnlyList<AccountCatalogEntry> SourceEntries { get; set; } = Array.Empty<AccountCatalogEntry>();
        public long LatestScanTimestamp { get; set; }
        public bool TtcLoaded { get; set; }
        public long TtcTimestamp { get; set; }

        public VaultMetrics ComputeMetrics(bool includeGuildBanks, ISet<string>? hiddenIds, string? serverAccountFilter = null)
        {
            var m = new VaultMetrics();

            bool MatchScope(string srv, string acc)
            {
                if (string.IsNullOrEmpty(serverAccountFilter) || serverAccountFilter == "All Accounts")
                    return true;
                string label = string.IsNullOrEmpty(srv) || srv == "Default" ? acc : $"{acc} ({srv})";
                return string.Equals(label, serverAccountFilter, StringComparison.Ordinal);
            }

            foreach (var acc in Accounts)
            {
                if (!MatchScope(acc.Server, acc.Account)) continue;
                m.TotalCurrencyGold += acc.TotalGold;
                m.TotalAlliancePoints += acc.BankAlliancePoints;
                m.TotalTelVar += acc.BankTelVar;
                m.TotalTransmuteCrystals += acc.TransmuteCrystals;
                m.TotalWritVouchers += acc.BankWritVouchers;
                m.TotalTradeBars += acc.TradeBars;
                m.TotalTomePoints += acc.TomePoints;
                m.TotalTomeTokens += acc.TomeTokens;
                m.TotalTomeChallengeRerolls += acc.TomeChallengeRerolls;
                m.TotalArchivalFortunes += acc.ArchivalFortunes;
                m.TotalCrowns += acc.Crowns;
                m.TotalInboxGold += acc.InboxGoldTotal;
                m.AchievementPointsEarned += acc.AchievementEarnedPoints;
                m.AchievementPointsTotal += acc.AchievementTotalPoints;
                m.TotalPlaytimeSeconds += acc.TotalPlaytimeSeconds;
                m.SetPiecesUnlocked += acc.SetPiecesUnlocked;
                m.SetPiecesTotal += acc.SetPiecesTotal;
                m.CompletedSetsCount += acc.CompletedSetsCount;
                m.TotalSetsCount += acc.TotalSetsCount;
                m.LorebooksKnown += acc.LorebooksKnownHighWater;
                m.LorebooksTotal += acc.LorebooksTotal;
                m.CodexMasteredCount += acc.CodexEntriesMastered;
                m.CodexStartedCount += acc.CodexEntriesStarted;
                m.CodexTotalCount += acc.CodexEntriesTotal;
                if (acc.TributeRank > m.AccountTributeRank)
                {
                    m.AccountTributeRank = acc.TributeRank;
                    m.AccountTributeRankName = acc.TributeRankName;
                }
            }

            foreach (var ch in Characters)
            {
                if (!MatchScope(ch.Server, ch.Account)) continue;
                m.CharacterCount++;
                m.TotalAlliancePoints += ch.AlliancePoints;
                m.TotalTelVar += ch.TelVar;
                m.TotalWritVouchers += ch.WritVouchers;
            }

            foreach (var item in Items)
            {
                if (!MatchScope(item.Server, item.Account)) continue;
                if (hiddenIds != null && hiddenIds.Contains(item.UniqueId)) continue;

                if (item.IsGuildBank)
                {
                    m.GuildBankTtcGoldValue += item.TtcTotalPrice;
                    if (!includeGuildBanks) continue;
                }

                m.VisibleItemStackCount++;
                m.TotalItemUnits += item.Count;
                m.TotalTtcGoldValue += item.TtcTotalPrice;
                if (item.IsFurnishing)
                    m.FurnishingUnits += item.Count;

                m.QualityDistribution.TryGetValue(item.QualityName, out double qCur);
                m.QualityDistribution[item.QualityName] = qCur + 1;

                string grp = string.IsNullOrEmpty(item.LocationGroup) ? item.Location : item.LocationGroup;
                m.LocationDistribution.TryGetValue(grp, out double lCur);
                m.LocationDistribution[grp] = lCur + (item.TtcTotalPrice > 0 ? item.TtcTotalPrice : item.Count);
            }

            m.HouseCount = Houses.Count(x => MatchScope(x.Server, x.Account) && (hiddenIds == null || !hiddenIds.Contains(x.UniqueId)));
            m.MountCount = Mounts.Count(x => MatchScope(x.Server, x.Account) && (hiddenIds == null || !hiddenIds.Contains(x.UniqueId)));
            m.PetCount = Pets.Count(x => MatchScope(x.Server, x.Account) && (hiddenIds == null || !hiddenIds.Contains(x.UniqueId)));
            m.CollectibleCount = Collectibles.Count(x => MatchScope(x.Server, x.Account) && (hiddenIds == null || !hiddenIds.Contains(x.UniqueId)));
            m.LeadCount = Antiquities.Count(x => MatchScope(x.Server, x.Account) && (hiddenIds == null || !hiddenIds.Contains(x.UniqueId)));
            m.PlacedFurnishingUnits = PlacedFurnishings
                .Where(x => MatchScope(x.Server, x.Account) && (hiddenIds == null || !hiddenIds.Contains(x.UniqueId)))
                .Sum(x => (long)x.Count);
            m.InProgressAchievementsCount = InProgressAchievements.Count(x => MatchScope(x.Server, x.Account));
            m.TitleCount = Titles.Count(x => MatchScope(x.Server, x.Account));
            m.SurveysAndMapsCount = SurveysAndMaps
                .Where(s => MatchScope(s.Server, s.Account) && (!s.IsGuildBank || includeGuildBanks))
                .Sum(s => s.Count);
            m.TotalMailCount = MailItems.Count(x => MatchScope(x.Server, x.Account));

            foreach (var listing in GuildListings)
            {
                if (!MatchScope(listing.Server, listing.Account)) continue;
                if (hiddenIds != null && hiddenIds.Contains(listing.UniqueId)) continue;
                m.ActiveListingCount++;
                m.ActiveListedGold += listing.TotalPrice;
                if (listing.Urgency == "Expiring" || listing.Urgency == "Expired")
                    m.ExpiringListingsCount++;
            }

            return m;
        }
    }

    public sealed class SkillLineEntry
    {
        public string UniqueId { get; set; } = string.Empty;
        public string Character { get; set; } = string.Empty;
        public string TypeName { get; set; } = string.Empty;
        public long SkillLineId { get; set; }
        public string Name { get; set; } = string.Empty;
        public int Rank { get; set; }
        public bool IsActive { get; set; }
        public string StatusText => IsActive ? "Active" : "Unlocked";
        public string Server { get; set; } = string.Empty;
        public string Account { get; set; } = string.Empty;
    }

    public sealed class ArmoryBuildEntry
    {
        public string UniqueId { get; set; } = string.Empty;
        public string Character { get; set; } = string.Empty;
        public int BuildIndex { get; set; }
        public string Name { get; set; } = string.Empty;
        public int SkillPointsSpent { get; set; }
        public string Mundus { get; set; } = string.Empty;
        public int EquippedCount { get; set; }
        public string SetsSummary { get; set; } = string.Empty;
        public string Server { get; set; } = string.Empty;
        public string Account { get; set; } = string.Empty;
    }

    public sealed class CompanionEntry
    {
        public string UniqueId { get; set; } = string.Empty;
        public long CompanionId { get; set; }
        public long CollectibleId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Character { get; set; } = string.Empty;
        public int Level { get; set; }
        public long CurrentXp { get; set; }
        public int Rapport { get; set; }
        public bool IsActive { get; set; }
        public bool IsUnlocked { get; set; } = true;
        public string Nickname { get; set; } = string.Empty;
        public string LevelDisplay => Level > 0 ? $"Lv {Level}" : "Unlocked";
        public string RapportDisplay => Level > 0 || Rapport != 0 ? Rapport.ToString("N0", CultureInfo.InvariantCulture) : "Not summoned yet";
        public string AccentColor => Level >= 20 ? "#3FB950" : (Level > 0 ? "#C89B3C" : "#9AA5B8");
        public string Server { get; set; } = string.Empty;
        public string Account { get; set; } = string.Empty;
    }

    public sealed class ZoneCompletionEntry
    {
        public string UniqueId { get; set; } = string.Empty;
        public long ZoneId { get; set; }
        public string ZoneName { get; set; } = string.Empty;
        public int StoryDone { get; set; }
        public int StoryTotal { get; set; }
        public int WayshrinesDone { get; set; }
        public int WayshrinesTotal { get; set; }
        public int DelvesDone { get; set; }
        public int DelvesTotal { get; set; }
        public int PublicDungeonsDone { get; set; }
        public int PublicDungeonsTotal { get; set; }
        public int WorldEventsDone { get; set; }
        public int WorldEventsTotal { get; set; }
        public int WorldBossesDone { get; set; }
        public int WorldBossesTotal { get; set; }
        public int SkyshardsDone { get; set; }
        public int SkyshardsTotal { get; set; }
        public int LorebooksDone { get; set; }
        public int LorebooksTotal { get; set; }
        public string BestCharacterName { get; set; } = string.Empty;
        public string Server { get; set; } = string.Empty;
        public string Account { get; set; } = string.Empty;

        public int CompletedActivities => StoryDone + WayshrinesDone + DelvesDone + PublicDungeonsDone + WorldEventsDone + WorldBossesDone + SkyshardsDone + LorebooksDone;
        public int TotalActivities => StoryTotal + WayshrinesTotal + DelvesTotal + PublicDungeonsTotal + WorldEventsTotal + WorldBossesTotal + SkyshardsTotal + LorebooksTotal;
        public double CompletionPercent => TotalActivities > 0 ? Math.Round(CompletedActivities * 100.0 / TotalActivities, 1) : 0.0;
        public string StoryDisplay => StoryTotal > 0 ? $"{StoryDone}/{StoryTotal}" : "—";
        public string SkyshardsDisplay => SkyshardsTotal > 0 ? $"{SkyshardsDone}/{SkyshardsTotal}" : "—";
        public string WayshrinesDisplay => WayshrinesTotal > 0 ? $"{WayshrinesDone}/{WayshrinesTotal}" : "—";
        public string DelvesDisplay => DelvesTotal > 0 ? $"{DelvesDone}/{DelvesTotal}" : "—";
        public string BossesDisplay => WorldBossesTotal > 0 ? $"{WorldBossesDone}/{WorldBossesTotal}" : "—";
        public string OverallDisplay => TotalActivities > 0 ? $"{CompletedActivities}/{TotalActivities} ({CompletionPercent:0.0}%)" : "—";
    }

    public sealed class CadwellZoneEntry
    {
        public string UniqueId { get; set; } = string.Empty;
        public string Tier { get; set; } = string.Empty;
        public string ZoneName { get; set; } = string.Empty;
        public int Done { get; set; }
        public int Total { get; set; }
        public string BestCharacterName { get; set; } = string.Empty;
        public double Percent => Total > 0 ? Math.Round(Done * 100.0 / Total, 1) : 0.0;
        public string ProgressDisplay => $"{Done} / {Total} ({Percent:0.0}%)";
        public string Server { get; set; } = string.Empty;
        public string Account { get; set; } = string.Empty;
    }

    public sealed class SurveyAndMapEntry
    {
        public string UniqueId { get; set; } = string.Empty;
        public long ItemId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Kind { get; set; } = string.Empty;
        public bool IsSurvey { get; set; }
        public string CategoryGroup => IsSurvey ? "Survey" : "Treasure Map";
        public string Zone { get; set; } = string.Empty;
        public string Location { get; set; } = string.Empty;
        public string Owner { get; set; } = string.Empty;
        public int Count { get; set; } = 1;
        public bool IsGuildBank { get; set; }
        public double TtcUnitPrice { get; set; }
        public double TtcTotalPrice { get; set; }
        public string Link { get; set; } = string.Empty;
        public string TtcTotalLabel => TtcTotalPrice > 0 ? $"{TtcTotalPrice:N0} g" : "—";
        public string Server { get; set; } = string.Empty;
        public string Account { get; set; } = string.Empty;
    }

    public sealed class ScribingEntry
    {
        public string UniqueId { get; set; } = string.Empty;
        public long Id { get; set; }
        public string EntryType { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string SlotOrSkillLine { get; set; } = string.Empty;
        public bool IsUnlocked { get; set; }
        public string StatusDisplay => IsUnlocked ? "Unlocked" : "Locked";
        public string StatusColor => IsUnlocked ? "#3FB950" : "#9AA5B8";
        public string Description { get; set; } = string.Empty;
        public string AcquireHint { get; set; } = string.Empty;
        public string Server { get; set; } = string.Empty;
        public string Account { get; set; } = string.Empty;
    }

    public sealed class TimedActivityEntry
    {
        public string UniqueId { get; set; } = string.Empty;
        public long Id { get; set; }
        public string Kind { get; set; } = "Daily";
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public int Progress { get; set; }
        public int MaxProgress { get; set; } = 1;
        public int RewardAmount { get; set; }
        public string TimeRemainingText { get; set; } = "—";
        public bool IsCompleted => MaxProgress > 0 && Progress >= MaxProgress;
        public string ProgressDisplay => $"{Progress} / {MaxProgress}";
        public string RewardDisplay => RewardAmount > 0 ? $"{RewardAmount} Seals" : "—";
        public string StatusColor => IsCompleted ? "#3FB950" : "#DFB452";
        public string Server { get; set; } = string.Empty;
        public string Account { get; set; } = string.Empty;
    }

    public sealed class GoldenPursuitEntry
    {
        public string UniqueId { get; set; } = string.Empty;
        public string CampaignName { get; set; } = string.Empty;
        public string ActivityName { get; set; } = string.Empty;
        public int Progress { get; set; }
        public int Threshold { get; set; } = 1;
        public bool IsComplete { get; set; }
        public bool IsClaimed { get; set; }
        public string RewardText { get; set; } = "—";
        public string TimeRemainingText { get; set; } = "—";
        public string ProgressDisplay => $"{Progress} / {Threshold}";
        public string StatusDisplay => IsClaimed ? "Claimed" : IsComplete ? "Complete" : "In Progress";
        public string StatusColor => IsClaimed ? "#3FB950" : IsComplete ? "#DFB452" : "#9AA5B8";
        public string Server { get; set; } = string.Empty;
        public string Account { get; set; } = string.Empty;
    }

    public sealed class DailyLoginRewardEntry
    {
        public string UniqueId { get; set; } = string.Empty;
        public int Month { get; set; }
        public int Day { get; set; }
        public string Name { get; set; } = string.Empty;
        public int Quantity { get; set; } = 1;
        public bool IsClaimed { get; set; }
        public bool IsClaimableNow { get; set; }
        public bool IsMilestone { get; set; }
        public string StatusDisplay => IsClaimed ? "Claimed" : IsClaimableNow ? "Claim Now" : "Upcoming";
        public string StatusColor => IsClaimed ? "#3FB950" : IsClaimableNow ? "#DFB452" : "#9AA5B8";
        public string Server { get; set; } = string.Empty;
        public string Account { get; set; } = string.Empty;
    }

    public sealed class InfiniteArchiveSummary
    {
        public string UniqueId { get; set; } = string.Empty;
        public long ArchivalFortunes { get; set; }
        public int Score { get; set; }
        public int Arc { get; set; }
        public int Cycle { get; set; }
        public int Stage { get; set; }
        public int AttemptsRemaining { get; set; }
        public bool InArchive { get; set; }
        public string ProgressionDisplay => Arc > 0 ? $"Arc {Arc} · Cycle {Cycle} · Stage {Stage}" : "Not in Archive";
        public string Server { get; set; } = string.Empty;
        public string Account { get; set; } = string.Empty;
    }

    public sealed class MailItemEntry
    {
        public string UniqueId { get; set; } = string.Empty;
        public string MailId { get; set; } = string.Empty;
        public string CharacterName { get; set; } = string.Empty;
        public string Sender { get; set; } = string.Empty;
        public string Subject { get; set; } = string.Empty;
        public bool IsUnread { get; set; }
        public bool FromSystem { get; set; }
        public bool IsReturned { get; set; }
        public int NumAttachments { get; set; }
        public long AttachedGold { get; set; }
        public long CodAmount { get; set; }
        public double ExpiresInDays { get; set; }
        public string GoldDisplay => AttachedGold > 0 ? $"{AttachedGold:N0} g" : (CodAmount > 0 ? $"COD {CodAmount:N0} g" : "—");
        public string ExpiresDisplay => ExpiresInDays > 0 ? $"{ExpiresInDays:0.#}d" : "—";
        public string StatusDisplay => IsReturned ? "Returned" : IsUnread ? "Unread" : "Read";
        public string StatusColor => ExpiresInDays > 0 && ExpiresInDays < 5 ? "#F85149" : IsUnread ? "#DFB452" : "#9AA5B8";
        public string Server { get; set; } = string.Empty;
        public string Account { get; set; } = string.Empty;
    }
}
