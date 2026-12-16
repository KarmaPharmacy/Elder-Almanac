using System;
using System.IO;
using System.Linq;
using System.Text;
using AccountCataloger.Core.Models;
using AccountCataloger.Core.Parsing;
using AccountCataloger.Core.Services;
using AccountCataloger.Core.ViewModels;
using Xunit;

namespace AccountCataloger.Tests
{
    public sealed class PlacedFurnishingsTests
    {
        private const string SampleLookupLua = @"self.ItemLookUpTable = {
    [""alinor sconce, arched glass""] = { [0] = 91001 },
    [""elsweyr wall, stone""] = { [0] = 91002 },
}";

        private const string SamplePriceLua = @"self.PriceTable = {
    [""TimeStamp""] = 1796000000,
    [""Data""] = {
        [91001] = { [2] = { [1] = { [-1] = { [""A""] = 12000, [""S""] = 10000, [""SA""] = 10000, [""SE""] = 10, [""EC""] = 12 } } } },
        [91002] = { [1] = { [1] = { [-1] = { [""A""] = 5000, [""S""] = 4500, [""SA""] = 4500, [""SE""] = 8, [""EC""] = 6 } } } },
    },
}";

        private static string BuildPlacedHouseLua(long rootTs, int sconceCount = 6, int villaLimit = 700, long houseTs = 0)
        {
            long hTs = houseTs > 0 ? houseTs : rootTs;
            return $@"AccountCatalogerVars = {{
    [""NA Megaserver""] = {{
        [""@Decorator""] = {{
            [""$AccountWide""] = {{
                [""lastUpdated""] = {rootTs},
                [""bank""] = {{
                    [""mainBank""] = {{
                        {{
                            [""id""] = 91002,
                            [""name""] = ""Elsweyr Wall, Stone"",
                            [""count""] = 2,
                            [""quality""] = 2,
                            [""category""] = ""Furnishing"",
                            [""itemType""] = 61,
                            [""link""] = ""|H1:item:91002:30:1:0:0:0:0:0:0:0:0:0:0:0:0:0:0:0:0:0:0|h|h"",
                        }},
                    }},
                }},
                [""collectibles""] = {{
                    {{
                        [""id""] = 5001,
                        [""name""] = ""Grand Psijic Villa"",
                        [""category""] = ""Manor Houses"",
                        [""categoryType""] = 19,
                        [""categoryTypeName""] = ""House"",
                        [""zone""] = ""Artaeum"",
                        [""isPrimary""] = true,
                    }},
                }},
                [""houseLimits""] = {{
                    [62] = {{
                        [""houseId""] = 62,
                        [""collectibleId""] = 5001,
                        [""houseName""] = ""Grand Psijic Villa"",
                        [""zone""] = ""Artaeum"",
                        [""totalPlaced""] = {sconceCount + 1},
                        [""totalLimit""] = {villaLimit},
                        [""lastUpdated""] = {hTs},
                        [""breakdown""] = {{
                            {{ [""limitType""] = 0, [""label""] = ""Traditional Furnishings"", [""placed""] = {sconceCount}, [""limit""] = {villaLimit} }},
                            {{ [""limitType""] = 2, [""label""] = ""Collectible Furnishings"", [""placed""] = 1, [""limit""] = 110 }},
                        }},
                    }},
                }},
                [""placedFurnishings""] = {{
                    [62] = {{
                        [""houseId""] = 62,
                        [""collectibleId""] = 5001,
                        [""houseName""] = ""Grand Psijic Villa"",
                        [""zone""] = ""Artaeum"",
                        [""totalPlaced""] = {sconceCount + 1},
                        [""lastUpdated""] = {hTs},
                        [""items""] = {{
                            {{
                                [""id""] = 91001,
                                [""name""] = ""Alinor Sconce, Arched Glass"",
                                [""count""] = {sconceCount},
                                [""quality""] = 3,
                                [""bound""] = false,
                                [""category""] = ""Lighting"",
                                [""location""] = ""House: Grand Psijic Villa"",
                                [""link""] = ""|H1:item:91001:30:1:0:0:0:0:0:0:0:0:0:0:0:0:0:0:0:0:0:0|h|h"",
                            }},
                            {{
                                [""id""] = 0,
                                [""collectibleId""] = 8801,
                                [""name""] = ""Tythis Andromo, the Banker"",
                                [""count""] = 1,
                                [""quality""] = 5,
                                [""bound""] = true,
                                [""category""] = ""Collectible"",
                                [""location""] = ""House: Grand Psijic Villa"",
                            }},
                        }},
                    }},
                }},
            }},
        }},
    }},
}}";
        }

        [Fact]
        public void AlmanacVaultBuilder_ParsesPlacedFurnishingsAndHouseLimits_WithoutPollutingSellQueue()
        {
            var entries = SavedVarsLoader.UnwrapAccountCatalogerVars(LuaTableParser.ParseFile(BuildPlacedHouseLua(1796000000)));
            var ttc = TtcPriceEngine.LoadFromLuaStrings(SampleLookupLua, SamplePriceLua);

            AlmanacVault vault = AlmanacVaultBuilder.Build(entries, ttc);

            // Placed items parsed cleanly into vault.PlacedFurnishings
            Assert.Equal(2, vault.PlacedFurnishings.Count);
            var sconce = vault.PlacedFurnishings.Single(x => x.Name == "Alinor Sconce, Arched Glass");
            Assert.True(sconce.IsPlaced);
            Assert.True(sconce.IsFurnishing);
            Assert.Equal(6, sconce.Count);
            Assert.Equal("Grand Psijic Villa", sconce.HouseName);
            Assert.Equal("House: Grand Psijic Villa", sconce.Location);
            Assert.Equal(10000.0, sconce.TtcUnitPrice);
            Assert.Equal(60000.0, sconce.TtcTotalPrice);

            var assistant = vault.PlacedFurnishings.Single(x => x.Name == "Tythis Andromo, the Banker");
            Assert.True(assistant.IsBound);
            Assert.Equal(0.0, assistant.TtcTotalPrice);

            // Storage items stay clean and do not include placed furnishings
            Assert.Single(vault.Furnishings);
            Assert.Single(vault.Items);

            // House collectible receives exact placed counts and breakdown
            var villa = vault.Houses.Single(h => h.Id == 5001);
            Assert.True(villa.HasPlacementData);
            Assert.Equal(7, villa.PlacedFurnishingCount);
            Assert.Equal(700, villa.PlacementLimit);
            Assert.Equal("7 / 700 slots", villa.PlacementBudgetText);
            Assert.Contains("Traditional Furnishings: 6/700", villa.LimitBreakdownText);
            Assert.Contains("Collectible Furnishings: 1/110", villa.LimitBreakdownText);
        }

        [Fact]
        public void AccountMergeService_RescuesNewerPlacedHouseFromStaleOverwrite()
        {
            var fresh = SavedVarsLoader.UnwrapAccountCatalogerVars(LuaTableParser.ParseFile(BuildPlacedHouseLua(1796000500, sconceCount: 12, houseTs: 1796000500)));
            var stale = SavedVarsLoader.UnwrapAccountCatalogerVars(LuaTableParser.ParseFile(BuildPlacedHouseLua(1796000100, sconceCount: 3, houseTs: 1796000100)));

            AccountMergeResult res = AccountMergeService.Merge(stale, fresh);

            Assert.Single(res.ProtectedAccounts);
            Assert.Equal(MergeProtectionReason.StaleOverwriteBlocked, res.ProtectedAccounts[0].Reason);

            AlmanacVault vault = AlmanacVaultBuilder.Build(res.MergedEntries, TtcPriceEngine.Empty);
            Assert.Equal(12, vault.PlacedFurnishings.Single(x => x.Name == "Alinor Sconce, Arched Glass").Count);
            Assert.Equal(13, vault.Houses.Single().PlacedFurnishingCount);
        }

        [Fact]
        public void MainViewModel_FurnishingsSubModeAndHouseLightboxAndCsvExport_WorkCleanly()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "ac_placed_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            string svPath = Path.Combine(tempDir, "AccountCataloger.lua");
            string prefsPath = Path.Combine(tempDir, "preferences.json");
            File.WriteAllText(svPath, BuildPlacedHouseLua(1796000000));

            try
            {
                using var vm = new MainViewModel(prefsPath, autoStartWatcher: false, searchDebounceMs: 0);
                vm.LoadDataFromFiles(svPath, null);

                vm.SelectedNavKey = "Furnishings";
                Assert.True(vm.IsFurnishingsSection);
                Assert.True(vm.IsFurnishingsStorageMode);
                Assert.Single(vm.FilteredFurnishings);
                Assert.Equal("Elsweyr Wall, Stone", vm.FilteredFurnishings[0].Name);

                // Switch to Placed in Houses
                vm.SetFurnishingsSubModeCommand.Execute("Placed");
                Assert.True(vm.IsFurnishingsPlacedMode);
                Assert.Equal(2, vm.FilteredFurnishings.Count);
                Assert.Contains("House: Grand Psijic Villa", vm.LocationFilterOptions);

                // Export Current Tab CSV in Placed mode
                string placedCsv = Path.Combine(tempDir, "placed.csv");
                vm.ExportCurrentTabCsv(placedCsv);
                string csvText = File.ReadAllText(placedCsv, Encoding.UTF8);
                Assert.Contains("Alinor Sconce, Arched Glass", csvText);
                Assert.Contains("Grand Psijic Villa", csvText);

                // Switch to All Furnishings (Storage + Placed)
                vm.SetFurnishingsSubModeCommand.Execute("All");
                Assert.True(vm.IsFurnishingsAllMode);
                Assert.Equal(3, vm.FilteredFurnishings.Count);

                // ExportAllCsvs keeps 17 CSVs and includes placed furnishings in eso_furnishings.csv
                string exportDir = Path.Combine(tempDir, "all_exports");
                vm.ExportAllCsvs(exportDir);
                Assert.Equal(17, Directory.GetFiles(exportDir, "*.csv").Length);
                string allFurnCsv = File.ReadAllText(Path.Combine(exportDir, "eso_furnishings.csv"), Encoding.UTF8);
                Assert.Contains("Alinor Sconce, Arched Glass", allFurnCsv);
                Assert.Contains("Elsweyr Wall, Stone", allFurnCsv);

                // House gallery & Lightbox displays budget info
                vm.SelectedNavKey = "Houses";
                Assert.Single(vm.ActiveGalleryCards);
                Assert.Equal("7 / 700 slots", vm.ActiveGalleryCards[0].MetaRight);

                vm.OpenPreviewCommand.Execute(vm.ActiveGalleryCards[0]);
                Assert.True(vm.PreviewCard.IsOpen);
                Assert.Contains("7 / 700 slots", vm.PreviewCard.DetailLine);
                Assert.Contains("Traditional Furnishings: 6/700", vm.PreviewCard.DetailLine);
            }
            finally
            {
                try { Directory.Delete(tempDir, true); } catch { }
            }
        }
    }
}
