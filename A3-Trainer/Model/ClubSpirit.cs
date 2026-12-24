namespace A3_Trainer.Model
{
    /// <summary>A club's will to win, mood and respect, the values the game's team comparison shows as bars.</summary>
    internal sealed class ClubSpirit
    {
        /// <summary>The highest value of each, as the game limits them.</summary>
        internal const int Max = 200;

        /// <summary>The club.</summary>
        internal ClubKey Key { get; set; }
        /// <summary>The part of the will to win the game works out from the squad.</summary>
        internal int WinningBase { get; set; }
        /// <summary>What events (results, speeches, news) add to the base, may be negative.</summary>
        internal int WinningBonus { get; set; }
        /// <summary>The will to win as the game uses it: base plus bonus, 0 to 200.</summary>
        internal int Winning => Clamp(this.WinningBase + this.WinningBonus);
        /// <summary>The team's mood, 0 to 200.</summary>
        internal int Mood { get; set; }
        /// <summary>The respect of the opponents, 0 to 200.</summary>
        internal int Respect { get; set; }

        /// <summary>Sets the bonus so that the will to win becomes <paramref name="value"/> with the current base.</summary>
        internal void SetWinning(int value) => this.WinningBonus = Clamp(value) - this.WinningBase;

        /// <summary>A copy to edit.</summary>
        internal ClubSpirit Clone() => (ClubSpirit)this.MemberwiseClone();

        private static int Clamp(int value) => value < 0 ? 0 : value > Max ? Max : value;
    }
}
