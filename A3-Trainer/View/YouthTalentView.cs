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
    /// <summary>How likely each talent is for a new youth player: the game's chances or a distribution of the user's.</summary>
    internal sealed class YouthTalentView : TrainerView
    {
        private readonly A3Game game;

        private readonly RadioButton gameChances = new RadioButton { Text = "Wie im Spiel" };
        private readonly RadioButton ownChances = new RadioButton { Text = "Eigene Verteilung" };
        private readonly NumericUpDown[] chances = Enumerable.Range(0, YouthTalent.Talents)
            .Select(i => new NumericUpDown { Minimum = 0, Maximum = 100, TextAlign = HorizontalAlignment.Right }).ToArray();
        private readonly Label[] gameValues = Enumerable.Range(0, YouthTalent.Talents).Select(i => new Label { TextAlign = ContentAlignment.MiddleRight }).ToArray();
        private readonly Label sum = new Label();
        private readonly Label budget = new Label();
        private readonly Button save = new Button { Text = "Speichern" };
        private readonly Button reload = new Button { Text = "Neu laden" };
        private readonly Label status = new Label();

        private bool connected;
        // The distribution saved, set again when the game has been restarted; null = the game's chances.
        private int[] saved;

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
            this.gameChances.SetBounds(12, 22, 280, 20);
            this.ownChances.SetBounds(12, 44, 280, 20);
            this.ownChances.CheckedChanged += (s, e) => this.EnableChances();
            box.Controls.Add(this.gameChances);
            box.Controls.Add(this.ownChances);

            box.Controls.Add(new Label { Text = "Talent", Bounds = new Rectangle(30, 76, 80, 18) });
            box.Controls.Add(new Label { Text = "Eigene (%)", Bounds = new Rectangle(116, 76, 70, 18), TextAlign = ContentAlignment.MiddleRight });
            box.Controls.Add(new Label { Text = "Im Spiel (%)", Bounds = new Rectangle(196, 76, 80, 18), TextAlign = ContentAlignment.MiddleRight });
            for (int talent = 0; talent < YouthTalent.Talents; talent++)
            {
                int y = 100 + talent * 26;
                box.Controls.Add(new Label { Text = Tables.Talents[talent], Bounds = new Rectangle(30, y + 3, 80, 18) });
                this.chances[talent].SetBounds(126, y, 60, 21);
                this.chances[talent].ValueChanged += (s, e) => this.ShowSum();
                box.Controls.Add(this.chances[talent]);
                this.gameValues[talent].SetBounds(206, y + 3, 70, 18);
                box.Controls.Add(this.gameValues[talent]);
            }
            this.sum.SetBounds(30, 234, 250, 18);
            box.Controls.Add(this.sum);

            this.budget.SetBounds(300, 22, 284, 46);
            box.Controls.Add(this.budget);
            box.Controls.Add(new Label
            {
                Text = "Das Talent eines neuen Jugendspielers würfelt das Spiel, wenn er zu einem Verein kommt, etwa nach einem " +
                       "Jugendtag. Je höher der Jugendetat des Vereins, desto größer die Chance auf ein großes Talent. Eine eigene " +
                       "Verteilung gilt für alle Vereine.\n\nSie gilt, solange das Spiel läuft; nach einem Neustart des Spiels setzt " +
                       "der Trainer sie wieder, sobald er verbunden ist.",
                Bounds = new Rectangle(300, 76, 284, 150),
            });
            this.Controls.Add(box);

            this.save.SetBounds(8, 356, 110, 25);
            this.save.Click += (s, e) => this.Save();
            this.reload.SetBounds(124, 356, 110, 25);
            this.reload.Click += (s, e) => this.RefreshValues();
            this.status.SetBounds(240, 360, 366, 20);
            this.Controls.AddRange(new Control[] { this.save, this.reload, this.status });
        }

        /// <summary>Reads the distribution in use and the game's chances for the own club (or clears the page if no game is attached).</summary>
        internal void RefreshValues()
        {
            this.connected = this.IsGameRunning(silent: true) && this.Talents != null;
            int[] current = this.connected ? this.Talents.Current() : null;
            ClubKey? own = this.connected ? this.game.OwnClub() : null;
            int? youthBudget = own.HasValue ? this.game.YouthBudget(own.Value) : null;
            int[] game = youthBudget.HasValue ? this.Talents.GameDistribution(youthBudget.Value) : null;

            for (int talent = 0; talent < YouthTalent.Talents; talent++)
            {
                this.gameValues[talent].Text = game != null ? game[talent].ToString(CultureInfo.InvariantCulture) : "";
                // Without an own distribution, the game's chances as a start for one.
                int[] start = current ?? game;
                this.chances[talent].Value = start != null ? start[talent] : 0;
            }
            this.budget.Text = game != null
                ? "Jugendetat Ihres Vereins: " + youthBudget.Value.ToString("N0", CultureInfo.GetCultureInfo("de-DE")) + " DM"
                : "";
            this.ownChances.Checked = current != null;
            this.gameChances.Checked = current == null;
            this.gameChances.Enabled = this.ownChances.Enabled = this.save.Enabled = this.connected;
            this.EnableChances();
            this.ShowSum();
            this.status.Text = this.connected ? "" : "Kein Spiel verbunden";
        }

        /// <summary>After the game has been restarted: sets the saved distribution again.</summary>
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
            foreach (NumericUpDown chance in this.chances)
                chance.Enabled = this.connected && this.ownChances.Checked;
        }

        private int[] Chances() => this.chances.Select(c => (int)c.Value).ToArray();

        private void ShowSum()
        {
            int total = this.Chances().Sum();
            this.sum.Text = "Summe: " + total + " %";
            this.sum.ForeColor = total == 100 ? A3Theme.Text : Color.Firebrick;
        }

        private void Save()
        {
            if (!this.connected || !this.IsGameRunning())
                return;
            int[] wanted = this.ownChances.Checked ? this.Chances() : null;
            if (wanted != null && !YouthTalent.IsValid(wanted))
            {
                this.status.Text = "Die Summe muss 100 % ergeben";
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
