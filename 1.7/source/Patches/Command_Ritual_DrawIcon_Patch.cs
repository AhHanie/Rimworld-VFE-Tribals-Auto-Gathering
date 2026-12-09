using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace VFE_Tribals_Auto_Gathering
{
    [HarmonyPatch(typeof(Command_Ritual), nameof(Command_Ritual.DrawIcon))]
    [StaticConstructorOnStartup]
    public static class Command_Ritual_DrawIcon_Patch
    {
        private static readonly IntVec2 BadgeSize = new IntVec2(20, 20);

        private static readonly Texture2D AutoGatheringBadgeTex = ContentFinder<Texture2D>.Get("AutoGathering/UI/Icons/AutoGathering");

        public static void Postfix(Rect rect, Precept_Ritual ___ritual, TargetInfo ___targetInfo)
        {
            if (!AutoTribalGatheringGameComponent.IsTribalGathering(___ritual))
            {
                return;
            }

            AutoTribalGatheringGameComponent component = AutoTribalGatheringGameComponent.Instance;
            if (component == null || !component.TryGetSchedule(___ritual, ___targetInfo, out ScheduleMode mode, out int dayTickA, out int dayTickB))
            {
                return;
            }

            Rect badgeRect = new Rect(rect.xMax - (float)BadgeSize.x * 0.75f, rect.yMin - (float)BadgeSize.z * 0.25f, BadgeSize.x, BadgeSize.z);
            GUI.DrawTexture(badgeRect, AutoGatheringBadgeTex);

            string label = BadgeLabel(mode, dayTickA, dayTickB);
            if (label.NullOrEmpty())
            {
                return;
            }

            GameFont previousFont = Text.Font;
            TextAnchor previousAnchor = Text.Anchor;
            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.LowerCenter;
            Widgets.Label(rect, label);
            Text.Anchor = previousAnchor;
            Text.Font = previousFont;
        }

        private static string BadgeLabel(ScheduleMode mode, int dayTickA, int dayTickB)
        {
            switch (mode)
            {
                case ScheduleMode.DailyAtHour:
                    return ScheduleValidator.TickToHour(dayTickA).ToString("00");
                case ScheduleMode.TwiceDaily:
                    return ScheduleValidator.TickToHour(dayTickA).ToString("00") + "/" + ScheduleValidator.TickToHour(dayTickB).ToString("00");
                case ScheduleMode.OffCooldown:
                    return "VFETribalsAutoGathering.BadgeOffCooldown".Translate().Resolve();
                default:
                    return null;
            }
        }
    }
}
