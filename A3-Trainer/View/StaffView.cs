using A3_Trainer.Controller;
using A3_Trainer.Model;
using AnstossTrainer.Shared;
using System;
using System.Drawing;
using System.Windows.Forms;

namespace A3_Trainer.View
{
    /// <summary>A club's manager and trainer with their dismissal by the board, and its assistant and goalkeeping coaches.</summary>
    internal sealed class StaffView : TrainerView
    {
        private readonly A3Game game;

        private readonly Label manager = new Label();
        private readonly Label trainer = new Label();
        private readonly CheckBox dismissManager = new CheckBox { Text = "Entlassen" };
        private readonly CheckBox dismissTrainer = new CheckBox { Text = "Entlassen" };
        private readonly CoachFields assistant = new CoachFields("Co-Trainer", goalkeeping: false);
        private readonly CoachFields goalkeeping = new CoachFields("Torwarttrainer", goalkeeping: true);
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
            var staff = new GroupBox { Text = "Manager und Trainer", Bounds = new Rectangle(8, 4, 598, 140) };
            staff.Controls.Add(new Label { Text = "Manager", Bounds = new Rectangle(12, 23, 100, 18) });
            this.manager.SetBounds(120, 23, 300, 18);
            this.dismissManager.SetBounds(440, 20, 140, 22);
            staff.Controls.Add(new Label { Text = "Trainer", Bounds = new Rectangle(12, 49, 100, 18) });
            this.trainer.SetBounds(120, 49, 300, 18);
            this.dismissTrainer.SetBounds(440, 46, 140, 22);
            staff.Controls.AddRange(new Control[] { this.manager, this.dismissManager, this.trainer, this.dismissTrainer });
            staff.Controls.Add(new Label
            {
                Text = "Ein Haken lässt den Vorstand den Manager oder Trainer zum nächsten Wochenwechsel entlassen, so als " +
                       "hätte die Mehrheit der Aktionäre dafür gestimmt. Am Tag darauf stellt der Verein einen Nachfolger ein. " +
                       "Das geht bei Vereinen mit und ohne Aktien. Wer Manager und Trainer zugleich ist, geht ganz. " +
                       "Manager und Trainer, die ein Spieler ist, bleiben im Amt.",
                Bounds = new Rectangle(12, 76, 574, 58),
            });
            this.Controls.Add(staff);
            this.assistant.Box.SetBounds(8, 150, 296, 174);
            this.goalkeeping.Box.SetBounds(310, 150, 296, 174);
            this.Controls.AddRange(new Control[] { this.assistant.Box, this.goalkeeping.Box });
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
            this.assistant.Show(this.shown != null ? this.game.ReadAssistantCoach(this.Club, goalkeeping: false) : null, this.game.BaseYear());
            this.goalkeeping.Show(this.shown != null ? this.game.ReadAssistantCoach(this.Club, goalkeeping: true) : null, this.game.BaseYear());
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
                foreach (CoachFields coach in new[] { this.assistant, this.goalkeeping })
                    if (coach.Shown != null)
                        this.game.SaveAssistantCoach(coach.Shown, coach.Edited());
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

        // The fields of one coach.
        private sealed class CoachFields
        {
            private readonly TextBox firstName = new TextBox { MaxLength = 31 };
            private readonly TextBox lastName = new TextBox { MaxLength = 31 };
            private readonly NumericUpDown competence = new NumericUpDown { Maximum = 15 };
            private readonly ComboBox reputation = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
            private readonly NumericUpDown salary = new NumericUpDown { Maximum = 100000000, Increment = 10000, ThousandsSeparator = true };
            private readonly NumericUpDown contractEnd = new NumericUpDown { Maximum = ushort.MaxValue };

            internal CoachFields(string title, bool goalkeeping)
            {
                this.Box = new GroupBox { Text = title };
                this.Row(20, "Vorname", this.firstName);
                this.Row(45, "Nachname", this.lastName);
                this.Row(70, "Kompetenz", this.competence);
                this.Row(95, "Gehalt (DM/Jahr)", this.salary);
                this.Row(120, "Vertrag bis", this.contractEnd);
                this.reputation.Items.AddRange(AssistantCoach.Reputations);
                if (!goalkeeping)
                    this.Row(145, "Ruf", this.reputation);
            }

            /// <summary>The group with the coach's fields.</summary>
            internal GroupBox Box { get; }

            /// <summary>The coach as read from the game, null = the club has none.</summary>
            internal AssistantCoach Shown { get; private set; }

            private void Row(int y, string text, Control field)
            {
                this.Box.Controls.Add(new Label { Text = text, Bounds = new Rectangle(12, y + 3, 100, 18) });
                field.SetBounds(120, y, 164, 21);
                this.Box.Controls.Add(field);
            }

            /// <summary>Fills the fields, or empties and locks them without a coach.</summary>
            internal void Show(AssistantCoach coach, int baseYear)
            {
                this.Shown = coach;
                foreach (Control field in new Control[] { this.firstName, this.lastName, this.competence, this.reputation, this.salary, this.contractEnd })
                    field.Enabled = coach != null;
                this.firstName.Text = coach?.FirstName ?? "";
                this.lastName.Text = coach?.LastName ?? "";
                this.competence.Value = Math.Min(coach?.Competence ?? 0, (int)this.competence.Maximum);
                this.reputation.SelectedIndex = coach != null && coach.Reputation < this.reputation.Items.Count ? coach.Reputation : -1;
                this.salary.Value = Math.Min(Math.Max(coach?.Salary ?? 0, 0), this.salary.Maximum);
                this.contractEnd.Minimum = 0;
                this.contractEnd.Maximum = ushort.MaxValue;
                this.contractEnd.Value = coach?.ContractEnd ?? 0;
                if (coach == null)
                    return;
                this.contractEnd.Minimum = Math.Min(coach.ContractEnd, baseYear + 1);
                this.contractEnd.Maximum = Math.Max(coach.ContractEnd, baseYear + A3Game.CoachContractYears);
            }

            /// <summary>The shown coach with the values of the fields.</summary>
            internal AssistantCoach Edited()
            {
                AssistantCoach edited = this.Shown.Clone();
                edited.FirstName = this.firstName.Text;
                edited.LastName = this.lastName.Text;
                edited.Competence = (int)this.competence.Value;
                edited.Reputation = this.reputation.SelectedIndex >= 0 ? this.reputation.SelectedIndex : this.Shown.Reputation;
                edited.Salary = (int)this.salary.Value;
                edited.ContractEnd = (int)this.contractEnd.Value;
                return edited;
            }
        }
    }
}
