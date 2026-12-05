# Status

## Where we are
- Project created (Unity 6000.6.6f1, 2D URP). `Assets/Scripts/Simulation` (asmdef, `SimClock`) and `Tools/SimTests` (xUnit) work.
- **Control feel-test bench built (2026-12-05), waiting for Luka's feel-test.** First lever test: Luka liked it but found it too light and wanted more snap; he likes the simple placeholder art style and wants to keep it.
  - Simulation (`Simulation/Controls/`): `DetentControl` (anything with notches: lever, knob, digit ring, toggle switch, spring-return print/fire lever; cyclic option, return and trigger detents, blocking), `Wheel` (circular drag, momentum, ratchet ticks, optional end stops), `PushButton` (acts when bottomed out, optional latching). 29 xUnit tests now.
  - Snap model: soft spring towards the hand plus a narrow, strong spring inside each notch. The notch holds the control until the hand leads by about 3.5 degrees, then lets go at once and the next notch grabs it: that pop is the snap. Release drops it in with a separate, stiffer spring.
  - Presentation (`Presentation/Controls/`): `ControlView` base (mouse in native pixels, one control held at a time), `LeverView`, `KnobView`, `DigitRingsView`, `WheelView`, `SwitchView` (toggle or safety cover), `ButtonView`, `LampView`. `SimulationRunner` ticks all simulation objects at 60 Hz. Placeholder art and sounds generated in code (`Presentation/Placeholder/`); colours only in `PlaceholderPalette`.
  - Scene `Assets/Scenes/FeelTest.unity` from menu **Fair Dawn > Build Feel Test Scene**. Tuning assets in `Assets/Data/Tuning/` (one per control, live-tunable in Play mode); **Fair Dawn > Reset Control Tuning To Defaults** restores the defaults.
  - Wiring on the bench: the fire lever is blocked while the safety cover is closed; firing releases the latched Ready button.
- **Round 2 (2026-12-05)** after Luka's second test (he loves the look and the digit rings; keep both):
  - Wheel and knob are redrawn into a texture every frame around their exact centre pixel instead of rotating the sprite; the wheel no longer looks loose.
  - Shell selector: point at a position (the knob follows the mouse angle) or click its label; weaker notch so it settles quickly.
  - Push button redesigned as a square cap in a riveted bezel (looked like a joystick).
  - Fire lever: the cover now takes the click first; a blocked lever rattles, shakes and jolts the cover so it is clear why nothing happens.
  - Sounds rebuilt as rough steel: inharmonic metal partials, body thump, grit, overdrive and a short hull echo. Real recordings go into `Assets/Resources/SoundBank.asset` (slot per sound) and replace the placeholders.
  - Gauges to read (`Presentation/Gauges/`, `Simulation/Controls/Needle` with 4 more tests): `DialView` (full-circle or arc face, several hands that swing on a spring and overshoot a little) and `CounterView` (odometer drums). On the bench: bearing repeater (coarse and fine hand), SET GUN (black = set, red = where the gun is; the gun follows at 3 deg/s), alert gauge with a red zone, a clock (hour hand plus a minute hand that jumps once per game minute), CARDS and FIRED counters. Wiring is bench-only (`FeelTest/BenchWiring`).

- **Round 3 (2026-12-05)**, playtest by Luka and a friend (WebGL build); they liked it overall:
  - Elevation lever faster: max speed 40 to 90 deg/s, hand stiffness 160 to 280, notch pull 400 to 600 so the snap stays about as strong (pops after the hand leads by about 3 deg).
  - Shell selector: a plain click on the knob steps to the next shell (HE, AP, ILL, back to HE). Dragging (point to select) and clicking a label still work.
  - Fire lever cover: hazard-striped rim, red lid marked LIFT with an up arrow, hinge knuckles, so it reads as a cover and not as the handle.

## Unity CLI: what works
- `unity status`, `unity recompile` (reports compile errors), `unity command editor invoke_menu --path ...`, `editor.playmode start/stop`, `capture game_view --output-path`, `console get`, `script eval` (Roslyn, runs in the Editor, can reach scene objects in Play mode). None of these stole focus.
- `runtime simulate_pointer` does **not** reach `Mouse.current` while the Game view is not focused (Input System drops unfocused input in the Editor). Workaround for checks: drive the simulation object through `script eval`.
- The Game view screen is 2560x1248 here; `capture game_view` returns a downscaled image.
- The Unity MCP server (`unity mcp`) uses the same command set; not needed while the CLI works.

## Next step
- **Feel-test signed off by Luka (2026-12-05)**: "100% perfect"; print and fire levers keep their weight.
- Plan (Claude Doc "Fair Dawn: development plan from the gun house slice", https://claude.ai/artifact/84ipoG956srQkPmY5zJL2s): GDD step 1 (gun house slice with a temporary chart) first, then step 0 (grid map), then step 2. Luka agreed to all recommended values (2026-12-05) and asked that the plan follow the GDD's rooms and include the tools (chart tools, card templates, authoring tool); the plan doc now has a room-by-room table with the step each element is built in.
- **Step 1 in progress.** Simulation core done (`Simulation/Maths`: `SeaPoint`, `Angles`, `IRandom`/`SeededRandom`; `Simulation/Gunnery`: `GunAxis`, `Gun`, `Ballistics`, `Shell`/`Splash`, commands `SetCoarse`/`SetTrim`/`FireGun`, `TestFireRange`). 57 xUnit tests.
- **Step 1 playable (2026-12-05), waiting for Luka's feel-test.** Scene `Assets/Scenes/GunHouse.unity` from **Fair Dawn > Build Gun House Scene** (first in build settings). Gun house room: training handle (coarse bearing, notch every 10 degrees, point or click to set), elevation lever 0-80, two trim wheels (1 degree per turn), BRG and ELEV dials (brass = set, red = gun), GUN BRG / GUN ELEV number windows, LAID and LOADED lamps, fire lever under the LIFT cover, FIRED counter, card holder with the test-fire card, NEW TGT button, temporary TEST CHART (target, shells, splashes, HIT / MISS n M). Motor sound while the gun turns, splash sound on landing. `GunHouseController` only sends commands and shows state. Tuning: `Assets/Data/Tuning/GunTuning.asset` (speeds, ballistics, tolerances), `BearingHandle`, `GunHouseElevationLever`, `BearingTrimWheel`, `ElevationTrimWheel`; fire lever and cover share the bench assets. Checked by script: laid on card 001, fired, HIT 29 m from centre.
- Fix after Luka found laying impossible (2026-12-05): the values were correct (scripted hit), but the player could not see the set value and the trim wheels coasted up to 0.25 degrees after release, more than the 0.2 degree LAID band. Now the number windows show SET and GUN lines, and the trim wheels have friction 6000 (coast under 0.03 degrees).
- **Step 0 playable (2026-12-05), waiting for Luka's feel-test.** Scene `Assets/Scenes/CommandPost.unity` from **Fair Dawn > Build Command Post Scene** (now first in build settings; GunHouse and FeelTest stay in the list).
  - Simulation (`Simulation/Charts/`): `ChartGrid` (100 x 100 km sea, big squares A-J west to east and 0-9 south to north; references `C4`, `C4 3 7`, `C4 38 72`, one digit pair per zoom level, naming the square's south-west corner; parse gives the square's centre), `ChartBoard` (markers SHIP/OBS/TGT, ruler lines, bearing lines to the chart edge, erase, pick and snap helpers, scratch pad of the last 6 rulers with bearing in whole degrees 000-359 and range rounded to 10 m). 97 xUnit tests.
  - Room: the chart (280x210 px; scroll zooms 10 km / 1 km / 100 m squares around the mouse; left-drag on bare sea or right-drag moves the paper; right-click erases a marker or line), GRID REF window (POS = under the mouse, MARK = hovered or last marker, SQR = square size), TOOL knob (MRK / RUL / BRG), MARKER knob (SHP / OBS / TGT), BRG LINE digit rings (bearing for the BRG tool; a ghost line shows where it will go), scratch pad (click to tear off the sheet), help plate. Ruler and line ends snap to markers within 5 px; the ruler ticks once per grid square of the current zoom.
  - Checked by script in Play mode: markers placed and dragged, a ruler snapped from ship to target, the pad shows the same bearing and range as `ChartBoard.Measure`.
- Editor helpers shared by both scene builders now live in `Editor/SceneBuilding.cs`.

## Design notes (decisions and defaults, 2026-12-05)
- Number windows: only where the GDD has a read-only number window (gun house). Elsewhere the player reads a control by its position or a gauge; the bench readouts are test aids.
- Feel-test before GDD step 0 (grid chart): controls are the riskiest part. Luka agreed.
- Step 1 values (agreed 2026-12-05): elevation 0 to 80 degrees, detents every 5; coarse bearing by a training handle with detents every 10 degrees; set value = coarse + wheel trim (bearing plus or minus 5, elevation plus or minus 3, one turn = 1 degree); bearing 6 deg/s, elevation 4 deg/s, acceleration 4 deg/s^2; flight time 20 s at 20 km maximum range (gravity scaled to 100 m/s^2); hit within 60 m; LAID within 0.2 degrees; art direction session before step 4.
- Step order: step 1 (gun house) before step 0 (grid chart).
- Lever values after "too light, more snap": stiffness 160, snap stiffness 700, damping 0.9, max speed 40 deg/s, detent pull 400, notch capture 0.2 of a step (was stiffness 300, speed 70, pull 120).
- GDD inconsistencies noticed, defaults used until Luka decides:
  - Gun house table lists a wind gauge, the text says "no wind gauge here". Default: no wind gauge.
  - Card flow: "copies dial / as many copies as needed" versus "one pull prints two halves". Default: halves.
  - A "director" panel is mentioned but is not in the panel table.

## Open questions for Luka
- Step 0 (chart): does placing, measuring and zooming feel right? Is the knob a good way to pick the tool, or do you want tools as objects you pick up from a tray (False Echo style flaps)? Should the chart start zoomed to the ship instead of the whole 100 km sea?
- Step 0 numbers (defaults used): chart 100 x 100 km; scratch pad bearing in whole degrees (the GDD's three bearing rings) and range to 10 m. Note: 1 degree at 15 km is about 260 m sideways, more than the 60 m hit radius, so step 2 will need the correction wheels or a fourth (tenths) bearing ring. Which do you prefer?
- Step 1 gate: is operating the gun enjoyable for five minutes? Turn speeds, trim wheel ratio (1 degree per turn), the training handle, and how long a full swing takes.
- Feel-test per control: too heavy or too light, is the snap satisfying, are the sounds right? Especially: is pulling the print and fire levers heavy enough, and does the wheel coast too long?
- Round 2: do the gauges read well, and is the gun's 3 deg/s follow speed about right? Do the new sounds go in the right direction, or will you provide recordings?
