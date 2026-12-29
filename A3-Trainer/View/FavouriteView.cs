using A3_Trainer.Controller;
using AnstossTrainer.Shared;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace A3_Trainer.View
{
    /// <summary>How strong favourites and outsiders play: the game's overconfidence or own rules by strength lead.</summary>
    internal sealed class FavouriteView : TrainerView
    {
        private readonly RadioButton gameRules = new RadioButton { Text = "Wie im Spiel" };
        private readonly RadioButton ownRules = new RadioButton { Text = "Eigene Regeln" };
        private readonly CheckBox[] used = Row(i => new CheckBox { Text = $"Regel {i + 1}" });
        private readonly NumericUpDown[] leads = Row(i => Number(1, FavouriteStrength.MaxLead));
        private readonly NumericUpDown[] chances = Row(i => Number(0, 100));
        private readonly NumericUpDown[] favourites = Row(i => Number(FavouriteStrength.MinPercent, FavouriteStrength.MaxPercent));
        private readonly NumericUpDown[] opponents = Row(i => Number(FavouriteStrength.MinPercent, FavouriteStrength.MaxPercent));
        private readonly Button save = new Button { Text = "Speichern" };
        private readonly Button reload = new Button { Text = "Neu laden" };
        private readonly Label status = new Label();

        private bool connected;
        // The rules saved, set again when the game has been restarted; null = the game's own behaviour.
        private List<FavouriteRule> saved;

        // What the page offers as a start.
        private static readonly int[] StartLeads = { 40, 20, 10 };

        /// <summary>Creates the page.</summary>
        internal FavouriteView(ProcessMemory memory) : base(memory)
        {
            this.Size = new Size(614, 389);
            this.Font = new Font("Microsoft Sans Serif", 8.25f);
            this.BuildLayout();
            A3Theme.Apply(this);
        }

        /// <summary>Changes the match strengths in the game; set by the main window.</summary>
        internal FavouriteStrength Strengths { get; set; }

        protected override string GameDisplayName => "Anstoss-3";

        private static T[] Row<T>(Func<int, T> create) => Enumerable.Range(0, FavouriteStrength.MaxRules).Select(create).ToArray();

        private static NumericUpDown Number(int min, int max) =>
            new NumericUpDown { Minimum = min, Maximum = max, TextAlign = HorizontalAlignment.Right };

        private void BuildLayout()
        {
            var box = new GroupBox { Text = "Favoriten und Außenseiter", Bounds = new Rectangle(8, 6, 598, 342) };
            this.gameRules.SetBounds(12, 22, 280, 20);
            this.ownRules.SetBounds(12, 44, 280, 20);
            this.ownRules.CheckedChanged += (s, e) => this.EnableRules();
            box.Controls.Add(this.gameRules);
            box.Controls.Add(this.ownRules);

            string[] captions = { "Vorsprung ab", "In % der Spiele", "Favorit (%)", "Gegner (%)" };
            NumericUpDown[][] columns = { this.leads, this.chances, this.favourites, this.opponents };
            for (int column = 0; column < columns.Length; column++)
            {
                int x = 120 + column * 110;
                box.Controls.Add(new Label { Text = captions[column], Bounds = new Rectangle(x, 78, 100, 18), TextAlign = ContentAlignment.MiddleRight });
                for (int i = 0; i < FavouriteStrength.MaxRules; i++)
                {
                    columns[column][i].SetBounds(x + 30, 100 + i * 28, 70, 21);
                    box.Controls.Add(columns[column][i]);
                }
            }
            for (int i = 0; i < FavouriteStrength.MaxRules; i++)
            {
                this.used[i].SetBounds(30, 100 + i * 28, 90, 20);
                this.used[i].CheckedChanged += (s, e) => this.EnableRules();
                box.Controls.Add(this.used[i]);
            }
            box.Controls.Add(new Label
            {
                Text = "Der Vorsprung ist der Unterschied der Gesamtstärken („Ges.“ in der Mannschaftsaufstellung). Es gilt die Regel mit " +
                       "dem größten erreichten Vorsprung. Beide Mannschaften spielen dann mit dem eingetragenen Anteil ihrer Stärke, " +
                       "über 100 % also stärker als sonst.\n\nOhne eigene Regeln spielt der Favorit manchmal überheblich und " +
                       "schwächer. Eigene Regeln ersetzen das. Sie gelten für alle Spiele ab dem nächsten Spieltag, solange das Spiel " +
                       "läuft. Nach einem Neustart des Spiels setzt der Trainer sie wieder, sobald er verbunden ist.",
                Bounds = new Rectangle(12, 200, 574, 130),
            });
            this.Controls.Add(box);

            this.save.SetBounds(8, 356, 110, 25);
            this.save.Click += (s, e) => this.Save();
            this.reload.SetBounds(124, 356, 110, 25);
            this.reload.Click += (s, e) => this.RefreshValues();
            this.status.SetBounds(240, 360, 366, 20);
            this.Controls.AddRange(new Control[] { this.save, this.reload, this.status });
        }

        /// <summary>Reads the rules in use (or shows a start for own ones).</summary>
        internal void RefreshValues()
        {
            this.connected = this.IsGameRunning(silent: true) && this.Strengths != null;
            List<FavouriteRule> current = this.connected ? this.Strengths.Current() : null;
            for (int i = 0; i < FavouriteStrength.MaxRules; i++)
            {
                FavouriteRule rule = current == null || i < current.Count ? current?[i] : null;
                this.used[i].Checked = current == null || rule != null;
                this.leads[i].Value = rule?.Lead ?? StartLeads[i];
                this.chances[i].Value = rule?.Chance ?? 100;
                this.favourites[i].Value = rule?.Favourite ?? 100;
                this.opponents[i].Value = rule?.Opponent ?? 100;
            }
            this.ownRules.Checked = current != null;
            this.gameRules.Checked = current == null;
            this.gameRules.Enabled = this.ownRules.Enabled = this.save.Enabled = this.connected;
            this.EnableRules();
            this.status.Text = this.connected ? "" : "Kein Spiel verbunden";
        }

        /// <summary>After the game has been restarted: sets the saved rules again.</summary>
        internal void Reapply()
        {
            if (this.saved == null || this.Strengths == null)
                return;
            try
            {
                if (!this.Strengths.Set(this.saved))
                    Logger.Warn("Regeln für Favoriten konnten nicht wieder gesetzt werden");
            }
            catch (Exception ex)
            {
                Logger.Error("Regeln für Favoriten konnten nicht wieder gesetzt werden", ex);
            }
        }

        private void EnableRules()
        {
            bool own = this.connected && this.ownRules.Checked;
            for (int i = 0; i < FavouriteStrength.MaxRules; i++)
            {
                this.used[i].Enabled = own;
                foreach (NumericUpDown[] column in new[] { this.leads, this.chances, this.favourites, this.opponents })
                    column[i].Enabled = own && this.used[i].Checked;
            }
        }

        private List<FavouriteRule> Entered() =>
            Enumerable.Range(0, FavouriteStrength.MaxRules).Where(i => this.used[i].Checked).Select(i => new FavouriteRule
            {
                Lead = (int)this.leads[i].Value,
                Chance = (int)this.chances[i].Value,
                Favourite = (int)this.favourites[i].Value,
                Opponent = (int)this.opponents[i].Value,
            }).ToList();

        private void Save()
        {
            if (!this.connected || !this.IsGameRunning())
                return;
            List<FavouriteRule> wanted = this.ownRules.Checked ? this.Entered() : null;
            if (wanted != null && !FavouriteStrength.AreValid(wanted))
            {
                this.status.Text = wanted.Count == 0 ? "Keine Regel ausgewählt" : "Zwei Regeln haben denselben Vorsprung";
                return;
            }
            try
            {
                if (!this.Strengths.Set(wanted))
                {
                    this.status.Text = "Die Regeln ließen sich nicht setzen";
                    return;
                }
                this.saved = wanted;
                Logger.Debug("Regeln für Favoriten gespeichert");
                this.RefreshValues();
                this.status.Text = "Gespeichert";
            }
            catch (Exception ex)
            {
                Logger.Error("Regeln für Favoriten konnten nicht gespeichert werden", ex);
                this.status.Text = "Fehler beim Speichern";
            }
        }
    }
}
