namespace A3_Trainer.Model
{
    /// <summary>How the computer clubs buy players.</summary>
    internal sealed class ComputerTransfers
    {
        internal const int MaxActivity = 500;
        internal const int MaxOffset = 9;

        /// <summary>How often they look for a player, in percent of the game's own frequency.</summary>
        internal int Activity { get; set; } = 100;
        /// <summary>Whether the strength they look for follows <see cref="From"/> and <see cref="To"/> instead of the game's own.</summary>
        internal bool OwnStrength { get; set; }
        /// <summary>The lowest strength they look for, relative to the squad's average.</summary>
        internal int From { get; set; }
        /// <summary>The highest one.</summary>
        internal int To { get; set; }
        /// <summary>Whether the financial power picks the strength in that range (richest = highest) instead of chance.</summary>
        internal bool ByFinancialPower { get; set; }
        /// <summary>Whether they only buy with money in the bank and as long as the fee leaves their licence safe.</summary>
        internal bool WithinMeans { get; set; }

        /// <summary>Whether nothing differs from the game.</summary>
        internal bool IsGame => this.Activity == 100 && !this.OwnStrength && !this.WithinMeans;

        /// <summary>Whether every value is in the range the trainer offers.</summary>
        internal bool IsValid => this.Activity >= 0 && this.Activity <= MaxActivity &&
                                 this.From >= -MaxOffset && this.From <= this.To && this.To <= MaxOffset;

        /// <summary>A copy to edit.</summary>
        internal ComputerTransfers Clone() => (ComputerTransfers)this.MemberwiseClone();
    }
}
