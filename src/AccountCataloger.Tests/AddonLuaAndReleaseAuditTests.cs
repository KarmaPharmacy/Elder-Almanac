using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace AccountCataloger.Tests
{
    public class AddonLuaAndReleaseAuditTests
    {
        private static string FindAddonRoot()
        {
            string? dir = AppDomain.CurrentDomain.BaseDirectory;
            while (!string.IsNullOrEmpty(dir))
            {
                if (File.Exists(Path.Combine(dir, "AccountCataloger.txt")))
                    return dir;
                dir = Path.GetDirectoryName(dir);
            }
            throw new DirectoryNotFoundException("Could not locate AccountCataloger addon root from test bin directory.");
        }

        [Fact]
        public void Repository_ContainsNoRetiredPythonOrHtmlArtifacts()
        {
            string root = FindAddonRoot();
            string[] retiredFiles =
            {
                "AccountCataloger.html",
                "parse_eso_catalog.py",
                "generate_html_report.py",
                "dashboard_renderer.py",
                "browser_app_builder.py",
                "ttc_pricing.py",
                "build_esoui_release.py",
                "test_cataloger.py",
            };

            foreach (string rel in retiredFiles)
            {
                Assert.False(File.Exists(Path.Combine(root, rel)), $"Retired legacy artifact still exists: {rel}");
            }

            var strayPy = Directory.GetFiles(root, "*.py", SearchOption.AllDirectories);
            Assert.Empty(strayPy);
        }

        [Fact]
        public void AddonManifest_AndPackager_AndCleanTree_PassAudit()
        {
            string root = FindAddonRoot();
            string manifestPath = Path.Combine(root, "AccountCataloger.txt");
            Assert.True(File.Exists(manifestPath));

            var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var codeFiles = new List<string>();
            foreach (string rawLine in File.ReadAllLines(manifestPath))
            {
                string line = rawLine.Trim();
                if (string.IsNullOrEmpty(line)) continue;
                if (line.StartsWith("##", StringComparison.Ordinal))
                {
                    int colon = line.IndexOf(':');
                    if (colon > 2)
                        headers[line.Substring(2, colon - 2).Trim()] = line.Substring(colon + 1).Trim();
                }
                else if (!line.StartsWith("#", StringComparison.Ordinal))
                {
                    codeFiles.Add(line);
                }
            }

            foreach (string req in new[] { "Title", "Author", "Version", "AddOnVersion", "APIVersion", "SavedVariables" })
                Assert.True(headers.ContainsKey(req) && !string.IsNullOrWhiteSpace(headers[req]), $"Missing manifest header: {req}");

            Assert.Equal("AccountCatalogerVars", headers["SavedVariables"]);
            Assert.True(int.TryParse(headers["AddOnVersion"], out int ver) && ver > 0);
            string[] apiVersions = headers["APIVersion"].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            Assert.InRange(apiVersions.Length, 1, 2);
            Assert.NotEmpty(codeFiles);
            foreach (string f in codeFiles)
                Assert.True(File.Exists(Path.Combine(root, f)), $"Missing manifest Lua file: {f}");

            Assert.True(File.Exists(Path.Combine(root, "build_release.ps1")), "Missing build_release.ps1 packager");
            Assert.True(File.Exists(Path.Combine(root, "uesp_mount_tiers.json")));
            Assert.True(File.Exists(Path.Combine(root, "LICENSE")));

            // Verify critical ESO Addon Lua hooks and command registrations remain intact
            string luaContent = File.ReadAllText(Path.Combine(root, "AccountCataloger.lua"));
            foreach (string hook in new[] { "EVENT_PLAYER_ACTIVATED", "EVENT_OPEN_BANK", "EVENT_COLLECTION_UPDATED", "EVENT_ACHIEVEMENT_AWARDED", "SLASH_COMMANDS[\"/catalog\"]" })
                Assert.Contains(hook, luaContent);

            // Audit shipped source files for hardcoded personal paths
            var sensitiveRegex = new Regex(@"(?:C:\\\\?Users\\\\?[A-Za-z0-9_.-]+|C:/Users/[A-Za-z0-9_.-]+|/home/[A-Za-z0-9_.-]+|/Users/[A-Za-z0-9_.-]+)", RegexOptions.IgnoreCase);
            var filesToAudit = Directory.GetFiles(root, "*.*", SearchOption.AllDirectories)
                .Where(p => !p.Contains("\\obj\\") && !p.Contains("\\bin\\") && !p.Contains("\\dist\\"))
                .Where(p => p.EndsWith(".lua", StringComparison.OrdinalIgnoreCase) ||
                            p.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) ||
                            p.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase) ||
                            p.EndsWith(".ps1", StringComparison.OrdinalIgnoreCase) ||
                            p.EndsWith(".md", StringComparison.OrdinalIgnoreCase));

            foreach (string file in filesToAudit)
            {
                string content = File.ReadAllText(file);
                Assert.False(sensitiveRegex.IsMatch(content), $"Sensitive personal path found in {file}");
            }
        }

        [Fact]
        public void ClientFolder_ContainsSingleExeWithoutDllOrPdbSidecars()
        {
            string root = FindAddonRoot();
            string clientDir = Path.Combine(root, "Client");
            string exePath = Path.Combine(clientDir, "ElderAlmanac.exe");
            if (!Directory.Exists(clientDir) || !File.Exists(exePath))
                return;

            var files = Directory.GetFiles(clientDir, "*.*", SearchOption.TopDirectoryOnly)
                .Select(Path.GetFileName)
                .ToList();

            Assert.DoesNotContain(files, f => f != null && f.EndsWith(".dll", StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(files, f => f != null && f.EndsWith(".pdb", StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(files, f => f != null && f.EndsWith(".config", StringComparison.OrdinalIgnoreCase));
        }

        [Fact]
        public void AddonLua_IncludesAccomplishmentsScannersAndGuardedApis()
        {
            string root = FindAddonRoot();
            string lua = File.ReadAllText(Path.Combine(root, "AccountCataloger.lua"));

            string[] requiredTokens =
            {
                "setCollections = {}",
                "antiquityCodex = {}",
                "tribute = {}",
                "CatalogSetCollections",
                "ScanLorebooks",
                "CatalogAntiquitiesCodex",
                "CatalogTribute",
                "inProgress",
                "secondsPlayed",
                "companionRapport",
                "ITEM_SET_COLLECTIONS_DATA_MANAGER",
                "GetNumPieces",
                "GetNumUnlockedPieces",
                "ANTIQUITY_DATA_MANAGER",
                "GetAntiquitySetData",
                "GetLoreCollectionInfo",
                "GetNumAntiquityLoreEntries",
                "GetNumAntiquityLoreEntriesAcquired",
                "GetAchievementCriterion",
                "GetSecondsPlayed",
                "CatalogPlacedFurnishings",
                "placedFurnishings = {}",
                "houseLimits = {}",
                "GetCurrentZoneHouseId",
                "GetNextPlacedHousingFurnitureId",
                "GetPlacedHousingFurnitureInfo",
                "GetPlacedFurnitureLink",
                "GetHouseFurnishingPlacementLimit",
                "GetNumHouseFurnishingsPlaced",
                "EVENT_HOUSING_FURNITURE_PLACED",
                "CatalogScribing",
                "CatalogLiveActivities",
                "CatalogMailbox",
                "ScanAllSkillLines",
                "ScanArmoryBuilds",
                "ScanZoneCompletion",
                "ScanCadwellAlmanac",
                "CURT_ARCHIVAL_FORTUNES",
                "SCRIBING_DATA_MANAGER",
                "PROMOTIONAL_EVENT_MANAGER",
            };

            foreach (string token in requiredTokens)
            {
                Assert.Contains(token, lua);
            }

            Assert.DoesNotContain("ZO_ITEM_SET_COLLECTIONS_DATA_MANAGER", lua);
            Assert.DoesNotContain("GetItemSetCollectionNumPieces", lua);
            Assert.DoesNotContain("GetAntiquitySetId", lua);

            // ScanLorebooks must exclude Crafting Motifs so motifs aren't duplicated into Lorebooks
            int lbStart = lua.IndexOf("local function ScanLorebooks()", StringComparison.Ordinal);
            int lbEnd = lua.IndexOf("--------------------------------------------------------------------------------", lbStart, StringComparison.Ordinal);
            Assert.True(lbStart > 0 && lbEnd > lbStart);
            string lbBody = lua.Substring(lbStart, lbEnd - lbStart);
            Assert.Contains("motif", lbBody, StringComparison.OrdinalIgnoreCase);

            // Ensure slash command, local namespace, event filter, & SavedVariables key are preserved cleanly
            Assert.Contains("ZO_SavedVars:NewAccountWide(\"AccountCatalogerVars\"", lua);
            Assert.Contains("SLASH_COMMANDS[\"/catalog\"]", lua);
            Assert.Contains("local AccountCataloger = {", lua);
            Assert.Contains("EVENT_MANAGER:AddFilterForEvent(AC.name, EVENT_INVENTORY_SINGLE_SLOT_UPDATE", lua);
            Assert.Contains("GetNumZones()", lua);
            Assert.Contains("GetZoneId(", lua);
            Assert.Contains("if recovered > 0 or loreAcquired > 0 or hasLead then", lua);
            Assert.DoesNotContain("GetNumCadwellZonePOIs", lua);
            Assert.DoesNotContain("= GetMaxTradingHouseListings()", lua);
            Assert.DoesNotContain("pcall(", lua);
        }
    }
}
