using A3_Trainer.Controller;
using A3_Trainer.Model;
using AnstossTrainer.Shared;
using System;
using System.Drawing;
using System.Windows.Forms;

namespace A3_Trainer.View
{
    /// <summary>A club's will to win, mood and respect, the bars of the game's team comparison.</summary>
    internal sealed class SpiritView : TrainerView
    {
        private readonly A3Game game;

        private readonly NumericUpDown winning = Value();
        private readonly Label winningBase = new Label();
        private readonly NumericUpDown mood = Value();
        private readonly NumericUpDown respect = Value();
        private readonly Button save = new Button { Text = "Speichern" };
        private readonly Button reload = new Button { Text = "Neu laden" };
        private readonly Label status = new Label();

        private ClubSpirit shown;

        /// <summary>Creates the page, reading through <paramref name="game"/>.</summary>
        internal SpiritView(ProcessMemory memory, A3Game game) : base(memory)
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
            var spirit = new GroupBox { Text = "Teamgeist", Bounds = new Rectangle(8, 8, 598, 118) };
            int y = 22;
            void Row(string caption, NumericUpDown input, Label note)
            {
                spirit.Controls.Add(new Label { Text = caption, Bounds = new Rectangle(12, y + 3, 186, 18) });
                input.SetBounds(200, y, 160, 21);
                spirit.Controls.Add(input);
                if (note != null)
                {
                    note.SetBounds(370, y + 3, 220, 18);
                    spirit.Controls.Add(note);
                }
                y += 32;
            }
            Row("Siegeswille (0 bis 200)", this.winning, this.winningBase);
            Row("Stimmung (0 bis 200)", this.mood, null);
            Row("Respekt der Gegner (0 bis 200)", this.respect, null);
            this.Controls.Add(spirit);

            this.save.SetBounds(8, 332, 110, 25);
            this.save.Click += (s, e) => this.Save();
            this.reload.SetBounds(124, 332, 110, 25);
            this.reload.Click += (s, e) => this.RefreshValues();
            this.status.SetBounds(240, 336, 366, 20);
            this.Controls.AddRange(new Control[] { this.save, this.reload, this.status });
        }

        /// <summary>Reads the values from the game (or clears the view if there is no club).</summary>
        internal void RefreshValues()
        {
            this.shown = this.IsGameRunning(silent: true) ? this.game.ReadSpirit(this.Club) : null;
            this.save.Enabled = this.shown != null;
            if (this.shown == null)
            {
                this.ClearAllFields(this);
                this.winningBase.Text = "";
                this.status.Text = "Kein Verein gefunden";
                return;
            }

            this.winning.Value = this.shown.Winning;
            this.winningBase.Text = "davon aus dem Kader: " + this.shown.WinningBase;
            this.mood.Value = InRange(this.shown.Mood);
            this.respect.Value = InRange(this.shown.Respect);
            this.status.Text = "";
        }

        private void Save()
        {
            if (this.shown == null || !this.IsGameRunning())
                return;

            ClubSpirit edited = this.shown.Clone();
            // An unchanged will to win keeps its bonus, even where base plus bonus lies outside 0 to 200.
            if ((int)this.winning.Value != this.shown.Winning)
                edited.SetWinning((int)this.winning.Value);
            // Shown values that were outside 0 to 200 only change when edited.
            if ((int)this.mood.Value != InRange(this.shown.Mood))
                edited.Mood = (int)this.mood.Value;
            if ((int)this.respect.Value != InRange(this.shown.Respect))
                edited.Respect = (int)this.respect.Value;
            try
            {
                this.game.SaveSpirit(this.shown, edited);
                Logger.Debug("Teamgeist gespeichert");
                this.RefreshValues();
                this.status.Text = "Gespeichert";
            }
            catch (Exception ex)
            {
                Logger.Error("Teamgeist konnte nicht gespeichert werden", ex);
                this.status.Text = "Fehler beim Speichern";
            }
        }

        private static int InRange(int value) => Math.Min(Math.Max(value, 0), ClubSpirit.Max);

        private static NumericUpDown Value() => new NumericUpDown { Minimum = 0, Maximum = ClubSpirit.Max };
    }
}
