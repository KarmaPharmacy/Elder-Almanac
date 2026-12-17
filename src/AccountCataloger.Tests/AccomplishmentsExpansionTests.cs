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
    public class AccomplishmentsExpansionTests
    {
        [Fact]
        public void AlmanacVaultBuilder_GracefullyHandlesLegacyV2SavedVariablesWithoutNewTables()
        {
            const string legacyLua = @"
AccountCatalogerVars = {
    [""NA Megaserver""] = {
        [""@Legacy""] = {
            [""$AccountWide""] = {
                [""lastUpdated""] = 1795900000,
                [""characters""] = {
                    [""1""] = { [""name""] = ""Old Char"", [""level""] = 50 },
                },
                [""achievements""] = {
                    [""summary""] = { [""earnedPoints""] = 500, [""totalPoints""] = 2000 },
                    [""completed""] = { { [""id""] = 1, [""name""] = ""Done"", [""points""] = 10 } },
                },
            },
        },
    },
}";
            var entries = SavedVarsLoader.UnwrapAccountCatalogerVars(LuaTableParser.ParseFile(legacyLua));
            var vault = AlmanacVaultBuilder.Build(entries, TtcPriceEngine.Empty);

            Assert.Empty(vault.SetCollections);
            Assert.Empty(vault.LorebookCollections);
            Assert.Empty(vault.AntiquityCodex);
            Assert.Empty(vault.InProgressAchievements);
            var metrics = vault.ComputeMetrics(false, null);
            Assert.Equal(0, metrics.SetPiecesUnlocked);
            Assert.Equal(0, metrics.LorebooksKnown);
            Assert.Equal(0, metrics.CodexMasteredCount);
            Assert.Equal(0L, metrics.TotalPlaytimeSeconds);
        }

        [Fact]
        public void AlmanacVaultBuilder_RollsUpLorebooksHighWaterAcrossAlts_ParsesAllAccomplishments_AndExports17Csvs()
        {
            const string expandedLua = @"
AccountCatalogerVars = {
    [""NA Megaserver""] = {
        [""@Achiever""] = {
            [""$AccountWide""] = {
                [""lastUpdated""] = 1796000000,
                [""accountCurrencies""] = { [""bankGold""] = 500000 },
                [""characters""] = {
                    [""101""] = {
                        [""name""] = ""Main Scholar"",
                        [""level""] = 50,
                        [""championPoints""] = 2100,
                        [""secondsPlayed""] = 360000,
                        [""companionRapport""] = 4200,
                        [""companion""] = { [""id""] = 2, [""name""] = ""Mirri Elendis"", [""level""] = 20, [""rapport""] = 4200 },
                        [""lorebooks""] = {
                            [""knownTotal""] = 297,
                            [""booksTotal""] = 297,
                            [""collections""] = {
                                { [""category""] = ""Shalidor's Library"", [""name""] = ""Auridon Lore"", [""known""] = 12, [""total""] = 12 },
                                { [""category""] = ""Eidetic Memory"", [""name""] = ""Trial Logs"", [""known""] = 8, [""total""] = 10 },
                            },
                        },
                    },
                    [""102""] = {
                        [""name""] = ""New Alt"",
                        [""level""] = 10,
                        [""secondsPlayed""] = 7200,
                        [""lorebooks""] = {
                            [""knownTotal""] = 2,
                            [""booksTotal""] = 297,
                            [""collections""] = {
                                { [""category""] = ""Shalidor's Library"", [""name""] = ""Auridon Lore"", [""known""] = 2, [""total""] = 12 },
                                { [""category""] = ""Eidetic Memory"", [""name""] = ""Trial Logs"", [""known""] = 9, [""total""] = 10 },
                            },
                        },
                    },
                },
                [""setCollections""] = {
                    [""summary""] = { [""unlockedPieces""] = 18, [""totalPieces""] = 24, [""completedSets""] = 1, [""totalSets""] = 2 },
                    [""sets""] = {
                        { [""id""] = 10, [""name""] = ""Pillar of Nirn"", [""category""] = ""Dungeons - Falkreath Hold"", [""unlocked""] = 12, [""total""] = 12, [""complete""] = true },
                        { [""id""] = 20, [""name""] = ""Whorl of the Depths"", [""category""] = ""Trials - Dreadsail Reef"", [""unlocked""] = 6, [""total""] = 12 },
                    },
                },
                [""antiquityCodex""] = {
                    [""summary""] = { [""totalEntries""] = 3, [""startedEntries""] = 3, [""masteredEntries""] = 2, [""recoveredTotal""] = 8 },
                    [""entries""] = {
                        { [""id""] = 1, [""name""] = ""Ring of the Pale Order"", [""zone""] = ""The Reach"", [""difficulty""] = ""Mythic"", [""setName""] = ""Pale Order"", [""numRecovered""] = 3, [""loreAcquired""] = 3, [""loreTotal""] = 3 },
                        { [""id""] = 2, [""name""] = ""Oakensoul Ring"", [""zone""] = ""High Isle"", [""difficulty""] = ""Mythic"", [""setName""] = ""Oakensoul"", [""numRecovered""] = 2, [""loreAcquired""] = 1, [""loreTotal""] = 3 },
                        { [""id""] = 3, [""name""] = ""Velothi Triptych"", [""zone""] = ""Telvanni"", [""difficulty""] = ""Master"", [""setName""] = """", [""numRecovered""] = 3, [""loreAcquired""] = 0, [""loreTotal""] = 0 },
                    },
                },
                [""tribute""] = {
                    [""clubRank""] = 7,
                    [""clubRankName""] = ""Roister's Club Regular"",
                    [""currentXp""] = 1400,
                    [""nextRankXp""] = 2000,
                },
                [""achievements""] = {
                    [""summary""] = { [""earnedPoints""] = 32500, [""totalPoints""] = 60000, [""completedCount""] = 1, [""totalCount""] = 2 },
                    [""categories""] = {
                        { [""name""] = ""Quests"", [""earnedPoints""] = 500, [""totalPoints""] = 1000, [""completedCount""] = 1, [""totalCount""] = 2 },
                    },
                    [""completed""] = {
                        { [""id""] = 1, [""name""] = ""Tamriel Hero"", [""category""] = ""Quests"", [""points""] = 50 },
                    },
                    [""inProgress""] = {
                        { [""id""] = 2, [""name""] = ""Master Angler"", [""category""] = ""Exploration"", [""subCategory""] = ""Fishing"", [""points""] = 50, [""description""] = ""Catch rare fish"", [""current""] = 10, [""required""] = 12, [""percent""] = 83 },
                    },
                },
            },
        },
    },
}";
            var entries = SavedVarsLoader.UnwrapAccountCatalogerVars(LuaTableParser.ParseFile(expandedLua));
            var vault = AlmanacVaultBuilder.Build(entries, TtcPriceEngine.Empty);

            // High-water MAX per collection across characters
            var auridon = vault.LorebookCollections.First(l => l.Name == "Auridon Lore");
            Assert.Equal(12, auridon.KnownCount);
            Assert.Equal("Main Scholar", auridon.BestCharacterName);

            var trials = vault.LorebookCollections.First(l => l.Name == "Trial Logs");
            Assert.Equal(9, trials.KnownCount);
            Assert.Equal("New Alt", trials.BestCharacterName);

            // Sets, Codex, InProgress Achievements, Playtime, Rapport, Tribute
            Assert.Equal(2, vault.SetCollections.Count);
            Assert.Equal(3, vault.AntiquityCodex.Count);
            Assert.True(vault.AntiquityCodex.First(c => c.Name == "Velothi Triptych").IsMastered);
            Assert.Single(vault.InProgressAchievements);
            Assert.Equal(83, vault.InProgressAchievements[0].Percent);

            var mainChar = vault.Characters.First(c => c.Name == "Main Scholar");
            Assert.Equal(360000L, mainChar.SecondsPlayed);
            Assert.Equal("100h 0m", mainChar.PlaytimeDisplay);
            Assert.Equal(4200, mainChar.CompanionRapport);

            var metrics = vault.ComputeMetrics(false, null);
            Assert.Equal(18, metrics.SetPiecesUnlocked);
            Assert.Equal(24, metrics.SetPiecesTotal);
            Assert.Equal(21, metrics.LorebooksKnown);
            Assert.Equal(22, metrics.LorebooksTotal);
            Assert.Equal(2, metrics.CodexMasteredCount);
            Assert.Equal(3, metrics.CodexTotalCount);
            Assert.Equal(367200L, metrics.TotalPlaytimeSeconds);
            Assert.Equal(7, metrics.AccountTributeRank);
            Assert.Equal("Roister's Club Regular", metrics.AccountTributeRankName);

            // Export all 17 CSVs cleanly
            string outDir = Path.Combine(Path.GetTempPath(), "ac_exp17_" + Guid.NewGuid().ToString("N"));
            try
            {
                var exported = CatalogExporter.ExportAllCsvs(vault, outDir);
                Assert.Equal(17, exported.Count);
                Assert.True(File.Exists(Path.Combine(outDir, "eso_set_collections.csv")));
                Assert.True(File.Exists(Path.Combine(outDir, "eso_lorebooks.csv")));
                Assert.True(File.Exists(Path.Combine(outDir, "eso_antiquity_codex.csv")));
                Assert.Contains("Pillar of Nirn", File.ReadAllText(Path.Combine(outDir, "eso_set_collections.csv")));
                Assert.Contains("Auridon Lore", File.ReadAllText(Path.Combine(outDir, "eso_lorebooks.csv")));
                Assert.Contains("Ring of the Pale Order", File.ReadAllText(Path.Combine(outDir, "eso_antiquity_codex.csv")));
            }
            finally
            {
                if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
            }
        }

        [Fact]
        public void FilteredCodex_DefaultsToDiscoveredOnlyAndSupportsMasteredAndAllFilters()
        {
            const string lua = @"
AccountCatalogerVars = {
    [""NA Megaserver""] = {
        [""@Tester""] = {
            [""$AccountWide""] = {
                [""lastUpdated""] = 1796000000,
                [""characters""] = { [""1""] = { [""name""] = ""Scholar"" } },
                [""antiquityCodex""] = {
                    [""summary""] = { [""totalEntries""] = 4, [""startedEntries""] = 2, [""masteredEntries""] = 1, [""recoveredTotal""] = 3 },
                    [""entries""] = {
                        { [""id""] = 1, [""name""] = ""Undiscovered Ancestral Orc Axe"", [""zone""] = ""Stros M'Kai"", [""difficulty""] = ""Simple"", [""numRecovered""] = 0, [""loreAcquired""] = 0, [""loreTotal""] = 1 },
                        { [""id""] = 2, [""name""] = ""Started Oakensoul Band"", [""zone""] = ""High Isle"", [""difficulty""] = ""Ultimate"", [""numRecovered""] = 1, [""loreAcquired""] = 1, [""loreTotal""] = 3 },
                        { [""id""] = 3, [""name""] = ""Mastered Velothi Painting"", [""zone""] = ""Telvanni"", [""difficulty""] = ""Master"", [""numRecovered""] = 2, [""loreAcquired""] = 2, [""loreTotal""] = 2 },
                        { [""id""] = 4, [""name""] = ""Active Lead Relic"", [""zone""] = ""Deshaan"", [""difficulty""] = ""Advanced"", [""numRecovered""] = 0, [""loreAcquired""] = 0, [""loreTotal""] = 1, [""hasLead""] = true },
                    },
                },
            },
        },
    },
}";
            string tempDir = Path.Combine(Path.GetTempPath(), "ac_codex_flt_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                string luaPath = Path.Combine(tempDir, "AccountCataloger.lua");
                string prefsPath = Path.Combine(tempDir, "prefs.json");
                File.WriteAllText(luaPath, lua);

                using var vm = new MainViewModel(prefsPath, autoStartWatcher: false);
                vm.LoadDataFromFiles(luaPath, null);

                Assert.Equal("Discovered", vm.CodexStatusFilter);
                Assert.Equal(3, vm.FilteredCodex.Count);
                Assert.DoesNotContain(vm.FilteredCodex, c => c.Name == "Undiscovered Ancestral Orc Axe");

                vm.CodexStatusFilter = "Mastered";
                var single = Assert.Single(vm.FilteredCodex);
                Assert.Equal("Mastered Velothi Painting", single.Name);

                vm.CodexStatusFilter = "All";
                Assert.Equal(4, vm.FilteredCodex.Count);
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }
        }
    }
}
