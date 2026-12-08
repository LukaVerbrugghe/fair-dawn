using FairDawn.Simulation.Detection;
using FairDawn.Simulation.Maths;
using Xunit;

namespace FairDawn.SimTests
{
    public class DetectionTests
    {
        private static readonly SeaPoint Us = new SeaPoint(45000, 45000);

        private static ShotObserver Observer(string name, SeaPoint at, DetectionSettings s = null, ulong seed = 3) =>
            new ShotObserver(name, at, s ?? new DetectionSettings(), new SeededRandom(seed));

        [Fact]
        public void TheFirstLineHasTheBaseErrorAndPointsRoughlyAtTheShooter()
        {
            var o = Observer("FORT", new SeaPoint(55000, 45000));
            var line = o.Observe(Us, 0).Value;
            Assert.Equal(8, line.BearingError, 6);
            Assert.InRange(Angles.Delta(270, line.Bearing), -8, 8);
            Assert.InRange(line.Range, 10000 * 0.6, 10000 * 1.4);
        }

        [Fact]
        public void ShotsFromTheSameSpotTightenTheError()
        {
            var o = Observer("FORT", new SeaPoint(55000, 45000));
            o.Observe(Us, 0);
            o.Observe(Us, 0);
            Assert.Equal(4.8, o.Last.Value.BearingError, 6);
            o.Observe(Us, 0);
            Assert.Equal(2.88, o.Last.Value.BearingError, 6);
        }

        [Fact]
        public void TheErrorGrowsBackWithTimeAndAMoveStartsOver()
        {
            var o = Observer("FORT", new SeaPoint(55000, 45000));
            o.Observe(Us, 0);
            o.Observe(Us, 0);
            Assert.Equal(5.4, o.Recovered(120).Bearing, 6);  // 4.8 + 2 minutes at 0.3 a minute
            Assert.Equal(8, o.Recovered(1200).Bearing, 6);    // capped at the base
            o.Observe(new SeaPoint(45000, 46000), 130);       // moved a kilometre
            Assert.Equal(8, o.Last.Value.BearingError, 6);
        }

        [Fact]
        public void ShotsOutOfRangeAreNotNoticed()
        {
            var o = Observer("FORT", new SeaPoint(85000, 45000));
            Assert.Null(o.Observe(Us, 0));
            Assert.Null(o.Last);
        }

        [Fact]
        public void NobodyHasSeenUsBeforeTheFirstShot()
        {
            var plot = new EnemyPlot(new DetectionSettings());
            plot.Add(Observer("FORT", new SeaPoint(55000, 45000)));
            Assert.Null(plot.Estimate(0));
            Assert.Equal(AlertLevel.Unseen, plot.Level(0));
            Assert.Equal(0, plot.Meter(0));
        }

        [Fact]
        public void OneObserverAloneStaysSearchingForAWhile()
        {
            var plot = new EnemyPlot(new DetectionSettings());
            plot.Add(Observer("FORT", new SeaPoint(55000, 45000)));
            plot.ShotFired(Us, 0);
            Assert.Equal(AlertLevel.Searching, plot.Level(0));
            // Ten km away the first range by sound is off by up to about 3 km.
            Assert.InRange(plot.Estimate(0).Value.Error, 1500, 5000);
        }

        [Fact]
        public void TwoCrossingLinesPlotUsMuchBetterThanOne()
        {
            var settings = new DetectionSettings();
            var one = new EnemyPlot(settings);
            one.Add(Observer("FORT", new SeaPoint(55000, 45000)));
            var two = new EnemyPlot(settings);
            two.Add(Observer("FORT", new SeaPoint(55000, 45000)));
            two.Add(Observer("TOWER", new SeaPoint(45000, 55000), seed: 5));
            one.ShotFired(Us, 0);
            two.ShotFired(Us, 0);
            Assert.True(two.Estimate(0).Value.Error < one.Estimate(0).Value.Error / 2);
        }

        [Theory]
        [InlineData(1UL)]
        [InlineData(2UL)]
        [InlineData(3UL)]
        [InlineData(4UL)]
        [InlineData(5UL)]
        [InlineData(6UL)]
        public void RepeatedShotsGetUsPlottedAndItStaysPlotted(ulong seed)
        {
            var plot = new EnemyPlot(new DetectionSettings());
            plot.Add(Observer("FORT", new SeaPoint(55000, 45000), seed: seed));
            plot.Add(Observer("TOWER", new SeaPoint(45000, 55000), seed: seed + 100));
            int shots = 0;
            while (plot.Level(shots * 20) != AlertLevel.Plotted && shots < 20) plot.ShotFired(Us, ++shots * 20);
            Assert.InRange(shots, 3, 5); // not on the first shot or two: there is time to bracket
            Assert.Equal(1, plot.Meter(shots * 20));
            Assert.True(plot.Estimate(shots * 20).Value.Point.DistanceTo(Us) < 1000);
            Assert.Equal(AlertLevel.Plotted, plot.Level(shots * 20 + 600)); // ten quiet minutes change nothing
            Assert.Equal(1, plot.Meter(shots * 20 + 600));
        }

        [Fact]
        public void BeforeTheyPlotUsWaitingLetsTheirLinesFade()
        {
            var plot = new EnemyPlot(new DetectionSettings());
            plot.Add(Observer("FORT", new SeaPoint(55000, 45000)));
            plot.ShotFired(Us, 0);
            plot.ShotFired(Us, 20);
            double meter = plot.Meter(20);
            Assert.Equal(AlertLevel.Searching, plot.Level(20));
            Assert.True(plot.Meter(20 + 600) < meter);
        }

        [Fact]
        public void FiringFromANewSpotLosesThePlot()
        {
            var plot = new EnemyPlot(new DetectionSettings());
            plot.Add(Observer("FORT", new SeaPoint(55000, 45000)));
            plot.Add(Observer("TOWER", new SeaPoint(45000, 55000), seed: 5));
            int shots = 0;
            while (plot.Level(shots * 20) != AlertLevel.Plotted && shots < 20) plot.ShotFired(Us, ++shots * 20);
            Assert.NotNull(plot.Fix);
            plot.ShotFired(new SeaPoint(Us.X + 2000, Us.Y), shots * 20 + 20);
            Assert.Null(plot.Fix);
            Assert.Equal(AlertLevel.Searching, plot.Level(shots * 20 + 20));
        }

        [Theory]
        [InlineData(1UL)]
        [InlineData(2UL)]
        [InlineData(3UL)]
        [InlineData(4UL)]
        public void ALoneFortPlotsUsAtLongRangeInAHandfulOfShots(ulong seed)
        {
            // The worst case: one observer, 16 km away, a shot every 40 seconds.
            var plot = new EnemyPlot(new DetectionSettings());
            plot.Add(Observer("FORT", new SeaPoint(Us.X + 16000, Us.Y), seed: seed));
            int shots = 0;
            while (plot.Level(shots * 40) != AlertLevel.Plotted && shots < 30) plot.ShotFired(Us, ++shots * 40);
            Assert.InRange(shots, 4, 9);
        }

        [Fact]
        public void TheMeterRisesWithEveryShot()
        {
            var plot = new EnemyPlot(new DetectionSettings());
            plot.Add(Observer("FORT", new SeaPoint(55000, 45000)));
            double last = 0;
            for (int i = 0; i < 3; i++)
            {
                plot.ShotFired(Us, i * 20);
                double meter = plot.Meter(i * 20);
                Assert.True(meter > last, $"shot {i + 1}: {meter} <= {last}");
                last = meter;
            }
        }
    }
}
