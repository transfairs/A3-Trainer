namespace A3_Trainer.Model
{
    /// <summary>A club's manager and trainer, and whether the board is to dismiss them.</summary>
    internal sealed class ClubStaff
    {
        /// <summary>The club.</summary>
        internal ClubKey Key { get; set; }
        /// <summary>The computer manager (trainer list number), 0 = none.</summary>
        internal int Manager { get; set; }
        /// <summary>The computer trainer (trainer list number), 0 = none.</summary>
        internal int Trainer { get; set; }
        /// <summary>A computer coach who is manager and trainer in one (trainer list number), 0 = none.</summary>
        internal int Both { get; set; }
        /// <summary>The human manager (1-4) in charge as manager, 0 = a computer one.</summary>
        internal int HumanManager { get; set; }
        /// <summary>The human manager (1-4) in charge as trainer, 0 = a computer one.</summary>
        internal int HumanTrainer { get; set; }
        /// <summary>The name of the manager, or "" if there is none.</summary>
        internal string ManagerName { get; set; } = "";
        /// <summary>The name of the trainer, or "" if there is none.</summary>
        internal string TrainerName { get; set; } = "";
        /// <summary>The share of votes to dismiss the manager (percent); above 50 the board dismisses him.</summary>
        internal int DismissManager { get; set; }
        /// <summary>The share of votes to dismiss the trainer (percent); above 50 the board dismisses him.</summary>
        internal int DismissTrainer { get; set; }

        /// <summary>Whether one computer coach holds both roles, so dismissing either dismisses him.</summary>
        internal bool SharedCoach => this.HumanManager == 0 && this.HumanTrainer == 0 && this.Both != 0 && this.Manager == 0 && this.Trainer == 0;

        /// <summary>Whether the manager is a computer coach who can be dismissed.</summary>
        internal bool ManagerDismissable => this.HumanManager == 0 && (this.Manager != 0 || this.Both != 0);

        /// <summary>Whether the trainer is a computer coach who can be dismissed.</summary>
        internal bool TrainerDismissable => this.HumanTrainer == 0 && (this.Trainer != 0 || this.Both != 0);
    }
}
