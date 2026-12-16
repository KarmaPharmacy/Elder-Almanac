using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using AccountCataloger.Core.Models;
using AccountCataloger.Core.Parsing;
using AccountCataloger.Core.Serialization;
using AccountCataloger.Core.Services;
using Xunit;

namespace AccountCataloger.Tests
{
    public class PersistenceAndExportTests
    {
        [Fact]
        public void EsoPathDiscovery_SelectsCustomOrValidSavedVarsAndTtcDirectories()
        {
            string tempRoot = Path.Combine(Path.GetTempPath(), "ac_paths_" + Guid.NewGuid().ToString("N"));
            try
            {
                string docLive = Path.Combine(tempRoot, "Docs", "Elder Scrolls Online", "live");
                string odLive = Path.Combine(tempRoot, "OneDrive", "Elder Scrolls Online", "live");
                string svDir = Path.Combine(odLive, "SavedVariables");
                string ttcAddonDir = Path.Combine(odLive, "AddOns", "TamrielTradeCentre");
                string localTtcDir = Path.Combine(tempRoot, "LocalAppData", "AccountCataloger", "ttc");

                Directory.CreateDirectory(Path.Combine(docLive, "SavedVariables"));
                Directory.CreateDirectory(svDir);
                Directory.CreateDirectory(ttcAddonDir);
                File.WriteAllText(Path.Combine(svDir, "AccountCataloger.lua"), "AccountCatalogerVars = {}");
                File.WriteAllText(Path.Combine(ttcAddonDir, "PriceTableNA.lua"), "self.PriceTable={}");

                string? discovered = EsoPathDiscovery.FindSavedVariablesPath(null, new[] { docLive, odLive });
                Assert.Equal(Path.Combine(svDir, "AccountCataloger.lua"), discovered);

                string customSv = Path.Combine(tempRoot, "Custom.lua");
                File.WriteAllText(customSv, "AccountCatalogerVars = {}");
                Assert.Equal(customSv, EsoPathDiscovery.FindSavedVariablesPath(customSv, new[] { docLive, odLive }));

                string ttcFound = EsoPathDiscovery.FindTtcDirectory(odLive, localTtcDir);
                Assert.Equal(ttcAddonDir, ttcFound);

                string ttcFallback = EsoPathDiscovery.FindTtcDirectory(docLive, localTtcDir);
                Assert.Equal(localTtcDir, ttcFallback);
            }
            finally
            {
                if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true);
            }
        }

        [Fact]
        public void UserPreferencesStore_RoundTripsAndSurvivesCorruptJson()
        {
            string tempFile = Path.Combine(Path.GetTempPath(), "ac_prefs_" + Guid.NewGuid().ToString("N"), "prefs.json");
            try
            {
                var prefs = new UserPreferences
                {
                    SavedVarsPathOverride = @"C:\ESO\AccountCataloger.lua",
                    IncludeGuildBanks = true,
                    IncludeHidden = false,
                    SelectedScope = "@Alpha (NA Megaserver)",
                    SelectedNavKey = "Mounts",
                };
                prefs.HiddenItemIds.Add("NA|@Alpha|Main Bank|54173");
                prefs.HiddenItemIds.Add("NA|@Alpha|Main Bank|54177");

                UserPreferencesStore.Save(prefs, tempFile);
                var loaded = UserPreferencesStore.Load(tempFile);

                Assert.Equal(prefs.SavedVarsPathOverride, loaded.SavedVarsPathOverride);
                Assert.True(loaded.IncludeGuildBanks);
                Assert.Equal("Mounts", loaded.SelectedNavKey);
                Assert.Equal(2, loaded.HiddenItemIds.Count);
                Assert.Contains("NA|@Alpha|Main Bank|54173", loaded.HiddenItemIds);

                File.WriteAllText(tempFile, "{ corrupt json !!!");
                var safeDefault = UserPreferencesStore.Load(tempFile);
                Assert.NotNull(safeDefault);
                Assert.False(safeDefault.IncludeGuildBanks);
                Assert.Empty(safeDefault.HiddenItemIds);
            }
            finally
            {
                string? dir = Path.GetDirectoryName(tempFile);
                if (dir != null && Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void EsoFileWatcherService_DebouncesBurstWritesIntoSingleNotification()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "ac_watch_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            string targetFile = Path.Combine(tempDir, "AccountCataloger.lua");
            File.WriteAllText(targetFile, "AccountCatalogerVars = {}");

            try
            {
                int fireCount = 0;
                using var firedSignal = new ManualResetEventSlim(false);
                using (var watcher = new EsoFileWatcherService(targetFile, debounceMs: 120))
                {
                    watcher.FileUpdated += (_, _) =>
                    {
                        Interlocked.Increment(ref fireCount);
                        firedSignal.Set();
                    };

                    // Rapid burst writes inside debounce window
                    for (int i = 0; i < 4; i++)
                    {
                        File.WriteAllText(targetFile, $"AccountCatalogerVars = {{ version = {i} }}");
                        Thread.Sleep(25);
                    }

                    Assert.True(firedSignal.Wait(TimeSpan.FromSeconds(4)), "File watcher did not fire after debounce.");
                    Thread.Sleep(250); // Ensure no duplicate trailing events
                }

                Assert.Equal(1, fireCount);
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }
        }

        [Fact]
        public void UespImageService_UsesPreSeededDiskCacheWithoutNetwork()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "ac_imgs_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                string seedJsonPath = Path.Combine(tempDir, "eso_image_cache.json");
                File.WriteAllText(seedJsonPath, "{\"Twin Arches\":\"https://en.uesp.net/wiki/File:ON-house-Twin_Arches.jpg\"}");

                var svc = new UespImageService(tempDir, new[] { seedJsonPath });
                string expectedImgPath = svc.GetDiskCachePath("Twin Arches");
                Directory.CreateDirectory(Path.GetDirectoryName(expectedImgPath)!);
                File.WriteAllBytes(expectedImgPath, new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 });

                string? hit = svc.TryGetCachedImagePath("Twin Arches");
                Assert.Equal(expectedImgPath, hit);
                Assert.Equal("https://en.uesp.net/wiki/File:ON-house-Twin_Arches.jpg", svc.TryGetKnownUrl("Twin Arches"));
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }
        }

        [Fact]
        public void UespImageService_BuildCandidateDownloadUrls_PrefersWpProxyForUespCdn()
        {
            var urls = UespImageService.BuildCandidateDownloadUrls("https://images.uesp.net/a/ab/ON-icon-armor-Oakensoul_Ring.png");
            Assert.Equal(2, urls.Count);
            Assert.StartsWith("https://i0.wp.com/images.uesp.net/", urls[0], StringComparison.OrdinalIgnoreCase);
            Assert.Equal("https://images.uesp.net/a/ab/ON-icon-armor-Oakensoul_Ring.png", urls[1]);

            var wikiUrls = UespImageService.BuildCandidateDownloadUrls("https://en.uesp.net/wiki/File:ON-icon-High_Isle.png");
            Assert.Single(wikiUrls);
            Assert.Equal("https://en.uesp.net/wiki/Special:FilePath/ON-icon-High_Isle.png", wikiUrls[0]);
        }

        [Fact]
        public void UespImageService_PickBestItemImageTitle_RanksRelevantAssetOverQuestIcon()
        {
            string? pickedWeapon = UespImageService.PickBestItemImageTitle(new[]
            {
                "File:ON-icon-quest-Letter 02.png",
                "File:ON-icon-alliance-Daggerfall.png",
                "File:ON-icon-weapon-Greatsword-Old Orsinium.png",
            }, "Old Orsinium Greatsword");
            Assert.Equal("File:ON-icon-weapon-Greatsword-Old Orsinium.png", pickedWeapon);

            string? pickedMythic = UespImageService.PickBestItemImageTitle(new[]
            {
                "File:ActiveFrame.png",
                "File:ON-icon-Gold.png",
                "File:ON-icon-armor-Oakensoul Ring.png",
            }, "Oakensoul Ring");
            Assert.Equal("File:ON-icon-armor-Oakensoul Ring.png", pickedMythic);
        }

        [Fact]
        public void UespImageService_IsTransientStatusCodeAndLooksLikeImage_RejectsWebpAndTreats403AsTransient()
        {
            Assert.True(UespImageService.IsTransientStatusCode(403));
            Assert.True(UespImageService.IsTransientStatusCode(408));
            Assert.True(UespImageService.IsTransientStatusCode(429));
            Assert.True(UespImageService.IsTransientStatusCode(503));
            Assert.False(UespImageService.IsTransientStatusCode(404));

            Assert.True(UespImageService.LooksLikeImage(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 }));
            Assert.True(UespImageService.LooksLikeImage(new byte[] { 0x89, 0x50, 0x4E, 0x47 }));
            Assert.True(UespImageService.LooksLikeImage(new byte[] { 0x47, 0x49, 0x46, 0x38 }));
            Assert.False(UespImageService.LooksLikeImage(new byte[] { 0x52, 0x49, 0x46, 0x46, 0x00, 0x00, 0x00, 0x00 }));
        }

        [Fact]
        public void CatalogExporter_DumpsAll14Utf8BomCsvsAndUnwrappedJsonRegardlessOfUiFilters()
        {
            const string lua = @"
AccountCatalogerVars = {
    [""NA Megaserver""] = {
        [""@Tester""] = {
            [""$AccountWide""] = {
                [""lastUpdated""] = 1795900000,
                [""accountCurrencies""] = { [""bankGold""] = 50000 },
                [""characters""] = {
                    [""1""] = {
                        [""name""] = ""Crafter, One"",
                        [""level""] = 50,
                        [""championPoints""] = 1200,
                        [""class""] = ""Arcanist"",
                        [""race""] = ""Dunmer"",
                        [""alliance""] = 2,
                        [""backpack""] = {
                            { [""id""] = 54173, [""name""] = ""Item \""Quoted\"", Plus"", [""count""] = 2, [""quality""] = 5, [""category""] = ""Upgrade"" },
                        },
                        [""worn""] = {},
                        [""recipes""] = {
                            [""provisioning""] = { { [""name""] = ""Dubious Camoran Throne"", [""category""] = ""Drink"", [""resultItemId""] = 120763 } },
                            [""furnishings""] = {},
                        },
                        [""motifs""] = { { [""name""] = ""High Elf Style"", [""knownCount""] = 14, [""totalChapters""] = 14 } },
                    },
                },
                [""craftBag""] = {
                    { [""id""] = 30148, [""name""] = ""Rubedite Ingot"", [""count""] = 200, [""quality""] = 1, [""category""] = ""Metalworking Material"" },
                },
                [""guildBanks""] = {
                    [""1""] = {
                        [""guildName""] = ""Secret Guild"",
                        [""items""] = {
                            { [""id""] = 54177, [""name""] = ""Guild Rosin"", [""count""] = 4, [""quality""] = 5, [""category""] = ""Upgrade"" },
                        },
                    },
                },
                [""collectibles""] = {
                    { [""id""] = 70, [""name""] = ""Twin Arches, Bangkorai"", [""category""] = ""Classic Homes"", [""categoryType""] = 14, [""categoryTypeName""] = ""House"" },
                    { [""id""] = 10, [""name""] = ""Sorrel Horse"", [""category""] = ""Mounts"", [""categoryType""] = 2, [""categoryTypeName""] = ""Mount"" },
                    { [""id""] = 11, [""name""] = ""Imgakin Monkey"", [""category""] = ""Pets"", [""categoryType""] = 3, [""categoryTypeName""] = ""Non-Combat Pet"" },
                    { [""id""] = 12, [""name""] = ""Pirate Costume"", [""category""] = ""Costumes"", [""categoryType""] = 12, [""categoryTypeName""] = ""Costume"" },
                },
                [""antiquityLeads""] = {
                    { [""id""] = 5, [""name""] = ""Harpooner Lead"", [""zone""] = ""Shadowfen"", [""difficulty""] = ""Master"", [""expiresAt""] = 1800000000 },
                },
                [""achievements""] = {
                    [""summary""] = { [""earnedPoints""] = 100, [""totalPoints""] = 1000, [""completedCount""] = 1, [""totalCount""] = 10 },
                    [""categories""] = { { [""name""] = ""Quests"", [""earnedPoints""] = 100, [""totalPoints""] = 1000, [""completedCount""] = 1, [""totalCount""] = 10 } },
                    [""completed""] = { { [""id""] = 99, [""name""] = ""Soul Shriven"", [""category""] = ""Quests"", [""points""] = 50 } },
                },
                [""titles""] = { { [""index""] = 1, [""name""] = ""Volunteer"", [""isCurrent""] = true } },
            },
        },
    },
}";
            var entries = SavedVarsLoader.UnwrapAccountCatalogerVars(LuaTableParser.ParseFile(lua));
            var vault = AlmanacVaultBuilder.Build(entries, TtcPriceEngine.Empty);

            string outDir = Path.Combine(Path.GetTempPath(), "ac_export_" + Guid.NewGuid().ToString("N"));
            try
            {
                CatalogExporter.ExportAllCsvs(vault, outDir);
                string jsonPath = Path.Combine(outDir, "eso_account_catalog.json");
                CatalogExporter.ExportFullJson(vault, jsonPath);

                string[] expectedCsvs =
                {
                    "eso_characters.csv",
                    "eso_all_inventory.csv",
                    "eso_motifs.csv",
                    "eso_antiquity_leads.csv",
                    "eso_collectibles.csv",
                    "eso_mounts.csv",
                    "eso_houses.csv",
                    "eso_pets.csv",
                    "eso_achievements.csv",
                    "eso_achievement_categories.csv",
                    "eso_account_currencies.csv",
                    "eso_recipes.csv",
                    "eso_titles.csv",
                    "eso_furnishings.csv",
                };

                foreach (string csv in expectedCsvs)
                {
                    string path = Path.Combine(outDir, csv);
                    Assert.True(File.Exists(path), $"Expected CSV missing: {csv}");
                    byte[] raw = File.ReadAllBytes(path);
                    Assert.True(raw.Length >= 3 && raw[0] == 0xEF && raw[1] == 0xBB && raw[2] == 0xBF, $"Missing UTF-8 BOM in {csv}");
                }

                // Guild Bank & quoted strings must be preserved in full dump
                string invContent = File.ReadAllText(Path.Combine(outDir, "eso_all_inventory.csv"), Encoding.UTF8);
                Assert.Contains("Guild Rosin", invContent);
                Assert.Contains("\"Item \"\"Quoted\"\", Plus\"", invContent);

                // JSON export is valid & contains raw account data
                Assert.True(File.Exists(jsonPath));
                var parsed = JsonCodec.ParseObject(File.ReadAllText(jsonPath, Encoding.UTF8));
                Assert.True(parsed.ContainsKey("NA Megaserver"));
            }
            finally
            {
                if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
            }
        }
    }
}
