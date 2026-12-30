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
        Test("waiting for a skilled colonist is explained", WaitingForSkillIsExplained);
        Test("a colonist's skill and rank are given as numbers", SkillIsGivenAsNumbers);
        Test("whatever raises a need is also named with its amount", EveryNeedIsExplained);
        Test("amounts match what a player sees on the map", AmountsAreReal);
        Test("poor sight is explained", PoorSightIsExplained);
        Test("job importance is only mentioned when it differs", ImportanceIsOnlyMentionedWhenItDiffers);
        Test("color-blind friendly numbers get steadily darker", SafeColorsGetDarker);
        Test("a job gets someone who is up when the usual workers are out", SomebodyAwakeGetsTheJob);
        Test("jobs with nothing to do report no need", IdleJobsReportNoNeed);
        Test("loose animals raise Handling to a crunch", LooseAnimalsRaiseHandling);
        Test("babies call childcarers, not doctors", BabiesDoNotCallDoctors);
        Test("cooking follows fresh meals, not raw food or survival packs", CookingFollowsFreshMeals);
        Test("bench jobs follow their own bills", BenchJobsFollowTheirBills);
        Test("a bill to cremate or burn something needs one hauler", HaulBillsNeedOneHauler);
        Test("in a small colony the researcher is kept free of simple work", SmallColonyKeepsItsResearcher);
        Test("only someone who may do what is waiting starts it", OnlySomeCanStart);
        Test("a job goes to someone who may do what is waiting", JobGoesToSomeoneWhoCanStart);
        Test("work that a colonist may not do is explained", CannotStartIsExplained);
        Test("combat practice is only for spare time", PracticeIsForSpareTime);
        Test("tiles to sow count next to ripe crops", SowingCountsNextToRipeCrops);
        Test("ripe crops come before building walls", RipeCropsComeBeforeWalls);
        Test("unfinished crops are saved only when you order it", UnfinishedCropsWaitForAnOrder);
        Test("the mod never places orders on the map", NoOrdersArePlaced);
        Test("tasks a mod split off are counted once", SplitTasksAreCountedOnce);
        Test("Job Splitter's jobs take over their tasks", JobSplitterTasksAreCountedOnce);
        Test("the jobs you can switch on in Complex Jobs take over their tasks", OptionalComplexJobsTakeOver);
        Test("tasks for one certain colonist have no main worker", OwnTasksHaveNoMainWorker);
        Test("a bill for slaves goes to a slave", SlaveBillGoesToASlave);
        Test("one job can refuel and rearm", RefuelAndRearmShareAJob);
        Test("a switched-off job takes nothing over", SwitchedOffJobsAreIgnored);
        Test("tasks without a bill count for the job that does them", ExtraTasksCount);
        Test("a task from another mod keeps its job staffed", ModTasksKeepAJob);
        Test("vehicles that need work count for their job", VehiclesCallWorkers);
        Test("fishing and writing from other mods call workers", OtherFishingAndWritingCallWorkers);
        Test("traps to rearm count for their job", TrapsCallWorkers);
        Test("entities to suppress count for their job", EntitiesCallWorkers);
        Test("every entity to suppress gets its own worker", OneWorkerPerEntity);
        Test("other tasks in Dark Study call a worker", OtherTasksCountForDarkStudy);
        Test("work for mechanitors is told apart from work for anyone", MechanitorWorkIsKnown);
        Test("only guests to talk to need a host", GuestsNeedAHost);
        Test("an idle job gets no owner", IdleJobGetsNoOwner);
        Test("every active job gets one Priority 1 owner", EveryActiveJobGetsAnOwner);
        Test("the only capable colonist gets the scarce job", ScarceJobGoesFirst);
        Test("a job without its own rule does not use up its worker", UnknownJobsAreNoLoad);
        Test("jobs without their own rule go to different colonists", UnknownJobsAreSpread);
        Test("a pinned colonist counts as the owner", PinCountsAsOwner);
        Test("a colonist you set yourself counts as the owner", HandSetCountsAsOwner);
        Test("somebody stands in while a colonist you set yourself is out", HandSetAwayGetsAStandIn);
        Test("a stand-in can stop once a main worker is up again", StandInsKnowWhenToStop);
        Test("a lowered job waits an hour before it goes back to 1", LoweredJobsWaitAnHour);
        Test("the hour of waiting is explained", LoweredForAnHourIsExplained);
        Test("doctors who are not called keep their number", UncalledDoctorsKeepTheirNumber);
        Test("a colonist you set yourself counts for two jobs at most", HandSetCountsForTwoJobs);
        Test("a job without its own rule is not one of those two", HandSetGenericTakesNoSlot);
        Test("a job without its own rule needs time left to count", HandSetGenericNeedsTime);
        Test("a job with next to no work is not one of those two", HandSetNeedsEnoughWork);
        Test("a colonist you set yourself never replaces emergency workers", HandSetNeverReplacesEmergencyWorkers);
        Test("a colonist you set yourself takes nobody away from a crunch", HandSetDoesNotShrinkACrunch);
        Test("quality work waits for a skilled colonist you set yourself", QualityWorkWaitsForHandSet);
        Test("quality work waits for Auto's skilled colonist while yours is out", QualityWorkWaitsNextToHandSet);
        Test("quality work waits for a sleeping colonist while a pinned one is sick", QualityWorkWaitsNextToAPin);
        Test("a colonist you set yourself is named as the main worker", HandSetIsNamed);
        Test("a job at importance 0 goes to the best colonist, without helpers", UnimportantJobsGoToTheBest);
        Test("an inspired colonist goes first while their inspiration has work", InspiredGoesFirst);
        Test("somebody stands in while an inspired colonist sleeps", InspiredSleeperGetsAStandIn);
        Test("the earlier main worker is back after an inspiration", InspirationEnds);
        Test("an inspiration and urgent work go together", InspiredAndUrgentWork);
        Test("an inspired doctor is alone while nobody is in danger", InspiredDoctorIsAloneWhileCalm);
        Test("an inspiration is named as the reason", InspirationIsNamed);
        Test("an unavailable owner gets a backup", UnavailableOwnerGetsBackup);
        Test("quality work waits for a skilled colonist who is back soon", QualityWorkWaitsForSkill);
        Test("nobody waits for someone who may not do the waiting bill", NobodyWaitsForSomeoneShutOut);
        Test("a skilled colonist with other main jobs keeps quality work while asleep", BusySleeperKeepsQualityWork);
        Test("quality work waits for the second best while the best one is away for long", QualityWorkWaitsForTheSecondBest);
        Test("a stand-in is not sent away for someone too busy for the job", StandInStaysWhenTheSecondBestIsBusy);
        Test("quality work waits for the skill of its worker, not of someone too busy", TheWorkerSetsTheSkillToWaitFor);
        Test("any cook will do when food is short", AnyCookWillDoWhenFoodIsShort);
        Test("owners are kept when scores are close", OwnersAreKept);
        Test("a preview does not change who is remembered as owner", PreviewIsForgotten);
        Test("a job keeps its main worker until nothing is waiting", MainWorkerStaysUntilTheJobIsDone);
        Test("simple jobs are not passed around", SimpleJobsAreNotPassedAround);
        Test("patients call as many doctors as they need", DoctorsMatchThePatients);
        Test("poor doctors are called only when somebody is in danger", PoorDoctorsAreCalledInDanger);
        Test("sleeping doctors do not take the places of those who are up", SleepingDoctorsLeaveTheirPlace);
        Test("blight calls everyone", BlightCallsEveryone);
        Test("a crunch never calls more helpers than there are tasks", CrunchIsCappedByTasks);
        Test("working mechs take the place of helpers", MechsReplaceHelpers);
        Test("a big backlog still calls colonists next to the mechs", MechsDoNotHideABigBacklog);
        Test("mechs that keep up leave one colonist as a backup", MechsLeaveABackup);
        Test("mechs spread over their jobs", MechsSpreadOverTheirJobs);
        Test("mechs keep a job until there is clearly too much", MechsKeepTheJobAWhile);
        Test("mechs never replace colonists in an emergency", MechsDoNotReplaceEmergencyWorkers);
        Test("mechs on a job are named with their number", MechsAreNamed);
        Test("mechs and robots take the first job in their own order that has work left", WorkersPickTheirOwnFirstJob);
        Test("robots with many jobs haul only when nothing comes before it", BusyRobotsAreNotHaulers);
        Test("robots are named next to mechs", RobotsAreNamed);
        Test("turrets with a magazine call for ammo at half, and urgently when empty", MagazinesCallForAmmo);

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

    private static void LoweredForAnHourIsExplained()
    {
        const string Text = "Stays at 2 for up to an hour, because urgent work has just ended.";
        string Job(PriorityFacts f) => AboutJob(f, new ColonyMapMetrics(), "Cooking");
        PriorityFacts f = Chosen(2, RoleAssignmentTag.CoverageOwner);
        Check(!Job(f).Contains(Text), "said without a reason");
        f.UrgentJobIsOver = true;
        Check(Job(f).Contains(Text), Job(f));
        f.UrgentJob = "hauling";
        Check(Job(f).Contains("Lower because") && !Job(f).Contains(Text), "two reasons: " + Job(f));
    }

    private static void WaitingForSkillIsExplained()
    {
        PriorityFacts f = Chosen(0);
        f.OtherMainWorkers = "Hinton";
        f.WaitsForSkill = true;
        f.FullListOf = 8;
        string text = AboutColonist(f);
        Check(text == "This work waits for a colonist who is much better at it. Main cook: Hinton.", text);
        // Nothing else moved the number, whatever else is going on.
        f.UrgentJobIsOver = true;
        f.UrgentJob = "hauling";
        f.ProtectedJob = "art";
        f.Learned = 0.5f;
        f.Importance = 2f;
        text = AboutJob(f, new ColonyMapMetrics { HaulableCount = 40 }, "Tailoring");
        Check(text == AboutJob(new PriorityFacts { JobIsManaged = true, Need = f.Need }, new ColonyMapMetrics(), "Tailoring"), "a second reason: " + text);
        // They still have the job until the change is made.
        f.Priority = 3;
        Check(!AboutColonist(f).Contains("waits"), AboutColonist(f));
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

        // The better ones may not do it.
        other.OwnTask = ColonyMapMetrics.SlaveBill; other.BestName = null; other.BestState = BestColonistState.Normal;
        Same(AboutColonist(other), "A waiting bill is set to slaves only. Cooking 7.5, number 4 of 16 colonists.");
    }

    private static void PoorSightIsExplained()
    {
        void Same(PriorityFacts f, string expected) => Check(AboutColonist(f) == expected, $"\"{AboutColonist(f)}\" instead of \"{expected}\"");

        PriorityFacts f = Chosen(3);
        f.SkillName = "Medicine"; f.Skill = 12f; f.SkillRank = 1; f.SkilledCount = 16;
        f.LostSight = 50;
        Same(f, "Medicine 12, best of 16 colonists. Only 50% sight, which makes them worse at this.");
        // Blind.
        f.LostSight = 0;
        Same(f, "Medicine 12, best of 16 colonists. Only 0% sight, which makes them worse at this.");

        f = Chosen(1);
        f.SkillName = "Medicine"; f.Skill = 10f; f.SkillRank = 2; f.SkilledCount = 16;
        f.BestName = "Hinton"; f.BestSkill = 12f; f.BestLostSight = 30; f.BestState = BestColonistState.PoorSight;
        Same(f, "Medicine 10, number 2 of 16 colonists. Best is Hinton (12), but with only 30% sight.");
        f.BestState = BestColonistState.Away;
        Same(f, "Medicine 10, number 2 of 16 colonists. Best is Hinton (12), who cannot work right now.");
    }

    private static void SmallColonyKeepsItsResearcher()
    {
        var m = new ColonyMapMetrics { HasResearchProject = true, HasResearchBench = true };
        float Counts(NeedSensorKind job, float need, int colonists) => ColonyNeedFormulas.NeedOfSpecialist(m, job, need, colonists);
        Check(Counts(NeedSensorKind.Research, 0.42f, 4) == 0.80f, "nobody keeps the researcher of 4 colonists free");
        for (int n = 1; n < 8; n++)
            Check(Counts(NeedSensorKind.Research, 0.42f, n) >= Counts(NeedSensorKind.Research, 0.42f, n + 1), $"{n} colonists protect less than {n + 1}");
        foreach (int n in new[] { 8, 9, 16, 30 })
            Check(Counts(NeedSensorKind.Research, 0.42f, n) == 0.42f, $"changed with {n} colonists");
        Check(Counts(NeedSensorKind.Growing, 0.30f, 4) == 0.30f, "another job changed");

        m.HasResearchBench = false;
        Check(Counts(NeedSensorKind.Research, 0.42f, 4) == 0.42f, "kept free without a bench");
        m.ActiveScannerCount = 1;
        Check(Counts(NeedSensorKind.Research, 0.42f, 4) == 0.80f, "a scanner does not count as research");
        m.Splits = new WorkSplits { Scanning = true };
        Check(Counts(NeedSensorKind.Research, 0.42f, 4) == 0.42f, "kept free for scanning, which is another job here");
        m.StudiableCount = 1;
        Check(Counts(NeedSensorKind.Research, 0.42f, 4) == 0.80f, "something to study does not count as research");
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
        Same("Growing", new ColonyMapMetrics { HasGrowingZone = true, RipeCropCount = 3, SowableCellCount = 40 }, "Ripe crops: 3. Tiles to sow: 40.");
        Same("Growing", new ColonyMapMetrics { HasGrowingZone = true, RipeCropCount = 9, Splits = SplitsFor("Harvesting") }, "Nothing is waiting, but someone stays ready.");
        Same("PlantCutting", new ColonyMapMetrics { PlantCutCount = 24, EarlyHarvestCount = 24 }, "Crops to harvest early: 24.");
        Same("PlantCutting", new ColonyMapMetrics { PlantCutCount = 40, EarlyHarvestCount = 20 }, "Crops to harvest early: 20. Plants to cut: 20.");
        Same("PlantCutting", new ColonyMapMetrics { PlantCutCount = 60, EarlyHarvestCount = 60 }, "Crops to harvest early: 60.");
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

    private static void HaulBillsNeedOneHauler()
    {
        foreach (string job in new[] { "Hauling", "FSFHauling" })
        {
            var m = new ColonyMapMetrics();
            float before = Need(m, job, 16);
            m.ActiveBenchesByWork[Work(job)] = 3;
            Check(before == 0f && Need(m, job, 16) == 0.55f, $"{job}: {before} without, {Need(m, job, 16)} with bodies to cremate");
            var c = new Colony(16, m).Everyone(job, 0.9f, Need(m, job, 16));
            c.Solve();
            Check(c.Workers(job).Count == 1, $"{c.Workers(job).Count} colonists cremate");
            PriorityFacts f = Chosen(1);
            f.Need = Need(m, job, 16);
            Check(AboutJob(f, m, job) == "Work tables with bills to do: 3.", AboutJob(f, m, job));

            m.HaulableCount = 200;
            Check(Need(m, job, 16) == Need(new ColonyMapMetrics { HaulableCount = 200 }, job, 16), "bodies change the need of a busy job");
            // Lifters cremate too.
            Check(MechCoverage.Rank(new ColonyMapMetrics(), Work(job), Profile(job).sensor) == 1, "work for a mech without a bill");
            m.HaulableCount = 0;
            Check(MechCoverage.Rank(m, Work(job), Profile(job).sensor) == 2, "no work for a mech with a bill");
        }
    }

    private static void OnlySomeCanStart()
    {
        WorkTypeDef smithing = Work("Smithing");
        ColonyMapMetrics Bills(params int[] levels)
        {
            var m = new ColonyMapMetrics();
            m.ActiveBenchesByWork[smithing] = 1;
            foreach (int bits in levels) m.AddStartableLevels(smithing, bits);
            return m;
        }
        string Can(ColonyMapMetrics m) => string.Join(" ", new[] { 0, 4, 8, 9, 15, 20 }.Where(level => m.CanStart(1, smithing, level)));
        void Same(ColonyMapMetrics m, string expected, string what) => Check(Can(m) == expected, $"{what}: skill {Can(m)}");
        const string all = "0 4 8 9 15 20";

        Check(ColonyMapMetrics.Levels(0, 20) == ColonyMapMetrics.AllLevels, "0 to 20 is not every level");
        Check(ColonyMapMetrics.Levels(9, 5) == 0 && ColonyMapMetrics.Levels(25, 20) == 0, "an impossible range has a level");
        Same(new ColonyMapMetrics(), all, "nothing waiting");
        Same(Bills(ColonyMapMetrics.Levels(0, 8)), "0 4 8", "0 to 8");
        Same(Bills(ColonyMapMetrics.Levels(9, 20)), "9 15 20", "9 to 20");
        Same(Bills(ColonyMapMetrics.Levels(0, 4), ColonyMapMetrics.Levels(15, 20)), "0 4 15 20", "two bills");
        Same(Bills(0), "", "a bill for one colonist");
        Same(Bills(0, ColonyMapMetrics.AllLevels), all, "a bill for one colonist and one for all");

        // Other work of the same job is open to everyone.
        ColonyMapMetrics m = Bills(0);
        m.UnspecifiedWorkBills = 1;
        Same(m, all, "a shared bench");
        foreach (Action<ColonyMapMetrics> add in new Action<ColonyMapMetrics>[]
            { x => x.AddExtraTask(smithing), x => x.AddVehicleTask(smithing), x => x.AddTrap(smithing), x => x.AddEntity(smithing), x => x.AddModTask(smithing, "repair", true) })
        {
            m = Bills(0);
            add(m);
            Same(m, all, "another task");
        }
        m = Bills(0);
        m.OwnTasks[new WorkCellKey(1, smithing)] = "AWS_WhyOwnBill";
        Check(m.CanStart(1, smithing, 3) && !m.CanStart(2, smithing, 3), "a bill for colonist 1");
        // Only mechanitors repair mechs, so a damaged one opens the job to nobody else.
        m.AddMechToRepair(smithing);
        Check(m.CanStart(1, smithing, 3) && !m.CanStart(2, smithing, 3), "a damaged mech");
        Check(Need(m, "Smithing") > Need(Bills(0), "Smithing"), "a damaged mech is no work");
        m.AddExtraTask(smithing);
        Check(m.CanStart(2, smithing, 3), "another task next to a damaged mech");
        m.Reset();
        m.AddExtraTask(smithing);
        m.AddStartableLevels(smithing, 0);
        Check(m.CanStart(2, smithing, 3), "a mech from the last scan is remembered");
        // Benches have nothing to do with a field.
        m = new ColonyMapMetrics { UnspecifiedWorkBills = 1 };
        m.AddStartableLevels(Work("Growing"), ColonyMapMetrics.Levels(10, 20));
        Check(!m.CanStart(1, Work("Growing"), 5) && m.CanStart(1, Work("Growing"), 12), "devilstrand next to a shared bench");
        // Levels above 20 exist with some mods.
        Check(m.CanStart(1, Work("Growing"), 25), "skill 25");
        m.Reset();
        Check(m.CanStart(1, Work("Growing"), 5), "the last scan is remembered");
    }

    private static void JobGoesToSomeoneWhoCanStart()
    {
        // The caller leaves out everyone who cannot start. One left, and nobody left.
        var c = new Colony(3).Candidate("Smithing", 3, 0.2f).Candidate("Mining", 1, 0.9f).Candidate("Mining", 2, 0.8f);
        c.Solve();
        Check(c.Owners("Smithing").SequenceEqual(new[] { 3 }), "the only one who may do it: " + string.Join(", ", c.Owners("Smithing")));
        c.Nobody("Smithing");
        c.Solve();
        Check(c.Workers("Smithing").Count == 0 && c.Owners("Mining").Count == 1, "a job that nobody may do");
    }

    private static void CannotStartIsExplained()
    {
        PriorityFacts f = Chosen(3);
        f.SkillName = "Cooking"; f.Skill = 15; f.SkillRank = 1; f.SkilledCount = 2;
        Check(!AboutColonist(f).Contains("needs"), AboutColonist(f));
        f.NeededFrom = 0; f.NeededTo = 8; f.CannotStart = true;
        Check(AboutColonist(f).StartsWith("The work that is waiting needs Cooking at level 0 to 8."), AboutColonist(f));
        // With two bills, for the best and the worst cooks.
        f.NeededTo = 20;
        Check(!AboutColonist(f).Contains("needs"), AboutColonist(f));
        f = Chosen(1);
        f.OwnTask = "AWS_WhyOwnBill";
        Check(AboutColonist(f).Contains("A waiting bill is set to this colonist only."), AboutColonist(f));
        f.OwnTask = "AWS_WhyMechanitorWork";
        Check(AboutColonist(f).Contains("Work that only a mechanitor can do is waiting."), AboutColonist(f));

        var m = new ColonyMapMetrics();
        Check(!m.LevelRange(Work("Cooking"), out _, out _), "a range without a bill");
        m.AddStartableLevels(Work("Cooking"), 0);
        Check(!m.LevelRange(Work("Cooking"), out _, out _), "a range for a bill that is set to one colonist");
        m.AddStartableLevels(Work("Cooking"), ColonyMapMetrics.Levels(3, 8));
        Check(m.LevelRange(Work("Cooking"), out int from, out int to) && from == 3 && to == 8, $"{from} to {to} instead of 3 to 8");
    }

    private static void PracticeIsForSpareTime()
    {
        const string job = "MiscTraining_CombatTraining";
        var m = new ColonyMapMetrics { PracticeTargetCount = 2 };
        Check(Need(m, job) == 0f && Need(new ColonyMapMetrics(), job) == 0f, $"a need of {Need(m, job)}");
        PriorityFacts f = Chosen(4);
        f.Need = 0f;
        Check(AboutJob(f, m, job) == "Practice targets: 2. Colonists who can fight practise here in their spare time.", AboutJob(f, m, job));
        Check(AboutJob(f, new ColonyMapMetrics(), job) == "Nothing is waiting right now.", AboutJob(f, new ColonyMapMetrics(), job));
        Check(!Profile(job).isMenialChildWork, "children practise as a chore");
    }

    private static void SowingCountsNextToRipeCrops()
    {
        int Growers(ColonyMapMetrics m)
        {
            var c = new Colony(16, m);
            c.Everyone("Growing", 0.9f, Need(m, "Growing", 16));
            c.Solve();
            return c.Workers("Growing").Count;
        }
        void Near(float actual, float expected, string what) => Check(Math.Abs(actual - expected) < 0.001f, $"{what}: {actual} instead of {expected}");

        var field = new ColonyMapMetrics { HasGrowingZone = true, RipeCropCount = 3, SowableCellCount = 60 };
        Near(Need(field, "Growing", 16), 1.10f, "3 ripe crops and 60 tiles");
        Check(Growers(field) == 8, $"{Growers(field)} growers for 3 ripe crops and 60 tiles");
        Near(Need(new ColonyMapMetrics { HasGrowingZone = true, RipeCropCount = 40 }, "Growing", 16), 1.30f, "40 ripe crops");

        var split = new ColonyMapMetrics { HasGrowingZone = true, RipeCropCount = 40, Splits = SplitsFor("Harvesting") };
        Near(Need(split, "Growing", 16), 0.30f, "nothing to sow next to a harvesting job");
    }

    private static void RipeCropsComeBeforeWalls()
    {
        var c = new Colony(3, new ColonyMapMetrics { HasGrowingZone = true, RipeCropCount = 7, ConstructionTaskCount = 10 });
        foreach (string job in new[] { "Growing", "Construction" })
            c.Everyone(job, 0.3f, Need(c.Metrics, job, 3)).Candidate(job, 1, 0.9f, Need(c.Metrics, job, 3));
        c.Solve();
        Check(c.Owners("Growing").Contains(1), "the best grower does not harvest first");
        Check(c.Solver.IsCrunchDemoted(1, Work("Construction"), Profile("Construction")), "the grower keeps building at 1");
    }

    private static void UnfinishedCropsWaitForAnOrder()
    {
        var waiting = new ColonyMapMetrics { HasGrowingZone = true, UnfinishedCropsAtRiskCount = 40 };
        Check(Need(waiting, "Growing", 16) == 0.30f && Need(waiting, "PlantCutting", 16) == 0f, "crops without an order call workers");
        ColonyAlert alert = Alerts(waiting).First(a => a.Key == "AWS_AlertUnfinishedCrops");
        Check(alert.Urgent && alert.Shown == "40+", $"wrong alert: {alert.Shown}, urgent {alert.Urgent}");

        // An early harvest is a normal Harvest order, so PlantCutCount has it too.
        var mixed = new ColonyMapMetrics { PlantCutCount = 40, EarlyHarvestCount = 20 };
        Check(Need(mixed, "PlantCutting", 16) >= 1.20f, $"20 early orders have a need of {Need(mixed, "PlantCutting", 16)}");
        mixed.BlightCount = 5;
        Check(Need(mixed, "PlantCutting", 16) == Need(new ColonyMapMetrics { BlightCount = 5 }, "PlantCutting", 16), "blight does not come first");

        var c = new Colony(16, new ColonyMapMetrics { PlantCutCount = 24, EarlyHarvestCount = 24 });
        c.Everyone("PlantCutting", 0.9f, Need(c.Metrics, "PlantCutting", 16));
        c.Solve();
        Check(c.Owners("PlantCutting").Count == 6, $"{c.Owners("PlantCutting").Count} colonists for 24 early orders");

        // Large fields call no more colonists than 40 crops do.
        var large = new Colony(30, new ColonyMapMetrics { PlantCutCount = 60, EarlyHarvestCount = 60 });
        large.Everyone("PlantCutting", 0.9f, Need(large.Metrics, "PlantCutting", 30));
        large.Solve();
        Check(large.Owners("PlantCutting").Count == 10, $"{large.Owners("PlantCutting").Count} colonists for 60 early orders");
    }

    private static void NoOrdersArePlaced()
    {
        string source = Path.Combine(RepositoryRoot(), "Source", "AutoWorkScheduler");
        foreach (string file in Directory.GetFiles(source, "*.cs", SearchOption.AllDirectories))
            Check(!File.ReadAllText(file).Contains("AddDesignation"), Path.GetFileName(file) + " places an order");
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

    private static void SlaveBillGoesToASlave()
    {
        WorkTypeDef tailoring = Work("Tailoring");
        var slave = new WorkCellKey(1, tailoring);
        ColonyMapMetrics Bills(Action<ColonyMapMetrics> others = null)
        {
            var m = new ColonyMapMetrics();
            m.ActiveBenchesByWork[tailoring] = 1;
            m.AddStartableLevels(tailoring, 0);
            m.OwnTasks[slave] = ColonyMapMetrics.SlaveBill;
            others?.Invoke(m);
            return m;
        }
        Check(Bills().CanStart(1, tailoring, 3) && !Bills().CanStart(2, tailoring, 12), "a free colonist may start it, or the slave may not");
        // The best slave is the main worker then, and a poor one can wait for them.
        Check(!Bills().NeedsJobForOwnTask(slave), "every slave gets the job");
        Check(!Bills(m => m.OwnTasks[new WorkCellKey(2, tailoring)] = ColonyMapMetrics.SlaveBill).NeedsJobForOwnTask(slave), "every slave gets the job when there are two");
        Check(!Bills(m => m.OwnTasks[new WorkCellKey(2, Work("Art"))] = "AWS_WhyOwnBill").NeedsJobForOwnTask(slave), "a bill of another job counts");
        // Next to other work the main worker may be free.
        Check(Bills(m => m.AddStartableLevels(tailoring, ColonyMapMetrics.AllLevels)).NeedsJobForOwnTask(slave), "next to a bill for all, the slave does not get the job");
        Check(Bills(m => m.UnspecifiedWorkBills = 1).NeedsJobForOwnTask(slave), "next to a shared bench, the slave does not get the job");
        Check(Bills(m => m.OwnTasks[new WorkCellKey(2, tailoring)] = "AWS_WhyOwnBill").NeedsJobForOwnTask(slave), "next to a bill for one colonist, the slave does not get the job");

        var own = new ColonyMapMetrics();
        own.OwnTasks[slave] = "AWS_WhyOwnBill";
        Check(own.NeedsJobForOwnTask(slave) && !own.NeedsJobForOwnTask(new WorkCellKey(2, tailoring)), "a bill for one colonist");
        PriorityFacts f = Chosen(1);
        f.OwnTask = ColonyMapMetrics.SlaveBill;
        Check(AboutColonist(f).Contains("A waiting bill is set to slaves only."), AboutColonist(f));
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

    private static void EntitiesCallWorkers()
    {
        foreach (string job in new[] { "Warden", "DarkStudy", "Hauling" })
        {
            var m = new ColonyMapMetrics();
            m.AddEntity(Work(job));
            m.AddEntity(Work(job));
            Check(Need(m, job) >= CoverageThreshold && Need(m, job) < Crunch, $"{job} has a need of {Need(m, job)} for two entities");
            Check(Need(m, "Mining") == 0f, "entities count for another job too");
            PriorityFacts f = Chosen(1);
            f.Need = Need(m, job);
            Check(AboutJob(f, m, job).StartsWith("Entities to suppress: 2."), job + ": " + AboutJob(f, m, job));
            m.MechsByWork[Work(job)] = 5;
            Check(!MechCoverage.Covers(m, Work(job), Profile(job).sensor), "mechs cover entities they cannot suppress");
            m.Reset();
            m.AddEntity(null);
            Check(Need(m, "Warden") == 0f, "entities stay after they are suppressed");
        }
        var prison = new ColonyMapMetrics { PrisonerCount = 2 };
        float before = Need(prison, "Warden");
        prison.AddEntity(Work("Warden"));
        Check(Need(prison, "Warden") == before, "an entity changes a job that is busy anyway");
    }

    private static void OneWorkerPerEntity()
    {
        var m = new ColonyMapMetrics();
        for (int i = 0; i < 4; i++) m.AddEntity(Work("Hauling"));
        Colony c = new Colony(10, m).Everyone("Hauling", 0.6f, Need(m, "Hauling", 10));
        c.Solve();
        Check(c.Workers("Hauling").Count == 4, $"four entities get {c.Workers("Hauling").Count} workers");
    }

    // Complex Jobs can move the questioning of prisoners and the handling of entities there.
    private static void OtherTasksCountForDarkStudy()
    {
        var m = new ColonyMapMetrics();
        m.AddExtraTask(Work("DarkStudy"));
        Colony c = new Colony(5, m).Everyone("DarkStudy", 0.6f, Need(m, "DarkStudy"));
        c.Solve();
        Check(c.Owners("DarkStudy").Count == 1, $"at a need of {Need(m, "DarkStudy")}, one task has {c.Owners("DarkStudy").Count} main workers");
        PriorityFacts f = Chosen(1);
        f.Need = Need(m, "DarkStudy");
        Check(AboutJob(f, m, "DarkStudy").StartsWith("Other tasks waiting: 1."), AboutJob(f, m, "DarkStudy"));

        float oneTask = f.Need;
        m.DarkStudiableCount = 1;
        Check(Need(m, "DarkStudy") > oneTask, "something to study does not add to the other task");
        m.Reset();
        Check(Need(m, "DarkStudy") == 0f, "the task stays after it is done");
    }

    private static void MechanitorWorkIsKnown()
    {
        bool Only(Action<ColonyMapMetrics> add, string job = "Smithing")
        {
            var m = new ColonyMapMetrics();
            add(m);
            return m.OnlyForMechanitors(Work(job), Profile(job).sensor);
        }
        WorkTypeDef smithing = Work("Smithing");
        void AddMechBill(ColonyMapMetrics m)
        {
            m.MechanitorWork.Add(smithing);
            m.AddStartableLevels(smithing, 0);
        }
        Check(!Only(m => { }), "no work at all is for mechanitors");
        Check(Only(m => m.AddMechToRepair(smithing)), "a mech repair is for anyone");
        Check(Only(m => AddMechBill(m)), "a mech bill is for anyone");
        Check(!Only(m => AddMechBill(m), "Tailoring"), "the work of another job counts");
        Check(!Only(m => { m.AddMechToRepair(smithing); m.AddStartableLevels(smithing, ColonyMapMetrics.Levels(0, 8)); }), "a normal bill is for mechanitors");
        Check(!Only(m => { AddMechBill(m); m.AddExtraTask(smithing); }), "another task is for mechanitors");
        Check(!Only(m => { AddMechBill(m); m.UnspecifiedWorkBills = 1; }), "a shared bench is for mechanitors");
        Check(!Only(m => { AddMechBill(m); m.AddVehicleTask(smithing); }), "a vehicle is for mechanitors");
        Check(!Only(m => { AddMechBill(m); m.AddModTask(smithing, "forge", false); }), "a task from a mod is for mechanitors");
        Check(!Only(m => { AddMechBill(m); m.AddEntity(smithing); }), "an entity is for mechanitors");
        Check(Only(m => { AddMechBill(m); m.AddMechToRepair(smithing); }), "a mech bill and a mech repair are for anyone");
        // A second bill for one colonist opens the job to nobody else.
        Check(Only(m => { m.AddMechToRepair(smithing); m.AddStartableLevels(smithing, 0); }), "a bill for one colonist is for anyone");
        // Only bench jobs have all of their other work listed.
        Check(!Only(m => m.AddMechToRepair(Work("Construction")), "Construction"), "building is for mechanitors");
        Check(!Only(m => { m.AddMechToRepair(smithing); m.Reset(); }), "a repair stays after it is done");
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

    private static void UnknownJobsAreNoLoad()
    {
        string Cook(string otherJob)
        {
            // Colonist 1 is the better cook, and the only one who can do the other job.
            var c = new Colony(2).Candidate(otherJob, 1, 0.9f, need: 0.4f).Candidate("Cooking", 1, 0.9f).Candidate("Cooking", 2, 0.8f);
            c.Solve();
            Check(c.Owners(otherJob).SequenceEqual(new[] { 1 }), otherJob + " has no owner");
            return string.Join(", ", c.Owners("Cooking"));
        }
        Check(Cook("Managing") == "1", "the manager does not cook");
        Check(Cook("Research") == "2" && Cook("Hunting") == "2", "someone with other work cooks");
    }

    private static void UnknownJobsAreSpread()
    {
        string[] jobs = { "ModA", "ModB", "ModC", "ModD" };
        Colony Mods(int size)
        {
            var c = new Colony(size);
            foreach (string job in jobs) c.Everyone(job, 1f, 0.4f);
            return c;
        }
        int Workers(Colony c) => jobs.SelectMany(c.Owners).Distinct().Count();

        Colony mods = Mods(6);
        mods.Solve();
        Check(jobs.All(job => mods.Owners(job).Count == 1) && Workers(mods) == 4, $"{Workers(mods)} colonists for 4 jobs");
        mods.Solve();
        Check(Workers(mods) == 4, $"{Workers(mods)} colonists for 4 jobs at the next update");
        mods = Mods(2);
        mods.Solve();
        Check(jobs.All(job => mods.Owners(job).Count == 1) && Workers(mods) == 2, "two colonists do not share four jobs");

        // They go to those without other work, but do not keep the best cook from cooking.
        Colony busy = Mods(3).Candidate("Cooking", 1, 1f).Candidate("Cooking", 2, 0.8f).Candidate("Cooking", 3, 0.8f);
        busy.Solve();
        Check(busy.Owners("Cooking").SequenceEqual(new[] { 1 }), "unknown jobs change who cooks: " + string.Join(", ", busy.Owners("Cooking")));
    }

    private static void PinCountsAsOwner()
    {
        var c = new Colony(2).Everyone("Cooking", 0.8f, need: 0.5f);
        c.Pins[new WorkCellKey(2, Work("Cooking"))] = 1;
        c.Solve();
        Check(c.Owners("Cooking").Count == 0, "a second owner was added next to the pin");
        Check(c.Solver.GetRoleAssignmentTag(2, Work("Cooking")) == RoleAssignmentTag.Pinned, "pin not recorded");
    }

    private static void HandSetCountsAsOwner()
    {
        var c = new Colony(3).Candidate("Cooking", 1, 0.8f).Candidate("Cooking", 2, 0.8f).HandSet("Cooking", 3);
        c.Solve();
        Check(c.Workers("Cooking").SequenceEqual(new[] { 3 }), "has the job: " + string.Join(", ", c.Workers("Cooking")));
        Check(c.Solver.GetRoleAssignmentTag(3, Work("Cooking")) == RoleAssignmentTag.Pinned, "not recorded");
        Check(c.Owners("Cooking").Count == 0, "Auto sets the number of a colonist the player looks after");

        // More work than one can do: they are one of the workers, not an extra one.
        int Helpers(bool handSet)
        {
            var busy = new Colony(8).Everyone("Research", 0.8f, need: 0.9f);
            if (handSet) busy.HandSet("Research", 9);
            busy.Solve();
            return busy.Workers("Research").Count;
        }
        Check(Helpers(false) == 2 && Helpers(true) == 1, $"{Helpers(false)} researchers alone, {Helpers(true)} next to one set by hand");
    }

    private static void HandSetAwayGetsAStandIn()
    {
        var c = new Colony(3).Candidate("Cooking", 1, 0.8f).Candidate("Cooking", 2, 0.7f).HandSet("Cooking", 3, available: false);
        c.Solve();
        Check(c.Owners("Cooking").SequenceEqual(new[] { 1 }), "stands in: " + string.Join(", ", c.Owners("Cooking")));
    }

    private static void LoweredJobsWaitAnHour()
    {
        var c = new Colony(1).Candidate("Construction", 1, 1f).Candidate("Hauling", 1, 1f, need: 1.1f);
        var building = new WorkCellKey(1, Work("Construction"));
        c.Solve();
        Check(c.Solver.IsCrunchDemoted(1, building.Work, Profile("Construction")), "building is not lowered while hauling is urgent");

        c.Candidate("Hauling", 1, 1f, need: 0.3f).Solve();
        Check(c.Solver.StaysLowered(building, 2499) && !c.Solver.StaysLowered(building, 2500), "not held for an hour");
        // Their other main job would come first all the time. A fire or an urgent job is another matter.
        bool Ordinary(string job) => c.Solver.IsOrdinaryMainJob(new WorkCellKey(1, Work(job)), Profile(job));
        Check(Ordinary("Hauling"), "hauling is a main job");

        c.Candidate("Construction", 1, 1f, need: 1.2f).Solve();
        Check(!c.Solver.StaysLowered(building, 500), "an urgent job waits");

        Check(!Ordinary("Hauling"), "hauling is not lowered");
        Check(!Ordinary("Construction"), "building is urgent");
        c.Candidate("Firefighter", 1, 1f, need: 0.95f).Solve();
        Check(!Ordinary("Firefighter"), "firefighting is always at 1");

        c = Inspired("Warden");
        c.Solve();
        Check(!c.Solver.StaysLowered(new WorkCellKey(2, Work("Warden")), 500), "an inspired colonist waits");
    }

    private static void UncalledDoctorsKeepTheirNumber()
    {
        float quiet = Need(new ColonyMapMetrics(), "Doctor");
        foreach (ColonyMapMetrics m in new[] { new ColonyMapMetrics(), new ColonyMapMetrics { RoutineMedicalCount = 1 }, new ColonyMapMetrics { UrgentMedicalCount = 2 } })
        {
            float need = Need(m, "Doctor");
            float score = WorkRoleSolver.ScoreWhenNotCalled(0.7f * need, need);
            Check(Math.Abs(score - 0.7f * quiet) < 0.0001f, $"need {need} changes the score to {score}");
        }
    }

    private static void StandInsKnowWhenToStop()
    {
        bool Covered(Colony c)
        {
            c.Solve();
            return MayStop(c, "Research");
        }
        Colony ByHand(bool up) => new Colony(2).Candidate("Research", 1, 0.8f).HandSet("Research", 3, available: up);
        Check(Covered(ByHand(true)), "set by hand and up");
        Check(Covered(ByHand(false)), "set by hand and away, so somebody stands in");

        var pinned = new Colony(2).Candidate("Research", 1, 0.8f).Candidate("Research", 2, 0.8f);
        Check(Covered(pinned), "Auto's own main worker is up");
        Check(!Covered(new Colony(2).Candidate("Research", 1, 0.8f, available: false)), "Auto's own main worker is away");
        pinned.Pins[new WorkCellKey(2, Work("Research"))] = 1;
        Check(Covered(pinned), "pinned and up");
        Check(Covered(pinned.Candidate("Research", 2, 0.8f, available: false)), "pinned and away, so somebody stands in");
        // Whoever stood in still has the job when they get up.
        Check(!Covered(pinned.Candidate("Research", 1, 0.8f, available: false)), "everybody is asleep");
        // Other work comes first for them, so somebody else may stay at 1.
        pinned.Candidate("Research", 2, 0.8f).Pins[new WorkCellKey(2, Work("Research"))] = 3;
        Check(!Covered(pinned), "pinned at 3");

        // Meals are short. Only the player's own choice sends a second cook away then.
        bool Fed(float need, Action<Colony> change = null)
        {
            Colony c = new Colony(2).Everyone("Cooking", 0.8f, need);
            change?.Invoke(c);
            c.Solve();
            return MayStop(c, "Cooking");
        }
        Check(!Fed(0.9f), "meals are short, and Auto's own cook is up");
        Check(Fed(0.89f), "enough meals");
        Check(Fed(0.9f, c => c.HandSet("Cooking", 3)), "meals are short, and the cook is set by hand");
        Check(!Fed(0.9f, c => c.HandSet("Cooking", 3, available: false)), "meals are short, and the cook set by hand is away");
        Check(Fed(1.2f, c => c.Pins[new WorkCellKey(2, Work("Cooking"))] = 1), "meals are short, and the cook is pinned");

        // A prisoner or a fourth bench is no reason to keep a second one.
        foreach (string job in new[] { "Warden", "Tailoring" })
        {
            Colony c = new Colony(2).Everyone(job, 0.8f, need: 1f);
            c.Solve();
            Check(MayStop(c, job), job + " keeps a stand-in");
        }

        // The main worker is back, but something urgent comes first for them.
        var hauls = new Colony(1).Candidate("Research", 1, 0.8f).Candidate("Hauling", 1, 0.8f, need: 1.1f);
        hauls.Solve();
        Check(!MayStop(hauls, "Research"), "the main worker has urgent work");
        hauls.Candidate("Hauling", 1, 0.8f, need: 0.3f).Solve();
        Check(MayStop(hauls, "Research"), "the urgent work is done");
        Check(!MayStop(hauls, "Research", new WorkCellKey(1, Work("Research"))), "their number is still lowered");
    }

    private static bool MayStop(Colony c, string job, params WorkCellKey[] lowered) =>
        c.Solver.StandInsMayStop(Work(job), Profile(job), new HashSet<WorkCellKey>(lowered));

    private static void HandSetCountsForTwoJobs()
    {
        // Many players set everything to 1. Nobody else would do those jobs then.
        string[] jobs = { "Cooking", "Construction", "Mining", "Smithing", "Research" };
        var c = new Colony(3);
        foreach (string job in jobs)
        {
            // Nothing to build, so it is not one of the two.
            float need = job == "Construction" ? 0f : 0.5f;
            c.Candidate(job, 1, 0.8f, need).Candidate(job, 2, 0.8f, need).HandSet(job, 3);
        }
        c.Solve();
        string withOwner = string.Join(" ", jobs.Where(job => c.Owners(job).Count == 1));
        Check(withOwner == "Smithing Research", "Auto picked someone for: " + withOwner);
    }

    private static void HandSetGenericTakesNoSlot()
    {
        string[] jobs = { "BasicWorker", "SomeOtherMod", "Cooking", "Mining", "Research" };
        var c = new Colony(3);
        foreach (string job in jobs) c.Candidate(job, 1, 0.8f).Candidate(job, 2, 0.8f).HandSet(job, 3);
        c.Solve();
        string withOwner = string.Join(" ", jobs.Where(job => c.Owners(job).Count > 0));
        Check(withOwner == "Research", "Auto picked someone for: " + withOwner);

        // Hunting has rules of its own, although it has no profile.
        c = new Colony(3);
        foreach (string job in new[] { "Cooking", "Hunting", "Mining" }) c.Candidate(job, 1, 0.8f).Candidate(job, 2, 0.8f).HandSet(job, 3);
        c.Solve();
        Check(c.Owners("Hunting").Count == 0 && c.Owners("Mining").Count == 1, "hunting is not one of the two jobs");
    }

    private static void HandSetGenericNeedsTime()
    {
        // Everything at 1. Two jobs with work come first, so nobody would do the jobs further right.
        string[] jobs = { "ModLeft", "Cooking", "Construction", "ModA", "Mining", "ModB", "ModC" };
        var c = new Colony(5);
        foreach (string job in jobs)
        {
            for (int id = 1; id <= 4; id++) c.Candidate(job, id, 0.8f, Profile(job) == null ? 0.4f : 0.6f);
            c.HandSet(job, 5);
        }
        c.Solve();
        string withOwner = string.Join(" ", jobs.Where(job => c.Owners(job).Count == 1));
        Check(withOwner == "ModA Mining ModB ModC", "Auto picked someone for: " + withOwner);

        // The player gave them only one other job, so they get to it.
        c = new Colony(3);
        foreach (string job in new[] { "Cooking", "ModA" }) c.Candidate(job, 1, 0.8f).Candidate(job, 2, 0.8f).HandSet(job, 3);
        c.Solve();
        Check(c.Owners("Cooking").Count == 0 && c.Owners("ModA").Count == 0, "Auto picked someone next to a colonist with two jobs");

        // Several of these and only one job with real work: they cannot do all of them either.
        jobs = new[] { "ModLeft", "Cooking", "ModA", "ModB", "ModC" };
        c = new Colony(3);
        foreach (string job in jobs) c.Candidate(job, 1, 0.8f).Candidate(job, 2, 0.8f).HandSet(job, 3);
        c.Solve();
        withOwner = string.Join(" ", jobs.Where(job => c.Owners(job).Count == 1));
        Check(withOwner == "ModB ModC", "with little work, Auto picked someone for: " + withOwner);
    }

    private static void HandSetNeedsEnoughWork()
    {
        // One stack to haul and one spot of dirt, for which Auto would not name anybody either.
        var c = new Colony(3).HandSet("Hauling", 3).HandSet("Cleaning", 3).HandSet("Research", 3);
        void Pass(float hauling, bool remember = true)
        {
            foreach (int id in new[] { 1, 2 }) c.Candidate("Hauling", id, 0.8f, hauling).Candidate("Cleaning", id, 0.8f, 0.04f).Candidate("Research", id, 0.8f, 0.42f);
            c.Solve(remember);
        }
        foreach (float hauling in new[] { 0f, 0.03f, 0f, 0.14f })
        {
            Pass(hauling);
            string picked = string.Join(" ", new[] { "Hauling", "Cleaning", "Research" }.Where(job => c.Owners(job).Count > 0));
            Check(picked == "", $"with hauling at {hauling} Auto picks someone for {picked}");
        }

        // Once there was enough to haul, it counts until nothing is left. Otherwise the third job would change hands all the time.
        c = new Colony(3).HandSet("Hauling", 3).HandSet("Mining", 3).HandSet("Research", 3);
        foreach (int id in new[] { 1, 2 }) c.Candidate("Mining", id, 0.8f);
        bool Researcher(float hauling, bool remember = true)
        {
            Pass(hauling, remember);
            return c.Owners("Research").Count > 0;
        }
        Check(!Researcher(0.03f), "one stack to haul uses up a job");
        Check(Researcher(0.2f, remember: false), "hauling does not count with enough work");
        Check(!Researcher(0.03f), "a preview is remembered");
        foreach (float hauling in new[] { 0.2f, 0.14f, 0.16f, 0.03f }) Check(Researcher(hauling), $"the jobs that count change at {hauling}");
        Check(!Researcher(0f), "hauling still counts with nothing to haul");
    }

    private static void HandSetNeverReplacesEmergencyWorkers()
    {
        foreach (string job in new[] { "Doctor", "Firefighter" })
        foreach (float need in new[] { 0.5f, 1.2f })
        {
            List<int> Workers(bool handSet)
            {
                var m = new ColonyMapMetrics { UrgentMedicalCount = need > Crunch ? 1 : 0, FireCount = need > Crunch ? 3 : 0 };
                Colony c = new Colony(8, m).Everyone(job, 0.9f, need);
                if (handSet) c.HandSet(job, 9);
                c.Solve();
                return c.Workers(job);
            }
            Check(Workers(false).Count > 1 && Workers(true).SequenceEqual(Workers(false)), $"{job} at {need}: {Workers(true).Count} instead of {Workers(false).Count}");
        }
    }

    private static void HandSetDoesNotShrinkACrunch()
    {
        var c = new Colony(12);
        c.Metrics.ColonyAnimalCount = 20;
        c.Metrics.RoamingAnimalCount = 2;
        c.Everyone("Handling", 0.9f, Need(c.Metrics, "Handling", 12)).HandSet("Handling", 13);
        c.Solve();
        Check(c.Owners("Handling").Count == 2, $"{c.Owners("Handling").Count} handlers for 2 animals");
    }

    private static void QualityWorkWaitsForHandSet()
    {
        bool StandsIn(float skill, bool backSoon)
        {
            var c = new Colony(2).Candidate("Cooking", 1, 0.4f, skill: 1f).HandSet("Cooking", 2, available: false, backSoon: backSoon, skill: skill);
            c.Solve();
            bool standsIn = c.Owners("Cooking").Contains(1);
            Check(standsIn != c.Solver.IsLeftToSkilled(new WorkCellKey(1, Work("Cooking"))), "has the job and is left out of it");
            return standsIn;
        }
        Check(!StandsIn(14, backSoon: true), "skill 1 stands in for 14");
        Check(StandsIn(14, backSoon: false), "waits for someone who is not back soon");
        Check(StandsIn(3, backSoon: true), "skill 1 does not stand in for 3");
    }

    private static void QualityWorkWaitsNextToHandSet()
    {
        // Yours is out. Auto's own cook has skill 12, and colonist 1 has skill 1 and is up.
        Colony Night(float yours, bool yoursBackSoon, bool cookIsUp = false, bool cookBackSoon = true)
        {
            var c = new Colony(2).Candidate("Cooking", 1, 0.2f, skill: 1f).Candidate("Cooking", 2, 1.5f, available: cookIsUp, backSoon: cookBackSoon, skill: 12f)
                .HandSet("Cooking", 3, available: false, backSoon: yoursBackSoon, skill: yours);
            c.Solve();
            return c;
        }
        bool PoorCooks(Colony c)
        {
            bool cooks = c.Workers("Cooking").Contains(1);
            Check(cooks != c.Solver.IsLeftToSkilled(new WorkCellKey(1, Work("Cooking"))), cooks ? "cooks and is left out of it" : "neither cooks nor waits");
            return cooks;
        }
        Check(!PoorCooks(Night(10, yoursBackSoon: false)), "skill 1 cooks all night while yours is sick");
        Check(!PoorCooks(Night(2, yoursBackSoon: true)), "skill 1 cooks all night while yours with skill 2 is asleep");
        Check(PoorCooks(Night(10, yoursBackSoon: false, cookBackSoon: false)), "nobody is back soon, and nobody cooks");
        foreach (bool asleep in new[] { false, true })
            Check(Night(10, asleep, cookIsUp: true).Owners("Cooking").SequenceEqual(new[] { 2 }), "Auto's cook does not stand in once up");
    }

    private static void QualityWorkWaitsNextToAPin()
    {
        var c = new Colony(3).Candidate("Cooking", 1, 0.2f, skill: 1f).Candidate("Cooking", 2, 1.5f, available: false, backSoon: true, skill: 12f)
            .Candidate("Cooking", 3, 1.4f, available: false, skill: 10f);
        c.Pins[new WorkCellKey(3, Work("Cooking"))] = 1;
        c.Solve();
        Check(!c.Workers("Cooking").Contains(1), "skill 1 cooks all night while the pinned cook is sick");
        Check(c.Solver.IsLeftToSkilled(new WorkCellKey(1, Work("Cooking"))), "skill 1 does not wait");
        c.Candidate("Cooking", 2, 1.5f, skill: 12f).Solve();
        Check(c.Owners("Cooking").SequenceEqual(new[] { 2 }), "the skilled cook does not stand in once up");
    }

    private static void HandSetIsNamed()
    {
        PriorityFacts f = Chosen(1, RoleAssignmentTag.Pinned);
        f.ColonistIsManual = true;
        Check(AboutColonist(f).StartsWith("You set this colonist's priorities yourself.") && AboutColonist(f).EndsWith(" Main cook."), AboutColonist(f));
        // The player has changed the number since the last update.
        f.Priority = 3;
        Check(!AboutColonist(f).Contains("Main"), AboutColonist(f));
        f = Chosen(1);
        f.ColonistIsManual = true;
        Check(!AboutColonist(f).Contains("Main"), AboutColonist(f));
    }

    private static void UnimportantJobsGoToTheBest()
    {
        // Importance 0 makes every score 0.
        Colony Unimportant(string job, float need, ColonyMapMetrics m = null)
        {
            var c = new Colony(8, m);
            for (int id = 1; id <= 8; id++) c.Candidate(job, id, 0f, need, fitness: id == 5 ? 1.2f : 0.5f);
            c.Solve();
            return c;
        }
        foreach (float need in new[] { 0.5f, 0.9f, 1.3f })
        {
            List<int> workers = Unimportant("Cooking", need).Workers("Cooking");
            Check(workers.SequenceEqual(new[] { 5 }), $"cooking at {need}: {string.Join(", ", workers)}");
        }
        var blight = new ColonyMapMetrics { BlightCount = 10 };
        List<int> cutters = Unimportant("PlantCutting", Need(blight, "PlantCutting", 8), blight).Workers("PlantCutting");
        Check(cutters.SequenceEqual(new[] { 5 }), "blight: " + string.Join(", ", cutters));

        // What the settings say about it: only once there is enough to do, and only while every job gets a main worker.
        int few = Unimportant("Hauling", Need(new ColonyMapMetrics { HaulableCount = 5 }, "Hauling", 5)).Workers("Hauling").Count;
        int enough = Unimportant("Hauling", Need(new ColonyMapMetrics { HaulableCount = 10 }, "Hauling", 5)).Workers("Hauling").Count;
        Check(few == 0 && enough == 1, $"{few} haul 5 things and {enough} haul 10");
        Check(LoadTexts()["AWS_JobsZero"].Contains("enough work"), LoadTexts()["AWS_JobsZero"]);
        string settings = File.ReadAllText(Path.Combine(RepositoryRoot(), "Source", "AutoWorkScheduler", "Settings", "SettingsMenu.cs"));
        Check(Regex.IsMatch(settings, "guaranteeRoleCoverage[^;]*AWS_JobsZero"), "the settings promise a worker although jobs may have none");
    }

    // Colonist 1 is the best, 2 is inspired.
    private static Colony Inspired(string job, float need = 0.9f, bool available = true, ColonyMapMetrics m = null) =>
        new Colony(8, m).Everyone(job, 0.6f, need).Candidate(job, 1, 2.5f, need).Candidate(job, 2, 0.5f, need, available, inspired: true);

    private static bool GoesAfter(Colony c, int id, string job) => c.Solver.IsLeftToInspired(new WorkCellKey(id, Work(job)));

    private static void InspiredGoesFirst()
    {
        foreach (string job in new[] { "Doctor", "FSFSurgeon", "Warden", "Handling" })
        {
            Colony c = Inspired(job);
            c.Solve();
            // The best one stays ready to help.
            Check(c.Owners(job).SequenceEqual(new[] { 2 }), $"{job}: at 1 are {string.Join(", ", c.Owners(job))}");
            Check(c.Workers(job).Contains(1), job + ": the best one does not help");
            Check(c.Solver.GetRoleAssignmentTag(2, Work(job)) == RoleAssignmentTag.CoverageOwner, job + ": not the main worker");
            Check(GoesAfter(c, 1, job) && !GoesAfter(c, 2, job), job + ": wrong order");

            // The best job of a specialist is otherwise kept at 1.
            c.Solver.DeferSpecialtyLock(1, Work(job));
            c.Solver.ApplyDeferredSpecialtyLocks(new Dictionary<WorkTypeDef, WorkScheduleProfileDef> { [Work(job)] = Profile(job) });
            Check(c.Owners(job).SequenceEqual(new[] { 2 }), $"{job}: next to a specialist at 1 are {string.Join(", ", c.Owners(job))}");
        }

        // Also when the player has chosen somebody.
        Colony pinned = Inspired("Warden");
        pinned.Pins[new WorkCellKey(1, Work("Warden"))] = 1;
        pinned.Solve();
        Check(pinned.Owners("Warden").SequenceEqual(new[] { 2 }), "a pinned colonist is in the way");
        Colony byHand = Inspired("Warden").HandSet("Warden", 9);
        byHand.Solve();
        Check(byHand.Owners("Warden").SequenceEqual(new[] { 2 }), "a colonist set by hand is in the way");
        Check(MayStop(byHand, "Warden"), "your own colonist is up");
        Colony alone = Inspired("Warden");
        alone.Solve();
        Check(MayStop(alone, "Warden"), "the inspired colonist is up");
    }

    private static void InspiredSleeperGetsAStandIn()
    {
        foreach (string job in new[] { "Doctor", "Warden" })
        {
            Colony c = Inspired(job, available: false);
            c.Solve();
            Check(c.Owners(job).SequenceEqual(new[] { 1, 2 }), $"{job}: at 1 are {string.Join(", ", c.Owners(job))}");
            Check(!GoesAfter(c, 1, job), job + ": the stand-in waits for a sleeper");
        }
    }

    private static void InspirationEnds()
    {
        var c = new Colony(3).Candidate("Warden", 1, 0.8f).Candidate("Warden", 2, 0.3f).Candidate("Warden", 3, 0.7f);
        c.Solve();
        c.Candidate("Warden", 2, 0.3f, inspired: true).Solve();
        Check(c.Owners("Warden").SequenceEqual(new[] { 2 }), "during: " + string.Join(", ", c.Owners("Warden")));
        // Somebody else is a little better by now.
        c.Candidate("Warden", 2, 0.3f).Candidate("Warden", 3, 0.82f).Solve();
        Check(c.Owners("Warden").SequenceEqual(new[] { 1 }), "after: " + string.Join(", ", c.Owners("Warden")));
        Check(!GoesAfter(c, 1, "Warden") && c.Solver.Inspired.Count == 0, "the inspiration is not forgotten");
    }

    private static void InspiredAndUrgentWork()
    {
        // As many doctors as without an inspiration.
        var bleeding = new ColonyMapMetrics { UrgentMedicalCount = 1 };
        Colony c = Inspired("Doctor", Need(bleeding, "Doctor", 8), m: bleeding);
        c.Solve();
        Check(c.Owners("Doctor").Count == WorkRoleSolver.DoctorsWanted(bleeding) && c.Owners("Doctor").Contains(1),
            "doctors for a bleeding patient: " + string.Join(", ", c.Owners("Doctor")));

        // An urgent job of their own does not put it off, because it is over after one try.
        c = Inspired("Warden").Candidate("Construction", 2, 1f, need: 1.3f).Candidate("Research", 2, 1f);
        c.Solve();
        Check(c.Owners("Warden").SequenceEqual(new[] { 2 }) && c.Owners("Construction").SequenceEqual(new[] { 2 }), "an urgent job of their own is in the way");
        Check(c.Solver.IsForcedP2(new WorkCellKey(2, Work("Research"))), "their other jobs are not lowered");
    }

    private static void InspiredDoctorIsAloneWhileCalm()
    {
        // After a bruise, a second doctor at 1 would take the operation next.
        foreach (ColonyMapMetrics calm in new[]
            { new ColonyMapMetrics(), new ColonyMapMetrics { RoutineMedicalCount = 1 }, new ColonyMapMetrics { HungryPatientCount = 1 }, new ColonyMapMetrics { RoutineMedicalCount = 6 } })
        {
            string patients = $"{calm.RoutineMedicalCount} to treat, {calm.HungryPatientCount} hungry";
            float need = Need(calm, "Doctor", 8);
            Colony c = Inspired("Doctor", need, m: calm);
            c.Solve();
            Check(c.Owners("Doctor").SequenceEqual(new[] { 2 }), $"{patients}: at 1 are {string.Join(", ", c.Owners("Doctor"))}");
            Check(c.Solver.OneDoctorWillDo(calm) && GoesAfter(c, 1, "Doctor"), patients + ": the others do not wait");
            Check(WorkRoleSolver.HasPatients(calm) == (calm.RoutineMedicalCount + calm.HungryPatientCount > 0), patients + ": wrong number of patients");

            c = Inspired("Doctor", need, available: false, m: calm);
            c.Solve();
            Check(!c.Solver.OneDoctorWillDo(calm) && c.Owners("Doctor").Contains(1), patients + ": nobody stands in for a sleeping doctor");

            // With surgery as a job of its own, treating patients has nothing to do with it.
            c = Hospital(calm, 8);
            foreach (int id in new[] { 1, 2 }) c.Candidate("FSFSurgeon", id, 0.9f, 0.95f, inspired: id == 2);
            c.Solve();
            Check(!c.Solver.OneDoctorWillDo(calm) && c.Owners("Doctor").Count >= 2, patients + ": too few doctors next to an inspired surgeon");
        }
        var bleeding = new ColonyMapMetrics { UrgentMedicalCount = 1 };
        Colony urgent = Inspired("Doctor", Need(bleeding, "Doctor", 8), m: bleeding);
        urgent.Solve();
        Check(!urgent.Solver.OneDoctorWillDo(bleeding) && WorkRoleSolver.HasPatients(bleeding), "one doctor for somebody in danger");
        urgent.Solver.ResetPass();
        Check(urgent.Solver.JobOfInspiredDoctor == null, "the inspired doctor is remembered");
    }

    private static void InspirationIsNamed()
    {
        PriorityFacts other = Chosen(0);
        other.LeftToInspired = true;
        other.FullListOf = 8;
        Check(AboutColonist(other).StartsWith("An inspired colonist does this for now, so everyone else leaves it to them.") && !AboutColonist(other).Contains("Already has"), AboutColonist(other));
        other.Priority = 4;
        Check(!AboutColonist(other).Contains("inspired"), AboutColonist(other));

        PriorityFacts f = Chosen(1, RoleAssignmentTag.CoverageOwner);
        f.Inspiration = "Inspired surgery";
        Check(AboutColonist(f).StartsWith("Main cook. Inspired surgery helps with this, so they go first."), AboutColonist(f));
        f.Priority = 2;
        Check(!AboutColonist(f).Contains("go first"), AboutColonist(f));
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

    private static void QualityWorkWaitsForSkill()
    {
        string[] waiting = { "Art", "Cooking", "FSFFabrication", "FSFMachining", "Fabricating", "Smithing", "Tailoring" };
        string marked = string.Join(" ", Profiles.Where(p => p.waitsForSkill).Select(p => p.workTypeDefName).OrderBy(n => n, StringComparer.Ordinal));
        Check(marked == string.Join(" ", waiting.OrderBy(n => n, StringComparer.Ordinal)), "these jobs wait: " + marked);

        // Colonist 1 is the best at the job and out. The others are up, unless told otherwise.
        bool StandsIn(string job, float best, float other, bool backSoon = true, float need = 0.6f, bool pinned = false, int asleep = 0)
        {
            bool waits = Profile(job).waitsForSkill;
            var c = new Colony(2 + asleep).Candidate(job, 1, 2f, need, false, backSoon, waits ? best : -1f);
            for (int id = 2; id <= 2 + asleep; id++) c.Candidate(job, id, 0.4f, need, id == 2, true, waits ? other : -1f);
            if (pinned) c.Pins[new WorkCellKey(1, Work(job))] = 1;
            c.Solve();
            Check(c.Workers(job).Contains(1), job + ": the best one lost the job");
            bool standsIn = c.Workers(job).Contains(2);
            Check(!standsIn || !c.Solver.IsLeftToSkilled(new WorkCellKey(2, Work(job))), job + ": has the job and is left out of it");
            return standsIn;
        }
        bool LeftOut(string job, float best, float other, float need = 0.6f, bool bestIsUp = false)
        {
            var c = new Colony(2).Candidate(job, 1, 2f, need, bestIsUp, true, best).Candidate(job, 2, 0.4f, need, true, false, other);
            c.Solve();
            return c.Solver.IsLeftToSkilled(new WorkCellKey(2, Work(job)));
        }
        foreach (string job in waiting)
        {
            Check(!StandsIn(job, 14, 1) && LeftOut(job, 14, 1), job + ": skill 1 stands in for 14");
            Check(!StandsIn(job, 14, 5, need: 1f) && LeftOut(job, 14, 5, 1f), job + ": skill 5 helps while 14 is asleep");
            Check(!StandsIn(job, 14, 1, asleep: 3), job + ": skill 1 stands in while others sleep");
            Check(!StandsIn(job, 14, 1, pinned: true), job + ": skill 1 stands in for a pinned sleeper");
            Check(StandsIn(job, 14, 6) && !LeftOut(job, 14, 6), job + ": skill 6 does not stand in");
            Check(StandsIn(job, 5, 2), job + ": skill 2 does not stand in for 5");
            Check(StandsIn(job, 14, 1, backSoon: false), job + ": waits for someone who is not back soon");
            Check(!LeftOut(job, 14, 1, bestIsUp: true), job + ": waits while the best one is up");
        }
        foreach (string job in new[] { "Doctor", "Hauling" }) Check(StandsIn(job, 14, 1), job + " waits");
    }

    private static void NobodyWaitsForSomeoneShutOut()
    {
        WorkTypeDef cooking = Work("Cooking");
        // The master sleeps, and the beginner is up. The map has these bills, each from the lowest to the highest skill.
        bool Cooks(int master, int beginner, params (int from, int to)[] bills)
        {
            var m = new ColonyMapMetrics();
            foreach ((int from, int to) in bills)
            {
                // As in the scan, which skips bills that add nothing.
                int levels = ColonyMapMetrics.Levels(from, to);
                if (m.AddsStartableLevels(cooking, levels)) m.AddStartableLevels(cooking, levels);
                Check(!m.AddsStartableLevels(cooking, levels), "the same bill is looked at twice");
            }
            var c = new Colony(2, m);
            foreach ((int id, int skill, bool up) in new[] { (1, master, false), (2, beginner, true) })
                if (m.CanStart(id, cooking, skill)) c.Candidate("Cooking", id, id == 1 ? 2f : 0.4f, 0.6f, up, !up, skill, waitsUpTo: m.WaitsUpTo(cooking, skill));
            c.Solve();
            bool cooks = c.Owners("Cooking").Contains(2);
            Check(cooks != c.Solver.IsLeftToSkilled(new WorkCellKey(2, cooking)), cooks ? "cooks and is left out of it" : "neither cooks nor waits");
            return cooks;
        }
        Check(Cooks(14, 3, (0, 7), (8, 20)), "waits for a master who may not do the bill for beginners");
        Check(Cooks(14, 3, (0, 20), (0, 7)), "a bill for beginners after one for all does not count");
        Check(!Cooks(14, 3, (0, 20)), "does not wait with a bill for all");
        Check(!Cooks(14, 3, (0, 15), (8, 20)), "does not wait for a master who may do it");
        Check(!Cooks(14, 1, (3, 7), (0, 20)), "does not wait, although the bill with a limit is not open to them");

        var last = new ColonyMapMetrics();
        last.AddStartableLevels(cooking, ColonyMapMetrics.Levels(0, 7));
        Check(last.WaitsUpTo(cooking, 3) == 7f && last.WaitsUpTo(Work("Art"), 3) > 20f, "the limit is wrong or counts for another job");
        last.Reset();
        Check(last.WaitsUpTo(cooking, 3) > 20f, "the last scan is remembered");
    }

    private static void BusySleeperKeepsQualityWork()
    {
        // Skills: 1 has Growing 12, Construction 11, Cooking 9. 2 has only Cooking 5. 3 has Growing and Construction 6, Cooking 0.
        // Scores as the game gives them, with the same need for each job.
        var c = new Colony(3);
        void Pass(bool night)
        {
            c.Candidate("Growing", 1, 1.23f, 0.6f, !night, night).Candidate("Growing", 3, 0.51f, 0.6f);
            c.Candidate("Construction", 1, 1.20f, 0.6f, !night, night).Candidate("Construction", 3, 0.54f, 0.6f);
            c.Candidate("Cooking", 1, 0.79f, 0.6f, !night, night, 9).Candidate("Cooking", 2, 0.36f, 0.6f, skill: 5).Candidate("Cooking", 3, 0.05f, 0.6f, skill: 0);
            c.Solve();
            Check(c.Owners("Cooking").SequenceEqual(new[] { 1 }), $"main cooks {(night ? "at night" : "by day")}: {string.Join(", ", c.Owners("Cooking"))}");
            Check(c.Solver.IsLeftToSkilled(new WorkCellKey(2, Work("Cooking"))) == night, night ? "skill 5 cooks all night" : "skill 5 waits by day");
        }
        Pass(night: true); // Nobody had the job before, as after loading.
        Pass(night: false);
        for (int i = 0; i < 3; i++) Pass(night: true);
        Pass(night: false);
    }

    private static void QualityWorkWaitsForTheSecondBest()
    {
        // 1 is the best and sick for long, 2 sleeps at night, 3 is always up. In bed, the best one may still score higher than 2.
        foreach (float sickScore in new[] { 1.5f, 3f })
        {
            var c = new Colony(3);
            void Pass(bool night)
            {
                c.Candidate("Tailoring", 1, sickScore, 0.6f, false, false, 14).Candidate("Tailoring", 2, 1.2f, 0.6f, !night, night, 12);
                c.Candidate("Tailoring", 3, 0.2f, 0.6f, skill: 1).Solve();
                if (!night) Check(c.Owners("Tailoring").Contains(2), "the second best is no main tailor by day");
                Check(!c.Workers("Tailoring").Contains(3), "skill 1 sews " + (night ? "at night" : "by day"));
                Check(c.Solver.IsLeftToSkilled(new WorkCellKey(3, Work("Tailoring"))) == night, night ? "skill 1 is not left out" : "skill 1 waits by day");
            }
            for (int day = 0; day < 2; day++)
            {
                Pass(night: false);
                Pass(night: true);
                Pass(night: true);
            }
            c.Candidate("Tailoring", 2, 1.2f, 0.6f, false, false, 12).Solve();
            Check(c.Workers("Tailoring").Contains(3), "nobody is back soon, and nobody sews");
        }
    }

    private static void StandInStaysWhenTheSecondBestIsBusy()
    {
        // 1 is sick for long. 2 is good but has four other main jobs, so 3 sews by day.
        // Good rivals take over some of the four at night, so 2 has fewer jobs then.
        string[] others = { "Growing", "Construction", "Mining", "PlantCutting" };
        // The same when 1 is a colonist you set yourself.
        foreach ((float rival, bool handSet) in new[] { (0.3f, false), (0.57f, false), (0.3f, true), (0.57f, true) })
        {
            var c = new Colony(7);
            if (handSet) c.HandSet("Tailoring", 1, available: false, skill: 14);
            void Pass(bool night, string when)
            {
                for (int i = 0; i < others.Length; i++)
                    c.Candidate(others[i], 2, 1.2f, 0.6f, !night, night).Candidate(others[i], 4 + i, rival, 0.6f);
                if (!handSet) c.Candidate("Tailoring", 1, 1.3f, 0.6f, false, false, 14);
                c.Candidate("Tailoring", 2, 0.79f, 0.6f, !night, night, 9);
                c.Candidate("Tailoring", 3, 0.37f, 0.6f, skill: 5).Solve();
                Check(c.Workers("Tailoring").Contains(3), $"nobody sews {when}, when rivals score {rival}, hand-set {handSet}");
                Check(!c.Solver.IsLeftToSkilled(new WorkCellKey(3, Work("Tailoring"))), $"the stand-in is left out {when}");
            }
            if (rival < 0.5f) Pass(night: true, "at night after loading");
            for (int day = 0; day < 3; day++)
            {
                Pass(night: false, "by day");
                Pass(night: true, "in the evening");
                Pass(night: true, "at night");
            }
        }
    }

    private static void TheWorkerSetsTheSkillToWaitFor()
    {
        // 2 is a master with two other main jobs, so 1 with skill 8 sews. At night both sleep, and 3 with skill 5 is good enough next to 1.
        bool StandsIn(bool yours)
        {
            var c = new Colony(3).Candidate("Mining", 2, 1.5f).Candidate("Construction", 2, 1.5f).Candidate("Tailoring", 2, 1.2f, available: false, backSoon: true, skill: 14);
            if (yours) c.HandSet("Tailoring", 4, available: false, backSoon: true, skill: 8);
            else c.Candidate("Tailoring", 1, 1.1f, available: false, backSoon: true, skill: 8);
            c.Candidate("Tailoring", 3, 0.4f, skill: 5).Solve();
            return c.Workers("Tailoring").Contains(3);
        }
        Check(StandsIn(yours: false), "skill 5 waits for a master who is too busy to sew");
        // You chose yours yourself, so they do not show who would be best.
        Check(!StandsIn(yours: true), "skill 5 does not wait for the master while yours is asleep");
    }

    private static void AnyCookWillDoWhenFoodIsShort()
    {
        bool Food(float nutrition, bool before) => ColonyAlerts.AnyCookWillDo(new ColonyMapMetrics { EdibleNutrition = nutrition }, 10, before);
        Check(Food(12, false) && Food(12, true), "waits with nearly no food");
        Check(!Food(16, false) && Food(16, true), "changes back and forth with some food");
        Check(!Food(30, false) && !Food(30, true), "does not wait with enough food");
        bool Meals(float meals, bool before, bool bill = true) =>
            ColonyAlerts.AnyCookWillDo(new ColonyMapMetrics { EdibleNutrition = 100f, FreshMealNutrition = meals, HasActiveMealBill = bill }, 10, before);
        Check(Meals(4, false) && Meals(4, true), "waits with nearly no meals");
        Check(!Meals(5, false) && Meals(5, true), "changes back and forth with a few meals");
        Check(!Meals(12, false) && !Meals(12, true), "does not wait with enough meals");
        Check(!Meals(0, true, bill: false), "does not wait although nobody ordered meals");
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

    /// <summary>A colony where everyone could be a doctor, with the need that these patients cause.</summary>
    private static Colony Hospital(ColonyMapMetrics m, int colonists = 16, float score = 0.9f) =>
        new Colony(colonists, m).Everyone("Doctor", score, Need(m, "Doctor", colonists));

    private static void DoctorsMatchThePatients()
    {
        void Same(ColonyMapMetrics m, int expected, string patients, int colonists = 16)
        {
            Colony c = Hospital(m, colonists);
            c.Solve();
            Check(c.Owners("Doctor").Count == expected, $"{patients}: {c.Owners("Doctor").Count} doctors instead of {expected}");
        }
        Same(new ColonyMapMetrics { RoutineMedicalCount = 1 }, 2, "1 routine");
        Same(new ColonyMapMetrics { RoutineMedicalCount = 2 }, 2, "2 routine");
        Same(new ColonyMapMetrics { RoutineMedicalCount = 5 }, 4, "5 routine");
        Same(new ColonyMapMetrics { RoutineMedicalCount = 10 }, 6, "10 routine");
        Same(new ColonyMapMetrics { HungryPatientCount = 1 }, 2, "1 hungry");
        Same(new ColonyMapMetrics { UrgentMedicalCount = 1 }, 4, "1 urgent");
        // One colonist who is on the ground and bleeding.
        Same(new ColonyMapMetrics { UrgentMedicalCount = 1, BleedingDownedCount = 1, RescueCount = 1 }, 6, "1 to rescue");
        Same(new ColonyMapMetrics { UrgentMedicalCount = 5 }, 12, "5 urgent");
        Same(new ColonyMapMetrics { UrgentMedicalCount = 7 }, 16, "7 urgent");
        Same(new ColonyMapMetrics { UrgentMedicalCount = 1 }, 3, "1 urgent in a small colony", 3);

        var nurses = new ColonyMapMetrics { RoutineMedicalCount = 1, HungryPatientCount = 9, Splits = SplitsFor("Nursing") };
        Check(WorkRoleSolver.DoctorsWanted(nurses) == 2, "nurses feed the patients, but doctors are called for it");
    }

    private static void PoorDoctorsAreCalledInDanger()
    {
        int Doctors(ColonyMapMetrics m)
        {
            Colony c = Hospital(m, score: 0.05f).Candidate("Doctor", 1, 2f, Need(m, "Doctor", 16)).Candidate("Doctor", 2, 1.8f, Need(m, "Doctor", 16));
            c.Solve();
            Check(c.Owners("Doctor").Contains(1) && c.Owners("Doctor").Contains(2), "a good doctor is not called");
            return c.Owners("Doctor").Count;
        }
        Check(Doctors(new ColonyMapMetrics { RoutineMedicalCount = 10 }) == 2, "poor doctors treat bruises");
        Check(Doctors(new ColonyMapMetrics { UrgentMedicalCount = 3 }) == 8, "poor doctors do not help in an emergency");
    }

    private static void SleepingDoctorsLeaveTheirPlace()
    {
        var urgent = new ColonyMapMetrics { UrgentMedicalCount = 1 };
        float need = Need(urgent, "Doctor", 16);
        Colony c = Hospital(urgent).Candidate("Doctor", 1, 2f, need, available: false).Candidate("Doctor", 2, 1.9f, need, available: false).Candidate("Doctor", 3, 1.8f, need, available: false);
        c.Solve();
        Check(c.Owners("Doctor").Count(id => id > 3) == 4, $"{c.Owners("Doctor").Count(id => id > 3)} of 4 doctors are up");
        Check(!c.Owners("Doctor").Contains(3), "a sleeper is called before those who are up");

        // Someone pinned at 3 does other work first.
        foreach (int priority in new[] { 1, 3 })
        {
            c = Hospital(urgent);
            c.Pins[new WorkCellKey(1, Work("Doctor"))] = priority;
            c.Solve();
            int expected = priority == 1 ? 3 : 4;
            Check(c.Owners("Doctor").Count == expected, $"{c.Owners("Doctor").Count} doctors instead of {expected} next to a pin at {priority}");
        }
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

    private static void WorkersPickTheirOwnFirstJob()
    {
        // As with "Hauling 1" for a robot: 1 comes first, 0 is not its job.
        string Jobs(ColonyMapMetrics m, int workers, params (string job, int priority)[] own)
        {
            List<WorkTypeDef> jobs = own.Select(o => Work(o.job)).ToList();
            for (int i = 0; i < workers; i++)
            {
                WorkTypeDef job = MechCoverage.BestJob(m, own, jobs,
                    (all, work) => all.First(o => o.job == work.defName).priority, work => Profile(work.defName));
                if (job != null) m.MechsByWork[job] = m.MechsOn(job) + 1;
            }
            return string.Join(" ", jobs.Select(m.MechsOn));
        }
        string Busy(int workers, params (string, int)[] own) => Jobs(new ColonyMapMetrics { HaulableCount = 20, FilthCount = 20 }, workers, own);
        void Same(string actual, string expected, string what) => Check(actual == expected, $"{what}: {actual} instead of {expected}");

        Same(Busy(1, ("Hauling", 1), ("Cleaning", 2)), "1 0", "hauling first");
        Same(Busy(1, ("Hauling", 2), ("Cleaning", 1)), "0 1", "cleaning first");
        Same(Busy(3, ("Hauling", 1), ("Cleaning", 2)), "2 1", "the third one finds no more items");
        Same(Busy(4, ("Cleaning", 1), ("Hauling", 0)), "4 0", "hauling is not their job");
        Same(Busy(2, ("Doctor", 1), ("Firefighter", 1)), "0 0", "emergency jobs stay with colonists");
        Same(Jobs(new ColonyMapMetrics(), 2, ("Mining", 1), ("Hauling", 2)), "0 2", "they stand by to haul");
        try
        {
            Work("Hauling").naturalPriority = 400;
            Same(Busy(1, ("Cleaning", 3), ("Hauling", 3)), "0 1", "with the same number, the order of the Work tab");
        }
        finally
        {
            Work("Hauling").naturalPriority = 0;
        }
    }

    private static void BusyRobotsAreNotHaulers()
    {
        var own = new Dictionary<WorkTypeDef, int>();
        ColonyMapMetrics Count(int robots, ColonyMapMetrics m, params (string job, int priority)[] jobs)
        {
            own.Clear();
            foreach ((string job, int priority) in jobs) own[Work(job)] = priority;
            for (int i = 0; i < robots; i++)
            {
                WorkTypeDef job = MechCoverage.BestJob(m, own, own.Keys.ToList(), (all, work) => all[work], work => Profile(work.defName));
                if (job != null) m.MechsByWork[job] = m.MechsOn(job) + 1;
            }
            MechCoverage.KeepSimpleRobots(m, work => Profile(work.defName));
            return m;
        }
        (string, int)[] all = { ("Doctor", 1), ("Hauling", 2), ("Cleaning", 3), ("Cooking", 2), ("Construction", 2) };
        Work("Cooking").naturalPriority = 1100;
        Work("Construction").naturalPriority = 900;
        Work("Hauling").naturalPriority = 300;
        try
        {
            ColonyMapMetrics m = Count(3, new ColonyMapMetrics { HaulableCount = 36, ConstructionTaskCount = 60 }, all);
            Check(m.MechsByWork.Count == 0 && m.RobotWork.Count == 0, "robots that build count as haulers");
            Check(!MechCoverage.Covers(m, Work("Hauling"), NeedSensorKind.Hauling), "robots that build keep up with hauling");

            var kitchen = new ColonyMapMetrics { HaulableCount = 20 };
            kitchen.ActiveBenchesByWork[Work("Cooking")] = 1;
            Check(Count(1, kitchen, all).MechsByWork.Count == 0, "the only robot cooks and counts as a hauler");
            kitchen.MechsByWork.Clear();
            Count(3, kitchen, all);
            Check(kitchen.MechsOn(Work("Hauling")) == 2 && kitchen.MechsOn(Work("Cooking")) == 0 && kitchen.RobotWork.SetEquals(new[] { Work("Hauling") }),
                $"one stove leaves {kitchen.MechsOn(Work("Hauling"))} of 3 robots to haul");

            Check(Count(1, new ColonyMapMetrics { HaulableCount = 20 }, all).MechsOn(Work("Hauling")) == 1, "a robot without other work does not haul");
            m = Count(1, new ColonyMapMetrics { HaulableCount = 20 }, ("Hauling", 1), ("BasicWorker", 2));
            Check(m.MechsOn(Work("Hauling")) == 1, "a plain hauling robot does not count");
        }
        finally
        {
            foreach (string job in new[] { "Cooking", "Construction", "Hauling" }) Work(job).naturalPriority = 0;
        }
    }

    private static void RobotsAreNamed()
    {
        string Text(int workers, bool robots)
        {
            var m = new ColonyMapMetrics { FilthCount = 40 };
            if (robots) m.RobotWork.Add(Work("Cleaning"));
            if (workers > 0) m.MechsByWork[Work("Cleaning")] = workers;
            return AboutJob(new PriorityFacts { JobIsManaged = true }, m, "Cleaning");
        }
        Check(!Text(0, true).Contains("obots"), Text(0, true));
        Check(Text(2, true).EndsWith("Mechs and robots on this job: 2."), Text(2, true));
        Check(Text(3, true).EndsWith("Mechs and robots on this job: 3, enough to keep up."), Text(3, true));
        Check(Text(2, false).EndsWith("Mechs on this job: 2."), Text(2, false));

        // One robot cleans, and mechs do the rest.
        var mixed = new ColonyMapMetrics { FilthCount = 40, HaulableCount = 40, MineCount = 40 };
        mixed.MechsByWork[Work("Cleaning")] = 1;
        MechCoverage.KeepSimpleRobots(mixed, work => Profile(work.defName));
        foreach (string job in new[] { "Cleaning", "Hauling", "Mining" })
        {
            mixed.MechsByWork[Work(job)] = 2;
            string text = AboutJob(new PriorityFacts { JobIsManaged = true }, mixed, job);
            Check(text.EndsWith(job == "Cleaning" ? "Mechs and robots on this job: 2." : "Mechs on this job: 2."), job + ": " + text);
        }
        mixed.Reset();
        Check(mixed.RobotWork.Count == 0, "robots that left are still named");
    }

    private static void MagazinesCallForAmmo()
    {
        ColonyMapMetrics Turrets(int count, int rounds, int size = 100, bool needsGunner = false, bool ownJob = false)
        {
            var m = new ColonyMapMetrics();
            m.Splits.Rearming = ownJob;
            for (int i = 0; i < count; i++) m.AddMagazine(rounds, size, needsGunner);
            return m;
        }
        void Counts(ColonyMapMetrics m, int needed, int critical, string what) =>
            Check(m.RearmNeededCount == needed && m.CriticalRearmCount == critical, $"{what}: {m.RearmNeededCount} low and {m.CriticalRearmCount} empty");

        Counts(Turrets(4, 0), 4, 4, "empty");
        Counts(Turrets(4, 1), 4, 0, "one round left");
        Counts(Turrets(4, 50), 4, 0, "half");
        Counts(Turrets(4, 51), 0, 0, "more than half");
        Counts(Turrets(4, 100), 0, 0, "full");
        Counts(Turrets(2, 0, size: 1, needsGunner: true), 2, 0, "mortars without a shell");
        Counts(Turrets(2, 1, size: 1, needsGunner: true), 0, 0, "loaded mortars");

        Check(Need(Turrets(4, 0), "Hauling", 8) >= Crunch, "empty turrets are not urgent");
        Check(Need(Turrets(4, 40), "Hauling", 8) is > CoverageThreshold and < Crunch, "low turrets are ignored or urgent");
        Check(Need(Turrets(4, 90), "Hauling", 8) < CoverageThreshold, "full turrets call haulers");
        Check(Need(Turrets(4, 0, ownJob: true), "FSFRearming", 8) >= Crunch, "empty turrets do not call Rearming");
        Check(Need(Turrets(4, 0, ownJob: true), "Hauling", 8) < CoverageThreshold, "Hauling still counts what Rearming does");

        var alerts = new List<ColonyAlert>();
        ColonyAlerts.Fill(Turrets(4, 0), 8, alerts);
        Check(alerts.Exists(a => a.Key == "AWS_AlertLowFuel" && a.Count == 4), "no alert for empty turrets");
        ColonyAlerts.Fill(Turrets(4, 40), 8, alerts);
        Check(!alerts.Exists(a => a.Key == "AWS_AlertLowFuel"), "an alert for turrets that can still fire");

        // Nothing to bring: the player is told, but no hauler is called.
        var noFuel = new ColonyMapMetrics { EmptyWithoutFuelCount = 3, TotalRefuelableCount = 3 };
        ColonyAlerts.Fill(noFuel, 8, alerts);
        Check(alerts.Exists(a => a.Key == "AWS_AlertLowFuel" && a.Count == 3), "no alert for generators without fuel");
        Check(Need(noFuel, "Hauling", 8) < CoverageThreshold, "haulers are called although there is no fuel to bring");
        noFuel.Reset();
        Check(noFuel.EmptyWithoutFuelCount == 0, "generators without fuel are counted twice");
    }

    // --- Helpers ---

    private sealed class Colony
    {
        public readonly WorkRoleSolver Solver = new WorkRoleSolver();
        public readonly ColonyMapMetrics Metrics;
        public readonly Dictionary<WorkCellKey, int> Pins = new Dictionary<WorkCellKey, int>();
        private readonly Dictionary<WorkTypeDef, List<WorkCandidate>> _candidates = new Dictionary<WorkTypeDef, List<WorkCandidate>>();
        private readonly Dictionary<WorkTypeDef, float> _needs = new Dictionary<WorkTypeDef, float>();
        private readonly List<HandSetJob> _handSet = new List<HandSetJob>();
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

        public Colony Candidate(string job, int id, float score, float need = 0.5f, bool available = true, bool backSoon = false, float skill = -1f, float? fitness = null, bool inspired = false, float waitsUpTo = float.MaxValue)
        {
            WorkTypeDef work = Work(job);
            if (!_candidates.TryGetValue(work, out List<WorkCandidate> list)) _candidates[work] = list = new List<WorkCandidate>();
            list.RemoveAll(c => c.PawnId == id);
            list.Add(new WorkCandidate(id, available, fitness ?? score, score, backSoon, skill, inspired, waitsUpTo));
            _needs[work] = need;
            return this;
        }

        public void Nobody(string job) => _candidates[Work(job)].Clear();

        /// <summary>A job at 1 of a colonist the player looks after. Call it from left to right.</summary>
        public Colony HandSet(string job, int id, bool available = true, bool backSoon = false, float skill = -1f)
        {
            _handSet.Add(new HandSetJob(id, Work(job), available, backSoon, skill));
            return this;
        }

        public void Solve(bool remember = true)
        {
            Dictionary<WorkTypeDef, WorkScheduleProfileDef> profiles = _candidates.Keys
                .Where(w => Profile(w.defName) != null).ToDictionary(w => w, w => Profile(w.defName));
            Solver.ResetPass();
            Solver.SolveTwoPass(_size, Pins, _candidates, _needs, profiles, Metrics, remember, _handSet);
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
