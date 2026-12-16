using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AccountCataloger.Core.Models;
using AccountCataloger.Core.Parsing;
using AccountCataloger.Core.Services;
using AccountCataloger.Core.ViewModels;
using Xunit;

namespace AccountCataloger.Tests
{
    public class ReviewFixesTests
    {
        [Fact]
        public void ClassifyCollectibleBucket_EnforcesRealEsoIds19HouseVs14FacialHair_AndBoundCategories()
        {
            // Real ESO API: 19 = House (works localized too), 14 = Facial Hair / Horns, 25 = Home Storage, 26 = Fragment
            Assert.Equal(CollectibleBucket.House, CatalogClassifier.ClassifyCollectibleBucket(19, "Haus", "Klassische Heime"));
            Assert.Equal(CollectibleBucket.Other, CatalogClassifier.ClassifyCollectibleBucket(14, "Facial Hair / Horns", "Appearance - Facial Hair"));
            Assert.Equal(CollectibleBucket.Other, CatalogClassifier.ClassifyCollectibleBucket(26, "Fragment", "Fragments - House"));
            Assert.Equal(CollectibleBucket.Other, CatalogClassifier.ClassifyCollectibleBucket(25, "Home Storage", "Furnishings - Storage"));
            Assert.Equal(CollectibleBucket.Other, CatalogClassifier.ClassifyCollectibleBucket(20, "Furnishing", "Housing - Houseguests"));
            Assert.Equal(CollectibleBucket.Other, CatalogClassifier.ClassifyCollectibleBucket(0, "House", "Fragments - Housing"));

            Assert.True(CatalogClassifier.IsItemBound(null, false, false, "Crown Item"));
            Assert.True(CatalogClassifier.IsItemBound(null, false, false, "Quest Item"));
            Assert.True(CatalogClassifier.IsItemBound(null, false, false, "Disguise"));
        }

        [Fact]
        public void AlmanacVaultBuilder_HandlesSequentialGuildBanks_MotifChapters_WritEstimate_AndStableUniqueIds()
        {
            const string luaBefore = @"
AccountCatalogerVars = {
    [""NA Megaserver""] = {
        [""@GuildUser""] = {
            [""$AccountWide""] = {
                [""lastUpdated""] = 1795900000,
                [""characters""] = {
                    [""1""] = {
                        [""name""] = ""Hero"",
                        [""backpack""] = {
                            { [""id""] = 119693, [""name""] = ""Masterful Writ"", [""count""] = 1, [""quality""] = 5, [""itemType""] = 60, [""link""] = ""|H0:item:119693:5:1:0:0:0:44:188:4:437:11:22:0:0:0:0:0:0:0:0:500000|h[Writ]|h"" },
                        },
                        [""motifs""] = {
                            { [""name""] = ""Aldmeri Style"", [""knownCount""] = 2, [""totalChapters""] = 14, [""chapters""] = { ""Axes"", ""Bows"" } },
                            { [""name""] = ""High Elf Style"", [""knownCount""] = 14, [""totalChapters""] = 14, [""chapters""] = ""ALL"" },
                        },
                    },
                },
                [""bank""] = {
                    [""mainBank""] = {
                        { [""id""] = 54173, [""name""] = ""Dreugh Wax"", [""count""] = 5, [""quality""] = 5, [""category""] = ""Upgrade"" },
                    },
                },
                [""guildBanks""] = {
                    { [""guildName""] = ""First Guild"", [""items""] = { { [""id""] = 30148, [""name""] = ""Rubedite"", [""count""] = 10, [""quality""] = 1, [""category""] = ""Material"" } } },
                    { [""guildName""] = ""Second Guild"", [""items""] = { { [""id""] = 30149, [""name""] = ""Silk"", [""count""] = 20, [""quality""] = 1, [""category""] = ""Material"" } } },
                },
            },
        },
    },
}";
            const string luaAfterBackpackInsert = @"
AccountCatalogerVars = {
    [""NA Megaserver""] = {
        [""@GuildUser""] = {
            [""$AccountWide""] = {
                [""lastUpdated""] = 1795900100,
                [""characters""] = {
                    [""1""] = {
                        [""name""] = ""Hero"",
                        [""backpack""] = {
                            { [""id""] = 99999, [""name""] = ""New Potion"", [""count""] = 1, [""quality""] = 1, [""category""] = ""Potion"" },
                            { [""id""] = 119693, [""name""] = ""Masterful Writ"", [""count""] = 1, [""quality""] = 5, [""itemType""] = 60, [""link""] = ""|H0:item:119693:5:1:0:0:0:44:188:4:437:11:22:0:0:0:0:0:0:0:0:500000|h[Writ]|h"" },
                        },
                    },
                },
                [""bank""] = {
                    [""mainBank""] = {
                        { [""id""] = 54173, [""name""] = ""Dreugh Wax"", [""count""] = 5, [""quality""] = 5, [""category""] = ""Upgrade"" },
                    },
                },
            },
        },
    },
}";
            var v1 = AlmanacVaultBuilder.Build(SavedVarsLoader.UnwrapAccountCatalogerVars(LuaTableParser.ParseFile(luaBefore)), TtcPriceEngine.Empty);
            var v2 = AlmanacVaultBuilder.Build(SavedVarsLoader.UnwrapAccountCatalogerVars(LuaTableParser.ParseFile(luaAfterBackpackInsert)), TtcPriceEngine.Empty);

            // Sequential guildBanks ([1], [2]) must not be dropped
            Assert.Contains(v1.Items, i => i.IsGuildBank && i.Owner == "First Guild" && i.Name == "Rubedite");
            Assert.Contains(v1.Items, i => i.IsGuildBank && i.Owner == "Second Guild" && i.Name == "Silk");

            // Motif chapters field parsed cleanly
            var aldmeri = v1.Motifs.First(m => m.Name == "Aldmeri Style");
            Assert.Contains("Axes", aldmeri.KnownChapters);
            var highElf = v1.Motifs.First(m => m.Name == "High Elf Style");
            Assert.Contains("ALL", highElf.KnownChapters);

            // Unpriced 50-voucher Master Writ falls back to 800 g/voucher = 40,000 g
            var writ = v1.Items.First(i => i.Name == "Masterful Writ");
            Assert.Equal(40000.0, writ.TtcUnitPrice);

            // Bank item's UniqueId stays identical even when backpack count shifted
            string waxIdBefore = v1.Items.First(i => i.Location == "Main Bank" && i.Name == "Dreugh Wax").UniqueId;
            string waxIdAfter = v2.Items.First(i => i.Location == "Main Bank" && i.Name == "Dreugh Wax").UniqueId;
            Assert.Equal(waxIdBefore, waxIdAfter);
        }

        [Fact]
        public void MultiServerTtc_PricesNaAndEuIndependently_AndSyncedCacheOverridesStaleAddonDir()
        {
            string tempRoot = Path.Combine(Path.GetTempPath(), "ac_mttc_" + Guid.NewGuid().ToString("N"));
            string addonDir = Path.Combine(tempRoot, "ESO", "AddOns", "TamrielTradeCentre");
            string syncedDir = Path.Combine(tempRoot, "LocalAppData", "AccountCataloger", "ttc");
            Directory.CreateDirectory(addonDir);
            Directory.CreateDirectory(syncedDir);

            try
            {
                const string lookup = @"self.ItemLookUpTable={[""dreugh wax""]={[1900]=211,},}";
                const string priceNa = @"self.PriceTable={[""TimeStamp""]=100,[""Data""]={[211]={[4]={[1]={[-1]={[""A""]=8000,[""EC""]=10,},},},},}}";
                const string priceEu = @"self.PriceTable={[""TimeStamp""]=100,[""Data""]={[211]={[4]={[1]={[-1]={[""A""]=22000,[""EC""]=10,},},},},}}";

                File.WriteAllText(Path.Combine(addonDir, "ItemLookUpTable_EN.lua"), lookup);
                File.WriteAllText(Path.Combine(addonDir, "PriceTableNA.lua"), priceNa);
                File.SetLastWriteTimeUtc(Path.Combine(addonDir, "PriceTableNA.lua"), DateTime.UtcNow.AddDays(-5));

                File.WriteAllText(Path.Combine(syncedDir, "ItemLookUpTable_EN.lua"), lookup);
                File.WriteAllText(Path.Combine(syncedDir, "PriceTableNA.lua"), priceNa);
                File.WriteAllText(Path.Combine(syncedDir, "PriceTableEU.lua"), priceEu);

                // Synced cache is newer -> must win over stale AddOns dir
                string chosen = EsoPathDiscovery.FindTtcDirectory(Path.Combine(tempRoot, "ESO"), syncedDir);
                Assert.Equal(syncedDir, chosen);

                const string multiSv = @"
AccountCatalogerVars = {
    [""NA Megaserver""] = {
        [""@AccNA""] = { [""$AccountWide""] = { [""bank""] = { [""mainBank""] = { { [""id""] = 1, [""name""] = ""Dreugh Wax"", [""count""] = 1, [""quality""] = 5, [""specializedItemType""] = 1900 } } } } },
    },
    [""EU Megaserver""] = {
        [""@AccEU""] = { [""$AccountWide""] = { [""bank""] = { [""mainBank""] = { { [""id""] = 1, [""name""] = ""Dreugh Wax"", [""count""] = 1, [""quality""] = 5, [""specializedItemType""] = 1900 } } } } },
    },
}";
                var entries = SavedVarsLoader.UnwrapAccountCatalogerVars(LuaTableParser.ParseFile(multiSv));
                var naEngine = TtcPriceEngine.LoadFromDirectory(syncedDir, "NA Megaserver");
                var euEngine = TtcPriceEngine.LoadFromDirectory(syncedDir, "EU Megaserver");
                var vault = AlmanacVaultBuilder.Build(entries, new System.Collections.Generic.Dictionary<string, TtcPriceEngine>
                {
                    ["NA Megaserver"] = naEngine,
                    ["EU Megaserver"] = euEngine,
                });

                var naWax = vault.Items.First(i => i.Server == "NA Megaserver");
                var euWax = vault.Items.First(i => i.Server == "EU Megaserver");
                Assert.Equal(8000.0, naWax.TtcUnitPrice);
                Assert.Equal(22000.0, euWax.TtcUnitPrice);
            }
            finally
            {
                if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true);
            }
        }

        [Fact]
        public void AccountPrefsIsolation_CollectibleHiding_FullTabExport_AndImageNameNormalization()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "ac_alm_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            string svPath = Path.Combine(tempDir, "AccountCataloger.lua");
            string prefsDir = Path.Combine(tempDir, "prefs");

            const string lua = @"
AccountCatalogerVars = {
    [""NA Megaserver""] = {
        [""@Alpha""] = {
            [""$AccountWide""] = {
                [""bank""] = { [""mainBank""] = { { [""id""] = 1, [""name""] = ""Wax"", [""count""] = 1, [""quality""] = 5 } } },
                [""guildBanks""] = { { [""guildName""] = ""Trade"", [""items""] = { { [""id""] = 2, [""name""] = ""Guild Silk"", [""count""] = 3, [""quality""] = 2 } } } },
                [""collectibles""] = { { [""id""] = 70, [""name""] = ""Twin Arches"", [""category""] = ""Classic"", [""categoryType""] = 19, [""categoryTypeName""] = ""House"" } },
            },
        },
    },
    [""EU Megaserver""] = {
        [""@Beta""] = {
            [""$AccountWide""] = {
                [""bank""] = { [""mainBank""] = { { [""id""] = 3, [""name""] = ""Rosin"", [""count""] = 1, [""quality""] = 5 } } },
            },
        },
    },
}";
            File.WriteAllText(svPath, lua);

            try
            {
                Assert.Equal("Druidic Chair", UespImageService.CleanLookupName("Blueprint: Druidic Chair^n"));

                using var vm = new MainViewModel(Path.Combine(prefsDir, "preferences.json"), autoStartWatcher: false, searchDebounceMs: 0);
                vm.LoadDataFromFiles(svPath, null);

                // Toggle Guild Banks & hide Mount/House on @Alpha (NA Megaserver)
                vm.SelectedScope = "@Alpha (NA Megaserver)";
                vm.IncludeGuildBanks = true;
                var house = vm.FilteredHouses[0];
                vm.HideItemCommand.Execute(house);
                Assert.Empty(vm.FilteredHouses);

                // Export Current Tab CSV must STILL export full unfiltered Houses even with Hidden active
                string tabCsv = Path.Combine(tempDir, "houses_full.csv");
                vm.SelectedNavKey = "Houses";
                vm.ExportCurrentTabCsv(tabCsv);
                Assert.Contains("Twin Arches", File.ReadAllText(tabCsv));

                // Switching to @Beta (EU) must isolate IncludeGuildBanks = false
                vm.SelectedScope = "@Beta (EU Megaserver)";
                Assert.False(vm.IncludeGuildBanks);
                vm.SelectedScope = "@Alpha (NA Megaserver)";
                Assert.True(vm.IncludeGuildBanks);
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }
        }
    }
}
