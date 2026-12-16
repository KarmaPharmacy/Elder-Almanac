using System;
using System.IO;
using System.Linq;
using AccountCataloger.Core.Services;
using AccountCataloger.Core.ViewModels;
using Xunit;

namespace AccountCataloger.Tests
{
    public class MainViewModelTests
    {
        private const string SampleLua = @"
AccountCatalogerVars = {
    [""NA Megaserver""] = {
        [""@Tester""] = {
            [""$AccountWide""] = {
                [""lastUpdated""] = 1795900000,
                [""accountCurrencies""] = { [""bankGold""] = 100000, [""transmuteCrystals""] = 300 },
                [""characters""] = {
                    [""1""] = {
                        [""name""] = ""MainHero"",
                        [""level""] = 50,
                        [""championPoints""] = 2000,
                        [""class""] = ""Templar"",
                        [""race""] = ""Breton"",
                        [""alliance""] = 3,
                        [""currencies""] = { [""gold""] = 50000 },
                        [""backpack""] = {
                            { [""id""] = 54173, [""name""] = ""Dreugh Wax"", [""count""] = 10, [""quality""] = 5, [""category""] = ""Upgrade"" },
                        },
                        [""worn""] = {},
                    },
                },
                [""guildBanks""] = {
                    [""1""] = {
                        [""guildName""] = ""Trade Guild"",
                        [""items""] = {
                            { [""id""] = 54177, [""name""] = ""Rosin"", [""count""] = 20, [""quality""] = 5, [""category""] = ""Upgrade"" },
                        },
                    },
                },
                [""collectibles""] = {
                    { [""id""] = 70, [""name""] = ""Twin Arches"", [""category""] = ""Classic Homes"", [""categoryType""] = 19, [""categoryTypeName""] = ""House"" },
                    { [""id""] = 10, [""name""] = ""Adamant Dwarven Horse"", [""category""] = ""Mounts"", [""categoryType""] = 2, [""categoryTypeName""] = ""Mount"" },
                },
            },
        },
    },
}";

        [Fact]
        public void LoadFromPaths_PopulatesSummaryMetricsAndAccountScopes()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "ac_vm_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            string svPath = Path.Combine(tempDir, "AccountCataloger.lua");
            string prefsPath = Path.Combine(tempDir, "prefs.json");
            File.WriteAllText(svPath, SampleLua);

            try
            {
                using var vm = new MainViewModel(prefsPath, autoStartWatcher: false);
                vm.LoadDataFromFiles(svPath, null);

                Assert.True(vm.HasData);
                Assert.Contains("All Accounts", vm.AccountScopes);
                Assert.Contains("@Tester (NA Megaserver)", vm.AccountScopes);
                Assert.Equal(1, vm.SummaryMetrics.CharacterCount);
                Assert.Equal(150000L, vm.SummaryMetrics.TotalCurrencyGold);
                Assert.Equal(1, vm.SummaryMetrics.HouseCount);
                Assert.Equal(1, vm.SummaryMetrics.MountCount);
                Assert.Equal(1, vm.SummaryMetrics.VisibleItemStackCount);
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }
        }

        [Fact]
        public void GuildBankToggleAndHideUndo_UpdateCountsAndPersistCleanly()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "ac_vm2_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            string svPath = Path.Combine(tempDir, "AccountCataloger.lua");
            string prefsPath = Path.Combine(tempDir, "prefs.json");
            File.WriteAllText(svPath, SampleLua);

            try
            {
                using var vm = new MainViewModel(prefsPath, autoStartWatcher: false);
                vm.LoadDataFromFiles(svPath, null);

                Assert.False(vm.IncludeGuildBanks);
                Assert.Single(vm.FilteredInventory);

                vm.IncludeGuildBanks = true;
                Assert.Equal(2, vm.FilteredInventory.Count);

                var wax = vm.FilteredInventory.First(i => i.Name == "Dreugh Wax");
                vm.HideItemCommand.Execute(wax);
                Assert.Single(vm.FilteredInventory);
                Assert.Single(vm.HiddenInventory);
                Assert.True(vm.IsUndoToastVisible);

                vm.UndoLastHideCommand.Execute(null);
                Assert.Equal(2, vm.FilteredInventory.Count);
                Assert.Empty(vm.HiddenInventory);
                Assert.False(vm.IsUndoToastVisible);

                var reloadedPrefs = UserPreferencesStore.Load(EsoPathDiscovery.GetScopedPreferencesPath(prefsPath, "All Accounts"));
                Assert.True(reloadedPrefs.IncludeGuildBanks);
                Assert.Empty(reloadedPrefs.HiddenItemIds);
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }
        }
    }
}
