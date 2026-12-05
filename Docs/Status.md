# Status

## Where we are
- Project created (Unity 6000.6.6f1, 2D URP). `Assets/Scripts/Simulation` (asmdef, `SimClock`) and `Tools/SimTests` (xUnit) exist as a skeleton.
- Design documents are finished enough to start: see `Docs/`.

## Next step
1. Check that `dotnet test Tools/SimTests` passes.
2. Check that the Unity CLI can compile and run tests in the open Editor (`unity status`).
3. First feel-test: one panel at 480x270 with one working lever (detents, sound, lamp).

## Open questions for Luka
- May Claude commit and push on its own? (Until answered: ask first.)
- Pixel-perfect camera: reference resolution and pixels per unit (suggestion: 480x270, 16 PPU).
- Which simulation pieces does Luka want to write himself first?
