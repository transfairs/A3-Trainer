namespace A3_Trainer.Model
{
    /// <summary>The cup competitions whose finalists can be chosen.</summary>
    internal enum CupKind
    {
        /// <summary>The cup of one country.</summary>
        Domestic,
        /// <summary>The Champions League.</summary>
        ChampionsLeague,
        /// <summary>The UEFA cup.</summary>
        Uefa,
    }

    /// <summary>The final of a cup competition in the running season.</summary>
    internal sealed class CupFinal
    {
        /// <summary>The competition.</summary>
        internal CupKind Kind { get; set; }
        /// <summary>The country of a domestic cup, 0 for the European cups.</summary>
        internal int Country { get; set; }
        /// <summary>The two finalists once the game has set them, else null.</summary>
        internal ClubKey[] Teams { get; set; }
    }
}
