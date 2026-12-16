using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AccountCataloger.Core.Models;
using AccountCataloger.Core.Parsing;

namespace AccountCataloger.Core.Services
{
    public static class AlmanacVaultBuilder
    {
        public static AlmanacVault Build(IReadOnlyList<AccountCatalogEntry> entries, TtcPriceEngine? ttc = null)
        {
            var dict = new Dictionary<string, TtcPriceEngine>(StringComparer.OrdinalIgnoreCase);
            if (ttc != null)
                dict["*"] = ttc;
            return Build(entries, dict);
        }

        public static AlmanacVault Build(IReadOnlyList<AccountCatalogEntry> entries, IReadOnlyDictionary<string, TtcPriceEngine>? ttcByServer)
        {
            TtcPriceEngine PickPricing(string server)
            {
                if (ttcByServer != null)
                {
                    if (ttcByServer.TryGetValue(server, out var exact)) return exact;
                    if (ttcByServer.TryGetValue("*", out var wildcard)) return wildcard;
                    foreach (var kv in ttcByServer)
                    {
                        if (kv.Value.IsLoaded) return kv.Value;
                    }
                }
                return TtcPriceEngine.Empty;
            }

            long primaryTs = 0;
            bool anyTtcLoaded = false;
            if (ttcByServer != null)
            {
                foreach (var eng in ttcByServer.Values)
                {
                    if (eng.IsLoaded) anyTtcLoaded = true;
                    if (eng.TimeStamp > primaryTs) primaryTs = eng.TimeStamp;
                }
            }

            var vault = new AlmanacVault
            {
                SourceEntries = entries ?? Array.Empty<AccountCatalogEntry>(),
                TtcLoaded = anyTtcLoaded,
                TtcTimestamp = primaryTs,
            };

            if (entries == null || entries.Count == 0)
                return vault;

            MountTierDatabase mountTiers = MountTierDatabase.LoadEmbedded();
            long nowUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

            var recipeMap = new Dictionary<string, RecipeEntry>(StringComparer.Ordinal);
            var motifMap = new Dictionary<string, MotifEntry>(StringComparer.Ordinal);
            var perStackCounts = new Dictionary<string, int>(StringComparer.Ordinal);
            var seenFurnishingKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var lorebookRollup = new Dictionary<string, LorebookCollectionEntry>(StringComparer.Ordinal);
            var zoneRollup = new Dictionary<string, ZoneCompletionEntry>(StringComparer.OrdinalIgnoreCase);
            var cadwellRollup = new Dictionary<string, CadwellZoneEntry>(StringComparer.OrdinalIgnoreCase);

            foreach (var entry in entries)
            {
                string server = string.IsNullOrEmpty(entry.Server) ? "Default" : entry.Server;
                string account = entry.Account;
                var companionByCollectibleOrName = new Dictionary<string, CompanionEntry>(StringComparer.OrdinalIgnoreCase);
                LuaValue root = entry.Data;
                if (!root.IsMap) continue;

                TtcPriceEngine pricing = PickPricing(server);

                long lastUpdated = root.GetLong("lastUpdated");
                if (lastUpdated > vault.LatestScanTimestamp)
                    vault.LatestScanTimestamp = lastUpdated;

                LuaValue accCurr = root.Get("accountCurrencies");
                var accSummary = new AccountSummary
                {
                    Server = server,
                    Account = account,
                    LastUpdated = lastUpdated,
                    LastUpdatedText = CatalogClassifier.FormatTimestamp(lastUpdated),
                    BankGold = accCurr.GetLong("bankGold"),
                    BankAlliancePoints = accCurr.GetLong("bankAlliancePoints"),
                    BankTelVar = accCurr.GetLong("bankTelVar"),
                    BankWritVouchers = accCurr.GetLong("bankWritVouchers"),
                    TransmuteCrystals = accCurr.GetLong("transmuteCrystals"),
                    UndauntedKeys = accCurr.GetLong("undauntedKeys"),
                    CrownGems = accCurr.GetLong("crownGems"),
                    SealsOfEndeavor = accCurr.GetLong("sealsOfEndeavor"),
                    EventTickets = accCurr.GetLong("eventTickets"),
                    TradeBars = accCurr.GetLong("tradeBars"),
                    ArchivalFortunes = accCurr.GetLong("archivalFortunes"),
                    Crowns = accCurr.GetLong("crowns"),
                    ImperialFragments = accCurr.GetLong("imperialFragments"),
                    TomePoints = accCurr.GetLong("tomePoints"),
                    TomeTokens = accCurr.GetLong("tomeTokens"),
                    TomeChallengeRerolls = accCurr.GetLong("tomeChallengeRerolls"),
                    TomePointCaches = accCurr.GetLong("tomePointCaches"),
                };

                void AddBagItems(LuaValue bagNode, string location, string locationGroup, string owner, bool isGuildBank, bool isCraftBag, bool isEquipped)
                {
                    foreach (var rawItem in bagNode.AsList())
                    {
                        if (!rawItem.IsMap) continue;

                        string name = rawItem.GetString("name");
                        if (string.IsNullOrWhiteSpace(name)) continue;

                        long itemId = rawItem.GetLong("id");
                        int count = Math.Max(1, rawItem.GetInt("count", 1));
                        int quality = rawItem.GetInt("quality", 1);
                        string link = rawItem.GetString("link");
                        int itemType = rawItem.GetInt("itemType");
                        int specType = rawItem.GetInt("specializedItemType");
                        int equipType = rawItem.GetInt("equipType");
                        string category = rawItem.GetString("category", "Other");
                        bool explicitBound = rawItem.GetBool("bound") || rawItem.GetBool("isBound");
                        bool isBound = CatalogClassifier.IsItemBound(link, explicitBound, isEquipped, category);
                        int vouchers = CatalogClassifier.ExtractWritVouchers(link, name, itemType);
                        bool isFurn = itemType == 61 ||
                                      string.Equals(category, "Furnishing", StringComparison.OrdinalIgnoreCase) ||
                                      string.Equals(category, "Furnishings", StringComparison.OrdinalIgnoreCase);

                        TtcPriceResult? price = isBound ? null : pricing.Lookup(itemId, name, quality, specType);
                        double unitPrice = price?.UnitPrice ?? 0;
                        if (!isBound && unitPrice <= 0 && vouchers > 0)
                            unitPrice = vouchers * 800.0;

                        double totalPrice = unitPrice > 0 ? Math.Round(unitPrice * count, 2) : 0;

                        string qName = CatalogClassifier.GetQualityName(quality);
                        string stackBaseKey = $"{server}|{account}|{location}|{itemId}|{quality}|{name}";
                        perStackCounts.TryGetValue(stackBaseKey, out int occIdx);
                        perStackCounts[stackBaseKey] = occIdx + 1;
                        string uid = $"{stackBaseKey}#{occIdx}";

                        var item = new CatalogItem
                        {
                            UniqueId = uid,
                            ItemId = itemId,
                            Name = name,
                            Link = link,
                            Count = count,
                            Quality = quality,
                            QualityName = qName,
                            QualityColor = CatalogClassifier.GetQualityColorHex(quality),
                            ItemType = itemType,
                            SpecializedItemType = specType,
                            EquipType = equipType,
                            Category = category,
                            Location = location,
                            LocationGroup = locationGroup,
                            Owner = owner,
                            Server = server,
                            Account = account,
                            IsBound = isBound,
                            IsGuildBank = isGuildBank,
                            IsCraftBag = isCraftBag,
                            IsEquipped = isEquipped,
                            IsFurnishing = isFurn,
                            WritVouchers = vouchers,
                            TtcAvg = price?.AvgPrice ?? 0,
                            TtcSuggested = price?.SuggestedPrice ?? 0,
                            TtcSalesAvg = price?.SalesAvg ?? 0,
                            TtcUnitPrice = unitPrice,
                            TtcTotalPrice = totalPrice,
                            TtcTrendPct = price?.TrendPct,
                            TtcListingsCount = price?.ListingsCount ?? 0,
                            TtcSalesEntries = price?.SalesEntries ?? 0,
                            SearchText = $"{name} {category} {location} {owner} {qName} {server} {account}".ToLowerInvariant(),
                        };

                        vault.Items.Add(item);
                        if (isFurn)
                        {
                            vault.Furnishings.Add(item);
                            seenFurnishingKeys.Add($"{server}|{account}|{location}|{itemId}|{name}");
                        }
                        if (!isEquipped && CatalogClassifier.TryClassifySurveyOrMap(name, out string smKind, out string smZone))
                        {
                            vault.SurveysAndMaps.Add(new SurveyAndMapEntry
                            {
                                UniqueId = uid,
                                ItemId = itemId,
                                Name = name,
                                Kind = smKind,
                                IsSurvey = !string.Equals(smKind, "Treasure Map", StringComparison.OrdinalIgnoreCase),
                                Zone = smZone,
                                Location = location,
                                Owner = owner,
                                Count = count,
                                IsGuildBank = isGuildBank,
                                TtcUnitPrice = unitPrice,
                                TtcTotalPrice = totalPrice,
                                Link = link,
                                Server = server,
                                Account = account,
                            });
                        }

                        if (isGuildBank)
                        {
                            accSummary.GuildBankItemStacks++;
                            accSummary.GuildBankTtcValue += totalPrice;
                        }
                        else
                        {
                            accSummary.PersonalItemStacks++;
                            accSummary.PersonalTtcValue += totalPrice;
                        }
                    }
                }

                // 1. Bank & Craft Bag
                LuaValue bankNode = root.Get("bank");
                AddBagItems(bankNode.Get("mainBank"), "Main Bank", "Bank", account, false, false, false);
                AddBagItems(bankNode.Get("esoPlusBank"), "ESO Plus Bank", "Bank", account, false, false, false);
                AddBagItems(root.Get("craftBag"), "Craft Bag", "Craft Bag", account, false, true, false);

                // 2. House Storage Chests (supports both List and Map)
                foreach (var chestKv in EnumerateEntries(root.Get("houseChests")))
                {
                    if (!chestKv.Value.IsMap) continue;
                    string chestName = chestKv.Value.GetString("name");
                    if (string.IsNullOrEmpty(chestName)) chestName = $"Chest {chestKv.Key}";
                    AddBagItems(chestKv.Value.Get("items"), $"House Chest: {chestName}", "House Chests", account, false, false, false);
                }

                // 3. Guild Banks (supports both sequential List [1],[2] and Map [guildId])
                foreach (var gbKv in EnumerateEntries(root.Get("guildBanks")))
                {
                    if (!gbKv.Value.IsMap) continue;
                    string gName = gbKv.Value.GetString("guildName");
                    if (string.IsNullOrEmpty(gName)) gName = $"Guild {gbKv.Key}";
                    AddBagItems(gbKv.Value.Get("items"), $"Guild Bank: {gName}", "Guild Banks", gName, true, false, false);
                }

                // 4. Characters (supports both Map and List)
                foreach (var charKv in EnumerateEntries(root.Get("characters")))
                {
                    LuaValue ch = charKv.Value;
                    if (!ch.IsMap) continue;

                    string charName = ch.GetString("name", charKv.Key);
                    int allianceId = ch.GetInt("alliance");
                    LuaValue bagCap = ch.Get("bagCapacity");
                    LuaValue charCurr = ch.Get("currencies");
                    LuaValue attr = ch.Get("attributes");
                    LuaValue stats = ch.Get("stats");
                    LuaValue riding = ch.Get("riding");
                    LuaValue cpSetup = ch.Get("cpSetup");
                    LuaValue build = ch.Get("build");
                    LuaValue comp = ch.Get("companion");

                    int wornCount = ch.Get("worn").AsList().Count;
                    int bpCount = ch.Get("backpack").AsList().Count;

                    var profile = new CharacterProfile
                    {
                        CharId = charKv.Key,
                        Name = charName,
                        Server = server,
                        Account = account,
                        Level = ch.GetInt("level"),
                        ChampionPoints = ch.GetInt("championPoints"),
                        ClassName = ch.GetString("class"),
                        Race = ch.GetString("race"),
                        AllianceId = allianceId,
                        AllianceName = CatalogClassifier.GetAllianceName(allianceId),
                        AvaRank = ch.GetInt("avaRank"),
                        AvaRankName = ch.GetString("avaRankName"),
                        CurrentTitle = ch.GetString("currentTitle"),
                        Mundus = ch.GetString("mundus"),
                        IsVampire = ch.GetBool("isVampire"),
                        IsWerewolf = ch.GetBool("isWerewolf"),
                        HasUnreadMail = ch.GetBool("hasUnreadMail"),
                        CompanionName = comp.GetString("name"),
                        CompanionLevel = comp.GetInt("level"),
                        CompanionRapport = !ch.Get("companionRapport").IsNil ? ch.GetInt("companionRapport") : comp.GetInt("rapport"),
                        SecondsPlayed = ch.GetLong("secondsPlayed"),
                        LorebooksKnown = ch.Get("lorebooks").GetInt("knownTotal"),
                        LorebooksTotal = ch.Get("lorebooks").GetInt("booksTotal"),
                        SkyshardsCollected = ch.GetInt("skyshardsCollected"),
                        UnspentSkillPoints = ch.GetInt("unspentSkillPoints"),
                        TotalSkillPoints = ch.GetInt("totalSkillPoints"),
                        BagUsed = bagCap.GetInt("used", bpCount),
                        BagTotal = bagCap.GetInt("total"),
                        BagFree = bagCap.GetInt("free"),
                        Gold = charCurr.GetLong("gold"),
                        AlliancePoints = charCurr.GetLong("alliancePoints"),
                        TelVar = charCurr.GetLong("telVar"),
                        WritVouchers = charCurr.GetLong("writVouchers"),
                        HealthAttr = attr.GetInt("health"),
                        MagickaAttr = attr.GetInt("magicka"),
                        StaminaAttr = attr.GetInt("stamina"),
                        UnspentAttr = attr.GetInt("unspent"),
                        StatHealth = stats.GetInt("health"),
                        StatMagicka = stats.GetInt("magicka"),
                        StatStamina = stats.GetInt("stamina"),
                        CpTotalEarned = cpSetup.GetInt("totalEarned", ch.GetInt("championPoints")),
                        RidingSpeed = riding.GetInt("speed"),
                        RidingMaxSpeed = riding.GetInt("maxSpeed", 60),
                        RidingStamina = riding.GetInt("stamina"),
                        RidingMaxStamina = riding.GetInt("maxStamina", 60),
                        RidingCapacity = riding.GetInt("capacity"),
                        RidingMaxCapacity = riding.GetInt("maxCapacity", 60),
                        RidingReadyToTrain = riding.GetBool("readyToTrain"),
                        RidingNextTrainTimestamp = riding.GetLong("nextTrainTimestamp"),
                        WornCount = wornCount,
                        BackpackCount = bpCount,
                        LastSeen = ch.GetLong("lastSeen"),
                        LastSeenText = CatalogClassifier.FormatTimestamp(ch.GetLong("lastSeen")),
                        EnlightenedPool = ch.GetLong("enlightenedPool"),
                        PvpCampaignName = ch.Get("pvpCampaign").GetString("assignedCampaignName"),
                        PvpRewardTier = ch.Get("pvpCampaign").GetInt("rewardTier"),
                        PvpNextTierProgress = ch.Get("pvpCampaign").GetInt("nextTierProgress"),
                        PvpNextTierTotal = ch.Get("pvpCampaign").GetInt("nextTierTotal"),
                    };

                    accSummary.CharacterCount++;
                    accSummary.CharacterGold += profile.Gold;
                    accSummary.TotalPlaytimeSeconds += profile.SecondsPlayed;

                    foreach (var sKv in ch.Get("craftingSkills").AsMap())
                        profile.CraftingSkills[sKv.Key] = (int)sKv.Value.AsLong();

                    foreach (var sl in ch.Get("skillLines").AsList())
                    {
                        if (!sl.IsMap) continue;
                        string sName = sl.GetString("name");
                        if (string.IsNullOrWhiteSpace(sName)) continue;
                        var slEntry = new SkillLineEntry
                        {
                            UniqueId = $"{server}|{account}|SL|{profile.CharId}|{sl.GetLong("skillLineId")}|{sName}",
                            Character = profile.Name,
                            TypeName = sl.GetString("typeName", "Skill"),
                            SkillLineId = sl.GetLong("skillLineId"),
                            Name = sName,
                            Rank = sl.GetInt("rank"),
                            IsActive = sl.GetBool("active"),
                            Server = server,
                            Account = account,
                        };
                        profile.SkillLines.Add(slEntry);
                        vault.SkillLines.Add(slEntry);
                    }

                    foreach (var ab in ch.Get("armoryBuilds").AsList())
                    {
                        if (!ab.IsMap) continue;
                        string abName = ab.GetString("name");
                        if (string.IsNullOrWhiteSpace(abName)) continue;
                        var setNames = new List<string>();
                        foreach (var sn in ab.Get("sets").AsList())
                        {
                            if (!sn.IsMap) continue;
                            string sName = sn.GetString("name");
                            if (!string.IsNullOrWhiteSpace(sName))
                                setNames.Add($"{sName} ({sn.GetInt("count")}/{sn.GetInt("max", 5)})");
                        }
                        var abEntry = new ArmoryBuildEntry
                        {
                            UniqueId = $"{server}|{account}|ARM|{profile.CharId}|{ab.GetInt("index")}",
                            Character = profile.Name,
                            BuildIndex = ab.GetInt("index"),
                            Name = abName,
                            SkillPointsSpent = ab.GetInt("skillPointsSpent"),
                            Mundus = ab.GetString("mundus"),
                            EquippedCount = ab.GetInt("equippedCount"),
                            SetsSummary = string.Join(" · ", setNames),
                            Server = server,
                            Account = account,
                        };
                        profile.ArmoryBuilds.Add(abEntry);
                        vault.ArmoryBuilds.Add(abEntry);
                    }

                    foreach (var compKv in EnumerateEntries(ch.Get("companions")))
                    {
                        if (!compKv.Value.IsMap) continue;
                        string compName = compKv.Value.GetString("name");
                        if (string.IsNullOrWhiteSpace(compName)) continue;
                        long compId = compKv.Value.GetLong("id");
                        long compColId = compKv.Value.GetLong("collectibleId");
                        var compRec = new CompanionEntry
                        {
                            UniqueId = $"{server}|{account}|COMP|{profile.CharId}|{compId}|{compName}",
                            CompanionId = compId,
                            CollectibleId = compColId,
                            Name = compName,
                            Character = profile.Name,
                            Level = compKv.Value.GetInt("level", 1),
                            CurrentXp = compKv.Value.GetLong("currentXp"),
                            Rapport = compKv.Value.GetInt("rapport"),
                            IsActive = comp.GetLong("id") == compId && compId > 0,
                            IsUnlocked = true,
                            Server = server,
                            Account = account,
                        };
                        profile.CompanionRecords.Add(compRec);
                        string bestKey = compColId > 0 ? $"COL|{compColId}" : $"NAME|{compName}";
                        if (!companionByCollectibleOrName.TryGetValue(bestKey, out var existingComp) ||
                            compRec.Level > existingComp.Level ||
                            (compRec.Level == existingComp.Level && compRec.Rapport > existingComp.Rapport))
                        {
                            companionByCollectibleOrName[bestKey] = new CompanionEntry
                            {
                                UniqueId = $"{server}|{account}|COMPACCT|{compId}|{compName}",
                                CompanionId = compId,
                                CollectibleId = compColId,
                                Name = compName,
                                Character = profile.Name,
                                Level = compRec.Level,
                                CurrentXp = compRec.CurrentXp,
                                Rapport = compRec.Rapport,
                                IsActive = compRec.IsActive,
                                IsUnlocked = true,
                                Server = server,
                                Account = account,
                            };
                        }
                    }

                    foreach (var zc in ch.Get("zoneCompletion").AsList())
                    {
                        if (!zc.IsMap) continue;
                        string zName = zc.GetString("name");
                        if (string.IsNullOrWhiteSpace(zName)) continue;
                        long zId = zc.GetLong("zoneId");
                        string zKey = $"{server}|{account}|{zId}|{zName}";
                        if (!zoneRollup.TryGetValue(zKey, out var zr))
                        {
                            zr = new ZoneCompletionEntry
                            {
                                UniqueId = zKey,
                                ZoneId = zId,
                                ZoneName = zName,
                                StoryTotal = zc.GetInt("storyTotal"),
                                WayshrinesTotal = zc.GetInt("wayshrinesTotal"),
                                DelvesTotal = zc.GetInt("delvesTotal"),
                                PublicDungeonsTotal = zc.GetInt("pubTotal"),
                                WorldEventsTotal = zc.GetInt("eventsTotal"),
                                WorldBossesTotal = zc.GetInt("bossesTotal"),
                                SkyshardsTotal = zc.GetInt("skyshardsTotal"),
                                LorebooksTotal = zc.GetInt("booksTotal"),
                                Server = server,
                                Account = account,
                            };
                            zoneRollup[zKey] = zr;
                        }

                        int prevSum = zr.CompletedActivities;
                        zr.StoryDone = Math.Max(zr.StoryDone, zc.GetInt("storyDone"));
                        zr.WayshrinesDone = Math.Max(zr.WayshrinesDone, zc.GetInt("wayshrinesDone"));
                        zr.DelvesDone = Math.Max(zr.DelvesDone, zc.GetInt("delvesDone"));
                        zr.PublicDungeonsDone = Math.Max(zr.PublicDungeonsDone, zc.GetInt("pubDone"));
                        zr.WorldEventsDone = Math.Max(zr.WorldEventsDone, zc.GetInt("eventsDone"));
                        zr.WorldBossesDone = Math.Max(zr.WorldBossesDone, zc.GetInt("bossesDone"));
                        zr.SkyshardsDone = Math.Max(zr.SkyshardsDone, zc.GetInt("skyshardsDone"));
                        zr.LorebooksDone = Math.Max(zr.LorebooksDone, zc.GetInt("booksDone"));
                        if (zr.CompletedActivities > prevSum || string.IsNullOrEmpty(zr.BestCharacterName))
                            zr.BestCharacterName = profile.Name;
                    }

                    foreach (var cz in ch.Get("cadwell").Get("zones").AsList())
                    {
                        if (!cz.IsMap) continue;
                        string cTier = cz.GetString("tier");
                        string cZone = cz.GetString("name");
                        if (string.IsNullOrWhiteSpace(cZone)) continue;
                        string czKey = $"{server}|{account}|{cTier}|{cZone}";
                        int done = cz.GetInt("done");
                        int tot = cz.GetInt("total");
                        if (!cadwellRollup.TryGetValue(czKey, out var cr))
                        {
                            cr = new CadwellZoneEntry
                            {
                                UniqueId = czKey,
                                Tier = cTier,
                                ZoneName = cZone,
                                Done = done,
                                Total = tot,
                                BestCharacterName = done > 0 ? profile.Name : string.Empty,
                                Server = server,
                                Account = account,
                            };
                            cadwellRollup[czKey] = cr;
                        }
                        else if (done > cr.Done)
                        {
                            cr.Done = done;
                            cr.Total = Math.Max(cr.Total, tot);
                            cr.BestCharacterName = profile.Name;
                        }
                    }

                    // Per-character Lorebooks parsed here and merged later into high-water account rollup
                    foreach (var col in ch.Get("lorebooks").Get("collections").AsList())
                    {
                        if (!col.IsMap) continue;
                        string lCat = col.GetString("category");
                        string lName = col.GetString("name");
                        if (string.IsNullOrEmpty(lName)) continue;
                        int lKnown = col.GetInt("known");
                        int lTotal = col.GetInt("total");
                        string rollKey = $"{server}|{account}|{lCat}|{lName}";
                        if (!lorebookRollup.TryGetValue(rollKey, out var roll))
                        {
                            roll = new LorebookCollectionEntry
                            {
                                UniqueId = rollKey,
                                Category = lCat,
                                Name = lName,
                                KnownCount = lKnown,
                                TotalCount = lTotal,
                                BestCharacterName = lKnown > 0 ? profile.Name : string.Empty,
                                Server = server,
                                Account = account,
                            };
                            lorebookRollup[rollKey] = roll;
                        }
                        else
                        {
                            if (lTotal > roll.TotalCount) roll.TotalCount = lTotal;
                            if (lKnown > roll.KnownCount)
                            {
                                roll.KnownCount = lKnown;
                                roll.BestCharacterName = profile.Name;
                            }
                        }
                    }

                    LuaValue bars = build.Get("actionBars");
                    foreach (var ab in bars.Get("front").AsList())
                        profile.FrontBar.Add(ab.AsString());
                    foreach (var ab in bars.Get("back").AsList())
                        profile.BackBar.Add(ab.AsString());

                    foreach (var setKv in EnumerateEntries(build.Get("activeSets")))
                    {
                        if (!setKv.Value.IsMap) continue;
                        profile.ActiveSets.Add(new ActiveSetInfo
                        {
                            Name = setKv.Value.GetString("name"),
                            Count = setKv.Value.GetInt("count"),
                            Max = setKv.Value.GetInt("max"),
                        });
                    }

                    foreach (var dKv in cpSetup.Get("disciplines").AsMap())
                    {
                        if (!dKv.Value.IsMap) continue;
                        profile.CpDisciplines.Add(new CpDisciplineInfo
                        {
                            Name = dKv.Key,
                            Spent = dKv.Value.GetInt("spent"),
                            Unspent = dKv.Value.GetInt("unspent"),
                        });
                    }

                    foreach (var st in cpSetup.Get("slottedStars").AsList())
                    {
                        if (!st.IsMap) continue;
                        profile.CpSlottedStars.Add(new CpStarInfo
                        {
                            Slot = st.GetInt("slot"),
                            Id = st.GetLong("id"),
                            Name = st.GetString("name"),
                            Points = st.GetInt("points"),
                        });
                    }

                    // Traits
                    foreach (var crKv in ch.Get("craftingTraits").AsMap())
                    {
                        if (!crKv.Value.IsMap) continue;
                        foreach (var lineKv in crKv.Value.Get("known").AsMap())
                            profile.KnownTraitsTotal += lineKv.Value.AsList().Count;

                        foreach (var r in crKv.Value.Get("researching").AsList())
                        {
                            if (!r.IsMap) continue;
                            long completesAt = r.GetLong("completesAt");
                            var tr = new TraitResearchEntry
                            {
                                Character = charName,
                                Server = server,
                                Account = account,
                                CraftType = crKv.Key,
                                ItemLine = r.GetString("item"),
                                Trait = r.GetString("trait"),
                                Status = "Researching",
                                CompletesAt = completesAt,
                                TimeRemainingText = CatalogClassifier.FormatCountdown(completesAt, nowUnix),
                            };
                            profile.ResearchingTraits.Add(tr);
                            vault.Traits.Add(tr);
                        }
                    }

                    // Motifs (reads live 'chapters' field or legacy 'knownChapters')
                    foreach (var mVal in ch.Get("motifs").AsList())
                    {
                        if (!mVal.IsMap) continue;
                        string mName = mVal.GetString("name");
                        if (string.IsNullOrEmpty(mName)) continue;

                        int knownCnt = mVal.GetInt("knownCount");
                        int totalChap = mVal.GetInt("totalChapters");
                        profile.MotifsKnownCount += knownCnt > 0 ? 1 : 0;

                        string mKey = $"{server}|{account}|{mName}";
                        if (!motifMap.TryGetValue(mKey, out var mEntry))
                        {
                            mEntry = new MotifEntry
                            {
                                Name = mName,
                                KnownCount = knownCnt,
                                TotalChapters = totalChap,
                                Server = server,
                                Account = account,
                            };

                            LuaValue chapNode = mVal.Get("chapters");
                            if (chapNode.IsNil)
                                chapNode = mVal.Get("knownChapters");

                            if (chapNode.IsString)
                            {
                                string s = chapNode.AsString();
                                if (!string.IsNullOrWhiteSpace(s))
                                    mEntry.KnownChapters.Add(s);
                            }
                            else
                            {
                                foreach (var chp in chapNode.AsList())
                                    mEntry.KnownChapters.Add(chp.AsString());
                            }
                            motifMap[mKey] = mEntry;
                        }
                        else
                        {
                            if (knownCnt > mEntry.KnownCount) mEntry.KnownCount = knownCnt;
                            if (totalChap > mEntry.TotalChapters) mEntry.TotalChapters = totalChap;
                            LuaValue extraChapNode = mVal.Get("chapters");
                            if (extraChapNode.IsNil) extraChapNode = mVal.Get("knownChapters");
                            if (!extraChapNode.IsNil)
                            {
                                if (extraChapNode.IsString)
                                {
                                    string s = extraChapNode.AsString();
                                    if (!string.IsNullOrEmpty(s) && !mEntry.KnownChapters.Contains(s, StringComparer.OrdinalIgnoreCase))
                                        mEntry.KnownChapters.Add(s);
                                }
                                else
                                {
                                    foreach (var chp in extraChapNode.AsList())
                                    {
                                        string s = chp.AsString();
                                        if (!string.IsNullOrEmpty(s) && !mEntry.KnownChapters.Contains(s, StringComparer.OrdinalIgnoreCase))
                                            mEntry.KnownChapters.Add(s);
                                    }
                                }
                            }
                        }

                        if (!mEntry.KnownByCharacters.Contains(charName))
                            mEntry.KnownByCharacters.Add(charName);
                    }

                    // Recipes
                    void AddRecipeList(LuaValue rList, bool isFurnPlan)
                    {
                        foreach (var rVal in rList.AsList())
                        {
                            if (!rVal.IsMap) continue;
                            string rName = rVal.GetString("name");
                            if (string.IsNullOrEmpty(rName)) continue;

                            if (isFurnPlan) profile.FurnishingPlansCount++;
                            else profile.RecipesCount++;

                            long resId = rVal.GetLong("resultItemId");
                            string key = $"{server}|{account}|{(isFurnPlan ? "F" : "P")}|{rName}";
                            if (!recipeMap.TryGetValue(key, out var rec))
                            {
                                double priceVal = resId > 0 ? (pricing.Lookup(resId, rName, 1)?.UnitPrice ?? 0) : 0;
                                rec = new RecipeEntry
                                {
                                    Name = rName,
                                    Category = rVal.GetString("category"),
                                    ResultItemId = resId,
                                    Station = rVal.GetString("station"),
                                    IsFurnishingPlan = isFurnPlan,
                                    TtcUnitPrice = priceVal,
                                    Server = server,
                                    Account = account,
                                };
                                recipeMap[key] = rec;
                            }

                            if (!rec.KnownByCharacters.Contains(charName))
                                rec.KnownByCharacters.Add(charName);
                        }
                    }

                    LuaValue recRoot = ch.Get("recipes");
                    AddRecipeList(recRoot.Get("furnishings"), isFurnPlan: true);
                    AddRecipeList(recRoot.Get("provisioning"), isFurnPlan: false);

                    AddBagItems(ch.Get("worn"), $"{charName} (Worn)", "Equipped", charName, false, false, true);
                    AddBagItems(ch.Get("backpack"), $"{charName} (Backpack)", "Characters", charName, false, false, false);

                    vault.Characters.Add(profile);
                }

                // Fallback furnishings from savedVars.furnishings if not captured from bags
                foreach (var rf in root.Get("furnishings").AsList())
                {
                    if (!rf.IsMap) continue;
                    string fname = rf.GetString("name");
                    if (string.IsNullOrWhiteSpace(fname)) continue;
                    long fid = rf.GetLong("id");
                    string floc = rf.GetString("location", "Furnishings");
                    string fKey = $"{server}|{account}|{floc}|{fid}|{fname}";
                    if (seenFurnishingKeys.Contains(fKey)) continue;
                    seenFurnishingKeys.Add(fKey);

                    int fcount = Math.Max(1, rf.GetInt("count", 1));
                    int fqual = rf.GetInt("quality", 1);
                    string flink = rf.GetString("link");
                    string fcat = rf.GetString("category", "Furnishing");
                    bool fbound = CatalogClassifier.IsItemBound(flink, false, false, fcat);
                    TtcPriceResult? fprice = fbound ? null : pricing.Lookup(fid, fname, fqual);
                    double uPrice = fprice?.UnitPrice ?? 0;

                    vault.Furnishings.Add(new CatalogItem
                    {
                        UniqueId = $"{fKey}#fallback",
                        ItemId = fid,
                        Name = fname,
                        Link = flink,
                        Count = fcount,
                        Quality = fqual,
                        QualityName = CatalogClassifier.GetQualityName(fqual),
                        QualityColor = CatalogClassifier.GetQualityColorHex(fqual),
                        Category = fcat,
                        Location = floc,
                        LocationGroup = "Furnishings",
                        Owner = account,
                        Server = server,
                        Account = account,
                        IsBound = fbound,
                        IsFurnishing = true,
                        TtcUnitPrice = uPrice,
                        TtcTotalPrice = uPrice > 0 ? Math.Round(uPrice * fcount, 2) : 0,
                        TtcTrendPct = fprice?.TrendPct,
                        SearchText = $"{fname} {fcat} {floc} {server} {account}".ToLowerInvariant(),
                    });
                }

                // 5. Collectibles -> Houses (19) / Mounts (2) / Pets (3) / Other
                foreach (var c in root.Get("collectibles").AsList())
                {
                    if (!c.IsMap) continue;
                    string cName = c.GetString("name");
                    if (string.IsNullOrEmpty(cName)) continue;

                    long cid = c.GetLong("id");
                    int catType = c.GetInt("categoryType");
                    string catTypeName = c.GetString("categoryTypeName");
                    string catName = c.GetString("category");
                    CollectibleBucket bucket = CatalogClassifier.ClassifyCollectibleBucket(catType, catTypeName, catName);

                    var colEntry = new CollectibleEntry
                    {
                        UniqueId = $"{server}|{account}|COL|{bucket}|{cid}|{cName}",
                        Id = cid,
                        Name = cName,
                        Category = catName,
                        CategoryType = catType,
                        CategoryTypeName = catTypeName,
                        Bucket = bucket,
                        Nickname = c.GetString("nickname"),
                        IsFavorite = c.GetBool("isFavorite"),
                        IsActive = c.GetBool("isActive"),
                        Hint = c.GetString("hint"),
                        IsPrimary = c.GetBool("isPrimary"),
                        Zone = c.GetString("zone"),
                        Server = server,
                        Account = account,
                        PriorityRank = CatalogClassifier.GetCollectiblePriority(bucket, catName, catTypeName),
                    };

                    switch (bucket)
                    {
                        case CollectibleBucket.House:
                            colEntry.Tier = CatalogClassifier.GetHouseTier(catName);
                            colEntry.PriorityRank = CatalogClassifier.GetHouseTierRank(colEntry.Tier);
                            vault.Houses.Add(colEntry);
                            accSummary.HouseCount++;
                            break;
                        case CollectibleBucket.Mount:
                            colEntry.Tier = mountTiers.GetMountTier(cName);
                            colEntry.PriorityRank = MountTierDatabase.GetMountTierRank(colEntry.Tier);
                            vault.Mounts.Add(colEntry);
                            accSummary.MountCount++;
                            break;
                        case CollectibleBucket.Pet:
                            colEntry.Tier = catName;
                            vault.Pets.Add(colEntry);
                            accSummary.PetCount++;
                            break;
                        default:
                            colEntry.Tier = catTypeName;
                            vault.Collectibles.Add(colEntry);
                            accSummary.CollectibleCount++;
                            if (catType == 28 ||
                                catTypeName.IndexOf("Outfit Style", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                catName.IndexOf("Outfit Style", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                vault.OutfitStyles.Add(colEntry);
                            }
                            if (catTypeName.IndexOf("Companion", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                catName.IndexOf("Companion", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                string colKey = cid > 0 ? $"COL|{cid}" : $"NAME|{cName}";
                                string nameKey = $"NAME|{cName}";
                                if (companionByCollectibleOrName.TryGetValue(colKey, out var tracked) ||
                                    companionByCollectibleOrName.TryGetValue(nameKey, out tracked))
                                {
                                    tracked.Nickname = colEntry.Nickname;
                                    if (colEntry.IsActive) tracked.IsActive = true;
                                }
                                else
                                {
                                    companionByCollectibleOrName[colKey] = new CompanionEntry
                                    {
                                        UniqueId = colEntry.UniqueId,
                                        CollectibleId = cid,
                                        Name = cName,
                                        Nickname = colEntry.Nickname,
                                        IsActive = colEntry.IsActive,
                                        IsUnlocked = true,
                                        Server = server,
                                        Account = account,
                                    };
                                }
                            }
                            break;
                    }
                }

                // 6. Antiquities
                foreach (var l in root.Get("antiquityLeads").AsList())
                {
                    if (!l.IsMap) continue;
                    long lid = l.GetLong("id");
                    string lname = l.GetString("name");
                    long exp = l.GetLong("expiresAt");
                    double daysLeft = exp > 0 ? Math.Round((exp - nowUnix) / 86400.0, 1) : 0;
                    string urgency = exp <= nowUnix ? "Expired"
                                   : daysLeft < 1.0 ? "< 24h"
                                   : daysLeft < 3.0 ? "< 3d"
                                   : "Safe";

                    string diff = l.GetString("difficulty");
                    vault.Antiquities.Add(new AntiquityLeadEntry
                    {
                        UniqueId = $"{server}|{account}|LEAD|{lid}|{lname}",
                        Id = lid,
                        Name = lname,
                        Zone = l.GetString("zone"),
                        Difficulty = diff,
                        DifficultyRank = CatalogClassifier.GetLeadDifficultyRank(diff),
                        NumRecovered = l.GetInt("numRecovered"),
                        ExpiresAt = exp,
                        DaysLeft = daysLeft,
                        Urgency = urgency,
                        TimeRemainingText = CatalogClassifier.FormatCountdown(exp, nowUnix),
                        Server = server,
                        Account = account,
                    });
                }

                // 7. Achievements & Titles
                LuaValue achRoot = root.Get("achievements");
                LuaValue achSum = achRoot.Get("summary");
                accSummary.AchievementEarnedPoints = achSum.GetInt("earnedPoints");
                accSummary.AchievementTotalPoints = achSum.GetInt("totalPoints");

                foreach (var ac in achRoot.Get("categories").AsList())
                {
                    if (!ac.IsMap) continue;
                    vault.AchievementCategories.Add(new AchievementCategorySummary
                    {
                        Name = ac.GetString("name"),
                        EarnedPoints = ac.GetInt("earnedPoints"),
                        TotalPoints = ac.GetInt("totalPoints"),
                        CompletedCount = ac.GetInt("completedCount"),
                        TotalCount = ac.GetInt("totalCount"),
                        Server = server,
                        Account = account,
                    });
                }

                foreach (var compAch in achRoot.Get("completed").AsList())
                {
                    if (!compAch.IsMap) continue;
                    vault.Achievements.Add(new CompletedAchievementEntry
                    {
                        Id = compAch.GetLong("id"),
                        Name = compAch.GetString("name"),
                        Category = compAch.GetString("category"),
                        SubCategory = compAch.GetString("subCategory"),
                        Points = compAch.GetInt("points"),
                        Description = compAch.GetString("description"),
                        Date = compAch.GetString("date"),
                        Time = compAch.GetString("time"),
                        Server = server,
                        Account = account,
                    });
                }

                foreach (var ipAch in achRoot.Get("inProgress").AsList())
                {
                    if (!ipAch.IsMap) continue;
                    int cur = ipAch.GetInt("current");
                    int req = ipAch.GetInt("required");
                    int pct = ipAch.GetInt("percent");
                    if (pct <= 0 && req > 0)
                        pct = (int)Math.Round((cur * 100.0) / req);
                    vault.InProgressAchievements.Add(new InProgressAchievementEntry
                    {
                        Id = ipAch.GetLong("id"),
                        Name = ipAch.GetString("name"),
                        Category = ipAch.GetString("category"),
                        SubCategory = ipAch.GetString("subCategory"),
                        Points = ipAch.GetInt("points"),
                        Description = ipAch.GetString("description"),
                        Current = cur,
                        Required = req,
                        Percent = pct,
                        Server = server,
                        Account = account,
                    });
                }

                foreach (var t in root.Get("titles").AsList())
                {
                    if (!t.IsMap) continue;
                    vault.Titles.Add(new TitleEntry
                    {
                        Index = t.GetInt("index"),
                        Name = t.GetString("name"),
                        IsCurrent = t.GetBool("isCurrent"),
                        Server = server,
                        Account = account,
                    });
                }

                // 8. Set Collections (Stickerbook)
                LuaValue setsRoot = root.Get("setCollections");
                LuaValue setsSum = setsRoot.Get("summary");
                int unlockedSum = 0, totalSum = 0, completedSetsSum = 0, totalSetsCount = 0;
                LuaValue setsListNode = setsRoot.IsList ? setsRoot : setsRoot.Get("sets");
                foreach (var s in setsListNode.AsList())
                {
                    if (!s.IsMap) continue;
                    long sid = s.GetLong("id");
                    string sname = s.GetString("name");
                    int unl = s.GetInt("unlocked");
                    int tot = s.GetInt("total");
                    bool comp = s.GetBool("complete") || (tot > 0 && unl >= tot);
                    unlockedSum += unl;
                    totalSum += tot;
                    if (comp) completedSetsSum++;
                    totalSetsCount++;

                    var setEntry = new SetCollectionEntry
                    {
                        UniqueId = $"{server}|{account}|SET|{sid}|{sname}",
                        Id = sid,
                        Name = sname,
                        Category = s.GetString("category"),
                        UnlockedPieces = unl,
                        TotalPieces = tot,
                        IsComplete = comp,
                        Server = server,
                        Account = account,
                    };

                    foreach (var b in s.Get("bonuses").AsList())
                    {
                        if (!b.IsMap) continue;
                        string desc = CatalogClassifier.StripEsoColorTags(b.GetString("text"));
                        if (string.IsNullOrWhiteSpace(desc)) continue;
                        setEntry.Bonuses.Add(new SetBonusEntry
                        {
                            PiecesRequired = b.GetInt("pieces"),
                            Description = desc,
                            IsPerfected = b.GetBool("perfected"),
                        });
                    }

                    vault.SetCollections.Add(setEntry);
                }
                accSummary.SetPiecesUnlocked = setsSum.GetInt("unlockedPieces") > 0 ? setsSum.GetInt("unlockedPieces") : unlockedSum;
                accSummary.SetPiecesTotal = setsSum.GetInt("totalPieces") > 0 ? setsSum.GetInt("totalPieces") : totalSum;
                accSummary.CompletedSetsCount = setsSum.GetInt("completedSets") > 0 ? setsSum.GetInt("completedSets") : completedSetsSum;
                accSummary.TotalSetsCount = setsSum.GetInt("totalSets") > 0 ? setsSum.GetInt("totalSets") : totalSetsCount;

                // 9. Antiquities Codex
                LuaValue codexRoot = root.Get("antiquityCodex");
                LuaValue codexSum = codexRoot.Get("summary");
                int codexTot = 0, codexStart = 0, codexMaster = 0, codexRec = 0;
                LuaValue codexListNode = codexRoot.IsList ? codexRoot : codexRoot.Get("entries");
                foreach (var ce in codexListNode.AsList())
                {
                    if (!ce.IsMap) continue;
                    long cid = ce.GetLong("id");
                    string cname = ce.GetString("name");
                    string cdiff = ce.GetString("difficulty");
                    int rec = ce.GetInt("numRecovered");
                    int lAcq = ce.GetInt("loreAcquired");
                    int lTot = ce.GetInt("loreTotal");
                    codexTot++;
                    if (rec > 0 || lAcq > 0) codexStart++;
                    if ((lTot > 0 && lAcq >= lTot) || (lTot == 0 && rec >= 3)) codexMaster++;
                    codexRec += rec;

                    vault.AntiquityCodex.Add(new AntiquityCodexEntry
                    {
                        UniqueId = $"{server}|{account}|CDX|{cid}|{cname}",
                        Id = cid,
                        Name = cname,
                        Zone = ce.GetString("zone"),
                        Difficulty = cdiff,
                        DifficultyRank = CatalogClassifier.GetLeadDifficultyRank(cdiff),
                        SetName = ce.GetString("setName"),
                        NumRecovered = rec,
                        LoreAcquired = lAcq,
                        LoreTotal = lTot,
                        HasActiveLead = ce.GetBool("hasLead"),
                        AccentColor = string.Equals(cdiff, "Mythic", StringComparison.OrdinalIgnoreCase) ? "#F0A32A"
                                    : string.Equals(cdiff, "Ultimate", StringComparison.OrdinalIgnoreCase) ? "#F0A32A"
                                    : string.Equals(cdiff, "Master", StringComparison.OrdinalIgnoreCase) ? "#B072FF"
                                    : "#C89B3C",
                        Server = server,
                        Account = account,
                    });
                }
                accSummary.CodexEntriesTotal = codexSum.GetInt("totalEntries") > 0 ? codexSum.GetInt("totalEntries") : codexTot;
                accSummary.CodexEntriesStarted = codexSum.GetInt("startedEntries") > 0 ? codexSum.GetInt("startedEntries") : codexStart;
                accSummary.CodexEntriesMastered = codexSum.GetInt("masteredEntries") > 0 ? codexSum.GetInt("masteredEntries") : codexMaster;
                accSummary.CodexRecoveredTotal = codexSum.GetInt("recoveredTotal") > 0 ? codexSum.GetInt("recoveredTotal") : codexRec;

                // 10. Tales of Tribute standing
                LuaValue tributeNode = root.Get("tribute");
                if (tributeNode.IsMap)
                {
                    accSummary.TributeRank = tributeNode.GetInt("clubRank");
                    accSummary.TributeRankName = tributeNode.GetString("clubRankName");
                    accSummary.TributeXp = tributeNode.GetInt("currentXp");
                    accSummary.TributeNextRankXp = tributeNode.GetInt("nextRankXp");
                }

                // 11. Guild Kiosks & Active Guild Store Listings (Trading House)
                var accountStores = new Dictionary<long, GuildStoreSummary>();
                foreach (var rKv in EnumerateEntries(root.Get("guildRosterInfo")))
                {
                    LuaValue gInfo = rKv.Value;
                    if (!gInfo.IsMap) continue;
                    long gid = gInfo.GetLong("guildId");
                    if (gid <= 0 && long.TryParse(rKv.Key, NumberStyles.Integer, CultureInfo.InvariantCulture, out long parsedGid))
                        gid = parsedGid;
                    if (gid <= 0) continue;

                    string gName = gInfo.GetString("guildName");
                    if (string.IsNullOrWhiteSpace(gName)) continue;

                    long rosterTs = gInfo.GetLong("lastUpdated");
                    accountStores[gid] = new GuildStoreSummary
                    {
                        UniqueId = $"{server}|{account}|GS|{gid}",
                        Server = server,
                        Account = account,
                        GuildId = gid,
                        GuildName = gName,
                        KioskName = gInfo.GetString("kioskName"),
                        MemberCount = gInfo.GetInt("memberCount"),
                        MaxSlots = gInfo.GetInt("maxSlots", 30),
                        ScannedAt = rosterTs,
                        ScannedAtText = CatalogClassifier.FormatTimestamp(rosterTs),
                    };
                }

                foreach (var tKv in EnumerateEntries(root.Get("tradingListings")))
                {
                    LuaValue tNode = tKv.Value;
                    if (!tNode.IsMap) continue;

                    long gid = tNode.GetLong("guildId");
                    if (gid <= 0 && long.TryParse(tKv.Key, NumberStyles.Integer, CultureInfo.InvariantCulture, out long parsedGid))
                        gid = parsedGid;
                    if (gid <= 0) continue;

                    string gName = tNode.GetString("guildName");
                    string kiosk = tNode.GetString("kioskName");
                    long scannedAt = tNode.GetLong("scannedAt");
                    int maxSlots = Math.Max(1, tNode.GetInt("maxSlots", 30));

                    if (!accountStores.TryGetValue(gid, out var store))
                    {
                        store = new GuildStoreSummary
                        {
                            UniqueId = $"{server}|{account}|GS|{gid}",
                            Server = server,
                            Account = account,
                            GuildId = gid,
                            GuildName = !string.IsNullOrWhiteSpace(gName) ? gName : $"Guild {gid}",
                        };
                        accountStores[gid] = store;
                    }

                    if (!string.IsNullOrWhiteSpace(gName)) store.GuildName = gName;
                    if (!string.IsNullOrWhiteSpace(kiosk)) store.KioskName = kiosk;
                    store.MaxSlots = maxSlots;
                    if (scannedAt > 0)
                    {
                        store.ScannedAt = scannedAt;
                        store.ScannedAtText = CatalogClassifier.FormatTimestamp(scannedAt);
                    }

                    foreach (var lNode in tNode.Get("listings").AsList())
                    {
                        if (!lNode.IsMap) continue;
                        string lName = lNode.GetString("name");
                        if (string.IsNullOrWhiteSpace(lName)) continue;

                        int slotIdx = lNode.GetInt("index");
                        long itemId = lNode.GetLong("id");
                        string link = lNode.GetString("link");
                        int quality = lNode.GetInt("quality", 1);
                        int specType = lNode.GetInt("specializedItemType");
                        string cat = lNode.GetString("category", "Listed Item");
                        int stackCount = Math.Max(1, lNode.GetInt("stackCount", 1));
                        long unitPrice = lNode.GetLong("unitPrice");
                        long totalPrice = lNode.GetLong("purchasePrice");
                        if (unitPrice <= 0 && totalPrice > 0) unitPrice = totalPrice / stackCount;
                        if (totalPrice <= 0 && unitPrice > 0) totalPrice = unitPrice * stackCount;

                        long expiresAt = lNode.GetLong("expiresAt");
                        if (expiresAt <= 0 && scannedAt > 0 && lNode.GetLong("timeRemaining") > 0)
                            expiresAt = scannedAt + lNode.GetLong("timeRemaining");

                        double hoursRem = expiresAt > 0 ? (expiresAt - nowUnix) / 3600.0 : 0.0;
                        string urgency = expiresAt <= 0 ? "Active"
                            : expiresAt <= nowUnix ? "Expired"
                            : hoursRem <= 48.0 ? "Expiring"
                            : "Active";
                        string timeText = expiresAt <= 0 ? "—"
                            : expiresAt <= nowUnix ? "EXPIRED"
                            : CatalogClassifier.FormatCountdown(expiresAt, nowUnix);

                        TtcPriceResult? ttcRes = pricing.Lookup(itemId, lName, quality, specType);
                        double ttcSug = ttcRes?.SuggestedPrice ?? 0;
                        double ttcAvg = ttcRes?.AvgPrice ?? 0;
                        double ttcRef = ttcSug > 0 ? ttcSug : (ttcRes?.UnitPrice ?? 0);

                        double deltaPct = (ttcRef > 0 && unitPrice > 0)
                            ? Math.Round(((unitPrice - ttcRef) / ttcRef) * 100.0, 1)
                            : 0.0;

                        string priceStatus;
                        string priceColor;
                        if (ttcRef <= 0)
                        {
                            priceStatus = "No TTC";
                            priceColor = "#9AA5B8";
                        }
                        else if (deltaPct > 15.0)
                        {
                            priceStatus = "Overpriced";
                            priceColor = "#F85149";
                            store.OverpricedCount++;
                        }
                        else if (deltaPct < -15.0)
                        {
                            priceStatus = "Underpriced";
                            priceColor = "#D29922";
                            store.UnderpricedCount++;
                        }
                        else
                        {
                            priceStatus = "Competitive";
                            priceColor = "#3FB950";
                        }

                        store.UsedSlots++;
                        store.TotalListedValue += totalPrice;
                        store.TotalTtcValue += ttcRef * stackCount;
                        if (urgency == "Expiring" || urgency == "Expired")
                            store.ExpiringSoonCount++;

                        vault.GuildListings.Add(new GuildListingEntry
                        {
                            UniqueId = $"{server}|{account}|GL|{gid}|{slotIdx}|{itemId}|{lName}",
                            Server = server,
                            Account = account,
                            GuildId = gid,
                            GuildName = store.GuildName,
                            KioskName = store.KioskName,
                            SlotIndex = slotIdx,
                            ItemId = itemId,
                            Name = lName,
                            Link = link,
                            Quality = quality,
                            QualityName = CatalogClassifier.GetQualityName(quality),
                            QualityColor = CatalogClassifier.GetQualityColorHex(quality),
                            SpecializedItemType = specType,
                            Category = cat,
                            StackCount = stackCount,
                            UnitPrice = unitPrice,
                            TotalPrice = totalPrice,
                            ScannedAt = scannedAt,
                            ExpiresAt = expiresAt,
                            HoursRemaining = hoursRem,
                            TimeRemainingText = timeText,
                            Urgency = urgency,
                            TtcSuggestedUnit = ttcSug,
                            TtcAvgUnit = ttcAvg,
                            TtcMinUnit = ttcRes?.MinPrice ?? 0,
                            TtcTrendPct = ttcRes?.TrendPct,
                            TtcListingsCount = ttcRes?.ListingsCount ?? 0,
                            PriceDeltaPct = deltaPct,
                            PriceStatus = priceStatus,
                            PriceStatusColor = priceColor,
                        });
                    }
                }

                foreach (var st in accountStores.Values.OrderByDescending(s => s.UsedSlots).ThenBy(s => s.GuildName, StringComparer.OrdinalIgnoreCase))
                    vault.GuildStores.Add(st);

                // 12. Season Tomes (Tamriel Tomes tiers & rewards)
                LuaValue tomesRoot = root.Get("seasonTomes");
                long tomeScannedAt = tomesRoot.GetLong("scannedAt");
                LuaValue tomesListNode = tomesRoot.IsList ? tomesRoot : tomesRoot.Get("tomes");
                foreach (var tNode in tomesListNode.AsList())
                {
                    if (!tNode.IsMap) continue;
                    long tomeId = tNode.GetLong("tomeId");
                    string tomeName = CatalogClassifier.StripEsoColorTags(tNode.GetString("name"));
                    if (string.IsNullOrWhiteSpace(tomeName))
                        tomeName = $"Season Tome {tomeId}";

                    long endTime = tNode.GetLong("endTime");
                    int baseTiers = tNode.GetInt("baseTiers");
                    int bonusTiers = tNode.GetInt("bonusTiers");
                    int totalTiers = tNode.GetInt("totalTiers", baseTiers + bonusTiers);
                    bool isPremium = tNode.GetBool("isPremium");
                    int featuredCount = tNode.GetInt("featuredCount");

                    int totalRewards = 0;
                    int claimedRewards = 0;
                    int rSeq = 0;

                    foreach (var rNode in tNode.Get("rewards").AsList())
                    {
                        if (!rNode.IsMap) continue;
                        string rName = CatalogClassifier.StripEsoColorTags(rNode.GetString("name"));
                        if (string.IsNullOrWhiteSpace(rName)) continue;

                        rSeq++;
                        int tier = rNode.GetInt("tier");
                        string track = rNode.GetString("track", "Primary");
                        bool isBonus = rNode.GetBool("isBonusTier") || (baseTiers > 0 && tier > baseTiers);
                        bool isFeat = rNode.GetBool("isFeatured");
                        bool isRep = rNode.GetBool("isRepeatable");
                        long rId = rNode.GetLong("rewardId");
                        string rType = rNode.GetString("rewardType", "Reward");
                        int qty = Math.Max(1, rNode.GetInt("quantity", 1));
                        int qual = rNode.GetInt("quality", 1);
                        long tierCost = rNode.GetLong("tierCost");
                        long rewardCost = rNode.GetLong("rewardCost");
                        bool claimed = rNode.GetBool("claimed");
                        bool unlocked = rNode.GetBool("unlocked");

                        totalRewards++;
                        if (claimed) claimedRewards++;

                        vault.SeasonTomeRewards.Add(new SeasonTomeRewardEntry
                        {
                            UniqueId = $"{server}|{account}|TOME|{tomeId}|{tier}|{track}|{rSeq}|{rId}",
                            TomeId = tomeId,
                            TomeName = tomeName,
                            Tier = tier,
                            Track = track,
                            IsBonusTier = isBonus,
                            IsFeatured = isFeat,
                            IsRepeatable = isRep,
                            RewardId = rId,
                            Name = rName,
                            RewardType = rType,
                            Quantity = qty,
                            Quality = qual,
                            QualityName = CatalogClassifier.GetQualityName(qual),
                            QualityColor = CatalogClassifier.GetQualityColorHex(qual),
                            TierCostTp = tierCost,
                            RewardCost = rewardCost,
                            IsClaimed = claimed,
                            IsUnlocked = unlocked,
                            Server = server,
                            Account = account,
                        });
                    }

                    vault.SeasonTomes.Add(new SeasonTomeEntry
                    {
                        UniqueId = $"{server}|{account}|TOMEMETA|{tomeId}",
                        TomeId = tomeId,
                        Name = tomeName,
                        EndTime = endTime,
                        TimeRemainingText = endTime > 0 ? CatalogClassifier.FormatCountdown(endTime, nowUnix) : "Active",
                        BaseTiers = baseTiers,
                        BonusTiers = bonusTiers,
                        TotalTiers = totalTiers,
                        IsPremiumOwned = isPremium,
                        FeaturedCount = featuredCount,
                        TotalRewardsCount = totalRewards,
                        ClaimedRewardsCount = claimedRewards,
                        ScannedAt = tomeScannedAt,
                        Server = server,
                        Account = account,
                    });
                }

                // 13. Placed Housing Furnishings & House Slot Budgets (per scanned owned house)
                var houseLimitsByCollectibleId = new Dictionary<long, (int Placed, int Limit, string Breakdown)>();
                var houseLimitsByName = new Dictionary<string, (int Placed, int Limit, string Breakdown)>(StringComparer.OrdinalIgnoreCase);

                foreach (var hlKv in EnumerateEntries(root.Get("houseLimits")))
                {
                    if (!hlKv.Value.IsMap) continue;
                    long houseColId = hlKv.Value.GetLong("collectibleId");
                    string hName = hlKv.Value.GetString("houseName");
                    int totalPlaced = hlKv.Value.GetInt("totalPlaced");
                    int totalLimit = hlKv.Value.GetInt("totalLimit");

                    var breakdownParts = new List<string>();
                    foreach (var br in hlKv.Value.Get("breakdown").AsList())
                    {
                        if (!br.IsMap) continue;
                        string bLabel = br.GetString("label");
                        int bPlaced = br.GetInt("placed");
                        int bLimit = br.GetInt("limit");
                        if (!string.IsNullOrEmpty(bLabel))
                            breakdownParts.Add($"{bLabel}: {bPlaced:N0}/{bLimit:N0}");
                    }

                    var limitTuple = (totalPlaced, totalLimit, string.Join(" · ", breakdownParts));
                    if (houseColId > 0)
                        houseLimitsByCollectibleId[houseColId] = limitTuple;
                    if (!string.IsNullOrWhiteSpace(hName))
                        houseLimitsByName[hName] = limitTuple;
                }

                var placedCountsByCollectibleId = new Dictionary<long, int>();
                var placedCountsByHouseName = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

                foreach (var phKv in EnumerateEntries(root.Get("placedFurnishings")))
                {
                    if (!phKv.Value.IsMap) continue;
                    string hKey = phKv.Key;
                    long houseColId = phKv.Value.GetLong("collectibleId");
                    string houseName = phKv.Value.GetString("houseName");
                    if (string.IsNullOrWhiteSpace(houseName))
                        houseName = $"House {hKey}";

                    int houseItemTotal = phKv.Value.GetInt("totalPlaced");
                    int summedItems = 0;

                    foreach (var pItem in phKv.Value.Get("items").AsList())
                    {
                        if (!pItem.IsMap) continue;
                        string pname = pItem.GetString("name");
                        if (string.IsNullOrWhiteSpace(pname)) continue;

                        long pid = pItem.GetLong("id");
                        long pcolId = pItem.GetLong("collectibleId");
                        int pcount = Math.Max(1, pItem.GetInt("count", 1));
                        int pqual = pItem.GetInt("quality", 1);
                        string plink = pItem.GetString("link");
                        string pcat = pItem.GetString("category", "Placed Furnishing");
                        string ploc = pItem.GetString("location");
                        if (string.IsNullOrWhiteSpace(ploc))
                            ploc = $"House: {houseName}";

                        bool pbound = pItem.GetBool("bound") || pcolId > 0 || CatalogClassifier.IsItemBound(plink, false, false, pcat);
                        TtcPriceResult? pprice = pid > 0 ? pricing.Lookup(pid, pname, pqual) : null;
                        double uPrice = pprice?.UnitPrice ?? 0;

                        summedItems += pcount;
                        vault.PlacedFurnishings.Add(new CatalogItem
                        {
                            UniqueId = $"{server}|{account}|PLACED|{hKey}|{pid}|{pcolId}|{pname}",
                            ItemId = pid,
                            Name = pname,
                            Link = plink,
                            Count = pcount,
                            Quality = pqual,
                            QualityName = CatalogClassifier.GetQualityName(pqual),
                            QualityColor = CatalogClassifier.GetQualityColorHex(pqual),
                            Category = pcat,
                            Location = ploc,
                            LocationGroup = "Placed in Houses",
                            Owner = houseName,
                            HouseName = houseName,
                            Server = server,
                            Account = account,
                            IsBound = pbound,
                            IsFurnishing = true,
                            IsPlaced = true,
                            TtcUnitPrice = uPrice,
                            TtcTotalPrice = uPrice > 0 ? Math.Round(uPrice * pcount, 2) : 0,
                            TtcTrendPct = pprice?.TrendPct,
                            TtcListingsCount = pprice?.ListingsCount ?? 0,
                            SearchText = $"{pname} {pcat} {ploc} {houseName} placed {server} {account}".ToLowerInvariant(),
                        });
                    }

                    int effectiveTotal = houseItemTotal > 0 ? houseItemTotal : summedItems;
                    if (houseColId > 0)
                        placedCountsByCollectibleId[houseColId] = effectiveTotal;
                    if (!string.IsNullOrWhiteSpace(houseName))
                        placedCountsByHouseName[houseName] = effectiveTotal;
                }

                foreach (var house in vault.Houses.Where(h => h.Server == server && h.Account == account))
                {
                    if ((house.Id > 0 && houseLimitsByCollectibleId.TryGetValue(house.Id, out var lim)) ||
                        houseLimitsByName.TryGetValue(house.Name, out lim))
                    {
                        house.PlacedFurnishingCount = lim.Placed;
                        house.PlacementLimit = lim.Limit;
                        house.LimitBreakdownText = lim.Breakdown;
                    }
                    else if ((house.Id > 0 && placedCountsByCollectibleId.TryGetValue(house.Id, out int pCnt)) ||
                             placedCountsByHouseName.TryGetValue(house.Name, out pCnt))
                    {
                        house.PlacedFurnishingCount = pCnt;
                    }
                }

                // 14. Scribing Grimoires & Scripts
                LuaValue scribRoot = root.Get("scribing");
                foreach (var g in scribRoot.Get("grimoires").AsList())
                {
                    if (!g.IsMap) continue;
                    string gName = g.GetString("name");
                    if (string.IsNullOrWhiteSpace(gName)) continue;
                    vault.ScribingEntries.Add(new ScribingEntry
                    {
                        UniqueId = $"{server}|{account}|GRIM|{g.GetLong("id")}|{gName}",
                        Id = g.GetLong("id"),
                        EntryType = "Grimoire",
                        Name = gName,
                        SlotOrSkillLine = g.GetString("skillLine", "Scribing"),
                        IsUnlocked = g.GetBool("unlocked"),
                        AcquireHint = g.GetString("hint"),
                        Server = server,
                        Account = account,
                    });
                }
                foreach (var s in scribRoot.Get("scripts").AsList())
                {
                    if (!s.IsMap) continue;
                    string sName = s.GetString("name");
                    if (string.IsNullOrWhiteSpace(sName)) continue;
                    vault.ScribingEntries.Add(new ScribingEntry
                    {
                        UniqueId = $"{server}|{account}|SCRIPT|{s.GetLong("id")}|{sName}",
                        Id = s.GetLong("id"),
                        EntryType = s.GetString("slotType", "Script"),
                        Name = sName,
                        SlotOrSkillLine = s.GetString("slotType", "Script"),
                        IsUnlocked = s.GetBool("unlocked"),
                        Description = s.GetString("description"),
                        AcquireHint = s.GetString("hint"),
                        Server = server,
                        Account = account,
                    });
                }

                // 15. Live Activities (Endeavors, Golden Pursuits, Daily Login, Infinite Archive)
                LuaValue actRoot = root.Get("activities");
                long actScannedAt = actRoot.GetLong("scannedAt");
                long endBaseUnix = actScannedAt > 0 ? actScannedAt : nowUnix;

                foreach (var t in actRoot.Get("endeavors").Get("tasks").AsList())
                {
                    if (!t.IsMap) continue;
                    string tName = t.GetString("name");
                    if (string.IsNullOrWhiteSpace(tName)) continue;
                    long remSecs = t.GetLong("timeRemaining");
                    vault.Endeavors.Add(new TimedActivityEntry
                    {
                        UniqueId = $"{server}|{account}|END|{t.GetLong("id")}|{tName}",
                        Id = t.GetLong("id"),
                        Kind = t.GetString("kind", "Daily"),
                        Name = tName,
                        Description = t.GetString("description"),
                        Progress = t.GetInt("progress"),
                        MaxProgress = Math.Max(1, t.GetInt("maxProgress", 1)),
                        RewardAmount = t.GetInt("rewardAmount"),
                        TimeRemainingText = remSecs > 0 ? CatalogClassifier.FormatCountdown(endBaseUnix + remSecs, nowUnix) : "—",
                        Server = server,
                        Account = account,
                    });
                }

                foreach (var gp in actRoot.Get("goldenPursuits").Get("campaigns").AsList())
                {
                    if (!gp.IsMap) continue;
                    string cName = gp.GetString("name", "Golden Pursuits");
                    long cRemSecs = gp.GetLong("secondsRemaining");
                    string remText = cRemSecs > 0 ? CatalogClassifier.FormatCountdown(endBaseUnix + cRemSecs, nowUnix) : "Active";
                    foreach (var ga in gp.Get("activities").AsList())
                    {
                        if (!ga.IsMap) continue;
                        string aName = ga.GetString("name");
                        if (string.IsNullOrWhiteSpace(aName)) continue;
                        string rName = ga.GetString("rewardName");
                        int rQty = Math.Max(1, ga.GetInt("rewardQty", 1));
                        string rText = string.IsNullOrEmpty(rName) ? "—" : (rQty > 1 ? $"{rName} ×{rQty}" : rName);
                        vault.GoldenPursuits.Add(new GoldenPursuitEntry
                        {
                            UniqueId = $"{server}|{account}|GP|{cName}|{aName}",
                            CampaignName = cName,
                            ActivityName = aName,
                            Progress = ga.GetInt("progress"),
                            Threshold = Math.Max(1, ga.GetInt("threshold", 1)),
                            IsComplete = ga.GetBool("completed"),
                            IsClaimed = ga.GetBool("claimed"),
                            RewardText = rText,
                            TimeRemainingText = remText,
                            Server = server,
                            Account = account,
                        });
                    }
                }

                LuaValue dlRoot = actRoot.Get("dailyLogin");
                int dlMonth = dlRoot.GetInt("month");
                int dlClaimable = dlRoot.GetInt("claimableDay");
                foreach (var dr in dlRoot.Get("rewards").AsList())
                {
                    if (!dr.IsMap) continue;
                    int day = dr.GetInt("day");
                    string dName = dr.GetString("name");
                    if (day <= 0 || string.IsNullOrWhiteSpace(dName)) continue;
                    bool claimed = dr.GetBool("claimed");
                    vault.DailyLoginRewards.Add(new DailyLoginRewardEntry
                    {
                        UniqueId = $"{server}|{account}|DL|{dlMonth}|{day}",
                        Month = dlMonth,
                        Day = day,
                        Name = dName,
                        Quantity = Math.Max(1, dr.GetInt("quantity", 1)),
                        IsClaimed = claimed,
                        IsClaimableNow = !claimed && day == dlClaimable,
                        IsMilestone = dr.GetBool("isMilestone"),
                        Server = server,
                        Account = account,
                    });
                }

                LuaValue arcNode = actRoot.Get("infiniteArchive");
                if (arcNode.IsMap)
                {
                    long fortunes = arcNode.GetLong("archivalFortunes");
                    if (fortunes > 0 && accSummary.ArchivalFortunes == 0)
                        accSummary.ArchivalFortunes = fortunes;
                    vault.InfiniteArchiveStats.Add(new InfiniteArchiveSummary
                    {
                        UniqueId = $"{server}|{account}|IA",
                        ArchivalFortunes = Math.Max(accSummary.ArchivalFortunes, fortunes),
                        Score = arcNode.GetInt("score"),
                        Arc = arcNode.GetInt("arc"),
                        Cycle = arcNode.GetInt("cycle"),
                        Stage = arcNode.GetInt("stage"),
                        AttemptsRemaining = arcNode.GetInt("attemptsRemaining"),
                        InArchive = arcNode.GetBool("inArchive"),
                        Server = server,
                        Account = account,
                    });
                }

                // 16. Mailbox Ledger (per character)
                foreach (var mbKv in EnumerateEntries(root.Get("mailbox")))
                {
                    if (!mbKv.Value.IsMap) continue;
                    string mbCharName = mbKv.Value.GetString("charName");
                    if (string.IsNullOrWhiteSpace(mbCharName)) mbCharName = mbKv.Key;
                    foreach (var mItem in mbKv.Value.Get("items").AsList())
                    {
                        if (!mItem.IsMap) continue;
                        string mSub = mItem.GetString("subject", "(No Subject)");
                        string mId = mItem.GetString("mailId");
                        long gold = mItem.GetLong("attachedGold");
                        bool unread = mItem.GetBool("unread");
                        accSummary.InboxGoldTotal += gold;
                        if (unread) accSummary.UnreadMailCount++;
                        vault.MailItems.Add(new MailItemEntry
                        {
                            UniqueId = $"{server}|{account}|MAIL|{mbKv.Key}|{mId}|{mSub}",
                            MailId = mId,
                            CharacterName = mbCharName,
                            Sender = mItem.GetString("sender"),
                            Subject = mSub,
                            IsUnread = unread,
                            FromSystem = mItem.GetBool("fromSystem"),
                            IsReturned = mItem.GetBool("returned"),
                            NumAttachments = mItem.GetInt("numAttachments"),
                            AttachedGold = gold,
                            CodAmount = mItem.GetLong("codAmount"),
                            ExpiresInDays = mItem.GetDouble("expiresInDays"),
                            Server = server,
                            Account = account,
                        });
                    }
                }

                vault.Companions.AddRange(companionByCollectibleOrName.Values
                    .OrderByDescending(c => c.Level)
                    .ThenByDescending(c => c.Rapport)
                    .ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase));

                vault.Accounts.Add(accSummary);
            }

            vault.ZoneCompletions.AddRange(zoneRollup.Values
                .OrderByDescending(z => z.CompletionPercent)
                .ThenBy(z => z.ZoneName, StringComparer.OrdinalIgnoreCase));
            vault.CadwellZones.AddRange(cadwellRollup.Values
                .OrderBy(c => c.Tier, StringComparer.OrdinalIgnoreCase)
                .ThenBy(c => c.ZoneName, StringComparer.OrdinalIgnoreCase));

            // Apply deduplicated High-Water Lorebooks back into vault and account rollups
            vault.LorebookCollections.AddRange(lorebookRollup.Values
                .OrderBy(l => l.Category, StringComparer.OrdinalIgnoreCase)
                .ThenBy(l => l.Name, StringComparer.OrdinalIgnoreCase));
            foreach (var acc in vault.Accounts)
            {
                var scoped = vault.LorebookCollections.Where(l => l.Server == acc.Server && l.Account == acc.Account);
                acc.LorebooksKnownHighWater = scoped.Sum(l => l.KnownCount);
                acc.LorebooksTotal = scoped.Sum(l => l.TotalCount);
            }

            vault.Recipes.AddRange(recipeMap.Values.OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase));
            foreach (var motif in motifMap.Values)
                motif.RefreshChapterChecklist();
            vault.Motifs.AddRange(motifMap.Values.OrderBy(m => m.Name, StringComparer.OrdinalIgnoreCase));

            return vault;
        }

        private static IEnumerable<KeyValuePair<string, LuaValue>> EnumerateEntries(LuaValue node)
        {
            if (node.IsMap)
                return node.AsMap();

            if (node.IsList)
            {
                var list = node.AsList();
                var pairs = new List<KeyValuePair<string, LuaValue>>(list.Count);
                for (int i = 0; i < list.Count; i++)
                    pairs.Add(new KeyValuePair<string, LuaValue>((i + 1).ToString(CultureInfo.InvariantCulture), list[i]));
                return pairs;
            }

            return Array.Empty<KeyValuePair<string, LuaValue>>();
        }
    }
}
