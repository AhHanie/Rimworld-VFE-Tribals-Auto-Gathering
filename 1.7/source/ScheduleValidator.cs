using System.Collections.Generic;
using RimWorld;

namespace VFE_Tribals_Auto_Gathering
{
    // Pure helpers for the twice-daily slot rules. The gathering cooldown starts when a gathering
    // begins, so two slots are compatible when the gap between them (in both directions around the
    // clock) is at least the cooldown. A slot landing exactly on the cooldown end is allowed because
    // the game only blocks while abilityOnCooldownUntilTick > TicksGame.
    public static class ScheduleValidator
    {
        public const int HoursPerDay = 24;

        public static int HourToTick(int hour)
        {
            return hour * GenDate.TicksPerHour;
        }

        public static int TickToHour(int dayTick)
        {
            return dayTick / GenDate.TicksPerHour;
        }

        public static bool TwiceDailyPossible(int cooldownTicks)
        {
            return cooldownTicks * 2 <= GenDate.TicksPerDay;
        }

        public static bool AreSlotsCompatible(int hourA, int hourB, int cooldownTicks)
        {
            int forwardGap = ForwardGapTicks(hourA, hourB);
            if (forwardGap == 0)
            {
                return false;
            }

            int backwardGap = GenDate.TicksPerDay - forwardGap;
            return forwardGap >= cooldownTicks && backwardGap >= cooldownTicks;
        }

        public static IEnumerable<int> ValidHoursForSecondSlot(int hourA, int cooldownTicks)
        {
            for (int hour = 0; hour < HoursPerDay; hour++)
            {
                if (AreSlotsCompatible(hourA, hour, cooldownTicks))
                {
                    yield return hour;
                }
            }
        }

        // Prefers the hour opposite the first slot; otherwise the compatible hour closest to it.
        public static int SuggestSecondHour(int hourA, int cooldownTicks)
        {
            int preferred = (hourA + HoursPerDay / 2) % HoursPerDay;
            int best = -1;
            int bestDistance = int.MaxValue;
            foreach (int hour in ValidHoursForSecondSlot(hourA, cooldownTicks))
            {
                int distance = System.Math.Abs(hour - preferred);
                distance = System.Math.Min(distance, HoursPerDay - distance);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = hour;
                }
            }

            return best;
        }

        private static int ForwardGapTicks(int hourA, int hourB)
        {
            int gapHours = ((hourB - hourA) % HoursPerDay + HoursPerDay) % HoursPerDay;
            return HourToTick(gapHours);
        }
    }
}
