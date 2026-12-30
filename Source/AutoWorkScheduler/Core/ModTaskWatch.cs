using System;
using System.Collections.Generic;
using System.Diagnostics;
using RimWorld;
using Verse;
using Verse.AI;

namespace AutoWorkScheduler
{
    /// <summary>
    /// Asks the tasks that other mods add whether they have work, for jobs that would otherwise go to nobody.
    /// It only ever adds work: when nothing is found, the job stays as it was.
    /// </summary>
    public sealed class ModTaskWatch
    {
        private const double BudgetMs = 0.25;
        // The first question to a task takes far longer, because the game still has to load its code.
        private const double FirstAsksBudgetMs = 5.0;
        private const double SlowAskMs = 0.30;
        private const int SlowAskIntervalTicks = 2500;
        private const int TargetsPerAsk = 20;
        // Keeps a job from coming and going when one look misses the work. Half an hour, or two updates when the player
        // set a slower speed. An update can take twice as long as set when passes are slow.
        private static int HoldTicks => Math.Max(1250, (AutoWorkSchedulerMod.Settings.recalcIntervalTicks * 2) + 250);

        private sealed class ModTask
        {
            public WorkGiverDef Def;
            public WorkGiver_Scanner Giver;
            public int Asks;
            public double AverageMs;
            public bool Failed;
        }

        private struct TaskState
        {
            public int SeenUntilTick;
            public int NextAskTick;
            public int Turn;
            public int ThingOffset;
            public int CellOffset;
            public Pawn LastFinder;
        }

        private static List<ModTask> _tasks;
        private static Dictionary<WorkGiverDef, int> _indexOf;

        private readonly Stopwatch _timer = new Stopwatch();
        private readonly Dictionary<WorkTypeDef, bool> _isIdle = new Dictionary<WorkTypeDef, bool>();
        private TaskState[] _states;
        private int _next;

        /// <summary>Call after everything else is counted, because only jobs without work are looked at.</summary>
        public void Look(Map map, ColonyMapMetrics m)
        {
            if (_tasks == null) FindTasks();
            if (_tasks.Count == 0) return;
            if (_states == null) _states = new TaskState[_tasks.Count];

            int now = Find.TickManager.TicksGame;
            List<Pawn> colonists = map.mapPawns.FreeColonistsSpawned;
            _isIdle.Clear();

            // Work in progress is reserved, so nobody else would find it.
            for (int i = 0; i < colonists.Count; i++)
            {
                WorkGiverDef doing = colonists[i].CurJob?.workGiverDef;
                if (doing != null && _indexOf.TryGetValue(doing, out int index)) Remember(ref _states[index], now, 0);
            }

            _timer.Restart();
            double firstAsksMs = 0;
            for (int n = 0; n < _tasks.Count; n++)
            {
                if (firstAsksMs >= FirstAsksBudgetMs || _timer.Elapsed.TotalMilliseconds - firstAsksMs >= BudgetMs) break;
                int i = _next;
                _next = (_next + 1) % _tasks.Count;

                ModTask task = _tasks[i];
                if (task.Failed || now < _states[i].NextAskTick || !IsIdle(task.Def, m, colonists.Count)) continue;
                bool isFirst = task.Asks == 0;
                double ms = Ask(task, ref _states[i], colonists, map, now);
                if (isFirst) firstAsksMs += ms;
            }

            for (int i = 0; i < _tasks.Count; i++)
            {
                WorkGiverDef def = _tasks[i].Def;
                if (_states[i].SeenUntilTick > now && IsIdle(def, m, colonists.Count))
                    m.AddModTask(def.workType, NameOf(def), def.canBeDoneByMechs);
            }
        }

        /// <summary>This colonist found a waiting task for the job. Its main worker may not be able to do that one.</summary>
        public bool Found(Pawn pawn, WorkTypeDef work, ColonyMapMetrics m)
        {
            if (_states == null || !m.ModTasksByWork.ContainsKey(work)) return false;
            int now = Find.TickManager.TicksGame;
            for (int i = 0; i < _tasks.Count; i++)
                if (_states[i].LastFinder == pawn && _states[i].SeenUntilTick > now && _tasks[i].Def.workType == work) return true;
            return false;
        }

        private static void FindTasks()
        {
            _tasks = new List<ModTask>();
            _indexOf = new Dictionary<WorkGiverDef, int>();
            foreach (WorkGiverDef def in DefDatabase<WorkGiverDef>.AllDefsListForReading)
            {
                if (def.giverClass == null || def.workType == null) continue;
                bool fromMod = def.giverClass.Assembly != typeof(WorkGiver).Assembly
                    || (def.modContentPack != null && !def.modContentPack.IsOfficialMod);
                // Benches and things to haul are counted by the scan. Other kinds cannot be asked without starting the job.
                if (!fromMod || !(def.Worker is WorkGiver_Scanner giver) || giver is WorkGiver_DoBill || giver is WorkGiver_Haul) continue;
                _indexOf[def] = _tasks.Count;
                _tasks.Add(new ModTask { Def = def, Giver = giver });
            }
        }

        // Read each time, because some mods let players move tasks to another job.
        private bool IsIdle(WorkGiverDef def, ColonyMapMetrics m, int colonistCount)
        {
            WorkTypeDef work = def.workType;
            if (work == null) return false;
            if (!_isIdle.TryGetValue(work, out bool idle))
            {
                NeedSensorKind sensor = WorkProfileRegistry.GetProfile(work)?.sensor ?? NeedSensorKind.Generic;
                // Practice never runs out, so it would always look like a waiting task.
                // Work for a mechanitor alone says nothing about the other colonists.
                idle = sensor != NeedSensorKind.SpareTime
                    && (m.OnlyForMechanitors(work, sensor)
                        || ColonyNeedFormulas.NeedFromScan(m, work, sensor, colonistCount) < WorkRoleSolver.CoverageNeedThreshold);
                _isIdle[work] = idle;
            }
            return idle && work.workGiversByPriority.Contains(def);
        }

        /// <summary>Returns how long it took.</summary>
        private double Ask(ModTask task, ref TaskState state, List<Pawn> colonists, Map map, int now)
        {
            Pawn asker = PickAsker(task, ref state, colonists, now);
            if (asker == null) return 0;

            double startMs = _timer.Elapsed.TotalMilliseconds;
            bool found = false;
            Rand.PushState();
            try
            {
                found = HasWork(task, ref state, asker, map);
            }
            catch (Exception e)
            {
                task.Failed = true;
                Log.Message($"[AutoWorkScheduler] {task.Def.defName} from {task.Def.modContentPack?.Name} cannot be asked for work, so it is left out: {e.GetType().Name}");
            }
            finally
            {
                Rand.PopState();
                JobFailReason.Clear();
            }

            double ms = _timer.Elapsed.TotalMilliseconds - startMs;
            task.Asks++;
            // The first one also loads code.
            if (task.Asks == 2) task.AverageMs = ms;
            else if (task.Asks > 2) task.AverageMs = (task.AverageMs * 0.8) + (ms * 0.2);

            int interval = task.AverageMs > SlowAskMs ? SlowAskIntervalTicks : 0;
            state.NextAskTick = now + interval;
            if (found)
            {
                state.LastFinder = asker;
                Remember(ref state, now, interval);
            }
            return ms;
        }

        private static void Remember(ref TaskState state, int now, int interval) =>
            state.SeenUntilTick = Math.Max(state.SeenUntilTick, now + HoldTicks + interval);

        /// <summary>
        /// Whoever found work last time, or else in turn the most skilled colonist and one of the others,
        /// because a task may be out of reach for some of them.
        /// </summary>
        private static Pawn PickAsker(ModTask task, ref TaskState state, List<Pawn> colonists, int now)
        {
            if (state.SeenUntilTick > now && state.LastFinder != null && colonists.Contains(state.LastFinder) && CanAsk(state.LastFinder, task))
                return state.LastFinder;

            int turn = state.Turn++;
            if (turn % 2 == 1)
            {
                for (int i = 0; i < colonists.Count; i++)
                {
                    Pawn pawn = colonists[((turn / 2) + i) % colonists.Count];
                    if (CanAsk(pawn, task)) return pawn;
                }
                return null;
            }

            Pawn best = null;
            float bestSkill = -1f;
            for (int i = 0; i < colonists.Count; i++)
            {
                Pawn pawn = colonists[i];
                float skill = pawn.skills?.AverageOfRelevantSkillsFor(task.Def.workType) ?? 0f;
                if (skill <= bestSkill || !CanAsk(pawn, task)) continue;
                best = pawn;
                bestSkill = skill;
            }
            return best;
        }

        private static bool CanAsk(Pawn pawn, ModTask task) =>
            MapComponent_AutoWorkScheduler.CanEverDo(pawn, task.Def.workType)
            && !pawn.Downed && !pawn.InMentalState
            && !pawn.WorkTagIsDisabled(task.Def.workTags)
            && task.Giver.MissingRequiredCapacity(pawn) == null;

        // The same questions the game asks before it hands out a job.
        private static bool HasWork(ModTask task, ref TaskState state, Pawn pawn, Map map)
        {
            WorkGiver_Scanner giver = task.Giver;
            if (giver.ShouldSkip(pawn)) return false;

            if (task.Def.scanThings)
            {
                IEnumerable<Thing> things = giver.PotentialWorkThingsGlobal(pawn);
                if (things == null && !giver.PotentialWorkThingRequest.IsUndefined)
                    things = map.listerThings.ThingsMatching(giver.PotentialWorkThingRequest);
                if (things != null && AnyOf(things, ref state.ThingOffset, t =>
                    t.Spawned && !t.IsForbidden(pawn) && giver.HasJobOnThing(pawn, t)
                    && (giver.AllowUnreachable || pawn.CanReach(t, giver.PathEndMode, giver.MaxPathDanger(pawn)))))
                    return true;
            }

            return task.Def.scanCells && AnyOf(giver.PotentialWorkCellsGlobal(pawn), ref state.CellOffset, c =>
                !c.IsForbidden(pawn) && giver.HasJobOnCell(pawn, c)
                && (giver.AllowUnreachable || pawn.CanReach(c, giver.PathEndMode, giver.MaxPathDanger(pawn))));
        }

        // Looks at a few at a time and goes on from there next time.
        private static bool AnyOf<T>(IEnumerable<T> targets, ref int offset, Predicate<T> hasWork)
        {
            int position = 0;
            foreach (T target in targets)
            {
                if (position >= offset + TargetsPerAsk)
                {
                    offset = position;
                    return false;
                }
                if (position >= offset && hasWork(target))
                {
                    offset = position;
                    return true;
                }
                position++;
            }
            offset = 0;
            return false;
        }

        private static string NameOf(WorkGiverDef def) =>
            !def.label.NullOrEmpty() ? def.label : !def.gerund.NullOrEmpty() ? def.gerund : def.defName;
    }
}
