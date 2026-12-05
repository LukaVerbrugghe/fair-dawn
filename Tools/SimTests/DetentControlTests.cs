using System.Collections.Generic;
using FairDawn.Simulation;
using FairDawn.Simulation.Controls;
using Xunit;

namespace FairDawn.SimTests
{
    public class DetentControlTests
    {
        private static DetentSettings Lever() => new DetentSettings
        {
            Min = 0, Max = 45, DetentStep = 5,
            Stiffness = 160, SnapStiffness = 700, DampingRatio = 0.9, MaxSpeed = 40,
            DetentPull = 400, DetentCapture = 0.2,
        };

        private static DetentSettings Ring() => new DetentSettings
        {
            Min = 0, Max = 10, DetentStep = 1, Cyclic = true,
            Stiffness = 160, SnapStiffness = 700, DampingRatio = 0.9, MaxSpeed = 20,
            DetentPull = 400, DetentCapture = 0.2,
        };

        private static DetentSettings PrintLever() => new DetentSettings
        {
            Min = 0, Max = 1, DetentStep = 1, ReturnDetent = 1, TriggerDetent = 0,
            Stiffness = 160, SnapStiffness = 400, DampingRatio = 0.9, MaxSpeed = 8,
            DetentPull = 0, DetentCapture = 0,
        };

        internal static void Run(ITickable control, double seconds)
        {
            int ticks = (int)(seconds / SimClock.StepSeconds);
            for (int i = 0; i < ticks; i++) control.Tick();
        }

        [Fact]
        public void StartsLockedInStartDetent()
        {
            var lever = new DetentControl(Lever(), startDetent: 3);
            Assert.True(lever.IsLocked);
            Assert.Equal(15, lever.Position);
        }

        [Fact]
        public void GrabbingDoesNotMakeTheControlJump()
        {
            var lever = new DetentControl(Lever());
            lever.Grab(handValue: 30);
            Run(lever, 1);
            Assert.Equal(0, lever.Position, 3);
        }

        [Fact]
        public void ReleaseSnapsToNearestDetentAndLocks()
        {
            var lever = new DetentControl(Lever());
            int locked = -1;
            lever.Locked += i => locked = i;

            lever.Grab(0);
            lever.MoveHand(12);
            Run(lever, 2);
            lever.Release();
            Run(lever, 2);

            Assert.True(lever.IsLocked);
            Assert.Equal(2, locked);
            Assert.Equal(10, lever.Position);
            Assert.Equal(0, lever.Velocity);
        }

        [Fact]
        public void NotchHoldsTheControlUntilTheHandPullsHarder()
        {
            var lever = new DetentControl(Lever());
            lever.Grab(0);
            lever.MoveHand(1);    // One degree of pull is not enough to leave the notch.
            Run(lever, 2);
            Assert.InRange(lever.Position, 0, 0.5);

            lever.MoveHand(4.5);  // 4.5 degrees is: the lever pops out and drops into the next notch.
            Run(lever, 2);
            Assert.InRange(lever.Position, 4.5, 5.0);
        }

        [Fact]
        public void BetweenNotchesTheControlFollowsTheHand()
        {
            var lever = new DetentControl(Lever());
            lever.Grab(0);
            lever.MoveHand(14);   // Pull out of the 10 notch ...
            Run(lever, 2);
            lever.MoveHand(12.5); // ... then come back between the notches.
            Run(lever, 2);
            Assert.Equal(12.5, lever.Position, 1);
        }

        [Fact]
        public void NeverPassesTheEndStops()
        {
            var lever = new DetentControl(Lever());
            lever.Grab(0);
            lever.MoveHand(500);
            double highest = 0;
            for (int i = 0; i < 300; i++)
            {
                lever.Tick();
                if (lever.Position > highest) highest = lever.Position;
            }
            Assert.Equal(45, highest);

            lever.MoveHand(-500);
            Run(lever, 3);
            Assert.Equal(0, lever.Position);
        }

        [Fact]
        public void SpeedIsLimited()
        {
            var settings = Lever();
            var lever = new DetentControl(settings);
            lever.Grab(0);
            lever.MoveHand(45);
            Run(lever, 0.25);
            Assert.True(lever.Position <= settings.MaxSpeed * 0.25 + 1e-9);
        }

        [Fact]
        public void PassingDetentsRaisesEventsInOrder()
        {
            var lever = new DetentControl(Lever());
            var passed = new List<int>();
            lever.DetentPassed += passed.Add;

            lever.Grab(0);
            lever.MoveHand(17);
            Run(lever, 2);

            Assert.Equal(new[] { 1, 2, 3 }, passed.GetRange(0, 3));
            Assert.DoesNotContain(0, passed);
        }

        [Fact]
        public void HittingAnEndStopRaisesEventOnce()
        {
            var lever = new DetentControl(Lever(), startDetent: 8);
            int hits = 0;
            lever.EndStopHit += _ => hits++;

            lever.Grab(40);
            lever.MoveHand(100);
            Run(lever, 2);

            Assert.Equal(1, hits);
        }

        [Fact]
        public void CyclicRingWrapsAroundWithoutEndStops()
        {
            var ring = new DetentControl(Ring(), startDetent: 8);
            var passed = new List<int>();
            ring.DetentPassed += passed.Add;

            ring.Grab(0);
            ring.MoveHand(3);     // 8 -> 9 -> 0 -> 1
            Run(ring, 2);
            ring.Release();
            Run(ring, 1);

            Assert.True(ring.IsLocked);
            Assert.Equal(1, ring.LockedDetent);
            Assert.Equal(1, ring.Position, 6);
            Assert.Equal(new[] { 9, 0, 1 }, passed.GetRange(0, 3));
        }

        [Fact]
        public void CyclicRingWrapsDownwards()
        {
            var ring = new DetentControl(Ring(), startDetent: 1);
            ring.Grab(0);
            ring.MoveHand(-2);
            Run(ring, 2);
            ring.Release();
            Run(ring, 1);
            Assert.Equal(9, ring.LockedDetent);
        }

        [Fact]
        public void SpringReturnLeverTriggersOnceAndReturns()
        {
            var lever = new DetentControl(PrintLever(), startDetent: 1);
            int triggers = 0;
            lever.Triggered += () => triggers++;

            lever.Grab(1);
            lever.MoveHand(-1);
            Run(lever, 1);
            Assert.Equal(1, triggers);
            Assert.Equal(0, lever.Position);

            lever.MoveHand(0.5);  // Wiggle at the bottom: no second trigger.
            Run(lever, 0.2);
            lever.MoveHand(-1);
            Run(lever, 0.5);
            Assert.Equal(1, triggers);

            lever.Release();
            Run(lever, 1);
            Assert.Equal(1, lever.LockedDetent);

            lever.Grab(1);
            lever.MoveHand(-1);
            Run(lever, 1);
            Assert.Equal(2, triggers);
        }

        [Fact]
        public void SpringReturnLeverReleasedHalfwayDoesNotTrigger()
        {
            var lever = new DetentControl(PrintLever(), startDetent: 1);
            int triggers = 0;
            lever.Triggered += () => triggers++;

            lever.Grab(1);
            lever.MoveHand(0.4);
            Run(lever, 1);
            lever.Release();
            Run(lever, 1);

            Assert.Equal(0, triggers);
            Assert.Equal(1, lever.LockedDetent);
        }

        [Fact]
        public void BlockedControlCannotBeGrabbed()
        {
            var lever = new DetentControl(PrintLever(), startDetent: 1) { Blocked = true };
            lever.Grab(1);
            lever.MoveHand(-1);
            Run(lever, 1);
            Assert.False(lever.IsHeld);
            Assert.Equal(1, lever.Position);
        }

        [Fact]
        public void GoToDetentFlipsAReleasedSwitch()
        {
            var settings = new DetentSettings { Min = 0, Max = 1, DetentStep = 1, MaxSpeed = 10, DetentCapture = 0.5 };
            var toggle = new DetentControl(settings, startDetent: 0);
            toggle.GoToDetent(1);
            Run(toggle, 1);
            Assert.Equal(1, toggle.LockedDetent);
        }

        [Fact]
        public void SameInputsGiveSameResult()
        {
            var a = new DetentControl(Lever());
            var b = new DetentControl(Lever());
            foreach (var lever in new[] { a, b })
            {
                lever.Grab(3);
                for (int i = 0; i < 100; i++)
                {
                    lever.MoveHand(3 + i * 0.37);
                    lever.Tick();
                }
                lever.Release();
                Run(lever, 1);
            }
            Assert.Equal(a.Position, b.Position);
            Assert.Equal(a.LockedDetent, b.LockedDetent);
        }

        [Fact]
        public void InvalidSettingsAreRejected()
        {
            var bad = Lever();
            bad.DetentStep = 0;
            Assert.Throws<System.ArgumentException>(() => new DetentControl(bad));

            var badReturn = PrintLever();
            badReturn.ReturnDetent = 5;
            Assert.Throws<System.ArgumentException>(() => new DetentControl(badReturn));
        }
    }
}
