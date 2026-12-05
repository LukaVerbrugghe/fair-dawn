# CLAUDE.md: Fair Dawn (working title)

## Project

A 2D top-down naval artillery game. The player runs a warship's fire control through physical-feeling controls (levers, wheels, digit rings, lamps, pneumatic tubes) across several panels, plans shots from bearings and a chart, and makes moral decisions on an orders desk. Design lives in `Docs/GDD.md` (design), `Docs/WorldBible.md` (lore) and `Docs/AssetList.md` (assets). Read the GDD before making design decisions. Where a section says it is open or TODO, ask Luka, don't invent.

## About Luka

- Luka is a second-year applied computer science student (Howest). He knows C# and xUnit well. Unity is the new part. Address him as Luka.
- He wants to **program much of the game himself**, especially the simulation core (ballistics, wind, detection, reputation). Ask before writing simulation code; offer a design, a test list or a review instead, and write it when he asks. On the Unity side (scenes, prefabs, UI wiring, editor tooling) you do the file work.
- He has asked you to push back, ask questions and give honest opinions. Do so when a design is risky or a request conflicts with the GDD.
- Ask concrete design questions per step (numbers, rules, trade-offs, with options and your recommendation) and record the answers in the GDD notes in `Docs/Status.md`.
- Controls must **feel great**: this is the core of the game. Prefer a quick feel-test over a long design discussion.

## Tech

- Unity 6000.6.6f1, **2D URP**. Target: Windows (WebGL later, if at all). New Input System (`com.unity.inputsystem` 1.20.0).
- Pixel art: native resolution **480x270**, scaled 4x (pixel-perfect camera). Art is Aseprite (`.aseprite` imports directly through `com.unity.2d.aseprite`). The palette is not fixed yet; keep colours swappable (palette shader or lookup).
- IDE: Rider. Windows 11. Plain git on the command line. One PC only.

## Working with the Unity Editor (agentic)

- **Unity CLI first.** The project has `com.unity.pipeline` and `com.unity.ai.assistant` installed. Use `unity status`, `unity --help` and `unity command ...` (compile, tests, Play mode, `eval`) to drive the open Editor. The CLI is in beta: check `unity --help` before relying on a command, and note in `Docs/Status.md` what works and what does not.
- **Fallback:** the ClaudeBridge from the ADP project (`P:\ADP\Assets\Scripts\Editor\ClaudeBridge.cs` and `P:\ADP\Tools\ClaudeBridge\unity.sh`). Only copy it here if the CLI turns out to be insufficient. Its commands pop Unity to the front and steal keyboard focus: warn Luka before, and send a notification after.
- Never change scripts while Unity is in Play mode.
- Never modify `Library/`, `Temp/`, `Logs/`, `UserSettings/`. Never delete `.meta` files; moving or renaming assets keeps the `.meta` with them. Commit new `.meta` files together with their asset.
- Prefer code over hand-edited scene/prefab YAML. Write editor scripts that create objects, or give Luka exact editor steps (which object, which component, which field).
- Work in small steps. After each step, say what should happen when Luka presses Play.

## Code conventions

- C#, English names everywhere (code, comments, commits). Namespace `FairDawn`, folders matching namespaces.
- PascalCase for types and public members, `_camelCase` for private fields, `[SerializeField] private` instead of public fields.
- **Simulation is plain C#, separate from Unity.** `Assets/Scripts/Simulation/` is the asmdef `FairDawn.Simulation` with `noEngineReferences`. It runs on a **fixed timestep** (`SimClock`, 60 ticks per second) and never touches MonoBehaviour, UI or rendering. Presentation (`Assets/Scripts/Presentation/`) only displays and drives it.
- The same simulation files are compiled by `Tools/SimTests` (xUnit): run `dotnet test Tools/SimTests` before every commit that touches the simulation.
- Tunable data lives in ScriptableObjects; missions and newspapers are data files made later by an authoring tool.
- Keep the netcode in mind but do not build it before roadmap step 6: the simulation must be deterministic enough to be host-authoritative later (no `UnityEngine.Random` or wall-clock time in simulation code; inject a seeded random source).
- Never use `GameObject.CreatePrimitive`; use sprites or small placeholder helpers.

## Git

- Small, focused commits with clear English messages, each starting with `CLAUDE: ` when Claude made it.
- Ask Luka before pushing, until he gives standing permission (record that permission here).
- Check `git status` before and after big changes. Never commit generated folders (see `.gitignore`).
- Don't rewrite history or force-push.

## Docs

- `Docs/Status.md`: where development stands, open questions for Luka. Read it at the start of every session and update it at the end of a step.
- `Docs/GDD.md`, `Docs/WorldBible.md`, `Docs/AssetList.md`: snapshots of the documents Luka and Claude maintain in the claude.ai chat. Treat them as read-only; changes go through Luka.
