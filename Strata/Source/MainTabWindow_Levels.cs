using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace Strata
{
    // Bottom-bar "Levels" tab: one row per level of the colony with colonist,
    // hostile, and temperature readouts, and a one-click camera jump. The
    // button stays hidden until at least one upper or underground level exists.
    public class MainButtonWorker_Levels : MainButtonWorker_ToggleTab
    {
        public override bool Visible
        {
            get
            {
                if (!base.Visible)
                {
                    return false;
                }
                List<Map> maps = Find.Maps;
                for (int i = 0; i < maps.Count; i++)
                {
                    if (StrataMapUtility.IsUnderground(maps[i]) || StrataMapUtility.IsUpperLevel(maps[i]))
                    {
                        return true;
                    }
                }
                return false;
            }
        }
    }

    public class MainTabWindow_Levels : MainTabWindow
    {
        private struct Row
        {
            public Map map;
            public int altitude; // +N upper, 0 surface, -N underground
            public bool stackHeader; // first row of a colony's level stack
        }

        private const float RowHeight = 30f;
        private const float HeaderHeight = 26f;
        private const float ViewButtonWidth = 64f;
        private const float RenameButtonWidth = 72f;
        private const float RoleButtonWidth = 72f;
        private const float StampButtonWidth = 64f;
        private const float StackPanelWidth = 148f;
        private const float StackSliceHeight = 36f;
        private const float StackPanelGap = 10f;
        private const int MinVisibleRows = 3;

        private readonly List<Row> rows = new List<Row>();
        private int lastRowsBuildTick = -9999;
        private int lastRowsMapCount = -1;

        // Player-chosen size survives closing the tab (but not the session).
        private static Vector2 savedSize = Vector2.zero;
        private Vector2 openedSize;
        private Vector2 scroll;
        private Vector2 stackScroll;

        public MainTabWindow_Levels()
        {
            resizeable = true;
        }

        public override Vector2 RequestedTabSize
        {
            get
            {
                int shown = Mathf.Max(rows.Count, MinVisibleRows);
                float stackH = shown * StackSliceHeight + HeaderHeight + 16f;
                float listH = HeaderHeight + shown * RowHeight + 8f;
                float minH = MinVisibleRows * StackSliceHeight + HeaderHeight + 16f + Margin * 2f;
                Vector2 computed = new Vector2(
                    784f + StackPanelWidth + StackPanelGap,
                    Mathf.Min(Mathf.Max(stackH, listH) + Margin * 2f, UI.screenHeight * 0.6f));
                return savedSize == Vector2.zero
                    ? computed
                    : new Vector2(Mathf.Max(savedSize.x, 560f), Mathf.Max(savedSize.y, minH));
            }
        }

        public override void PreOpen()
        {
            // base.PreOpen sizes the window from RequestedTabSize, which needs the rows.
            BuildRows();
            base.PreOpen();
            openedSize = new Vector2(windowRect.width, windowRect.height);
        }

        private void EnsureRowsFresh()
        {
            int tick = Find.TickManager.TicksGame;
            int mapCount = Find.Maps.Count;
            if (tick - lastRowsBuildTick < 60 && mapCount == lastRowsMapCount)
            {
                return;
            }
            lastRowsBuildTick = tick;
            lastRowsMapCount = mapCount;
            BuildRows();
        }

        private void BuildRows()
        {
            rows.Clear();
            var claimed = new HashSet<Map>();
            var stackedSurfaces = new HashSet<Map>();

            foreach (Map surface in Find.Maps)
            {
                bool gravshipHost = StrataGravshipUtility.OdysseyActive
                    && StrataGravshipUtility.IsGravshipHostMap(surface);
                bool colonySurface = StrataMapUtility.IsSurfacePlayerHome(surface);
                if (!LevelGraph.AnyLinkFrom(surface) || (!gravshipHost && !colonySurface))
                {
                    continue;
                }
                if (!stackedSurfaces.Add(surface))
                {
                    continue;
                }
                AppendStack(surface, claimed, includeGravshipLevels: gravshipHost, includeColonyLevels: colonySurface);
            }
        }

        private void AppendStack(
            Map surface,
            HashSet<Map> claimed,
            bool includeGravshipLevels,
            bool includeColonyLevels)
        {
            int headerAt = rows.Count;
            rows.Add(new Row { map = surface, altitude = 0, stackHeader = true });
            foreach (LevelGraph.LevelLink link in LevelGraph.ReachableLevels(surface))
            {
                Map level = link.map;
                if (!StrataMapUtility.IsUnderground(level) && !StrataMapUtility.IsUpperLevel(level))
                {
                    continue;
                }
                Map gravshipRoot = StrataGravshipUtility.FindGravshipStackRoot(level);
                if (gravshipRoot != null)
                {
                    if (!includeGravshipLevels || gravshipRoot != surface)
                    {
                        continue;
                    }
                }
                else if (!includeColonyLevels)
                {
                    continue;
                }
                if (!claimed.Add(level))
                {
                    continue;
                }
                rows.Add(new Row { map = level, altitude = StrataDepth.Altitude(level) });
            }

            int count = rows.Count - headerAt;
            if (count > 1)
            {
                rows.Sort(headerAt, count, Comparer<Row>.Create((a, b) => b.altitude.CompareTo(a.altitude)));
                for (int i = headerAt; i < rows.Count; i++)
                {
                    Row r = rows[i];
                    r.stackHeader = i == headerAt;
                    rows[i] = r;
                }
            }
            else
            {
                rows.RemoveAt(headerAt);
            }
        }

        public override void DoWindowContents(Rect inRect)
        {
            // Keep the tab glued to the bottom bar while the resize handle
            // drags, and remember the size the player settles on.
            Vector2 size = new Vector2(windowRect.width, windowRect.height);
            if (size != openedSize)
            {
                savedSize = size;
                windowRect.y = UI.screenHeight - 35f - windowRect.height;
            }

            // Levels can open or collapse while the tab sits open.
            EnsureRowsFresh();

            Text.Font = GameFont.Small;
            float panelW = Mathf.Min(StackPanelWidth, inRect.width * 0.28f);
            Rect stackRect = new Rect(inRect.x, inRect.y, panelW, inRect.height);
            Rect listRect = new Rect(
                stackRect.xMax + StackPanelGap,
                inRect.y,
                inRect.width - panelW - StackPanelGap,
                inRect.height);

            DrawStackPanel(stackRect);
            DrawLevelList(listRect);
        }

        private void DrawStackPanel(Rect rect)
        {
            Widgets.DrawMenuSection(rect);
            Rect inner = rect.ContractedBy(4f);
            Text.Font = GameFont.Tiny;
            GUI.color = Color.gray;
            Widgets.Label(new Rect(inner.x, inner.y, inner.width, 18f), "Strata_StackPanel_Title".Translate());
            GUI.color = Color.white;
            Text.Font = GameFont.Small;

            if (rows.Count == 0)
            {
                Widgets.Label(new Rect(inner.x, inner.y + 22f, inner.width, 40f), "Strata_StackPanel_Empty".Translate());
                return;
            }

            Rect scrollOut = new Rect(inner.x, inner.y + 20f, inner.width, inner.height - 20f);
            Rect scrollView = new Rect(0f, 0f, inner.width - 16f, rows.Count * StackSliceHeight + 4f);
            Widgets.BeginScrollView(scrollOut, ref stackScroll, scrollView);
            float y = 2f;
            for (int i = 0; i < rows.Count; i++)
            {
                Row row = rows[i];
                Rect slice = new Rect(2f, y, scrollView.width - 4f, StackSliceHeight - 4f);
                Color fill = SliceColor(row);
                if (row.map == Find.CurrentMap)
                {
                    fill = Color.Lerp(fill, new Color(0.95f, 0.85f, 0.35f), 0.45f);
                }
                Widgets.DrawBoxSolid(slice, fill);
                Widgets.DrawBox(slice);

                int colonists = row.map.mapPawns.FreeColonistsSpawnedCount;
                int hostiles = HostileCount(row.map);
                Text.Anchor = TextAnchor.MiddleLeft;
                GUI.color = Color.white;
                Widgets.Label(
                    new Rect(slice.x + 6f, slice.y, slice.width * 0.55f, slice.height),
                    ShortAltitudeLabel(row));
                Text.Anchor = TextAnchor.MiddleRight;
                GUI.color = hostiles > 0 ? ColorLibrary.RedReadable : Color.white;
                Widgets.Label(
                    new Rect(slice.x + slice.width * 0.45f, slice.y, slice.width * 0.5f - 4f, slice.height),
                    "Strata_StackPanel_Counts".Translate(colonists, hostiles));
                Text.Anchor = TextAnchor.UpperLeft;
                GUI.color = Color.white;

                if (Mouse.IsOver(slice))
                {
                    Widgets.DrawHighlight(slice);
                    TooltipHandler.TipRegion(slice, LevelLabel(row) + "\n" + "Strata_StackPanel_ClickTip".Translate());
                }
                if (Widgets.ButtonInvisible(slice))
                {
                    JumpTo(row.map);
                }
                y += StackSliceHeight;
            }
            Widgets.EndScrollView();
        }

        private static Color SliceColor(Row row)
        {
            if (row.altitude > 0)
            {
                return new Color(0.35f, 0.48f, 0.62f, 0.85f);
            }
            if (row.altitude < 0)
            {
                float t = Mathf.Clamp01((-row.altitude - 1) / 4f);
                return Color.Lerp(new Color(0.42f, 0.34f, 0.26f, 0.9f), new Color(0.28f, 0.18f, 0.14f, 0.95f), t);
            }
            return new Color(0.32f, 0.52f, 0.34f, 0.85f);
        }

        private static string ShortAltitudeLabel(Row row)
        {
            string custom = StrataLevelLabels.Get?.GetLabel(row.map);
            if (!custom.NullOrEmpty())
            {
                return custom.Length <= 10 ? custom : custom.Substring(0, 9) + "…";
            }
            if (row.altitude > 0)
            {
                return "A" + row.altitude;
            }
            if (row.altitude < 0)
            {
                return "B" + (-row.altitude);
            }
            return "Strata_StackPanel_SurfaceShort".Translate();
        }

        private void DrawLevelList(Rect inRect)
        {
            float contentWidth = inRect.width - 16f; // leave room for a scrollbar
            float colColonists = contentWidth * 0.42f;
            float colHostiles = contentWidth * 0.58f;
            float colTemp = contentWidth * 0.74f;

            Rect header = new Rect(inRect.x, inRect.y, contentWidth, HeaderHeight);
            GUI.color = Color.gray;
            Widgets.Label(new Rect(header.x + 4f, header.y, colColonists - 8f, HeaderHeight), "Level");
            Widgets.Label(new Rect(header.x + colColonists, header.y, colHostiles - colColonists, HeaderHeight), "Colonists");
            Widgets.Label(new Rect(header.x + colHostiles, header.y, colTemp - colHostiles, HeaderHeight), "Hostiles");
            Widgets.Label(new Rect(header.x + colTemp, header.y, contentWidth - colTemp - ViewButtonWidth - RenameButtonWidth - RoleButtonWidth, HeaderHeight), "Temp");
            GUI.color = Color.white;
            Widgets.DrawLineHorizontal(inRect.x, header.yMax - 2f, inRect.width);

            if (rows.Count == 0)
            {
                Widgets.Label(new Rect(inRect.x + 4f, header.yMax + 4f, inRect.width, RowHeight), "No linked levels.");
                return;
            }

            Rect scrollOut = new Rect(inRect.x, header.yMax + 2f, inRect.width, inRect.yMax - header.yMax - 2f);
            Rect scrollView = new Rect(0f, 0f, contentWidth, rows.Count * RowHeight);
            Widgets.BeginScrollView(scrollOut, ref scroll, scrollView);
            float y = 0f;
            foreach (Row row in rows)
            {
                Rect rowRect = new Rect(0f, y, contentWidth, RowHeight);
                if (row.map == Find.CurrentMap)
                {
                    Widgets.DrawHighlightSelected(rowRect);
                }
                else if (Mouse.IsOver(rowRect))
                {
                    Widgets.DrawHighlight(rowRect);
                }

                Text.Anchor = TextAnchor.MiddleLeft;
                Rect labelRect = new Rect(rowRect.x + 4f, rowRect.y, colColonists - 8f, RowHeight);
                DeepSurveyRecord survey = row.altitude < 0 || row.stackHeader ? DeepSurvey.For(row.map) : null;
                if (survey != null)
                {
                    Widgets.Label(labelRect, LevelLabel(row) + "  ▼ " + DeepSurvey.KindLabel(survey.kind));
                    TooltipHandler.TipRegion(labelRect, "Strata_DeepSurvey_LevelsTabTip".Translate(DeepSurvey.Describe(survey)));
                }
                else
                {
                    Widgets.Label(labelRect, LevelLabel(row));
                }
                if (StrataMod.Settings?.showLevelPerfInTab == true || Prefs.DevMode)
                {
                    LevelTickTier tier = StrataLevelPerfUtility.TickTier(row.map);
                    string perf = tier == LevelTickTier.Throttled
                        ? StrataLevelPerfUtility.TickTierLabel(tier)
                        : StrataLevelPerfUtility.PawnCount(row.map) + " pawns";
                    if (Prefs.DevMode && tier != LevelTickTier.Throttled)
                    {
                        perf += " | " + StrataLevelPerfUtility.TickTierLabel(tier);
                    }
                    Rect perfRect = new Rect(rowRect.x + colColonists * 0.55f, rowRect.y, colColonists * 0.45f, RowHeight);
                    Widgets.Label(perfRect, perf);
                    TooltipHandler.TipRegion(perfRect, "Strata_TickTier_Tip".Translate(StrataLevelPerfUtility.TickTierLabel(tier)));
                }
                Widgets.Label(new Rect(rowRect.x + colColonists, rowRect.y, colHostiles - colColonists, RowHeight),
                    row.map.mapPawns.FreeColonistsSpawnedCount.ToString());
                int hostiles = HostileCount(row.map);
                GUI.color = hostiles > 0 ? ColorLibrary.RedReadable : Color.white;
                Widgets.Label(new Rect(rowRect.x + colHostiles, rowRect.y, colTemp - colHostiles, RowHeight),
                    hostiles.ToString());
                GUI.color = Color.white;
                Widgets.Label(new Rect(rowRect.x + colTemp, rowRect.y, contentWidth - colTemp - ViewButtonWidth - RenameButtonWidth - RoleButtonWidth - StampButtonWidth, RowHeight),
                    row.map.mapTemperature.OutdoorTemp.ToStringTemperature("F0"));
                Text.Anchor = TextAnchor.UpperLeft;

                Rect stampRect = new Rect(rowRect.xMax - ViewButtonWidth - RenameButtonWidth - RoleButtonWidth - StampButtonWidth, rowRect.y + 3f, StampButtonWidth - 4f, RowHeight - 6f);
                if (Widgets.ButtonText(stampRect, "Strata_StampButton".Translate()))
                {
                    Find.WindowStack.Add(new Dialog_LevelStamp(row.map));
                }
                Rect roleRect = new Rect(rowRect.xMax - ViewButtonWidth - RenameButtonWidth - RoleButtonWidth, rowRect.y + 3f, RoleButtonWidth - 4f, RowHeight - 6f);
                LevelRole role = LevelRoleUtility.GetRole(row.map);
                if (Widgets.ButtonText(roleRect, LevelRoleUtility.Label(role)))
                {
                    LevelRoleUtility.SetRole(row.map, NextRole(role));
                }
                Rect renameRect = new Rect(rowRect.xMax - ViewButtonWidth - RenameButtonWidth, rowRect.y + 3f, RenameButtonWidth - 4f, RowHeight - 6f);
                if (Widgets.ButtonText(renameRect, "Rename"))
                {
                    Find.WindowStack.Add(new Dialog_RenameLevel(row.map, StrataLevelLabels.Get?.GetLabel(row.map) ?? LevelLabel(row)));
                }
                Rect viewRect = new Rect(rowRect.xMax - ViewButtonWidth, rowRect.y + 3f, ViewButtonWidth - 4f, RowHeight - 6f);
                if (row.map != Find.CurrentMap && Widgets.ButtonText(viewRect, "View"))
                {
                    JumpTo(row.map);
                }
                if (Widgets.ButtonInvisible(new Rect(rowRect.x, rowRect.y, rowRect.width - ViewButtonWidth - RenameButtonWidth - RoleButtonWidth - StampButtonWidth, RowHeight)))
                {
                    JumpTo(row.map);
                }
                y += RowHeight;
            }
            Widgets.EndScrollView();
        }

        private static LevelRole NextRole(LevelRole role)
        {
            bool found = false;
            foreach (LevelRole candidate in LevelRoleUtility.AllRolesInOrder())
            {
                if (found)
                {
                    return candidate;
                }
                if (candidate == role)
                {
                    found = true;
                }
            }
            return LevelRole.None;
        }

        private static string LevelLabel(Row row)
        {
            string custom = StrataLevelLabels.Get?.GetLabel(row.map);
            string name;
            if (!custom.NullOrEmpty())
            {
                name = custom;
            }
            else if (row.altitude == 0)
            {
                string parent = row.map.Parent?.LabelCap;
                name = parent.NullOrEmpty() ? "Strata_LevelSurface".Translate().ToString() : "Strata_LevelSurfaceNamed".Translate(parent).ToString();
            }
            else if (row.altitude > 0)
            {
                name = "Strata_LevelAbove".Translate(row.altitude);
            }
            else
            {
                name = "Strata_LevelBelow".Translate(row.altitude);
            }

            LevelRole role = LevelRoleUtility.GetRole(row.map);
            if (role == LevelRole.None)
            {
                return name;
            }
            return name + "  ·  " + LevelRoleUtility.Label(role);
        }

        private static int HostileCount(Map map)
        {
            int count = 0;
            IReadOnlyList<Pawn> pawns = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                if (pawns[i].HostileTo(Faction.OfPlayer) && !pawns[i].Downed)
                {
                    count++;
                }
            }
            return count;
        }

        private void JumpTo(Map map)
        {
            if (map == null)
            {
                return;
            }
            if (StrataGravshipTravelView.ShouldBlockView(map))
            {
                Messages.Message(
                    "Strata_GravshipTravelViewBlocked".Translate(),
                    MessageTypeDefOf.RejectInput,
                    historical: false);
                return;
            }
            IntVec3 cell = map.Center;
            foreach (Thing thing in map.listerThings.ThingsInGroup(ThingRequestGroup.MapPortal))
            {
                if (thing.def.defName == "Strata_StairsDown"
                    || thing.def.defName == "Strata_AncientColonyStairsDown"
                    || thing.def.defName == "Strata_ElevatorDown"
                    || thing.def.defName == "Strata_StairsUp"
                    || thing.def.defName == "Strata_ElevatorUp"
                    || thing.def.defName == "Strata_DigDownShaft"
                    || thing.def.defName == "Strata_RampDown"
                    || thing.def.defName == "Strata_RampUp"
                    || thing.def.defName == "Strata_GrandStairsDown"
                    || thing.def.defName == "Strata_GrandStairsUp"
                    || thing.def.defName == "Strata_GrandStairsBuildUp"
                    || thing.def.defName == "Strata_GrandBuildUpLanding"
                    || thing.def.defName == "Strata_StairsBuildUp"
                    || thing.def.defName == "Strata_BuildUpLanding"
                    || thing.def.defName == "Strata_ElevatorBuildUp"
                    || thing.def.defName == "Strata_ElevatorBuildUpLanding"
                    || thing.def.defName == "Strata_GravshipStairsDown"
                    || thing.def.defName == "Strata_GravshipStairsUp"
                    || thing.def.defName == "Strata_GravshipStairsBuildUp"
                    || thing.def.defName == "Strata_GravshipElevatorDown"
                    || thing.def.defName == "Strata_GravshipElevatorUp"
                    || thing.def.defName == "Strata_GravshipElevatorBuildUp"
                    || thing.def.defName == "Strata_GravshipElevatorBuildUpLanding"
                    || thing.def.defName == "Strata_GravshipBuildUpLanding")
                {
                    cell = thing.Position;
                    break;
                }
            }
            CameraJumper.TryJump(new GlobalTargetInfo(cell, map));
        }
    }
}
