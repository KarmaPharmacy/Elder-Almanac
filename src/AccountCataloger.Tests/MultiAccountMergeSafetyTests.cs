using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AccountCataloger.Core.Models;
using AccountCataloger.Core.Parsing;
using AccountCataloger.Core.Serialization;
using AccountCataloger.Core.Services;
using AccountCataloger.Core.ViewModels;
using Xunit;

namespace AccountCataloger.Tests
{
    public class MultiAccountMergeSafetyTests
    {
        [Fact]
        public void LuaValue_FromPlainObject_RoundTrips_AllKindsAndNestedTables()
        {
            var original = LuaValue.FromMap(new Dictionary<string, LuaValue>
            {
                ["lastUpdated"] = LuaValue.FromNumber(1764900000L),
                ["ratio"] = LuaValue.FromNumber(12.5),
                ["enabled"] = LuaValue.FromBool(true),
                ["account"] = LuaValue.FromString("@Timelyss — Æsir"),
                ["nilVal"] = LuaValue.Nil,
                ["items"] = LuaValue.FromList(new[]
                {
                    LuaValue.FromMap(new Dictionary<string, LuaValue>
                    {
                        ["name"] = LuaValue.FromString("Dreugh Wax"),
                        ["count"] = LuaValue.FromNumber(42L),
                    }),
                }),
                ["emptyMap"] = LuaValue.FromMap(new Dictionary<string, LuaValue>()),
            });

            string json = JsonCodec.Serialize(original.ToPlainObject(), indented: false);
            var parsedObj = JsonCodec.ParseObject(json);
            LuaValue roundTripped = LuaValue.FromPlainObject(parsedObj);

            Assert.True(roundTripped.IsMap);
            Assert.Equal(1764900000L, roundTripped.GetLong("lastUpdated"));
            Assert.Equal(12.5, roundTripped.GetDouble("ratio"), 3);
            Assert.True(roundTripped.GetBool("enabled"));
            Assert.Equal("@Timelyss — Æsir", roundTripped.GetString("account"));
            Assert.True(roundTripped.Get("nilVal").IsNil);
            var items = roundTripped.Get("items").AsList();
            Assert.Single(items);
            Assert.Equal("Dreugh Wax", items[0].GetString("name"));
            Assert.Equal(42, items[0].GetInt("count"));
            Assert.True(roundTripped.Get("emptyMap").IsMap);
        }

        [Fact]
        public void AccountMergeService_BlocksStaleAccountOverwrite_AndKeepsNewerCachedSnapshot()
        {
            string cachedLua = BuildTwoAccountLua(
                karmaTs: 100, karmaGold: 100000,
                timelyssTs: 500, timelyssChars: new[] { ("c1", "Timelyss One", 500L, 200000L), ("c2", "Timelyss Two", 500L, 50000L) });

            string staleOverwriteLua = BuildTwoAccountLua(
                karmaTs: 600, karmaGold: 300000,
                timelyssTs: 100, timelyssChars: new[] { ("c1", "Timelyss One", 100L, 1000L) });

            var cachedEntries = SavedVarsLoader.UnwrapAccountCatalogerVars(LuaTableParser.ParseFile(cachedLua));
            var incomingEntries = SavedVarsLoader.UnwrapAccountCatalogerVars(LuaTableParser.ParseFile(staleOverwriteLua));

            AccountMergeResult result = AccountMergeService.Merge(incomingEntries, cachedEntries);

            Assert.True(result.HasProtections);
            Assert.Single(result.ProtectedAccounts);
            var notice = result.ProtectedAccounts[0];
            Assert.Equal("@Timelyss", notice.Account);
            Assert.Equal("NA Megaserver", notice.Server);
            Assert.Equal(500L, notice.KeptTimestamp);
            Assert.Equal(100L, notice.IncomingTimestamp);
            Assert.Equal(MergeProtectionReason.StaleOverwriteBlocked, notice.Reason);

            var vault = AlmanacVaultBuilder.Build(result.MergedEntries, TtcPriceEngine.Empty);
            Assert.Equal(3, vault.Characters.Count); // 1 Karma + 2 Timelyss
            var karmaAcc = vault.Accounts.Single(a => a.Account == "@KarmaPharmacy");
            var timelyssAcc = vault.Accounts.Single(a => a.Account == "@Timelyss");
            Assert.Equal(300000L, karmaAcc.CharacterGold);
            Assert.Equal(250000L, timelyssAcc.CharacterGold);
            Assert.Equal(500L, timelyssAcc.LastUpdated);
        }

        [Fact]
        public void AccountMergeService_RestoresMissingAccount_AndMergesNewerSubMaps()
        {
            // Cache has @Timelyss (T=500) with CharA (T=500), CharB (T=500), Chest1 (T=500), plus @AltAcc (T=400)
            string cachedLua = @"
AccountCatalogerVars = {
    [""NA Megaserver""] = {
        [""@Timelyss""] = {
            [""$AccountWide""] = {
                [""lastUpdated""] = 500,
                [""characters""] = {
                    [""c1""] = { [""name""] = ""CharA"", [""lastSeen""] = 500, [""currencies""] = { [""gold""] = 1000 } },
                    [""c2""] = { [""name""] = ""CharB"", [""lastSeen""] = 500, [""currencies""] = { [""gold""] = 2000 } },
                },
                [""houseChests""] = {
                    [""chest1""] = { [""name""] = ""Chest 1"", [""lastUpdated""] = 500, [""items""] = { { [""id""] = 10, [""name""] = ""Kuta"", [""count""] = 5, [""quality""] = 5 } } },
                },
            },
        },
        [""@AltAcc""] = {
            [""$AccountWide""] = {
                [""lastUpdated""] = 400,
                [""characters""] = {
                    [""a1""] = { [""name""] = ""Alt One"", [""lastSeen""] = 400 },
                },
            },
        },
    },
}";
            // Incoming file lost @AltAcc completely; @Timelyss has newer root (T=700) with updated CharA (T=700),
            // but CharB and Chest1 inside incoming are stale (T=100)
            string incomingLua = @"
AccountCatalogerVars = {
    [""NA Megaserver""] = {
        [""@Timelyss""] = {
            [""$AccountWide""] = {
                [""lastUpdated""] = 700,
                [""characters""] = {
                    [""c1""] = { [""name""] = ""CharA"", [""lastSeen""] = 700, [""currencies""] = { [""gold""] = 9000 } },
                    [""c2""] = { [""name""] = ""CharB"", [""lastSeen""] = 100, [""currencies""] = { [""gold""] = 5 } },
                },
                [""houseChests""] = {
                    [""chest1""] = { [""name""] = ""Chest 1"", [""lastUpdated""] = 100, [""items""] = {} },
                },
            },
        },
    },
}";
            var cached = SavedVarsLoader.UnwrapAccountCatalogerVars(LuaTableParser.ParseFile(cachedLua));
            var incoming = SavedVarsLoader.UnwrapAccountCatalogerVars(LuaTableParser.ParseFile(incomingLua));

            AccountMergeResult result = AccountMergeService.Merge(incoming, cached);

            Assert.Equal(2, result.MergedEntries.Count);
            Assert.Contains(result.ProtectedAccounts, p => p.Account == "@AltAcc" && p.Reason == MergeProtectionReason.RestoredMissingFromFile);
            Assert.Contains(result.ProtectedAccounts, p => p.Account == "@Timelyss" && p.Reason == MergeProtectionReason.MergedNewerSubEntries);

            var vault = AlmanacVaultBuilder.Build(result.MergedEntries, TtcPriceEngine.Empty);
            Assert.Equal(3, vault.Characters.Count); // CharA, CharB, Alt One
            Assert.Equal(9000L, vault.Characters.Single(c => c.Name == "CharA").Gold);
            Assert.Equal(2000L, vault.Characters.Single(c => c.Name == "CharB").Gold);
            Assert.Contains(vault.Items, i => i.Name == "Kuta" && i.Count == 5);
        }

        [Fact]
        public void AccountSnapshotStore_PersistsReloadsGracefullySkippingCorruptFiles_AndClears()
        {
            string dir = Path.Combine(Path.GetTempPath(), "ac_snap_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string lua = BuildTwoAccountLua(
                    karmaTs: 111, karmaGold: 12000,
                    timelyssTs: 222, timelyssChars: new[] { ("c1", "Timelyss", 222L, 34000L) });
                var entries = SavedVarsLoader.UnwrapAccountCatalogerVars(LuaTableParser.ParseFile(lua));

                var store = new AccountSnapshotStore(dir);
                store.SaveSnapshots(entries);

                // Drop a corrupt json file next to valid snapshots to verify fault tolerance
                File.WriteAllText(Path.Combine(dir, "corrupt_acc.json"), "{ not valid json");

                var reloaded = new AccountSnapshotStore(dir).LoadAll();
                Assert.Equal(2, reloaded.Count);
                Assert.Contains(reloaded, e => e.Account == "@KarmaPharmacy" && e.Data.GetLong("lastUpdated") == 111);
                Assert.Contains(reloaded, e => e.Account == "@Timelyss" && e.Data.GetLong("lastUpdated") == 222);

                store.ClearAll();
                Assert.Empty(new AccountSnapshotStore(dir).LoadAll());
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }

        [Fact]
        public async Task MainViewModel_ProtectsStaleOverwriteAcrossSessions_ImportsBackup_AndClearsCache()
        {
            string dir = Path.Combine(Path.GetTempPath(), "ac_mvm_merge_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            string svPath = Path.Combine(dir, "AccountCataloger.lua");
            string backupPath = Path.Combine(dir, "AccountCataloger_Backup.lua");
            string prefsPath = Path.Combine(dir, "preferences.json");

            try
            {
                // Session 1: @Timelyss has fresh 500 scan across 2 chars; @KarmaPharmacy at 100
                File.WriteAllText(svPath, BuildTwoAccountLua(
                    karmaTs: 100, karmaGold: 100000,
                    timelyssTs: 500, timelyssChars: new[] { ("c1", "Timelyss A", 500L, 200000L), ("c2", "Timelyss B", 500L, 50000L) }));

                using (var vm1 = new MainViewModel(prefsPath, autoStartWatcher: false))
                {
                    await vm1.LoadDataFromFilesAsync(svPath, null);
                    Assert.Equal(3, vm1.SummaryMetrics.CharacterCount);
                    Assert.False(vm1.IsMergeProtectionBannerVisible);
                }

                // Session 2: @KarmaPharmacy logs /catalog (T=600) and ESO overwrites @Timelyss back to T=100 (1 char, 1000g)
                File.WriteAllText(svPath, BuildTwoAccountLua(
                    karmaTs: 600, karmaGold: 300000,
                    timelyssTs: 100, timelyssChars: new[] { ("c1", "Timelyss A", 100L, 1000L) }));

                using var vm2 = new MainViewModel(prefsPath, autoStartWatcher: false);
                await vm2.LoadDataFromFilesAsync(svPath, null);

                Assert.Equal(3, vm2.SummaryMetrics.CharacterCount);
                Assert.Equal(550000L, vm2.SummaryMetrics.TotalCurrencyGold); // 300k Karma + 250k cached Timelyss!
                Assert.True(vm2.IsMergeProtectionBannerVisible);
                Assert.Contains("@Timelyss", vm2.ProtectedMergeBannerText);

                vm2.DismissMergeBannerCommand.Execute(null);
                Assert.False(vm2.IsMergeProtectionBannerVisible);

                // Import & Merge a newer backup for @Timelyss (T=800, 400k gold) without switching primary SavedVarsPath
                File.WriteAllText(backupPath, BuildTwoAccountLua(
                    karmaTs: 200, karmaGold: 50000, // older Karma in backup should NOT overwrite 600 Karma!
                    timelyssTs: 800, timelyssChars: new[] { ("c1", "Timelyss A", 800L, 350000L), ("c2", "Timelyss B", 800L, 50000L) }));

                await vm2.ImportAndMergeSavedVarsAsync(backupPath);
                Assert.Equal(Path.GetFullPath(svPath), Path.GetFullPath(vm2.SavedVarsPath!));
                Assert.Equal(700000L, vm2.SummaryMetrics.TotalCurrencyGold); // 300k Karma + 400k Timelyss!

                // Clearing cache + reloading now reflects only disk file
                await vm2.ClearAccountSnapshotCacheAsync();
                await vm2.LoadDataFromFilesAsync(svPath, null);
                Assert.Equal(2, vm2.SummaryMetrics.CharacterCount);
                Assert.Equal(301000L, vm2.SummaryMetrics.TotalCurrencyGold);
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }

        private static string BuildTwoAccountLua(
            long karmaTs, long karmaGold,
            long timelyssTs, (string id, string name, long lastSeen, long gold)[] timelyssChars)
        {
            var tChars = string.Join("\n", timelyssChars.Select(c => $@"
                    [""{c.id}""] = {{
                        [""name""] = ""{c.name}"",
                        [""lastSeen""] = {c.lastSeen},
                        [""currencies""] = {{ [""gold""] = {c.gold} }},
                    }},"));

            return $@"
AccountCatalogerVars = {{
    [""NA Megaserver""] = {{
        [""@KarmaPharmacy""] = {{
            [""$AccountWide""] = {{
                [""lastUpdated""] = {karmaTs},
                [""characters""] = {{
                    [""k1""] = {{
                        [""name""] = ""Karma Main"",
                        [""lastSeen""] = {karmaTs},
                        [""currencies""] = {{ [""gold""] = {karmaGold} }},
                    }},
                }},
            }},
        }},
        [""@Timelyss""] = {{
            [""$AccountWide""] = {{
                [""lastUpdated""] = {timelyssTs},
                [""characters""] = {{{tChars}
                }},
            }},
        }},
    }},
}}";
        }
    }
}
