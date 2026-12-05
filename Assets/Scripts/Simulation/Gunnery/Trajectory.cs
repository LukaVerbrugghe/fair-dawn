using System;
using FairDawn.Simulation.Maths;

namespace FairDawn.Simulation.Gunnery
{
    /// <summary>Where a shell fired with given settings comes down, and when.</summary>
    public readonly struct Flight
    {
        public Flight(SeaPoint offset, double time)
        {
            Offset = offset;
            Time = time;
        }

        /// <summary>Impact relative to the gun, metres east (X) and north (Y).</summary>
        public SeaPoint Offset { get; }

        /// <summary>Seconds from muzzle to splash.</summary>
        public double Time { get; }

        public double Distance => new SeaPoint(0, 0).DistanceTo(Offset);
    }

    /// <summary>
    /// Version 1 ballistics (GDD section 5): the shell is flown step by step through gravity, air
    /// drag and wind. Drag is quadratic in the shell's speed through the air. Wind pushes the shell
    /// with <see cref="BallisticsSettings.WindDrift"/>: a game value, much stronger than real drag
    /// coupling would give, so that wind matters at our short flight times. With no drag and no wind
    /// this gives exactly the vacuum arc of <see cref="Ballistics"/>.
    /// </summary>
    public static class Trajectory
    {
        /// <summary>Integration step, seconds. Fixed, so every machine computes the same splash.</summary>
        public const double Step = 1.0 / 60.0;

        private const double MaxSeconds = 600;

        public static Flight Fly(BallisticsSettings s, double bearing, double elevation, Wind wind)
        {
            double e = Angles.ToRadians(elevation), b = Angles.ToRadians(bearing);
            double v0 = s.MuzzleVelocity;
            // East, north, up.
            double x = 0, y = 0, z = 0;
            double vx = v0 * Math.Cos(e) * Math.Sin(b), vy = v0 * Math.Cos(e) * Math.Cos(b), vz = v0 * Math.Sin(e);
            var air = wind.Velocity;
            double windAx = s.WindDrift * air.X, windAy = s.WindDrift * air.Y;
            double t = 0;

            while (t < MaxSeconds)
            {
                // Midpoint (RK2) step: exact for constant forces, close enough with drag.
                Accel(s, vx, vy, vz, air, windAx, windAy, out double ax, out double ay, out double az);
                double hx = vx + ax * Step / 2, hy = vy + ay * Step / 2, hz = vz + az * Step / 2;
                Accel(s, hx, hy, hz, air, windAx, windAy, out ax, out ay, out az);
                double nx = x + hx * Step, ny = y + hy * Step, nz = z + hz * Step;
                double nvx = vx + ax * Step, nvy = vy + ay * Step, nvz = vz + az * Step;

                if (nz < 0 && t > 0)
                {
                    // Came down inside this step: find the moment it touched the sea.
                    double f = z / (z - nz);
                    return new Flight(new SeaPoint(x + (nx - x) * f, y + (ny - y) * f), t + Step * f);
                }
                if (nz < 0) return new Flight(new SeaPoint(0, 0), 0); // fired into the water
                x = nx; y = ny; z = nz; vx = nvx; vy = nvy; vz = nvz;
                t += Step;
            }
            return new Flight(new SeaPoint(x, y), t);
        }

        /// <summary>How far along its own bearing a shot carries (the range a computer aims for).</summary>
        public static double Downrange(BallisticsSettings s, double bearing, double elevation, Wind wind)
        {
            var offset = Fly(s, bearing, elevation, wind).Offset;
            double b = Angles.ToRadians(bearing);
            return offset.X * Math.Sin(b) + offset.Y * Math.Cos(b);
        }

        private static void Accel(BallisticsSettings s, double vx, double vy, double vz, SeaPoint air,
            double windAx, double windAy, out double ax, out double ay, out double az)
        {
            double rx = vx - air.X, ry = vy - air.Y, rz = vz;
            double speed = Math.Sqrt(rx * rx + ry * ry + rz * rz);
            double k = s.Drag * speed;
            ax = -k * rx + windAx;
            ay = -k * ry + windAy;
            az = -k * rz - s.Gravity;
        }
    }
}
