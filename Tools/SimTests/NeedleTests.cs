using FairDawn.Simulation.Controls;
using Xunit;

namespace FairDawn.SimTests
{
    public class NeedleTests
    {
        [Fact]
        public void UnderdampedNeedleOvershootsThenSettles()
        {
            var needle = new Needle(new NeedleSettings { Stiffness = 120, DampingRatio = 0.4, MaxSpeed = 1000 });
            needle.Target = 50;
            double highest = 0;
            for (int i = 0; i < 300; i++)
            {
                needle.Tick();
                if (needle.Value > highest) highest = needle.Value;
            }
            Assert.True(highest > 50.5, "an underdamped needle should overshoot");
            Assert.True(needle.IsSettled());
            Assert.Equal(50, needle.Value, 1);
        }

        [Fact]
        public void SlowFollowerTurnsAtItsMaxSpeed()
        {
            // A gun that turns 3 degrees per second.
            var gun = new Needle(new NeedleSettings { Stiffness = 400, DampingRatio = 1, MaxSpeed = 3 });
            gun.Target = 30;
            DetentControlTests.Run(gun, 2);
            Assert.InRange(gun.Value, 5.5, 6.01);
        }

        [Fact]
        public void CyclicNeedleTakesTheShortWayRound()
        {
            var needle = new Needle(new NeedleSettings { Stiffness = 120, DampingRatio = 1, MaxSpeed = 1000, Period = 360 }, start: 350);
            needle.Target = 10;
            needle.Tick();
            Assert.True(needle.Velocity > 0, "350 -> 10 should go up through 0, not down through 180");
            DetentControlTests.Run(needle, 3);
            Assert.Equal(10, needle.Value, 1);
        }

        [Fact]
        public void SnapJumpsWithoutSwinging()
        {
            var needle = new Needle(new NeedleSettings());
            needle.Snap(42);
            needle.Tick();
            Assert.Equal(42, needle.Value, 6);
        }
    }
}
