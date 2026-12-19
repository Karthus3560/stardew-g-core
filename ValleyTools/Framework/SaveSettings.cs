using System;
using System.Linq;
using System.Text;
using StardewModdingAPI;
using StardewModdingAPI.Enums;
using StardewModdingAPI.Events;
using ValleyTools.Features;

namespace ValleyTools.Framework
{
    /// <summary>
    /// Gives every save its own gameplay settings (<see cref="ModConfig.Cheats"/>). They're kept in SMAPI's data folder, not in the
    /// save file. Config.json keeps the shared settings, which a save takes over the first time it's opened. Keys, menu look,
    /// favourites, presets and the crafting menu's layout stay shared.
    /// </summary>
    internal sealed class SaveSettings
    {
        private readonly ModEntry mod;
        private IModHelper Helper => this.mod.Helper;

        /// <summary>Data key of the loaded save's own settings, or null on the title screen or while all saves share one set.</summary>
        private string? key;

        /// <summary>The shared settings, while a save's own are in <see cref="ModConfig.Cheats"/>.</summary>
        private CheatSettings? shared;

        /// <summary>The loaded save's file couldn't be read: it's never overwritten.</summary>
        private bool unreadable;

        private bool newFarm;

        public SaveSettings(ModEntry mod)
        {
            this.mod = mod;
            this.Helper.Events.Specialized.LoadStageChanged += this.OnLoadStageChanged;
            this.Helper.Events.GameLoop.SaveLoaded += this.OnSaveLoaded;
            this.Helper.Events.GameLoop.ReturnedToTitle += this.OnReturnedToTitle;
        }

        private static string KeyFor(string save)
        {
            // data keys only take plain letters; a name with others gets a number made from the whole name, so two never collide
            string plain = new(save.Select(c => c < 128 && (char.IsLetterOrDigit(c) || c is '_' or '-') ? c : '_').ToArray());
            if (plain == save)
                return "save-" + plain;
            uint hash = 2166136261;
            foreach (byte b in Encoding.UTF8.GetBytes(save))
                hash = (hash ^ b) * 16777619;
            return $"save-{plain}-{hash:x8}";
        }

        private void OnLoadStageChanged(object? sender, LoadStageChangedEventArgs e)
        {
            if (Context.ScreenId != 0)
                return; // the second player of a split screen plays with the first one's settings
            if (e.NewStage == LoadStage.CreatedBasicInfo)
                this.newFarm = true;
            if (e.NewStage is LoadStage.CreatedBasicInfo or LoadStage.SaveLoadedBasicInfo)
                this.Use();
        }

        [EventPriority(EventPriority.High + 100)]
        private void OnSaveLoaded(object? sender, SaveLoadedEventArgs e)
        {
            if (Context.ScreenId == 0)
                this.Use();
            this.newFarm = false;
        }

        [EventPriority(EventPriority.Low - 100)]
        private void OnReturnedToTitle(object? sender, ReturnedToTitleEventArgs e)
        {
            if (Context.ScreenId == 0)
                this.Leave();
            this.newFarm = false;
        }

        /// <summary>Switches to the loaded save's own settings.</summary>
        private void Use()
        {
            var config = this.mod.Config;
            if (!config.SettingsPerSave || Constants.SaveFolderName is not { Length: > 0 } save)
                return;
            string wanted = KeyFor(save);
            if (this.key == wanted)
                return;
            this.Leave();

            CheatSettings? own = null;
            bool failed = false;
            try
            {
                own = this.Helper.Data.ReadGlobalData<CheatSettings>(wanted);
            }
            catch (Exception ex)
            {
                failed = true;
                this.mod.Monitor.Log($"This save's own G-Core settings couldn't be read, so it uses the shared ones for now and changes aren't kept (the file is left as it is).\n{ex.Message}", LogLevel.Error);
            }

            string from = "its own settings";
            if (own == null)
            {
                from = this.newFarm ? "fresh settings (new farm)" : "a copy of the shared settings (first time)";
                own = this.newFarm ? config.NewFarm?.Clone() ?? new CheatSettings() : config.Cheats.Clone();
            }
            own.Settle();
            this.shared = config.Cheats;
            config.Cheats = own;
            this.key = wanted;
            this.unreadable = failed;
            PlayerFeatures.ResetState();
            this.mod.SaveConfig();
            this.mod.Monitor.Log($"Settings for {save}: {from}.", LogLevel.Trace);
        }

        /// <summary>Saves the save's own settings and goes back to the shared ones.</summary>
        private void Leave()
        {
            if (this.key == null)
                return;
            this.mod.SaveConfig();
            this.mod.Config.Cheats = this.shared!;
            this.shared = null;
            this.key = null;
            this.unreadable = false;
            PlayerFeatures.ResetState();
        }

        /// <summary>Writes the save's own settings, then runs <paramref name="writeConfig"/> with the shared ones in place.</summary>
        public void Write(Action writeConfig)
        {
            var config = this.mod.Config;
            config.Cheats.Settle(); // note which features exist now, so a later update's new ones are told apart
            this.shared?.Settle();
            config.NewFarm?.Settle();
            if (this.key == null || this.shared == null)
            {
                writeConfig();
                return;
            }
            var own = config.Cheats;
            if (!this.unreadable)
            {
                try
                {
                    this.Helper.Data.WriteGlobalData(this.key, own);
                }
                catch (Exception ex)
                {
                    this.mod.LogOnce("save settings", $"This save's G-Core settings couldn't be saved: {ex.Message}");
                }
            }
            config.Cheats = this.shared;
            try
            {
                writeConfig();
            }
            finally
            {
                config.Cheats = own;
            }
        }

        /// <summary>The player switched separate settings on or off. What they see stays as it is either way.</summary>
        public void SetSeparate(bool on)
        {
            var config = this.mod.Config;
            if (config.SettingsPerSave == on)
                return;
            if (on)
            {
                config.SettingsPerSave = true;
                if (Context.IsWorldReady && Constants.SaveFolderName is { Length: > 0 } save)
                {
                    this.shared = config.Cheats.Clone();
                    this.key = KeyFor(save);
                    this.unreadable = false;
                }
            }
            else
            {
                this.mod.SaveConfig(); // this save's own set stays on disk
                config.SettingsPerSave = false;
                this.shared = null;
                this.key = null;
            }
            this.mod.SaveConfig();
        }

        /// <summary>After "All settings > Start over": the shared settings are fresh too.</summary>
        public void Restarted()
        {
            if (this.key != null)
                this.shared = new CheatSettings();
        }
    }
}
