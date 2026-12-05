using FairDawn.Simulation;
using Xunit;

namespace FairDawn.SimTests
{
    public class SimClockTests
    {
        [Fact]
        public void SixtyTicksIsOneSecond()
        {
            var clock = new SimClock();
            clock.Advance(60);
            Assert.Equal(1.0, clock.Seconds, 6);
        }
    }
}
