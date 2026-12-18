using System;
using System.IO;
using StardewModdingAPI;

namespace ValleyTools.Framework
{
    /// <summary>
    /// Keeps a copy of the settings outside the mod folder (in SMAPI's own data folder). Updating by deleting or replacing the folder,
    /// as mod managers do, takes config.json with it; the next start then puts the settings back from the copy.
    /// </summary>
    internal static class SettingsBackup
    {
        private const string Key = "settings-backup";

        public static bool HasConfigFile(IModHelper helper) => File.Exists(Path.Combine(helper.DirectoryPath, "config.json"));

        public static ModConfig? Read(IModHelper helper, IMonitor monitor)
        {
            try
            {
                return helper.Data.ReadGlobalData<ModConfig>(Key);
            }
            catch (Exception ex)
            {
                monitor.Log($"The settings copy couldn't be read, so G-Core starts with default settings: {ex.Message}", LogLevel.Warn);
                return null;
            }
        }

        public static void Write(IModHelper helper, IMonitor monitor, ModConfig config)
        {
            try
            {
                helper.Data.WriteGlobalData(Key, config.KeepSettings ? config : null);
            }
            catch (Exception ex)
            {
                monitor.LogOnce($"The settings copy couldn't be saved: {ex.Message}", LogLevel.Warn);
            }
        }
    }
}
