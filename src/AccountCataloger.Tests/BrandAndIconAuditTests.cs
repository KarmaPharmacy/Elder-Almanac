using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AccountCataloger.Core.Models;
using AccountCataloger.Core.Services;
using AccountCataloger.Core.ViewModels;
using Xunit;

namespace AccountCataloger.Tests
{
    public class BrandAndIconAuditTests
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
            throw new DirectoryNotFoundException("Could not locate AccountCataloger addon root.");
        }

        [Fact]
        public void CodebaseAndDocs_ContainNoOverusedLegacyBrandWord()
        {
            string root = FindAddonRoot();
            string forbidden = "Sovereign";
            var files = Directory.GetFiles(root, "*.*", SearchOption.AllDirectories)
                .Where(p => !p.Contains("\\obj\\") && !p.Contains("\\bin\\") && !p.Contains("\\dist\\"))
                .Where(p => !p.EndsWith("BrandAndIconAuditTests.cs", StringComparison.OrdinalIgnoreCase))
                .Where(p => p.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) ||
                            p.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase) ||
                            p.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase) ||
                            p.EndsWith(".txt", StringComparison.OrdinalIgnoreCase) ||
                            p.EndsWith(".ps1", StringComparison.OrdinalIgnoreCase) ||
                            p.EndsWith(".md", StringComparison.OrdinalIgnoreCase));

            foreach (string file in files)
            {
                string content = File.ReadAllText(file);
                Assert.DoesNotContain(forbidden, content, StringComparison.OrdinalIgnoreCase);
            }
        }

        [Fact]
        public void Manifest_AndCsproj_AndMultiResIco_AreConfiguredForElderAlmanac()
        {
            string root = FindAddonRoot();
            string manifest = File.ReadAllText(Path.Combine(root, "AccountCataloger.txt"));
            Assert.Contains("## Title: Elder Almanac", manifest);
            Assert.Contains("## Version: 2.2.1", manifest);
            Assert.Contains("## AddOnVersion: 221", manifest);
            Assert.Contains("## SavedVariables: AccountCatalogerVars", manifest);

            string csproj = File.ReadAllText(Path.Combine(root, "src", "AccountCatalogerClient", "AccountCatalogerClient.csproj"));
            Assert.Contains("<AssemblyName>ElderAlmanac</AssemblyName>", csproj);
            Assert.Contains("<ApplicationIcon>Assets\\ElderAlmanac.ico</ApplicationIcon>", csproj);

            string icoPath = Path.Combine(root, "src", "AccountCatalogerClient", "Assets", "ElderAlmanac.ico");
            Assert.True(File.Exists(icoPath), $"Missing multi-res app icon at {icoPath}");

            byte[] bytes = File.ReadAllBytes(icoPath);
            Assert.True(bytes.Length > 200);
            ushort reserved = BitConverter.ToUInt16(bytes, 0);
            ushort icoType = BitConverter.ToUInt16(bytes, 2);
            ushort count = BitConverter.ToUInt16(bytes, 4);
            Assert.Equal((ushort)0, reserved);
            Assert.Equal((ushort)1, icoType);
            Assert.True(count >= 4, $"Expected at least 4 icon sizes in .ico, got {count}");

            var sizes = new HashSet<int>();
            for (int i = 0; i < count; i++)
            {
                int entryOffset = 6 + i * 16;
                int w = bytes[entryOffset] == 0 ? 256 : bytes[entryOffset];
                sizes.Add(w);
            }
            Assert.Contains(16, sizes);
            Assert.Contains(32, sizes);
            Assert.Contains(48, sizes);
            Assert.Contains(256, sizes);
        }

        [Fact]
        public void ThemeDictionary_AndNavItems_ProvideVectorIconsForEverySectionIncludingFurnishings()
        {
            string root = FindAddonRoot();
            string themeXaml = File.ReadAllText(Path.Combine(root, "src", "AccountCatalogerClient", "Themes", "ObsidianBrass.xaml"));
            Assert.Contains("x:Key=\"IconBrandAstrolabe\"", themeXaml);

            using var vm = new MainViewModel(autoStartWatcher: false);
            Assert.Contains(vm.NavItems, n => n.Key == "Furnishings");
            foreach (var nav in vm.NavItems)
            {
                Assert.False(string.IsNullOrWhiteSpace(nav.IconKey), $"Nav item {nav.Key} missing vector IconKey");
                Assert.Contains($"x:Key=\"{nav.IconKey}\"", themeXaml);
            }

            // Verify renamed core types compile and exist cleanly
            Assert.NotNull(typeof(AlmanacVault));
            Assert.NotNull(typeof(AlmanacVaultBuilder));
        }
    }
}
