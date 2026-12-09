using HarmonyLib;
using RimWorld;
using Verse;

namespace VFE_Tribals_Auto_Gathering
{
    [HarmonyPatch(typeof(Command_Ritual), nameof(Command_Ritual.DescPostfix), MethodType.Getter)]
    public static class Command_Ritual_DescPostfix_Patch
    {
        public static void Postfix(ref string __result, Precept_Ritual ___ritual, TargetInfo ___targetInfo)
        {
            if (!AutoTribalGatheringGameComponent.IsTribalGathering(___ritual))
            {
                return;
            }

            AutoTribalGatheringGameComponent component = AutoTribalGatheringGameComponent.Instance;
            if (component == null || !component.IsScheduledFor(___ritual, ___targetInfo))
            {
                return;
            }

            string title = "VFETribalsAutoGathering.TooltipHeader".Translate().Resolve();
            string coloredTitle = title.Colorize(ColoredText.TipSectionTitleColor);
            string enabledLine = "VFETribalsAutoGathering.TooltipEnabled".Translate(component.DescribeSchedule()).Resolve();
            string text = string.Concat(__result, "\n\n", coloredTitle, "\n", enabledLine);

            long ticksUntilNext = component.NextExecutionAbsTick - GenTicks.TicksAbs;
            if (component.NextExecutionAbsTick >= 0L && ticksUntilNext > 0L)
            {
                text = string.Concat(text, "\n", "VFETribalsAutoGathering.TooltipNextAttempt".Translate(((int)ticksUntilNext).ToStringTicksToPeriod()).Resolve());
            }

            text = string.Concat(text, "\n\n", "VFETribalsAutoGathering.TooltipRightClickHint".Translate().Resolve());
            __result = text;
        }
    }
}
