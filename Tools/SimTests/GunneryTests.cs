using System;
using System.Collections.Generic;
using FairDawn.Simulation.Gunnery;
using FairDawn.Simulation.Maths;
using Xunit;

namespace FairDawn.SimTests
{
    public class AnglesAndGeometryTests
    {
        [Theory]
        [InlineData(0, 0)]
        [InlineData(360, 0)]
        [InlineData(-10, 350)]
        [InlineData(725, 5)]
        public void Wrap360(double input, double expected) => Assert.Equal(expected, Angles.Wrap360(input), 9);

        [Theory]
        [InlineData(350, 10, 20)]
        [InlineData(10, 350, -20)]
        [InlineData(0, 180, 180)]
        public void DeltaTakesTheShortWay(double from, double to, double expected) =>
            Assert.Equal(expected, Angles.Delta(from, to), 9);

        [Fact]
        public void BearingIsClockwiseFromNorth()
        {
            var origin = new SeaPoint(0, 0);
            Assert.Equal(0, origin.BearingTo(new SeaPoint(0, 100)), 9);
            Assert.Equal(90, origin.BearingTo(new SeaPoint(100, 0)), 9);
            Assert.Equal(180, origin.BearingTo(new SeaPoint(0, -100)), 9);
            Assert.Equal(270, origin.BearingTo(new SeaPoint(-100, 0)), 9);
        }

        [Fact]
        public void OffsetAndBearingAgree()
        {
            var origin = new SeaPoint(1000, -500);
            var point = origin.Offset(47.3, 8000);
            Assert.Equal(47.3, origin.BearingTo(point), 9);
            Assert.Equal(8000, origin.DistanceTo(point), 6);
        }

        [Fact]
        public void SeededRandomRepeatsAndLooksNormal()
        {
            var a = new SeededRandom(42);
            var b = new SeededRandom(42);
            for (int i = 0; i < 100; i++) Assert.Equal(a.NextDouble(), b.NextDouble());

            var r = new SeededRandom(7);
            double sum = 0, squares = 0;
            const int n = 20000;
            for (int i = 0; i < n; i++)
            {
                double g = r.NextGaussian();
                sum += g;
                squares += g * g;
            }
            Assert.InRange(sum / n, -0.03, 0.03);
            Assert.InRange(Math.Sqrt(squares / n), 0.97, 1.03);
        }
    }

    public class GunAxisTests
    {
        [Fact]
        public void TurnsWithInertiaAndStopsExactlyWithoutOvershoot()
        {
            var axis = new GunAxis(new GunAxisSettings { MaxSpeed = 6, Acceleration = 4, Cyclic = true });
            axis.Coarse = 90;
            double max = 0, time = 0;
            while (axis.Value != 90 && time < 60)
            {
                axis.Tick();
                time += 1.0 / 60;
                if (axis.Value <= 90) max = Math.Max(max, axis.Value);
                Assert.True(axis.Value <= 90 + 1e-9, $"overshot to {axis.Value}");
            }
            // 90 degrees at 6 deg/s plus ramping up and down: 15 s cruise + 1.5 s for the ramps.
            Assert.InRange(time, 16.0, 17.0);
            Assert.Equal(0, axis.Velocity);
        }

        [Fact]
        public void StartsSlowly()
        {
            var axis = new GunAxis(GunAxisSettings.DefaultBearing());
            axis.Coarse = 180;
            DetentControlTests.Run(axis, 0.5);
            Assert.InRange(axis.Velocity, 1.9, 2.1); // 4 deg/s^2 for half a second
        }

        [Fact]
        public void BearingTurnsTheShortWayRound()
        {
            var axis = new GunAxis(GunAxisSettings.DefaultBearing(), 350);
            axis.Coarse = 10;
            DetentControlTests.Run(axis, 1);
            Assert.True(axis.Velocity > 0);
            DetentControlTests.Run(axis, 10);
            Assert.Equal(10, axis.Value, 9);
        }

        [Fact]
        public void TrimIsLimitedAndAddsToCoarse()
        {
            var axis = new GunAxis(GunAxisSettings.DefaultElevation());
            axis.Coarse = 20;
            axis.Trim = 10;
            Assert.Equal(3, axis.Trim);
            Assert.Equal(23, axis.SetValue);
            axis.Coarse = 80;
            Assert.Equal(80, axis.SetValue); // clamped at the top stop
        }

        [Fact]
        public void ElevationStaysWithinItsStops()
        {
            var axis = new GunAxis(GunAxisSettings.DefaultElevation());
            axis.Coarse = 200;
            Assert.Equal(80, axis.Coarse);
            axis.Coarse = -5;
            Assert.Equal(0, axis.Coarse);
        }

        [Fact]
        public void SetValueMovedRightInFrontOfAFastGunIsPassedAndReturnedTo()
        {
            var axis = new GunAxis(GunAxisSettings.DefaultBearing());
            axis.Coarse = 180;
            DetentControlTests.Run(axis, 5); // at full speed now
            axis.Coarse = Angles.Wrap360(axis.Value + 1);
            DetentControlTests.Run(axis, 10);
            Assert.Equal(axis.SetValue, axis.Value, 9);
            Assert.Equal(0, axis.Velocity);
        }
    }

    public class BallisticsTests
    {
        private static readonly BallisticsSettings Settings = new BallisticsSettings();

        [Fact]
        public void DerivedConstantsMatchTheTunedFeel()
        {
            Assert.Equal(100, Settings.Gravity, 9);
            Assert.Equal(Math.Sqrt(2e6), Settings.MuzzleVelocity, 9);
            Assert.Equal(20000, Ballistics.Range(Settings, 45), 6);
            Assert.Equal(20, Ballistics.FlightTime(Settings, 45), 9);
        }

        [Theory]
        [InlineData(4000)]
        [InlineData(8000)]
        [InlineData(15000)]
        public void LowAndHighArcsReachTheSameRange(double range)
        {
            double low = Ballistics.ElevationFor(Settings, range, high: false);
            double high = Ballistics.ElevationFor(Settings, range, high: true);
            Assert.Equal(90, low + high, 9);
            Assert.Equal(range, Ballistics.Range(Settings, low), 6);
            Assert.Equal(range, Ballistics.Range(Settings, high), 6);
            Assert.True(Ballistics.FlightTime(Settings, high) > Ballistics.FlightTime(Settings, low));
        }

        [Fact]
        public void BeyondMaximumRangeHasNoElevation() =>
            Assert.True(double.IsNaN(Ballistics.ElevationFor(Settings, 20001, high: false)));

        [Fact]
        public void ShellRisesAndComesDownAtTheEndOfItsFlight()
        {
            double t = Ballistics.FlightTime(Settings, 30);
            Assert.True(Ballistics.Height(Settings, 30, t / 2) > 0);
            Assert.Equal(0, Ballistics.Height(Settings, 30, t), 6);
        }
    }

    public class TestFireRangeTests
    {
        private static TestFireRange NewRange(ulong seed = 1, double spread = 1)
        {
            var ballistics = new BallisticsSettings();
            ballistics.RangeSpread *= spread;
            ballistics.BearingSpread *= spread;
            return new TestFireRange(GunAxisSettings.DefaultBearing(), GunAxisSettings.DefaultElevation(), ballistics, seed);
        }

        private static void LayOnCard(TestFireRange range)
        {
            range.Send(new SetCoarse(GunAxisId.Bearing, range.Card.Bearing));
            range.Send(new SetCoarse(GunAxisId.Elevation, range.Card.Elevation));
            DetentControlTests.Run(range, 120);
        }

        [Fact]
        public void CardValuesHitTheTargetWithoutSpread()
        {
            var range = NewRange(spread: 0);
            range.PlaceTarget(new SeaPoint(0, 0).Offset(123.4, 9000));
            Assert.Equal(123.4, range.Card.Bearing, 9);
            LayOnCard(range);
            Assert.True(range.IsLaid());

            range.Send(new FireGun());
            DetentControlTests.Run(range, 30);
            Assert.Single(range.Splashes);
            Assert.True(range.Splashes[0].Hit, $"missed by {range.Splashes[0].MissDistance:0} m");
        }

        [Fact]
        public void TheSplashComesAfterTheFlightTime()
        {
            var range = NewRange(spread: 0);
            range.PlaceTarget(new SeaPoint(0, 12000));
            LayOnCard(range);
            range.Send(new FireGun());
            double flight = Ballistics.FlightTime(range.Gun.Ballistics, range.Card.Elevation);
            DetentControlTests.Run(range, flight - 0.1);
            Assert.Empty(range.Splashes);
            DetentControlTests.Run(range, 0.2);
            Assert.Single(range.Splashes);
        }

        [Fact]
        public void ReloadBlocksASecondShot()
        {
            var range = NewRange();
            int refused = 0;
            range.Gun.FireRefused += () => refused++;
            range.Send(new FireGun());
            range.Send(new FireGun());
            range.Tick();
            Assert.Equal(1, range.Gun.ShotsFired);
            Assert.Equal(1, refused);
            DetentControlTests.Run(range, range.Gun.Ballistics.ReloadSeconds);
            range.Send(new FireGun());
            range.Tick();
            Assert.Equal(2, range.Gun.ShotsFired);
        }

        [Fact]
        public void FiringWhileTheGunMovesSpreadsMore()
        {
            double Spread(bool moving)
            {
                var range = NewRange(seed: 99);
                range.PlaceTarget(new SeaPoint(0, 10000));
                LayOnCard(range);
                double sum = 0;
                for (int i = 0; i < 60; i++)
                {
                    if (moving) range.Send(new SetTrim(GunAxisId.Bearing, i % 2 == 0 ? 0.5 : -0.5));
                    DetentControlTests.Run(range, moving ? 0.1 : 0);
                    if (moving) Assert.True(range.Gun.Bearing.IsMoving);
                    range.Send(new FireGun());
                    DetentControlTests.Run(range, range.Gun.Ballistics.ReloadSeconds + 0.1);
                }
                DetentControlTests.Run(range, 30);
                foreach (var splash in range.Splashes) sum += splash.MissDistance;
                return sum / range.Splashes.Count;
            }

            Assert.True(Spread(moving: true) > Spread(moving: false) * 1.5);
        }

        [Fact]
        public void SameSeedAndCommandsGiveTheSameGame()
        {
            List<SeaPoint> Play()
            {
                var range = NewRange(seed: 1234);
                range.NewTarget();
                LayOnCard(range);
                for (int i = 0; i < 5; i++)
                {
                    range.Send(new FireGun());
                    DetentControlTests.Run(range, 5);
                }
                DetentControlTests.Run(range, 30);
                var points = new List<SeaPoint> { range.Target };
                foreach (var splash in range.Splashes) points.Add(splash.Point);
                return points;
            }

            Assert.Equal(Play(), Play());
        }

        [Fact]
        public void NewTargetsStayWithinTheSetRanges()
        {
            var range = NewRange(seed: 5);
            for (int i = 0; i < 200; i++)
            {
                var card = range.NewTarget();
                Assert.InRange(card.Range, range.MinTargetRange, range.Gun.Ballistics.MaxRange * range.MaxTargetRangeFraction);
                Assert.InRange(card.Bearing, 0, 359.95);
                Assert.Equal(i + 1, card.Number);
            }
        }
    }
}
