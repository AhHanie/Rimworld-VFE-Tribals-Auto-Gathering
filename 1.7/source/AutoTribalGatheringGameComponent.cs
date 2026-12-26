using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI.Group;
using Verse.Sound;

namespace VFE_Tribals_Auto_Gathering
{
    public class AutoTribalGatheringGameComponent : GameComponent
    {
        // Off cooldown mode retries this often when the gathering could not start for another reason
        // (too few pawns, blocked target, ...).
        private const int OffCooldownRetryTicks = 250;

        private Precept_Ritual scheduledRitual;
        private TargetInfo scheduledTarget = TargetInfo.Invalid;
        private ScheduleMode scheduleMode = ScheduleMode.Off;
        private int scheduledLocalDayTick = -1;
        private int scheduledLocalDayTickB = -1;
        private long nextExecutionAbsTick = -1L;

        // Cooldown actually applied by the last tribal gathering (covers mods that change the cooldown in
        // code instead of in the def), together with the def value it was observed against. The observation
        // is discarded when the def value changes, since the def is then the more recent information.
        private int observedCooldownTicks = -1;
        private int observedAgainstDefCooldownTicks = -1;

        public AutoTribalGatheringGameComponent(Game game)
        {
        }

        public static bool IsTribalGathering(Precept_Ritual ritual)
        {
            return ritual != null && ritual.def != null && ritual.def.defName == "VFET_TribalGathering";
        }

        public static AutoTribalGatheringGameComponent Instance => Current.Game?.GetComponent<AutoTribalGatheringGameComponent>();

        public long NextExecutionAbsTick => nextExecutionAbsTick;

        public bool IsScheduledFor(Precept_Ritual ritual, TargetInfo target)
        {
            return scheduleMode != ScheduleMode.Off && scheduledRitual == ritual && scheduledTarget == target;
        }

        internal bool IsScheduledAt(TargetInfo target)
        {
            return scheduledRitual != null && IsScheduledFor(scheduledRitual, target);
        }

        public bool TryGetSchedule(Precept_Ritual ritual, TargetInfo target, out ScheduleMode mode, out int dayTickA, out int dayTickB)
        {
            if (IsScheduledFor(ritual, target))
            {
                mode = scheduleMode;
                dayTickA = scheduledLocalDayTick;
                dayTickB = scheduledLocalDayTickB;
                return true;
            }

            mode = ScheduleMode.Off;
            dayTickA = -1;
            dayTickB = -1;
            return false;
        }

        public static string HourText(int dayTick)
        {
            return ScheduleValidator.TickToHour(dayTick).ToString() + "LetterHour".Translate();
        }

        public string DescribeSchedule()
        {
            switch (scheduleMode)
            {
                case ScheduleMode.DailyAtHour:
                    return "VFETribalsAutoGathering.ModeDailyDescription".Translate(HourText(scheduledLocalDayTick)).Resolve();
                case ScheduleMode.TwiceDaily:
                    return "VFETribalsAutoGathering.ModeTwiceDailyDescription".Translate(HourText(scheduledLocalDayTick), HourText(scheduledLocalDayTickB)).Resolve();
                case ScheduleMode.OffCooldown:
                    return "VFETribalsAutoGathering.ModeOffCooldownDescription".Translate().Resolve();
                default:
                    return string.Empty;
            }
        }

        public void SetSchedule(Precept_Ritual ritual, TargetInfo target, ScheduleMode mode, int dayTickA, int dayTickB)
        {
            if (mode == ScheduleMode.Off)
            {
                Disable();
                return;
            }

            scheduledRitual = ritual;
            scheduledTarget = target;
            scheduleMode = mode;
            scheduledLocalDayTick = mode == ScheduleMode.OffCooldown ? -1 : dayTickA;
            scheduledLocalDayTickB = mode == ScheduleMode.TwiceDaily ? dayTickB : -1;
            ScheduleNextExecution(afterAttempt: false);

            Messages.Message(ScheduledMessage(), target, MessageTypeDefOf.NeutralEvent, historical: false);
            SoundDefOf.Tick_Tiny.PlayOneShotOnCamera();
        }

        public void Disable()
        {
            ClearSchedule();
            Messages.Message("VFETribalsAutoGathering.ScheduleDisabled".Translate(), MessageTypeDefOf.NeutralEvent, historical: false);
            SoundDefOf.Tick_Tiny.PlayOneShotOnCamera();
        }

        private string ScheduledMessage()
        {
            switch (scheduleMode)
            {
                case ScheduleMode.DailyAtHour:
                    return "VFETribalsAutoGathering.ScheduledDaily".Translate(HourText(scheduledLocalDayTick)).Resolve();
                case ScheduleMode.TwiceDaily:
                    return "VFETribalsAutoGathering.ScheduledTwiceDaily".Translate(HourText(scheduledLocalDayTick), HourText(scheduledLocalDayTickB)).Resolve();
                default:
                    return "VFETribalsAutoGathering.ScheduledOffCooldown".Translate().Resolve();
            }
        }

        // Cooldown the game will apply when a tribal gathering starts. Prefers what the last gathering
        // really applied (so cooldown changes made in code by other mods are honoured), and falls back to
        // the ability group def value, which is what vanilla and def-patching mods use.
        public int GetEffectiveCooldownTicks(Precept_Ritual ritual)
        {
            int defCooldown = DefCooldownTicks(ritual);
            if (observedCooldownTicks > 0 && observedAgainstDefCooldownTicks == defCooldown)
            {
                return observedCooldownTicks;
            }

            return defCooldown;
        }

        public static int DefCooldownTicks(Precept_Ritual ritual)
        {
            AbilityGroupDef group = ritual?.def?.useCooldownFromAbilityGroupDef;
            return group != null ? Math.Max(0, group.cooldownTicks) : 0;
        }

        // Called from a postfix on Precept_Ritual.Notify_CooldownFromAbilityStarted, so it also sees
        // manually started gatherings.
        public void Notify_CooldownApplied(Precept_Ritual ritual)
        {
            if (!IsTribalGathering(ritual))
            {
                return;
            }

            int applied = ritual.abilityOnCooldownUntilTick - Find.TickManager.TicksGame;
            if (applied > 0)
            {
                observedCooldownTicks = applied;
                observedAgainstDefCooldownTicks = DefCooldownTicks(ritual);
            }
        }

        public override void GameComponentTick()
        {
            if (scheduledRitual == null)
            {
                return;
            }

            if (!IsScheduledRitualTechLevelEligible())
            {
                ClearSchedule();
                Messages.Message("VFETribalsAutoGathering.ScheduleCancelledTechLevel".Translate(), MessageTypeDefOf.NeutralEvent, historical: false);
                return;
            }

            if (nextExecutionAbsTick < 0L || GenTicks.TicksAbs < nextExecutionAbsTick)
            {
                return;
            }

            if (!ScheduledTargetIsValid())
            {
                ClearSchedule();
                Messages.Message("VFETribalsAutoGathering.ScheduleCancelled".Translate(), MessageTypeDefOf.NeutralEvent, historical: false);
                return;
            }

            // Fixed-time modes skip a slot that cannot start (strict skip: no retry, no catch-up).
            TryExecuteScheduledGathering();
            ScheduleNextExecution(afterAttempt: true);
        }

        public override void LoadedGame()
        {
            // Saves from before schedule modes only stored a single daily slot.
            if (scheduleMode == ScheduleMode.Off && scheduledRitual != null && scheduledLocalDayTick >= 0)
            {
                scheduleMode = ScheduleMode.DailyAtHour;
            }

            // The saved gathering spot has been respawned on its map by this point.
            if (!HasValidSchedule())
            {
                ClearSchedule();
                return;
            }

            ScheduleNextExecution(afterAttempt: false);
        }

        public override void ExposeData()
        {
            Scribe_References.Look(ref scheduledRitual, "scheduledRitual");
            Scribe_TargetInfo.Look(ref scheduledTarget, "scheduledTarget");
            Scribe_Values.Look(ref scheduleMode, "scheduleMode", ScheduleMode.Off);
            Scribe_Values.Look(ref scheduledLocalDayTick, "scheduledLocalDayTick", -1);
            Scribe_Values.Look(ref scheduledLocalDayTickB, "scheduledLocalDayTickB", -1);
            Scribe_Values.Look(ref nextExecutionAbsTick, "nextExecutionAbsTick", -1L);
            Scribe_Values.Look(ref observedCooldownTicks, "observedCooldownTicks", -1);
            Scribe_Values.Look(ref observedAgainstDefCooldownTicks, "observedAgainstDefCooldownTicks", -1);
        }

        private bool HasValidSchedule()
        {
            if (scheduledRitual == null || !scheduledTarget.IsValid || scheduledTarget.Map == null)
            {
                return false;
            }

            switch (scheduleMode)
            {
                case ScheduleMode.DailyAtHour:
                    return scheduledLocalDayTick >= 0;
                case ScheduleMode.TwiceDaily:
                    return scheduledLocalDayTick >= 0 && scheduledLocalDayTickB >= 0;
                case ScheduleMode.OffCooldown:
                    return true;
                default:
                    return false;
            }
        }

        private bool IsScheduledRitualTechLevelEligible()
        {
            if (!IsTribalGathering(scheduledRitual))
            {
                return false;
            }

            Faction playerFaction = Faction.OfPlayer;
            if (playerFaction?.def == null)
            {
                return false;
            }

            return RitualPatternDef.CanUseWithTechLevel(playerFaction.def.techLevel, scheduledRitual.minTechLevel, scheduledRitual.maxTechLevel);
        }

        private bool ScheduledTargetIsValid()
        {
            if (!IsTribalGathering(scheduledRitual) || !scheduledTarget.IsValid || scheduledTarget.Map == null || !scheduledTarget.HasThing)
            {
                return false;
            }

            Thing targetThing = scheduledTarget.Thing;
            return targetThing != null && targetThing.Spawned && !targetThing.Destroyed && scheduledRitual.CanUseTarget(scheduledTarget, null).canUse;
        }

        private bool TryExecuteScheduledGathering()
        {
            if (scheduledRitual.abilityOnCooldownUntilTick > Find.TickManager.TicksGame)
            {
                return false;
            }

            if (scheduledRitual.behavior == null || scheduledRitual.behavior.def == null || scheduledRitual.behavior.def.roles == null || !scheduledRitual.behavior.CanStartRitualNow(scheduledTarget, scheduledRitual).NullOrEmpty())
            {
                return false;
            }

            Dialog_BeginRitual.PawnFilter filter = delegate(Pawn pawn, bool voluntary, bool allowOtherIdeos)
            {
                if (ModSettings.ExcludeSlaves && pawn.IsSlaveOfColony)
                {
                    return false;
                }

                if (ModSettings.ExcludePawnsNeedingMedicalRest && HealthAIUtility.ShouldSeekMedicalRest(pawn))
                {
                    return false;
                }

                if (ModSettings.ExcludePawnsWithPlayerForcedJobs && HasPlayerForcedJob(pawn))
                {
                    return false;
                }

                if (pawn.GetLord() != null || pawn.IsSubhuman || pawn.Drafted)
                {
                    return false;
                }

                if (pawn.RaceProps.Animal && !scheduledRitual.behavior.def.roles.Any(role => role.AppliesToPawn(pawn, out _, scheduledTarget, null, null, null, skipReason: true)))
                {
                    return false;
                }

                return !scheduledRitual.ritualOnlyForIdeoMembers || scheduledRitual.def.allowSpectatorsFromOtherIdeos || pawn.Ideo == scheduledRitual.ideo || !voluntary || allowOtherIdeos || pawn.IsPrisonerOfColony || pawn.RaceProps.Animal;
            };

            RitualRoleAssignments assignments = Dialog_BeginRitual.CreateRitualRoleAssignments(scheduledRitual, scheduledTarget, scheduledTarget.Map, filter, null, null, null);
            assignments.FillPawns(filter, scheduledTarget);
            if (!AssignmentsCanStart(assignments))
            {
                return false;
            }

            scheduledRitual.behavior.TryExecuteOn(scheduledTarget, null, scheduledRitual, null, assignments, playerForced: true);
            return true;
        }

        private static bool HasPlayerForcedJob(Pawn pawn)
        {
            if (pawn.CurJob != null && pawn.CurJob.playerForced)
            {
                return true;
            }

            return pawn.jobs != null && pawn.jobs.jobQueue != null
                && pawn.jobs.jobQueue.Any(queuedJob => queuedJob != null && queuedJob.job != null && queuedJob.job.playerForced);
        }

        private bool AssignmentsCanStart(RitualRoleAssignments assignments)
        {
            if (!assignments.Participants.Any())
            {
                return false;
            }

            if (scheduledRitual.behavior.SpectatorsRequired() && assignments.SpectatorsForReading.Count == 0)
            {
                return false;
            }

            foreach (IGrouping<string, RitualRole> roleGroup in assignments.RoleGroups())
            {
                RitualRole firstRole = roleGroup.First();
                List<Pawn> assignedPawns = roleGroup.SelectMany(role => assignments.AssignedPawns(role)).ToList();
                int requiredPawnCount = roleGroup.Count(role => role.required);
                if (requiredPawnCount > 0 && assignedPawns.Count < requiredPawnCount)
                {
                    return false;
                }

                foreach (Pawn pawn in assignedPawns)
                {
                    bool stillAddToPawnList;
                    if (assignments.PawnNotAssignableReason(pawn, firstRole, out stillAddToPawnList) != null)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private void ScheduleNextExecution(bool afterAttempt)
        {
            long currentAbsTick = GenTicks.TicksAbs;

            switch (scheduleMode)
            {
                case ScheduleMode.DailyAtHour:
                    nextExecutionAbsTick = NextSlotAbsTick(currentAbsTick, scheduledLocalDayTick);
                    break;
                case ScheduleMode.TwiceDaily:
                    nextExecutionAbsTick = Math.Min(NextSlotAbsTick(currentAbsTick, scheduledLocalDayTick), NextSlotAbsTick(currentAbsTick, scheduledLocalDayTickB));
                    break;
                case ScheduleMode.OffCooldown:
                    nextExecutionAbsTick = NextOffCooldownAbsTick(currentAbsTick, afterAttempt);
                    break;
                default:
                    nextExecutionAbsTick = -1L;
                    break;
            }
        }

        private long NextSlotAbsTick(long currentAbsTick, int slotDayTick)
        {
            int currentLocalDayTick = GenDate.DayTick(currentAbsTick, Find.WorldGrid.LongLatOf(scheduledTarget.Map.Tile).x);
            int ticksUntilSlot = slotDayTick - currentLocalDayTick;
            if (ticksUntilSlot <= 0)
            {
                ticksUntilSlot += GenDate.TicksPerDay;
            }

            return currentAbsTick + ticksUntilSlot;
        }

        private long NextOffCooldownAbsTick(long currentAbsTick, bool afterAttempt)
        {
            int ticksOnCooldown = scheduledRitual.abilityOnCooldownUntilTick - Find.TickManager.TicksGame;
            if (ticksOnCooldown > 0)
            {
                return currentAbsTick + ticksOnCooldown;
            }

            return afterAttempt ? currentAbsTick + OffCooldownRetryTicks : currentAbsTick;
        }

        private void ClearSchedule()
        {
            scheduledRitual = null;
            scheduledTarget = TargetInfo.Invalid;
            scheduleMode = ScheduleMode.Off;
            scheduledLocalDayTick = -1;
            scheduledLocalDayTickB = -1;
            nextExecutionAbsTick = -1L;
        }
    }
}
