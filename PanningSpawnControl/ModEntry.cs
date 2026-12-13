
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

        public bool IsEnabled { get; private set; } = false;

        public int DailyUses { get; private set; }

        private sealed class PanningSaveData
        {
            public int DailyUses { get; set; }
            public int Day { get; set; } = -1;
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
                "Panning Spawn Control initialized. Spawn OFF.",
                LogLevel.Info
            );
        }

        private void OnSaveLoaded(
            object? sender,
            SaveLoadedEventArgs e)
        {
            IsEnabled = false;

            int currentDay = Game1.Date.TotalDays;

            PanningSaveData data =
                Helper.Data.ReadSaveData<PanningSaveData>(SaveKey)
                ?? new PanningSaveData();

            if (data.Day == currentDay)
            {
                DailyUses = Math.Clamp(
                    data.DailyUses, 0, MaxDailyUses
                );
            }
            else
            {
                DailyUses = 0;
                SaveDailyUses();
            }

            Manager.ClearOwnedSpots();

            Monitor.Log(
                $"Daily panning uses: {DailyUses}/{MaxDailyUses}. Spawn OFF.",
                LogLevel.Info
            );
        }

        private void OnDayStarted(
            object? sender,
            DayStartedEventArgs e)
        {
            IsEnabled = false;
            DailyUses = 0;

            SaveDailyUses();
            Manager.ClearOwnedSpots();

            Monitor.Log(
                "New day. Daily uses reset to 0/10. Spawn OFF.",
                LogLevel.Info
            );
        }

        private void OnWarped(
            object? sender,
            WarpedEventArgs e)
        {
            if (!IsEnabled || DailyUses >= MaxDailyUses)
                return;

            Manager.TrySpawn(e.NewLocation);
        }

        private void OnButtonPressed(
            object? sender,
            ButtonPressedEventArgs e)
        {
            if (!Context.IsWorldReady || e.Button != SButton.Z)
                return;

            IsEnabled = !IsEnabled;

            if (!IsEnabled)
            {
                Manager.ClearOwnedSpots();

                Game1.addHUDMessage(
                    new HUDMessage("Panning Spawn Control: OFF")
                );

                Monitor.Log(
                    $"Spawning OFF. Daily uses: {DailyUses}/10.",
                    LogLevel.Info
                );

                return;
            }

            if (DailyUses < MaxDailyUses)
                Manager.TrySpawn(Game1.currentLocation);

            Game1.addHUDMessage(
                new HUDMessage("Panning Spawn Control: ON")
            );

            Monitor.Log(
                $"Spawning ON. Daily uses: {DailyUses}/10.",
                LogLevel.Info
            );
        }

        public void OnSpotCollected(
            GameLocation location,
            Point collectedPoint)
        {
            if (!Context.IsWorldReady || !IsEnabled)
                return;

            if (DailyUses >= MaxDailyUses)
                return;

            if (collectedPoint == Point.Zero)
                return;

            DailyUses++;
            SaveDailyUses();

            Monitor.Log(
                $"Panning collected: {DailyUses}/10.",
                LogLevel.Debug
            );

            if (DailyUses >= MaxDailyUses)
            {
                Manager.ClearOwnedSpots();

                Monitor.Log(
                    "Daily panning limit reached.",
                    LogLevel.Info
                );

                return;
            }

            Manager.ForgetSpot(location);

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
                    $"Respawn failed at {location.Name} {collectedPoint}.",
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
                    DailyUses = DailyUses,
                    Day = Game1.Date.TotalDays
                }
            );
        }
    }
}
