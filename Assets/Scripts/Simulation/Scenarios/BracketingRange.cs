using System;
using System.Collections.Generic;
using FairDawn.Simulation.Charts;
using FairDawn.Simulation.Detection;
using FairDawn.Simulation.Gunnery;
using FairDawn.Simulation.Intercom;
using FairDawn.Simulation.Maths;

namespace FairDawn.Simulation.Scenarios
{
    /// <summary>
    /// Step 2 scenario: bracket in on a target from its coordinates only. Our ship lies still at a
    /// known point. Command sends a target as a 100 m grid reference and a weather report on the
    /// intercom; the player plots, sets the computer, prints a card. A stand-in gun crew lays the gun
    /// to the newest card at the gun's real speeds (the gun house joins the shared ship in step 4);
    /// the player fires and watches the splash on the chart, corrects and prints again.
    /// </summary>
    public sealed class BracketingRange : ITickable
    {
        /// <summary>The eight compass points of the wind direction dial, clockwise from north.</summary>
        public static readonly string[] CompassPoints = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };

        private readonly IRandom _random;
        private readonly Queue<Action> _commands = new Queue<Action>();
        private readonly List<Splash> _splashes = new List<Splash>();
        private readonly Dictionary<int, FireOrderCard> _cardOfShell = new Dictionary<int, FireOrderCard>();
        private double _nextTargetIn = -1;
        private int _shotsAtTarget;

        /// <summary>The magazine's stock at the start of a session.</summary>
        public static readonly IReadOnlyDictionary<ShellKind, int> StartingStock = new Dictionary<ShellKind, int>
        {
            [ShellKind.HE] = 40, [ShellKind.AP] = 20, [ShellKind.ILL] = 10,
        };

        /// <summary>What command calls each kind of target in an order.</summary>
        public static string TargetName(TargetKind kind) => kind == TargetKind.Armoured ? "COASTAL FORT" : "OIL PLATFORM";

        /// <summary>Call names of our observation posts, in the order they are placed.</summary>
        public static readonly string[] PostNames = { "ALFA", "BRAVO", "CHARLIE", "DELTA" };

        private readonly List<ObservationPost> _posts = new List<ObservationPost>();
        private readonly List<IncomingShell> _incoming = new List<IncomingShell>();
        private readonly IRandom _enemyRandom;
        private double _nextEnemyShot = -1;
        private SeaPoint? _enemyAim; // where the fort lays its gun; corrected after each of its splashes
        private int _dayPosts = 2;

        public BracketingRange(GunAxisSettings bearing, GunAxisSettings elevation, BallisticsSettings ballistics,
            ulong seed, SeaPoint ownPosition, AmmunitionSettings ammunition = null)
        {
            ammunition ??= new AmmunitionSettings();
            ammunition.Validate();
            _random = new SeededRandom(seed);
            Gun = new Gun(bearing, elevation, ballistics, new SeededRandom(seed ^ 0x5DEECE66DUL))
            {
                Position = ownPosition,
                Ammunition = ammunition,
            };
            Gun.Landed += OnLanded;
            Gun.Fired += shell =>
            {
                _cardOfShell[shell.Number] = GunCard;
                Enemy?.ShotFired(OwnPosition, Time); // every shot gives the enemy a line on us
            };
            _enemyRandom = new SeededRandom(seed ^ 0xA5A5F00DUL);
            Printer = new CardPrinter(ballistics, ammunition);
            Magazine = new Magazine(Gun, StartingStock);
        }

        public Gun Gun { get; }
        public CardPrinter Printer { get; }
        public IntercomPrinter Intercom { get; } = new IntercomPrinter();
        public Magazine Magazine { get; }

        /// <summary>
        /// A stand-in magazine crew hoists whatever the newest card asks for whenever the gun is empty
        /// (until the rooms share one ship in step 4). Off when a player runs the magazine.
        /// </summary>
        public bool StandInLoader { get; set; } = true;

        /// <summary>
        /// A stand-in gun crew lays the gun to every printed card at once. Off on the shared ship,
        /// where the gun half has to travel by tube and a player lays the gun.
        /// </summary>
        public bool StandInGunCrew { get; set; } = true;

        public TargetKind TargetKind { get; private set; }

        public SeaPoint OwnPosition => Gun.Position;
        public SeaPoint Target { get; private set; }

        /// <summary>What the target is called on its order (COASTAL FORT, or a campaign order's own name).</summary>
        public string TargetLabel { get; private set; } = "";

        /// <summary>
        /// Freeplay sends a new target a few seconds after one is destroyed or the ship is
        /// disabled. A campaign day turns this off and sends its own targets.
        /// </summary>
        public bool AutoNewTargets { get; set; } = true;

        /// <summary>The target left (a ship that sailed, an order withdrawn): nothing to shoot at until the next one.</summary>
        public void ClearTarget()
        {
            HasTarget = false;
            Enemy = null;
            _nextEnemyShot = -1;
            _enemyAim = null;
        }
        public bool HasTarget { get; private set; }

        /// <summary>The card the gun crew is laying to (null before the first card).</summary>
        public FireOrderCard GunCard { get; private set; }

        /// <summary>Splashes at the current target, oldest first.</summary>
        public IReadOnlyList<Splash> Splashes => _splashes;

        public double MinTargetRange { get; set; } = 5000;
        public double MaxTargetRange { get; set; } = 16000; // inside AP's reach on a full charge
        public double MaxWind { get; set; } = 12;

        /// <summary>Our observation posts for the day (see <see cref="StartDay"/>).</summary>
        public IReadOnlyList<ObservationPost> Posts => _posts;

        /// <summary>Simulation seconds since the range started.</summary>
        public double Time { get; private set; }

        public DetectionSettings Detection { get; set; } = new DetectionSettings();

        /// <summary>The enemy's plot of us; null when the target cannot sense shots (an oil platform).</summary>
        public EnemyPlot Enemy { get; private set; }

        /// <summary>How well the enemy has us plotted (the alert meter).</summary>
        public AlertLevel Alert => Enemy?.Level(Time) ?? AlertLevel.Unseen;

        /// <summary>The alert meter's needle, 0 to 1.</summary>
        public double AlertMeter => Enemy?.Meter(Time) ?? 0;

        /// <summary>Our hull, percent. At 0 the ship is disabled and the mission is lost.</summary>
        public double Hull { get; private set; } = 100;

        public bool Disabled => Hull <= 0;

        /// <summary>Seconds between the fort's shots once it has us plotted.</summary>
        public double ReturnFireInterval { get; set; } = 25;

        /// <summary>Seconds from the fort first having us plotted to its first shot (laying its gun).</summary>
        public double ReturnFireDelay { get; set; } = 10;

        /// <summary>The fort's own spread, one standard deviation, as a fraction of the range.</summary>
        public double EnemySpread { get; set; } = 0.003;

        /// <summary>
        /// The fort spots its own fall of shot like we do: after each splash it moves its aim this
        /// fraction of the miss towards us. It brackets us in a few salvos.
        /// </summary>
        public double EnemyCorrection { get; set; } = 0.7;

        /// <summary>Average speed of the fort's shell over its flight, metres per second.</summary>
        public double EnemyShellSpeed { get; set; } = 800;

        /// <summary>Hull percent one hit takes.</summary>
        public double HitDamage { get; set; } = 35;

        /// <summary>The fort's shells in the air.</summary>
        public IReadOnlyList<IncomingShell> Incoming => _incoming;

        /// <summary>A shell of the enemy came down: where, and whether it hit us.</summary>
        public event Action<SeaPoint, bool> IncomingLanded;

        /// <summary>Chance that a new target is hidden: known only from the posts' bearings.</summary>
        public double HiddenChance { get; set; }

        /// <summary>The current target is hidden: the order gives no grid, the posts report bearings.</summary>
        public bool Hidden { get; private set; }

        /// <summary>Posts lie this far from our ship, metres.</summary>
        public double MinPostDistance { get; set; } = 6000;
        public double MaxPostDistance { get; set; } = 14000;

        /// <summary>A post sees targets up to this far, metres.</summary>
        public double PostRange { get; set; } = 25000;

        /// <summary>A post's bearing is good to this many degrees (two standard deviations).</summary>
        public double PostBearingError { get; set; } = 0.5;

        /// <summary>
        /// Two post lines must cross at least this steeply (degrees off parallel) for a hidden target
        /// to be placed: a shallow cut would smear the fix along both lines.
        /// </summary>
        public double MinCrossingAngle { get; set; } = 35;

        /// <summary>Seconds between a destroyed target and the next order.</summary>
        public double NextTargetDelay { get; set; } = 8;

        /// <summary>The gun crew counts the gun as laid within this many degrees of the card.</summary>
        public double LaidTolerance { get; set; } = 0.05;

        public event Action<Splash> Splashed;
        public event Action TargetDestroyed;

        /// <summary>The gun is on the newest card, stopped, and loaded.</summary>
        public bool IsLaid => GunCard != null
            && !Gun.Bearing.IsMoving && !Gun.Elevation.IsMoving
            && Math.Abs(Angles.Delta(Gun.Bearing.Value, GunCard.Solution.Bearing)) <= LaidTolerance
            && Math.Abs(Gun.Elevation.Value - GunCard.Solution.Elevation) <= LaidTolerance;

        /// <summary>Print a card from the computer's inputs; the crew starts laying to it. Null when there is no solution.</summary>
        public FireOrderCard PrintCard(FireInputs inputs) => PrintCard(inputs, Load.Default);

        /// <summary>Print with the correction wheels' turns added to the last card's corrections (the computer's way).</summary>
        public FireOrderCard PrintCardAdding(FireInputs turns, Load load)
        {
            var card = Printer.PrintAdding(turns, load);
            if (card != null && StandInGunCrew) _commands.Enqueue(() => LayTo(card));
            return card;
        }

        /// <summary>Print a card for this shell and charge; null when it has no solution (too few bags, for example).</summary>
        public FireOrderCard PrintCard(FireInputs inputs, Load load)
        {
            var card = Printer.Print(inputs, load);
            if (card != null && StandInGunCrew) _commands.Enqueue(() => LayTo(card));
            return card;
        }

        /// <summary>
        /// Fire the gun (the temporary fire button). The reload can still refuse it. Firing before the
        /// gun is laid is allowed: the shell goes where the gun points, with the wider moving spread.
        /// </summary>
        public void Fire() => _commands.Enqueue(() => Gun.Fire());

        /// <summary>
        /// Start of the day: our observation posts take up random positions round the ship, well
        /// apart from each other, and a card gives their grid references.
        /// </summary>
        public void StartDay(int posts = 2)
        {
            _dayPosts = posts;
            _posts.Clear();
            posts = Math.Max(0, Math.Min(PostNames.Length, posts));
            double first = _random.NextDouble() * 360;
            for (int i = 0; i < posts; i++)
            {
                // Spread round the ship, give or take, so their lines cut at a useful angle.
                double bearing = first + i * 360.0 / posts + (_random.NextDouble() - 0.5) * 60;
                double distance = MinPostDistance + _random.NextDouble() * (MaxPostDistance - MinPostDistance);
                var at = ChartBoard.ClampToChart(OwnPosition.Offset(Angles.Wrap360(bearing), distance));
                _posts.Add(new ObservationPost(PostNames[i], at));
            }
            if (_posts.Count == 0) return;
            var lines = new List<string>();
            foreach (var post in _posts) lines.Add(post.Name + " " + ChartGrid.Reference(post.Position, 2));
            Intercom.PrintKept(Urgency.Information, "OBS POSTS", lines.ToArray());
        }

        /// <summary>The posts still standing that can see <paramref name="target"/>.</summary>
        private List<ObservationPost> Seeing(SeaPoint target)
        {
            var seeing = new List<ObservationPost>();
            foreach (var post in _posts)
                if (!post.Destroyed && post.Position.DistanceTo(target) <= PostRange) seeing.Add(post);
            return seeing;
        }

        /// <summary>Two of the posts see the target and their lines cut at a useful angle.</summary>
        private bool CanFix(SeaPoint target)
        {
            var seeing = Seeing(target);
            for (int i = 0; i < seeing.Count; i++)
            for (int j = i + 1; j < seeing.Count; j++)
            {
                double cut = Math.Abs(Angles.Delta(seeing[i].Position.BearingTo(target), seeing[j].Position.BearingTo(target)));
                if (cut > 90) cut = 180 - cut;
                if (cut >= MinCrossingAngle) return true;
            }
            return false;
        }

        /// <summary>Every post that sees the target reports a bearing to it (to a tenth of a degree, with its error).</summary>
        public void ReportContacts()
        {
            if (!HasTarget) return;
            foreach (var post in Seeing(Target))
            {
                double bearing = Angles.Wrap360(post.Position.BearingTo(Target) + _random.NextGaussian() * PostBearingError / 2);
                double tenths = Math.Round(bearing * 10) / 10 % 360;
                Intercom.PrintKept(Urgency.Information, "OBS " + post.Name, "CONTACT",
                    "BRG " + tenths.ToString("000.0", System.Globalization.CultureInfo.InvariantCulture));
            }
        }

        /// <summary>Send a new target order and a weather report.</summary>
        public void NewTarget()
        {
            bool hidden = HiddenChance > 0 && _random.NextDouble() < HiddenChance && _posts.Count >= 2;
            SeaPoint target = default;
            int tries = 0;
            bool placed = false;
            while (!placed && tries++ < 200)
            {
                double range = MinTargetRange + _random.NextDouble() * (MaxTargetRange - MinTargetRange);
                target = OwnPosition.Offset(_random.NextDouble() * 360, range);
                placed = ChartGrid.Contains(target) && (!hidden || CanFix(target));
            }
            if (!placed)
            {
                hidden = false; // no spot both posts can fix: send this one with its grid
                if (!ChartGrid.Contains(target)) target = ChartBoard.ClampToChart(target);
            }
            var kind = _random.NextDouble() < 0.5 ? TargetKind.Soft : TargetKind.Armoured;
            AssignTarget(target, kind, TargetName(kind), hidden, true);
        }

        /// <summary>
        /// Give the range a target of the caller's choosing (a campaign order): it rolls the wind,
        /// arms a fort's observer, and with <paramref name="printOrder"/> prints the ENGAGE TARGET
        /// and WEATHER cards. A campaign order prints its own order card, so it passes false and
        /// only the weather is printed.
        /// </summary>
        public void AssignTarget(SeaPoint target, TargetKind kind, string name, bool hidden, bool printOrder)
        {
            Hidden = hidden;
            Target = target;
            TargetLabel = name;
            HasTarget = true;
            _splashes.Clear();
            _shotsAtTarget = 0;
            _nextTargetIn = -1;

            // The true wind changes with each order; the report rounds it to what the dial can take.
            double windFrom = _random.NextDouble() * 360;
            double windSpeed = Math.Round(_random.NextDouble() * MaxWind);
            Gun.Wind = new Wind(windSpeed, windFrom);
            TargetKind = kind;

            // A fort watches for shots and fires back; an oil platform cannot do either.
            Enemy = null;
            _nextEnemyShot = -1;
            _enemyAim = null;
            if (TargetKind == TargetKind.Armoured)
            {
                Enemy = new EnemyPlot(Detection);
                Enemy.Add(new ShotObserver("FORT", target, Detection, _enemyRandom));
            }

            if (printOrder)
                Intercom.Print(Urgency.Decision, "ENGAGE TARGET",
                    hidden ? "POSITION BY OBS" : "GRID " + ChartGrid.Reference(target, 2), name, "STATIC");
            Intercom.Print(Urgency.Information, "WEATHER", "WIND FROM " + CompassPoint(windFrom), $"{windSpeed:0} M/S");
            if (hidden) ReportContacts();
        }

        public void Tick(double dt = SimClock.StepSeconds)
        {
            Time += dt;
            while (_commands.Count > 0) _commands.Dequeue()();
            if (StandInLoader) StandInLoad();
            Magazine.Tick(dt);
            Gun.Tick(dt);
            ReturnFire();
            TickIncoming(dt);
            if (_nextTargetIn >= 0)
            {
                _nextTargetIn -= dt;
                if (_nextTargetIn < 0)
                {
                    if (Disabled)
                    {
                        // A new day after a lost mission: repaired, new posts, new orders.
                        Hull = 100;
                        StartDay(_dayPosts);
                    }
                    if (AutoNewTargets) NewTarget();
                }
            }
        }

        /// <summary>The fort fires at its estimate of us every so often while it has us plotted.</summary>
        private void ReturnFire()
        {
            if (Enemy == null || !HasTarget || Disabled) return;
            if (Alert != AlertLevel.Plotted)
            {
                _nextEnemyShot = -1;
                return;
            }
            if (_nextEnemyShot < 0) _nextEnemyShot = Time + ReturnFireDelay;
            if (Time < _nextEnemyShot) return;
            _nextEnemyShot = Time + ReturnFireInterval;

            // The first salvo goes at the plotted position; later ones at the corrected aim.
            var aim = _enemyAim ?? Enemy.Fix?.Point ?? Enemy.Estimate(Time).Value.Point;
            _enemyAim = aim;
            double range = Target.DistanceTo(aim);
            var impact = new SeaPoint(
                aim.X + _enemyRandom.NextGaussian() * EnemySpread * range,
                aim.Y + _enemyRandom.NextGaussian() * EnemySpread * range);
            _incoming.Add(new IncomingShell(Target, impact, range / EnemyShellSpeed));
        }

        private void TickIncoming(double dt)
        {
            for (int i = 0; i < _incoming.Count; i++)
            {
                var shell = _incoming[i];
                shell.Remaining -= dt;
                if (shell.Remaining > 0) continue;
                _incoming.RemoveAt(i--);
                Land(shell.Impact);
            }
        }

        private void Land(SeaPoint impact)
        {
            double miss = impact.DistanceTo(OwnPosition);
            bool hit = miss <= Gun.Ballistics.HitRadius && !Disabled;
            if (hit)
            {
                Hull = Math.Max(0, Hull - HitDamage);
                Intercom.Print(Urgency.Decision, "HIT ON SHIP", $"HULL {Hull:0} PCT");
            }
            else Intercom.Print(Urgency.Information, "ENEMY SPLASH", $"{RoundTo10(miss)} M FROM SHIP");
            // The fort's spotter sees the splash and walks its aim onto us.
            if (_enemyAim != null)
            {
                var a = _enemyAim.Value;
                _enemyAim = new SeaPoint(a.X + (OwnPosition.X - impact.X) * EnemyCorrection,
                    a.Y + (OwnPosition.Y - impact.Y) * EnemyCorrection);
            }
            IncomingLanded?.Invoke(impact, hit);
            if (!hit || !Disabled) return;

            // Soft death and repair come with damage control; for now the mission is lost.
            HasTarget = false;
            Enemy = null;
            _incoming.Clear();
            Intercom.Print(Urgency.Decision, "SHIP DISABLED", "MISSION LOST", "NEW DAY FOLLOWS");
            _nextTargetIn = NextTargetDelay;
        }

        /// <summary>The nearest of the eight compass points to a bearing.</summary>
        public static string CompassPoint(double bearing) =>
            CompassPoints[(int)Math.Round(Angles.Wrap360(bearing) / 45.0) % 8];

        /// <summary>
        /// Where a splash fell relative to the target, as a spotter on our ship calls it: metres over
        /// (positive, beyond the target) or short along the line from our ship to the target, and
        /// metres right (positive) or left of that line, looking from our ship. Both are rounded to
        /// 10 m. Turning the correction wheels by the opposite amount moves the next shot onto it.
        /// </summary>
        public static (int Over, int Right) Spot(SeaPoint from, SeaPoint target, SeaPoint impact)
        {
            double line = from.BearingTo(target);
            double dx = impact.X - target.X, dy = impact.Y - target.Y;
            double a = Angles.ToRadians(line);
            double along = dx * Math.Sin(a) + dy * Math.Cos(a);
            double across = dx * Math.Cos(a) - dy * Math.Sin(a);
            return (RoundTo10(along), RoundTo10(across));
        }

        /// <summary>The spotting report's lines for an offset from <see cref="Spot"/>.</summary>
        public static string[] SpotLines(int over, int right) => new[]
        {
            over == 0 ? "ON RANGE" : over > 0 ? $"{over} M OVER" : $"{-over} M SHORT",
            right == 0 ? "ON LINE" : right > 0 ? $"{right} M RIGHT" : $"{-right} M LEFT",
        };

        private static int RoundTo10(double metres) => (int)(Math.Round(metres / 10.0, MidpointRounding.AwayFromZero) * 10);

        /// <summary>The bearing of a compass point's position on the dial.</summary>
        public static double CompassBearing(int point) => (point % 8) * 45.0;

        private void StandInLoad()
        {
            if (GunCard == null || Gun.Loaded != null || Magazine.Hoist != HoistState.Down) return;
            Magazine.SelectShell(GunCard.Load.Shell);
            Magazine.SelectCharge(GunCard.Load.Charge);
            if (Magazine.HoistBlock == null && Magazine.StartHoist()) Magazine.PressReady();
        }

        /// <summary>The gun house now works from this card (its gun half arrived); the splash report names it.</summary>
        public void SetGunCard(FireOrderCard card) => GunCard = card;

        /// <summary>A shell that lands on one of our own posts silences it.</summary>
        private void HitOwnPosts(SeaPoint impact)
        {
            foreach (var post in _posts)
            {
                if (post.Destroyed || post.Position.DistanceTo(impact) > Gun.Ballistics.HitRadius) continue;
                post.Destroyed = true;
                Intercom.Print(Urgency.Decision, "OBS " + post.Name, "NOT ANSWERING", "LAST SPLASH", "ON THE POST");
            }
        }

        private void LayTo(FireOrderCard card)
        {
            // The crew throws the coarse controls straight to the card; the gun follows at its own pace.
            GunCard = card;
            Gun.Bearing.Trim = 0;
            Gun.Elevation.Trim = 0;
            Gun.Bearing.Coarse = card.Solution.Bearing;
            Gun.Elevation.Coarse = card.Solution.Elevation;
        }

        private void OnLanded(Shell shell)
        {
            // Shells still in the air when the target goes down splash harmlessly but still show.
            double miss = HasTarget ? shell.Impact.DistanceTo(Target) : double.NaN;
            bool hit = HasTarget && miss <= Gun.Ballistics.HitRadius;
            var splash = new Splash(shell.Number, shell.Impact, miss, hit);
            _splashes.Add(splash);
            _shotsAtTarget++;
            Splashed?.Invoke(splash);
            HitOwnPosts(shell.Impact);
            _cardOfShell.TryGetValue(shell.Number, out var card);
            _cardOfShell.Remove(shell.Number);
            if (!HasTarget) return;
            bool destroyed = hit && ShellEffect.Destroys(shell.Load.Shell, TargetKind);
            if (!destroyed)
            {
                // The impact report names the card and what was actually fired (GDD section 4), then
                // where it fell; a hit with the wrong shell says so.
                var lines = new List<string>
                {
                    card != null ? $"CARD {card.Number:000}" : "NO CARD",
                    "FIRED " + shell.Load,
                };
                if (hit) lines.AddRange(new[] { "HIT", "NO EFFECT" });
                else
                {
                    var (over, right) = Spot(OwnPosition, Target, shell.Impact);
                    lines.AddRange(SpotLines(over, right));
                }
                Intercom.Print(Urgency.Information, $"SPLASH {shell.Number:000}", lines.ToArray());
                return;
            }

            HasTarget = false;
            Enemy = null; // a destroyed fort sees and fires no more; its shells in the air still land
            Intercom.Print(Urgency.Result, "TARGET DESTROYED", $"SHELLS {_shotsAtTarget}", "WELL DONE");
            TargetDestroyed?.Invoke();
            _nextTargetIn = NextTargetDelay;
        }
    }

    /// <summary>A shell of the enemy in the air: where it will land and when.</summary>
    public sealed class IncomingShell
    {
        public IncomingShell(SeaPoint from, SeaPoint impact, double flightSeconds)
        {
            From = from;
            Impact = impact;
            FlightSeconds = flightSeconds;
            Remaining = flightSeconds;
        }

        public SeaPoint From { get; }
        public SeaPoint Impact { get; }
        public double FlightSeconds { get; }
        public double Remaining { get; internal set; }
    }
}
