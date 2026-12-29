namespace A3_Trainer.Model
{
    /// <summary>A coach a club employs next to its trainer: the assistant coach or the goalkeeping coach.</summary>
    internal sealed class AssistantCoach
    {
        /// <summary>Whether this is the goalkeeping coach.</summary>
        internal bool Goalkeeping { get; set; }
        /// <summary>The coach's number in the game's list.</summary>
        internal int Number { get; set; }
        /// <summary>First name.</summary>
        internal string FirstName { get; set; } = "";
        /// <summary>Last name.</summary>
        internal string LastName { get; set; } = "";
        /// <summary>Competence, 0-15.</summary>
        internal int Competence { get; set; }
        /// <summary>Reputation (index into <see cref="Reputations"/>); the game shows it only for assistant coaches.</summary>
        internal int Reputation { get; set; }
        /// <summary>The year the contract ends in.</summary>
        internal int ContractEnd { get; set; }
        /// <summary>Salary in DM per year.</summary>
        internal int Salary { get; set; }

        /// <summary>The reputations as the game names them.</summary>
        internal static readonly string[] Reputations =
            { "Kumpeltyp", "lustiger Geselle", "Motivationskünstler", "PR-Mann", "Schleifer", "Wissenschaftler", "-" };

        /// <summary>An independent copy to edit.</summary>
        internal AssistantCoach Clone() => (AssistantCoach)this.MemberwiseClone();
    }
}
