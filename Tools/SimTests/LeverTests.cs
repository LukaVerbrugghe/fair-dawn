using System.Collections.Generic;
using FairDawn.Simulation;
using FairDawn.Simulation.Controls;
using Xunit;

namespace FairDawn.SimTests
{
    public class LeverTests
    {
        private static LeverSettings Settings() => new LeverSettings
        {
            Min = 0, Max = 45, DetentStep = 5,
            Stiffness = 300, DampingRatio = 0.85, MaxSpeed = 70, DetentPull = 120,
        };

        private static void Run(Lever lever, double seconds)
        {
            int ticks = (int)(seconds / SimClock.StepSeconds);
            for (int i = 0; i < ticks; i++) lever.Tick();
        }

        [Fact]
        public void StartsLockedInStartDetent()
        {
            var lever = new Lever(Settings(), startDetent: 3);
            Assert.True(lever.IsLocked);
            Assert.Equal(15, lever.Position);
        }

        [Fact]
        public void GrabbingDoesNotMakeTheLeverJump()
        {
            var lever = new Lever(Settings());
            lever.Grab(handValue: 30);
            Run(lever, 1);
            Assert.Equal(0, lever.Position, 3);
        }

        [Fact]
        public void ReleaseSnapsToNearestDetentAndLocks()
        {
            var lever = new Lever(Settings());
            int locked = -1;
            lever.Locked += i => locked = i;

            lever.Grab(0);
            lever.MoveHand(12);
            Run(lever, 1);
            lever.Release();
            Run(lever, 2);

            Assert.True(lever.IsLocked);
            Assert.Equal(2, locked);
            Assert.Equal(10, lever.Position);
            Assert.Equal(0, lever.Velocity);
        }

        [Fact]
        public void HeldLeverIsPulledTowardsTheDetentButStaysNearTheHand()
        {
            var lever = new Lever(Settings());
            lever.Grab(0);
            lever.MoveHand(12);
            Run(lever, 2);

            Assert.False(lever.IsLocked);
            Assert.InRange(lever.Position, 10.01, 11.99);
        }

        [Fact]
        public void NeverPassesTheEndStops()
        {
            var lever = new Lever(Settings());
            lever.Grab(0);
            lever.MoveHand(500);
            double highest = 0;
            for (int i = 0; i < 180; i++)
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
            var settings = Settings();
            var lever = new Lever(settings);
            lever.Grab(0);
            lever.MoveHand(45);
            Run(lever, 0.25);
            Assert.True(lever.Position <= settings.MaxSpeed * 0.25 + 1e-9);
        }

        [Fact]
        public void PassingDetentsRaisesEventsInOrder()
        {
            var lever = new Lever(Settings());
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
            var lever = new Lever(Settings(), startDetent: 8);
            int hits = 0;
            lever.EndStopHit += _ => hits++;

            lever.Grab(40);
            lever.MoveHand(100);
            Run(lever, 2);

            Assert.Equal(1, hits);
        }

        [Fact]
        public void SameInputsGiveSameResult()
        {
            var a = new Lever(Settings());
            var b = new Lever(Settings());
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
            var bad = Settings();
            bad.DetentStep = 0;
            Assert.Throws<System.ArgumentException>(() => new Lever(bad));
        }
    }
}
