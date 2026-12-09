using HarmonyLib;
using RimWorld;

namespace VFE_Tribals_Auto_Gathering
{
    // Records the cooldown that was actually applied, so the schedule validation follows whatever
    // another mod changed the cooldown to, even when it does so in code rather than in the def.
    [HarmonyPatch(typeof(Precept_Ritual), nameof(Precept_Ritual.Notify_CooldownFromAbilityStarted))]
    public static class Precept_Ritual_NotifyCooldown_Patch
    {
        public static void Postfix(Precept_Ritual __instance)
        {
            AutoTribalGatheringGameComponent.Instance?.Notify_CooldownApplied(__instance);
        }
    }
}
