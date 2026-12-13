
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Tools;

namespace PanningSpawnControl
{
    internal sealed class PanningManager
    {
        private readonly ModEntry _mod;

        private readonly Dictionary<GameLocation, Point>
            _ownedSpots = new();

        public PanningManager(ModEntry mod)
        {
            _mod = mod;
        }

        internal bool TrySpawn(GameLocation location)
        {
            if (!_mod.IsEnabled || _mod.DailyUses >= 10)
                return false;

            // Only one owned spot per location.
            if (_ownedSpots.ContainsKey(location))
                return true;

            if (location.orePanPoint.Value != Point.Zero)
                return false;

            var candidates = new List<Point>();

            try
            {
                var backLayer = location.Map.GetLayer("Back");

                for (int x = 0; x < backLayer.LayerWidth; x++)
                {
                    for (int y = 0; y < backLayer.LayerHeight; y++)
                    {
                        Point point = new(x, y);

                        if (!location.isOpenWater(x, y))
                            continue;

                        if (FishingRod.distanceToLand(
                            x,
                            y,
                            location
                        ) > 1)
                            continue;

                        if (location.getTileIndexAt(
                            point,
                            "Buildings"
                        ) != -1)
                            continue;

                        candidates.Add(point);
                    }
                }
            }
            catch (Exception ex)
            {
                _mod.Monitor.Log(
                    $"Unable to inspect water tiles in {location.Name}: {ex.Message}",
                    StardewModdingAPI.LogLevel.Warn
                );

                return false;
            }

            if (candidates.Count == 0)
                return false;

            Point selected = candidates[
                Game1.random.Next(candidates.Count)
            ];

            return AssignSpot(location, selected);
        }

        // Respawn at the exact tile where the previous spot was collected.
        internal bool TrySpawnAt(
            GameLocation location,
            Point point
        )
        {
            if (!_mod.IsEnabled || _mod.DailyUses >= 10)
                return false;

            if (point == Point.Zero)
                return false;

            if (location.orePanPoint.Value != Point.Zero)
                return false;

            try
            {
                // Validate the original tile.
                if (!location.isOpenWater(point.X, point.Y))
                    return false;

                if (FishingRod.distanceToLand(
                    point.X,
                    point.Y,
                    location
                ) > 1)
                    return false;

                if (location.getTileIndexAt(
                    point,
                    "Buildings"
                ) != -1)
                    return false;

                return AssignSpot(location, point);
            }
            catch (Exception ex)
            {
                _mod.Monitor.Log(
                    $"Unable to respawn at original tile in {location.Name}: {ex.Message}",
                    StardewModdingAPI.LogLevel.Warn
                );

                return false;
            }
        }

        private bool AssignSpot(
            GameLocation location,
            Point point
        )
        {
            if (location.orePanPoint.Value != Point.Zero)
                return false;

            location.orePanPoint.Value = point;

            _ownedSpots[location] = point;

            _mod.Monitor.Log(
                $"Spawned panning spot at {location.Name}: {point}.",
                StardewModdingAPI.LogLevel.Debug
            );

            return true;
        }

        internal void ForgetSpot(GameLocation location)
        {
            _ownedSpots.Remove(location);
        }

        internal void ClearOwnedSpots()
        {
            foreach (var entry in _ownedSpots.ToList())
            {
                if (entry.Key.orePanPoint.Value == entry.Value)
                {
                    entry.Key.orePanPoint.Value = Point.Zero;
                }
            }

            _ownedSpots.Clear();
        }

        internal void ClearAllLocations(
            IEnumerable<GameLocation> locations
        )
        {
            ClearOwnedSpots();

            foreach (GameLocation location in locations)
            {
                location.orePanPoint.Value = Point.Zero;
            }
        }
    }
}
