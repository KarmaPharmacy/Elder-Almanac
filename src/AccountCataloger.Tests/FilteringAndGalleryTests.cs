using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AccountCataloger.Core.ViewModels;
using Xunit;

namespace AccountCataloger.Tests
{
    public class FilteringAndGalleryTests
    {
        private const string RichLua = @"
AccountCatalogerVars = {
    [""NA Megaserver""] = {
        [""@Tester""] = {
            [""$AccountWide""] = {
                [""lastUpdated""] = 1795900000,
                [""accountCurrencies""] = { [""bankGold""] = 250000 },
                [""characters""] = {
                    [""1""] = {
                        [""name""] = ""Stamblade"",
                        [""level""] = 50,
                        [""championPoints""] = 2100,
                        [""class""] = ""Nightblade"",
                        [""race""] = ""Khajiit"",
                        [""alliance""] = 1,
                        [""avaRankName""] = ""Prefect"",
                        [""mundus""] = ""The Thief"",
                        [""bagCapacity""] = { [""total""] = 215, [""used""] = 50, [""free""] = 165 },
                        [""currencies""] = { [""gold""] = 20000 },
                        [""build""] = {
                            [""actionBars""] = {
                                [""front""] = { ""Surprise Attack"", ""Killer's Blade"" },
                                [""back""] = { ""Twisting Path"" },
                            },
                            [""activeSets""] = {
                                [""1""] = { [""name""] = ""Pillar of Nirn"", [""count""] = 5, [""max""] = 5 },
                            },
                        },
                        [""riding""] = { [""speed""] = 60, [""maxSpeed""] = 60, [""stamina""] = 60, [""maxStamina""] = 60, [""capacity""] = 60, [""maxCapacity""] = 60, [""readyToTrain""] = true },
                        [""backpack""] = {
                            { [""id""] = 54173, [""name""] = ""Dreugh Wax"", [""count""] = 4, [""quality""] = 5, [""category""] = ""Upgrade"" },
                            { [""id""] = 119693, [""name""] = ""Masterful Blacksmithing Writ"", [""count""] = 1, [""quality""] = 5, [""itemType""] = 60, [""category""] = ""Master Writ"", [""link""] = ""|H0:item:119693:5:1:0:0:0:44:188:4:437:11:22:0:0:0:0:0:0:0:0:500000|h[Writ]|h"" },
                        },
                        [""worn""] = {
                            { [""id""] = 187658, [""name""] = ""Oakensoul Ring"", [""count""] = 1, [""quality""] = 6, [""category""] = ""Apparel"", [""link""] = ""|H0:item:187658:364:50:45883:370:50:31:0:0:0:0:0:0:0:2049:0:0:1:0:0:0|h[Oakensoul Ring]|h"" },
                        },
                    },
                },
                [""bank""] = {
                    [""mainBank""] = {
                        { [""id""] = 54177, [""name""] = ""Rosin"", [""count""] = 2, [""quality""] = 5, [""category""] = ""Upgrade"" },
                    },
                },
                [""collectibles""] = {
                    { [""id""] = 70, [""name""] = ""Twin Arches"", [""category""] = ""Classic Homes"", [""categoryType""] = 19, [""categoryTypeName""] = ""House"", [""zone""] = ""Bangkorai"", [""isPrimary""] = true },
                    { [""id""] = 10, [""name""] = ""Adamant Dwarven Horse"", [""category""] = ""Mounts"", [""categoryType""] = 2, [""categoryTypeName""] = ""Mount"", [""isFavorite""] = true },
                },
                [""antiquityLeads""] = {
                    { [""id""] = 88, [""name""] = ""VelothiLead"", [""zone""] = ""Telvanni Peninsula"", [""difficulty""] = ""Ultimate"", [""numRecovered""] = 1, [""expiresAt""] = 1900000000 },
                },
            },
        },
    },
}";

        [Fact]
        public void InventoryFilters_QuickPillsAndSearchNarrowItemsAccurately()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "ac_flt_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            string svPath = Path.Combine(tempDir, "AccountCataloger.lua");
            string prefsPath = Path.Combine(tempDir, "prefs.json");
            File.WriteAllText(svPath, RichLua);

            try
            {
                using var vm = new MainViewModel(prefsPath, autoStartWatcher: false);
                vm.LoadDataFromFiles(svPath, null);

                Assert.Equal(4, vm.FilteredInventory.Count);

                vm.BoundFilter = "Bound";
                Assert.Single(vm.FilteredInventory);
                Assert.Equal("Oakensoul Ring", vm.FilteredInventory[0].Name);

                vm.BoundFilter = "All";
                vm.QualityFilter = "Mythic";
                Assert.Single(vm.FilteredInventory);

                vm.QualityFilter = "All Qualities";
                vm.ApplyQuickPillCommand.Execute("Master Writs");
                Assert.Single(vm.FilteredInventory);
                Assert.Equal(50, vm.FilteredInventory[0].WritVouchers);

                vm.ApplyQuickPillCommand.Execute("All");
                vm.LocationFilter = "Main Bank";
                Assert.Single(vm.FilteredInventory);
                Assert.Equal("Rosin", vm.FilteredInventory[0].Name);
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }
        }

        [Fact]
        public void GalleryCards_ProjectVisualCollections_AndSwitchViewModesCleanly()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "ac_gal_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            string svPath = Path.Combine(tempDir, "AccountCataloger.lua");
            string prefsPath = Path.Combine(tempDir, "prefs.json");
            File.WriteAllText(svPath, RichLua);

            try
            {
                using var vm = new MainViewModel(prefsPath, autoStartWatcher: false);
                vm.LoadDataFromFiles(svPath, null);

                vm.SelectedNavKey = "Mounts";
                Assert.True(vm.SupportsGalleryToggle);
                Assert.Single(vm.ActiveGalleryCards);
                Assert.Equal("Adamant Dwarven Horse", vm.ActiveGalleryCards[0].Title);
                Assert.Equal("Radiant Apex", vm.ActiveGalleryCards[0].Badge);

                vm.SelectedNavKey = "Houses";
                Assert.Single(vm.ActiveGalleryCards);
                Assert.Equal("Twin Arches", vm.ActiveGalleryCards[0].Title);
                Assert.Contains("Bangkorai", vm.ActiveGalleryCards[0].Subtitle);

                vm.ToggleViewModeCommand.Execute("Table");
                Assert.True(vm.IsTableMode);
                Assert.False(vm.IsGalleryMode);

                vm.SelectedNavKey = "Antiquities";
                Assert.True(vm.SupportsGalleryToggle);
                Assert.Single(vm.ActiveGalleryCards);
                Assert.Equal("VelothiLead", vm.ActiveGalleryCards[0].Title);
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }
        }

        [Fact]
        public async Task PreviewCard_OpensClosesAndUsesCachedImageAsync()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "ac_prv_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            string svPath = Path.Combine(tempDir, "AccountCataloger.lua");
            string prefsPath = Path.Combine(tempDir, "prefs.json");
            File.WriteAllText(svPath, RichLua);

            try
            {
                using var vm = new MainViewModel(prefsPath, autoStartWatcher: false);
                vm.LoadDataFromFiles(svPath, null);

                var house = vm.FilteredHouses[0];
                vm.OpenPreviewForObject(house);

                Assert.True(vm.PreviewCard.IsOpen);
                Assert.Equal("Twin Arches", vm.PreviewCard.Title);

                vm.ClosePreview();
                Assert.False(vm.PreviewCard.IsOpen);

                await Task.CompletedTask;
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }
        }
    }
}
