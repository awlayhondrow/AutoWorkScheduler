using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using AutoWorkScheduler;
using Verse;

internal static class Program
{
    private const float CoverageThreshold = 0.15f;
    private const float Crunch = 1.05f;

    private static readonly List<WorkScheduleProfileDef> Profiles = LoadProfiles();
    private static readonly Dictionary<string, WorkTypeDef> Works = new Dictionary<string, WorkTypeDef>();
    private static int _failed;

    private static int Main()
    {
        Test("every vanilla, Complex Jobs, Job Splitter and Hospitality work type has a profile", EveryWorkTypeHasAProfile);
        Test("profile names are unique", ProfileNamesAreUnique);
        Test("every interface text is in the language file", InterfaceTextIsTranslatable);
        Test("translations have the same texts and values as English", TranslationsMatchEnglish);
        Test("clicking works for every alert", EveryAlertCanBeFound);
        Test("changes are listed once per job, with names and amounts", ChangesAreGrouped);
        Test("the list of changes keeps the newest and stays short", ChangesStayShort);
        Test("weak spots are jobs that depend on one colonist", WeakSpotsAreFound);
        Test("update speed recognizes its own values and custom ones", UpdateSpeedIsRecognized);
        Test("alerts list what is wrong, urgent ones first", AlertsAreSorted);
        Test("the meal alert follows fresh meals", MealAlertFollowsFreshMeals);
        Test("every priority gets a reason that fits", EveryPriorityIsExplained);
        Test("Patient and Bed rest are explained", RestIsExplained);
        Test("a colonist's skill and rank are given as numbers", SkillIsGivenAsNumbers);
        Test("whatever raises a need is also named with its amount", EveryNeedIsExplained);
        Test("amounts match what a player sees on the map", AmountsAreReal);
        Test("job importance is only mentioned when it differs", ImportanceIsOnlyMentionedWhenItDiffers);
        Test("color-blind friendly numbers get steadily darker", SafeColorsGetDarker);
        Test("a job gets someone who is up when the usual workers are out", SomebodyAwakeGetsTheJob);
        Test("jobs with nothing to do report no need", IdleJobsReportNoNeed);
        Test("loose animals raise Handling to a crunch", LooseAnimalsRaiseHandling);
        Test("babies call childcarers, not doctors", BabiesDoNotCallDoctors);
        Test("cooking follows fresh meals, not raw food or survival packs", CookingFollowsFreshMeals);
        Test("bench jobs follow their own bills", BenchJobsFollowTheirBills);
        Test("tasks a mod split off are counted once", SplitTasksAreCountedOnce);
        Test("Job Splitter's jobs take over their tasks", JobSplitterTasksAreCountedOnce);
        Test("the jobs you can switch on in Complex Jobs take over their tasks", OptionalComplexJobsTakeOver);
        Test("tasks for one certain colonist have no main worker", OwnTasksHaveNoMainWorker);
        Test("one job can refuel and rearm", RefuelAndRearmShareAJob);
        Test("a switched-off job takes nothing over", SwitchedOffJobsAreIgnored);
        Test("tasks without a bill count for the job that does them", ExtraTasksCount);
        Test("a task from another mod keeps its job staffed", ModTasksKeepAJob);
        Test("vehicles that need work count for their job", VehiclesCallWorkers);
        Test("fishing and writing from other mods call workers", OtherFishingAndWritingCallWorkers);
        Test("traps to rearm count for their job", TrapsCallWorkers);
        Test("only guests to talk to need a host", GuestsNeedAHost);
        Test("an idle job gets no owner", IdleJobGetsNoOwner);
        Test("every active job gets one Priority 1 owner", EveryActiveJobGetsAnOwner);
        Test("the only capable colonist gets the scarce job", ScarceJobGoesFirst);
        Test("a pinned colonist counts as the owner", PinCountsAsOwner);
        Test("an unavailable owner gets a backup", UnavailableOwnerGetsBackup);
        Test("owners are kept when scores are close", OwnersAreKept);
        Test("a preview does not change who is remembered as owner", PreviewIsForgotten);
        Test("a job keeps its main worker until nothing is waiting", MainWorkerStaysUntilTheJobIsDone);
        Test("simple jobs are not passed around", SimpleJobsAreNotPassedAround);
        Test("blight calls everyone", BlightCallsEveryone);
        Test("a crunch never calls more helpers than there are tasks", CrunchIsCappedByTasks);
        Test("working mechs take the place of helpers", MechsReplaceHelpers);
        Test("a big backlog still calls colonists next to the mechs", MechsDoNotHideABigBacklog);
        Test("mechs that keep up leave one colonist as a backup", MechsLeaveABackup);
        Test("mechs spread over their jobs", MechsSpreadOverTheirJobs);
        Test("mechs keep a job until there is clearly too much", MechsKeepTheJobAWhile);
        Test("mechs never replace colonists in an emergency", MechsDoNotReplaceEmergencyWorkers);
        Test("mechs on a job are named with their number", MechsAreNamed);

        Console.WriteLine(_failed == 0 ? "All tests passed." : $"{_failed} test(s) FAILED.");
        return _failed == 0 ? 0 : 1;
    }

    // --- Profiles ---

    private static void EveryWorkTypeHasAProfile()
    {
        // Left out on purpose: the scheduler never touches Patient and PatientBedRest, and Hunting's rules
        // are written in ColonyNeedFormulas and WorkRoleSolver by name.
        string[] names =
        {
            "Firefighter", "Doctor", "Childcare", "BasicWorker", "Warden", "Handling", "Cooking",
            "Construction", "Growing", "Mining", "PlantCutting", "Smithing", "Tailoring", "Art", "Crafting",
            "Fishing", "Hauling", "Cleaning", "Research", "DarkStudy",
            "FSFTraining", "FSFHarvesting", "FSFDrilling", "FSFDrugs", "FSFMachining", "FSFFabrication",
            "FSFProduction", "FSFTransport", "FSFCremating", "FSFDeliver", "FSFHauling", "FSFScan",
            "FSFDeconstruct", "FSFRefining", "FSFSmelt", "FSFStoneCut", "FSFNurse", "FSFSurgeon", "FSFRepair", "FSFRearming",
            "FSFTaming", "FSFSlaughter", "FSFConvert", "FSFHack", "FSFTeach", "FSFSelfTend", "FSFRescue", "FSFPollution",
            "FSFSnow", "FSFMerge", "FSFPaint", "FSFMechanoids", "FSFPruning", "FSFSmoothing",
            "Surgeon", "Nursing", "Teaching", "Rearming", "Recruiting", "Training", "Taming", "Butchering", "Brewing",
            "Repairing", "Demolishing", "Harvesting", "Drilling", "Fabricating", "Drugs", "Refining", "Stonecutting", "Smelting",
            "Loading", "Mortifying", "Delivering", "Scanning", "Diplomat", "WOR_Driving", "VCEF_Fishing", "VBE_Writing"
        };
        string missing = string.Join(", ", names.Where(name => Profile(name) == null));
        Check(missing.Length == 0, "no profile for " + missing);
    }

    private static void ProfileNamesAreUnique()
    {
        string twice = string.Join(", ", Profiles.GroupBy(p => p.defName).Where(g => g.Count() > 1).Select(g => g.Key));
        Check(twice.Length == 0, "used twice: " + twice);
    }

    // --- Language file ---

    private static void InterfaceTextIsTranslatable()
    {
        string root = RepositoryRoot();
        Dictionary<string, string> texts = LoadTexts();

        var used = new HashSet<string>();
        foreach (string file in Directory.GetFiles(Path.Combine(root, "Source", "AutoWorkScheduler"), "*.cs", SearchOption.AllDirectories))
            foreach (Match match in Regex.Matches(File.ReadAllText(file), "\"(AWS_\\w+)\"(\\.Translate\\(\\))?"))
            {
                string key = match.Groups[1].Value;
                used.Add(key);
                Check(texts.ContainsKey(key), key + " is missing from the language file");
                Check(!match.Groups[2].Success || !texts[key].Contains("{0}"), key + " expects a value but gets none");
            }

        string unused = string.Join(", ", texts.Keys.Where(k => k.StartsWith("AWS_") && !used.Contains(k)));
        Check(used.Count > 0 && unused.Length == 0, "not used by the mod: " + unused);
    }

    private static void TranslationsMatchEnglish()
    {
        static string Values(string text) =>
            string.Join(" ", Regex.Matches(text, "\\{\\d\\}").Select(m => m.Value).Distinct().OrderBy(v => v));

        Dictionary<string, string> english = LoadTexts();
        string[] languages = Directory.GetDirectories(LanguagesFolder()).Select(Path.GetFileName).Where(l => l != "English").ToArray();
        string[] expected = { "ChineseSimplified", "German", "Japanese", "Korean", "Russian", "Spanish", "SpanishLatin" };
        Check(languages.OrderBy(l => l).SequenceEqual(expected), "found " + string.Join(", ", languages));
        foreach (string language in languages)
        {
            Dictionary<string, string> texts = LoadTexts(language);
            foreach (string key in english.Keys.Except(texts.Keys)) Check(false, language + " lacks " + key);
            foreach (string key in texts.Keys.Except(english.Keys)) Check(false, language + " has the unknown " + key);
            foreach (string key in english.Keys.Intersect(texts.Keys))
            {
                Check(!string.IsNullOrWhiteSpace(texts[key]), language + " leaves " + key + " empty");
                Check(Values(texts[key]) == Values(english[key]), language + " uses other values in " + key);
                Check(texts[key].Contains("\\n") == english[key].Contains("\\n"), language + " has other paragraphs in " + key);
            }
        }
    }

    private static void EveryAlertCanBeFound()
    {
        string core = Path.Combine(RepositoryRoot(), "Source", "AutoWorkScheduler", "Core");
        HashSet<string> Keys(string file, string pattern) =>
            Regex.Matches(File.ReadAllText(Path.Combine(core, file)), pattern).Select(m => m.Groups[1].Value).ToHashSet();

        HashSet<string> alerts = Keys("ColonyAlerts.cs", "\"(AWS_Alert\\w+)\"");
        HashSet<string> found = Keys("ColonyAlertFinder.cs", "case \"(AWS_Alert\\w+)\"");
        Check(alerts.Count > 20 && alerts.SetEquals(found), "not in both files: " + string.Join(", ", alerts.Except(found).Union(found.Except(alerts))));
    }

    // --- What changed ---

    private static PriorityChangeLog LogOf(params (int pawn, string job, int from, int to)[] changes)
    {
        var log = new PriorityChangeLog();
        AddPass(log, 100, changes);
        return log;
    }

    private static void AddPass(PriorityChangeLog log, int tick, params (int pawn, string job, int from, int to)[] changes)
    {
        foreach (var (pawn, job, from, to) in changes) log.Add(pawn, Work(job), from, to);
        log.EndPass(tick, id => "P" + id, work => work.defName == "Art" ? new Reason("AWS_WorkNone") : new Reason("AWS_WorkRipe", "40+"));
    }

    private static void ChangesAreGrouped()
    {
        Check(LogOf().Entries.Count == 0, "a pass without changes is listed");
        Check(LogOf((1, "Growing", 5, 6), (1, "Growing", 3, 3), (1, "Growing", 6, 2)).Entries.Count == 0, "small changes are listed");

        IReadOnlyList<PriorityChange> entries = LogOf(
            (1, "Art", 2, 0), (1, "Growing", 4, 1), (2, "Growing", 0, 1), (3, "Growing", 3, 1), (4, "Growing", 3, 1), (5, "Growing", 3, 1),
            (6, "Growing", 0, 4), (7, "Growing", 1, 3), (8, "Art", 0, 1)).Entries;
        Check(string.Join(" ", entries.Select(e => e.Work.defName + e.Kind)) == "GrowingFirst ArtFirst GrowingStarted GrowingNotFirst ArtStopped"
            || string.Join(" ", entries.Select(e => e.Work.defName + e.Kind)) == "ArtFirst GrowingFirst GrowingStarted GrowingNotFirst ArtStopped",
            "wrong entries: " + string.Join(" ", entries.Select(e => e.Work.defName + e.Kind)));

        PriorityChange growing = entries.First(e => e.Work.defName == "Growing" && e.Kind == PriorityChangeKind.First);
        Check(growing.Names == "P1, P2, P3" && growing.More == 2 && growing.Tick == 100, $"wrong names: {growing.Names} and {growing.More} more");
        Check(growing.Amount?.Key == "AWS_WorkRipe", "the amount of work is missing");
        Check(entries.First(e => e.Kind == PriorityChangeKind.Started).More == 0, "one colonist is counted as several");
        Check(entries.First(e => e.Work.defName == "Art" && e.Kind == PriorityChangeKind.First).Amount == null, "someone starts because nothing is waiting");
        Check(entries.First(e => e.Kind == PriorityChangeKind.Stopped).Amount?.Key == "AWS_WorkNone", "someone stops without a reason");

        var log = new PriorityChangeLog();
        log.Add(1, new WorkTypeDef { defName = "HiddenJob", visible = false }, 0, 1);
        log.EndPass(100, id => "P" + id, work => null);
        Check(log.Entries.Count == 0, "a job that is not in the Work tab is listed");
    }

    private static void ChangesStayShort()
    {
        var log = new PriorityChangeLog();
        for (int pass = 1; pass <= 100; pass++) AddPass(log, pass, (pass, "Growing", 0, 1), (pass, "Mining", 1, 0));
        Check(log.Entries.Count == PriorityChangeLog.MaxEntries, "keeps " + log.Entries.Count);
        Check(log.Entries[0].Tick == 100 && log.Entries[0].Names == "P100", "the newest is not first");
        Check(log.Entries[log.Entries.Count - 1].Tick == 100 - (PriorityChangeLog.MaxEntries / 2) + 1, "the oldest were not dropped");

        AddPass(log, 101, Profiles.SelectMany(p => new[] { (1, p.defName, 0, 1), (2, p.defName, 0, 3) }).ToArray());
        Check(log.Entries.Count == PriorityChangeLog.MaxEntries && log.Entries.All(e => e.Tick == 101), "a very large pass is not cut off");
    }

    // --- Weak spots ---

    private static void WeakSpotsAreFound()
    {
        static JobStaffing Job(int capable, float best, float second, string skill = "Cooking", bool waiting = false, string name = "Cooking") => new JobStaffing
        {
            Work = Work(name), Capable = capable, SkillName = skill, BestName = "Ana", BestSkill = best, SecondName = "Bo", SecondSkill = second, WorkIsWaiting = waiting
        };
        string Text(JobStaffing job)
        {
            var reasons = new List<Reason>();
            WeakSpots.Describe(job, reasons);
            return Read(reasons);
        }

        Check(WeakSpots.Judge(Job(0, 0f, 0f)) == WeakSpotKind.Nobody, "a job nobody can do is fine");
        Check(WeakSpots.Judge(Job(1, 15f, 0f)) == WeakSpotKind.OnlyOne, "one capable colonist is enough");
        Check(WeakSpots.Judge(Job(1, 0f, 0f, null)) == WeakSpotKind.OnlyOne, "one hauler is enough");
        Check(WeakSpots.Judge(Job(9, 14f, 3f)) == WeakSpotKind.FarAhead, "14 against 3 is not a weak spot");
        Check(WeakSpots.Judge(Job(9, 4f, 4f)) == WeakSpotKind.LowSkill, "a best skill of 4 is fine");
        Check(WeakSpots.Judge(Job(9, 14f, 8f)) == WeakSpotKind.None, "two good colonists are a weak spot");
        Check(WeakSpots.Judge(Job(9, 20f, 9f)) == WeakSpotKind.None, "a good second colonist is a weak spot");
        Check(WeakSpots.Judge(Job(9, 0f, 0f, null)) == WeakSpotKind.None, "hauling is a weak spot");

        Check(Text(Job(1, 11f, 0f)) == "Only Ana can do this. Cooking 11.", Text(Job(1, 11f, 0f)));
        Check(Text(Job(1, 0f, 0f, null)) == "Only Ana can do this.", Text(Job(1, 0f, 0f, null)));
        JobStaffing learner = Job(9, 14f, 3f);
        learner.Learner = "Cy";
        learner.LearnerSkill = 2f;
        Check(Text(learner) == "Only Ana is good at this, Cooking 14. Next is Bo with 3. Cy (2) has a passion for it and would learn fastest.", Text(learner));

        var jobs = new List<JobStaffing> { Job(9, 4f, 4f, name: "Art"), Job(9, 14f, 8f), Job(0, 0f, 0f, name: "Mining"), Job(1, 5f, 0f, waiting: true, name: "Doctor") };
        WeakSpots.KeepAndSort(jobs);
        Check(string.Join(" ", jobs.Select(j => j.Work.defName)) == "Doctor Mining Art", "wrong order: " + string.Join(" ", jobs.Select(j => j.Work.defName)));
    }

    private static string LanguagesFolder() => Path.Combine(RepositoryRoot(), "Mod", "Common", "Languages");

    private static Dictionary<string, string> LoadTexts() => LoadTexts("English");

    private static Dictionary<string, string> LoadTexts(string language)
    {
        var texts = new Dictionary<string, string>();
        foreach (string file in Directory.GetFiles(Path.Combine(LanguagesFolder(), language, "Keyed"), "*.xml"))
            foreach (XElement entry in XDocument.Load(file).Root.Elements())
                Check(texts.TryAdd(entry.Name.LocalName, entry.Value), entry.Name.LocalName + " is in the language file twice");
        return texts;
    }

    // --- Work tab ---

    private static List<ColonyAlert> Alerts(ColonyMapMetrics m, int colonists = 10)
    {
        var alerts = new List<ColonyAlert>();
        ColonyAlerts.Fill(m, colonists, alerts);
        return alerts;
    }

    private static void AlertsAreSorted()
    {
        Check(Alerts(new ColonyMapMetrics()).Count == 0, "a calm colony has alerts");
        Check(Alerts(new ColonyMapMetrics { HaulableCount = 10, FilthCount = 5, MineCount = 3 }).Count == 0, "normal chores raise alerts");

        // Every counter filled, so every alert shows up at least once here or below.
        var busy = new ColonyMapMetrics();
        foreach (var field in typeof(ColonyMapMetrics).GetFields().Where(f => f.FieldType == typeof(int))) field.SetValue(busy, 500);
        var ripe = new ColonyMapMetrics { RipeCropCount = 5, HasActiveMealBill = true, FreshMealNutrition = 9f, FreshMealCount = 10 };
        List<ColonyAlert> alerts = Alerts(busy);
        Check(alerts[0].Key == "AWS_AlertFires", "fires are not first");
        Check(alerts.FindLastIndex(a => a.Urgent) < alerts.FindIndex(a => !a.Urgent), "a normal alert is listed before an urgent one");

        Dictionary<string, string> texts = LoadTexts();
        var shown = alerts.Concat(Alerts(ripe)).Select(a => a.Key).ToHashSet();
        foreach (string key in shown) Check(texts[key].Contains("{0}"), key + " does not show its count");
        string never = string.Join(", ", texts.Keys.Where(k => k.StartsWith("AWS_Alert") && !k.StartsWith("AWS_Alerts") && !shown.Contains(k)));
        Check(never.Length == 0, "never shown: " + never);
    }

    private static void MealAlertFollowsFreshMeals()
    {
        ColonyAlert? Meal(float fresh, bool bill = true)
        {
            var found = Alerts(new ColonyMapMetrics { FreshMealNutrition = fresh, FreshMealCount = 3, HasActiveMealBill = bill }).Where(a => a.Key == "AWS_AlertMealsLow").ToList();
            Check(found.Count <= 1, "the meal alert is listed twice");
            return found.Count == 0 ? null : found[0];
        }
        Check(Meal(3f)?.Urgent == true, "almost no meals is not urgent");
        Check(Meal(9f)?.Urgent == false, "meals for less than a day should be a normal alert");
        Check(Meal(30f) == null, "alert with plenty of meals");
        Check(Meal(0f, bill: false) == null, "alert without a meal bill");
    }

    /// <summary>The sentences as the player reads them. Fails when a text is missing or does not fit its values.</summary>
    private static string Read(List<Reason> reasons)
    {
        var sentences = new List<string>();
        foreach (Reason reason in reasons)
        {
            Check(Texts.Value.TryGetValue(reason.Key, out string text), reason.Key + " is missing from the language file");
            for (int i = 0; i < reason.Values.Length; i++)
            {
                Check(!string.IsNullOrEmpty(reason.Values[i]), reason.Key + " got an empty value");
                text = text.Replace("{" + i + "}", reason.Values[i]);
            }
            Check(!text.Contains('{') && text.EndsWith('.'), "not a whole sentence: " + text);
            sentences.Add(text);
        }
        Check(sentences.Distinct().Count() == sentences.Count, "the same sentence twice: " + string.Join(" ", sentences));
        return string.Join(" ", sentences);
    }

    private static readonly Lazy<Dictionary<string, string>> Texts = new Lazy<Dictionary<string, string>>(LoadTexts);

    private static string AboutColonist(PriorityFacts f)
    {
        var reasons = new List<Reason>();
        PriorityExplainer.ExplainColonist(f, reasons);
        return Read(reasons);
    }

    private static string AboutJob(PriorityFacts f, ColonyMapMetrics m, string job, int colonists = 16)
    {
        var reasons = new List<Reason>();
        PriorityExplainer.ExplainJob(f, m, Work(job), Profile(job)?.sensor ?? NeedSensorKind.Generic, colonists, reasons);
        return Read(reasons);
    }

    private static PriorityFacts Chosen(int priority, RoleAssignmentTag role = RoleAssignmentTag.None) => new PriorityFacts
    {
        AutoOn = true, JobIsManaged = true, Scored = true, Priority = priority, Role = role, Need = 0.6f, Worker = "cook", Learned = 1f
    };

    private static void RestIsExplained()
    {
        string Text(int priority, bool auto = true, bool pinned = false, bool manual = false) =>
            AboutColonist(new PriorityFacts { RestJob = true, AutoOn = auto, Pinned = pinned, ColonistIsManual = manual, Priority = priority });
        Check(Text(1).Contains("goes to bed"), Text(1));
        Check(Text(0).StartsWith("Not assigned"), Text(0));
        Check(Text(3, pinned: true).Contains("pinned this at 3"), Text(3, pinned: true));
        Check(Text(3, auto: false).Contains("Auto is off"), Text(3, auto: false));
        Check(Text(3, manual: true).Contains("yourself"), Text(3, manual: true));
    }

    private static void EveryPriorityIsExplained()
    {
        bool[] both = { false, true };
        foreach (bool auto in both) foreach (bool manual in both) foreach (bool pinned in both) foreach (bool managed in both) foreach (bool scored in both)
        foreach (int priority in new[] { 0, 1, 4 }) foreach (RoleAssignmentTag role in Enum.GetValues<RoleAssignmentTag>())
        foreach (bool flag in both) foreach (float learned in new[] { 0.5f, 1f, 1.5f })
        {
            var f = new PriorityFacts
            {
                AutoOn = auto, ColonistIsManual = manual, Pinned = pinned, JobIsManaged = managed, Scored = scored, Priority = priority, Role = role, Learned = learned,
                Worker = "cook", OtherMainWorkers = flag ? "Hinton" : null, EarlierJobs = flag ? "mining" : null, EarlierMore = priority, FullListOf = flag ? 8 : 0,
                UrgentJob = flag ? "cooking" : null, ProtectedJob = "art", ChildJob = flag, Importance = flag ? 2f : 1.5f, NormalImportance = 1.5f
            };
            string colonist = AboutColonist(f);
            string job = AboutJob(f, new ColonyMapMetrics(), "Cooking");
            Check(job.Length > 0 == managed, "the job line is wrong for: " + job);
            // Without a skill or role, the job line has to be enough.
            Check(colonist.Length > 0 || f.ChosenByAuto, "nothing said about the colonist");
            Check(f.ChosenByAuto || !(colonist + job).Contains("Lower"), "Auto's reasons given for a number it did not choose");
        }
    }

    private static void SkillIsGivenAsNumbers()
    {
        void Same(string actual, string expected) => Check(actual == expected, $"\"{actual}\" instead of \"{expected}\"");

        PriorityFacts best = Chosen(1, RoleAssignmentTag.CoverageOwner);
        best.SkillName = "Cooking"; best.Skill = 20f; best.SkillRank = 1; best.SkilledCount = 16;
        Same(AboutColonist(best), "Main cook. Cooking 20, best of 16 colonists.");

        PriorityFacts other = Chosen(3);
        other.SkillName = "Cooking"; other.Skill = 7.5f; other.SkillRank = 4; other.SkilledCount = 16;
        other.OtherMainWorkers = "Hinton"; other.BestName = "Hinton"; other.BestSkill = 20f;
        other.EarlierJobs = "mining, hauling"; other.EarlierMore = 2;
        Same(AboutColonist(other), "Main cook: Hinton. Cooking 7.5, number 4 of 16 colonists. Best is Hinton (20). Does these first: mining, hauling and 2 more.");

        other.OtherMainWorkers = null; other.BestState = BestColonistState.MainElsewhere; other.BestJob = "doctor"; other.EarlierJobs = null;
        Same(AboutColonist(other), "Cooking 7.5, number 4 of 16 colonists. Best is Hinton (20), who is the main doctor.");
    }

    private static void EveryNeedIsExplained()
    {
        // These only say that something exists. Nobody has to do anything about it.
        string[] notWork = { "TotalRefuelableCount", "TotalTurretRefuelableCount", "ColonistBuildingCount" };
        string[] jobs = Profiles.Where(p => p.workTypeDefName != null).Select(p => p.workTypeDefName).Append("Hunting").Distinct().ToArray();
        var texts = new HashSet<string>();
        foreach (bool split in new[] { false, true })
        foreach (var field in typeof(ColonyMapMetrics).GetFields().Where(f => !f.IsLiteral && (f.FieldType == typeof(int) || f.FieldType == typeof(bool))))
        {
            ColonyMapMetrics Colony(bool filled)
            {
                var m = new ColonyMapMetrics { EdibleNutrition = 500f, HasGrowingZone = true };
                if (split) m.Splits = WorkSplits.From(Profiles);
                if (!filled) return m;
                field.SetValue(m, field.FieldType == typeof(int) ? 9 : (object)true);
                // The scan always fills both.
                if (field.Name == "ThreatenedRipeCropCount") m.RipeCropCount = 9;
                return m;
            }
            foreach (string job in jobs)
            {
                float idle = Need(Colony(false), job, 16);
                float busy = Need(Colony(true), job, 16);
                if (busy <= idle + 0.001f || notWork.Contains(field.Name)) continue;

                PriorityFacts f = Chosen(1);
                f.Need = busy;
                string text = AboutJob(f, Colony(true), job);
                Check(!text.StartsWith("Nothing") && !text.StartsWith("Auto cannot"), $"{field.Name} raises {job}, but the player reads: {text}");
                Check(field.FieldType == typeof(bool) || text.Any(char.IsDigit), $"{field.Name} raises {job} without a number: {text}");
                texts.Add(text);
            }
        }
        Check(texts.Count > 40, $"only {texts.Count} different texts");
    }

    private static void AmountsAreReal()
    {
        void Same(string job, ColonyMapMetrics m, string expected)
        {
            PriorityFacts f = Chosen(1);
            f.Need = Need(m, job, 16);
            string actual = AboutJob(f, m, job);
            Check(actual == expected, $"{job}: \"{actual}\" instead of \"{expected}\"");
        }

        var larder = new ColonyMapMetrics { EdibleNutrition = 51.2f, FreshMealNutrition = 9f, FreshMealCount = 10, HasActiveMealBill = true };
        larder.ActiveBenchesByWork[Work("Cooking")] = 2;
        Same("Cooking", larder, "Only 10 fresh meals left for 16 colonists. All food lasts 2 days. Work tables with bills to do: 2.");
        larder.FreshMealNutrition = 45f; larder.FreshMealCount = 50;
        Same("Cooking", larder, "Fresh meals: 50 for 16 colonists. All food lasts 2 days. Work tables with bills to do: 2.");

        Same("Growing", new ColonyMapMetrics { HasGrowingZone = true, RipeCropCount = 24 }, "Ripe crops: 24.");
        Same("Growing", new ColonyMapMetrics { HasGrowingZone = true, RipeCropCount = ColonyMapMetrics.MaxRipeCropCap }, "Ripe crops: 40+.");
        Same("Mining", new ColonyMapMetrics(), "Nothing is waiting right now.");
        Same("Diplomat", new ColonyMapMetrics { GuestsToTalkToCount = 3 }, "Guests to talk to: 3.");
        Same("Taming", new ColonyMapMetrics { TameCount = 2, ColonyAnimalCount = 9 }, "Animals to tame: 2.");
        Same("Rearming", new ColonyMapMetrics { RefuelNeededCount = 2, RearmNeededCount = 1 }, "Low on fuel: 2. Turrets low on ammo: 1.");
        Same("Firefighter", new ColonyMapMetrics(), "Nothing is waiting, but someone stays ready.");
        Check(Alerts(new ColonyMapMetrics { RipeCropCount = 40 })[0].Shown == "40+", "the alert shows a limit as an exact number");
    }

    private static void ImportanceIsOnlyMentionedWhenItDiffers()
    {
        string Text(float importance)
        {
            PriorityFacts f = Chosen(4);
            f.Importance = importance; f.NormalImportance = 1.7f;
            return AboutJob(f, new ColonyMapMetrics { HasGrowingZone = true, RipeCropCount = 24 }, "Growing");
        }
        Check(Text(2f).Contains("2 (normally 1.7)"), "a changed importance is not mentioned: " + Text(2f));
        foreach (float same in new[] { 1.7f, 1.7000001f, 1.699f })
            Check(!Text(same).Contains("normally"), "an unchanged importance is mentioned: " + Text(same));
    }

    private static void SafeColorsGetDarker()
    {
        for (int lowest = 4; lowest <= 9; lowest++)
        {
            float previous = float.MaxValue;
            for (int priority = 1; priority <= lowest; priority++)
            {
                (float r, float g, float b) = PriorityColors.ColorSafe(priority, lowest);
                float light = (0.2126f * r) + (0.7152f * g) + (0.0722f * b);
                Check(light < previous, $"{priority} of {lowest} is not darker than the number before it");
                Check(light > 0.45f, $"{priority} of {lowest} is too dark to read");
                previous = light;
            }
        }
    }

    // --- Settings ---

    private static void UpdateSpeedIsRecognized()
    {
        foreach (UpdateSpeed speed in UpdateSpeed.All)
            Check(UpdateSpeed.Find(speed.RecalcTicks, speed.EmergencyTicks, speed.Margin) == speed, speed.LabelKey + " is not recognized");
        Check(UpdateSpeed.Find(750, 90, 1.25f) == null, "custom values shown as a preset");
    }

    private static string RepositoryRoot([CallerFilePath] string thisFile = null) =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(thisFile), "..", ".."));

    // --- Needs ---

    private static void IdleJobsReportNoNeed()
    {
        var empty = new ColonyMapMetrics();
        foreach (string name in new[]
        {
            "Handling", "Smithing", "Tailoring", "Art", "Crafting", "Fishing", "DarkStudy", "Mining", "Hunting", "Warden",
            "FSFTaming", "FSFSlaughter", "FSFConvert", "FSFHack", "FSFTeach", "FSFSelfTend", "FSFPollution",
            "FSFSnow", "FSFMerge", "FSFPaint", "FSFMechanoids", "FSFPruning", "FSFSmoothing",
            "FSFHarvesting", "FSFDrilling", "FSFDrugs", "FSFMachining", "FSFFabrication", "FSFCremating", "FSFDeliver", "FSFHauling", "FSFScan",
            "Surgeon", "Teaching", "Rearming", "Recruiting", "Training", "Taming", "Butchering", "Brewing", "Demolishing", "Harvesting",
            "Drilling", "Fabricating", "Drugs", "Refining", "Stonecutting", "Smelting", "Mortifying", "Delivering", "Scanning", "Diplomat", "WOR_Driving", "VCEF_Fishing", "VBE_Writing"
        })
        {
            Check(Need(empty, name) < CoverageThreshold, $"{name} reports {Need(empty, name)}");
        }
    }

    private static void LooseAnimalsRaiseHandling()
    {
        Check(Need(new ColonyMapMetrics { ColonyAnimalCount = 5 }, "Handling") < Crunch, "calm animals caused a crunch");
        Check(Need(new ColonyMapMetrics { ColonyAnimalCount = 5, RoamingAnimalCount = 1 }, "Handling") >= Crunch, "loose animal ignored");
    }

    private static void BabiesDoNotCallDoctors()
    {
        var nursery = new ColonyMapMetrics { BabyCount = 3, HungryBabyCount = 2 };
        foreach (string job in new[] { "Doctor", "FSFNurse" })
            Check(Need(nursery, job) == Need(new ColonyMapMetrics(), job), "babies raise " + job);
        Check(Need(nursery, "Childcare") >= Crunch, "hungry babies ignored");
        Check(Need(new ColonyMapMetrics { RescueCount = 1 }, "Doctor") >= Crunch, "a downed colonist is ignored");
    }

    private static void CookingFollowsFreshMeals()
    {
        // 16 colonists with plenty of raw food, 16 survival packs and two stoves with bills waiting.
        ColonyMapMetrics Larder(float freshMeals, bool mealBill = true)
        {
            var m = new ColonyMapMetrics { EdibleNutrition = 2000f, PackedMealNutrition = 14.4f, FreshMealNutrition = freshMeals, HasActiveMealBill = mealBill };
            m.ActiveBenchesByWork[Work("Cooking")] = 2;
            return m;
        }
        int Cooks(float freshMeals)
        {
            var c = new Colony(16, Larder(freshMeals)).Everyone("Cooking", 0.9f, Need(Larder(freshMeals), "Cooking", 16));
            c.Solve();
            return c.Workers("Cooking").Count;
        }

        Check(Need(Larder(3f), "Cooking", 16) >= Crunch, "almost no meals is not a crunch");
        Check(Need(Larder(9f), "Cooking", 16) >= 0.90f, "ten meals for 16 colonists looks fine");
        Check(Need(Larder(9f), "Cooking", 16) < Crunch, "ten meals is already a crunch");
        Check(Cooks(9f) == 2 && Cooks(30f) == 2, "no second cook while meals are short");
        Check(Cooks(60f) == 1, "a second cook with plenty of meals");
        Check(Need(Larder(0f, mealBill: false), "Cooking", 16) < 0.65f, "a survival pack bill looks like a meal shortage");

        var onlyPacks = new ColonyMapMetrics { EdibleNutrition = 60f, PackedMealNutrition = 60f, HasActiveMealBill = true };
        Check(Need(onlyPacks, "Cooking", 16) < 0.65f, "survival packs were counted as raw food");
    }

    private static void BenchJobsFollowTheirBills()
    {
        var m = new ColonyMapMetrics();
        m.ActiveBenchesByWork[Work("Smithing")] = 1;
        m.AddExtraTask(Work("Art"));
        Check(Need(m, "Smithing") >= CoverageThreshold, "smithing bill ignored");
        Check(Need(m, "Art") >= CoverageThreshold, "painting order ignored");
        Check(Need(m, "Tailoring") < CoverageThreshold, "tailoring has no bills");
    }

    private static void SplitTasksAreCountedOnce()
    {
        var m = new ColonyMapMetrics { HasGrowingZone = true, RipeCropCount = 30, ActiveDeepDrillCount = 2, HaulableCount = 200 };
        Check(Need(m, "Growing") >= Crunch, "growers must harvest when nothing is split off");
        Check(Need(m, "Mining") > 0f, "miners must drill when nothing is split off");
        Check(Need(m, "Hauling") >= Crunch, "haulers must haul when nothing is split off");

        m.Splits = WorkSplits.From(new[] { Profile("FSFHarvesting"), Profile("FSFDrilling"), Profile("FSFHauling") });
        Check(Need(m, "Growing") < Crunch && Need(m, "FSFHarvesting") >= Crunch, "harvest belongs to FSFHarvesting");
        Check(Need(m, "Mining") == 0f && Need(m, "FSFDrilling") > 0f, "drills belong to FSFDrilling");
        Check(Need(m, "Hauling") < Crunch && Need(m, "FSFHauling") >= Crunch, "hauling belongs to FSFHauling");
    }

    private static WorkSplits SplitsFor(params string[] jobs) => WorkSplits.From(jobs.Select(Profile));

    private static void JobSplitterTasksAreCountedOnce()
    {
        var m = new ColonyMapMetrics { ColonyAnimalCount = 5, TameCount = 5, PrisonerCount = 2, ChildCount = 2 };
        float calm = Need(new ColonyMapMetrics { ColonyAnimalCount = 5 }, "Handling");
        Check(Need(m, "Handling") > calm, "handlers must tame when nothing is split off");
        Check(Need(m, "Childcare") >= CoverageThreshold, "childcarers must teach when nothing is split off");

        // Players can switch each job off, so training must not take taming with it.
        m.Splits = SplitsFor("Training");
        Check(Need(m, "Handling") > calm, "nobody tames when only Training is split off");
        Check(Need(m, "Training") == Need(new ColonyMapMetrics { ColonyAnimalCount = 5 }, "Training"), "tame orders raise Training");

        m.Splits = SplitsFor("Training", "Taming", "Teaching", "Recruiting");
        Check(Need(m, "Handling") == calm && Need(m, "Taming") > calm, "tame orders belong to Taming");
        // The game lets only colonists with Childcare teach, even when another job gives the lessons.
        Check(Need(m, "Childcare") >= CoverageThreshold && Need(m, "Teaching") >= CoverageThreshold, "children need a teacher who also has Childcare");
        Check(Need(m, "Recruiting") >= CoverageThreshold && Need(m, "Warden") >= CoverageThreshold, "prisoners need a recruiter and a warden");
    }

    private static void OptionalComplexJobsTakeOver()
    {
        var m = new ColonyMapMetrics { ColonyAnimalCount = 5, TameCount = 5, ConstructionTaskCount = 30, SmoothAndRemoveFloorCount = 30, SmoothCount = 24 };
        float training = Need(new ColonyMapMetrics { ColonyAnimalCount = 5 }, "FSFTraining");
        Check(Need(m, "FSFTraining") > training, "trainers must tame when taming is not split off");
        Check(m.BuilderTaskCount == 30, "builders must smooth when nothing is split off");

        m.Splits = SplitsFor("FSFTraining", "FSFTaming", "FSFSmoothing");
        Check(Need(m, "FSFTraining") == training && Need(m, "FSFTaming") > training, "tame orders belong to FSFTaming");
        Check(m.BuilderTaskCount == 6 && Need(m, "FSFSmoothing") >= CoverageThreshold, "smoothing belongs to FSFSmoothing");

        foreach (string job in new[] { "FSFSlaughter", "FSFConvert", "FSFHack", "FSFMerge", "FSFPaint", "FSFMechanoids" })
        {
            m.AddExtraTask(Work(job));
            Check(Need(m, job) >= CoverageThreshold && Need(m, job) < Crunch, $"{job} reports {Need(m, job)}");
        }
        foreach (string job in new[] { "FSFSnow", "FSFPollution" })
        {
            m.CellsByWork[Work(job)] = 1;
            Check(Need(m, job) >= CoverageThreshold && Need(m, job) < Crunch, $"{job} reports {Need(m, job)}");
            Check(AboutJob(Chosen(3), m, job) == "Cells to clear: 1.", AboutJob(Chosen(3), m, job));
        }
        for (int i = 0; i < 9; i++) m.AddExtraTask(Work("FSFMerge"));
        Check(Need(m, "FSFMerge") < 0.6f, "a full store calls helpers to merge stacks");
        Check(AboutJob(Chosen(3), m, "FSFMerge") == "Tasks waiting: 10+.", AboutJob(Chosen(3), m, "FSFMerge"));
        Check(AboutJob(Chosen(3), m, "FSFSlaughter") == "Tasks waiting: 1.", AboutJob(Chosen(3), m, "FSFSlaughter"));

        Check(Need(new ColonyMapMetrics(), "FSFRescue") >= CoverageThreshold, "nobody stands by to rescue");
        Check(Need(new ColonyMapMetrics { RescueCount = 1 }, "FSFRescue") >= Crunch, "a downed colonist is ignored");
    }

    private static void OwnTasksHaveNoMainWorker()
    {
        var m = new ColonyMapMetrics();
        foreach (string job in new[] { "FSFSelfTend", "FSFPruning" })
        {
            m.OwnTasks[new WorkCellKey(1, Work(job))] = "AWS_WhyOwnTend";
            Check(Need(m, job) == 0f, job + " asks for a main worker");
            Check(AboutJob(Chosen(3), m, job).StartsWith("Only certain colonists"), AboutJob(Chosen(3), m, job));
        }
        var reasons = new List<Reason>();
        PriorityFacts f = Chosen(1);
        f.OwnTask = "AWS_WhyOwnTend";
        PriorityExplainer.ExplainColonist(f, reasons);
        Check(reasons.Any(r => r.Key == "AWS_WhyOwnTend"), "the colonist is not told why");
    }

    private static void RefuelAndRearmShareAJob()
    {
        var fuel = new ColonyMapMetrics { CriticalRefuelCount = 1, RefuelNeededCount = 1, Splits = SplitsFor("Rearming") };
        var ammo = new ColonyMapMetrics { CriticalRearmCount = 1, RearmNeededCount = 1, Splits = SplitsFor("Rearming") };
        foreach (ColonyMapMetrics m in new[] { fuel, ammo })
        {
            Check(Need(m, "Rearming") >= Crunch, "an empty building is ignored");
            Check(Need(m, "Hauling") == 0f, "haulers are called as well");
        }
        // With Complex Jobs, refueling and rearming are two jobs.
        Check(Need(fuel, "FSFRearming") < Crunch, "FSFRearming refuels");

        var c = new Colony(12);
        c.Metrics.CriticalRefuelCount = 1;
        c.Metrics.CriticalRearmCount = 2;
        c.Everyone("Rearming", 0.9f, Need(c.Metrics, "Rearming", 12));
        c.Solve();
        Check(c.Owners("Rearming").Count == 3, $"{c.Owners("Rearming").Count} colonists for 3 empty buildings");
    }

    private static void SwitchedOffJobsAreIgnored()
    {
        // Job Splitter keeps the jobs you switch off, but hides them and gives their tasks back.
        var off = new WorkTypeDef { defName = "Harvesting", visible = false };
        var on = new WorkTypeDef { defName = "Harvesting" };
        var hiddenWithTasks = new WorkTypeDef { defName = "Harvesting", visible = false };
        hiddenWithTasks.workGiversByPriority.Add(new WorkGiverDef());
        Check(WorkSplits.IsSwitchedOff(off), "a hidden job without tasks counts as a job");
        Check(!WorkSplits.IsSwitchedOff(on) && !WorkSplits.IsSwitchedOff(hiddenWithTasks), "a real job is ignored");

        // With Complex Jobs and Job Splitter together, one takes the other's tasks and leaves empty jobs in the Work tab.
        var emptied = new WorkTypeDef { defName = "FSFHarvesting" };
        Check(WorkSplits.IsSwitchedOff(emptied, Profile("FSFHarvesting")), "colonists get a job without tasks");
        Check(!WorkSplits.IsSwitchedOff(hiddenWithTasks, Profile("Harvesting")), "a job with tasks is ignored");
        // A job Auto cannot count may work without the usual tasks.
        Check(!WorkSplits.IsSwitchedOff(new WorkTypeDef { defName = "SomeModJob" }), "an unknown job is ignored");

        WorkSplits Splits(WorkTypeDef work) => WorkSplits.From(new Dictionary<WorkTypeDef, WorkScheduleProfileDef> { [work] = Profile("Harvesting") });
        Check(!Splits(off).Harvesting, "nobody harvests");
        Check(!Splits(on).Harvesting && Splits(hiddenWithTasks).Harvesting, "the harvest is counted twice");
    }

    private static void ExtraTasksCount()
    {
        foreach (string job in new[] { "Butchering", "Hauling", "FSFHauling" })
        {
            var m = new ColonyMapMetrics();
            m.AddExtraTask(Work(job));
            m.AddExtraTask(Work(job));
            Check(Need(m, job) >= CoverageThreshold, job + " ignores its other tasks");
            PriorityFacts f = Chosen(1);
            f.Need = Need(m, job);
            Check(AboutJob(f, m, job) == "Other tasks waiting: 2.", job + ": " + AboutJob(f, m, job));
        }
    }

    private static void ModTasksKeepAJob()
    {
        foreach (string job in new[] { "Construction", "Art", "PlantCutting", "Hunting", "Hauling" })
        {
            var m = new ColonyMapMetrics();
            m.AddModTask(Work(job), "repair vehicles", true);
            float need = Need(m, job);
            Check(need >= CoverageThreshold && need < 0.6f, $"{job} has a need of {need} for one task from a mod");
            Check(Need(m, "Mining") == 0f, "the task counts for another job too");
            PriorityFacts f = Chosen(1);
            f.Need = need;
            string text = AboutJob(f, m, job);
            Check(text.StartsWith("A task from another mod is waiting: repair vehicles."), job + ": " + text);
        }

        var busy = new ColonyMapMetrics { ConstructionTaskCount = 60 };
        float before = Need(busy, "Construction");
        busy.AddModTask(Work("Construction"), "repair vehicles", true);
        Check(Need(busy, "Construction") == before, "a task from a mod changes a job that is busy anyway");

        var mixed = new ColonyMapMetrics();
        mixed.AddModTask(Work("Hauling"), "for mechs too", true);
        mixed.AddModTask(Work("Hauling"), "for colonists", false);
        mixed.AddModTask(Work("Hauling"), "for mechs as well", true);
        mixed.MechsByWork[Work("Hauling")] = 3;
        Check(!MechCoverage.Covers(mixed, Work("Hauling"), NeedSensorKind.Hauling), "mechs cover a task they cannot do");
        mixed.Reset();
        Check(mixed.ModTasksByWork.Count == 0 && Need(mixed, "Construction") == 0f, "tasks from mods stay after they are done");
    }

    private static void VehiclesCallWorkers()
    {
        foreach (string job in new[] { "Construction", "FSFRepair", "FSFTransport", "Hauling", "WOR_Driving" })
        {
            var m = new ColonyMapMetrics();
            m.AddVehicleTask(Work(job));
            float one = Need(m, job);
            Check(one >= CoverageThreshold && one < 0.6f, $"{job} has a need of {one} for one vehicle");
            for (int i = 0; i < 3; i++) m.AddVehicleTask(Work(job));
            Check(Need(m, job) >= 0.6f && Need(m, job) < 1.05f, $"{job} has a need of {Need(m, job)} for four vehicles");
            Check(Need(m, "Mining") == 0f, "vehicles count for another job too");
            PriorityFacts f = Chosen(1);
            f.Need = Need(m, job);
            string text = AboutJob(f, m, job);
            Check(text.StartsWith("Vehicles waiting: 4.") && !text.Contains("cannot count"), job + ": " + text);
            m.Reset();
            Check(Need(m, "Construction") == 0f && Need(m, "WOR_Driving") == 0f, "vehicles stay after they are done");
        }

        PriorityFacts idle = Chosen(1);
        idle.Need = 0f;
        Check(AboutJob(idle, new ColonyMapMetrics(), "WOR_Driving").StartsWith("Nothing is waiting"), AboutJob(idle, new ColonyMapMetrics(), "WOR_Driving"));

        var busy = new ColonyMapMetrics { ConstructionTaskCount = 60 };
        float before = Need(busy, "Construction");
        busy.AddVehicleTask(Work("Construction"));
        Check(Need(busy, "Construction") == before, "one vehicle changes a job that is busy anyway");

        var mechs = new ColonyMapMetrics();
        mechs.AddVehicleTask(Work("Hauling"));
        mechs.MechsByWork[Work("Hauling")] = 3;
        Check(!MechCoverage.Covers(mechs, Work("Hauling"), NeedSensorKind.Hauling), "vehicles are left to mechs");

        var many = new ColonyMapMetrics();
        for (int i = 0; i < 9; i++) many.AddVehicleTask(Work("WOR_Driving"));
        var c = new Colony(12, many).Everyone("WOR_Driving", 0.9f, Need(many, "WOR_Driving", 12));
        c.Solve();
        Check(c.Workers("WOR_Driving").Count == 2, $"{c.Workers("WOR_Driving").Count} colonists park vehicles");
    }

    private static void OtherFishingAndWritingCallWorkers()
    {
        var zones = new ColonyMapMetrics { ActiveFishingZoneCount = 1, EdibleNutrition = 500f };
        Check(Need(zones, "VCEF_Fishing") >= CoverageThreshold && Need(zones, "VCEF_Fishing") < 0.6f, "a fishing zone is ignored while there is food");
        Check(Need(zones, "VBE_Writing") == 0f, "fishing calls writers");
        zones.EdibleNutrition = 0f;
        Check(Need(zones, "VCEF_Fishing") == Need(zones, "Fishing") && Need(zones, "VCEF_Fishing") >= 0.6f, "fishing does not matter more without food");

        var bills = new ColonyMapMetrics();
        bills.ActiveBenchesByWork[Work("VBE_Writing")] = 1;
        Check(Need(bills, "VBE_Writing") >= CoverageThreshold, "a book to write is ignored");
        Check(Need(bills, "Art") < CoverageThreshold, "writing calls artists");
    }

    private static void TrapsCallWorkers()
    {
        foreach (string job in new[] { "Construction", "Hauling", "FSFRearming" })
        {
            var m = new ColonyMapMetrics();
            m.AddTrap(Work(job));
            m.AddTrap(Work(job));
            Check(Need(m, job) >= CoverageThreshold && Need(m, job) < Crunch, $"{job} has a need of {Need(m, job)} for two traps");
            Check(Need(m, "Mining") == 0f, "traps count for another job too");
            PriorityFacts f = Chosen(1);
            f.Need = Need(m, job);
            Check(AboutJob(f, m, job).StartsWith("Traps to rearm: 2."), job + ": " + AboutJob(f, m, job));
            m.Reset();
            m.AddTrap(null);
            Check(Need(m, "Construction") == 0f, "traps stay after they are done");
        }
    }

    private static void GuestsNeedAHost()
    {
        var few = new ColonyMapMetrics { GuestsToTalkToCount = 1 };
        var many = new ColonyMapMetrics { GuestsToTalkToCount = 12 };
        Check(Need(new ColonyMapMetrics(), "Diplomat") == 0f, "someone waits for guests all day");
        Check(Need(few, "Diplomat") >= CoverageThreshold && Need(many, "Diplomat") > Need(few, "Diplomat"), "guests are ignored");
        // Like research, talking to guests must not become everyone's best job.
        float Pull(ColonyMapMetrics m, string job) => Need(m, job) * Profile(job).baseWeight;
        var building = new ColonyMapMetrics { ConstructionTaskCount = 6 };
        Check(Pull(many, "Diplomat") < Pull(building, "Construction"), "guests come before building");

        var c = new Colony(12, many).Everyone("Diplomat", 0.9f, Need(many, "Diplomat", 12));
        c.Solve();
        Check(c.Workers("Diplomat").Count == 2, $"{c.Workers("Diplomat").Count} colonists talk to guests");
    }

    // --- Solver ---

    private static void IdleJobGetsNoOwner()
    {
        var c = new Colony(3).Everyone("Art", 1f, need: 0f);
        c.Solve();
        Check(c.Owners("Art").Count == 0, "someone was put on Art");
    }

    private static void EveryActiveJobGetsAnOwner()
    {
        string[] jobs = { "Cooking", "Mining", "Research", "Smithing", "Construction" };
        var c = new Colony(3);
        foreach (string job in jobs) c.Everyone(job, 0.8f, need: 0.5f);
        c.Solve();
        foreach (string job in jobs) Check(c.Owners(job).Count == 1, $"{job} has {c.Owners(job).Count} owners");
    }

    private static void ScarceJobGoesFirst()
    {
        // Colonist 1 is best at both, but is the only one who can do Research.
        var c = new Colony(2).Everyone("Cooking", 0.8f, need: 0.5f);
        c.Candidate("Cooking", 1, 0.9f).Candidate("Research", 1, 0.9f, need: 0.4f);
        c.Solve();
        Check(c.Owners("Research").SequenceEqual(new[] { 1 }), "Research has no owner");
        Check(c.Owners("Cooking").SequenceEqual(new[] { 2 }), "Cooking should go to the free colonist");
    }

    private static void PinCountsAsOwner()
    {
        var c = new Colony(2).Everyone("Cooking", 0.8f, need: 0.5f);
        c.Pins[new WorkCellKey(2, Work("Cooking"))] = 1;
        c.Solve();
        Check(c.Owners("Cooking").Count == 0, "a second owner was added next to the pin");
        Check(c.Solver.GetRoleAssignmentTag(2, Work("Cooking")) == RoleAssignmentTag.Pinned, "pin not recorded");
    }

    private static void UnavailableOwnerGetsBackup()
    {
        var c = new Colony(2);
        c.Candidate("Doctor", 1, 2.0f, need: 0.5f, available: false).Candidate("Doctor", 2, 0.2f, need: 0.5f);
        c.Solve();
        Check(c.Owners("Doctor").Count == 2, "no backup while the doctor is asleep");
    }

    private static void SomebodyAwakeGetsTheJob()
    {
        bool Covered(Colony c, string job, params int[] up) { c.Solve(); return c.Owners(job).Intersect(up).Any(); }
        // The two best are asleep, downed or in a mental break. The third is up.
        foreach (string job in new[] { "Cooking", "Doctor", "Research", "Hauling" })
        {
            var c = new Colony(4);
            c.Candidate(job, 1, 2.0f, available: false).Candidate(job, 2, 1.8f, available: false).Candidate(job, 3, 0.2f).Candidate(job, 4, 1.7f, available: false);
            Check(Covered(c, job, 3), $"{job}: only colonists who are out have the job: {string.Join(", ", c.Owners(job))}");
        }
        // The same when the one who is out is pinned.
        var pinned = new Colony(2).Candidate("Cooking", 1, 2.0f, available: false).Candidate("Cooking", 2, 0.2f);
        pinned.Pins[new WorkCellKey(1, Work("Cooking"))] = 1;
        Check(Covered(pinned, "Cooking", 2), "nobody stands in for a pinned colonist who is out");
        // Everybody out: still a main worker for when they get up.
        var night = new Colony(3);
        for (int id = 1; id <= 3; id++) night.Candidate("Cooking", id, 1f, available: false);
        night.Solve();
        Check(night.Owners("Cooking").Count is 1 or 2, "no main worker while everybody sleeps");
    }

    private static void OwnersAreKept()
    {
        var c = new Colony(2).Candidate("Cooking", 1, 1.00f, need: 0.5f).Candidate("Cooking", 2, 0.98f, need: 0.5f);
        c.Solve();
        c.Candidate("Cooking", 1, 0.98f, need: 0.5f).Candidate("Cooking", 2, 1.00f, need: 0.5f);
        c.Solve();
        Check(c.Owners("Cooking").SequenceEqual(new[] { 1 }), "the job was swapped for a 2% difference");
    }

    private static void PreviewIsForgotten()
    {
        var c = new Colony(2).Candidate("Cooking", 1, 1.00f, need: 0.5f).Candidate("Cooking", 2, 0.98f, need: 0.5f);
        c.Solve(remember: false);
        c.Candidate("Cooking", 1, 0.98f, need: 0.5f).Candidate("Cooking", 2, 1.00f, need: 0.5f);
        c.Solve();
        Check(c.Owners("Cooking").SequenceEqual(new[] { 2 }), "the preview influenced a real pass");
    }

    private static void MainWorkerStaysUntilTheJobIsDone()
    {
        foreach (string job in new[] { "Hauling", "FSFHauling", "Cleaning" })
        {
            var c = new Colony(16);
            int MainWorkers(int waiting, bool remember = true)
            {
                c.Metrics.HaulableCount = c.Metrics.FilthCount = waiting;
                c.Everyone(job, 0.9f, Need(c.Metrics, job, 16)).Solve(remember);
                return c.Owners(job).Count;
            }
            Check(MainWorkers(3) == 0, $"{job}: 3 things already take a colonist");
            MainWorkers(60, remember: false);
            Check(MainWorkers(3) == 0, $"{job}: a preview left a main worker behind");
            Check(MainWorkers(60) >= 1, $"{job}: nobody for 60 things");
            int first = c.Owners(job)[0];
            Check(MainWorkers(3) == 1 && MainWorkers(1) == 1, $"{job}: the main worker leaves while things are still waiting");
            Check(c.Owners(job)[0] == first, $"{job}: someone else took over");
            Check(MainWorkers(0) == 0, $"{job}: someone is kept with nothing to do");
            Check(MainWorkers(3) == 0, $"{job}: a finished job is still remembered");
        }
    }

    private static void SimpleJobsAreNotPassedAround()
    {
        int OwnerAfter(string job, float first, float second, bool firstAwake = true, bool otherJob = false)
        {
            var c = new Colony(2).Candidate(job, 1, 1.00f).Candidate(job, 2, 0.90f);
            c.Solve();
            Check(c.Owners(job).SequenceEqual(new[] { 1 }), job + ": the best one did not start");
            c.Candidate(job, 1, first, available: firstAwake).Candidate(job, 2, second);
            if (otherJob) c.Candidate("Research", 1, 0.9f);
            c.Solve();
            return c.Owners(job)[0];
        }
        foreach (string job in new[] { "Hauling", "FSFHauling", "Cleaning" })
        {
            Check(OwnerAfter(job, 0.80f, 1.00f) == 1, job + ": swapped for someone a little better");
            Check(OwnerAfter(job, 1.00f, 1.00f, otherJob: true) == 1, job + ": swapped because of one other job");
            Check(OwnerAfter(job, 0.50f, 1.00f) == 2, job + ": kept by someone much slower");
            Check(OwnerAfter(job, 1.00f, 1.00f, firstAwake: false) == 2, job + ": kept by someone who is asleep");
        }
        Check(OwnerAfter("Cooking", 0.80f, 1.00f) == 2, "a clearly better cook has to wait");
    }

    private static void BlightCallsEveryone()
    {
        var c = new Colony(6);
        c.Metrics.BlightCount = 10;
        c.Everyone("PlantCutting", 0.05f, Need(c.Metrics, "PlantCutting", 6));
        c.Solve();
        Check(c.Owners("PlantCutting").Count == 6, $"{c.Owners("PlantCutting").Count} of 6");
    }

    private static void CrunchIsCappedByTasks()
    {
        var c = new Colony(12);
        c.Metrics.ColonyAnimalCount = 20;
        c.Metrics.RoamingAnimalCount = 2;
        c.Everyone("Handling", 0.9f, Need(c.Metrics, "Handling", 12));
        c.Solve();
        Check(c.Owners("Handling").Count == 2, $"{c.Owners("Handling").Count} handlers for 2 animals");
    }

    // --- Mechs ---

    private static void MechsReplaceHelpers()
    {
        int Miners(int mechs)
        {
            var c = new Colony(12);
            c.Metrics.MineCount = 40;
            if (mechs > 0) c.Metrics.MechsByWork[Work("Mining")] = mechs;
            c.Everyone("Mining", 0.9f, Need(c.Metrics, "Mining", 12));
            c.Solve();
            Check(c.Owners("Mining").Count >= 1, $"{mechs} mechs leave no main miner");
            return c.Workers("Mining").Count;
        }
        Check(Miners(0) == 5, $"{Miners(0)} miners for 40 tiles without mechs");
        Check(Miners(3) == 2, $"{Miners(3)} miners next to 3 mechs");
        Check(Miners(9) == 1, $"{Miners(9)} miners next to 9 mechs");
    }

    private static void MechsDoNotHideABigBacklog()
    {
        int Haulers(int items, int urgent, int mechs, int fuel = 0)
        {
            var c = new Colony(8);
            c.Metrics.HaulableCount = items;
            c.Metrics.SpoilingHaulCount = urgent;
            c.Metrics.CriticalRefuelCount = fuel;
            if (mechs > 0) c.Metrics.MechsByWork[Work("Hauling")] = mechs;
            c.Everyone("Hauling", 0.9f, MechCoverage.LimitNeed(c.Metrics, Work("Hauling"), NeedSensorKind.Hauling, Need(c.Metrics, "Hauling", 8)));
            c.Solve();
            return c.Workers("Hauling").Count;
        }
        Check(Haulers(60, 0, 0) >= 4, $"{Haulers(60, 0, 0)} haulers for 60 items without mechs");
        Check(Haulers(60, 0, 5) == 1, $"{Haulers(60, 0, 5)} haulers for 60 items next to 5 mechs");
        Check(Haulers(60, 0, 3) == 2, $"{Haulers(60, 0, 3)} haulers for 60 items next to 3 mechs");
        Check(Haulers(300, 0, 5) == Haulers(300, 0, 0), "5 mechs hide 300 items");
        Check(Haulers(10, 10, 1) >= 4, $"{Haulers(10, 10, 1)} haulers for 10 spoiling items next to 1 mech");
        Check(Haulers(10, 10, 3) == 1, $"{Haulers(10, 10, 3)} haulers for 10 spoiling items next to 3 mechs");
        Check(Haulers(10, 0, 5, fuel: 3) >= 3, "mechs hide empty generators");
    }

    private static void MechsLeaveABackup()
    {
        foreach (string job in new[] { "Cleaning", "Hauling" })
        {
            Colony Solved(int mechs, bool barrels = false)
            {
                var c = new Colony(6);
                c.Metrics.FilthCount = c.Metrics.HaulableCount = 20;
                c.Metrics.MechsByWork[Work(job)] = mechs;
                if (barrels) c.Metrics.AddExtraTask(Work(job));
                float need = MechCoverage.LimitNeed(c.Metrics, Work(job), Profile(job).sensor, Need(c.Metrics, job, 6));
                c.Everyone(job, 0.9f, need).Solve();
                return c;
            }
            Colony covered = Solved(2);
            Check(covered.Owners(job).Count == 0, $"{job}: a colonist has Priority 1 although mechs keep up");
            Check(covered.Workers(job).Count == 1, $"{job}: {covered.Workers(job).Count} backups");
            Check(covered.Solver.IsForcedP2(new WorkCellKey(covered.Workers(job)[0], Work(job))), $"{job}: the backup has no fixed priority");
            Check(Solved(1).Owners(job).Count == 1, $"{job}: one mech is not enough for 20, but nobody has Priority 1");
            Check(Solved(0).Owners(job).Count == 1, $"{job}: nobody has Priority 1 without mechs");
        }
        // Mechs cannot empty fermenting barrels.
        var m = new ColonyMapMetrics { HaulableCount = 5 };
        m.MechsByWork[Work("Hauling")] = 4;
        Check(MechCoverage.Covers(m, Work("Hauling"), NeedSensorKind.Hauling), "4 mechs do not keep up with 5 items");
        m.AddExtraTask(Work("Hauling"));
        Check(!MechCoverage.Covers(m, Work("Hauling"), NeedSensorKind.Hauling), "mechs cover barrels they cannot empty");
        // Skilled jobs always keep a colonist in charge.
        m.MechsByWork[Work("Mining")] = 9;
        Check(!MechCoverage.Covers(m, Work("Mining"), NeedSensorKind.Mining), "mining has no colonist in charge");
    }

    private static void MechsSpreadOverTheirJobs()
    {
        // A lifter with Complex Jobs, in the order the game works through its jobs.
        string[] lifter = { "FSFRearming", "FSFHauling", "Hauling" };
        string Spread(ColonyMapMetrics m, int mechs, params string[] jobs)
        {
            m.Splits = new WorkSplits { Rearming = true, Refueling = true, GeneralHauling = true };
            for (int i = 0; i < mechs; i++)
            {
                WorkTypeDef best = null;
                int bestRank = -1;
                foreach (string job in jobs)
                {
                    int rank = MechCoverage.Rank(m, Work(job), Profile(job).sensor);
                    if (rank <= bestRank) continue;
                    best = Work(job);
                    bestRank = rank;
                }
                m.MechsByWork[best] = m.MechsOn(best) + 1;
            }
            return string.Join(" ", jobs.Select(j => m.MechsOn(Work(j))));
        }

        string spread = Spread(new ColonyMapMetrics { RearmNeededCount = 1, CriticalRearmCount = 1, HaulableCount = 4 }, 3, lifter);
        Check(spread == "1 2 0", "one empty turret and 4 items: " + spread);
        spread = Spread(new ColonyMapMetrics { RearmNeededCount = 5, HaulableCount = 60 }, 3, lifter);
        Check(spread == "3 0 0", "five turrets come first: " + spread);
        spread = Spread(new ColonyMapMetrics { HaulableCount = 60 }, 3, lifter);
        Check(spread == "0 3 0", "only hauling: " + spread);
        spread = Spread(new ColonyMapMetrics(), 3, lifter);
        Check(spread == "0 3 0", "nothing to do, so they stand by to haul: " + spread);
        var bodies = new ColonyMapMetrics { CorpseCount = 15, HaulableCount = 4 };
        bodies.ActiveBenchesByWork[Work("FSFCremating")] = 1;
        spread = Spread(bodies, 3, "FSFCremating", "FSFHauling", "Hauling");
        Check(spread == "1 2 0", "one crematorium keeps one lifter busy: " + spread);
        spread = Spread(new ColonyMapMetrics { CorpseCount = 3, HaulableCount = 4 }, 2, "FSFCremating", "FSFHauling", "Hauling");
        Check(spread == "1 1 0", "bodies to bury: " + spread);
        spread = Spread(new ColonyMapMetrics { PlantCutCount = 30, HasGrowingZone = true, SowableCellCount = 40 }, 2, "PlantCutting", "Growing");
        Check(spread == "2 0", "trees come first: " + spread);
        spread = Spread(new ColonyMapMetrics { PlantCutCount = 3, HasGrowingZone = true, SowableCellCount = 40 }, 2, "PlantCutting", "Growing");
        Check(spread == "1 1", "a few trees and a field: " + spread);
    }

    private static void MechsKeepTheJobAWhile()
    {
        var m = new ColonyMapMetrics();
        bool KeepUp(int filth, int mechs = 1)
        {
            m.Reset();
            m.FilthCount = filth;
            if (mechs > 0) m.MechsByWork[Work("Cleaning")] = mechs;
            MechCoverage.Remember(m, Work("Cleaning"), NeedSensorKind.Cleaning);
            return MechCoverage.Covers(m, Work("Cleaning"), NeedSensorKind.Cleaning);
        }
        Check(!KeepUp(16), "one mech starts to cover 16 dirt");
        Check(KeepUp(15), "one mech does not cover 15 dirt");
        Check(KeepUp(16) && KeepUp(14) && KeepUp(30), "a little more dirt already calls a colonist");
        Check(!KeepUp(31), "one mech keeps 31 dirt");
        Check(!KeepUp(16), "the job goes back to the mech before it has caught up");
        Check(KeepUp(10), "the mech caught up but does not get the job back");
        Check(!KeepUp(10, mechs: 0), "a mech that left still covers the job");
        Check(!KeepUp(16), "a mech that came back is remembered from before");
    }

    private static void MechsDoNotReplaceEmergencyWorkers()
    {
        foreach (string job in new[] { "Doctor", "Firefighter" })
            Check(!MechCoverage.CanStandIn(Profile(job)), job + " can be left to mechs");
        foreach (string job in new[] { "Hauling", "Cleaning", "Mining", "Growing", "PlantCutting", "Construction", "Crafting", "Smithing", "Tailoring", "Cooking", "Research" })
            Check(MechCoverage.CanStandIn(Profile(job)), job + " ignores mechs");

        var c = new Colony(8);
        c.Metrics.BlightCount = 5;
        c.Metrics.MechsByWork[Work("PlantCutting")] = 6;
        c.Everyone("PlantCutting", 0.9f, Need(c.Metrics, "PlantCutting", 8));
        c.Solve();
        Check(c.Workers("PlantCutting").Count == 8, $"{c.Workers("PlantCutting").Count} of 8 fight blight next to mechs");
    }

    private static void MechsAreNamed()
    {
        string Text(int mechs, int filth)
        {
            var m = new ColonyMapMetrics { FilthCount = filth };
            if (mechs > 0) m.MechsByWork[Work("Cleaning")] = mechs;
            var reasons = new List<Reason>();
            PriorityExplainer.ExplainJob(new PriorityFacts { JobIsManaged = true }, m, Work("Cleaning"), NeedSensorKind.Cleaning, 5, reasons);
            return Read(reasons);
        }
        Check(!Text(0, 40).Contains("Mechs"), Text(0, 40));
        Check(Text(2, 40).EndsWith("Mechs on this job: 2."), Text(2, 40));
        Check(Text(3, 40).EndsWith("Mechs on this job: 3, enough to keep up."), Text(3, 40));

        var job = new JobStaffing { Work = Work("Cleaning"), Capable = 1, BestName = "Ana", Mechs = 2 };
        Check(WeakSpots.Judge(job) == WeakSpotKind.None, "a job that mechs also do depends on one colonist");
        job.Capable = 0;
        Check(WeakSpots.Judge(job) == WeakSpotKind.None, "nobody does a job that mechs do");
    }

    // --- Helpers ---

    private sealed class Colony
    {
        public readonly WorkRoleSolver Solver = new WorkRoleSolver();
        public readonly ColonyMapMetrics Metrics;
        public readonly Dictionary<WorkCellKey, int> Pins = new Dictionary<WorkCellKey, int>();
        private readonly Dictionary<WorkTypeDef, List<WorkCandidate>> _candidates = new Dictionary<WorkTypeDef, List<WorkCandidate>>();
        private readonly Dictionary<WorkTypeDef, float> _needs = new Dictionary<WorkTypeDef, float>();
        private readonly int _size;

        public Colony(int size, ColonyMapMetrics metrics = null)
        {
            _size = size;
            Metrics = metrics ?? new ColonyMapMetrics();
        }

        public Colony Everyone(string job, float score, float need)
        {
            for (int id = 1; id <= _size; id++) Candidate(job, id, score, need);
            return this;
        }

        public Colony Candidate(string job, int id, float score, float need = 0.5f, bool available = true)
        {
            WorkTypeDef work = Work(job);
            if (!_candidates.TryGetValue(work, out List<WorkCandidate> list)) _candidates[work] = list = new List<WorkCandidate>();
            list.RemoveAll(c => c.PawnId == id);
            list.Add(new WorkCandidate(id, available, score, score));
            _needs[work] = need;
            return this;
        }

        public void Solve(bool remember = true)
        {
            Dictionary<WorkTypeDef, WorkScheduleProfileDef> profiles = _candidates.Keys
                .Where(w => Profile(w.defName) != null).ToDictionary(w => w, w => Profile(w.defName));
            Solver.ResetPass();
            Solver.SolveTwoPass(_size, Pins, _candidates, _needs, profiles, Metrics, remember);
            Solver.ApplyDeferredSpecialtyLocks(profiles);
        }

        /// <summary>Owners and helpers.</summary>
        public List<int> Workers(string job) =>
            Enumerable.Range(1, _size).Where(id => Solver.GetRoleAssignmentTag(id, Work(job)) != RoleAssignmentTag.None).ToList();

        public List<int> Owners(string job) =>
            Enumerable.Range(1, _size).Where(id => Solver.IsForcedP1(new WorkCellKey(id, Work(job)))).ToList();
    }

    private static float Need(ColonyMapMetrics m, string job, int colonists = 5) =>
        ColonyNeedFormulas.EvaluateNeed(m, Work(job), Profile(job)?.sensor ?? NeedSensorKind.Generic, colonists);

    private static WorkTypeDef Work(string name)
    {
        if (!Works.TryGetValue(name, out WorkTypeDef work))
            Works[name] = work = new WorkTypeDef { defName = name, labelShort = name, gerundLabel = name, shortHash = (ushort)(Works.Count + 1) };
        return work;
    }

    private static WorkScheduleProfileDef Profile(string job) =>
        Profiles.Find(p => string.Equals(p.workTypeDefName, job, StringComparison.OrdinalIgnoreCase)) ?? Profiles.Find(p => p.Matches(Work(job)));

    // Reads the shipped XML the way the game does: one element per field. Unknown fields or sensors fail here.
    private static List<WorkScheduleProfileDef> LoadProfiles()
    {
        XElement root = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "WorkScheduleProfileDefs.xml")).Root;
        var result = new List<WorkScheduleProfileDef>();
        foreach (XElement def in root.Elements())
        {
            var profile = new WorkScheduleProfileDef();
            foreach (XElement value in def.Elements())
            {
                var field = typeof(WorkScheduleProfileDef).GetField(value.Name.LocalName)
                    ?? throw new InvalidDataException($"{def.Element("defName")?.Value}: unknown field {value.Name.LocalName}");
                field.SetValue(profile, field.FieldType.IsEnum
                    ? Enum.Parse(field.FieldType, value.Value)
                    : Convert.ChangeType(value.Value, field.FieldType, CultureInfo.InvariantCulture));
            }
            result.Add(profile);
        }
        return result;
    }

    private static void Check(bool ok, string problem)
    {
        if (!ok) throw new InvalidOperationException(problem);
    }

    private static void Test(string name, Action body)
    {
        try
        {
            body();
            Console.WriteLine("PASS  " + name);
        }
        catch (Exception e)
        {
            _failed++;
            Console.WriteLine($"FAIL  {name}: {e.Message}");
        }
    }
}
