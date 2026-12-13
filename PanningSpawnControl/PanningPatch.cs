
using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;

namespace PanningSpawnControl
{
    internal static class PanningPatch
    {
        private sealed class PanUseState
        {
            internal GameLocation Location { get; }

            internal Point Before { get; }

            internal PanUseState(
                GameLocation location,
                Point before
            )
            {
                Location = location;
                Before = before;
            }
        }

        internal static void Apply(
            Harmony harmony,
            IMonitor monitor
        )
        {
            Assembly gameAssembly = typeof(GameLocation).Assembly;

            int vanillaPatchCount = 0;

            foreach (Type type in gameAssembly.GetTypes())
            {
                MethodInfo[] methods = type.GetMethods(
                    BindingFlags.Instance
                    | BindingFlags.Public
                    | BindingFlags.NonPublic
                    | BindingFlags.DeclaredOnly
                );

                foreach (MethodInfo method in methods)
                {
                    if (method.Name != "performOrePanTenMinuteUpdate")
                        continue;

                    if (method.IsAbstract)
                        continue;

                    harmony.Patch(
                        method,
                        prefix: new HarmonyMethod(
                            typeof(PanningPatch),
                            nameof(BlockVanillaSpawn)
                        )
                    );

                    vanillaPatchCount++;
                }
            }

            monitor.Log(
                $"Blocked {vanillaPatchCount} vanilla panning spawn methods.",
                LogLevel.Info
            );

            Type? panType = gameAssembly.GetTypes()
                .FirstOrDefault(type => type.Name == "Pan");

            if (panType == null)
            {
                monitor.Log(
                    "Pan class not found. Collection counter patch unavailable.",
                    LogLevel.Error
                );

                return;
            }

            var panMethods = panType.GetMethods(
                BindingFlags.Instance
                | BindingFlags.Public
                | BindingFlags.NonPublic
            )
            .Where(method =>
                method.Name == "DoFunction"
                && method.GetParameters().Any(parameter =>
                    typeof(GameLocation).IsAssignableFrom(
                        parameter.ParameterType
                    )
                )
            );

            int panPatchCount = 0;

            foreach (MethodInfo method in panMethods)
            {
                harmony.Patch(
                    method,
                    prefix: new HarmonyMethod(
                        typeof(PanningPatch),
                        nameof(BeforePan)
                    ),
                    postfix: new HarmonyMethod(
                        typeof(PanningPatch),
                        nameof(AfterPan)
                    )
                );

                panPatchCount++;
            }

            monitor.Log(
                $"Patched {panPatchCount} Pan.DoFunction methods.",
                LogLevel.Info
            );
        }

        private static bool BlockVanillaSpawn()
        {
            return false;
        }

        private static void BeforePan(
            object[] __args,
            ref PanUseState? __state
        )
        {
            if (!ModEntry.Instance.IsEnabled)
                return;

            GameLocation? location = __args
                .OfType<GameLocation>()
                .FirstOrDefault();

            if (location == null)
                return;

            Point before = location.orePanPoint.Value;

            if (before == Point.Zero)
                return;

            __state = new PanUseState(
                location,
                before
            );
        }

        private static void AfterPan(
            PanUseState? __state
        )
        {
            if (__state == null)
                return;

            Point after = __state.Location.orePanPoint.Value;

            if (
                __state.Before != Point.Zero
                && after == Point.Zero
            )
            {
                ModEntry.Instance.OnSpotCollected(
                    __state.Location,
                    __state.Before
                );
            }
        }
    }
}
