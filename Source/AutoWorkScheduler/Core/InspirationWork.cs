using System.Collections.Generic;
using RimWorld;
using Verse;

namespace AutoWorkScheduler
{
    /// <summary>Finds the job where a colonist's inspiration can be used on something that is waiting.</summary>
    internal static class InspirationWork
    {
        /// <param name="bestSkills">The best skill of the colony in each job.</param>
        internal static WorkTypeDef WorkFor(Pawn pawn, Map map, Dictionary<WorkTypeDef, float> bestSkills)
        {
            InspirationDef inspiration = pawn.InspirationDef;
            if (inspiration == null) return null;
            if (inspiration == InspirationDefOf.Inspired_Recruitment) return SomebodyToRecruit(map) ? JobOf("ChatWithPrisoner", pawn) : null;
            if (inspiration == InspirationDefOf.Inspired_Taming) return SomethingToTame(pawn, map) ? JobOf("Tame", pawn) : null;
            if (inspiration.defName != "Inspired_Surgery") return null;

            WorkTypeDef surgery = JobOf("DoBillsMedicalHumanOperation", pawn);
            // The inspiration doubles the chance of success, which does not make up for a doctor who is far better.
            return surgery != null && bestSkills.TryGetValue(surgery, out float best)
                && pawn.skills.GetSkill(SkillDefOf.Medicine).Level * 2 >= best && SomebodyToOperateOn(pawn, map, inspiration)
                ? surgery
                : null;
        }

        // Asks the task, because other mods move it to a job of its own.
        private static WorkTypeDef JobOf(string task, Pawn pawn)
        {
            WorkGiverDef def = DefDatabase<WorkGiverDef>.GetNamedSilentFail(task);
            return def?.workType != null && def.Worker.MissingRequiredCapacity(pawn) == null ? def.workType : null;
        }

        private static bool SomebodyToRecruit(Map map)
        {
            List<Pawn> prisoners = map.mapPawns.PrisonersOfColonySpawned;
            for (int i = 0; i < prisoners.Count; i++)
            {
                Pawn_GuestTracker guest = prisoners[i].guest;
                // Wild people are tamed, also in a prison.
                if (guest.ExclusiveInteractionMode == PrisonerInteractionModeDefOf.AttemptRecruit && guest.Recruitable && !prisoners[i].IsWildMan()) return true;
            }
            return false;
        }

        private static bool SomethingToTame(Pawn pawn, Map map)
        {
            int skill = pawn.skills.GetSkill(SkillDefOf.Animals).Level;
            foreach (Designation order in map.designationManager.SpawnedDesignationsOfDef(DesignationDefOf.Tame))
                if (order.target.Thing is Pawn animal && TameUtility.CanTame(animal) && TrainableUtility.MinimumHandlingSkill(animal) <= skill) return true;
            return false;
        }

        private static bool SomebodyToOperateOn(Pawn surgeon, Map map, InspirationDef inspiration)
        {
            IReadOnlyList<Pawn> pawns = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                if (pawns[i] == surgeon || !pawns[i].RaceProps.Humanlike || pawns[i].BillStack == null) continue;
                List<Bill> bills = pawns[i].BillStack.Bills;
                for (int j = 0; j < bills.Count; j++)
                    if (bills[j].ShouldDoNow() && CanFail(bills[j].recipe, inspiration) && bills[j].recipe.PawnSatisfiesSkillRequirements(surgeon)) return true;
            }
            return false;
        }

        // Giving a drug, anesthesia, taking hemogen and the like always work, and do not use up the inspiration.
        private static bool CanFail(RecipeDef operation, InspirationDef inspiration)
        {
            if (operation.Worker is Recipe_ExecuteByCut || operation.Worker is Recipe_ExtractHemogen || operation.Worker.GetType() == typeof(Recipe_Surgery)) return false;
            List<SurgeryOutcomeComp> comps = operation.surgeryOutcomeEffect?.comps;
            for (int i = 0; comps != null && i < comps.Count; i++)
                if (comps[i] is SurgeryOutcomeComp_Inspired inspired && inspired.inspirationDef == inspiration) return true;
            return false;
        }
    }
}
