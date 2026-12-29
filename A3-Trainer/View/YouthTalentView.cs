using A3_Trainer.Controller;
using A3_Trainer.Model;
using AnstossTrainer.Shared;
using System;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace A3_Trainer.View
{
    /// <summary>
    /// How likely each talent is for a new youth player: the game's chances or the user's, by youth budget and boarding school.
    /// </summary>
    internal sealed class YouthTalentView : TrainerView
    {
        private const int Rows = YouthChances.Levels * 2;

        private readonly A3Game game;

        private readonly RadioButton gameChances = new RadioButton { Text = "Wie im Spiel" };
        private readonly RadioButton ownChances = new RadioButton { Text = "Eigene Verteilung" };
        private readonly NumericUpDown[] budgets = Enumerable.Range(0, YouthChances.Levels)
            .Select(i => new NumericUpDown { Minimum = 0, Maximum = int.MaxValue, Increment = 100000, ThousandsSeparator = true, TextAlign = HorizontalAlignment.Right }).ToArray();
        // One row per level without and with boarding school, one column per talent.
        private readonly NumericUpDown[][] chances = Enumerable.Range(0, Rows).Select(row => Enumerable.Range(0, YouthTalent.Talents)
            .Select(i => new NumericUpDown { Minimum = 0, Maximum = 100, TextAlign = HorizontalAlignment.Right }).ToArray()).ToArray();
        private readonly Label[] sums = Enumerable.Range(0, Rows).Select(i => new Label { TextAlign = ContentAlignment.MiddleRight }).ToArray();
        private readonly Label[] gameValues = Enumerable.Range(0, YouthTalent.Talents).Select(i => new Label { TextAlign = ContentAlignment.MiddleRight }).ToArray();
        private readonly Label budget = new Label();
        private readonly Button copy = new Button { Text = "Erste Zeile für alle" };
        private readonly Button save = new Button { Text = "Speichern" };
        private readonly Button reload = new Button { Text = "Neu laden" };
        private readonly Label status = new Label();

        private bool connected;
        // The chances saved, set again when the game has been restarted; null = the game's.
        private YouthChances saved;

        /// <summary>Creates the page, reading through <paramref name="game"/>.</summary>
        internal YouthTalentView(ProcessMemory memory, A3Game game) : base(memory)
        {
            this.game = game;
            this.Size = new Size(614, 389);
            this.Font = new Font("Microsoft Sans Serif", 8.25f);
            this.BuildLayout();
            A3Theme.Apply(this);
        }

        /// <summary>Changes the talent roll in the game; set by the main window.</summary>
        internal YouthTalent Talents { get; set; }

        protected override string GameDisplayName => "Anstoss-3";

        private void BuildLayout()
        {
            var box = new GroupBox { Text = "Talent neuer Jugendspieler", Bounds = new Rectangle(8, 6, 598, 342) };
            this.gameChances.SetBounds(12, 18, 160, 20);
            this.ownChances.SetBounds(12, 38, 160, 20);
            this.ownChances.CheckedChanged += (s, e) => this.EnableChances();
            box.Controls.Add(this.gameChances);
            box.Controls.Add(this.ownChances);
            this.copy.SetBounds(440, 34, 146, 25);
            this.copy.Click += (s, e) => this.CopyFirstRow();
            box.Controls.Add(this.copy);

            int X(int talent) => 252 + talent * 57;
            box.Controls.Add(new Label { Text = "Jugendetat ab (DM)", Bounds = new Rectangle(12, 66, 110, 18) });
            box.Controls.Add(new Label { Text = "Jugendinternat", Bounds = new Rectangle(140, 66, 90, 18) });
            for (int talent = 0; talent < YouthTalent.Talents; talent++)
                box.Controls.Add(new Label { Text = Tables.Talents[talent] + " %", Bounds = new Rectangle(X(talent) - 6, 66, 56, 18), TextAlign = ContentAlignment.MiddleRight });
            for (int row = 0; row < Rows; row++)
            {
                int y = 86 + row * 24;
                if (row % 2 == 0)
                {
                    this.budgets[row / 2].SetBounds(12, y, 110, 21);
                    box.Controls.Add(this.budgets[row / 2]);
                }
                box.Controls.Add(new Label { Text = row % 2 == 0 ? "ohne" : "mit", Bounds = new Rectangle(140, y + 3, 60, 18) });
                for (int talent = 0; talent < YouthTalent.Talents; talent++)
                {
                    this.chances[row][talent].SetBounds(X(talent), y, 50, 21);
                    this.chances[row][talent].ValueChanged += (s, e) => this.ShowSums();
                    box.Controls.Add(this.chances[row][talent]);
                }
                this.sums[row].SetBounds(X(YouthTalent.Talents), y + 3, 48, 18);
                box.Controls.Add(this.sums[row]);
            }
            this.budget.SetBounds(12, 236, 230, 18);
            box.Controls.Add(this.budget);
            for (int talent = 0; talent < YouthTalent.Talents; talent++)
            {
                this.gameValues[talent].SetBounds(X(talent), 236, 34, 18);
                box.Controls.Add(this.gameValues[talent]);
            }
            box.Controls.Add(new Label
            {
                Text = "Das Talent eines neuen Jugendspielers würfelt das Spiel, wenn er zu einem Verein kommt oder entdeckt wird. Im " +
                       "Spiel hängt es nur vom Jugendetat ab, nicht vom Internat. Eigene Verteilungen gelten für alle Vereine, je nach " +
                       "ihrem Jugendetat und danach, ob sie ein fertiges Jugendinternat haben. Sie gelten, solange das Spiel läuft. Nach " +
                       "einem Neustart des Spiels setzt der Trainer sie wieder, sobald er verbunden ist.",
                Bounds = new Rectangle(12, 264, 574, 70),
            });
            this.Controls.Add(box);

            this.save.SetBounds(8, 356, 110, 25);
            this.save.Click += (s, e) => this.Save();
            this.reload.SetBounds(124, 356, 110, 25);
            this.reload.Click += (s, e) => this.RefreshValues();
            this.status.SetBounds(240, 360, 366, 20);
            this.Controls.AddRange(new Control[] { this.save, this.reload, this.status });
        }

        /// <summary>Reads the chances in use and the game's for the own club (or clears the page if no game is attached).</summary>
        internal void RefreshValues()
        {
            this.connected = this.IsGameRunning(silent: true) && this.Talents != null;
            YouthChances current = this.connected ? this.Talents.Current() : null;
            ClubKey? own = this.connected ? this.game.OwnClub() : null;
            int? youthBudget = own.HasValue ? this.game.YouthBudget(own.Value) : null;
            int[] game = youthBudget.HasValue ? this.Talents.GameDistribution(youthBudget.Value) : null;

            // Without own chances, the game's as a start for them.
            YouthChances shown = current ?? this.Start(game);
            for (int level = 0; level < YouthChances.Levels; level++)
                this.budgets[level].Value = Math.Max(shown.Budgets[level], 0);
            for (int talent = 0; talent < YouthTalent.Talents; talent++)
            {
                this.gameValues[talent].Text = game != null ? game[talent].ToString(CultureInfo.InvariantCulture) : "";
                for (int row = 0; row < Rows; row++)
                    this.chances[row][talent].Value = shown.Rows[row][talent];
            }
            this.budget.Text = game != null
                ? "Im Spiel bei Ihrem Etat (" + youthBudget.Value.ToString("N0", CultureInfo.GetCultureInfo("de-DE")) + " DM)"
                : "";
            this.ownChances.Checked = current != null;
            this.gameChances.Checked = current == null;
            this.gameChances.Enabled = this.ownChances.Enabled = this.save.Enabled = this.connected;
            this.EnableChances();
            this.ShowSums();
            this.status.Text = this.connected ? "" : "Kein Spiel verbunden";
        }

        // The game's chances at each level's budget, or the own club's everywhere if they can't be calculated.
        private YouthChances Start(int[] own)
        {
            YouthChances start = YouthChances.Same(own ?? new int[YouthTalent.Talents]);
            if (own != null)
                for (int row = 0; row < Rows; row++)
                    start.Rows[row] = this.Talents.GameDistribution(start.Budgets[row / 2]);
            return start;
        }

        /// <summary>After the game has been restarted: sets the saved chances again.</summary>
        internal void Reapply()
        {
            if (this.saved == null || this.Talents == null)
                return;
            try
            {
                if (!this.Talents.Set(this.saved))
                    Logger.Warn("Verteilung der Jugendtalente konnte nicht wieder gesetzt werden");
            }
            catch (Exception ex)
            {
                Logger.Error("Verteilung der Jugendtalente konnte nicht wieder gesetzt werden", ex);
            }
        }

        private void EnableChances()
        {
            bool own = this.connected && this.ownChances.Checked;
            foreach (NumericUpDown chance in this.chances.SelectMany(row => row))
                chance.Enabled = own;
            for (int level = 0; level < YouthChances.Levels; level++)
                this.budgets[level].Enabled = own && level > 0;     // the first level starts at 0
            this.copy.Enabled = own;
        }

        private void CopyFirstRow()
        {
            for (int row = 1; row < Rows; row++)
                for (int talent = 0; talent < YouthTalent.Talents; talent++)
                    this.chances[row][talent].Value = this.chances[0][talent].Value;
        }

        private YouthChances Entered() => new YouthChances
        {
            Budgets = this.budgets.Select(b => (int)b.Value).ToArray(),
            Rows = this.chances.Select(row => row.Select(c => (int)c.Value).ToArray()).ToArray(),
        };

        private void ShowSums()
        {
            for (int row = 0; row < Rows; row++)
            {
                decimal total = this.chances[row].Sum(c => c.Value);
                this.sums[row].Text = total + " %";
                this.sums[row].ForeColor = total == 100 ? A3Theme.Text : Color.Firebrick;
            }
        }

        private void Save()
        {
            if (!this.connected || !this.IsGameRunning())
                return;
            YouthChances wanted = this.ownChances.Checked ? this.Entered() : null;
            if (wanted != null && !wanted.IsValid)
            {
                this.status.Text = wanted.HasRisingBudgets ? "Jede Zeile muss 100 % ergeben" : "Der Jugendetat muss von Stufe zu Stufe steigen";
                return;
            }
            try
            {
                if (!this.Talents.Set(wanted))
                {
                    this.status.Text = "Die Verteilung ließ sich nicht setzen";
                    return;
                }
                this.saved = wanted;
                Logger.Debug("Verteilung der Jugendtalente gespeichert");
                this.RefreshValues();
                this.status.Text = "Gespeichert";
            }
            catch (Exception ex)
            {
                Logger.Error("Verteilung der Jugendtalente konnte nicht gespeichert werden", ex);
                this.status.Text = "Fehler beim Speichern";
            }
        }
    }
}
