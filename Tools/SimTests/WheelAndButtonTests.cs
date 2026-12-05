using FairDawn.Simulation.Controls;
using Xunit;

namespace FairDawn.SimTests
{
    public class WheelTests
    {
        private static WheelSettings Settings() => new WheelSettings
        {
            Stiffness = 220, DampingRatio = 0.8, MaxSpeed = 600, Friction = 700,
            TickEvery = 30, UnitsPerTurn = 1,
        };

        [Fact]
        public void HeldWheelFollowsTheHand()
        {
            var wheel = new Wheel(Settings());
            wheel.Grab(0);
            wheel.MoveHand(720);
            DetentControlTests.Run(wheel, 3);
            Assert.Equal(720, wheel.Angle, 1);
            Assert.Equal(2, wheel.Value, 3);
        }

        [Fact]
        public void FlickedWheelCoastsThenStops()
        {
            var wheel = new Wheel(Settings());
            wheel.Grab(0);
            for (int i = 1; i <= 15; i++)
            {
                wheel.MoveHand(i * 10);
                wheel.Tick();
            }
            double atRelease = wheel.Angle;
            wheel.Release();
            DetentControlTests.Run(wheel, 3);

            Assert.True(wheel.Angle > atRelease + 5, "the wheel should keep turning after release");
            Assert.Equal(0, wheel.AngularVelocity);
        }

        [Fact]
        public void TicksEveryThirtyDegreesWithDirection()
        {
            var wheel = new Wheel(Settings());
            int up = 0, down = 0;
            wheel.Ticked += d => { if (d > 0) up++; else down++; };

            wheel.Grab(0);
            wheel.MoveHand(95);
            DetentControlTests.Run(wheel, 2);
            Assert.Equal(3, up);

            wheel.MoveHand(-5);
            DetentControlTests.Run(wheel, 2);
            Assert.True(down >= 3);
        }

        [Fact]
        public void LimitedWheelStopsAtItsEnds()
        {
            var settings = Settings();
            settings.Limited = true;
            settings.MinValue = -1;
            settings.MaxValue = 1;
            var wheel = new Wheel(settings);
            int hits = 0;
            wheel.EndStopHit += _ => hits++;

            wheel.Grab(0);
            wheel.MoveHand(2000);
            DetentControlTests.Run(wheel, 3);

            Assert.Equal(1, wheel.Value, 6);
            Assert.Equal(1, hits);
        }
    }

    public class PushButtonTests
    {
        [Fact]
        public void ActsWhenBottomedOutNotWhenTouched()
        {
            var button = new PushButton(new PushButtonSettings());
            int clicks = 0;
            button.Clicked += _ => clicks++;

            button.Press();
            button.Tick();
            Assert.Equal(0, clicks);

            DetentControlTests.Run(button, 0.2);
            Assert.Equal(1, clicks);

            button.Release();
            DetentControlTests.Run(button, 0.5);
            Assert.Equal(0, button.Depth);
        }

        [Fact]
        public void HoldingDoesNotRepeat()
        {
            var button = new PushButton(new PushButtonSettings());
            int clicks = 0;
            button.Clicked += _ => clicks++;
            button.Press();
            DetentControlTests.Run(button, 2);
            Assert.Equal(1, clicks);
        }

        [Fact]
        public void LatchingButtonStaysInUntilPressedAgainOrReset()
        {
            var settings = new PushButtonSettings { Latching = true, LatchDepth = 0.45 };
            var button = new PushButton(settings);

            button.Press();
            DetentControlTests.Run(button, 0.2);
            button.Release();
            DetentControlTests.Run(button, 0.5);
            Assert.True(button.IsOn);
            Assert.Equal(0.45, button.Depth, 6);

            button.Reset();
            DetentControlTests.Run(button, 0.5);
            Assert.False(button.IsOn);
            Assert.Equal(0, button.Depth);
        }
    }
}
