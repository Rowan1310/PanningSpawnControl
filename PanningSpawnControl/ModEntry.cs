using HarmonyLib;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;

namespace PanningSpawnControl;

internal sealed class ModEntry : Mod
{
    internal static ModEntry Instance { get; private set; } = null!;

    internal PanningManager Manager { get; private set; } = null!;

    internal bool IsEnabled { get; private set; }

    internal int DailyUses { get; private set; }

    private const string SaveKey = "DailyPanningUses";

    public override void Entry(IModHelper helper)
    {
        Instance = this;
        Manager = new PanningManager(this);

        PanningPatch.Apply(
            new Harmony(ModManifest.UniqueID),
            Monitor
        );

        helper.Events.Input.ButtonPressed += OnButtonPressed;
        helper.Events.GameLoop.SaveLoaded += OnSaveLoaded;
        helper.Events.GameLoop.DayStarted += OnDayStarted;
        helper.Events.Player.Warped += OnPlayerWarped;

        Monitor.Log(
            "Panning Spawn Control initialized.",
            LogLevel.Info
        );
    }

    private void OnButtonPressed(
        object? sender,
        ButtonPressedEventArgs e
    )
    {
        if (e.Button != SButton.Z || !Context.IsWorldReady)
            return;

        if (IsEnabled)
        {
            IsEnabled = false;
            Manager.ClearOwnedSpots();

            Monitor.Log(
                "Manual panning spawn disabled. Mod spots removed.",
                LogLevel.Info
            );

            return;
        }

        if (DailyUses >= 10)
        {
            Monitor.Log(
                "Daily panning limit reached (10/10).",
                LogLevel.Warn
            );
            return;
        }

        if (Game1.currentLocation == null)
            return;

        IsEnabled = true;

        if (!Manager.TrySpawn(Game1.currentLocation))
        {
            IsEnabled = false;

            Monitor.Log(
                "No valid panning water spot found in this location.",
                LogLevel.Warn
            );
            return;
        }

        Monitor.Log(
            $"Manual panning spawn enabled ({DailyUses}/10).",
            LogLevel.Info
        );
    }

    private void OnSaveLoaded(
        object? sender,
        SaveLoadedEventArgs e
    )
    {
        IsEnabled = false;

        DailyUses =
            Helper.Data.ReadSaveData<int?>(SaveKey) ?? 0;

        Manager.ClearAllLocations(Game1.locations);

        Monitor.Log(
            $"Daily panning count restored: {DailyUses}/10.",
            LogLevel.Info
        );
    }

    private void OnDayStarted(
        object? sender,
        DayStartedEventArgs e
    )
    {
        DailyUses = 0;

        Helper.Data.WriteSaveData(SaveKey, DailyUses);

        Manager.ClearAllLocations(Game1.locations);

        if (IsEnabled && Game1.currentLocation != null)
            Manager.TrySpawn(Game1.currentLocation);

        Monitor.Log(
            "Daily panning counter reset.",
            LogLevel.Info
        );
    }

    private void OnPlayerWarped(
        object? sender,
        WarpedEventArgs e
    )
    {
        if (!IsEnabled || DailyUses >= 10)
            return;

        Manager.TrySpawn(e.NewLocation);
    }

    internal void OnSpotCollected(GameLocation location)
    {
        if (!IsEnabled || DailyUses >= 10)
            return;

        DailyUses++;

        Helper.Data.WriteSaveData(SaveKey, DailyUses);

        Monitor.Log(
            $"Panning collected: {DailyUses}/10.",
            LogLevel.Info
        );

        if (DailyUses >= 10)
        {
            Manager.ClearOwnedSpots();

            Monitor.Log(
                "Daily limit reached. All remaining mod spots removed.",
                LogLevel.Warn
            );

            return;
        }

        Manager.ForgetSpot(location);

        Manager.TrySpawn(location);
    }
}