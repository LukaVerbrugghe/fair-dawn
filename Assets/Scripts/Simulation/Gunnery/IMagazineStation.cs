namespace FairDawn.Simulation.Gunnery
{
    /// <summary>
    /// What the magazine room's controls work on: the magazine and the gun it feeds, and the hand
    /// commands, which are applied on the next tick. The step 3 drill and the shared ship both offer it.
    /// </summary>
    public interface IMagazineStation
    {
        Gun Gun { get; }
        Magazine Magazine { get; }

        void SelectShell(ShellKind shell);
        void SetFlashDoor(bool open);
        void PullTray();
        void PressBag();
        void EmptyCage();
        void PullHoist();
        void PressReady();
        void CancelReady();
    }
}
