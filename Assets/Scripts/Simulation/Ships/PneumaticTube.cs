using System;
using System.Collections.Generic;
using FairDawn.Simulation.Gunnery;

namespace FairDawn.Simulation.Ships
{
    /// <summary>Which half of a fire-order card: the gun half (bearing, elevation) or the magazine half (shell, charge).</summary>
    public enum HalfKind
    {
        Gun,
        Magazine,
    }

    /// <summary>One half of a torn fire-order card. Both halves carry the card's number.</summary>
    public readonly struct CardHalf
    {
        public CardHalf(FireOrderCard card, HalfKind kind)
        {
            Card = card ?? throw new ArgumentNullException(nameof(card));
            Kind = kind;
        }

        public FireOrderCard Card { get; }
        public HalfKind Kind { get; }
        public int Number => Card.Number;
    }

    /// <summary>
    /// A pneumatic tube from the command post to one room (GDD section 4). A half dropped in arrives
    /// after <see cref="TravelSeconds"/>; several can be under way at once. At the far end the newest
    /// number stays in the card holder: a half older than the one already there is thrown away.
    /// </summary>
    public sealed class PneumaticTube : ITickable
    {
        private readonly List<(CardHalf Half, double Remaining)> _inTransit = new List<(CardHalf, double)>();

        public PneumaticTube(HalfKind carries, double travelSeconds = 3)
        {
            if (travelSeconds < 0) throw new ArgumentOutOfRangeException(nameof(travelSeconds));
            Carries = carries;
            TravelSeconds = travelSeconds;
        }

        /// <summary>The half this tube takes (the gun tube only takes gun halves).</summary>
        public HalfKind Carries { get; }

        public double TravelSeconds { get; set; }

        /// <summary>A card is on its way (the tube's indicator lamp).</summary>
        public bool InTransit => _inTransit.Count > 0;

        /// <summary>Seconds until the first half under way arrives (0 when none).</summary>
        public double NextArrival => _inTransit.Count > 0 ? _inTransit[0].Remaining : 0;

        /// <summary>The half in the receiving room's holder, or null before the first arrives.</summary>
        public CardHalf? Delivered { get; private set; }

        public event Action<CardHalf> Sent;
        public event Action<CardHalf> Arrived;

        /// <summary>Drop a half in. False when it is the wrong half for this tube.</summary>
        public bool Send(CardHalf half)
        {
            if (half.Kind != Carries) return false;
            _inTransit.Add((half, TravelSeconds));
            Sent?.Invoke(half);
            return true;
        }

        public void Tick(double dt = SimClock.StepSeconds)
        {
            for (int i = 0; i < _inTransit.Count; i++)
            {
                var (half, remaining) = _inTransit[i];
                remaining -= dt;
                if (remaining > 0)
                {
                    _inTransit[i] = (half, remaining);
                    continue;
                }
                _inTransit.RemoveAt(i--);
                // A copy (same number) replaces the half there; an older number is out of date.
                if (Delivered != null && half.Number < Delivered.Value.Number) continue;
                Delivered = half;
                Arrived?.Invoke(half);
            }
        }
    }
}
