using System;
using System.IO;
using System.Linq;
using AccountCataloger.Core.Models;
using AccountCataloger.Core.Parsing;
using AccountCataloger.Core.Services;
using AccountCataloger.Core.ViewModels;
using Xunit;

namespace AccountCataloger.Tests
{
    public class CollectiblesSortAndSetBonusesTests
    {
        private const string SampleLua = @"
AccountCatalogerVars = {
    [""NA Megaserver""] = {
        [""@Tester""] = {
            [""$AccountWide""] = {
                [""lastUpdated""] = 1796500000,
                [""collectibles""] = {
                    {
                        [""id""] = 300, [""name""] = ""Fezez the Merchant"", [""category""] = ""Merchants"",
                        [""categoryType""] = 8, [""categoryTypeName""] = ""Assistant"",
                        [""isFavorite""] = false, [""isActive""] = true, [""hint""] = ""Crown Store"",
                    },
                    {
                        [""id""] = 100, [""name""] = ""Dremora Butler"", [""category""] = ""Bankers"",
                        [""categoryType""] = 8, [""categoryTypeName""] = ""Assistant"",
                        [""isFavorite""] = true, [""isActive""] = false, [""hint""] = ""Crown Store"",
                    },
                    {
                        [""id""] = 500, [""name""] = ""Amber Plasm"", [""category""] = ""Dungeon Skins"",
                        [""categoryType""] = 11, [""categoryTypeName""] = ""Skin"",
                        [""isFavorite""] = true, [""isActive""] = true, [""hint""] = ""Ruins of Mazzatun"",
                    },
                    {
                        [""id""] = 200, [""name""] = ""Scholar Personality"", [""category""] = ""Emotes & Moods"",
                        [""categoryType""] = 12, [""categoryTypeName""] = ""Personality"",
                        [""isFavorite""] = false, [""isActive""] = false, [""hint""] = ""Crown Store"",
                    },
                },
                [""setCollections""] = {
                    [""summary""] = { [""unlockedPieces""] = 32, [""totalPieces""] = 44, [""completedSets""] = 1, [""totalSets""] = 2 },
                    [""sets""] = {
                        {
                            [""id""] = 247,
                            [""name""] = ""Mother's Sorrow"",
                            [""category""] = ""Deshaan"",
                            [""unlocked""] = 22,
                            [""total""] = 22,
                            [""complete""] = true,
                            [""bonuses""] = {
                                { [""pieces""] = 2, [""text""] = ""|cffffff1096|r Maximum Magicka"" },
                                { [""pieces""] = 3, [""text""] = ""Adds |cffffff657|r Critical Chance"" },
                                { [""pieces""] = 4, [""text""] = ""Adds 657 Critical Chance"" },
                                { [""pieces""] = 5, [""text""] = ""Adds 1528 Critical Chance"" },
                            },
                        },
                        {
                            [""id""] = 590,
                            [""name""] = ""Perfected Whorl of the Depths"",
                            [""category""] = ""Dreadsail Reef"",
                            [""unlocked""] = 10,
                            [""total""] = 22,
                            [""bonuses""] = {
                                { [""pieces""] = 2, [""text""] = ""Adds 129 Weapon and Spell Damage"" },
                                { [""pieces""] = 5, [""text""] = ""Light attacks apply a 6m frost whirlpool."", [""perfected""] = true },
                            },
                        },
                        {
                            [""id""] = 999,
                            [""name""] = ""Legacy Unscanned Set"",
                            [""category""] = ""Stonefalls"",
                            [""unlocked""] = 5,
                            [""total""] = 22,
                        },
                    },
                },
            },
        },
    },
}";

        [Fact]
        public void Collectibles_SupportsFinerSortModes_TypeCategoryCascadingFilters_AndFavoritesFilter()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "ac_colsrt_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            string svPath = Path.Combine(tempDir, "AccountCataloger.lua");
            string prefsPath = Path.Combine(tempDir, "preferences.json");
            File.WriteAllText(svPath, SampleLua);

            try
            {
                using var vm = new MainViewModel(prefsPath, autoStartWatcher: false, searchDebounceMs: 0);
                vm.LoadDataFromFiles(svPath, null);
                vm.SelectedNavKey = "Collectibles";

                Assert.True(vm.IsCollectiblesSection);
                Assert.Contains("All Types", vm.CollectibleTypeFilterOptions);
                Assert.Contains("Assistant", vm.CollectibleTypeFilterOptions);
                Assert.Contains("Skin", vm.CollectibleTypeFilterOptions);
                Assert.Contains("Name (A → Z)", vm.CollectibleSortOptions);
                Assert.Contains("Favorites First", vm.CollectibleSortOptions);
                Assert.Contains("Unlocked ID (Newest)", vm.CollectibleSortOptions);

                // Sort by Name (A -> Z)
                vm.CollectibleSortOption = "Name (A → Z)";
                Assert.Equal(new[] { "Amber Plasm", "Dremora Butler", "Fezez the Merchant", "Scholar Personality" },
                    vm.FilteredCollectibles.Select(c => c.Name).ToArray());

                // Sort by Name (Z -> A)
                vm.CollectibleSortOption = "Name (Z → A)";
                Assert.Equal(new[] { "Scholar Personality", "Fezez the Merchant", "Dremora Butler", "Amber Plasm" },
                    vm.FilteredCollectibles.Select(c => c.Name).ToArray());

                // Sort by Favorites First -> Active First
                vm.CollectibleSortOption = "Favorites First";
                Assert.Equal("Amber Plasm", vm.FilteredCollectibles[0].Name); // Favorite + Active
                Assert.Equal("Dremora Butler", vm.FilteredCollectibles[1].Name); // Favorite

                // Sort by Unlocked ID (Newest)
                vm.CollectibleSortOption = "Unlocked ID (Newest)";
                Assert.Equal(new[] { 500L, 300L, 200L, 100L },
                    vm.FilteredCollectibles.Select(c => c.Id).ToArray());

                // Filter by Type -> cascades Categories
                vm.CollectibleTypeFilter = "Assistant";
                Assert.Equal(2, vm.FilteredCollectibles.Count);
                Assert.Contains("Bankers", vm.CollectibleCategoryFilterOptions);
                Assert.Contains("Merchants", vm.CollectibleCategoryFilterOptions);
                Assert.DoesNotContain("Dungeon Skins", vm.CollectibleCategoryFilterOptions);

                vm.CollectibleCategoryFilter = "Bankers";
                Assert.Single(vm.FilteredCollectibles);
                Assert.Equal("Dremora Butler", vm.FilteredCollectibles[0].Name);

                // Favorites Only toggle
                vm.CollectibleTypeFilter = "All Types";
                vm.CollectibleFavoritesOnly = true;
                Assert.Equal(2, vm.FilteredCollectibles.Count);
                Assert.All(vm.FilteredCollectibles, c => Assert.True(c.IsFavorite));
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }
        }

        [Fact]
        public void SetCollections_ParsesSetBonuses_AndOpensPopupLightboxWithBonusesAndCycling()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "ac_setbonus_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            string svPath = Path.Combine(tempDir, "AccountCataloger.lua");
            string prefsPath = Path.Combine(tempDir, "preferences.json");
            File.WriteAllText(svPath, SampleLua);

            try
            {
                using var vm = new MainViewModel(prefsPath, autoStartWatcher: false, searchDebounceMs: 0);
                vm.LoadDataFromFiles(svPath, null);
                vm.SelectedNavKey = "Sets";

                var ms = vm.FilteredSets.Single(s => s.Name == "Mother's Sorrow");
                Assert.True(ms.HasBonuses);
                Assert.Equal(4, ms.Bonuses.Count);
                Assert.Equal(2, ms.Bonuses[0].PiecesRequired);
                Assert.Equal("1096 Maximum Magicka", ms.Bonuses[0].Description); // Color markup stripped cleanly
                Assert.Equal("(2 items)", ms.Bonuses[0].PieceBadge);

                var whorl = vm.FilteredSets.Single(s => s.Name == "Perfected Whorl of the Depths");
                Assert.True(whorl.Bonuses[1].IsPerfected);
                Assert.Contains("Perfected", whorl.Bonuses[1].PieceBadge);

                // Open Popup on Set with bonuses
                vm.OpenPreviewForObject(ms);
                Assert.True(vm.PreviewCard.IsOpen);
                Assert.True(vm.PreviewCard.HasSetBonuses);
                Assert.False(vm.PreviewCard.ShowMissingSetBonusesHint);
                Assert.Equal(4, vm.PreviewCard.SetBonuses.Count);
                Assert.True(vm.PreviewCard.HasWikiUrl);
                Assert.True(vm.PreviewCard.CanCycle);

                // Cycle to next set via Lightbox controls
                Assert.True(vm.NextPreviewCommand.CanExecute(null));
                vm.NextPreviewCommand.Execute(null);
                Assert.NotEqual("Mother's Sorrow", vm.PreviewCard.Title);

                // Open Popup on Legacy set with no bonuses -> shows helpful hint
                var legacy = vm.FilteredSets.Single(s => s.Name == "Legacy Unscanned Set");
                vm.OpenPreviewForObject(legacy);
                Assert.False(vm.PreviewCard.HasSetBonuses);
                Assert.True(vm.PreviewCard.ShowMissingSetBonusesHint);

                vm.ClosePreview();
                Assert.False(vm.PreviewCard.HasSetBonuses);
                Assert.False(vm.PreviewCard.ShowMissingSetBonusesHint);
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }
        }

        [Fact]
        public void AddonLua_IncludesSetBonusCollectionScanner()
        {
            string? dir = AppDomain.CurrentDomain.BaseDirectory;
            while (!string.IsNullOrEmpty(dir) && !File.Exists(Path.Combine(dir, "AccountCataloger.txt")))
                dir = Path.GetDirectoryName(dir);

            Assert.False(string.IsNullOrEmpty(dir));
            string lua = File.ReadAllText(Path.Combine(dir!, "AccountCataloger.lua"));

            Assert.Contains("GetItemSetInfo", lua);
            Assert.Contains("GetItemSetBonusInfo", lua);
            Assert.Contains("bonuses", lua);
        }
    }
}
