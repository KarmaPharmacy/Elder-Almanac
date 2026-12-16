using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using AccountCataloger.Core.Serialization;

namespace AccountCataloger.Core.Services
{
    public sealed class UserPreferences
    {
        public string? SavedVarsPathOverride { get; set; }
        public bool IncludeGuildBanks { get; set; }
        public bool IncludeHidden { get; set; }
        public string SelectedScope { get; set; } = "All Accounts";
        public string SelectedNavKey { get; set; } = "Summary";
        public List<string> HiddenItemIds { get; set; } = new List<string>();
    }

    public static class UserPreferencesStore
    {
        public static UserPreferences Load(string? path = null)
        {
            string target = string.IsNullOrWhiteSpace(path) ? EsoPathDiscovery.PreferencesFilePath : path!;
            if (!File.Exists(target))
                return new UserPreferences();

            try
            {
                string json = File.ReadAllText(target, Encoding.UTF8);
                var loaded = JsonCodec.Deserialize<UserPreferences>(json);
                if (loaded == null)
                    return new UserPreferences();

                if (loaded.HiddenItemIds == null)
                    loaded.HiddenItemIds = new List<string>();
                if (string.IsNullOrWhiteSpace(loaded.SelectedScope))
                    loaded.SelectedScope = "All Accounts";
                if (string.IsNullOrWhiteSpace(loaded.SelectedNavKey))
                    loaded.SelectedNavKey = "Summary";

                return loaded;
            }
            catch
            {
                return new UserPreferences();
            }
        }

        public static void Save(UserPreferences preferences, string? path = null)
        {
            if (preferences == null)
                throw new ArgumentNullException(nameof(preferences));

            string target = string.IsNullOrWhiteSpace(path) ? EsoPathDiscovery.PreferencesFilePath : path!;
            string? dir = Path.GetDirectoryName(target);
            if (!string.IsNullOrWhiteSpace(dir))
                Directory.CreateDirectory(dir!);

            string json = JsonCodec.Serialize(preferences, indented: true);
            string tempFile = target + ".tmp";
            File.WriteAllText(tempFile, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            File.Copy(tempFile, target, overwrite: true);
            try { File.Delete(tempFile); } catch { }
        }
    }
}
