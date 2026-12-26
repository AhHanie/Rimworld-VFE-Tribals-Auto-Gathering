using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace VFE_Tribals_Auto_Gathering
{
    [HarmonyPatch(typeof(Thing), nameof(Thing.GetGizmos))]
    [StaticConstructorOnStartup]
    internal static class Thing_GetGizmos_Patch
    {
        private static readonly Texture2D StatusGizmoIcon = ContentFinder<Texture2D>.Get("AutoGathering/UI/Icons/AutoGathering");

        public static void Postfix(Thing __instance, ref IEnumerable<Gizmo> __result)
        {
            if (!ModSettings.ShowAutoGatheringStatusGizmo || !__instance.Spawned || __instance.Destroyed
                || !ReferenceEquals((Find.UIRoot as UIRoot_Play)?.mapUI?.selector?.SingleSelectedObject, __instance))
            {
                return;
            }

            AutoTribalGatheringGameComponent component = AutoTribalGatheringGameComponent.Instance;
            if (component != null)
            {
                __result = AppendStatusGizmo(__result, component, new TargetInfo(__instance));
            }
        }

        private static IEnumerable<Gizmo> AppendStatusGizmo(IEnumerable<Gizmo> gizmos, AutoTribalGatheringGameComponent component, TargetInfo target)
        {
            foreach (Gizmo gizmo in gizmos)
            {
                yield return gizmo;
            }

            if (!CanShowStatusGizmo(target))
            {
                yield break;
            }

            string description = component.IsScheduledAt(target)
                ? "VFETribalsAutoGathering.TooltipEnabled".Translate(component.DescribeSchedule()).Resolve()
                : "VFETribalsAutoGathering.StatusGizmoOff".Translate().Resolve();
            yield return new Command_Toggle
            {
                defaultLabel = "VFETribalsAutoGathering.StatusGizmoLabel".Translate(),
                defaultDesc = description + "\n\n" + "VFETribalsAutoGathering.StatusGizmoScheduleHint".Translate().Resolve(),
                icon = StatusGizmoIcon,
                Disabled = true,
                hideIconIfDisabled = false,
                groupable = false,
                shrinkable = false,
                isActive = () => component.IsScheduledAt(target),
                toggleAction = () => { }
            };
        }

        private static bool CanShowStatusGizmo(TargetInfo target)
        {
            Faction playerFaction = Faction.OfPlayer;
            if (playerFaction?.ideos == null)
            {
                return false;
            }

            // The running ritual can hide its own command at this target.
            Precept_Ritual activeRitual = Find.IdeoManager?.GetActiveRitualOn(target)?.Ritual;
            foreach (Ideo ideo in playerFaction.ideos.AllIdeos)
            {
                foreach (Precept precept in ideo.PreceptsListForReading)
                {
                    if (precept is Precept_Ritual ritual
                        && AutoTribalGatheringGameComponent.IsTribalGathering(ritual)
                        && RitualPatternDef.CanUseWithTechLevel(playerFaction.def.techLevel, ritual.minTechLevel, ritual.maxTechLevel)
                        && (ritual.ShouldShowGizmo(target) || ritual == activeRitual))
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }
}
