using System;

namespace A3_Trainer.Model
{
    /// <summary>Up to which debts a club of one league level is sure of its licence, and from which it gets none.</summary>
    internal sealed class LicenceLimit
    {
        /// <summary>The highest limit the trainer offers, in DM.</summary>
        internal const int Max = 1000000000;

        /// <summary>Debts in DM up to which the licence is certain.</summary>
        internal int Safe { get; set; }
        /// <summary>Debts in DM from which there is no licence; the chance falls evenly in between.</summary>
        internal int None { get; set; }

        /// <summary>Whether both limits are in range and in order.</summary>
        internal bool IsValid => this.Safe >= 0 && this.None >= this.Safe && this.None <= Max;

        /// <summary>The chance in percent of a club with this <paramref name="wealth"/> under own limits.</summary>
        internal int Chance(long wealth)
        {
            long debts = -wealth;
            if (debts <= this.Safe)
                return 100;
            return debts >= this.None ? 0 : (int)((this.None - debts) * 100 / (this.None - this.Safe));
        }
    }

    /// <summary>How a club stands for its licence.</summary>
    internal sealed class LicenceOutlook
    {
        /// <summary>The club.</summary>
        internal ClubKey Key { get; set; }
        /// <summary>Its name.</summary>
        internal string Name { get; set; } = "";
        /// <summary>Its league level, 0 for the top league.</summary>
        internal int Level { get; set; }
        /// <summary>What the licence is decided by: the money less the loans plus the investments, in DM.</summary>
        internal long Wealth { get; set; }
        /// <summary>The chance of the licence in percent.</summary>
        internal int Chance { get; set; }
        /// <summary>DM the club may still lose until its licence is at risk; negative when it already is.</summary>
        internal long Margin { get; set; }

        /// <summary>What the game's own chance depends on besides the wealth.</summary>
        internal sealed class Circumstances
        {
            /// <summary>The fan crowd (0 = most fans) and the financial power.</summary>
            internal int FanCrowd, FinancialPower;
            /// <summary>Whether a computer coaches the club.</summary>
            internal bool Computer;
            /// <summary>Whether the career is in its first season, and the club's wealth at its start.</summary>
            internal bool FirstSeason;
            /// <summary>The wealth at the start of the season.</summary>
            internal long StartWealth;
            /// <summary>Debts above which a club that started with them gets the licence in the first season.</summary>
            internal long FirstSeasonDebts;
        }

        /// <summary>
        /// The game's own chance (FUN_006941C5) with its limits <paramref name="limit"/> for the league level and its
        /// money step <paramref name="unit"/>.
        /// </summary>
        internal static int GameChance(int level, long wealth, LicenceLimit limit, int unit, Circumstances club)
        {
            if (club.Computer && club.FinancialPower > 3)
                return 100;
            if (level < 2 && club.FirstSeason && club.StartWealth <= -club.FirstSeasonDebts && wealth > club.StartWealth)
                return 100;
            long debts = -wealth;
            bool top = level < 2;
            if (top ? debts < limit.Safe : debts <= limit.Safe)
                return 100;
            if (top ? debts > limit.None : debts >= limit.None)
                return 0;
            long steps = debts / unit - limit.Safe / unit;
            long chance = 100 - (top ? steps : steps * 25 / 10);
            chance += Bonus(club.FanCrowd) + Bonus(club.FinancialPower);
            return (int)Math.Max(0, Math.Min(100, chance));
        }

        private static int Bonus(int value)
        {
            switch (value)
            {
                case 0: return 10;
                case 1: return 5;
                case 5: return -5;
                case 6: return -10;
                default: return 0;
            }
        }
    }
}
