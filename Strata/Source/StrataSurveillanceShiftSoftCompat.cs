using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace Strata
{
    // Soft-compat for Surveillance Shift (ferny.SurveillanceShift).
    //
    // SS video cables are a VEF pipe net (SS_VideoCableNet), so Strata's auto
    // and omni shaft junctions already sit on them on every level. But each
    // level keeps its own PipeNet and SS only looks at one net on one map, so
    // a camera downstairs never reached a station upstairs.
    //
    // Here a video net counts as joined to the net on the other side of every
    // linked shaft junction (link toggle on at both ends). With that:
    //   - stations and routers see cameras on joined nets (HasCameras),
    //   - a camera counts as monitored by a station or router on a joined net,
    //     so its view clears fog on its own level,
    //   - the camera list shows cameras from every joined level, and opening
    //     a feed on another level switches the view to that level, and
    //     "Stop viewing" switches back,
    //   - a tablet works from any level the router's level connects to.
    public static class StrataSurveillanceShiftSoftCompat
    {
        public const string PackageId = "ferny.SurveillanceShift";

        private const string VideoNetDefName = "SS_VideoCableNet";

        // Joined-net groups are rebuilt at most this often.
        private const int GroupCacheTicks = 60;

        private static bool bound;
        private static bool warned;

        private static Type cameraType;
        private static Type stationType;
        private static Type routerType;
        private static Type dialogType;
        private static MethodInfo cameraIsActive;
        private static MethodInfo stationIsBeingMonitored;
        private static MethodInfo routerIsBeingMonitored;
        private static MethodInfo routerIsActive;
        private static FieldInfo cameraCompResource;
        private static FieldInfo routerLinkedDevice;
        private static FieldInfo dialogCameras;
        private static FieldInfo dialogMap;
        private static FieldInfo stateActiveFeedCamera;
        private static FieldInfo stateActiveFeedMap;
        private static FieldInfo pipeNetConnectors;
        private static PropertyInfo compResourcePipeNet;
        private static JobDef monitorRemoteDeviceJob;

        private static string channel;

        private static readonly Dictionary<object, List<object>> groupByNet =
            new Dictionary<object, List<object>>(RefEq.Instance);

        private static int groupCacheTick = -1;

        private static readonly Queue<object> floodQueue = new Queue<object>();

        public static void TryPatch(Harmony harmony)
        {
            if (harmony == null || bound)
            {
                return;
            }

            bound = true;
            if (!ModsConfig.IsActive(PackageId)
                && ModLister.GetActiveModWithIdentifier(PackageId, ignorePostfix: true) == null)
            {
                return;
            }

            cameraType = AccessTools.TypeByName("SurveillanceShift.Building_Camera");
            stationType = AccessTools.TypeByName("SurveillanceShift.Building_SurveillanceStation");
            routerType = AccessTools.TypeByName("SurveillanceShift.Building_SurveillanceRouter");
            dialogType = AccessTools.TypeByName("SurveillanceShift.Dialog_SurveillanceCameras");
            Type stateType = AccessTools.TypeByName("SurveillanceShift.State");
            Type pipeNetType = AccessTools.TypeByName("PipeSystem.PipeNet");
            Type compResourceType = AccessTools.TypeByName("PipeSystem.CompResource");
            if (cameraType == null || stationType == null || routerType == null || dialogType == null
                || stateType == null || pipeNetType == null || compResourceType == null)
            {
                Log.Warning("[Strata] Surveillance Shift is loaded but its camera types were not found.");
                return;
            }

            cameraIsActive = AccessTools.PropertyGetter(cameraType, "IsActive");
            stationIsBeingMonitored = AccessTools.PropertyGetter(stationType, "IsBeingMonitored");
            routerIsBeingMonitored = AccessTools.PropertyGetter(routerType, "IsBeingMonitored");
            routerIsActive = AccessTools.PropertyGetter(routerType, "IsActive");
            cameraCompResource = AccessTools.Field(cameraType, "compResource");
            routerLinkedDevice = AccessTools.Field(routerType, "linkedDevice");
            dialogCameras = AccessTools.Field(dialogType, "cachedCameras");
            dialogMap = AccessTools.Field(dialogType, "map");
            stateActiveFeedCamera = AccessTools.Field(stateType, "ActiveFeedCamera");
            stateActiveFeedMap = AccessTools.Field(stateType, "ActiveFeedMap");
            pipeNetConnectors = AccessTools.Field(pipeNetType, "connectors");
            compResourcePipeNet = AccessTools.Property(compResourceType, "PipeNet");
            if (cameraIsActive == null || stationIsBeingMonitored == null || routerIsBeingMonitored == null
                || routerIsActive == null || cameraCompResource == null || routerLinkedDevice == null
                || dialogCameras == null || dialogMap == null || stateActiveFeedCamera == null
                || stateActiveFeedMap == null || pipeNetConnectors == null || compResourcePipeNet == null)
            {
                Log.Warning("[Strata] Surveillance Shift soft-compat: a camera member was not found; cross-level feeds are off.");
                return;
            }

            channel = VefPipeNetDiscovery.AutoChannelFor(VideoNetDefName);

            int n = 0;
            n += Patch(harmony, AccessTools.Method(cameraType, "PipeNetHasCameras"), postfix: nameof(PipeNetHasCameras_Postfix));
            n += Patch(harmony, AccessTools.PropertyGetter(cameraType, "IsMonitored"), postfix: nameof(IsMonitored_Postfix));
            n += Patch(harmony, routerIsBeingMonitored, postfix: nameof(RouterIsBeingMonitored_Postfix));
            n += Patch(harmony, AccessTools.Constructor(dialogType, new[] { typeof(Map), pipeNetType }),
                postfix: nameof(DialogCtor_Postfix));
            n += Patch(harmony, AccessTools.Method(dialogType, "AccessFeed"), postfix: nameof(AccessFeed_Postfix));
            n += Patch(harmony, AccessTools.Method(stateType, "DrawFeedReturnButton"),
                prefix: nameof(DrawFeedReturnButton_Prefix), postfix: nameof(DrawFeedReturnButton_Postfix));
            Log.Message("[Strata] Surveillance Shift soft-compat: " + n + "/6 patches (video cables cross shaft junctions).");
        }

        public static void ResetSession()
        {
            groupByNet.Clear();
            groupCacheTick = -1;
        }

        private static int Patch(Harmony harmony, MethodBase target, string prefix = null, string postfix = null)
        {
            if (target == null)
            {
                return 0;
            }
            try
            {
                harmony.Patch(target,
                    prefix: prefix != null ? new HarmonyMethod(typeof(StrataSurveillanceShiftSoftCompat), prefix) : null,
                    postfix: postfix != null ? new HarmonyMethod(typeof(StrataSurveillanceShiftSoftCompat), postfix) : null);
                return 1;
            }
            catch (Exception e)
            {
                Log.Warning("[Strata] Surveillance Shift soft-compat: could not patch " + target.Name + ": " + e.Message);
                return 0;
            }
        }

        private static void Fault(string where, Exception e)
        {
            if (!warned)
            {
                warned = true;
                Log.Warning("[Strata] Surveillance Shift soft-compat failed in " + where + " (shown once): " + e);
            }
        }

        // ---- joined nets ----------------------------------------------------

        // The video net plus every net joined to it through linked shaft
        // junctions, on any level. Do not change the returned list.
        internal static List<object> JoinedNets(object net)
        {
            int now = Find.TickManager?.TicksGame ?? 0;
            if (groupCacheTick < 0 || now < groupCacheTick || now - groupCacheTick >= GroupCacheTicks)
            {
                groupByNet.Clear();
                groupCacheTick = now;
            }
            if (groupByNet.TryGetValue(net, out List<object> cached))
            {
                return cached;
            }

            var group = new List<object> { net };
            ShaftFluidBackend backend = ShaftFluidRegistry.Get(channel);
            if (backend != null && backend.IsActive)
            {
                floodQueue.Clear();
                floodQueue.Enqueue(net);
                while (floodQueue.Count > 0)
                {
                    object current = floodQueue.Dequeue();
                    if (pipeNetConnectors.GetValue(current) is not IList connectors)
                    {
                        continue;
                    }
                    for (int i = 0; i < connectors.Count; i++)
                    {
                        Thing junction = (connectors[i] as ThingComp)?.parent;
                        CompShaftFluidJunctionLink link = junction?.TryGetComp<CompShaftFluidJunctionLink>();
                        if (link == null || !TieOpen(junction))
                        {
                            continue;
                        }
                        TryJoin(backend, link.LinkedBelow, group);
                        TryJoin(backend, link.LinkedAbove, group);
                    }
                }
            }

            for (int i = 0; i < group.Count; i++)
            {
                groupByNet[group[i]] = group;
            }
            return group;
        }

        private static void TryJoin(ShaftFluidBackend backend, Thing partner, List<object> group)
        {
            if (partner == null || !partner.Spawned || !TieOpen(partner))
            {
                return;
            }
            object other = backend.GetNetFromJunction(partner);
            if (other != null && !ContainsRef(group, other))
            {
                group.Add(other);
                floodQueue.Enqueue(other);
            }
        }

        private static bool TieOpen(Thing junction)
        {
            CompShaftFluidTie tie = CompShaftFluidTie.FindOn(junction, channel);
            return tie != null && tie.LinkEnabled;
        }

        private static bool ContainsRef(List<object> list, object item)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (ReferenceEquals(list[i], item))
                {
                    return true;
                }
            }
            return false;
        }

        private static IList ConnectorsOf(object net)
        {
            return net != null ? pipeNetConnectors.GetValue(net) as IList : null;
        }

        private static bool IsTrue(MethodInfo getter, object instance)
        {
            return getter.Invoke(instance, null) is true;
        }

        // ---- patches --------------------------------------------------------

        // Station / router "has cameras": also count active cameras on joined nets.
        public static void PipeNetHasCameras_Postfix(object __0, ref bool __result)
        {
            if (__result || __0 == null)
            {
                return;
            }
            try
            {
                List<object> group = JoinedNets(__0);
                for (int g = 0; g < group.Count; g++)
                {
                    if (ReferenceEquals(group[g], __0))
                    {
                        continue;
                    }
                    IList connectors = ConnectorsOf(group[g]);
                    if (connectors == null)
                    {
                        continue;
                    }
                    for (int i = 0; i < connectors.Count; i++)
                    {
                        Thing cam = (connectors[i] as ThingComp)?.parent;
                        if (cam != null && cameraType.IsInstanceOfType(cam) && IsTrue(cameraIsActive, cam))
                        {
                            __result = true;
                            return;
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Fault("PipeNetHasCameras", e);
            }
        }

        // Camera "monitored": also by a station or router on a joined net.
        public static void IsMonitored_Postfix(Building __instance, ref bool __result)
        {
            if (__result || __instance == null || !__instance.Spawned)
            {
                return;
            }
            try
            {
                if (!IsTrue(cameraIsActive, __instance))
                {
                    return;
                }
                object comp = cameraCompResource.GetValue(__instance);
                object net = comp != null ? compResourcePipeNet.GetValue(comp, null) : null;
                if (net == null)
                {
                    return;
                }
                List<object> group = JoinedNets(net);
                for (int g = 0; g < group.Count; g++)
                {
                    if (ReferenceEquals(group[g], net))
                    {
                        continue;
                    }
                    IList connectors = ConnectorsOf(group[g]);
                    if (connectors == null)
                    {
                        continue;
                    }
                    for (int i = 0; i < connectors.Count; i++)
                    {
                        Thing t = (connectors[i] as ThingComp)?.parent;
                        if (t == null)
                        {
                            continue;
                        }
                        if ((stationType.IsInstanceOfType(t) && IsTrue(stationIsBeingMonitored, t))
                            || (routerType.IsInstanceOfType(t) && IsTrue(routerIsBeingMonitored, t)))
                        {
                            __result = true;
                            return;
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Fault("IsMonitored", e);
            }
        }

        // Router "monitored": SS wants the tablet user on the router's own map.
        // Accept any level the router's level connects to.
        public static void RouterIsBeingMonitored_Postfix(Building __instance, ref bool __result)
        {
            if (__result || __instance == null || !__instance.Spawned)
            {
                return;
            }
            try
            {
                if (!IsTrue(routerIsActive, __instance)
                    || routerLinkedDevice.GetValue(__instance) is not Thing device
                    || device.ParentHolder is not Pawn_InventoryTracker inv)
                {
                    return;
                }
                Pawn pawn = inv.pawn;
                monitorRemoteDeviceJob ??= DefDatabase<JobDef>.GetNamedSilentFail("SS_MonitorRemoteDevice");
                if (pawn == null || !pawn.Spawned || pawn.Map == __instance.Map
                    || monitorRemoteDeviceJob == null || pawn.CurJobDef != monitorRemoteDeviceJob)
                {
                    return;
                }
                List<LevelGraph.LevelLink> links = LevelGraph.ReachableLevels(__instance.Map);
                for (int i = 0; i < links.Count; i++)
                {
                    if (links[i].map == pawn.Map)
                    {
                        __result = true;
                        return;
                    }
                }
            }
            catch (Exception e)
            {
                Fault("router IsBeingMonitored", e);
            }
        }

        // Camera list: add player cameras from every joined net, on any level.
        public static void DialogCtor_Postfix(object __instance, object __1)
        {
            if (__1 == null)
            {
                return;
            }
            try
            {
                if (dialogCameras.GetValue(__instance) is not IList cameras)
                {
                    return;
                }
                List<object> group = JoinedNets(__1);
                for (int g = 0; g < group.Count; g++)
                {
                    IList connectors = ConnectorsOf(group[g]);
                    if (connectors == null)
                    {
                        continue;
                    }
                    for (int i = 0; i < connectors.Count; i++)
                    {
                        Thing cam = (connectors[i] as ThingComp)?.parent;
                        if (cam != null && cam.Spawned && cam.Faction == Faction.OfPlayer
                            && cameraType.IsInstanceOfType(cam) && !cameras.Contains(cam))
                        {
                            cameras.Add(cam);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Fault("camera list", e);
            }
        }

        // Opening a feed on another level: switch the view to that level.
        public static void AccessFeed_Postfix(object __0)
        {
            try
            {
                if (__0 is Thing cam && cam.Spawned && cam.Map != Find.CurrentMap)
                {
                    Current.Game.CurrentMap = cam.Map;
                    Find.CameraDriver.JumpToCurrentMapLoc(cam.Position);
                }
            }
            catch (Exception e)
            {
                Fault("AccessFeed", e);
            }
        }

        public static void DrawFeedReturnButton_Prefix(out Map __state)
        {
            __state = stateActiveFeedCamera.GetValue(null) != null ? stateActiveFeedMap.GetValue(null) as Map : null;
        }

        // "Stop viewing" reopens the camera list on the station's level: go back there.
        public static void DrawFeedReturnButton_Postfix(Map __state)
        {
            if (__state == null || stateActiveFeedCamera.GetValue(null) != null)
            {
                return;
            }
            try
            {
                if (__state != Find.CurrentMap && Find.Maps.Contains(__state) && Find.WindowStack.IsOpen(dialogType))
                {
                    Current.Game.CurrentMap = __state;
                }
            }
            catch (Exception e)
            {
                Fault("stop viewing", e);
            }
        }

        private sealed class RefEq : IEqualityComparer<object>
        {
            public static readonly RefEq Instance = new RefEq();

            public new bool Equals(object x, object y) => ReferenceEquals(x, y);

            public int GetHashCode(object obj) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(obj);
        }
    }
}
