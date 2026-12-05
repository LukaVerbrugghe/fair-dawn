# Fair Dawn – Game Design Document

Nov 22, 2026 · @Luka Verbrugghe

## 1. Vision and pillars

Fair Dawn (working title) is a 2D top-down naval artillery game about operating a ship's fire-control machinery. The player gathers bearings and ranges, enters them into a fire-control computer, sets the result on physical-feeling wheels and levers, fires, and corrects from where the shells land. It is inspired by *Iron Nest: Heavy Turret Simulator* (single-player, first-person), but is 2D, has no manual maths, and adds multiplayer. It plays solo, co-op (players split the panels) and PvP. The campaign is the default mode, and at its heart is a moral question: every order can be accepted or refused, and the player lives with what follows.

Design pillars, in priority order:

1. **Operating is the fun.** Wheels, levers and dials; every action takes time. Gameplay comes first, and atmosphere supports it.
2. **Every order is a moral decision.** Accepting or refusing orders, civilians, reputation and consequences are almost as important as firing, and are what make the game unique.
3. **The computer calculates, the player supplies the data.** No mental arithmetic. The skill is gathering good data, entering it correctly and correcting from results.
4. **Information is a weapon, and never complete.** Every shot reveals your position. The player often has to make a calculated guess and adjust. Your own position can also be uncertain.
5. **One system, many modes.** Panels share one game state. A mode only decides who sits at which panel.
6. **Cut what is not fun.** Every mechanic must offer a decision, a skill or time pressure. Playtest gates (section 11) enforce this.

**Two layers.** Moral weight is nearly as important as firing and is what makes the game unique. The campaign, where it lives, is the default mode and not a later add-on. Layer 1 (operating, calculating, plotting) must carry freeplay, co-op and PvP on its own. Layer 2 (orders from several voices, reputation, civilians, dilemmas) belongs to the campaign. The lore, the four voices and example messages are in the separate World Bible.

## 2. Setting and scope of version 1

The setting is naval: a gun ship at sea, in a loose early-20th-century diesel-era style. Atmosphere matters (dieselpunk: wheels, levers, physical buttons). The art direction will be worked out in a dedicated session before development starts; gameplay still comes first.

| In version 1 | Later |
| --- | --- |
| Own ship stationary, position known | Movement, dead reckoning, position fixes (step 7) |
| One gun, three ammunition types | More guns, more ammo types |
| Grid map with coordinates and zoom | Free-form chart tools |
| Campaign (default mode) with a test-fire mission and a story slice after step 5; freeplay against bots and static targets | Full campaign content (step 8) |
| Local / LAN co-op and 1v1 PvP | Online play with lobbies: friends-only and public with simple matchmaking (after step 6) |

## 3. Core loop and phases

A firing cycle has six phases. Loading and laying (aiming) can run in parallel, which is where time pressure and co-op coordination come from.

**Cards carry the cycle.** Information arrives as cards: orders, observations and wind readings reach the command post through the intercom printer. Instructions leave as cards: the player prints a fire-order card and sends it through the pneumatic tube, and the gun house, magazine and director all act on the same card. Handing cards from panel to panel is the connective tissue between the phases and between the players.

| # | Phase | What the player does | Fun test (decision / skill / pressure) |
| --- | --- | --- | --- |
| 1 | Plan | Read orders and bearings, pick target and ammunition, decide how many shots to risk | Decision: which target, which ammo. Pressure: enemy may find you |
| 2 | Calculate | Enter coordinates into the fire-control computer; read back bearing, elevation, charge, flight time | Skill: enter data correctly. Pressure: time |
| 3 | Load | Move the chosen shell and charge into the gun | Weakest phase: needs a real action (order, weight, timing), otherwise merge into Lay |
| 4 | Lay | Turn wheels and levers until the gun matches the computed values | Skill: precise turning. Pressure: slow mechanics |
| 5 | Fire | Fire, wait for the flight time, watch the impact | Tension: waiting for the splash |
| 6 | Correct | Compare impact to target, adjust (e.g. 50 m left, 100 m over), return to 2 | Closes the loop; without it the game is one shot per target |

Failure and feedback: a missed shot always shows where it landed, so the player can decide whether the error came from the target estimate, own position, wind or dispersion.

**Calculated guesses.** The player does not always have all the data. A target position may only be an estimate from crossing bearings, or a wind reading may be old. The player makes a calculated guess, fires and adjusts, so correcting is a core part of play and not a fallback.

**Soft death.** A ship at zero hull integrity is disabled, not sunk. The crew must repair before it can act again, and one more hit during repair sinks it. Sinking is final for every ship, including the player's: a sunk player ship is game over, and in PvP it ends the match. The repair time is a tunable parameter and decides how long a disabled ship stays vulnerable. A ship that is disabled but not hit again survives, so a close fight can end with both ships crippled. There are no separate hit zones. In co-op, repairing is one person's task; in solo it competes with firing.

**Phase 0: review orders.** In the campaign, every mission starts at an orders desk, in the style of *Papers, Please*. The player checks each printed order card (seal, signing name, date, reference number, issuer) against the rulebook and accepts or refuses it. New rules arrive during the campaign. Keep the desk short: one to three cards per mission, so the fire-control phases remain the bulk of play. This needs a card generator that can produce valid and invalid cards from the current rulebook.

## 4. Stations and physical controls

The ship is divided into panels, one per physical location. Switching between panels is instant. A panel has at most one player, and a player may hold several panels. All panels read and write one shared ship state. A persistent frame on every panel shows the clock, the alert meter (how well the ship is currently being plotted) hull status, and a repeat of the intercom lamp (red, yellow or green) that lights when a new message has arrived, so the player notices it from any room. A lever next to the clock speeds up time while reports update; in co-op every player must pull it, so nobody can speed up time for the others.

Machinery keeps running after the player switches away: the gun keeps turning to the values that were set, the hoist keeps lifting. A single player can therefore start a long action and work at another panel while it finishes.

**Moving between panels.** Panels are arranged in the order they sit in the ship, and the player moves between neighbours with arrows, so the bridge, high up on the ship, is reached by going up. Proposed order from top to bottom: bridge, command post, gun house, magazine, damage control. More panels can be added later.

| Panel | Location | Contains | Phase | Version |
| --- | --- | --- | --- | --- |
| Command post | Plotting table and fire-control room | Grid map, ruler, bearing lines, intercom, fire-control computer (dials, digit rings, outputs), card printer, orders desk with rulebook | Review orders, plan, calculate, correct | 1 (orders desk in the campaign) |
| Magazine | Shell room | Shell and charge selection, card slot, hoist lever | Load | 1 |
| Gun house | Turret | Bearing wheel, elevation wheel, card slot, dials, firing lever, wind gauge, checklist | Lay | 1 |
| Damage control | Engine room | Repair levers | Repair | After step 4 |
| Bridge | Wheelhouse | Steering wheel, engine telegraph, compass | Navigate | 2 |
| Quarters | Cabin | Newspaper, letters, requisitions, daily save | Between missions | Campaign |

Control rules:

- Wheels are turned by circular mouse drag, levers by vertical drag. The mapping is physical-feeling: limited rotation speed and a little inertia, so a large correction takes seconds.
- The target value from the computer and the current gun value are both shown, so the player can see how far off they are.
- Every speed and delay is a named parameter (section 5), so feel can be tuned without code changes.

**Cards are instructions.** The command post prints a fire-order card (target coordinates, bearing, elevation, charge, shell). The player drags the card into a slot to pass it to another panel, and the receiving panel shows its part of the order: the gun house shows the bearing and elevation to match, the magazine shows which shell and charge to load. Cards travel by pneumatic tube, which adds a short travel time (few seconds) and lets a teammate see that a card has arrived.

**Command post: control inventory (first draft)**

The intercom is the printer for orders, messages and reports. Players talk to each other outside the game, so it is not a voice channel. The intercom printer (left) only receives; the card printer (right) only prints the player's own cards.

| Element | What it does |
| --- | --- |
| Intercom printer | On the left of the command post; it only receives. Prints every incoming item. A lamp shows urgency: red for something that needs a decision (an order or request), yellow for an observation, green for good news such as "target destroyed". Items are dragged to the work zone to read. |
| Rulebook slot | Next to the intercom. The rulebook is dragged to the work zone to be read, like a message. |
| Work zone and chart | The gridded chart is also the desk. Cards are placed on it. Zooming subdivides the grid. |
| Chart markers | Mark ships, observers and targets. |
| Ruler tool | Measures distance. While plotting, the bearing is always shown. |
| Scratch pad | When a line is drawn for a shot, its distance and bearing are copied to the pad automatically. |
| Digit rings | Rings of numbers, like a combination lock, used to enter bearing and range. Every other input has its own control. |
| Print lever | Pulled after the numbers are set; the fire-order card comes out of the card printer on the right, onto a pre-printed blank card. This printer prints only the player's own cards, one card per pull. |
| Pneumatic tube | Two tubes, one per destination (gun house and magazine). A card dropped in a tube arrives after a few seconds. |
| Bin | Discards cards. |
| Stamp | Accept or refuse an order after checking it against the rulebook. |
| Clock and frame | The persistent frame (clock, alert meter, hull) shown on every panel. |

**Intercom lamp colours.** Red means a decision is needed: an order, a request from Aurora Industries, or a personal message from the Empress. Yellow means information: observations, wind readings. Green means a result: target destroyed, well done. This must be documented clearly in the rulebook and in the game.

**Fire-control computer: one control per input**

Every input has its own control. Large numbers (bearing and range) use digit rings, like a combination lock; small numbers use a wheel or lever. Proposed set (to be tuned):

| Input | Range | Control |
| --- | --- | --- |
| Target bearing | 000 to 359 | Digit rings (three) |
| Target range | up to about 20,000 m | Digit rings (five) |
| Wind speed | small number | Wheel |
| Wind direction | compass points | Rotary dial |
| Shell type | 3 types in version 1 | Selector knob |
| Charge | 3 charges | Lever for the number of charges. A lamp turns red when the charge is too little for the range. |
| Low or high trajectory | two choices | Switch |
| Correction, range and bearing | small offsets | Two wheels |

The player reads the scratch pad, enters the values, and pulls the print lever. One pull prints one fire-order card, with the computer's results (bearing, elevation, charge, flight time) printed on it. Pulling again prints a copy of the same card if nothing has changed, and a new card with a new number if the inputs have changed; a newer card replaces an older one.

**Card halves.** A fire-order card has a perforated line down the middle. When it comes out of the printer it breaks into two halves with the same card number: the gun half (bearing and elevation) and the magazine half (shell and charge). Each half goes into the tube of its destination. A solo player carries both; in co-op the halves let two players work in parallel. Pulling the lever again prints a new pair, and a newer number replaces the older one on both halves.

**Command post layout, version 1.** The panel follows the False Echo approach: what is used often is large and visible, what is used rarely is hidden in drawers and flaps.

- **Top:** the persistent frame (clock, alert meter, hull status, message lamp, panel arrows).
- **Left:** the intercom printer, large, with its lamp. Items are dragged from it to the work zone.
- **Middle:** the work zone, a large grid chart. Cards, letters and the rulebook are laid on it, and the scratch pad sits in a corner. Tools appear on it only when opened.
- **Right of the work zone:** the card printer, large, with the print lever and the copies dial. The two pneumatic tubes, one per destination, are always visible next to it, each with an indicator for a card in transit.
- **Bottom:** the fire-control computer, large, with all inputs (digit rings, wind wheel and dial, shell knob, charge lever with red lamp, low/high switch, two correction wheels).
- **Side drawers and flaps:** stamps, rulebook, ruler and markers, and the bin. The stamp drawer is used about three times per mission, only at the orders desk, never while planning or correcting. It stays open while an order lies on the work zone and closes afterwards.

Open question: the computer may need to fold away to give the chart more room. To be settled in the playtest of steps 1 to 4.

**Magazine (draft)**

- Card slot and a shell rack with coded markings. The player picks the shell that matches the card (a small skill that grows when there are more shell types).
- Charge selector and hoist lever. The hoist runs on its own once started.
- A gauge showing what is loaded, and a Ready button.

* **Stock counters:** the shells are huge (about the size of a torpedo), so stock is shown with mechanical counters and not with a visible rack. There is one counter per shell type (remaining), a subtotal counter (total remaining) and a counter for shells fired this mission. When an order limits the number of shells, the allowance is shown too. If the shell types grow beyond about five, switch to a type selector with one counter.

- **Choosing the shell:** a selector knob with one position per shell type. Each type has a colour band and a stencil code, and the same code is printed on the fire-order card, so the player matches the card to the knob. The charge lever works like the one at the computer. The hoist lever starts the lift, which then runs by itself, and the Ready button tells the gun house that the shell is up.

* **Shell types in version 1:** three clearly different shells. HE (explosive) is the default and the first shell of the campaign. AP (armour-piercing) is for warships. Illuminating lights up a target at night. Smoke may follow later. Each type has its own colour band and stencil code.

**Gun house, including firing (draft)**

- A card slot, and for both bearing and elevation: a lever with labelled detents (for example every 5 degrees) for the coarse setting, a wheel for fine adjustment, two pointers on a dial (the set value and the effective value, which lags behind as the gun turns), and a read-only number window that shows the exact value. Elevation has a limited range with detents every 5 degrees; bearing goes round the full circle with coarser detents (for example every 10 to 15 degrees).
- The gun takes time to turn, so the player sets the lever first and fine-tunes with the wheel while the effective pointer catches up. Laying accuracy affects dispersion, so precision pays off.
- A lamp that lights by itself when the dials match the card (the gun is laid).

* A firing lever with a safety cover, and a lamp showing that the magazine has pressed Ready.
* **Optional pre-fire checklist:** gauges repeat the current bearing, elevation, shell and charge. The player compares them with the card (including its number) and ticks them off, then fires. The Ready lamp only means that an operator pressed Ready, not that the settings are correct, so the checklist is a real chance to catch an error. Skipping it is allowed but risky.
* No wind gauge here: wind reports arrive as yellow cards on the command post intercom (later also from the bridge).
* No spotting scope: the player never sees outside the ship. When impacts are not automatically visible (fog or night), observation posts report them as cards.

**Impacts.** To keep reading from becoming dull, shell impacts appear on the chart automatically when they are visible. Realism is sacrificed for fun.

**Impact report.** The report on the intercom also states what was actually fired (shell and charge), so a wrong knob setting can always be found afterwards.

**Flow (linear, first version)**

1. Order arrives (red); the player checks it against the rulebook and stamps it (campaign).
2. Observation cards arrive (yellow); the player plots lines and marks the target. The scratch pad shows distance and bearing.
3. The player enters the inputs and prints the fire-order card, with as many copies as needed.
4. The player prints one card per pull and drops each into the tube of its destination, one for the gun house and one for the magazine. Both hold the same card.
5. Magazine loads and presses Ready, while the gun house lays, in parallel.
6. The gun house runs the optional checklist and fires.
7. After the flight time, the impact appears on the chart. The player adjusts the correction wheels and prints a new card (go to step 3).
8. A green message announces the result.

**Actions and information per shot.**

- Command post: read the intercom card, plot the target, measure, check the order against the rulebook, stamp (at most about three times per mission), set about eleven inputs, pull the print lever, drop the card halves in the tubes. Needs the chart, the ruler, the scratch pad, the wind card, the rulebook and the red charge lamp.
- Magazine: read the half card, set the shell knob and charge lever, pull the hoist lever. Needs the card half, the stock counters and the Ready lamp.
- Gun house: set bearing and elevation with lever and wheel, wait for the effective pointers, check the laid lamp and the Ready lamp, pull the fire lever.
- Command post again: read the impact report, which names what was fired, and turn the two correction wheels.

## 5. Fire-control computer and ballistics

The computer takes everything needed for a fire card (target bearing and range read from the chart, wind, shell, charge and the trajectory choice) and returns the settings for the gun, which are printed on the fire-order card. The card carries the data that the other panels must set. The player never calculates by hand. Realism is a means, not a goal: the formulas below are a plausible starting point and every constant is a tunable parameter. They were not checked against real firing tables, which a game does not need.

Geometry on a north-up grid, with dx and dy the east and north offsets from gun to target:

```latex
R = \sqrt{\Delta x^{2} + \Delta y^{2}}, \qquad \theta_{az} = \operatorname{atan2}(\Delta x, \Delta y)
```

Bearing (azimuth) is measured clockwise from north. Elevation is the angle of the barrel above horizontal.

Elevation comes from the range. Simplest model, without drag: R = v² sin(2θ) / g. For a given range there are two solutions (low angle and high angle) that add up to 90°, with the maximum range at 45°. With air drag the maximum range occurs at a lower angle. Recommended implementation: simulate the trajectory numerically with simple drag and wind, and let the computer search for the elevation that lands at range R. Offer the player a low or high angle choice (low: short flight time; high: long flight time, steep fall).

Version 1 corrections: charge (muzzle velocity), wind, and random dispersion. Height difference, air density and Earth rotation are out of scope.

**Wind.** The computer does not know the wind by itself. The player reads wind speed and direction from a weather card printed by the intercom (later also from the bridge) and enters it into the computer, so it is part of the calculation like any other input. Readings can be slightly delayed or noisy, so a recent reading is worth checking.

| Parameter | Placeholder | Notes |
| --- | --- | --- |
| Gravity | 9.81 m/s² | Could be lowered for gameplay |
| Muzzle velocity per charge | 3 charges, to tune | Defines range bands |
| Drag coefficient | small, to tune | Set 0 for the first prototype |
| Wind speed / direction | per scenario | Shifts impacts |
| Dispersion | few % of range | Makes bracketing necessary |
| Bearing wheel speed | to tune | Primary "feel" parameter |
| Elevation wheel speed | to tune | Primary "feel" parameter |
| Load time per ammo type | to tune | Heavier shells load slower |
| Reload / settle time | to tune | After firing |

## 6. Detection and exposure

Every shot reveals the shooter. Observers who can sense the shot record a bearing line to its origin, with an error margin. The player uses the same tool (bearing lines and crossing them) to find enemies, so one mechanic serves both sides.

Version 1 rules:

1. A shot gives each capable observer one bearing line to the shooter, drawn on that side's chart, with an angular error.
2. The error shrinks as the observer collects more recent shots from the same position, and recovers (grows) slowly with time. Crossing lines from two observers gives a position estimate.
3. Only entities with a detection capability can do this. Stationary unarmed targets cannot.
4. The player always sees clear feedback: an alert meter shows how well they are currently plotted. Detection must never feel like a hidden punishment.

| Entity | Can shoot back | Can detect shots |
| --- | --- | --- |
| Oil platform, storage tank | No | No |
| Port, coastal fort | Yes, at range | Yes |
| Warship | Yes | Yes |
| Patrol ship | Sometimes | Yes |
| Cargo ship, fishing boat | No | Sometimes (a crew may notice and report) |
| Passenger ship | No | Sometimes |
| Other player (PvP) | Yes | Yes |

Tunable: base angular error, shrink rate per observed shot, recovery rate, detection range, alert thresholds.

**Ship types.** Warships are the essential type: they hunt, detect and shoot back. Cargo ships, fishing boats and passenger ships are unarmed, but a witness can report a shot, so firing near them has consequences (see the moral layer). A ship's real type may differ from what an order claims, which is where identification and dilemmas come from.

**Poor visibility.** At night or in fog, targets and impacts are not automatically visible. The player cannot see outside, so observation posts report impacts as cards, and they report less. A possible addition is a light shell (star shell) that briefly lights an area so targets and impacts can be seen, at the cost of revealing the shooter. To be worked out further.

## 7. Navigation and the gridded map

The map is a coordinate grid, like a nautical chart. Zooming in subdivides the grid, so large distances use coarse squares and precise work uses fine ones (for example 10 km squares, then 1 km, then 100 m). Positions are entered into the computer as grid references. Place names on the chart are fictional; no real ports or coastlines are used. Chart tools: place a point, draw a line from a point at a given bearing, and measure distance with a ruler.

Version 1: own position is known exactly.

Version 2 (step 7), movement and uncertainty:

- **Helm station:** steering wheel for heading and a telegraph lever for speed.
- **Dead reckoning:** own position is estimated from heading, speed and time. The estimate shows as an uncertainty circle that grows the longer the ship goes without a fix.
- **Position fix:** bearings to fixed landmarks (lighthouse, headland) cross on the chart and shrink the circle. This is the same bearing-line tool used to find enemies.
- **Consequence:** shots are computed from the believed position, so own-position error shifts the impacts. The player must decide whether a miss came from the target estimate or from own position.

The uncertainty circle is always visible so the system feels fair. If dead reckoning is not fun in playtests, add more landmarks so fixes are cheap rather than removing the mechanic.

## 8. Targets and missions

A target does not have to be a ship. Not every target can shoot back, and the player may start hidden, so planning before the first shot matters.

| Target type | Moves | Shoots back | What it teaches |
| --- | --- | --- | --- |
| Oil platform, storage tank | No | No | Pure calculation and correction |
| Port, coastal fort | No | Yes, at range | Plan first, finish before return fire |
| Warship | Yes | Yes | Moving target, being fired upon, staying hidden |
| Patrol ship | Yes | Sometimes | Moving targets plus staying hidden |
| Cargo ship, fishing boat, passenger ship | Yes | No | Identification and moral choices: who is really aboard? |
| Opposing player | Yes (v2) | Yes | Everything at once |

A mission is an order with an objective and constraints, for example "destroy the platform within 8 minutes", "stay undetected until the last salvo" or "use at most 12 shells". Freeplay generates these procedurally from a list of target types, constraints and map seeds. Scoring uses accuracy, shells used, time and whether the player was detected.

**Authoring tool.** A small tool for writing and generating missions and cards is worth building early: it takes a mission template (target, issuer, information, pressure, complication, aftermath), fills in the card fields and seals, and produces valid and invalid cards from the current rulebook. This keeps content cheap to make and supports the separate mission documents. The same tool designs the newspapers: a headline, one readable line and unreadable body text, per day.

**Reputation has rewards and costs.** Each of the four voices gives something at high reputation (for example Aurora makes a tested weapon standard issue) and takes something at low reputation. A low reputation with the Empress can end in Imperial ships sent against the player. Details are in the World Bible.

**Tolerance per voice.** (Idea from Sebastian.) Each voice has its own tolerance. The superior or Aurora can be upset quickly, while the Empress takes a long time to lose patience. Orders also carry different weights: refusing one may go unnoticed in the reputation, while another can damage it heavily with that voice. The weights are set per order in the authoring tool.

**Rules change and orders can be forged.** The rulebook changes over the campaign, announced by the morning message or newspaper. Some orders are forged: the campaign includes a mission where a forged order makes the player sink an Imperial ship, after which a new rule is added. The card generator and the rulebook must therefore support forged cards and rules with an arrival day.

**Orders, civilians and consequences**

- Orders arrive as printed cards on the intercom printer, on the left of the command post. The player's own cards are printed separately, on the right. The form of the card shows who issued it (see the World Bible).
- Civilian casualties are counted per mission. Dispersion and bracketing near civilians can hit them, so correcting fire has a moral cost. Reputation with the Empress falls as civilian casualties grow.
- A mission has an issuer, an objective and constraints. It may also have an ambiguity (the order and what the player observes disagree) and a complication (a message arriving mid-mission, such as the Empress intervening).
- Not every mission is a dilemma. Many are plain orders from the superior.
- The campaign saves once per day, as in Papers, Please. Loading an earlier day starts a branch: earlier saves are never overwritten, so in theory the player can see everything. A hardcore mode removes going back.
- Missions are authored in a separate document.

**Clock, unlocks and endings**

- A clock hangs in the control room. Many missions ask the player to wait, and targets can sail away. A lever speeds up the clock hands while reports update.
- Tests for Aurora Industries can unlock new weapons later. A printed requisition card tells the player when a new shell has been issued.
- The campaign can end in a game over (the Senate forbids the player to continue, or the Highest Court arrests the player or the ship is sunk, which is the player's death). Per-day saves make this safe to risk. Warn the player beforehand.

## 9. Game modes

All modes share the same stations and rules. A mode only changes who operates which station and what the objective is. There is no AI crew. In single-player the machinery keeps running after the player switches panels, so one player can run every panel in turn. More players raise the difficulty instead: missions scale in targets, time limits and constraints with the size of the crew.

**The campaign is the default mode.** Freeplay, co-op and PvP are chosen from the menu. Co-op and PvP can be played friends-only (by invitation) or public, with a simple lobby and matchmaking.

**Campaign length and restarts.** The campaign is long and easy to extend, so missions are data files and not code (see the authoring tool in section 8). The campaign has a real ending, and winning is meant to be hard. Loading an earlier day restores everything exactly as saved (reputation, upgrades, rulebook), so only the player's knowledge differs, like going back in time. Hardcore mode saves each day but never allows going back. The player is a blank role without name or gender, so all text addresses the player by rank only.

**Teaching the game over the first days.** One new system per day. Day 1: plan, calculate, load and fire (the test fire), with no order checking. Day 2: the first hostile target. Day 3: a forged request that the player cannot yet check. Day 4: the morning message announces the new rule, and the stamp and rulebook check (the orders desk, phase 0) are introduced; the stamp drawer is locked until then. The story slice after step 5 can reuse days 3 and 4.

| Mode | Who sits where | Objective | Build order |
| --- | --- | --- | --- |
| Freeplay (solo) | One player switches between all stations | Generated targets and constraints | First |
| Co-op | Stations split across 2 to 4 players (e.g. one calculates and loads, another lays and fires) | Same as freeplay | Second |
| PvP 1v1 | One ship per player, same stations on both sides | Disable the other ship, then sink it with one more hit before its repairs finish | Third |
| Campaign | Solo or co-op | Hand-written missions with a story | Default mode. A story slice after step 5, full content at step 8 |

With 3 or 4 testers, PvP can also run as a small tournament; team PvP (2v2) is a later option.

**Co-op rules.** At most one person per panel. Plan and calculate may share one person. One player can calculate new targets and print them as target cards from the computer, while another processes those cards. In PvP the mission is to destroy the other ship; in co-op the players take the normal missions, optionally harder.

## 10. Unity architecture

Goal: multiplayer and an AI opponent must be addable later without rewriting the game. The structure below is a recommendation for the agent that builds it.

- **Simulation separate from presentation.** Ballistics, geometry, detection and ship state are plain C# classes with no Unity dependencies, covered by unit tests (Unity Test Framework). Run them on a fixed time step so results are reproducible.
- **One shared ship state per side.** Fields such as target coordinates, computed bearing/elevation/charge, loaded shell, gun bearing and elevation, and position estimate. Stations read and write it through events.
- **Stations are independent modules.** Each has a UI panel and logic, and talks only to the shared state. Assigning a panel to a player is a configuration, not a code path.
- **Input as commands.** Every player action (set dial, turn wheel, pull lever) becomes a small command object applied to the state. This makes multiplayer a matter of sending commands to a host that owns the state.
- **Data-driven content.** Ammunition, charges, target types, mission templates and tuning parameters live in ScriptableObjects so balance changes need no code.
- **Hidden information.** Each side only receives the information it is entitled to (bearing lines, not enemy positions). Design the state so the host can filter what it sends.
- **Networking later.** Start with a host-authoritative model (for example Netcode for GameObjects) only at step 6, when single-player stations already work. A lobby (friends-only invitation and public matchmaking) comes after LAN play works.

Project setup: Unity 6, 2D with URP, plain git, Rider, as in the existing ADP repository workflow.

**Working method.** Luka wants to write much of the code himself, and he does not know Unity well yet. Proposal: Luka writes the simulation core in plain C# (ballistics, geometry, detection, ship state) with unit tests, which needs no Unity knowledge. Claude Code helps with the Unity side (scenes, panels, input) and reviews his code, and Luka learns Unity step by step through the step 1 feel-test.

## 11. Build roadmap with playtest gates

Each step must be playable by itself. At the end of every step, play it for ten minutes and answer the gate question. If the answer is "no", change or cut the mechanic before building on top of it. Do not start the next step with a failed gate.

| Step | Build | Done when | Gate question |
| --- | --- | --- | --- |
| 0 | Unity project, grid map, coordinate system, zoom subdivision | Click a point and read its grid reference at three zoom levels | None, technical foundation |
| 1 | One gun with bearing and elevation wheels, lever, firing at a static target using manually typed numbers | Gun turns and elevates with inertia, shell lands at the target | Is operating the controls enjoyable for five minutes? |
| 2 | Ballistics and computer: bearing, range, elevation, flight time, wind, dispersion, impact marker, correction entry | Player can bracket in on a target from coordinates only | Does bracketing in feel satisfying rather than tedious? |
| 3 | Loading and three ammunition types | Chosen ammo changes range, effect and load time | Does loading add a real decision or skill? If not, merge it into laying |
| 4 | Separate stations on a shared state, panel switching for one player, machinery that keeps running after the player switches away | One player can run the whole ship; a long action (such as turning the gun) keeps running while the player is at another panel | Is switching between panels engaging, not annoying? |
| 5 | Targets, observation posts, bearing lines, detection and alert meter, a bot that reacts to shots | Mission playable with hidden and non-hidden targets | Does staying hidden make planning matter? |
| 6 | Local / LAN multiplayer: co-op station assignment, then 1v1 PvP | Two to four players can finish a match | Does splitting stations create fun communication? |
| 7 | Movement: helm, dead reckoning, uncertainty circle, position fixes | Ship can move and re-fix its position | Is position uncertainty interesting rather than frustrating? |
| 8 | Mission system, more ammo, campaign content | A short campaign can be played end to end | Does the content keep the loop fresh? |

**Added after step 5: story slice.** One short campaign mission with a briefing, a printed order, an ambiguous target and a real choice, plus the aftermath message. It is mostly text and a few flags, and it tests early whether the dilemma works before network code is written. Gate question: does the choice feel heavy, and does the player want to check before firing? The first campaign mission is a test fire, which also serves as the tutorial for steps 1 and 2.

**Scope warning.** The orders desk is the largest addition so far: it is a second game (document checking) next to the fire-control game. Prototype it in the story slice before anything else in layer 2, with a handful of cards and two or three rules, and check that it is fun on its own before the campaign depends on it.

**Before step 0: art direction session.** The look and atmosphere (dieselpunk panels, palette, UI feel) are decided in a dedicated session first, so the panels are built to a settled style.

**Art direction: current leanings (open, to be finished in the session).**

- Panels start as flat, frontal illustrations (option A). Every control is built as a separate object, so the panels can later move to a slightly deep look (option B) without a rewrite.
- Controls must feel very good: shadow and highlight, a sound on every click, small wobble and inertia. This matters more than background detail.
- The ships are old and worn, and the panels look it. The cards and seals of the Empire are official and clean, with a yellowed paper tone. The contrast between worn machinery and official paper is deliberate.
- The map is basic: land and sea clearly separated, enough for bearing lines to stay readable.
- Reference: False Echo.
- Mood: the room is dark and lit by caged ship lamps. Everything is industrial and old; only the letters and cards are clean and official. Sound carries much of the feeling: creaking, sighing machines. Pixel art is the leading idea. Because the art skills are limited, cards, letters and seals are built from reusable templates (fields, emblem, seal, signature) instead of drawn one by one. Still open: exact colour palette, and whether the intercom printer becomes a fax machine, which would allow designed signatures and letterheads.

**Reference: False Echo (what to take from it).**

- Screen layout: a strip at the top with a cutaway of the ship, a column on the left for the intercom and tools, and a large work sheet in the middle. This maps onto our command post and the persistent frame.
- Tools sit behind flaps that fold out over the work sheet. This keeps a busy panel calm and is worth testing for the command post.
- Muted, dark palette for the room, with warm paper for official documents.
- Documents have fixed fields: issuing body, emblem, seal, signature, date and one highlighted passage. This is a model for our order cards.
- Pixel art, flat and frontal, with a light screen effect. Works with Unity 6 2D URP and a pixel-perfect camera.
- We take the principles, not the look: our own art, names and emblems.

**Tone and feeling** is written in the World Bible; the palette follows from it.

**Step 6b: online lobby.** After LAN play works: friends-only (invitation) and public games with a simple lobby and matchmaking. Gate question: can a group of strangers or friends start a match without help?

## 12. Out of scope and open questions

Out of scope for now: multiple guns per ship, detailed damage zones, mobile controls, voice chat, final art and audio.

**Credits.** Claude (Anthropic) may be listed in the credits for design input, at Luka's invitation. Sebastian is listed in the credits for proofreading the lore and the GDD.

**Still to decide before development:** the art direction (a dedicated session), the first rulebook rules, and the details of poor visibility and the light shell.
