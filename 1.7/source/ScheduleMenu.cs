using System.Collections.Generic;
using RimWorld;
using Verse;

namespace VFE_Tribals_Auto_Gathering
{
    public static class ScheduleMenu
    {
        public static void Open(Precept_Ritual ritual, TargetInfo target)
        {
            AutoTribalGatheringGameComponent component = AutoTribalGatheringGameComponent.Instance;
            if (component == null)
            {
                return;
            }

            component.TryGetSchedule(ritual, target, out ScheduleMode currentMode, out int currentTickA, out int currentTickB);
            int cooldownTicks = component.GetEffectiveCooldownTicks(ritual);
            int currentHour = target.Map != null ? GenLocalDate.HourInteger(target.Map) : 12;

            List<FloatMenuOption> options = new List<FloatMenuOption>();

            options.Add(new FloatMenuOption(
                Label("VFETribalsAutoGathering.MenuOff".Translate(), currentMode == ScheduleMode.Off),
                () => component.Disable()));

            options.Add(new FloatMenuOption(
                Label("VFETribalsAutoGathering.MenuDaily".Translate(), currentMode == ScheduleMode.DailyAtHour),
                () => Find.WindowStack.Add(new Dialog_ScheduleHours(
                    ritual,
                    target,
                    twiceDaily: false,
                    currentMode == ScheduleMode.DailyAtHour ? ScheduleValidator.TickToHour(currentTickA) : currentHour,
                    -1))));

            if (ScheduleValidator.TwiceDailyPossible(cooldownTicks))
            {
                options.Add(new FloatMenuOption(
                    Label("VFETribalsAutoGathering.MenuTwiceDaily".Translate(), currentMode == ScheduleMode.TwiceDaily),
                    () => Find.WindowStack.Add(new Dialog_ScheduleHours(
                        ritual,
                        target,
                        twiceDaily: true,
                        currentMode == ScheduleMode.TwiceDaily ? ScheduleValidator.TickToHour(currentTickA) : currentHour,
                        currentMode == ScheduleMode.TwiceDaily ? ScheduleValidator.TickToHour(currentTickB) : -1))));
            }
            else
            {
                // A null action makes the option greyed out; the tooltip explains why.
                FloatMenuOption disabled = new FloatMenuOption("VFETribalsAutoGathering.MenuTwiceDaily".Translate() + " (" + "VFETribalsAutoGathering.MenuUnavailable".Translate() + ")", null);
                disabled.tooltip = new TipSignal("VFETribalsAutoGathering.MenuTwiceDailyImpossible".Translate(cooldownTicks.ToStringTicksToPeriod()));
                options.Add(disabled);
            }

            options.Add(new FloatMenuOption(
                Label("VFETribalsAutoGathering.MenuOffCooldown".Translate(), currentMode == ScheduleMode.OffCooldown),
                () => component.SetSchedule(ritual, target, ScheduleMode.OffCooldown, -1, -1)));

            Find.WindowStack.Add(new FloatMenu(options));
        }

        private static string Label(string text, bool isCurrent)
        {
            return isCurrent ? text + " (" + "VFETribalsAutoGathering.MenuCurrent".Translate() + ")" : text;
        }
    }
}
