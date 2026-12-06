namespace FairDawn.Simulation.Gunnery
{
    /// <summary>
    /// The fire-order card the computer prints (GDD section 4). It tears into two halves with the
    /// same number: the gun half (bearing and elevation) and the magazine half (shell and charge).
    /// </summary>
    public sealed class FireOrderCard
    {
        public FireOrderCard(int number, bool isCopy, FireInputs inputs, FireSolution solution, string shell, int charge)
        {
            Number = number;
            IsCopy = isCopy;
            Inputs = inputs;
            Solution = solution;
            Shell = shell;
            Charge = charge;
        }

        public int Number { get; }

        /// <summary>A reprint of the previous card: nothing changed, so it keeps its number.</summary>
        public bool IsCopy { get; }

        public FireInputs Inputs { get; }
        public FireSolution Solution { get; }

        /// <summary>Magazine half (shell knob and charge lever arrive in step 3).</summary>
        public string Shell { get; }
        public int Charge { get; }
    }

    /// <summary>
    /// The card printer: one pull, one card. Pulling again with the same inputs prints a copy with
    /// the same number; changed inputs print a new number, which replaces the older card.
    /// </summary>
    public sealed class CardPrinter
    {
        private readonly BallisticsSettings _ballistics;

        public CardPrinter(BallisticsSettings ballistics) => _ballistics = ballistics;

        public FireOrderCard Last { get; private set; }

        /// <summary>Why the last pull printed nothing (None after a printed card).</summary>
        public SolutionProblem LastProblem { get; private set; }

        /// <summary>Prints a card, or null when the computer finds no solution (the inputs stay unprinted).</summary>
        public FireOrderCard Print(FireInputs inputs, string shell = "HE", int charge = 3)
        {
            var solution = FireControl.Solve(_ballistics, inputs);
            LastProblem = solution.Problem;
            if (!solution.IsValid) return null;
            bool copy = Last != null && Last.Inputs.Equals(inputs) && Last.Shell == shell && Last.Charge == charge;
            int number = copy ? Last.Number : (Last?.Number ?? 0) + 1;
            Last = new FireOrderCard(number, copy, inputs, solution, shell, charge);
            return Last;
        }
    }
}
