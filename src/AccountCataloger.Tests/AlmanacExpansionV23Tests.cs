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
    public sealed class AlmanacExpansionV23Tests
    {
        private static string BuildExpandedVaultLua(long rootTs, long? subTs = null, int goldAttached = 45000, int endeavorProg = 2)
        {
            long sTs = subTs ?? rootTs;
            return $@"AccountCatalogerVars = {{
    [""NA Megaserver""] = {{
        [""@AlmanacUser""] = {{
            [""$AccountWide""] = {{
                [""lastUpdated""] = {rootTs},
                [""accountCurrencies""] = {{
                    [""archivalFortunes""] = 12450,
                    [""crowns""] = 3300,
                    [""imperialFragments""] = 185,
                }},
                [""bank""] = {{
                    [""mainBank""] = {{
                        {{ [""id""] = 71001, [""name""] = ""Blacksmith Survey: Deshaan"", [""count""] = 4, [""quality""] = 1, [""bound""] = true }},
                        {{ [""id""] = 71002, [""name""] = ""Craglorn Treasure Map II"", [""count""] = 2, [""quality""] = 1, [""bound""] = false }},
                    }},
                }},
                [""craftBag""] = {{
                    {{ [""id""] = 71003, [""name""] = ""Enchanting Survey: Deshaan"", [""count""] = 3, [""quality""] = 1, [""bound""] = true }},
                }},
                [""collectibles""] = {{
                    {{ [""id""] = 9910, [""name""] = ""Mirri Elendis"", [""category""] = ""Companions"", [""categoryType""] = 21, [""categoryTypeName""] = ""Companion"", [""nickname""] = ""Miri"" }},
                    {{ [""id""] = 9911, [""name""] = ""Sharp-as-Night"", [""category""] = ""Companions"", [""categoryType""] = 21, [""categoryTypeName""] = ""Companion"", [""isActive""] = true }},
                }},
                [""characters""] = {{
                    [""c1""] = {{
                        [""name""] = ""Main Sorc"",
                        [""lastSeen""] = {sTs},
                        [""enlightenedPool""] = 4800000,
                        [""pvpCampaign""] = {{
                            [""assignedCampaignName""] = ""Gray Host"",
                            [""rewardTier""] = 2,
                            [""nextTierProgress""] = 18000,
                            [""nextTierTotal""] = 25000,
                        }},
                        [""armoryBuilds""] = {{
                            {{
                                [""index""] = 1,
                                [""name""] = ""Trial Parse"",
                                [""skillPointsSpent""] = 280,
                                [""mundus""] = ""The Thief"",
                                [""equippedCount""] = 12,
                                [""sets""] = {{
                                    {{ [""name""] = ""Whorl of the Depths"", [""count""] = 5, [""max""] = 5 }},
                                }},
                            }},
                        }},
                        [""skillLines""] = {{
                            {{ [""typeId""] = 1, [""typeName""] = ""Class"", [""skillLineId""] = 41, [""name""] = ""Storm Calling"", [""rank""] = 50, [""active""] = true }},
                            {{ [""typeId""] = 5, [""typeName""] = ""World"", [""skillLineId""] = 152, [""name""] = ""Legerdemain"", [""rank""] = 20, [""active""] = true }},
                        }},
                        [""companions""] = {{
                            [""3""] = {{ [""id""] = 3, [""collectibleId""] = 9910, [""name""] = ""Mirri Elendis"", [""level""] = 20, [""currentXp""] = 0, [""rapport""] = 5500 }},
                        }},
                        [""zoneCompletion""] = {{
                            {{
                                [""zoneId""] = 57,
                                [""name""] = ""Deshaan"",
                                [""storyDone""] = 7, [""storyTotal""] = 7,
                                [""wayshrinesDone""] = 10, [""wayshrinesTotal""] = 12,
                                [""delvesDone""] = 6, [""delvesTotal""] = 6,
                                [""bossesDone""] = 6, [""bossesTotal""] = 6,
                                [""skyshardsDone""] = 15, [""skyshardsTotal""] = 16,
                            }},
                        }},
                        [""cadwell""] = {{
                            [""level""] = 2,
                            [""zones""] = {{
                                {{ [""tier""] = ""Silver"", [""name""] = ""Deshaan"", [""done""] = 6, [""total""] = 6 }},
                            }},
                        }},
                    }},
                    [""c2""] = {{
                        [""name""] = ""Alt Warden"",
                        [""lastSeen""] = {sTs},
                        [""zoneCompletion""] = {{
                            {{
                                [""zoneId""] = 57,
                                [""name""] = ""Deshaan"",
                                [""storyDone""] = 2, [""storyTotal""] = 7,
                                [""wayshrinesDone""] = 12, [""wayshrinesTotal""] = 12,
                                [""skyshardsDone""] = 16, [""skyshardsTotal""] = 16,
                            }},
                        }},
                    }},
                }},
                [""scribing""] = {{
                    [""scannedAt""] = {sTs},
                    [""grimoires""] = {{
                        {{ [""id""] = 101, [""name""] = ""Soul Burst"", [""skillLine""] = ""Soul Magic"", [""unlocked""] = true, [""hint""] = ""Scribing Quest"" }},
                        {{ [""id""] = 102, [""name""] = ""Torchbearer"", [""skillLine""] = ""Fighters Guild"", [""unlocked""] = false, [""hint""] = ""Chronicler Firandil"" }},
                    }},
                    [""scripts""] = {{
                        {{ [""id""] = 201, [""name""] = ""Flame Damage"", [""slotType""] = ""Focus"", [""unlocked""] = true, [""description""] = ""Deals Flame Damage"" }},
                        {{ [""id""] = 202, [""name""] = ""Druid's Resurgence"", [""slotType""] = ""Signature"", [""unlocked""] = false, [""hint""] = ""Mages Guild Dailies"" }},
                    }},
                }},
                [""activities""] = {{
                    [""scannedAt""] = {sTs},
                    [""endeavors""] = {{
                        [""tasks""] = {{
                            {{ [""id""] = 1, [""name""] = ""Defeat 2 World Bosses"", [""kind""] = ""Daily"", [""progress""] = {endeavorProg}, [""maxProgress""] = 2, [""rewardAmount""] = 15, [""timeRemaining""] = 36000 }},
                            {{ [""id""] = 2, [""name""] = ""Complete 4 Trials"", [""kind""] = ""Weekly"", [""progress""] = 1, [""maxProgress""] = 4, [""rewardAmount""] = 250, [""timeRemaining""] = 360000 }},
                        }},
                    }},
                    [""goldenPursuits""] = {{
                        [""campaigns""] = {{
                            {{
                                [""name""] = ""Tamriel Heroism"",
                                [""secondsRemaining""] = 864000,
                                [""activities""] = {{
                                    {{ [""name""] = ""Earn 100k Alliance Points"", [""progress""] = 100000, [""threshold""] = 100000, [""completed""] = true, [""claimed""] = false, [""rewardName""] = ""Trade Bars"", [""rewardQty""] = 500 }},
                                }},
                            }},
                        }},
                    }},
                    [""dailyLogin""] = {{
                        [""month""] = 12,
                        [""claimableDay""] = 16,
                        [""rewards""] = {{
                            {{ [""day""] = 15, [""name""] = ""Crown Tri-Restoration Potion"", [""quantity""] = 20, [""claimed""] = true }},
                            {{ [""day""] = 16, [""name""] = ""Gold Coast Trade Bars"", [""quantity""] = 150, [""claimed""] = false, [""isMilestone""] = true }},
                        }},
                    }},
                    [""infiniteArchive""] = {{
                        [""archivalFortunes""] = 12450,
                        [""score""] = 84200,
                        [""arc""] = 4,
                        [""cycle""] = 2,
                        [""stage""] = 3,
                        [""attemptsRemaining""] = 2,
                        [""inArchive""] = true,
                    }},
                }},
                [""mailbox""] = {{
                    [""c1""] = {{
                        [""charId""] = ""c1"",
                        [""charName""] = ""Main Sorc"",
                        [""lastUpdated""] = {sTs},
                        [""items""] = {{
                            {{ [""mailId""] = ""9001"", [""sender""] = ""Guild Store"", [""subject""] = ""Item Sold"", [""attachedGold""] = {goldAttached}, [""numAttachments""] = 0, [""expiresInDays""] = 28.5, [""unread""] = true, [""fromSystem""] = true }},
                        }},
                    }},
                }},
            }},
        }},
    }},
}}";
        }

        [Fact]
        public void AlmanacVaultBuilder_ParsesAll5AlmanacModulesCorrectly()
        {
            var entries = SavedVarsLoader.UnwrapAccountCatalogerVars(LuaTableParser.ParseFile(BuildExpandedVaultLua(1796500000)));
            AlmanacVault vault = AlmanacVaultBuilder.Build(entries, TtcPriceEngine.Empty);

            // 1. Zone Completion High-Water Rollup & Cadwell & Surveys/Maps
            var deshaan = Assert.Single(vault.ZoneCompletions, z => z.ZoneName == "Deshaan");
            Assert.Equal(7, deshaan.StoryDone);
            Assert.Equal(12, deshaan.WayshrinesDone);
            Assert.Equal(16, deshaan.SkyshardsDone);

            var cadDeshaan = Assert.Single(vault.CadwellZones);
            Assert.Equal("Silver", cadDeshaan.Tier);
            Assert.Equal(6, cadDeshaan.Done);

            Assert.Equal(3, vault.SurveysAndMaps.Count);
            Assert.Equal(2, vault.SurveysAndMaps.Count(s => s.IsSurvey && s.Zone == "Deshaan"));
            Assert.Single(vault.SurveysAndMaps, s => !s.IsSurvey && s.Zone == "Craglorn");

            // 2. Companions, Armory & PvP Campaign / Enlightenment
            Assert.Equal(2, vault.Companions.Count);
            var mirri = vault.Companions.Single(c => c.Name == "Mirri Elendis");
            Assert.Equal(20, mirri.Level);
            Assert.Equal(5500, mirri.Rapport);
            Assert.Equal("Miri", mirri.Nickname);
            var sharp = vault.Companions.Single(c => c.Name == "Sharp-as-Night");
            Assert.True(sharp.IsActive);

            var sorc = vault.Characters.Single(c => c.Name == "Main Sorc");
            Assert.Equal("Gray Host (Tier 2)", sorc.PvpCampaignDisplay);
            Assert.Equal(4800000L, sorc.EnlightenedPool);
            var armory = Assert.Single(sorc.ArmoryBuilds);
            Assert.Equal("Trial Parse", armory.Name);
            Assert.Contains("Whorl of the Depths (5/5)", armory.SetsSummary);

            // 3. Skill Lines & Scribing
            Assert.Equal(2, vault.SkillLines.Count);
            Assert.Equal(4, vault.ScribingEntries.Count);
            Assert.Equal(2, vault.ScribingEntries.Count(s => s.IsUnlocked));

            // 4. Endeavors, Golden Pursuits, Daily Login
            Assert.Equal(2, vault.Endeavors.Count);
            Assert.True(vault.Endeavors.First(e => e.Kind == "Daily").IsCompleted);
            var gp = Assert.Single(vault.GoldenPursuits);
            Assert.Equal("Trade Bars ×500", gp.RewardText);
            Assert.Equal(2, vault.DailyLoginRewards.Count);
            Assert.True(vault.DailyLoginRewards.Single(d => d.Day == 16).IsClaimableNow);

            // 5. Archival Fortunes, Crowns, Infinite Archive & Mailbox
            var acc = Assert.Single(vault.Accounts);
            Assert.Equal(12450L, acc.ArchivalFortunes);
            Assert.Equal(3300L, acc.Crowns);
            Assert.Equal(185L, acc.ImperialFragments);
            Assert.Equal(45000L, acc.InboxGoldTotal);

            var ia = Assert.Single(vault.InfiniteArchiveStats);
            Assert.Equal("Arc 4 · Cycle 2 · Stage 3", ia.ProgressionDisplay);
            var mail = Assert.Single(vault.MailItems);
            Assert.Equal(45000L, mail.AttachedGold);
        }

        [Fact]
        public void AccountMergeService_RescuesNewerMailboxScribingAndActivitiesFromStaleOverwrite()
        {
            var fresh = SavedVarsLoader.UnwrapAccountCatalogerVars(LuaTableParser.ParseFile(BuildExpandedVaultLua(1796500500, goldAttached: 99000, endeavorProg: 2)));
            var stale = SavedVarsLoader.UnwrapAccountCatalogerVars(LuaTableParser.ParseFile(BuildExpandedVaultLua(1796500100, goldAttached: 1000, endeavorProg: 0)));

            AccountMergeResult res = AccountMergeService.Merge(stale, fresh);

            Assert.Single(res.ProtectedAccounts);
            Assert.Equal(MergeProtectionReason.StaleOverwriteBlocked, res.ProtectedAccounts[0].Reason);

            AlmanacVault vault = AlmanacVaultBuilder.Build(res.MergedEntries, TtcPriceEngine.Empty);
            Assert.Equal(99000L, Assert.Single(vault.MailItems).AttachedGold);
            Assert.Equal(2, vault.Endeavors.First(e => e.Kind == "Daily").Progress);
        }

        [Fact]
        public void MainViewModel_RoutesAll5NewTabsFiltersAndCsvExports()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "ac_v23_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            string svPath = Path.Combine(tempDir, "AccountCataloger.lua");
            string prefsPath = Path.Combine(tempDir, "preferences.json");
            File.WriteAllText(svPath, BuildExpandedVaultLua(1796500000));

            try
            {
                using var vm = new MainViewModel(prefsPath, autoStartWatcher: false, searchDebounceMs: 0);
                vm.LoadDataFromFiles(svPath, null);

                // Surveys & Maps Zone Filter
                vm.SelectedNavKey = "SurveysAndMaps";
                Assert.Equal(3, vm.FilteredSurveysAndMaps.Count);
                vm.SetSurveyZoneFilterCommand.Execute("Deshaan");
                Assert.Equal(2, vm.FilteredSurveysAndMaps.Count);

                // Scribing Unlock Filter
                vm.SelectedNavKey = "Scribing";
                vm.SetScribingStatusFilterCommand.Execute("Unlocked");
                Assert.Equal(2, vm.FilteredScribingEntries.Count);

                // Companions Lightbox
                vm.SelectedNavKey = "Companions";
                Assert.Equal(2, vm.ActiveGalleryCards.Count);
                vm.OpenPreviewCommand.Execute(vm.ActiveGalleryCards[0]);
                Assert.True(vm.PreviewCard.IsOpen);
                Assert.Contains("Mirri", vm.PreviewCard.Title);
                vm.ClosePreviewCommand.Execute(null);

                // Export Current Tab CSV across new views
                string outCsv = Path.Combine(tempDir, "zone_guide.csv");
                vm.SelectedNavKey = "ZoneGuide";
                vm.ExportCurrentTabCsv(outCsv);
                Assert.Contains("Deshaan", File.ReadAllText(outCsv, Encoding.UTF8));

                string mailCsv = Path.Combine(tempDir, "mailbox.csv");
                vm.SelectedNavKey = "Activities";
                vm.SetActivitiesSubModeCommand.Execute("Mailbox");
                vm.ExportCurrentTabCsv(mailCsv);
                Assert.Contains("45000", File.ReadAllText(mailCsv, Encoding.UTF8));
            }
            finally
            {
                try { Directory.Delete(tempDir, true); } catch { }
            }
        }
    }
}
