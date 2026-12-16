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
    public class StylesAndRecipesVisualsTests
    {
        private const string CraftAndStyleLua = @"
AccountCatalogerVars = {
    [""NA Megaserver""] = {
        [""@FashionCrafter""] = {
            [""$AccountWide""] = {
                [""lastUpdated""] = 1796100000,
                [""characters""] = {
                    [""1""] = {
                        [""name""] = ""Master Crafter"",
                        [""level""] = 50,
                        [""motifs""] = {
                            { [""name""] = ""Sapiarch Style"", [""knownCount""] = 2, [""totalChapters""] = 14, [""chapters""] = { ""Axes"", ""Bows"" } },
                            { [""name""] = ""High Elf Style"", [""knownCount""] = 14, [""totalChapters""] = 14, [""chapters""] = ""ALL"" },
                        },
                        [""recipes""] = {
                            [""provisioning""] = {
                                { [""name""] = ""Dubious Camoran Throne"", [""category""] = ""Alcoholic Drinks"", [""resultItemId""] = 120763 },
                            },
                            [""furnishings""] = {
                                { [""name""] = ""Blueprint: Alinor Desk, Mirrored"", [""category""] = ""Library"", [""station""] = ""Woodworking"", [""resultItemId""] = 139000 },
                            },
                        },
                    },
                    [""2""] = {
                        [""name""] = ""Alt Crafter"",
                        [""level""] = 50,
                        [""motifs""] = {
                            { [""name""] = ""Sapiarch Style"", [""knownCount""] = 2, [""totalChapters""] = 14, [""chapters""] = { ""Chests"", ""Swords"" } },
                        },
                    },
                },
                [""collectibles""] = {
                    { [""id""] = 500, [""name""] = ""Ilambris Greatsword"", [""category""] = ""Outfit Styles - Undaunted"", [""categoryType""] = 28, [""categoryTypeName""] = ""Outfit Style"" },
                    { [""id""] = 501, [""name""] = ""Nordic Bath Towel"", [""category""] = ""Appearance - Costumes"", [""categoryType""] = 12, [""categoryTypeName""] = ""Costume"" },
                },
                [""setCollections""] = {
                    [""sets""] = {
                        { [""id""] = 1, [""name""] = ""Pillar of Nirn"", [""category""] = ""Dungeons"", [""unlocked""] = 12, [""total""] = 12, [""complete""] = true },
                        { [""id""] = 2, [""name""] = ""Whorl of the Depths"", [""category""] = ""Trials"", [""unlocked""] = 6, [""total""] = 12 },
                        { [""id""] = 3, [""name""] = ""Uncollected Set"", [""category""] = ""Overland"", [""unlocked""] = 0, [""total""] = 12 },
                    },
                },
            },
        },
    },
}";

        [Fact]
        public void MotifChapterChecklist_MergesAcrossCharacters_ExtractsOutfitStyles_AndComputesReconstructCost()
        {
            var entries = SavedVarsLoader.UnwrapAccountCatalogerVars(LuaTableParser.ParseFile(CraftAndStyleLua));
            var vault = AlmanacVaultBuilder.Build(entries, TtcPriceEngine.Empty);

            // Sapiarch merges Axes + Bows from char 1 and Chests + Swords from char 2 = 4 / 14
            var sapiarch = vault.Motifs.First(m => m.Name == "Sapiarch Style");
            Assert.Equal(4, sapiarch.KnownCount);
            Assert.Equal(14, sapiarch.ChapterChecklist.Count);
            Assert.Equal(4, sapiarch.ChapterChecklist.Count(c => c.IsKnown));
            Assert.Contains(sapiarch.ChapterChecklist, c => c.Name == "Chests" && c.IsKnown);
            Assert.Contains(sapiarch.ChapterChecklist, c => c.Name == "Swords" && c.IsKnown);
            Assert.Contains("Helmets", sapiarch.MissingChaptersDisplay);

            var highElf = vault.Motifs.First(m => m.Name == "High Elf Style");
            Assert.True(highElf.IsComplete);
            Assert.All(highElf.ChapterChecklist, c => Assert.True(c.IsKnown));

            // Outfit styles extracted cleanly without dropping from Collectibles
            Assert.Single(vault.OutfitStyles);
            Assert.Equal("Ilambris Greatsword", vault.OutfitStyles[0].Name);
            Assert.Equal(2, vault.Collectibles.Count);

            // ESO stickerbook reconstruction transmute cost: 75 at 0%, 50 at 50%, 25 at 100%
            Assert.Equal(25, vault.SetCollections.First(s => s.Name == "Pillar of Nirn").ReconstructCost);
            Assert.Equal(50, vault.SetCollections.First(s => s.Name == "Whorl of the Depths").ReconstructCost);
            Assert.Equal(75, vault.SetCollections.First(s => s.Name == "Uncollected Set").ReconstructCost);
        }

        [Fact]
        public void UespImageService_RanksStyleArtworkOverIcons_AndBuildsValidWikiUrls()
        {
            string? pickedHero = UespImageService.PickBestStyleImageTitle(new[]
            {
                "File:ON-icon-ActiveFrame.png",
                "File:ON-icon-Gold.png",
                "File:ON-item-armor-Dominion_Heavy_Male.jpg",
                "File:ON-crown store-Dominion Style.jpg",
            });
            Assert.Equal("File:ON-crown store-Dominion Style.jpg", pickedHero);

            string? pickedArmor = UespImageService.PickBestStyleImageTitle(new[]
            {
                "File:ON-Icon-Transparent_Logo.png",
                "File:ON-icon-style_material-Ashes.png",
                "File:ON-item-armor-Dremora_Heavy_Male.jpg",
            });
            Assert.Equal("File:ON-item-armor-Dremora_Heavy_Male.jpg", pickedArmor);

            Assert.Equal("https://en.uesp.net/wiki/Online:High_Elf_Style",
                UespImageService.BuildUespWikiUrl("High Elf Style", ImageLookupKind.Style));
            Assert.Equal("https://en.uesp.net/wiki/Online:Alinor_Desk%2C_Mirrored",
                UespImageService.BuildUespWikiUrl("Blueprint: Alinor Desk, Mirrored", ImageLookupKind.Recipe));
        }

        [Fact]
        public void ViewModel_ExposesMotifsAndRecipesGalleries_Filters_SidebarGrouping_AndWikiUrl()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "ac_srv_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            string svPath = Path.Combine(tempDir, "AccountCataloger.lua");
            string prefsPath = Path.Combine(tempDir, "prefs.json");
            File.WriteAllText(svPath, CraftAndStyleLua);

            try
            {
                using var vm = new MainViewModel(prefsPath, autoStartWatcher: false, searchDebounceMs: 0);
                vm.LoadDataFromFiles(svPath, null);

                // Sidebar group headers mark first item in each distinct group
                Assert.True(vm.NavItems.Count(n => n.IsFirstInGroup) >= 5);

                // Motifs gallery + 14-chapter pips + Crafting/Outfit toggle + Complete/Partial filter
                vm.SelectedNavKey = "Motifs";
                Assert.True(vm.SupportsGalleryToggle);
                Assert.True(vm.IsGalleryRenderVisible);
                Assert.Equal(2, vm.ActiveGalleryCards.Count);
                Assert.Contains(vm.ActiveGalleryCards, c => c.ChapterPips != null && c.ChapterPips.Count == 14);

                vm.SetMotifStatusFilterCommand.Execute("Partial");
                Assert.Single(vm.FilteredMotifs);
                Assert.Equal("Sapiarch Style", vm.FilteredMotifs[0].Name);
                vm.SetMotifStatusFilterCommand.Execute("All");
                Assert.Equal(2, vm.FilteredMotifs.Count);

                vm.SetMotifsSubModeCommand.Execute("OutfitStyles");
                Assert.Single(vm.ActiveGalleryCards);
                Assert.Equal("Ilambris Greatsword", vm.ActiveGalleryCards[0].Title);
                vm.SetMotifsSubModeCommand.Execute("Crafting");

                // Lightbox shows 14-chapter checklist and UESP URL for a Motif
                vm.OpenPreviewCommand.Execute(vm.FilteredMotifs.First(m => m.Name == "Sapiarch Style"));
                Assert.True(vm.PreviewCard.IsOpen);
                Assert.True(vm.PreviewCard.HasChapterChecklist);
                Assert.Equal(14, vm.PreviewCard.ChapterChecklist.Count);
                Assert.Contains("en.uesp.net/wiki/Online:", vm.PreviewCard.WikiUrl);
                vm.ClosePreview();

                // Recipes gallery + Provisioning/Furnishing filter
                vm.SelectedNavKey = "Recipes";
                Assert.True(vm.SupportsGalleryToggle);
                Assert.Equal(2, vm.ActiveGalleryCards.Count);
                vm.SetRecipeTypeFilterCommand.Execute("Furnishing");
                Assert.Single(vm.FilteredRecipes);
                Assert.Equal("Blueprint: Alinor Desk, Mirrored", vm.FilteredRecipes[0].Name);

                // Sets filter pills
                vm.SelectedNavKey = "Sets";
                vm.SetCollectionStatusFilterCommand.Execute("Complete");
                Assert.Single(vm.FilteredSets);
                Assert.Equal("Pillar of Nirn", vm.FilteredSets[0].Name);
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }
        }
    }
}
