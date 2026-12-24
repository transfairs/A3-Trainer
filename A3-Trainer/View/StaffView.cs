using A3_Trainer.Controller;
using A3_Trainer.Model;
using AnstossTrainer.Shared;
using System;
using System.Drawing;
using System.Windows.Forms;

namespace A3_Trainer.View
{
    /// <summary>A club's manager and trainer, and their dismissal by the board.</summary>
    internal sealed class StaffView : TrainerView
    {
        private readonly A3Game game;

        private readonly Label manager = new Label();
        private readonly Label trainer = new Label();
        private readonly CheckBox dismissManager = new CheckBox { Text = "Entlassen" };
        private readonly CheckBox dismissTrainer = new CheckBox { Text = "Entlassen" };
        private readonly Button save = new Button { Text = "Speichern" };
        private readonly Button reload = new Button { Text = "Neu laden" };
        private readonly Label status = new Label();

        private ClubStaff shown;

        /// <summary>Creates the page, reading through <paramref name="game"/>.</summary>
        internal StaffView(ProcessMemory memory, A3Game game) : base(memory)
        {
            this.game = game;
            this.Size = new Size(630, 423);
            this.Font = new Font("Microsoft Sans Serif", 8.25f);
            this.BuildLayout();
            A3Theme.Apply(this);
        }

        protected override string GameDisplayName => "Anstoss-3";

        /// <summary>The club the page shows.</summary>
        internal ClubKey Club { get; set; }

        private void BuildLayout()
        {
            var staff = new GroupBox { Text = "Trainerstab", Bounds = new Rectangle(8, 8, 598, 186) };
            staff.Controls.Add(new Label { Text = "Manager", Bounds = new Rectangle(12, 27, 100, 18) });
            this.manager.SetBounds(120, 27, 300, 18);
            this.dismissManager.SetBounds(440, 24, 140, 22);
            staff.Controls.Add(new Label { Text = "Trainer", Bounds = new Rectangle(12, 59, 100, 18) });
            this.trainer.SetBounds(120, 59, 300, 18);
            this.dismissTrainer.SetBounds(440, 56, 140, 22);
            staff.Controls.AddRange(new Control[] { this.manager, this.dismissManager, this.trainer, this.dismissTrainer });
            staff.Controls.Add(new Label
            {
                Text = "Ein Haken lässt den Vorstand den Manager oder Trainer zum nächsten Wochenwechsel entlassen, so als " +
                       "hätte die Mehrheit der Aktionäre dafür gestimmt. Am Tag darauf stellt der Verein einen Nachfolger ein. " +
                       "Das geht bei Vereinen mit und ohne Aktien. Wer Manager und Trainer zugleich ist, geht ganz. " +
                       "Manager und Trainer, die ein Spieler ist, bleiben im Amt.",
                Bounds = new Rectangle(12, 96, 574, 80),
            });
            this.Controls.Add(staff);
            // One coach in both roles leaves as a whole, so the two boxes go together.
            this.dismissManager.CheckedChanged += (s, e) => this.Couple(this.dismissManager, this.dismissTrainer);
            this.dismissTrainer.CheckedChanged += (s, e) => this.Couple(this.dismissTrainer, this.dismissManager);

            this.save.SetBounds(8, 332, 110, 25);
            this.save.Click += (s, e) => this.Save();
            this.reload.SetBounds(124, 332, 110, 25);
            this.reload.Click += (s, e) => this.RefreshValues();
            this.status.SetBounds(240, 336, 366, 20);
            this.Controls.AddRange(new Control[] { this.save, this.reload, this.status });
        }

        /// <summary>Reads the manager and trainer from the game (or clears the view if there is no club).</summary>
        internal void RefreshValues()
        {
            this.shown = this.IsGameRunning(silent: true) ? this.game.ReadStaff(this.Club) : null;
            this.save.Enabled = this.shown != null;
            if (this.shown == null)
            {
                this.manager.Text = this.trainer.Text = "";
                this.dismissManager.Checked = this.dismissTrainer.Checked = false;
                this.dismissManager.Enabled = this.dismissTrainer.Enabled = false;
                this.status.Text = "Kein Verein gefunden";
                return;
            }

            this.manager.Text = Describe(this.shown.ManagerName, this.shown.HumanManager);
            this.trainer.Text = Describe(this.shown.TrainerName, this.shown.HumanTrainer);
            this.dismissManager.Enabled = this.shown.ManagerDismissable;
            this.dismissTrainer.Enabled = this.shown.TrainerDismissable;
            bool manager = this.shown.ManagerDismissable && this.shown.DismissManager > 50;
            bool trainer = this.shown.TrainerDismissable && this.shown.DismissTrainer > 50;
            if (this.shown.SharedCoach)
                manager = trainer = manager || trainer;   // either vote dismisses him
            this.dismissManager.Checked = manager;
            this.dismissTrainer.Checked = trainer;
            this.status.Text = "";
        }

        private void Couple(CheckBox changed, CheckBox other)
        {
            if (this.shown != null && this.shown.SharedCoach && other.Checked != changed.Checked)
                other.Checked = changed.Checked;
        }

        private static string Describe(string name, int human) =>
            name.Length == 0 ? "keiner" : human != 0 ? name + " (Spieler " + human + ")" : name;

        private void Save()
        {
            if (this.shown == null || !this.IsGameRunning())
                return;
            try
            {
                this.game.SaveStaff(this.shown, this.dismissManager.Checked, this.dismissTrainer.Checked);
                Logger.Debug("Trainerstab gespeichert");
                this.RefreshValues();
                this.status.Text = "Gespeichert";
            }
            catch (Exception ex)
            {
                Logger.Error("Trainerstab konnte nicht gespeichert werden", ex);
                this.status.Text = "Fehler beim Speichern";
            }
        }
    }
}
