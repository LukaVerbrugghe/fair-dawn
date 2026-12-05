using System;

namespace FairDawn.Simulation.Maths
{
    /// <summary>
    /// Small deterministic generator (xorshift64*). Unlike System.Random its sequence is fixed by
    /// this code, so it is identical on every platform and .NET version.
    /// </summary>
    public sealed class SeededRandom : IRandom
    {
        private ulong _state;
        private double _spareGaussian = double.NaN;

        public SeededRandom(ulong seed)
        {
            // SplitMix64 scrambles the seed so that seeds 1, 2, 3 still give unrelated sequences.
            ulong z = seed + 0x9E3779B97F4A7C15UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            _state = z ^ (z >> 31);
            if (_state == 0) _state = 0x2545F4914F6CDD1DUL;
        }

        public double NextDouble()
        {
            _state ^= _state >> 12;
            _state ^= _state << 25;
            _state ^= _state >> 27;
            ulong value = _state * 0x2545F4914F6CDD1DUL;
            return (value >> 11) * (1.0 / (1UL << 53));
        }

        public double NextGaussian()
        {
            if (!double.IsNaN(_spareGaussian))
            {
                double spare = _spareGaussian;
                _spareGaussian = double.NaN;
                return spare;
            }
            // Box-Muller: two uniforms give two independent normals; keep the second for next time.
            double u1 = 1.0 - NextDouble();
            double u2 = NextDouble();
            double radius = Math.Sqrt(-2.0 * Math.Log(u1));
            _spareGaussian = radius * Math.Sin(2 * Math.PI * u2);
            return radius * Math.Cos(2 * Math.PI * u2);
        }
    }
}
