using System;
using System.IO;
using AccountCataloger.Core.Services;
using AccountCataloger.Core.ViewModels;
using Xunit;

namespace AccountCataloger.Tests
{
    public class GalleryAndLightboxTests
    {
        private const string LightboxLua = @"
AccountCatalogerVars = {
    [""NA Megaserver""] = {
        [""@Tester""] = {
            [""$AccountWide""] = {
                [""lastUpdated""] = 1796000000,
                [""collectibles""] = {
                    { [""id""] = 70, [""name""] = ""Twin Arches"", [""category""] = ""Classic Homes"", [""categoryType""] = 19, [""categoryTypeName""] = ""House"" },
                    { [""id""] = 71, [""name""] = ""Snugpod"", [""category""] = ""Small Homes"", [""categoryType""] = 19, [""categoryTypeName""] = ""House"" },
                    { [""id""] = 72, [""name""] = ""Grand Psijic Villa"", [""category""] = ""Notable Homes"", [""categoryType""] = 19, [""categoryTypeName""] = ""House"" },
                },
                [""antiquityLeads""] = {
                    { [""id""] = 5, [""name""] = ""Harpooner Lead"", [""zone""] = ""Shadowfen"", [""difficulty""] = ""Master"", [""expiresAt""] = 1900000000 },
                },
                [""antiquityCodex""] = {
                    [""summary""] = { [""totalEntries""] = 2, [""startedEntries""] = 2, [""masteredEntries""] = 1, [""recoveredTotal""] = 4 },
                    [""entries""] = {
                        { [""id""] = 5, [""name""] = ""Harpooner's Wading Kilt"", [""zone""] = ""Shadowfen"", [""difficulty""] = ""Mythic"", [""setName""] = ""Wading Kilt"", [""numRecovered""] = 2, [""loreAcquired""] = 3, [""loreTotal""] = 3 },
                        { [""id""] = 6, [""name""] = ""Al-Esh Ascension Coin"", [""zone""] = ""Western Skyrim"", [""difficulty""] = ""Master"", [""setName""] = """", [""numRecovered""] = 2, [""loreAcquired""] = 1, [""loreTotal""] = 3 },
                    },
                },
                [""achievements""] = {
                    [""summary""] = { [""earnedPoints""] = 150, [""totalPoints""] = 500, [""completedCount""] = 2, [""totalCount""] = 3 },
                    [""categories""] = {
                        { [""name""] = ""Quests"", [""earnedPoints""] = 100, [""totalPoints""] = 300, [""completedCount""] = 1, [""totalCount""] = 2 },
                        { [""name""] = ""Exploration"", [""earnedPoints""] = 50, [""totalPoints""] = 200, [""completedCount""] = 1, [""totalCount""] = 1 },
                    },
                    [""completed""] = {
                        { [""id""] = 1, [""name""] = ""Auridon Adventurer"", [""category""] = ""Quests"", [""points""] = 50 },
                        { [""id""] = 2, [""name""] = ""Skyshard Hunter"", [""category""] = ""Exploration"", [""points""] = 50 },
                    },
                    [""inProgress""] = {
                        { [""id""] = 3, [""name""] = ""Master Angler"", [""category""] = ""Exploration"", [""points""] = 50, [""current""] = 5, [""required""] = 12, [""percent""] = 41 },
                    },
                },
            },
        },
    },
}";

        [Fact]
        public void ResponsiveGallery_AdaptsColumnCountSafelyOnResize()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "ac_rg_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            string svPath = Path.Combine(tempDir, "AccountCataloger.lua");
            string prefsPath = Path.Combine(tempDir, "prefs.json");
            File.WriteAllText(svPath, LightboxLua);

            try
            {
                using var vm = new MainViewModel(prefsPath, autoStartWatcher: false);
                vm.LoadDataFromFiles(svPath, null);
                vm.SelectedNavKey = "Houses";

                vm.UpdateGalleryViewportWidth(0);
                Assert.True(vm.GalleryColumns >= 2);
                vm.UpdateGalleryViewportWidth(double.NaN);
                Assert.True(vm.GalleryColumns >= 2);

                vm.UpdateGalleryViewportWidth(620);
                Assert.Equal(2, vm.GalleryColumns);
                Assert.Equal(2, vm.ActiveGalleryRows.Count); // 3 cards across 2 columns -> 2 rows

                vm.UpdateGalleryViewportWidth(1300);
                Assert.True(vm.GalleryColumns >= 5);
                Assert.Single(vm.ActiveGalleryRows); // All 3 cards fit on 1 row
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }
        }

        [Fact]
        public void LightboxCycling_HiResCacheSeparation_AndAchievementCategoryClickFilter_WorkCleanly()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "ac_lb_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            string svPath = Path.Combine(tempDir, "AccountCataloger.lua");
            string prefsPath = Path.Combine(tempDir, "prefs.json");
            File.WriteAllText(svPath, LightboxLua);

            try
            {
                using var imgSvc = new UespImageService(Path.Combine(tempDir, "imgcache"));
                Assert.NotEqual(imgSvc.GetDiskCachePath("Twin Arches"), imgSvc.GetHighResDiskCachePath("Twin Arches"));

                using var vm = new MainViewModel(prefsPath, autoStartWatcher: false);
                vm.LoadDataFromFiles(svPath, null);
                vm.SelectedNavKey = "Houses";

                // Open lightbox on first house
                vm.OpenPreviewCommand.Execute(vm.FilteredHouses[0]);
                Assert.True(vm.PreviewCard.IsOpen);
                string firstTitle = vm.PreviewCard.Title;
                Assert.Equal("1 / 3", vm.PreviewCard.PositionText);

                vm.NextPreviewCommand.Execute(null);
                Assert.NotEqual(firstTitle, vm.PreviewCard.Title);
                Assert.Equal("2 / 3", vm.PreviewCard.PositionText);

                vm.PreviousPreviewCommand.Execute(null);
                Assert.Equal(firstTitle, vm.PreviewCard.Title);

                // Toggle hide current from inside Lightbox
                vm.ToggleHideCurrentPreviewCommand.Execute(null);
                Assert.Equal(2, vm.FilteredHouses.Count);

                // Achievement category click filters Completed & InProgress; second click clears
                vm.SelectedNavKey = "Achievements";
                Assert.Equal(2, vm.FilteredAchievements.Count);
                vm.FilterAchievementsByCategoryCommand.Execute("Exploration");
                Assert.Single(vm.FilteredAchievements);
                Assert.Single(vm.FilteredInProgressAchievements);
                vm.FilterAchievementsByCategoryCommand.Execute("Exploration");
                Assert.Equal(2, vm.FilteredAchievements.Count);

                // Antiquities Leads <-> Codex mode toggle + ExportCurrentTabCsv honors Codex & Accomplishments
                vm.SelectedNavKey = "Antiquities";
                Assert.Equal("Leads", vm.AntiquitiesSubMode);
                vm.AntiquitiesSubMode = "Codex";
                Assert.Equal(2, vm.FilteredCodex.Count);

                string codexCsv = Path.Combine(tempDir, "tab_codex.csv");
                vm.ExportCurrentTabCsv(codexCsv);
                Assert.Contains("Harpooner's Wading Kilt", File.ReadAllText(codexCsv));

                vm.SelectedNavKey = "Accomplishments";
                string accCsv = Path.Combine(tempDir, "tab_accomplishments.csv");
                vm.ExportCurrentTabCsv(accCsv);
                Assert.Contains("Master Angler", File.ReadAllText(accCsv));

                // Toggle hide inside Lightbox when IncludeHidden == true keeps Lightbox open & flips text
                vm.SelectedNavKey = "Houses";
                vm.IncludeHidden = true;
                var unhiddenHouse = vm.FilteredHouses[0].Name == firstTitle ? vm.FilteredHouses[1] : vm.FilteredHouses[0];
                vm.OpenPreviewCommand.Execute(unhiddenHouse);
                Assert.False(vm.PreviewCard.IsCurrentHidden);
                vm.ToggleHideCurrentPreviewCommand.Execute(null);
                Assert.True(vm.PreviewCard.IsOpen);
                Assert.True(vm.PreviewCard.IsCurrentHidden);
                Assert.Equal("Restore Item", vm.PreviewCard.HideToggleButtonText);
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }
        }

        [Fact]
        public async System.Threading.Tasks.Task RapidConcurrentPreviewCycling_DoesNotThrowObjectDisposed()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "ac_race_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            string svPath = Path.Combine(tempDir, "AccountCataloger.lua");
            string prefsPath = Path.Combine(tempDir, "prefs.json");
            File.WriteAllText(svPath, LightboxLua);

            try
            {
                using var vm = new MainViewModel(prefsPath, autoStartWatcher: false, searchDebounceMs: 0);
                vm.LoadDataFromFiles(svPath, null);
                vm.SelectedNavKey = "Houses";

                for (int i = 0; i < 20; i++)
                {
                    vm.OpenPreviewCommand.Execute(vm.FilteredHouses[i % vm.FilteredHouses.Count]);
                }
                await System.Threading.Tasks.Task.Delay(60);
                vm.ClosePreview();
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }
        }

        [Fact]
        public async System.Threading.Tasks.Task AsyncLoad_DispatchesViaExplicitUiDispatcher_AndClearsBusyState()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "ac_disp_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            string svPath = Path.Combine(tempDir, "AccountCataloger.lua");
            string prefsPath = Path.Combine(tempDir, "prefs.json");
            File.WriteAllText(svPath, LightboxLua);

            try
            {
                int dispatched = 0;
                using var vm = new MainViewModel(prefsPath, autoStartWatcher: false, searchDebounceMs: 0, uiDispatcher: action =>
                {
                    dispatched++;
                    action();
                });

                await vm.LoadDataFromFilesAsync(svPath, null);
                Assert.True(vm.HasData);
                Assert.False(vm.IsBusy);
                Assert.True(dispatched >= 2);
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }
        }
    }
}
