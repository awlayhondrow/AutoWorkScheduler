# Changelog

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
