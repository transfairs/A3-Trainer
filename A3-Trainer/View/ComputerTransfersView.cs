using A3_Trainer.Controller;
using A3_Trainer.Model;
using AnstossTrainer.Shared;
using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace A3_Trainer.View
{
    /// <summary>How often, how strong and with what money the computer clubs buy players.</summary>
    internal sealed class ComputerTransfersView : TrainerView
    {
        private readonly A3Game game;

        private readonly NumericUpDown activity = new NumericUpDown { Maximum = ComputerTransfers.MaxActivity, Increment = 10, TextAlign = HorizontalAlignment.Right };
        private readonly RadioButton gameStrength = new RadioButton { Text = "Wie im Spiel" };
        private readonly RadioButton ownStrength = new RadioButton { Text = "Abweichung vom Durchschnitt des Kaders" };
        private readonly NumericUpDown from = Offset();
        private readonly NumericUpDown to = Offset();
        private readonly CheckBox byPower = new CheckBox { Text = "Je höher die Finanzkraft, desto stärker" };
        private readonly CheckBox withinMeans = new CheckBox { Text = "Nur mit Geld auf dem Konto und sicherer Lizenz nach der Ablöse" };
        private readonly Button save = new Button { Text = "Speichern" };
        private readonly Button reload = new Button { Text = "Neu laden" };
        private readonly Label status = new Label();

        private bool connected;
        // The rules saved, set again when the game has been restarted; null = nothing saved yet.
        private ComputerTransfers saved;

        /// <summary>Creates the page, reading through <paramref name="game"/>.</summary>
        internal ComputerTransfersView(ProcessMemory memory, A3Game game) : base(memory)
        {
            this.game = game;
            this.Size = new Size(614, 389);
            this.Font = new Font("Microsoft Sans Serif", 8.25f);
            this.BuildLayout();
            A3Theme.Apply(this);
        }

        /// <summary>Changes the transfers in the game; set by the main window.</summary>
        internal TransferRules Rules { get; set; }

        /// <summary>The licence limits in use; set by the main window.</summary>
        internal LicenceRules Licences { get; set; }

        protected override string GameDisplayName => "Anstoss-3";

        private static NumericUpDown Offset() => new NumericUpDown
        {
            Minimum = -ComputerTransfers.MaxOffset,
            Maximum = ComputerTransfers.MaxOffset,
            TextAlign = HorizontalAlignment.Right,
        };

        private void BuildLayout()
        {
            var box = new GroupBox { Text = "Transfers der Computervereine", Bounds = new Rectangle(8, 6, 598, 342) };
            void Add(Control control, int x, int y, int width, int height)
            {
                control.SetBounds(x, y, width, height);
                box.Controls.Add(control);
            }
            Add(new Label { Text = "Transferaktivität (%)" }, 12, 27, 150, 18);
            Add(this.activity, 170, 24, 70, 21);
            Add(new Label { Text = "Gesuchte Stärke" }, 12, 58, 150, 18);
            Add(this.gameStrength, 170, 56, 400, 20);
            Add(this.ownStrength, 170, 78, 400, 20);
            this.ownStrength.CheckedChanged += (s, e) => this.EnableStrength();
            Add(new Label { Text = "von" }, 188, 105, 30, 18);
            Add(this.from, 220, 102, 60, 21);
            Add(new Label { Text = "bis" }, 292, 105, 26, 18);
            Add(this.to, 320, 102, 60, 21);
            Add(this.byPower, 188, 128, 380, 20);
            Add(new Label { Text = "Käufe" }, 12, 160, 150, 18);
            Add(this.withinMeans, 170, 158, 410, 20);
            Add(new Label
            {
                Text = "Computervereine suchen Spieler für Positionen, die in ihrem Kader fehlen oder schwach besetzt sind. Bei " +
                       "100 % Aktivität suchen sie so oft wie sonst, bei 0 % gar nicht.\n\nIm Spiel suchen sie etwa den Durchschnitt " +
                       "ihres Kaders. Mit einer Abweichung von -2 bis +3 sucht ein Verein mit Durchschnitt 8 Spieler der Stärke 6 bis 11, " +
                       "ein Punkt mehr oder weniger ist erlaubt. Mit Finanzkraft suchen die ärmsten Vereine am unteren und die reichsten " +
                       "am oberen Ende, sonst entscheidet der Zufall.\n\nDie Grenzen für eine sichere Lizenz stehen unter „Verein“, " +
                       "„Lizenz“. Nach einem Neustart des Spiels setzt der Trainer die Werte wieder, sobald er verbunden ist.",
            }, 12, 190, 574, 145);
            this.Controls.Add(box);

            this.save.SetBounds(8, 356, 110, 25);
            this.save.Click += (s, e) => this.Save();
            this.reload.SetBounds(124, 356, 110, 25);
            this.reload.Click += (s, e) => this.RefreshValues();
            this.status.SetBounds(240, 360, 366, 20);
            this.Controls.AddRange(new Control[] { this.save, this.reload, this.status });
        }

        /// <summary>Reads the rules in use.</summary>
        internal void RefreshValues()
        {
            this.connected = this.IsGameRunning(silent: true) && this.Rules != null;
            ComputerTransfers rules = this.connected ? this.Rules.Current() : new ComputerTransfers();
            this.activity.Value = Math.Min(Math.Max(rules.Activity, 0), ComputerTransfers.MaxActivity);
            this.from.Value = rules.OwnStrength ? rules.From : -1;
            this.to.Value = rules.OwnStrength ? rules.To : 1;
            this.byPower.Checked = rules.ByFinancialPower;
            this.withinMeans.Checked = rules.WithinMeans;
            this.ownStrength.Checked = rules.OwnStrength;
            this.gameStrength.Checked = !rules.OwnStrength;
            foreach (Control control in new Control[] { this.activity, this.gameStrength, this.ownStrength, this.withinMeans, this.save })
                control.Enabled = this.connected;
            this.EnableStrength();
            this.status.Text = this.connected ? "" : "Kein Spiel verbunden";
        }

        /// <summary>After the game has been restarted: sets the saved rules again.</summary>
        internal void Reapply() => this.Apply(this.saved);

        /// <summary>After other licence limits have been set: the purchases follow them.</summary>
        internal void UpdateLimits() => this.Apply(this.Rules?.Current());

        private void Apply(ComputerTransfers rules)
        {
            if (rules == null)
                return;
            try
            {
                if (!this.Rules.Set(rules, this.SafeDebts()))
                    Logger.Warn("Transferregeln konnten nicht wieder gesetzt werden");
            }
            catch (Exception ex)
            {
                Logger.Error("Transferregeln konnten nicht wieder gesetzt werden", ex);
            }
        }

        private int[] SafeDebts() => (this.Licences?.Current() ?? this.game.GameLicenceLimits()).Select(l => l.Safe).ToArray();

        private void EnableStrength() =>
            this.from.Enabled = this.to.Enabled = this.byPower.Enabled = this.connected && this.ownStrength.Checked;

        private void Save()
        {
            if (!this.connected || !this.IsGameRunning())
                return;
            var wanted = new ComputerTransfers { Activity = (int)this.activity.Value, WithinMeans = this.withinMeans.Checked };
            if (this.ownStrength.Checked)
            {
                wanted.OwnStrength = true;
                wanted.From = (int)this.from.Value;
                wanted.To = (int)this.to.Value;
                wanted.ByFinancialPower = this.byPower.Checked;
            }
            if (!wanted.IsValid)
            {
                this.status.Text = "„Von“ darf nicht über „bis“ liegen";
                return;
            }
            try
            {
                if (!this.Rules.Set(wanted, this.SafeDebts()))
                {
                    this.status.Text = "Die Werte ließen sich nicht setzen";
                    return;
                }
                this.saved = wanted;
                Logger.Debug("Transferregeln gespeichert");
                this.RefreshValues();
                this.status.Text = "Gespeichert";
            }
            catch (Exception ex)
            {
                Logger.Error("Transferregeln konnten nicht gespeichert werden", ex);
                this.status.Text = "Fehler beim Speichern";
            }
        }
    }
}
