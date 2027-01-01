using System;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace Strata
{
    // Seamless Pockets (remi.seamlesspockets) runs its own cross-map AI on
    // every portal whose far side leads back. On Strata's level links that is
    // a second AI steering the same pawns as Strata's relays, and the two pull
    // colonists back and forth between floors until they starve or break.
    // Its public opt-out hands it a predicate; every portal Strata treats as a
    // level link is left to Strata. Other portals (vanilla caves, quest-site
    // vaults) stay with Seamless Pockets. No dependency: reflection only.
    [StaticConstructorOnStartup]
    public static class SeamlessPocketsOptOut
    {
        private const string PackageId = "remi.seamlesspockets";

        public static bool Registered { get; private set; }

        static SeamlessPocketsOptOut()
        {
            if (!ModsConfig.IsActive(PackageId))
            {
                return;
            }
            try
            {
                Type api = AccessTools.TypeByName("SeamlessPockets.PortalApi");
                Func<MapPortal, bool> leaveAlone = LevelGraph.IsLevelPortal;
                MethodInfo register = null;
                if (api != null)
                {
                    foreach (MethodInfo method in api.GetMethods(BindingFlags.Public | BindingFlags.Static))
                    {
                        ParameterInfo[] parameters = method.GetParameters();
                        if (method.Name == "LeaveAlone" && parameters.Length == 1
                            && parameters[0].ParameterType.IsAssignableFrom(leaveAlone.GetType()))
                        {
                            register = method;
                            break;
                        }
                    }
                }
                if (register == null)
                {
                    Log.Warning("[Strata] Seamless Pockets is loaded but its LeaveAlone opt-out was not found; both mods may steer pawns on Strata stairs.");
                    return;
                }
                register.Invoke(null, new object[] { leaveAlone });
                Registered = true;
                StrataLog.Verbose("[Strata] Seamless Pockets told to leave Strata level links alone.");
            }
            catch (Exception e)
            {
                Log.Warning("[Strata] Seamless Pockets opt-out failed: " + e);
            }
        }
    }
}
