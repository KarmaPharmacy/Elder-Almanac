using System;
using System.Collections.Generic;
using System.Linq;
using AccountCataloger.Core.Models;
using AccountCataloger.Core.Parsing;
using AccountCataloger.Core.Services;
using Xunit;

namespace AccountCataloger.Tests
{
    public class ClassificationAndTtcTests
    {
        [Fact]
        public void TtcPriceEngine_MatchesByNameAndSpecType_WithoutEsoItemIdCollision()
        {
            const string lookupLua = @"
function TamrielTradeCentre:LoadItemLookUpTable()
self.ItemLookUpTable={[""dreugh wax""]={[1900]=211,},[""rosin""]={[1850]=2677,},[""rubedite ingot""]={[1550]=1321,},[""mothers sorrow inferno staff""]={[0]=990,},}
end";
            // PriceData is keyed by TTC ID (211, 2677, 1321, 990) - NOT raw ESO itemId (e.g. 64489 collision worth 999999g)
            const string priceLua = @"
function TamrielTradeCentrePrice:LoadPriceTableNA()
self.PriceTable={[""TimeStamp""]=1795900000,[""Data""]={[211]={[4]={[1]={[-1]={[""A""]=10000,[""S""]=9500,[""SA""]=11500,[""EC""]=100,[""SE""]=20,},},},},[2677]={[4]={[1]={[-1]={[""A""]=3200,[""S""]=2900,[""SA""]=0,[""EC""]=50,[""SE""]=0,},},},},[1321]={[0]={[1]={[-1]={[""A""]=19.6,[""S""]=10.98,[""SA""]=12.58,[""EC""]=3433,[""SE""]=1620,},},},},[64489]={[4]={[1]={[-1]={[""A""]=999999,[""EC""]=1,[""SE""]=1,},},},},[990]={[3]={[210]={[12]={[4]={[""A""]=45000,[""S""]=40000,[""EC""]=5,[""SE""]=0,},},},},},}}
end";

            var engine = TtcPriceEngine.LoadFromLuaStrings(lookupLua, priceLua);
            Assert.True(engine.IsLoaded);
            Assert.Equal(1795900000L, engine.TimeStamp);

            // Quality 5 (Legendary) -> max(0, 5-1) = 4 in TTC; SA=11500 (SE=20 >= 1), trend = +15.0%
            var wax = engine.Lookup(54173, "Dreugh Wax", 5, specializedItemType: 1900);
            Assert.NotNull(wax);
            Assert.Equal(211L, wax!.ItemId);
            Assert.Equal(11500.0, wax.UnitPrice);
            Assert.Equal(15.0, wax.TrendPct);
            Assert.Equal(100, wax.ListingsCount);

            // ESO itemId 64489 ("Rubedite Ingot", spec 1550) must resolve to TTC ID 1321 (12.58g), NOT collide with Data[64489] (999999g)
            var ingot = engine.Lookup(64489, "Rubedite Ingot", 1, specializedItemType: 1550);
            Assert.NotNull(ingot);
            Assert.Equal(1321L, ingot!.ItemId);
            Assert.Equal(12.58, ingot.UnitPrice);

            // Name-only lookup with spec=0 still resolves 2677 via ItemLookUpTable
            var rosin = engine.Lookup(0, "Rosin", 5);
            Assert.NotNull(rosin);
            Assert.Equal(3200.0, rosin!.UnitPrice);

            // Multi-depth leaf under trait sub-key (TTC id 990, quality 4 -> ttcQ=3)
            var staff = engine.Lookup(0, "Mothers Sorrow Inferno Staff", 4);
            Assert.NotNull(staff);
            Assert.Equal(45000.0, staff!.UnitPrice);
        }

        [Fact]
        public void TtcSyncUrlSelection_ChoosesFullPriceTableOnlyWhenNeeded()
        {
            Assert.Equal(
                "https://us.tamrieltradecentre.com/Download/PriceTable",
                TtcPriceEngine.SelectSyncDownloadUrl("NA Megaserver", hasCachedLookupTable: false));

            Assert.Equal(
                "https://us.tamrieltradecentre.com/Download/PriceTableOnly",
                TtcPriceEngine.SelectSyncDownloadUrl("NA Megaserver", hasCachedLookupTable: true));

            Assert.Equal(
                "https://eu.tamrieltradecentre.com/Download/PriceTable",
                TtcPriceEngine.SelectSyncDownloadUrl("EU Megaserver", hasCachedLookupTable: false));

            Assert.Equal(
                "https://eu.tamrieltradecentre.com/Download/PriceTableOnly",
                TtcPriceEngine.SelectSyncDownloadUrl("EU Megaserver", hasCachedLookupTable: true));
        }

        [Fact]
        public void CatalogClassifier_HandlesCollectibleBuckets_MountTiers_BoundLinks_AndWritVouchers()
        {
            // ESO GetItemLink returns 21 colon-separated fields; field 18 is the bound bit
            string boundLink = "|H0:item:187658:364:50:45883:370:50:31:0:0:0:0:0:0:0:2049:0:0:1:0:0:0|h[Bound Gear]|h";
            string unboundWritLink = "|H0:item:119693:5:1:0:0:0:44:188:4:437:11:22:0:0:0:0:0:0:0:0:750000|h[Masterful Blacksmithing Writ]|h";

            Assert.True(CatalogClassifier.IsItemBound(boundLink, false));
            Assert.False(CatalogClassifier.IsItemBound(unboundWritLink, false));
            Assert.Equal(75, CatalogClassifier.ExtractWritVouchers(unboundWritLink, "Masterful Blacksmithing Writ", 60));

            Assert.Equal(CollectibleBucket.House, CatalogClassifier.ClassifyCollectibleBucket(19, "House"));
            Assert.Equal(CollectibleBucket.Mount, CatalogClassifier.ClassifyCollectibleBucket(2, "Mount"));
            Assert.Equal(CollectibleBucket.Pet, CatalogClassifier.ClassifyCollectibleBucket(3, "Non-Combat Pet"));
            Assert.Equal(CollectibleBucket.Other, CatalogClassifier.ClassifyCollectibleBucket(12, "Costume"));

            var mountTiers = MountTierDatabase.LoadEmbedded();
            Assert.Equal("Radiant Apex", mountTiers.GetMountTier("Adamant Dwarven Horse"));
            Assert.Equal("Apex", mountTiers.GetMountTier("Akaviri Potentate Bear"));
            Assert.Equal("Legendary", mountTiers.GetMountTier("Alavelis Ringed Guar"));
            Assert.Equal("Standard", mountTiers.GetMountTier("Brown Paint Horse"));
        }

        [Fact]
        public void AlmanacVaultBuilder_IsolatesGuildBanks_PreservesMultiServer_AndComputesFilteredMetrics()
        {
            const string lua = @"
AccountCatalogerVars = {
    [""NA Megaserver""] = {
        [""@SharedName""] = {
            [""$AccountWide""] = {
                [""lastUpdated""] = 1795900000,
                [""accountCurrencies""] = {
                    [""bankGold""] = 100000,
                    [""bankAlliancePoints""] = 5000,
                    [""transmuteCrystals""] = 250,
                },
                [""characters""] = {
                    [""101""] = {
                        [""name""] = ""Stamblade NA"",
                        [""level""] = 50,
                        [""championPoints""] = 1800,
                        [""class""] = ""Nightblade"",
                        [""race""] = ""Khajiit"",
                        [""alliance""] = 1,
                        [""currencies""] = { [""gold""] = 50000 },
                        [""bagCapacity""] = { [""total""] = 200, [""used""] = 45, [""free""] = 155 },
                        [""backpack""] = {
                            { [""id""] = 54173, [""name""] = ""Dreugh Wax"", [""count""] = 10, [""quality""] = 5, [""category""] = ""Upgrade"" },
                        },
                        [""worn""] = {},
                    },
                },
                [""bank""] = {
                    [""mainBank""] = {
                        { [""id""] = 54173, [""name""] = ""Dreugh Wax"", [""count""] = 5, [""quality""] = 5, [""category""] = ""Upgrade"" },
                    },
                    [""esoPlusBank""] = {},
                },
                [""craftBag""] = {},
                [""guildBanks""] = {
                    [""1""] = {
                        [""guildName""] = ""Trading Co"",
                        [""items""] = {
                            { [""id""] = 54173, [""name""] = ""Dreugh Wax"", [""count""] = 100, [""quality""] = 5, [""category""] = ""Upgrade"" },
                        },
                    },
                },
                [""collectibles""] = {
                    { [""id""] = 70, [""name""] = ""Twin Arches"", [""category""] = ""Classic Homes"", [""categoryType""] = 19, [""categoryTypeName""] = ""House"", [""zone""] = ""Bangkorai"" },
                    { [""id""] = 10, [""name""] = ""Sorrel Horse"", [""category""] = ""Mounts"", [""categoryType""] = 2, [""categoryTypeName""] = ""Mount"" },
                    { [""id""] = 11, [""name""] = ""Imgakin Monkey"", [""category""] = ""Pets"", [""categoryType""] = 3, [""categoryTypeName""] = ""Non-Combat Pet"" },
                },
            },
        },
    },
    [""EU Megaserver""] = {
        [""@SharedName""] = {
            [""$AccountWide""] = {
                [""lastUpdated""] = 1795900100,
                [""accountCurrencies""] = { [""bankGold""] = 25000 },
                [""characters""] = {
                    [""202""] = {
                        [""name""] = ""Magsorc EU"",
                        [""level""] = 50,
                        [""championPoints""] = 900,
                        [""class""] = ""Sorcerer"",
                        [""race""] = ""High Elf"",
                        [""alliance""] = 1,
                        [""currencies""] = { [""gold""] = 10000 },
                        [""backpack""] = {},
                        [""worn""] = {},
                    },
                },
            },
        },
    },
}";
            const string lookupLua = @"self.ItemLookUpTable={[""dreugh wax""]={[1900]=211,},}";
            const string priceLua = @"self.PriceTable={[""TimeStamp""]=1795900000,[""Data""]={[211]={[4]={[1]={[-1]={[""A""]=10000,[""S""]=9500,[""EC""]=50,[""SE""]=0,},},},},}}";

            var entries = SavedVarsLoader.UnwrapAccountCatalogerVars(LuaTableParser.ParseFile(lua));
            var ttc = TtcPriceEngine.LoadFromLuaStrings(lookupLua, priceLua);
            var vault = AlmanacVaultBuilder.Build(entries, ttc);

            Assert.Equal(2, vault.Accounts.Count);
            Assert.Equal(2, vault.Characters.Count);
            Assert.Contains(vault.Characters, c => c.Server == "NA Megaserver" && c.Name == "Stamblade NA");
            Assert.Contains(vault.Characters, c => c.Server == "EU Megaserver" && c.Name == "Magsorc EU");

            Assert.Single(vault.Houses);
            Assert.Single(vault.Mounts);
            Assert.Single(vault.Pets);
            Assert.Empty(vault.Collectibles);

            // Personal items: 10 (backpack) + 5 (bank) = 15 * 10,000 = 150,000g TTC; Guild Bank has 100 * 10,000 = 1,000,000g
            var personalOnly = vault.ComputeMetrics(includeGuildBanks: false, hiddenIds: null);
            var withGuild = vault.ComputeMetrics(includeGuildBanks: true, hiddenIds: null);

            Assert.Equal(2, personalOnly.VisibleItemStackCount);
            Assert.Equal(15, personalOnly.TotalItemUnits);
            Assert.Equal(150000.0, personalOnly.TotalTtcGoldValue);
            Assert.Equal(185000L, personalOnly.TotalCurrencyGold); // 100k + 50k + 25k + 10k

            Assert.Equal(3, withGuild.VisibleItemStackCount);
            Assert.Equal(115, withGuild.TotalItemUnits);
            Assert.Equal(1150000.0, withGuild.TotalTtcGoldValue);

            // Hiding personal bank stack removes its 5 units / 50,000g from personal view
            var bankItem = vault.Items.First(i => !i.IsGuildBank && i.Location == "Main Bank");
            var hiddenSet = new HashSet<string>(StringComparer.Ordinal) { bankItem.UniqueId };
            var hiddenFiltered = vault.ComputeMetrics(includeGuildBanks: false, hiddenIds: hiddenSet);
            Assert.Equal(1, hiddenFiltered.VisibleItemStackCount);
            Assert.Equal(10, hiddenFiltered.TotalItemUnits);
            Assert.Equal(100000.0, hiddenFiltered.TotalTtcGoldValue);
        }
    }
}
