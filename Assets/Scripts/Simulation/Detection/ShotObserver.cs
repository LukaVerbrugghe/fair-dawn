using System;
using FairDawn.Simulation.Maths;

namespace FairDawn.Simulation.Detection
{
    /// <summary>
    /// What one observer took from the last shot it noticed: a bearing line from itself towards the
    /// flash, and a rough range from flash to bang, each with the error it had at that moment.
    /// </summary>
    public readonly struct BearingLine
    {
        public BearingLine(SeaPoint origin, double bearing, double range, double bearingError, double rangeError, double time)
        {
            Origin = origin;
            Bearing = bearing;
            Range = range;
            BearingError = bearingError;
            RangeError = rangeError;
            Time = time;
        }

        public SeaPoint Origin { get; }

        /// <summary>Measured bearing to the shooter, degrees.</summary>
        public double Bearing { get; }

        /// <summary>Measured distance to the shooter, metres.</summary>
        public double Range { get; }

        /// <summary>Spread of the bearing when taken (two standard deviations), degrees.</summary>
        public double BearingError { get; }

        /// <summary>Spread of the range when taken, as a fraction of the range.</summary>
        public double RangeError { get; }

        /// <summary>Simulation seconds when the shot was seen.</summary>
        public double Time { get; }

        /// <summary>Where the line says the shooter is: along the bearing, at the measured range.</summary>
        public SeaPoint Point => Origin.Offset(Bearing, Range);
    }

    /// <summary>
    /// An enemy that can sense shots (GDD section 6, rule 1 to 3): a fort, a warship, a lookout.
    /// Every shot it notices gives one <see cref="BearingLine"/>. Repeated shots from the same spot
    /// tighten the error; time without shots loosens it again; a shooter that moved starts over.
    /// </summary>
    public sealed class ShotObserver
    {
        private readonly DetectionSettings _settings;
        private readonly IRandom _random;
        private double _bearingError;
        private double _rangeError;
        private SeaPoint _lastShooter;
        private bool _hasSeen;

        public ShotObserver(string name, SeaPoint position, DetectionSettings settings, IRandom random)
        {
            Name = name;
            Position = position;
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _random = random ?? throw new ArgumentNullException(nameof(random));
        }

        public string Name { get; }
        public SeaPoint Position { get; }

        /// <summary>The line from the last noticed shot, or null before the first.</summary>
        public BearingLine? Last { get; private set; }

        public int ShotsSeen { get; private set; }

        /// <summary>A shot was fired from <paramref name="shooter"/> at time <paramref name="now"/>. Null when too far to notice.</summary>
        public BearingLine? Observe(SeaPoint shooter, double now)
        {
            double distance = Position.DistanceTo(shooter);
            if (distance > _settings.DetectionRange || distance < 1) return null;

            if (!_hasSeen || shooter.DistanceTo(_lastShooter) > _settings.SamePositionRadius)
            {
                _bearingError = _settings.BaseBearingError;
                _rangeError = _settings.BaseRangeError;
            }
            else
            {
                // What was learnt has faded a little since the last shot; this shot sharpens it again.
                var (bearing, range) = Recovered(now);
                _bearingError = Math.Max(_settings.MinBearingError, bearing * _settings.ShrinkPerShot);
                _rangeError = Math.Max(_settings.MinRangeError, range * _settings.ShrinkPerShot);
            }
            _hasSeen = true;
            _lastShooter = shooter;
            ShotsSeen++;

            // The error is two standard deviations; draw the measurement from it.
            double measuredBearing = Angles.Wrap360(Position.BearingTo(shooter) + _random.NextGaussian() * _bearingError / 2);
            double measuredRange = Math.Max(1, distance * (1 + _random.NextGaussian() * _rangeError / 2));
            var line = new BearingLine(Position, measuredBearing, measuredRange, _bearingError, _rangeError, now);
            Last = line;
            return line;
        }

        /// <summary>The errors of the last line after it has aged to <paramref name="now"/>.</summary>
        public (double Bearing, double Range) Recovered(double now)
        {
            if (Last == null) return (_settings.BaseBearingError, _settings.BaseRangeError);
            double minutes = Math.Max(0, now - Last.Value.Time) / 60.0;
            double bearing = Math.Min(_settings.BaseBearingError, _bearingError + _settings.RecoveryPerMinute * minutes);
            // The range error fades at the same pace, relative to its own scale.
            double scale = _settings.BaseRangeError / _settings.BaseBearingError;
            double range = Math.Min(_settings.BaseRangeError, _rangeError + _settings.RecoveryPerMinute * minutes * scale);
            return (bearing, range);
        }
    }
}
