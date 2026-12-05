# Status

## Where we are
- Project created (Unity 6000.6.6f1, 2D URP). `Assets/Scripts/Simulation` (asmdef, `SimClock`) and `Tools/SimTests` (xUnit) exist as a skeleton.
- Design documents are finished enough to start: see `Docs/`.

## Next step
1. Check that `dotnet test Tools/SimTests` passes.
2. Check that the Unity CLI can compile and run tests in the open Editor (`unity status`).
3. First feel-test (agreed with Luka, 2026-12-05; he trusts Claude's choices here):
   - Pixel-perfect camera at 480x270, 16 pixels per unit, scaled 4x. Placeholder sprites are fine.
   - One panel with one lever with labelled detents (see GDD, gun house), a lamp that follows the lever, and a click sound. Mouse drag moves the lever; it snaps to the nearest detent.
   - Put the lever logic in plain C# in `Assets/Scripts/Simulation` with xUnit tests (detent snapping, clamping); the MonoBehaviour only reads the mouse and draws.
   - Report what should happen on Play, then ask Luka how it feels: weight, snap, sound.

## Open questions for Luka
- Pixel-perfect camera: reference resolution and pixels per unit (suggestion: 480x270, 16 PPU).
