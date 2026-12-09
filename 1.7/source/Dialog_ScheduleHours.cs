using System;
using RimWorld;
using UnityEngine;
using Verse;

namespace VFE_Tribals_Auto_Gathering
{
    public class Dialog_ScheduleHours : Window
    {
        private const float CellSpacing = 4f;
        private const float RowHeight = 28f;
        private const float HoursPerRow = 12f;

        private readonly Precept_Ritual ritual;
        private readonly TargetInfo target;
        private readonly bool twiceDaily;
        private readonly int cooldownTicks;

        private int hourA;
        private int hourB;

        public Dialog_ScheduleHours(Precept_Ritual ritual, TargetInfo target, bool twiceDaily, int initialHourA, int initialHourB)
        {
            this.ritual = ritual;
            this.target = target;
            this.twiceDaily = twiceDaily;
            cooldownTicks = AutoTribalGatheringGameComponent.Instance?.GetEffectiveCooldownTicks(ritual) ?? AutoTribalGatheringGameComponent.DefCooldownTicks(ritual);

            hourA = Mathf.Clamp(initialHourA, 0, ScheduleValidator.HoursPerDay - 1);
            hourB = initialHourB;
            bool hourBInRange = hourB >= 0 && hourB < ScheduleValidator.HoursPerDay;
            if (twiceDaily && (!hourBInRange || !ScheduleValidator.AreSlotsCompatible(hourA, hourB, cooldownTicks)))
            {
                hourB = ScheduleValidator.SuggestSecondHour(hourA, cooldownTicks);
            }

            forcePause = true;
            doCloseX = true;
            absorbInputAroundWindow = true;
            closeOnClickedOutside = true;
        }

        public override Vector2 InitialSize => new Vector2(560f, twiceDaily ? 400f : 280f);

        public override void DoWindowContents(Rect inRect)
        {
            float y = 0f;

            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, y, inRect.width, 34f), (twiceDaily ? "VFETribalsAutoGathering.DialogTitleTwiceDaily" : "VFETribalsAutoGathering.DialogTitleDaily").Translate());
            y += 36f;

            Text.Font = GameFont.Small;
            Widgets.Label(new Rect(0f, y, inRect.width, 24f), "VFETribalsAutoGathering.DialogCooldownInfo".Translate(cooldownTicks.ToStringTicksToPeriod()));
            y += 28f;

            if (twiceDaily)
            {
                int previousHourA = hourA;
                y = DrawHourGrid(inRect, y, "VFETribalsAutoGathering.DialogFirstGathering".Translate(), ref hourA, null);
                if (hourA != previousHourA && !ScheduleValidator.AreSlotsCompatible(hourA, hourB, cooldownTicks))
                {
                    hourB = ScheduleValidator.SuggestSecondHour(hourA, cooldownTicks);
                }

                y = DrawHourGrid(inRect, y, "VFETribalsAutoGathering.DialogSecondGathering".Translate(), ref hourB, candidate => ScheduleValidator.AreSlotsCompatible(hourA, candidate, cooldownTicks));
                y += 4f;
                Widgets.Label(new Rect(0f, y, inRect.width, 44f), "VFETribalsAutoGathering.DialogTwiceDailyHint".Translate().Colorize(Color.gray));
            }
            else
            {
                y = DrawHourGrid(inRect, y, "VFETribalsAutoGathering.DialogGatheringHour".Translate(), ref hourA, null);
                if (cooldownTicks > GenDate.TicksPerDay)
                {
                    y += 4f;
                    Widgets.Label(new Rect(0f, y, inRect.width, 44f), "VFETribalsAutoGathering.DialogCooldownLongerThanDay".Translate().Colorize(ColorLibrary.RedReadable));
                }
            }

            DrawButtons(inRect);
        }

        private float DrawHourGrid(Rect inRect, float y, string label, ref int selectedHour, Func<int, bool> isHourAllowed)
        {
            Widgets.Label(new Rect(0f, y, inRect.width, 24f), label);
            y += 26f;

            float cellWidth = (inRect.width - CellSpacing * (HoursPerRow - 1f)) / HoursPerRow;
            for (int hour = 0; hour < ScheduleValidator.HoursPerDay; hour++)
            {
                int row = hour / (int)HoursPerRow;
                int column = hour % (int)HoursPerRow;
                Rect cell = new Rect(column * (cellWidth + CellSpacing), y + row * (RowHeight + CellSpacing), cellWidth, RowHeight);

                bool allowed = isHourAllowed == null || isHourAllowed(hour);
                if (Widgets.ButtonText(cell, hour.ToString("00"), drawBackground: true, doMouseoverSound: allowed, active: allowed) && allowed)
                {
                    selectedHour = hour;
                }

                if (hour == selectedHour)
                {
                    Widgets.DrawHighlightSelected(cell);
                }
                else if (!allowed)
                {
                    Widgets.DrawBoxSolid(cell, new Color(0f, 0f, 0f, 0.45f));
                }
            }

            return y + 2f * (RowHeight + CellSpacing) + 8f;
        }

        private void DrawButtons(Rect inRect)
        {
            const float buttonHeight = 34f;
            float buttonWidth = (inRect.width - CellSpacing) / 2f;
            Rect cancelRect = new Rect(0f, inRect.height - buttonHeight, buttonWidth, buttonHeight);
            Rect acceptRect = new Rect(buttonWidth + CellSpacing, inRect.height - buttonHeight, buttonWidth, buttonHeight);

            if (Widgets.ButtonText(cancelRect, "Cancel".Translate()))
            {
                Close();
            }

            bool valid = !twiceDaily || ScheduleValidator.AreSlotsCompatible(hourA, hourB, cooldownTicks);
            if (Widgets.ButtonText(acceptRect, "Accept".Translate(), drawBackground: true, doMouseoverSound: valid, active: valid) && valid)
            {
                Accept();
            }
        }

        private void Accept()
        {
            AutoTribalGatheringGameComponent component = AutoTribalGatheringGameComponent.Instance;
            if (component != null)
            {
                ScheduleMode mode = twiceDaily ? ScheduleMode.TwiceDaily : ScheduleMode.DailyAtHour;
                component.SetSchedule(ritual, target, mode, ScheduleValidator.HourToTick(hourA), twiceDaily ? ScheduleValidator.HourToTick(hourB) : -1);
            }

            Close();
        }
    }
}
