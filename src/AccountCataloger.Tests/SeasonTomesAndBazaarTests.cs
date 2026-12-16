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
    public class SeasonTomesAndBazaarTests
    {
        private static string BuildSampleSeasonLua(long nowUnix)
        {
            long endTime = nowUnix + (20 * 86400);
            return $@"
AccountCatalogerVars = {{
    [""NA Megaserver""] = {{
        [""@Tester""] = {{
            [""$AccountWide""] = {{
                [""lastUpdated""] = {nowUnix},
                [""accountCurrencies""] = {{
                    [""bankGold""] = 50000,
                    [""transmuteCrystals""] = 180,
                    [""tradeBars""] = 2450,
                    [""tomePoints""] = 820,
                    [""tomeTokens""] = 3,
                    [""tomeChallengeRerolls""] = 2,
                    [""tomePointCaches""] = 1,
                }},
                [""seasonTomes""] = {{
                    [""scannedAt""] = {nowUnix},
                    [""tomes""] = {{
                        {{
                            [""tomeId""] = 1,
                            [""name""] = ""Season Zero: Night Market"",
                            [""endTime""] = {endTime},
                            [""baseTiers""] = 40,
                            [""bonusTiers""] = 10,
                            [""totalTiers""] = 50,
                            [""isPremium""] = true,
                            [""featuredCount""] = 1,
                            [""rewards""] = {{
                                {{
                                    [""tier""] = 1,
                                    [""track""] = ""Primary"",
                                    [""isBonusTier""] = false,
                                    [""isFeatured""] = false,
                                    [""rewardId""] = 1001,
                                    [""name""] = ""Gold Coast Trade Bars"",
                                    [""rewardType""] = ""Currency"",
                                    [""quantity""] = 200,
                                    [""quality""] = 3,
                                    [""tierCost""] = 100,
                                    [""rewardCost""] = 0,
                                    [""claimed""] = true,
                                    [""unlocked""] = true,
                                }},
                                {{
                                    [""tier""] = 1,
                                    [""track""] = ""Secondary"",
                                    [""isBonusTier""] = false,
                                    [""isFeatured""] = true,
                                    [""rewardId""] = 1002,
                                    [""name""] = ""Night Market Shadow Senche"",
                                    [""rewardType""] = ""Collectible"",
                                    [""quantity""] = 1,
                                    [""quality""] = 5,
                                    [""tierCost""] = 100,
                                    [""rewardCost""] = 1,
                                    [""claimed""] = false,
                                    [""unlocked""] = true,
                                }},
                                {{
                                    [""tier""] = 41,
                                    [""track""] = ""Primary"",
                                    [""isBonusTier""] = true,
                                    [""isFeatured""] = false,
                                    [""isRepeatable""] = true,
                                    [""rewardId""] = 1003,
                                    [""name""] = ""Bonus Tome Point Cache"",
                                    [""rewardType""] = ""Currency"",
                                    [""quantity""] = 500,
                                    [""quality""] = 4,
                                    [""tierCost""] = 500,
                                    [""rewardCost""] = 1,
                                    [""claimed""] = false,
                                    [""unlocked""] = false,
                                }},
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
        public void AlmanacVaultBuilder_ParsesSeasonTomesRewardsAndBazaarCurrencies_WithMetrics()
        {
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var entries = SavedVarsLoader.UnwrapAccountCatalogerVars(LuaTableParser.ParseFile(BuildSampleSeasonLua(now)));
            AlmanacVault vault = AlmanacVaultBuilder.Build(entries, TtcPriceEngine.Empty);

            var acc = Assert.Single(vault.Accounts);
            Assert.Equal(2450L, acc.TradeBars);
            Assert.Equal(820L, acc.TomePoints);
            Assert.Equal(3L, acc.TomeTokens);
            Assert.Equal(2L, acc.TomeChallengeRerolls);
            Assert.Equal(1L, acc.TomePointCaches);

            VaultMetrics metrics = vault.ComputeMetrics(includeGuildBanks: false, hiddenIds: null);
            Assert.Equal(2450L, metrics.TotalTradeBars);
            Assert.Equal(820L, metrics.TotalTomePoints);
            Assert.Equal(3L, metrics.TotalTomeTokens);
            Assert.Equal(2L, metrics.TotalTomeChallengeRerolls);

            var tome = Assert.Single(vault.SeasonTomes);
            Assert.Equal("Season Zero: Night Market", tome.Name);
            Assert.Equal(40, tome.BaseTiers);
            Assert.Equal(10, tome.BonusTiers);
            Assert.Equal(50, tome.TotalTiers);
            Assert.True(tome.IsPremiumOwned);
            Assert.Equal(3, tome.TotalRewardsCount);
            Assert.Equal(1, tome.ClaimedRewardsCount);

            Assert.Equal(3, vault.SeasonTomeRewards.Count);
            var primary1 = vault.SeasonTomeRewards.Single(r => r.Name == "Gold Coast Trade Bars");
            Assert.Equal("Free", primary1.TrackDisplay);
            Assert.Equal("Claimed", primary1.StatusDisplay);

            var featured = vault.SeasonTomeRewards.Single(r => r.IsFeatured);
            Assert.Equal("Premium", featured.TrackDisplay);
            Assert.Equal("Ready to Claim", featured.StatusDisplay);

            var bonus = vault.SeasonTomeRewards.Single(r => r.IsBonusTier);
            Assert.True(bonus.IsRepeatable);
            Assert.Contains("★", bonus.TierDisplay);
        }

        [Fact]
        public void MainViewModel_SeasonTomes_FiltersByTrackAndTierStatus_PreviewsInLightbox_AndExportsCsv()
        {
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            string tempDir = Path.Combine(Path.GetTempPath(), "ac_tome_vm_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            string svPath = Path.Combine(tempDir, "AccountCataloger.lua");
            string prefsPath = Path.Combine(tempDir, "preferences.json");
            File.WriteAllText(svPath, BuildSampleSeasonLua(now));

            try
            {
                using var vm = new MainViewModel(prefsPath, autoStartWatcher: false, searchDebounceMs: 0);
                vm.LoadDataFromFiles(svPath, null);

                Assert.Contains(vm.NavItems, n => n.Key == "SeasonTomes");
                vm.SelectedNavKey = "SeasonTomes";
                Assert.True(vm.IsSeasonTomesSection);
                Assert.Equal(3, vm.FilteredSeasonTomeRewards.Count);
                Assert.Contains("2,450", vm.TradeBarsDisplay);
                Assert.Contains("820", vm.TomePointsDisplay);

                // Track filter: Primary vs Secondary
                vm.SetSeasonTomeTrackFilterCommand.Execute("Primary");
                Assert.Equal(2, vm.FilteredSeasonTomeRewards.Count);
                vm.SetSeasonTomeTrackFilterCommand.Execute("Secondary");
                Assert.Single(vm.FilteredSeasonTomeRewards);
                Assert.Equal("Night Market Shadow Senche", vm.FilteredSeasonTomeRewards[0].Name);
                vm.SetSeasonTomeTrackFilterCommand.Execute("All");

                // Status / tier filters
                vm.SetSeasonTomeStatusFilterCommand.Execute("Bonus");
                Assert.Single(vm.FilteredSeasonTomeRewards);
                Assert.True(vm.FilteredSeasonTomeRewards[0].IsBonusTier);

                vm.SetSeasonTomeStatusFilterCommand.Execute("Featured");
                Assert.Single(vm.FilteredSeasonTomeRewards);
                Assert.True(vm.FilteredSeasonTomeRewards[0].IsFeatured);

                vm.SetSeasonTomeStatusFilterCommand.Execute("Claimed");
                Assert.Single(vm.FilteredSeasonTomeRewards);
                Assert.True(vm.FilteredSeasonTomeRewards[0].IsClaimed);

                vm.SetSeasonTomeStatusFilterCommand.Execute("All");
                Assert.Equal(3, vm.FilteredSeasonTomeRewards.Count);

                // Lightbox preview & cycling
                vm.OpenPreviewForObject(vm.FilteredSeasonTomeRewards[0]);
                Assert.True(vm.PreviewCard.IsOpen);
                Assert.True(vm.PreviewCard.CanCycle);
                vm.ClosePreview();

                // Export Current Tab CSV & Accounts CSV
                string tomeCsv = Path.Combine(tempDir, "tome_rewards.csv");
                vm.ExportCurrentTabCsv(tomeCsv);
                string content = File.ReadAllText(tomeCsv);
                Assert.Contains("Night Market Shadow Senche", content);
                Assert.Contains("Season Zero: Night Market", content);

                vm.SelectedNavKey = "Summary";
                string accCsv = Path.Combine(tempDir, "accounts.csv");
                vm.ExportCurrentTabCsv(accCsv);
                string accContent = File.ReadAllText(accCsv);
                Assert.Contains("TradeBars", accContent);
                Assert.Contains("2450", accContent);
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }
        }

        [Fact]
        public void AddonLua_IncludesTamrielTomesAndBazaarCurrencyScanners()
        {
            string? dir = AppDomain.CurrentDomain.BaseDirectory;
            while (!string.IsNullOrEmpty(dir) && !File.Exists(Path.Combine(dir, "AccountCataloger.txt")))
                dir = Path.GetDirectoryName(dir);

            Assert.False(string.IsNullOrEmpty(dir));
            string lua = File.ReadAllText(Path.Combine(dir!, "AccountCataloger.lua"));

            string[] required =
            {
                "seasonTomes = {}",
                "CatalogSeasonTomes",
                "CURT_TRADE_BARS",
                "CURT_TOME_POINTS",
                "CURT_TOME_TOKENS",
                "CURT_TOME_CHALLENGE_REROLLS",
                "CURT_TOME_POINT_CACHES",
                "IsTamrielTomesEnabled",
                "TAMRIEL_TOMES_MANAGER",
                "ZO_TamrielTomeData",
                "ZO_TamrielTomesRewardData",
                "GetNumRewardsAtRewardTrackTier",
            };

            foreach (string token in required)
                Assert.Contains(token, lua);
        }
    }
}
