# Changelog

## 1.11.0

- Crops now count as ripe only when they are fully grown, because growers leave them alone until then. Before, colonists
  were moved to Growing too early and found nothing to pick.
- Empty tiles in your fields now call growers even while a few crops are ripe. Before, sowing waited until the last ripe
  crop was picked.
- New alert: Unripe crops at risk. It warns you when frost or toxic fallout is about to kill crops that are not fully
  grown but can already be harvested. The game's own Harvest order saves part of the crop, and plant cutting becomes urgent
  once you give it. Nothing is harvested early unless you order it.
- Colonists who are sick in bed, in labor, exhausted after giving birth or packing a caravan now count as away, so someone
  else does their jobs. Getting up to eat does not give a patient their jobs back. Before, a cook with the flu could stay the
  only cook.
- Cooking, smithing, tailoring and art now wait for your skilled colonist. While they sleep or are away for less than half a
  day, colonists with a skill below 6 who are much worse no longer waste materials. When food is short, anyone may cook. A
  beginner with a bill that your skilled colonist may not do, such as one for skill 0 to 7, does not wait.
- As many doctors are called as your patients need. One or two bruises call two doctors, where before half the colony
  stopped working. Colonists who are poor at medicine are called only when somebody is in danger.
- Doctors who are asleep no longer count as called, so an emergency at night gets more doctors who are up.
- Poor eyesight counts for doctors, hunters, miners and researchers. A half-blind doctor is no longer chosen over someone
  nearly as skilled who sees well. The panel under the Work tab tells you.
- Downed mechs no longer call doctors, because nobody can carry them to a bed.
- Colonists whose priorities you set yourself now count. When yours has cooking at 1, Auto no longer picks another main cook
  next to them. While yours sleeps or is away, someone may stand in. Only the first two jobs at 1 that have enough work
  count for each colonist, so setting everything to 1 does not leave your colony short of workers.
- Whoever stands in for a main worker who sleeps or is away now goes back to their own work soon after that colonist is up
  again. A second cook goes on while meals are short. Before, they could keep the job at 1 for good.
- A colonist whose best job you pinned to 0 is now used for their second-best job. Before, the pinned job still counted as
  their speciality.
- A job whose importance you set to 0 now goes to your best colonist for it, without helpers. Before, it went to whoever
  came first in the list, however bad they were at it.
- Inspirations for surgery, recruiting and taming no longer go to waste. While an operation, a prisoner to recruit or an
  animal to tame is waiting, the inspired colonist becomes the main worker for it, and everyone else leaves it to them. When
  patients need care, other doctors still help, but only after their other work, or at once when somebody is in danger. Once it
  is done, all is as before. An inspired doctor with less than half the Medicine level of your best one does not take over
  operations.
- Bills to cremate bodies or burn clothes now call a hauler as soon as there is something to burn. Before, a single body
  could lie there for days, because nobody had hauling.
- Someone now suppresses entities that are more active than you allow, also when you have no prisoners or slaves.
- A job now goes to someone who may do what is waiting. With a bill limited to skill 0 to 8, your level 4 cook cooks instead
  of the master. Devilstrand calls a grower with a high enough skill, a bill set to one colonist goes to that colonist, and
  a bill set to any slave goes to your best slave for it. The panel under the Work tab says which skill is needed.
- Building mechs, making subcores and repairing mechs now goes to your mechanitor. Before, it could go to your best
  crafter, who cannot do it.
- Combat Extended: turrets now call someone to bring ammo once they are half empty, and urgently when one that fires on its
  own is out. Before, they could stay empty while everyone did other work. A turret is left out while the ammo it wants is
  not on the map.
- An empty turret or generator that nobody can reach no longer calls haulers and no longer keeps an alert on.
- Forbidden turrets and buildings with automatic refueling switched off no longer call haulers and no longer keep an alert on.
- Empty generators and turrets no longer call haulers while there is no fuel for them on the map. The
  low fuel alert stays on, except for Combat Extended turrets.
- Fermenting barrels only count as work when there is wort to fill them with or beer to take out.
- Colonists no longer drop what they carry because Auto turned their job off on the way.
- Misc. Robots: hauling and cleaning robots now count like mechs, also without Biotech. Colonists leave those jobs to them
  while they keep up, and one colonist stays ready. Robots with many jobs count only while they have nothing else to do.
- Misc. Training: colonists who can fight now practise in their spare time. The job gets the last number once you have built
  a target, and stays empty without one. Before, someone always had it as a main job.
- Jobs from other mods that Auto cannot count no longer keep their worker from getting other jobs.
- Complex Jobs: with the option "Anomaly Tasks In Dark Study", someone now questions prisoners and moves, executes or
  releases entities. Before, nobody had Dark Study while there was nothing to study.
- Pins keep their number when you switch single jobs on or off in Complex Jobs, or add or remove another mod with its own
  jobs. Before, a pinned job could end up at 0 or at the number of another job. It works for games saved with this version.
- Scanners for minerals now count. Before, nobody had the scanning job of Job Splitter, and nobody went to a scanner while no
  research project was chosen.
- Search and Rescue: a rescue point no longer keeps the whole colony on rescue duty while nobody is hurt.
- When an urgent job is over, a colonist's other main jobs stay at 2 for up to an hour of game time before they go back to 1,
  in case the next urgent job comes soon. Doctors who are not needed for a patient keep their number.
- Colonies of about 4 cook more and research less than before. In colonies of fewer than 8, others haul and clean first, so
  your best researcher keeps some time for the bench.
- A colonist with a job pinned to 0 is no longer kept free of hauling and cleaning for that job.
- Updates are faster.

## 1.10.0

- Now supports Vehicle Framework and Vanilla Vehicles Expanded. Damaged vehicles get repaired, empty ones refueled,
  and someone loads, paints, upgrades or restores them when you ask for it.
- Now supports Vehicles at Work. When a vehicle is left outside its parking lot, someone who may drive it parks it.
- Now supports all 14 extra jobs you can switch on in Complex Jobs, such as taming, painting or clearing snow.
  Each one follows its own work. Self-tending goes only to colonists who have it switched on, and pruning a Gauranlen
  tree only to the colonist connected to it.
- Now supports Vanilla Fishing Expanded without Odyssey, and Vanilla Books Expanded. Someone fishes while there is an open
  fishing zone, and writes while there is a book to write. Before, someone was always kept on both.
- Now supports the traps in Vanilla Furniture Expanded - Security. When you order traps to be rearmed, someone does it.
- Many tasks that other mods add to a job are now noticed. Before, a job with nothing else to do could go to nobody,
  and the task was left waiting.
- Ritual spots no longer count as damaged buildings. Before, they could keep a colonist on repairs with nothing to repair.
- Better wording in all translations. Corrections are still welcome.
- Known issue: Search and Rescue together with Smart Medicine can make the game stutter while a doctor walks to a patient.
  It comes from how those two mods work together. The mod description says what you can do.

## 1.9.2

- Hurt and sick colonists now go to bed before working. Auto keeps Patient and Bed rest at 1. Before, both stayed
  at 3 while other jobs got 1, so a bleeding colonist could finish mining first. Your pins, colonists you set to
  manual, and boxes that are not assigned stay as they are.
- When everyone who usually does a job is asleep, hurt, drafted or in a mental break, someone who is up now gets it.
- Pinning a job as not assigned for your best worker now makes someone else the main worker for it. Before, the
  job could end up with nobody.
- After you lower the highest number in the settings, no colonist keeps a number above it.

## 1.9.1

- Hauling and cleaning keep their main worker until nothing is waiting. Before, a colony could lose and regain
  its main hauler many times a day.
- Hauling and cleaning no longer pass to someone else who is only slightly better at them.
- A rebelling slave no longer counts as available, so someone else becomes the main worker for their jobs.
- Babies no longer get jobs that other mods add.
- Children no longer get animal training from Complex Jobs as if it were a simple chore.
- Now also in Japanese. This is a first draft, so corrections are welcome.

## 1.9.0

- Your working mechs now count. When they keep up with hauling or cleaning, one colonist stays ready as a backup
  instead of having it as a main job. When they charge, escort or fall behind, colonists take over again.
- Other jobs that mechs help with, such as growing or cutting plants, pull in fewer extra colonists.
- The panel under the table now says how many mechs are on a job, and whether they keep up with hauling and cleaning.
- Weak spots no longer lists a job that only one colonist can do when mechs help with it.
- Mortars no longer count as almost out of ammo before the game allows a refill. Before, a colonist could be kept
  on rearming with nothing to do.

## 1.8.1

- Now also in Spanish and Korean. These are first drafts, so corrections are welcome.
- With Larger text on, the values above the sliders in the settings are no longer cut off at the bottom.

## 1.8.0

- Now supports Job Splitter. Each of its jobs follows its own work: tamers follow tame orders, butchers also slaughter,
  one colonist can both refuel and rearm, and jobs you switched off in its settings are left out.
- Now supports Hospitality. Someone entertains guests when you chose to entertain or make friends with at least one of them,
  and nobody is kept waiting for guests who are not there.
- Haulers now also go to fermenting barrels when there is nothing else to haul.

## 1.7.0

- New What changed list: see who got or lost a job, when, and how much work was waiting at that moment.
- New Weak spots list: see which jobs depend on one colonist or have nobody who is good at them,
  and who has a passion for it and could learn it fastest.
- Click something under Needs attention to go to it on the map. Click it again later for the next one.
- The mod's windows and its parts of the Work tab use a more modern font that is already on your computer.
  You can turn this off under Accessibility.
- See how long an update takes, under Advanced.
- Now also in Simplified Chinese, Russian and German. These are first drafts, so corrections are welcome.
- After loading a save, updates no longer run at half speed for a while.
- The panel under the Work tab no longer says you changed the importance of a job when it is at its normal value.

## 1.6.0

- New settings menu with a cleaner, modern look and five sections: General, Job importance, Learning, Accessibility and Advanced. Every option now has a short explanation.
- Resetting settings, resetting job importance, forgetting what the scheduler learned and unpinning everything now ask first.
- New Work tab bar with larger buttons that have icons.
- The Work tab now shows what needs attention, such as fires, low meals, ripe crops or loose animals. Before, this was hidden in a tooltip.
- Point at a priority box and a panel under the table says why it has that number, with real numbers from your colony:
  the colonist's skill and rank, who the main worker is, and how much work is waiting.
- Small icons in the priority boxes: a star for the main worker, a plus for helpers and a lock for pins.
  A line under the table explains them.
- The A and X next to each colonist are now a robot (Auto) and a hand (set by you).
- New pin list: see every pinned job and unpin them one by one.
- New legend that explains the icons in the Work tab. Click the line under the table to open it.
- New accessibility settings: color-blind friendly numbers, larger text and less motion.
- Healthy babies no longer count as someone to rescue or as hungry patients. Before, a baby out of bed could pull
  several colonists into doctoring.

## 1.5.0

- Auto on/off, pins and excluded colonists now apply to the whole save instead of one map. Existing saves carry over.
- Handling, Smithing, Tailoring, Art, Fishing and Dark Study now follow the work that is really waiting.
  Before, someone was always kept on them, and loose animals did not raise Handling.
- The same for Complex Jobs: harvesting, drilling, drugs, machining, fabrication, production, transport, cremating,
  delivery, hauling and scanning.
- Cooking follows how many fresh meals are left. Before, a big stock of raw food or survival packs hid a meal shortage.
  It also gets a second cook while a meal bill is waiting and there are less than two days of meals.
- "Mine vein" orders count as mining work.
- Auto no longer switches itself off after loading a save that has manual priorities turned off.
- Looking at the scores no longer changes priorities.
- New button in the mod settings: Restore Original Priorities. It turns Auto off and undoes what the scheduler changed.
- Pinning is middle-click only. The description also mentioned Alt+click, which never worked.
- The interface can now be translated.
- The colony tooltip no longer shows a drill count without its label.

## 1.4.6

- No release notes were recorded.

## 1.4.5

- Snap Out! support: wardens calm colonists having a mental break, and it shows in the Work tab tooltip.

## 1.4.4

- Reviewed all jobs, construction and warden work, for vanilla and expanded work tables.

## 1.4.0 and 1.4.1

- Weathering support, a spoilage warning 1.5 days ahead, adaptive update rate, and a fix for blight cutting emergencies.

## 1.3.0

- Every active job gets an owner first, then helpers. Smooth handoffs, specialist protection, mood-aware scoring,
  new Work tab header, and a fix for Manual priorities reverting.

## 1.2.0

- Moved the per-colonist toggle so it no longer overlaps names.

## 1.1.0

- Haul+ and Field Rescue weighting, score inspector, in-game settings, pin learning, Work tab controls,
  active job highlight, child work profiles, and practice weighting.
