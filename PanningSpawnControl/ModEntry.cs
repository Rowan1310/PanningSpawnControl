
using System;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;

namespace PanningSpawnControl
{
    internal sealed class ModEntry : Mod
    {
        private const string SaveKey = "DailyPanningUses";
        private const int MaxDailyUses = 10;

        public static ModEntry Instance { get; private set; } = null!;

        public PanningManager Manager { get; private set; } = null!;

        // Spawn disabled by default.
        public bool IsEnabled { get; private set; } = false;

        public int DailyUses { get; private set; }

        private sealed class PanningSaveData
        {
            public int DailyUses { get; set; }
        }

        public override void Entry(IModHelper helper)
        {
            Instance = this;

            Manager = new PanningManager(this);

            var harmony = new Harmony(ModManifest.UniqueID);

            PanningPatch.Apply(harmony, Monitor);

            helper.Events.Input.ButtonPressed += OnButtonPressed;
            helper.Events.GameLoop.SaveLoaded += OnSaveLoaded;
            helper.Events.GameLoop.DayStarted += OnDayStarted;
            helper.Events.Player.Warped += OnWarped;

            Monitor.Log(
                "Panning Spawn Control initialized. Spawn is disabled by default.",
                LogLevel.Info
            );
        }

        private void OnSaveLoaded(
            object? sender,
            SaveLoadedEventArgs e
        )
        {
            IsEnabled = false;

            PanningSaveData data =
                Helper.Data.ReadSaveData<PanningSaveData>(SaveKey)
                ?? new PanningSaveData();

            DailyUses = Math.Clamp(
                data.DailyUses,
                0,
                MaxDailyUses
            );

            Manager.ClearOwnedSpots();

            Monitor.Log(
                $"Daily panning uses loaded: {DailyUses}/{MaxDailyUses}. Spawn is OFF.",
                LogLevel.Info
            );

            // No automatic spawning when loading a save.
        }

        private void OnDayStarted(
            object? sender,
            DayStartedEventArgs e
        )
        {
            // Reset spawn state every morning.
            IsEnabled = false;

            DailyUses = 0;

            SaveDailyUses();

            Manager.ClearOwnedSpots();

            Monitor.Log(
                "New day started. Daily limit reset. Spawn is OFF.",
                LogLevel.Info
            );

            // No automatic spawning at the beginning of a day.
        }

        private void OnWarped(
            object? sender,
            WarpedEventArgs e
        )
        {
            if (!IsEnabled)
                return;

            if (DailyUses >= MaxDailyUses)
                return;

            Manager.TrySpawn(e.NewLocation);
        }

        private void OnButtonPressed(
            object? sender,
            ButtonPressedEventArgs e
        )
        {
            if (!Context.IsWorldReady)
                return;

            if (e.Button != SButton.Z)
                return;

            IsEnabled = !IsEnabled;

            if (!IsEnabled)
            {
                Manager.ClearOwnedSpots();

                Monitor.Log(
                    "Manual panning spawning disabled.",
                    LogLevel.Info
                );
            }
            else
            {
                if (DailyUses < MaxDailyUses)
                {
                    Manager.TrySpawn(Game1.currentLocation);
                }

                Monitor.Log(
                    $"Manual panning spawning enabled. Daily uses: {DailyUses}/{MaxDailyUses}.",
                    LogLevel.Info
                );
            }
        }

        public void OnSpotCollected(
            GameLocation location,
            Point collectedPoint
        )
        {
            if (!Context.IsWorldReady)
                return;

            if (!IsEnabled)
                return;

            if (DailyUses >= MaxDailyUses)
                return;

            if (collectedPoint == Point.Zero)
                return;

            DailyUses++;

            SaveDailyUses();

            Monitor.Log(
                $"Panning collected: {DailyUses}/{MaxDailyUses}.",
                LogLevel.Debug
            );

            // Stop all spawning after the tenth collection.
            if (DailyUses >= MaxDailyUses)
            {
                Manager.ClearOwnedSpots();

                Monitor.Log(
                    "Daily panning limit reached. No more spots will spawn today.",
                    LogLevel.Info
                );

                return;
            }

            // Remove the old ownership record.
            Manager.ForgetSpot(location);

            // Respawn at the exact same tile.
            bool respawned = Manager.TrySpawnAt(
                location,
                collectedPoint
            );

            if (respawned)
            {
                Monitor.Log(
                    $"Instant respawn at original tile: {location.Name} {collectedPoint}.",
                    LogLevel.Debug
                );
            }
            else
            {
                Monitor.Log(
                    $"Could not respawn at original tile: {location.Name} {collectedPoint}. No random fallback used.",
                    LogLevel.Warn
                );
            }
        }

        private void SaveDailyUses()
        {
            Helper.Data.WriteSaveData(
                SaveKey,
                new PanningSaveData
                {
                    DailyUses = DailyUses
                }
            );
        }
    }
}
