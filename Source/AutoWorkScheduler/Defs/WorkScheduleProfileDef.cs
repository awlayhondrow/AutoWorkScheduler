using System;
using Verse;

namespace AutoWorkScheduler
{
    public enum NeedSensorKind
    {
        Generic,
        Firefighting,
        FieldRescue,
        Casevac,
        MedicalEmergency,
        MedicalSurgery,
        MedicalNursing,
        Childcare,
        UrgentHaul,
        Cooking,
        Refueling,
        Rearming,
        Repair,
        Maintenance,
        Construction,
        Deconstruct,
        Growing,
        PlantCutting,
        Warden,
        Handling,
        Mining,
        WorkTableBills,
        Hauling,
        Cleaning,
        Research,
        AnimalTraining,
        Harvesting,
        Drilling,
        ConstructionDelivery,
        GeneralHauling,
        Mortuary,
        DarkStudy,
        Fishing,
        Scanning,
        /// <summary>One job for both, as in Job Splitter.</summary>
        RefuelAndRearm,
        /// <summary>Training without taming. AnimalTraining covers both.</summary>
        TrainingOnly,
        Taming,
        Recruiting,
        Teaching,
        Guests,
        Rescuing,
        Smoothing,
        /// <summary>Orders that the scan counts for whichever job has the task.</summary>
        CountedTasks,
        /// <summary>Putting partial stacks together. Never urgent.</summary>
        Merging,
        /// <summary>Cells of an area, such as snow to clear.</summary>
        AreaClearing,
        /// <summary>A job that is only about vehicles.</summary>
        VehiclesOnly,
        /// <summary>Tasks that only one certain colonist can do. They get the job, and it has no main worker.</summary>
        OwnTasks,
        /// <summary>Practice that never runs out. Everyone gets it at the lowest number, and it has no main worker.</summary>
        SpareTime
    }

    public class WorkScheduleProfileDef : Def
    {
        public string workTypeDefName;
        public string packageIdMatch;
        public string labelContains;
        public NeedSensorKind sensor = NeedSensorKind.Generic;
        public float baseWeight = 1.0f;
        public int minCoverage = 0;
        // Lowest need this work can report, for jobs whose tasks the sensor cannot fully see.
        public float minNeed = 0f;
        public bool alwaysAssignOnEmergency = false;
        public bool preferMedicalSkill = false;
        public bool isUnskilledCarrierRole = false;
        public bool isReactiveJob = false;
        public bool isMenialChildWork = false;
        public bool isChildApprenticeWork = false;
        // Results depend on skill, so a poor colonist does not stand in while a much better one is only asleep.
        public bool waitsForSkill = false;

        public bool Matches(WorkTypeDef workType)
        {
            if (workType == null) return false;

            if (!string.IsNullOrEmpty(workTypeDefName) &&
                string.Equals(workType.defName, workTypeDefName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (!string.IsNullOrEmpty(packageIdMatch) && workType.modContentPack != null)
            {
                string pkg = workType.modContentPack.PackageId ?? string.Empty;
                if (string.Equals(pkg, packageIdMatch, StringComparison.OrdinalIgnoreCase))
                {
                    if (string.IsNullOrEmpty(labelContains)) return true;

                    string combined = $"{workType.defName} {workType.labelShort} {workType.gerundLabel}";
                    if (combined.IndexOf(labelContains, StringComparison.OrdinalIgnoreCase) >= 0)
                        return true;
                }
            }

            if (string.IsNullOrEmpty(packageIdMatch) && !string.IsNullOrEmpty(labelContains))
            {
                string combined = $"{workType.defName} {workType.labelShort} {workType.gerundLabel}";
                if (combined.IndexOf(labelContains, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }

            return false;
        }
    }
}