
using System;
using HarmonyLib;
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

        public bool IsEnabled { get; private set; } = true;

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
                "Panning Spawn Control initialized.",
                LogLevel.Info
            );
        }

        private void OnSaveLoaded(object? sender, SaveLoadedEventArgs e)
        {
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
                $"Daily panning uses loaded: {DailyUses}/{MaxDailyUses}.",
                LogLevel.Debug
            );

            if (IsEnabled && DailyUses < MaxDailyUses)
            {
                Manager.TrySpawn(Game1.currentLocation);
            }
        }

        private void OnDayStarted(object? sender, DayStartedEventArgs e)
        {
            DailyUses = 0;

            SaveDailyUses();

            Manager.ClearOwnedSpots();

            Monitor.Log(
                "Daily panning limit has been reset.",
                LogLevel.Debug
            );

            if (IsEnabled)
            {
                Manager.TrySpawn(Game1.currentLocation);
            }
        }

        private void OnWarped(object? sender, WarpedEventArgs e)
        {
            if (!IsEnabled)
                return;

            if (DailyUses >= MaxDailyUses)
                return;

            Manager.TrySpawn(e.NewLocation);
        }

        private void OnButtonPressed(object? sender, ButtonPressedEventArgs e)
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

        public void OnSpotCollected(GameLocation location)
        {
            if (!Context.IsWorldReady)
                return;

            if (!IsEnabled)
                return;

            if (DailyUses >= MaxDailyUses)
                return;

            DailyUses++;

            SaveDailyUses();

            Monitor.Log(
                $"Panning collected: {DailyUses}/{MaxDailyUses}.",
                LogLevel.Debug
            );

            if (DailyUses >= MaxDailyUses)
            {
                Manager.ClearOwnedSpots();

                Monitor.Log(
                    "Daily panning limit reached. No more spots will spawn today.",
                    LogLevel.Info
                );

                return;
            }

            Manager.ForgetSpot(location);

            Manager.TrySpawn(location);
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
