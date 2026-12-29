using System;
using System.Collections.Generic;
using RimWorld;
using Verse;

namespace AutoWorkScheduler
{
    /// <summary>Reads a map into ColonyMapMetrics.</summary>
    public static class ColonyMapScanner
    {
        private const int SpoilingTicksThreshold = 90000; // 1.5 in-game days
        private const int CellCountIntervalTicks = 1250; // half an hour
        private const float ClearableDepth = 0.2f; // as in the game

        private static DesignationDef _cutPlantDef;
        private static DesignationDef _harvestPlantDef;
        private static DesignationDef _extractTreeDef;
        private static DesignationDef _smoothFloorDef;
        private static DesignationDef _smoothWallDef;
        private static DesignationDef _removeFloorDef;
        private static WorkTypeDef _cookingWorkDef;
        private static ThingDef _blightDef;
        private static GameConditionDef _toxicFalloutDef;
        private static WorkTypeDef _mechRepairWork;
        private static WorkTypeDef _paintWork;
        private static WorkTypeDef _fermentWork;
        private static WorkTypeDef _slaughterWork;
        private static WorkTypeDef _convertWork;
        private static WorkTypeDef _hackWork;
        private static WorkTypeDef _mergeWork;
        private static WorkTypeDef _snowWork;
        private static WorkTypeDef _pollutionWork;
        private static WorkTypeDef _selfTendWork;
        private static WorkTypeDef _pruneWork;
        private static WorkTypeDef _rearmTrapWork;
        private static DesignationDef _rearmTrapOrder;
        private static ThingRequest _hackables;
        private static readonly HashSet<Ideo> _wantedIdeos = new HashSet<Ideo>();
        private static readonly Dictionary<(ISlotGroup, ThingDef), Thing> _partialStacks = new Dictionary<(ISlotGroup, ThingDef), Thing>();

        private static readonly Dictionary<ThingDef, List<WorkTypeDef>> _billGiverWorkTypes = new Dictionary<ThingDef, List<WorkTypeDef>>(64);
        private static readonly HashSet<WorkTypeDef> _benchSeenWorks = new HashSet<WorkTypeDef>();

        private static readonly Dictionary<ThingDef, bool> _defHasRefuelable = new Dictionary<ThingDef, bool>(128);
        private static readonly Dictionary<ThingDef, bool> _defHasPowerTrader = new Dictionary<ThingDef, bool>(128);
        private static readonly Dictionary<ThingDef, bool> _defHasRottable = new Dictionary<ThingDef, bool>(128);
        private static readonly Dictionary<ThingDef, bool> _defHasDeepDrill = new Dictionary<ThingDef, bool>(32);
        private static readonly Dictionary<ThingDef, bool> _defHasScanner = new Dictionary<ThingDef, bool>(32);
        private static readonly Dictionary<ThingDef, bool> _defHasExplosive = new Dictionary<ThingDef, bool>(64);
        private static readonly Dictionary<ThingDef, bool> _defCanDeteriorate = new Dictionary<ThingDef, bool>(128);
        private static readonly Dictionary<ThingDef, bool> _defIsCookedMeal = new Dictionary<ThingDef, bool>(64);
        private static readonly Dictionary<ThingDef, bool> _defIsCropGrower = new Dictionary<ThingDef, bool>(32);

        private static bool _resolvedExternalDefs;
        private static WorkSplits _splits;

        // Asks the work giver, so the job stays right when another mod moves the task.
        private static WorkTypeDef WorkOfGiver(string workGiverDefName) =>
            DefDatabase<WorkGiverDef>.GetNamedSilentFail(workGiverDefName)?.workType;

        /// <summary>The job of a task, when a mod gave it one of its own and the scan has to count it.</summary>
        private static WorkTypeDef OwnJobOfGiver(string workGiverDefName, NeedSensorKind sensor)
        {
            WorkTypeDef work = WorkOfGiver(workGiverDefName);
            return WorkProfileRegistry.GetProfile(work)?.sensor == sensor ? work : null;
        }

        private static void EnsureExternalDefs()
        {
            if (_resolvedExternalDefs) return;
            _resolvedExternalDefs = true;

            _cutPlantDef = DefDatabase<DesignationDef>.GetNamedSilentFail("CutPlant");
            _harvestPlantDef = DefDatabase<DesignationDef>.GetNamedSilentFail("HarvestPlant");
            _extractTreeDef = DefDatabase<DesignationDef>.GetNamedSilentFail("ExtractTree");
            _smoothFloorDef = DefDatabase<DesignationDef>.GetNamedSilentFail("SmoothFloor");
            _smoothWallDef = DefDatabase<DesignationDef>.GetNamedSilentFail("SmoothWall");
            _removeFloorDef = DefDatabase<DesignationDef>.GetNamedSilentFail("RemoveFloor");
            _cookingWorkDef = DefDatabase<WorkTypeDef>.GetNamedSilentFail("Cooking");
            _blightDef = DefDatabase<ThingDef>.GetNamedSilentFail("Blight");
            _toxicFalloutDef = DefDatabase<GameConditionDef>.GetNamedSilentFail("ToxicFallout");

            _mechRepairWork = WorkOfGiver("RepairMech");
            _paintWork = WorkOfGiver("PaintBuilding");
            _fermentWork = WorkOfGiver("TakeBeerOutOfFermentingBarrel");
            _slaughterWork = WorkOfGiver(ModBridges.JobSplitterSlaughterGiver) ?? OwnJobOfGiver("Slaughter", NeedSensorKind.CountedTasks);
            _convertWork = OwnJobOfGiver("ConvertPrisoner", NeedSensorKind.CountedTasks);
            _hackWork = OwnJobOfGiver("Hack", NeedSensorKind.CountedTasks);
            if (_hackWork != null && DefDatabase<WorkGiverDef>.GetNamed("Hack").Worker is WorkGiver_Scanner hacking) _hackables = hacking.PotentialWorkThingRequest;
            _mergeWork = OwnJobOfGiver(ModBridges.ComplexJobsMergeGiver, NeedSensorKind.Merging);
            _snowWork = OwnJobOfGiver("CleanClearSnow", NeedSensorKind.AreaClearing);
            _pollutionWork = OwnJobOfGiver("CleanClearPollution", NeedSensorKind.AreaClearing);
            _selfTendWork = OwnJobOfGiver("DoctorTendToSelf", NeedSensorKind.OwnTasks);
            _pruneWork = WorkOfGiver("PruneGauranlenTree");

            ModBridges.ResolveOrders();
            // Builders and haulers can both do it. Counted once, for the builders.
            _rearmTrapOrder = DefDatabase<DesignationDef>.GetNamedSilentFail("VFES_RearmTrap");
            _rearmTrapWork = WorkOfGiver("VFES_ConstructRearmTrap") ?? WorkOfGiver("VFES_RearmTrap");

            ModBridges.ResolveHospitality();
            ModBridges.ResolveFishing();
            VehicleBridge.Resolve();

            _billGiverWorkTypes.Clear();
            List<WorkGiverDef> allGivers = DefDatabase<WorkGiverDef>.AllDefsListForReading;
            for (int i = 0; i < allGivers.Count; i++)
            {
                WorkGiverDef wg = allGivers[i];
                if (wg.workType == null || wg.fixedBillGiverDefs == null || wg.fixedBillGiverDefs.Count == 0)
                    continue;

                for (int j = 0; j < wg.fixedBillGiverDefs.Count; j++)
                {
                    ThingDef benchDef = wg.fixedBillGiverDefs[j];
                    if (benchDef == null) continue;

                    if (!_billGiverWorkTypes.TryGetValue(benchDef, out List<WorkTypeDef> list))
                    {
                        list = new List<WorkTypeDef>(2);
                        _billGiverWorkTypes[benchDef] = list;
                    }
                    if (!list.Contains(wg.workType))
                        list.Add(wg.workType);
                }
            }
        }

        private static bool DefHasCompCached(ThingDef def, Type compType, Dictionary<ThingDef, bool> cache)
        {
            if (def == null) return false;
            if (!cache.TryGetValue(def, out bool has))
            {
                has = def.HasComp(compType);
                cache[def] = has;
            }
            return has;
        }

        private static bool DefCanDeteriorate(ThingDef def)
        {
            if (def == null) return false;
            if (!_defCanDeteriorate.TryGetValue(def, out bool can))
            {
                can = def.useHitPoints && def.GetStatValueAbstract(StatDefOf.DeteriorationRate) > 0f;
                _defCanDeteriorate[def] = can;
            }
            return can;
        }

        private static bool IsCookedMealDef(ThingDef def)
        {
            if (def == null) return false;
            if (!_defIsCookedMeal.TryGetValue(def, out bool isMeal))
            {
                isMeal = def.IsIngestible
                    && def.ingestible != null
                    && def.ingestible.preferability >= FoodPreferability.MealAwful;
                _defIsCookedMeal[def] = isMeal;
            }
            return isMeal;
        }

        // Survival packs and canned food never spoil. They are travel supplies, not today's dinner.
        internal static bool IsFreshMealDef(ThingDef def) =>
            IsCookedMealDef(def) && DefHasCompCached(def, typeof(CompRottable), _defHasRottable);

        internal static bool DefIsCropGrower(ThingDef def)
        {
            if (def == null) return false;
            if (!_defIsCropGrower.TryGetValue(def, out bool isCrop))
            {
                isCrop = def.thingClass != null
                    && typeof(Building_PlantGrower).IsAssignableFrom(def.thingClass)
                    && (def.building == null || !string.Equals(def.building.sowTag, "Decorative", StringComparison.OrdinalIgnoreCase));
                _defIsCropGrower[def] = isCrop;
            }
            return isCrop;
        }

        private static WorkTypeDef ResolveBillWorkType(ThingDef benchDef, Bill bill)
        {
            RecipeDef recipe = bill.recipe;
            if (recipe?.requiredGiverWorkType != null)
                return recipe.requiredGiverWorkType;

            if (_cookingWorkDef != null && IsCookedMealDef(recipe?.ProducedThingDef))
                return _cookingWorkDef;

            if (benchDef != null && _billGiverWorkTypes.TryGetValue(benchDef, out List<WorkTypeDef> candidates) && candidates.Count > 0)
            {
                if (candidates.Count == 1)
                    return candidates[0];

                SkillDef skill = recipe?.workSkill;
                if (skill != null)
                {
                    for (int i = 0; i < candidates.Count; i++)
                    {
                        List<SkillDef> rel = candidates[i].relevantSkills;
                        if (rel != null && rel.Contains(skill))
                            return candidates[i];
                    }
                }
                return candidates[0];
            }

            return null;
        }

        private static bool HasLethalTendableHediff(Pawn p, float minSeverity)
        {
            List<Hediff> hediffs = p.health?.hediffSet?.hediffs;
            if (hediffs == null) return false;

            for (int i = 0; i < hediffs.Count; i++)
            {
                Hediff h = hediffs[i];
                if (h.def != null && h.def.lethalSeverity > 0f && h.Severity >= minSeverity && h.TendableNow())
                    return true;
            }
            return false;
        }

        public static bool HasImmediateEmergency(Map map)
        {
            EnsureExternalDefs();

            if (map.listerThings.ThingsOfDef(ThingDefOf.Fire).Count > 0)
                return true;

            if (_blightDef != null && map.listerThings.ThingsOfDef(_blightDef).Count > 0)
                return true;

            if (ModBridges.SearchAndRescueOrders.Count > 0)
            {
                foreach (Designation d in map.designationManager.AllDesignations)
                {
                    if (d.def != null && ModBridges.SearchAndRescueOrders.Contains(d.def))
                        return true;
                }
            }

            IReadOnlyList<Pawn> spawned = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < spawned.Count; i++)
            {
                Pawn p = spawned[i];
                if (p.Dead) continue;

                bool isPlayer = p.Faction == Faction.OfPlayer;
                bool isPrisoner = !isPlayer && p.IsPrisonerOfColony;
                if (!isPlayer && !isPrisoner) continue;

                if (isPlayer && NeedsRescue(p))
                    return true;

                if (ModBridges.IsCalmableMentalBreak(p) && (p.IsColonist || p.IsSlaveOfColony || p.IsPrisonerOfColony))
                    return true;

                if (p.health?.hediffSet != null
                    && (p.health.hediffSet.BleedRateTotal > 0.1f || HasLethalTendableHediff(p, 0.40f)))
                {
                    return true;
                }
            }

            return false;
        }

        public static void ScanMap(Map map, ColonyMapMetrics m, ModTaskWatch modTasks)
        {
            EnsureExternalDefs();
            m.Reset();
            m.Splits = _splits ?? (_splits = WorkSplits.From(WorkProfileRegistry.GetAll()));

            m.FireCount = map.listerThings.ThingsOfDef(ThingDefOf.Fire).Count;
            m.BlightCount = _blightDef != null ? map.listerThings.ThingsOfDef(_blightDef).Count : 0;

            ScanDesignations(map, m);
            ScanPawns(map, m);
            // Scan outdoor zones first so indoor hydroponics never mask outdoor frost/fallout threats
            ScanGrowingZones(map, m);
            ScanBuildingsAndBills(map, m);
            ScanCriticalRepairs(map, m);
            ScanHaulables(map, m);
            ScanCookedMeals(map, m);
            ScanStudiables(map, m);
            ScanCorpses(map, m);
            ScanSplitTasks(map, m);

            m.ConstructionTaskCount = map.listerThings.ThingsInGroup(ThingRequestGroup.Blueprint).Count
                                    + map.listerThings.ThingsInGroup(ThingRequestGroup.BuildingFrame).Count
                                    + m.SmoothAndRemoveFloorCount;
            m.FilthCount = map.listerFilthInHomeArea.FilthInHomeArea.Count;
            m.PrisonerCount = map.mapPawns.PrisonersOfColonySpawnedCount;
            m.GuestsToTalkToCount = ModBridges.CountGuestsToTalkTo(map);
            m.EdibleNutrition = map.resourceCounter.TotalHumanEdibleNutrition;
            m.HasResearchProject = Find.ResearchManager.GetProject() != null;
            VehicleBridge.Scan(map, m);
            modTasks.Look(map, m);
            AssignMechs(map, m);
        }

        /// <summary>
        /// Counts each working mech once, for the first job in its own order that has work left for one more.
        /// Comes last, because it needs the finished counts.
        /// </summary>
        private static void AssignMechs(Map map, ColonyMapMetrics m)
        {
            if (!ModsConfig.BiotechActive) return;
            List<Pawn> mechs = map.mapPawns.SpawnedColonyMechs;
            for (int i = 0; i < mechs.Count; i++)
            {
                Pawn mech = mechs[i];
                if (!TakesOrdersToWork(mech) || mech.IsCharging() || mech.IsSelfShutdown()) continue;

                List<WorkTypeDef> jobs = mech.RaceProps.mechEnabledWorkTypes;
                WorkTypeDef chosen = null;
                int chosenRank = 0;
                int chosenPriority = 0;
                for (int j = 0; j < jobs.Count; j++)
                {
                    WorkTypeDef job = jobs[j];
                    int priority = PriorityOf(mech, job);
                    if (priority <= 0) continue;
                    WorkScheduleProfileDef profile = WorkProfileRegistry.GetProfile(job);
                    if (!MechCoverage.CanStandIn(profile)) continue;

                    int rank = MechCoverage.Rank(m, job, profile?.sensor ?? NeedSensorKind.Generic);
                    // Between equals, the order in which the game lets the mech do them.
                    bool better = chosen == null || rank > chosenRank
                        || (rank == chosenRank && (priority < chosenPriority || (priority == chosenPriority && job.naturalPriority > chosen.naturalPriority)));
                    if (!better) continue;
                    chosen = job;
                    chosenRank = rank;
                    chosenPriority = priority;
                }
                if (chosen != null) m.MechsByWork[chosen] = m.MechsOn(chosen) + 1;
            }

            m.KeptUpByMechs.RemoveWhere(work => m.MechsOn(work) == 0);
            foreach (WorkTypeDef work in m.MechsByWork.Keys)
                MechCoverage.Remember(m, work, WorkProfileRegistry.GetProfile(work)?.sensor ?? NeedSensorKind.Generic);
        }

        /// <summary>Mechs that can do a job, also while they charge.</summary>
        internal static int CountMechsFor(Map map, WorkTypeDef work)
        {
            if (!ModsConfig.BiotechActive || !MechCoverage.CanStandIn(WorkProfileRegistry.GetProfile(work))) return 0;
            int count = 0;
            List<Pawn> mechs = map.mapPawns.SpawnedColonyMechs;
            for (int i = 0; i < mechs.Count; i++)
                if (TakesOrdersToWork(mechs[i]) && PriorityOf(mechs[i], work) > 0) count++;
            return count;
        }

        // Controlled by a mechanitor and set to work, not to escort, recharge or shut down.
        private static bool TakesOrdersToWork(Pawn mech) =>
            mech.IsColonyMechPlayerControlled
            && mech.RaceProps.mechEnabledWorkTypes != null
            && mech.workSettings != null && mech.workSettings.EverWork
            && !mech.Drafted && !mech.Downed && !mech.InMentalState && !mech.IsDeactivated()
            && MechanitorUtility.GetMechControlGroup(mech)?.WorkMode == MechWorkModeDefOf.Work;

        private static int PriorityOf(Pawn mech, WorkTypeDef work) => mech.WorkTypeIsDisabled(work) ? 0 : mech.workSettings.GetPriority(work);

        private static void ScanDesignations(Map map, ColonyMapMetrics m)
        {
            bool hasSarDefs = ModBridges.SearchAndRescueOrders.Count > 0;
            bool hasWeatheringDefs = ModBridges.WeatheringOrders.Count > 0;

            foreach (Designation d in map.designationManager.AllDesignations)
            {
                DesignationDef def = d.def;
                if (def == null) continue;
                if (def == ModBridges.HaulUrgently) m.UrgentHaulCount++;
                else if (def == DesignationDefOf.Deconstruct || def == DesignationDefOf.Uninstall) m.DeconstructCount++;
                else if (def == DesignationDefOf.Mine || def == DesignationDefOf.MineVein) m.MineCount++;
                else if (def == DesignationDefOf.Flick) m.FlickCount++;
                else if (def == DesignationDefOf.Hunt) m.HuntCount++;
                else if (def == DesignationDefOf.Tame) m.TameCount++;
                else if (def == DesignationDefOf.Slaughter)
                {
                    if (_slaughterWork != null) m.AddExtraTask(_slaughterWork);
                    else m.SlaughterCount++;
                }
                else if (def == DesignationDefOf.Strip) m.CorpseCount++;
                else if (def == _rearmTrapOrder) m.AddTrap(_rearmTrapWork);
                else if (def == DesignationDefOf.PaintBuilding || def == DesignationDefOf.PaintFloor
                    || def == DesignationDefOf.RemovePaintBuilding || def == DesignationDefOf.RemovePaintFloor) m.AddExtraTask(_paintWork);
                else if (def == _cutPlantDef || def == _harvestPlantDef || def == _extractTreeDef) m.PlantCutCount++;
                else if (IsFloorOrder(def))
                {
                    m.SmoothAndRemoveFloorCount++;
                    if (def != _removeFloorDef) m.SmoothCount++;
                }
                else if (hasSarDefs && ModBridges.SearchAndRescueOrders.Contains(def)) m.SarDesignationCount++;
                else if (hasWeatheringDefs && ModBridges.WeatheringOrders.Contains(def)) m.WeatheringRestoreCount++;
            }

            // The auto-slaughter limits in the Animals tab place no order.
            if (_slaughterWork != null)
            {
                foreach (Pawn animal in map.autoSlaughterManager.AnimalsToSlaughter)
                    if (map.designationManager.DesignationOn(animal, DesignationDefOf.Slaughter) == null) m.AddExtraTask(_slaughterWork);
            }
        }

        // The rules for what counts. ColonyAlertFinder uses the same ones to find the things on the map.
        internal static bool IsBaby(Pawn p) => p.DevelopmentalStage.Baby() || p.DevelopmentalStage.Newborn();

        // Babies always count as downed. As in the game, doctors only fetch the ones who need care,
        // and carrying and feeding the others is Childcare work.
        internal static bool NeedsRescue(Pawn p) =>
            p.Downed && !p.InBed() && (!IsBaby(p) || HealthAIUtility.ShouldSeekMedicalRest(p));

        internal static bool IsHungry(Pawn p, float below) => p.needs?.food != null && p.needs.food.CurLevelPercentage < below;

        internal static bool NeedsCalming(Pawn p) =>
            ModBridges.IsCalmableMentalBreak(p) && (p.IsColonist || p.IsSlaveOfColony || p.IsPrisonerOfColony);

        internal static bool IsLoose(Pawn animal) =>
            animal.MentalStateDef == MentalStateDefOf.Roaming
            || (animal.roping != null && animal.roping.IsRopedToSpot)
            || (AnimalPenUtility.NeedsToBeManagedByRope(animal) && AnimalPenUtility.GetCurrentPenOf(animal, allowUnenclosedPens: false) == null);

        /// <summary>For someone who must be tended now: whether it cannot wait.</summary>
        internal static bool IsUrgentPatient(Pawn p, float bleed) => bleed > 0.05f || HasLethalTendableHediff(p, 0f);

        internal static bool IsBadlyDamaged(Thing t) =>
            t?.def != null && t.def.useHitPoints && t.MaxHitPoints > 0 && t.HitPoints < (t.MaxHitPoints * 0.50f);

        internal static bool IsFloorOrder(DesignationDef def) => def == _smoothFloorDef || def == _smoothWallDef || def == _removeFloorDef;

        // Only counts when the game lets someone refill it. Mortars, for one, wait until the barrel is used up.
        internal static bool IsAlmostEmpty(CompRefuelable refuel) => refuel.FuelPercentOfMax < 0.15f && refuel.ShouldAutoRefuelNow;

        private static void ScanPawns(Map map, ColonyMapMetrics m)
        {
            IReadOnlyList<Pawn> spawned = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < spawned.Count; i++)
            {
                Pawn p = spawned[i];
                bool isPlayer = p.Faction == Faction.OfPlayer;
                bool isPrisoner = !isPlayer && p.IsPrisonerOfColony;
                float bleed = p.health?.hediffSet?.BleedRateTotal ?? 0f;

                if (p.Downed && !p.Dead)
                {
                    if (isPlayer)
                    {
                        if (NeedsRescue(p))
                            m.RescueCount++;
                        else if (!IsBaby(p) && IsHungry(p, 0.35f))
                            m.HungryPatientCount++;
                    }
                    if (bleed > 0.05f && (isPlayer || (p.Faction != null && !p.Faction.HostileTo(Faction.OfPlayer))))
                        m.BleedingDownedCount++;
                }

                if (isPrisoner && !p.Dead && IsHungry(p, 0.25f))
                {
                    m.HungryPrisonerCount++;
                }

                if (p.IsSlaveOfColony && !p.Dead)
                {
                    m.SlaveCount++;
                }

                if (NeedsCalming(p))
                {
                    m.CalmableMentalBreakCount++;
                }

                if (isPlayer)
                {
                    if (p.RaceProps != null && p.RaceProps.Animal)
                    {
                        m.ColonyAnimalCount++;
                        if (!p.Dead && IsLoose(p)) m.RoamingAnimalCount++;
                    }
                    else if (p.RaceProps != null && p.RaceProps.IsMechanoid)
                    {
                        if (MechRepairUtility.CanRepair(p) && p.TryGetComp<CompMechRepairable>()?.autoRepair == true)
                            m.AddExtraTask(_mechRepairWork);
                    }
                    else
                    {
                        if (IsBaby(p))
                        {
                            m.BabyCount++;
                            if (!p.Dead && IsHungry(p, 0.35f)) m.HungryBabyCount++;
                        }
                        else if (p.DevelopmentalStage == DevelopmentalStage.Child)
                        {
                            m.ChildCount++;
                        }
                    }
                }

                if (isPlayer || isPrisoner)
                {
                    if (HealthAIUtility.ShouldBeTendedNowByPlayer(p))
                    {
                        if (IsUrgentPatient(p, bleed)) m.UrgentMedicalCount++;
                        else m.RoutineMedicalCount++;
                    }
                    if (!m.HasSurgeries && p.BillStack != null && p.BillStack.Count > 0)
                        m.HasSurgeries = true;
                }
            }
        }

        private static void ScanBuildingsAndBills(Map map, ColonyMapMetrics m)
        {
            List<Building> buildings = map.listerBuildings.allBuildingsColonist;
            m.ColonistBuildingCount = buildings.Count;

            for (int i = 0; i < buildings.Count; i++)
            {
                Building b = buildings[i];
                if (!b.Spawned) continue;

                if (DefHasCompCached(b.def, typeof(CompRefuelable), _defHasRefuelable))
                {
                    CompRefuelable refuel = b.GetComp<CompRefuelable>();
                    if (refuel != null)
                    {
                        if (b is Building_TurretGun)
                        {
                            m.TotalTurretRefuelableCount++;
                            if (refuel.ShouldAutoRefuelNow) m.RearmNeededCount++;
                            if (IsAlmostEmpty(refuel)) m.CriticalRearmCount++;
                        }
                        else
                        {
                            m.TotalRefuelableCount++;
                            if (refuel.ShouldAutoRefuelNow) m.RefuelNeededCount++;
                            if (IsAlmostEmpty(refuel)) m.CriticalRefuelCount++;
                        }
                    }
                }

                if (b is Building_FermentingBarrel barrel && (barrel.Fermented || barrel.SpaceLeftForWort > 0))
                    m.AddExtraTask(_fermentWork);

                if (m.ActiveDeepDrillCount < ColonyMapMetrics.MaxDrills && DefHasCompCached(b.def, typeof(CompDeepDrill), _defHasDeepDrill))
                {
                    CompDeepDrill drill = b.GetComp<CompDeepDrill>();
                    if (drill != null && !b.IsForbidden(Faction.OfPlayer) && drill.CanDrillNow())
                        m.ActiveDeepDrillCount++;
                }

                if (m.ActiveScannerCount < ColonyMapMetrics.MaxScanners && DefHasCompCached(b.def, typeof(CompScanner), _defHasScanner))
                {
                    CompScanner scanner = b.GetComp<CompScanner>();
                    if (scanner != null && !b.IsForbidden(Faction.OfPlayer) && scanner.CanUseNow)
                        m.ActiveScannerCount++;
                }

                if (DefIsCropGrower(b.def) && b is Building_PlantGrower grower)
                {
                    m.HasGrowingZone = true;
                    if (m.RipeCropCount < ColonyMapMetrics.MaxRipeCropCap || m.SowableCellCount < ColonyMapMetrics.MaxSowableCellCap)
                    {
                        bool powerOn = !DefHasCompCached(b.def, typeof(CompPowerTrader), _defHasPowerTrader)
                            || (b.GetComp<CompPowerTrader>()?.PowerOn ?? true);
                        ThingDef plantDef = grower.GetPlantDefToGrow();
                        bool canSowBasin = powerOn
                            && plantDef != null
                            && !b.IsForbidden(Faction.OfPlayer)
                            && m.SowableCellCount < ColonyMapMetrics.MaxSowableCellCap
                            && PlantUtility.GrowthSeasonNow(b.Position, map, plantDef);

                        CellRect rect = b.OccupiedRect();
                        for (int x = rect.minX; x <= rect.maxX; x++)
                        {
                            for (int z = rect.minZ; z <= rect.maxZ; z++)
                            {
                                var c = new IntVec3(x, 0, z);
                                Plant plant = c.GetPlant(map);
                                if (plant != null)
                                {
                                    if (m.RipeCropCount < ColonyMapMetrics.MaxRipeCropCap
                                        && plant.HarvestableNow
                                        && (plantDef == null || plant.def == plantDef))
                                    {
                                        m.RipeCropCount++;
                                    }
                                }
                                else if (canSowBasin && m.SowableCellCount < ColonyMapMetrics.MaxSowableCellCap)
                                {
                                    m.SowableCellCount++;
                                }
                            }
                        }
                    }
                }

                if (b is IBillGiver giver && giver.BillStack != null && giver.BillStack.Count > 0 && !b.IsForbidden(Faction.OfPlayer))
                {
                    if (DefHasCompCached(b.def, typeof(CompPowerTrader), _defHasPowerTrader))
                    {
                        CompPowerTrader power = b.GetComp<CompPowerTrader>();
                        if (power != null && !power.PowerOn) continue;
                    }

                    _benchSeenWorks.Clear();
                    bool benchCountedUnspecified = false;
                    List<Bill> bills = giver.BillStack.Bills;
                    for (int bi = 0; bi < bills.Count; bi++)
                    {
                        Bill bill = bills[bi];
                        if (bill.suspended) continue;

                        WorkTypeDef req = ResolveBillWorkType(b.def, bill);
                        bool needMealCheck = !m.HasActiveMealBill && IsFreshMealDef(bill.recipe?.ProducedThingDef);

                        bool needBillWork;
                        if (req == null)
                        {
                            needBillWork = !benchCountedUnspecified && m.UnspecifiedWorkBills < ColonyMapMetrics.MaxSharedBenches;
                        }
                        else
                        {
                            bool seenOnBench = _benchSeenWorks.Contains(req);
                            m.ActiveBenchesByWork.TryGetValue(req, out int existingBenches);
                            needBillWork = !seenOnBench && existingBenches < ColonyMapMetrics.MaxBenchesPerWork;
                        }

                        if (!needMealCheck && !needBillWork) continue;
                        if (!bill.ShouldDoNow()) continue;

                        if (needMealCheck) m.HasActiveMealBill = true;

                        if (needBillWork)
                        {
                            if (req == null)
                            {
                                m.UnspecifiedWorkBills++;
                                benchCountedUnspecified = true;
                            }
                            else
                            {
                                _benchSeenWorks.Add(req);
                                m.ActiveBenchesByWork.TryGetValue(req, out int curBenches);
                                m.ActiveBenchesByWork[req] = curBenches + 1;
                                m.ActiveBillsByWork.TryGetValue(req, out int curBills);
                                m.ActiveBillsByWork[req] = curBills + 1;
                            }
                        }
                    }
                }
            }
        }

        private static void ScanCriticalRepairs(Map map, ColonyMapMetrics m)
        {
            List<Thing> repairables = map.listerBuildingsRepairable.RepairableBuildings(Faction.OfPlayer);
            for (int i = 0; i < repairables.Count; i++)
            {
                if (!CanBeRepaired(repairables[i])) continue;
                m.RepairableBuildingCount++;
                if (m.CriticalRepairCount < ColonyMapMetrics.MaxCriticalRepairs && IsBadlyDamaged(repairables[i])) m.CriticalRepairCount++;
            }
        }

        // The game also lists spots without hit points, such as ritual spots, as damaged. Nobody can repair those.
        internal static bool CanBeRepaired(Thing t) => t?.def != null && t.def.useHitPoints;

        /// <summary>Tasks that count only when a mod gives them a job of their own, and the ones a single colonist has to do.</summary>
        private static void ScanSplitTasks(Map map, ColonyMapMetrics m)
        {
            _wantedIdeos.Clear();
            if (_convertWork != null && ModsConfig.IdeologyActive)
            {
                List<Pawn> prisoners = map.mapPawns.PrisonersOfColonySpawned;
                for (int i = 0; i < prisoners.Count; i++)
                {
                    Pawn_GuestTracker guest = prisoners[i].guest;
                    if (guest?.ideoForConversion == null || prisoners[i].Ideo == guest.ideoForConversion
                        || !guest.IsInteractionEnabled(PrisonerInteractionModeDefOf.Convert)) continue;
                    m.AddExtraTask(_convertWork);
                    _wantedIdeos.Add(guest.ideoForConversion);
                }
            }

            if (_hackWork != null)
            {
                List<Thing> hackables = map.listerThings.ThingsMatching(_hackables);
                for (int i = 0; i < hackables.Count; i++)
                {
                    CompHackable hackable = hackables[i].TryGetComp<CompHackable>();
                    if (hackable != null && hackable.Autohack && !hackable.IsHacked && !hackables[i].IsForbidden(Faction.OfPlayer)) m.AddExtraTask(_hackWork);
                }
            }

            if (_mergeWork != null) CountMerges(map, m);
            if (_snowWork != null || _pollutionWork != null) CountCells(map, m);

            if (_selfTendWork != null)
            {
                List<Pawn> colonists = map.mapPawns.FreeColonistsSpawned;
                for (int i = 0; i < colonists.Count; i++)
                    if (colonists[i].playerSettings?.selfTend == true) m.OwnTasks[new WorkCellKey(colonists[i].thingIDNumber, _selfTendWork)] = "AWS_WhyOwnTend";
            }

            if (_pruneWork != null && ModsConfig.IdeologyActive)
            {
                List<Thing> trees = map.listerThings.ThingsInGroup(ThingRequestGroup.DryadSpawner);
                for (int i = 0; i < trees.Count; i++)
                {
                    CompTreeConnection tree = trees[i].TryGetComp<CompTreeConnection>();
                    if (tree?.ConnectedPawn != null && tree.DesiredConnectionStrength > 0f)
                        m.OwnTasks[new WorkCellKey(tree.ConnectedPawn.thingIDNumber, _pruneWork)] = "AWS_WhyOwnTree";
                }
            }
        }

        // One for every partial stack that fits onto another one in the same storage.
        private static void CountMerges(Map map, ColonyMapMetrics m)
        {
            _partialStacks.Clear();
            int merges = 0;
            foreach (Thing t in map.listerMergeables.ThingsPotentiallyNeedingMerging())
            {
                SlotGroup slots = t.GetSlotGroup();
                if (slots == null) continue;
                (ISlotGroup, ThingDef) key = ((ISlotGroup)slots.StorageGroup ?? slots, t.def);
                if (!_partialStacks.TryGetValue(key, out Thing other)) _partialStacks[key] = t;
                else if (t.CanStackWith(other))
                {
                    m.AddExtraTask(_mergeWork);
                    if (++merges >= ColonyMapMetrics.MaxMerges) break;
                }
            }
            _partialStacks.Clear();
        }

        // Walks over whole areas, so not on every scan.
        private static void CountCells(Map map, ColonyMapMetrics m)
        {
            int now = Find.TickManager.TicksGame;
            if (now < m.NextCellCountTick) return;
            m.NextCellCountTick = now + CellCountIntervalTicks;

            if (_snowWork != null)
                m.CellsByWork[_snowWork] = CountCells(map.areaManager.SnowOrSandClear, map, (c, on) =>
                    on.snowGrid.GetDepth(c) >= ClearableDepth || c.GetSandDepth(on) >= ClearableDepth);
            if (_pollutionWork != null && ModsConfig.BiotechActive)
                m.CellsByWork[_pollutionWork] = CountCells(map.areaManager.PollutionClear, map, (c, on) => on.pollutionGrid.IsPolluted(c));
        }

        private static int CountCells(Area area, Map map, Func<IntVec3, Map, bool> counts)
        {
            if (area == null || area.TrueCount == 0) return 0;
            int found = 0;
            foreach (IntVec3 cell in area.ActiveCells)
                if (counts(cell, map) && ++found >= ColonyMapMetrics.MaxAreaCells) break;
            return found;
        }

        /// <summary>
        /// Colonists convert prisoners only to their own ideoligion, and park only vehicles they may drive.
        /// For every other job, this is always true.
        /// </summary>
        internal static bool CanDoWaitingWork(Pawn pawn, WorkTypeDef work, ColonyMapMetrics m) =>
            (work != _convertWork || _wantedIdeos.Contains(pawn.Ideo))
            && (work != m.LimitedWork || m.AbleToPark.Contains(pawn.thingIDNumber));

        private static void ScanHaulables(Map map, ColonyMapMetrics m)
        {
            ICollection<Thing> haulables = map.listerHaulables.ThingsPotentiallyNeedingHauling();
            m.HaulableCount = haulables.Count;

            if (haulables is List<Thing> list)
            {
                for (int i = 0; i < list.Count && (m.SpoilingHaulCount < ColonyMapMetrics.MaxUrgentHaulScan || m.DeterioratingHaulCount < ColonyMapMetrics.MaxUrgentHaulScan); i++)
                    CheckHaulableUrgency(list[i], map, m);
                return;
            }

            foreach (Thing t in haulables)
            {
                if (m.SpoilingHaulCount >= ColonyMapMetrics.MaxUrgentHaulScan && m.DeterioratingHaulCount >= ColonyMapMetrics.MaxUrgentHaulScan) break;
                CheckHaulableUrgency(t, map, m);
            }
        }

        private static void CheckHaulableUrgency(Thing t, Map map, ColonyMapMetrics m)
        {
            if (!CanBeHauled(t)) return;

            if (m.SpoilingHaulCount < ColonyMapMetrics.MaxUrgentHaulScan && IsSpoiling(t)) m.SpoilingHaulCount++;
            else if (m.DeterioratingHaulCount < ColonyMapMetrics.MaxUrgentHaulScan && IsWearingOut(t, map)) m.DeterioratingHaulCount++;
        }

        internal static bool CanBeHauled(Thing t) => t != null && t.Spawned && !t.IsForbidden(Faction.OfPlayer);

        internal static bool IsSpoiling(Thing t)
        {
            if (!DefHasCompCached(t.def, typeof(CompRottable), _defHasRottable)) return false;
            CompRottable rot = t.TryGetComp<CompRottable>();
            return rot != null && rot.Stage == RotStage.Fresh && rot.TicksUntilRotAtCurrentTemp < SpoilingTicksThreshold;
        }

        internal static bool IsWearingOut(Thing t, Map map)
        {
            if (!t.Position.IsValid || t.Position.Roofed(map) || !DefCanDeteriorate(t.def)) return false;

            bool isExplosive = DefHasCompCached(t.def, typeof(CompExplosive), _defHasExplosive);
            bool isRottableFood = t.def.IsIngestible && DefHasCompCached(t.def, typeof(CompRottable), _defHasRottable);
            bool worthSaving = isExplosive || t.def.IsMedicine || isRottableFood || (t.def.BaseMarketValue * t.stackCount >= 40f);
            if (!worthSaving) return false;

            float detRate = SteadyEnvironmentEffects.FinalDeteriorationRate(t);
            return detRate >= 0.5f || (isExplosive && detRate > 0f);
        }

        private static void ScanCookedMeals(Map map, ColonyMapMetrics m)
        {
            List<Thing> foods = map.listerThings.ThingsInGroup(ThingRequestGroup.FoodSourceNotPlantOrTree);
            for (int i = 0; i < foods.Count; i++)
            {
                Thing t = foods[i];
                if (t == null || !t.Spawned || !IsCookedMealDef(t.def) || t.IsForbidden(Faction.OfPlayer))
                    continue;

                float nutrition = t.def.GetStatValueAbstract(StatDefOf.Nutrition) * t.stackCount;
                if (IsFreshMealDef(t.def))
                {
                    m.FreshMealNutrition += nutrition;
                    m.FreshMealCount += t.stackCount;
                }
                else m.PackedMealNutrition += nutrition;
            }
        }

        // The game's own list: buildings, items, and entities held on platforms.
        private static void ScanStudiables(Map map, ColonyMapMetrics m)
        {
            foreach (Thing listed in Find.StudyManager.GetStudiableThingsAndPlatforms(map))
            {
                Thing t = listed is Building_HoldingPlatform platform ? platform.HeldPawn : listed;
                CompStudiable study = t?.TryGetComp<CompStudiable>();
                if (study == null || !study.CurrentlyStudiable()) continue;

                // Dark study only takes things that belong to a knowledge category.
                if (study.KnowledgeCategory != null) m.DarkStudiableCount++;
                else m.StudiableCount++;
            }
        }

        private static void ScanCorpses(Map map, ColonyMapMetrics m)
        {
            List<Thing> corpses = map.listerThings.ThingsInGroup(ThingRequestGroup.Corpse);
            for (int i = 0; i < corpses.Count; i++)
            {
                if (corpses[i] is Corpse c && c.InnerPawn?.RaceProps?.Humanlike == true && !c.IsForbidden(Faction.OfPlayer))
                    m.CorpseCount++;
            }
        }

        private static void ScanGrowingZones(Map map, ColonyMapMetrics m)
        {
            bool outdoorCropThreat = map.mapTemperature.OutdoorTemp < 1f
                || (_toxicFalloutDef != null && map.gameConditionManager.ConditionIsActive(_toxicFalloutDef));

            List<Zone> zones = map.zoneManager.AllZones;
            for (int i = 0; i < zones.Count; i++)
            {
                if (zones[i] is Zone_Fishing fishing ? fishing.ShouldFishNow : ModBridges.IsOpenFishingZone(zones[i])) m.ActiveFishingZoneCount++;
                if (!(zones[i] is Zone_Growing grow)) continue;
                m.HasGrowingZone = true;

                if (m.RipeCropCount >= ColonyMapMetrics.MaxRipeCropCap && m.SowableCellCount >= ColonyMapMetrics.MaxSowableCellCap)
                    continue;

                ThingDef plantDef = grow.GetPlantDefToGrow();
                List<IntVec3> cells = grow.cells;
                if (cells.Count == 0) continue;

                bool zoneUnroofed = !cells[0].Roofed(map);
                bool allowSow = grow.allowSow && plantDef != null;
                bool unroofedSeasonOk = !allowSow || !zoneUnroofed || PlantUtility.GrowthSeasonNow(cells[0], map, plantDef);
                int stride = cells.Count > 250 ? 2 : 1;

                for (int ci = 0; ci < cells.Count; ci += stride)
                {
                    IntVec3 c = cells[ci];
                    Plant plant = c.GetPlant(map);
                    if (plant != null)
                    {
                        if (plant.HarvestableNow && (plantDef == null || plant.def == plantDef))
                        {
                            m.RipeCropCount += stride;
                            if (outdoorCropThreat && !c.Roofed(map))
                                m.ThreatenedRipeCropCount += stride;

                            if (m.RipeCropCount >= ColonyMapMetrics.MaxRipeCropCap && m.SowableCellCount >= ColonyMapMetrics.MaxSowableCellCap)
                                break;
                        }
                    }
                    else if (allowSow && m.SowableCellCount < ColonyMapMetrics.MaxSowableCellCap)
                    {
                        bool canGrow = zoneUnroofed ? unroofedSeasonOk : PlantUtility.GrowthSeasonNow(c, map, plantDef);
                        if (canGrow && c.GetEdifice(map) == null)
                            m.SowableCellCount += stride;
                    }
                }
            }
        }
    }
}
