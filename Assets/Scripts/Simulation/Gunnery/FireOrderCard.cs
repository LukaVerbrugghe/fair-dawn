namespace FairDawn.Simulation.Gunnery
{
    /// <summary>
    /// The fire-order card the computer prints (GDD section 4). It tears into two halves with the
    /// same number: the gun half (bearing and elevation) and the magazine half (shell and charge).
    /// </summary>
    public sealed class FireOrderCard
    {
        public FireOrderCard(int number, bool isCopy, FireInputs inputs, FireSolution solution, Load load)
        {
            Number = number;
            IsCopy = isCopy;
            Inputs = inputs;
            Solution = solution;
            Load = load;
        }

        public int Number { get; }

        /// <summary>A reprint of the previous card: nothing changed, so it keeps its number.</summary>
        public bool IsCopy { get; }

        public FireInputs Inputs { get; }
        public FireSolution Solution { get; }

        /// <summary>The magazine half: which shell and how many charge bags to load.</summary>
        public Load Load { get; }
    }

    /// <summary>
    /// The card printer: one pull, one card. Pulling again with the same inputs prints a copy with
    /// the same number; changed inputs print a new number, which replaces the older card.
    /// </summary>
    public sealed class CardPrinter
    {
        private readonly BallisticsSettings _ballistics;
        private readonly AmmunitionSettings _ammunition;

        public CardPrinter(BallisticsSettings ballistics, AmmunitionSettings ammunition = null)
        {
            _ballistics = ballistics;
            _ammunition = ammunition ?? new AmmunitionSettings();
        }

        public FireOrderCard Last { get; private set; }

        /// <summary>Why the last pull printed nothing (None after a printed card).</summary>
        public SolutionProblem LastProblem { get; private set; }

        /// <summary>
        /// Prints a card for the inputs fired with <paramref name="load"/>, or null when the computer
        /// finds no solution (too few charge bags for the range, for example).
        /// </summary>
        public FireOrderCard Print(FireInputs inputs, Load load)
        {
            var solution = FireControl.Solve(_ammunition.For(_ballistics, load), inputs);
            LastProblem = solution.Problem;
            if (!solution.IsValid) return null;
            bool copy = Last != null && Last.Inputs.Equals(inputs) && Last.Load == load;
            int number = copy ? Last.Number : (Last?.Number ?? 0) + 1;
            Last = new FireOrderCard(number, copy, inputs, solution, load);
            return Last;
        }

        /// <summary>Full charge, high explosive: the step 2 card.</summary>
        public FireOrderCard Print(FireInputs inputs) => Print(inputs, Load.Default);
    }
}
