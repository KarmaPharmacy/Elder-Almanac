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
    public class GuildStoreManagementTests
    {
        private const string SamplePriceLua = @"self.PriceTable={[""TimeStamp""]=1795900000,[""Data""]={[211]={[4]={[1]={[-1]={[""A""]=10000,[""S""]=9500,[""SA""]=10000,[""N""]=8500,[""X""]=12000,[""EC""]=100,[""SE""]=20,},},},},[2677]={[4]={[1]={[-1]={[""A""]=3200,[""S""]=3000,[""SA""]=3000,[""N""]=2500,[""X""]=3600,[""EC""]=50,[""SE""]=5,},},},},}}";
        private const string SampleLookupLua = @"self.ItemLookUpTable={[""dreugh wax""]={[0]=211,},[""rosin""]={[0]=2677,},}";

        private static string BuildSampleStoreLua(long nowUnix)
        {
            long activeExpires = nowUnix + (10 * 86400);  // 10 days remaining
            long soonExpires = nowUnix + (12 * 3600);     // 12 hours remaining
            long pastExpires = nowUnix - 3600;            // expired 1 hour ago

            return $@"
AccountCatalogerVars = {{
    [""NA Megaserver""] = {{
        [""@TraderMain""] = {{
            [""$AccountWide""] = {{
                [""lastUpdated""] = {nowUnix},
                [""guildRosterInfo""] = {{
                    [101] = {{
                        [""guildId""] = 101,
                        [""guildName""] = ""Tamriel Merchants"",
                        [""memberCount""] = 485,
                        [""kioskName""] = ""Belkarth"",
                        [""lastUpdated""] = {nowUnix},
                    }},
                    [102] = {{
                        [""guildId""] = 102,
                        [""guildName""] = ""Social Guild"",
                        [""memberCount""] = 120,
                        [""kioskName""] = """",
                        [""lastUpdated""] = {nowUnix},
                    }},
                }},
                [""tradingListings""] = {{
                    [101] = {{
                        [""guildId""] = 101,
                        [""guildName""] = ""Tamriel Merchants"",
                        [""kioskName""] = ""Belkarth"",
                        [""maxSlots""] = 30,
                        [""scannedAt""] = {nowUnix},
                        [""listings""] = {{
                            {{
                                [""index""] = 1,
                                [""id""] = 54173,
                                [""name""] = ""Dreugh Wax"",
                                [""quality""] = 5,
                                [""stackCount""] = 5,
                                [""unitPrice""] = 15000,
                                [""purchasePrice""] = 75000,
                                [""expiresAt""] = {activeExpires},
                                [""timeRemaining""] = {10 * 86400},
                                [""link""] = ""|H1:item:54173:30:1:0:0:0:0:0:0:0:0:0:0:0:0:0:0:0:0:0:0|h|h"",
                            }},
                            {{
                                [""index""] = 2,
                                [""id""] = 54177,
                                [""name""] = ""Rosin"",
                                [""quality""] = 5,
                                [""stackCount""] = 10,
                                [""unitPrice""] = 1500,
                                [""purchasePrice""] = 15000,
                                [""expiresAt""] = {soonExpires},
                                [""timeRemaining""] = {12 * 3600},
                                [""link""] = ""|H1:item:54177:30:1:0:0:0:0:0:0:0:0:0:0:0:0:0:0:0:0:0:0|h|h"",
                            }},
                        }},
                    }},
                    [102] = {{
                        [""guildId""] = 102,
                        [""guildName""] = ""Social Guild"",
                        [""kioskName""] = """",
                        [""maxSlots""] = 30,
                        [""scannedAt""] = {nowUnix},
                        [""listings""] = {{
                            {{
                                [""index""] = 1,
                                [""id""] = 88888,
                                [""name""] = ""Zircon Plating"",
                                [""quality""] = 5,
                                [""stackCount""] = 1,
                                [""unitPrice""] = 40000,
                                [""purchasePrice""] = 40000,
                                [""expiresAt""] = {pastExpires},
                                [""timeRemaining""] = 0,
                                [""link""] = ""|H1:item:88888:30:1:0:0:0:0:0:0:0:0:0:0:0:0:0:0:0:0:0:0|h|h"",
                            }},
                        }},
                    }},
                }},
                [""characters""] = {{
                    [""c1""] = {{
                        [""name""] = ""Trader One"",
                        [""lastSeen""] = {nowUnix},
                        [""backpack""] = {{
                            {{ [""id""] = 54173, [""name""] = ""Dreugh Wax"", [""count""] = 3, [""quality""] = 5, [""category""] = ""Upgrade"" }},
                            {{ [""id""] = 54177, [""name""] = ""Bound Rosin"", [""count""] = 5, [""quality""] = 5, [""category""] = ""Upgrade"", [""bound""] = true }},
                        }},
                    }},
                }},
                [""craftBag""] = {{
                    {{ [""id""] = 54177, [""name""] = ""Rosin"", [""count""] = 20, [""quality""] = 5, [""category""] = ""Upgrade"" }},
                }},
                [""guildBanks""] = {{
                    [101] = {{
                        [""guildId""] = 101,
                        [""guildName""] = ""Tamriel Merchants"",
                        [""lastUpdated""] = {nowUnix},
                        [""items""] = {{
                            {{ [""id""] = 54173, [""name""] = ""Dreugh Wax"", [""count""] = 50, [""quality""] = 5, [""category""] = ""Upgrade"" }},
                        }},
                    }},
                }},
            }},
        }},
    }},
}}";
        }

        [Fact]
        public void AlmanacVaultBuilder_ParsesGuildStoresAndListings_WithTtcDiagnosticsAndMetrics()
        {
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var ttc = TtcPriceEngine.LoadFromLuaStrings(SampleLookupLua, SamplePriceLua);
            var entries = SavedVarsLoader.UnwrapAccountCatalogerVars(LuaTableParser.ParseFile(BuildSampleStoreLua(now)));

            AlmanacVault vault = AlmanacVaultBuilder.Build(entries, ttc);

            Assert.Equal(2, vault.GuildStores.Count);
            var mainStore = vault.GuildStores.Single(g => g.GuildId == 101);
            Assert.Equal("Tamriel Merchants", mainStore.GuildName);
            Assert.Equal("Belkarth", mainStore.KioskName);
            Assert.Equal(2, mainStore.UsedSlots);
            Assert.Equal(30, mainStore.MaxSlots);
            Assert.Equal(90000L, mainStore.TotalListedValue);
            Assert.Equal(1, mainStore.OverpricedCount);
            Assert.Equal(1, mainStore.UnderpricedCount);
            Assert.Equal(1, mainStore.ExpiringSoonCount);

            var socialStore = vault.GuildStores.Single(g => g.GuildId == 102);
            Assert.Equal("No Trader Kiosk", socialStore.KioskDisplay);
            Assert.Equal(1, socialStore.UsedSlots);

            Assert.Equal(3, vault.GuildListings.Count);
            var wax = vault.GuildListings.Single(l => l.Name == "Dreugh Wax");
            Assert.Equal("Overpriced", wax.PriceStatus);
            Assert.True(wax.PriceDeltaPct > 15.0);
            Assert.Equal(69750L, wax.EstimatedNetGold); // 93% of 75,000
            Assert.Equal("Active", wax.Urgency);

            var rosin = vault.GuildListings.Single(l => l.Name == "Rosin");
            Assert.Equal("Underpriced", rosin.PriceStatus);
            Assert.True(rosin.PriceDeltaPct < -15.0);
            Assert.Equal("Expiring", rosin.Urgency);

            var zircon = vault.GuildListings.Single(l => l.Name == "Zircon Plating");
            Assert.Equal("No TTC", zircon.PriceStatus);
            Assert.Equal("Expired", zircon.Urgency);

            VaultMetrics metrics = vault.ComputeMetrics(includeGuildBanks: false, hiddenIds: null);
            Assert.Equal(3, metrics.ActiveListingCount);
            Assert.Equal(130000L, metrics.ActiveListedGold);
            Assert.Equal(2, metrics.ExpiringListingsCount); // 1 Expiring + 1 Expired

            // Hiding one listing updates metrics cleanly
            var hidden = new System.Collections.Generic.HashSet<string> { wax.UniqueId };
            VaultMetrics metricsHidden = vault.ComputeMetrics(includeGuildBanks: false, hiddenIds: hidden);
            Assert.Equal(2, metricsHidden.ActiveListingCount);
            Assert.Equal(55000L, metricsHidden.ActiveListedGold);
        }

        [Fact]
        public void AccountMergeService_PreservesNewerGuildListingsAcrossStaleOverwrite()
        {
            long tOld = 1000;
            long tNew = 2000;

            var cached = SavedVarsLoader.UnwrapAccountCatalogerVars(LuaTableParser.ParseFile($@"
AccountCatalogerVars = {{
    [""NA Megaserver""] = {{
        [""@Trader""] = {{
            [""$AccountWide""] = {{
                [""lastUpdated""] = {tNew},
                [""tradingListings""] = {{
                    [101] = {{
                        [""guildId""] = 101,
                        [""guildName""] = ""Fresh Guild"",
                        [""scannedAt""] = {tNew},
                        [""listings""] = {{
                            {{ [""id""] = 54173, [""name""] = ""Dreugh Wax"", [""stackCount""] = 10, [""unitPrice""] = 10000, [""purchasePrice""] = 100000 }},
                        }},
                    }},
                }},
            }},
        }},
    }},
}}"));

            var incoming = SavedVarsLoader.UnwrapAccountCatalogerVars(LuaTableParser.ParseFile($@"
AccountCatalogerVars = {{
    [""NA Megaserver""] = {{
        [""@Trader""] = {{
            [""$AccountWide""] = {{
                [""lastUpdated""] = {tNew + 100},
                [""tradingListings""] = {{
                    [101] = {{
                        [""guildId""] = 101,
                        [""guildName""] = ""Stale Guild"",
                        [""scannedAt""] = {tOld},
                        [""listings""] = {{}},
                    }},
                }},
            }},
        }},
    }},
}}"));

            AccountMergeResult merge = AccountMergeService.Merge(incoming, cached);
            Assert.True(merge.HasProtections);
            var vault = AlmanacVaultBuilder.Build(merge.MergedEntries, TtcPriceEngine.Empty);
            Assert.Single(vault.GuildListings);
            Assert.Equal("Dreugh Wax", vault.GuildListings[0].Name);
            Assert.Equal("Fresh Guild", vault.GuildListings[0].GuildName);
        }

        [Fact]
        public void MainViewModel_GuildStores_FiltersListings_PopulatesUnboundSellQueue_AndExportsCsv()
        {
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            string tempDir = Path.Combine(Path.GetTempPath(), "ac_gs_vm_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            string svPath = Path.Combine(tempDir, "AccountCataloger.lua");
            string ttcDir = Path.Combine(tempDir, "TTC");
            Directory.CreateDirectory(ttcDir);
            string prefsPath = Path.Combine(tempDir, "preferences.json");

            File.WriteAllText(svPath, BuildSampleStoreLua(now));
            File.WriteAllText(Path.Combine(ttcDir, "ItemLookUpTable_EN.lua"), SampleLookupLua);
            File.WriteAllText(Path.Combine(ttcDir, "PriceTableNA.lua"), SamplePriceLua);

            try
            {
                using var vm = new MainViewModel(prefsPath, autoStartWatcher: false, searchDebounceMs: 0);
                vm.LoadDataFromFiles(svPath, ttcDir);

                Assert.Contains(vm.NavItems, n => n.Key == "GuildStores");
                vm.SelectedNavKey = "GuildStores";
                Assert.True(vm.IsGuildStoresSection);
                Assert.True(vm.IsGuildStoresListingsMode);

                Assert.Equal(3, vm.FilteredGuildListings.Count);
                Assert.Equal(2, vm.FilteredGuildStores.Count);

                // Filter by guild store
                vm.SetGuildStoreGuildFilterCommand.Execute("Tamriel Merchants");
                Assert.Equal(2, vm.FilteredGuildListings.Count);
                vm.SetGuildStoreGuildFilterCommand.Execute("All Guilds");
                Assert.Equal(3, vm.FilteredGuildListings.Count);

                // Filter by pricing diagnostic / expiration
                vm.SetGuildStoreStatusFilterCommand.Execute("Overpriced");
                Assert.Single(vm.FilteredGuildListings);
                Assert.Equal("Dreugh Wax", vm.FilteredGuildListings[0].Name);

                vm.SetGuildStoreStatusFilterCommand.Execute("Expiring");
                Assert.Equal(2, vm.FilteredGuildListings.Count); // 12h + Expired
                vm.SetGuildStoreStatusFilterCommand.Execute("All");

                // Switch to Sell Queue (Unbound items only, excluding Guild Banks and Bound items!)
                vm.SetGuildStoresSubModeCommand.Execute("SellQueue");
                Assert.True(vm.IsGuildStoresSellQueueMode);
                // Should contain Craft Bag Rosin (20 × 3000 = 60k) & Backpack Dreugh Wax (3 × 10k = 30k), NOT Bound Rosin, NOT Guild Bank Dreugh Wax!
                Assert.Equal(2, vm.FilteredSellQueue.Count);
                Assert.Equal("Rosin", vm.FilteredSellQueue[0].Name);
                Assert.Equal("Dreugh Wax", vm.FilteredSellQueue[1].Name);
                Assert.DoesNotContain(vm.FilteredSellQueue, i => i.IsBound || i.IsGuildBank);

                // Double-click / Lightbox preview on listing
                vm.SetGuildStoresSubModeCommand.Execute("Listings");
                vm.OpenPreviewForObject(vm.FilteredGuildListings[0]);
                Assert.True(vm.PreviewCard.IsOpen);
                Assert.True(vm.PreviewCard.HasWikiUrl);
                vm.ClosePreview();

                // Export Current Tab CSV in Listings mode and SellQueue mode
                string listingsCsv = Path.Combine(tempDir, "listings.csv");
                vm.ExportCurrentTabCsv(listingsCsv);
                string listingsContent = File.ReadAllText(listingsCsv);
                Assert.Contains("Dreugh Wax", listingsContent);
                Assert.Contains("Tamriel Merchants", listingsContent);

                vm.SetGuildStoresSubModeCommand.Execute("SellQueue");
                string queueCsv = Path.Combine(tempDir, "sell_queue.csv");
                vm.ExportCurrentTabCsv(queueCsv);
                string queueContent = File.ReadAllText(queueCsv);
                Assert.Contains("Rosin", queueContent);
                Assert.DoesNotContain("Guild Bank", queueContent);
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }
        }

        [Fact]
        public void AddonLua_IncludesTradingHouseAndGuildKioskScanners()
        {
            string? dir = AppDomain.CurrentDomain.BaseDirectory;
            while (!string.IsNullOrEmpty(dir) && !File.Exists(Path.Combine(dir, "AccountCataloger.txt")))
                dir = Path.GetDirectoryName(dir);

            Assert.False(string.IsNullOrEmpty(dir));
            string lua = File.ReadAllText(Path.Combine(dir!, "AccountCataloger.lua"));

            string[] required =
            {
                "tradingListings = {}",
                "guildRosterInfo = {}",
                "CatalogGuildKiosks",
                "ScanActiveTradingHouseListings",
                "GetGuildOwnedKioskInfo",
                "GetNumTradingHouseListings",
                "GetTradingHouseListingItemInfo",
                "GetTradingHouseListingItemLink",
                "EVENT_TRADING_HOUSE_STATUS_RECEIVED",
                "EVENT_TRADING_HOUSE_RESPONSE_RECEIVED",
            };

            foreach (string token in required)
                Assert.Contains(token, lua);
        }
    }
}
