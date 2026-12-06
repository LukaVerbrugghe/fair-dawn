using FairDawn.Simulation.Charts;
using FairDawn.Simulation.Maths;
using Xunit;

namespace FairDawn.SimTests
{
    public class ChartGridTests
    {
        [Theory]
        [InlineData(23810, 47260, 0, "C4")]
        [InlineData(23810, 47260, 1, "C4 3 7")]
        [InlineData(23810, 47260, 2, "C4 38 72")]
        [InlineData(23810, 47260, 3, "C4 381 726")]
        [InlineData(0, 0, 2, "A0 00 00")]
        [InlineData(99999, 99999, 2, "J9 99 99")]
        public void ReferenceNamesTheSquareThePointIsIn(double x, double y, int precision, string expected) =>
            Assert.Equal(expected, ChartGrid.Reference(new SeaPoint(x, y), precision));

        [Fact]
        public void OutsideTheChartHasNoReference()
        {
            Assert.Equal("", ChartGrid.Reference(new SeaPoint(-1, 500), 1));
            Assert.Equal("", ChartGrid.Reference(new SeaPoint(500, 100000), 1));
        }

        [Theory]
        [InlineData("C4", 25000, 45000, 0)]
        [InlineData("c4 3 7", 23500, 47500, 1)]
        [InlineData("C4 38 72", 23850, 47250, 2)]
        public void ParseGivesTheCentreOfTheSquare(string text, double x, double y, int precision)
        {
            Assert.True(ChartGrid.TryParse(text, out var centre, out int parsedPrecision));
            Assert.Equal(precision, parsedPrecision);
            Assert.Equal(x, centre.X, 6);
            Assert.Equal(y, centre.Y, 6);
        }

        [Theory]
        [InlineData("")]
        [InlineData("K4")]
        [InlineData("C")]
        [InlineData("C4 38")]
        [InlineData("C4 38 7")]
        [InlineData("C4 3x 72")]
        public void ParseRejectsNonsense(string text) => Assert.False(ChartGrid.TryParse(text, out _, out _));

        [Fact]
        public void ReferenceAndParseRoundTrip()
        {
            var random = new SeededRandom(3);
            for (int i = 0; i < 500; i++)
            {
                var p = new SeaPoint(random.NextDouble() * ChartGrid.Size, random.NextDouble() * ChartGrid.Size);
                for (int precision = 0; precision <= 3; precision++)
                {
                    string reference = ChartGrid.Reference(p, precision);
                    Assert.True(ChartGrid.TryParse(reference, out var centre, out _));
                    Assert.Equal(reference, ChartGrid.Reference(centre, precision));
                    Assert.True(p.DistanceTo(centre) <= ChartGrid.SquareSize(precision) * 0.71);
                }
            }
        }

        [Theory]
        [InlineData(23810, 47260, 2, 23850, 47250)]
        [InlineData(23810, 47260, 1, 23500, 47500)]
        [InlineData(23810, 47260, 0, 25000, 45000)]
        public void SquareCentreIsWhatTheReferenceNames(double x, double y, int precision, double cx, double cy)
        {
            var centre = ChartGrid.SquareCentre(new SeaPoint(x, y), precision);
            Assert.Equal(cx, centre.X, 6);
            Assert.Equal(cy, centre.Y, 6);
            Assert.True(ChartGrid.TryParse(ChartGrid.Reference(new SeaPoint(x, y), precision), out var parsed, out _));
            Assert.Equal(parsed, centre);
        }
    }
}