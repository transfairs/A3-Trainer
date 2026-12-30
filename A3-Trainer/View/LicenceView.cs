using A3_Trainer.Controller;
using A3_Trainer.Model;
using AnstossTrainer.Shared;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace A3_Trainer.View
{
    /// <summary>How the German clubs stand for their licences, and the debt limits that decide them.</summary>
    internal sealed class LicenceView : TrainerView
    {
        private const decimal Million = 1000000;
        private static readonly string[] LevelNames = { "1. Bundesliga", "2. Bundesliga", "Regionalligen" };

        private readonly A3Game game;

        private readonly ListView list = new ListView { View = System.Windows.Forms.View.Details, FullRowSelect = true, HideSelection = false, MultiSelect = false };
        private readonly CheckBox atRisk = new CheckBox { Text = "Nur gefährdete Vereine zeigen" };
        private readonly RadioButton gameLimits = new RadioButton { Text = "Wie im Spiel" };
        private readonly RadioButton ownLimits = new RadioButton { Text = "Eigene Grenzen" };
        private readonly NumericUpDown[] safe = Row();
        private readonly NumericUpDown[] none = Row();
        private readonly Button save = new Button { Text = "Speichern" };
        private readonly Button reload = new Button { Text = "Neu laden" };
        private readonly Label status = new Label();

        private List<LicenceOutlook> outlook = new List<LicenceOutlook>();
        private bool connected;
        // The limits saved, set again when the game has been restarted; null = the game's own.
        private LicenceLimit[] saved;

        /// <summary>Creates the page, reading through <paramref name="game"/>.</summary>
        internal LicenceView(ProcessMemory memory, A3Game game) : base(memory)
        {
            this.game = game;
            this.Size = new Size(614, 389);
            this.Font = new Font("Microsoft Sans Serif", 8.25f);
            this.BuildLayout();
            A3Theme.Apply(this);
        }

        /// <summary>Changes the limits in the game; set by the main window.</summary>
        internal LicenceRules Rules { get; set; }

        /// <summary>Raised after other limits have been set.</summary>
        internal event Action LimitsChanged;

        protected override string GameDisplayName => "Anstoss-3";

        private static NumericUpDown[] Row() => LevelNames.Select(name => new NumericUpDown
        {
            Maximum = LicenceLimit.Max / Million,
            DecimalPlaces = 1,
            TextAlign = HorizontalAlignment.Right,
        }).ToArray();

        private void BuildLayout()
        {
            this.list.Columns.Add("Verein", 160);
            this.list.Columns.Add("Liga", 140);
            this.list.Columns.Add("Vermögen (DM)", 100, HorizontalAlignment.Right);
            this.list.Columns.Add("Chance", 60, HorizontalAlignment.Right);
            this.list.Columns.Add("Spielraum (DM)", 100, HorizontalAlignment.Right);
            this.list.SetBounds(8, 8, 598, 164);
            this.Controls.Add(this.list);
            this.atRisk.SetBounds(8, 176, 300, 20);
            this.atRisk.CheckedChanged += (s, e) => this.ShowOutlook();
            this.Controls.Add(this.atRisk);

            var box = new GroupBox { Text = "Schuldengrenzen für die Lizenz", Bounds = new Rectangle(8, 198, 598, 150) };
            this.gameLimits.SetBounds(12, 20, 110, 20);
            this.ownLimits.SetBounds(124, 20, 130, 20);
            this.ownLimits.CheckedChanged += (s, e) => this.EnableLimits();
            box.Controls.Add(this.gameLimits);
            box.Controls.Add(this.ownLimits);
            box.Controls.Add(new Label { Text = "Sicher bis (Mio.)", Bounds = new Rectangle(98, 46, 92, 18), TextAlign = ContentAlignment.MiddleRight });
            box.Controls.Add(new Label { Text = "Keine ab (Mio.)", Bounds = new Rectangle(194, 46, 92, 18), TextAlign = ContentAlignment.MiddleRight });
            for (int i = 0; i < LevelNames.Length; i++)
            {
                box.Controls.Add(new Label { Text = LevelNames[i], Bounds = new Rectangle(12, 69 + i * 25, 90, 18) });
                this.safe[i].SetBounds(110, 66 + i * 25, 80, 21);
                this.none[i].SetBounds(206, 66 + i * 25, 80, 21);
                box.Controls.Add(this.safe[i]);
                box.Controls.Add(this.none[i]);
            }
            box.Controls.Add(new Label
            {
                Text = "Es zählt das Vermögen, also Kontostand ohne Kredite plus Anlagen. Der Spielraum zeigt, wie viel der " +
                       "Verein noch verlieren kann, bis die Lizenz in Gefahr gerät.\n\nBei eigenen Grenzen sinkt die Chance " +
                       "zwischen beiden Werten gleichmäßig. Das Spiel verweigert pro Saison höchstens vier Vereinen die Lizenz.",
                Bounds = new Rectangle(300, 16, 290, 128),
            });
            this.Controls.Add(box);

            this.save.SetBounds(8, 356, 110, 25);
            this.save.Click += (s, e) => this.Save();
            this.reload.SetBounds(124, 356, 110, 25);
            this.reload.Click += (s, e) => this.RefreshValues();
            this.status.SetBounds(240, 360, 366, 20);
            this.Controls.AddRange(new Control[] { this.save, this.reload, this.status });
        }

        /// <summary>Reads the clubs and the limits from the game (or clears the page if none is attached).</summary>
        internal void RefreshValues()
        {
            this.connected = this.IsGameRunning(silent: true) && this.Rules != null;
            LicenceLimit[] own = this.connected ? this.Rules.Current() : null;
            this.outlook = this.connected ? this.game.ReadLicenceOutlook(own) : new List<LicenceOutlook>();
            LicenceLimit[] limits = own ?? this.game.GameLicenceLimits();
            for (int i = 0; i < limits.Length; i++)
            {
                this.safe[i].Value = Math.Min(Math.Max(limits[i].Safe / Million, 0), this.safe[i].Maximum);
                this.none[i].Value = Math.Min(Math.Max(limits[i].None / Million, 0), this.none[i].Maximum);
            }
            this.ownLimits.Checked = own != null;
            this.gameLimits.Checked = own == null;
            this.gameLimits.Enabled = this.ownLimits.Enabled = this.save.Enabled = this.connected;
            this.EnableLimits();
            this.ShowOutlook();
            this.status.Text = this.connected ? "" : "Kein Spiel verbunden";
        }

        /// <summary>After the game has been restarted: sets the saved limits again.</summary>
        internal void Reapply()
        {
            if (this.saved == null || this.Rules == null)
                return;
            try
            {
                if (!this.Rules.Set(this.saved))
                    Logger.Warn("Lizenzgrenzen konnten nicht wieder gesetzt werden");
            }
            catch (Exception ex)
            {
                Logger.Error("Lizenzgrenzen konnten nicht wieder gesetzt werden", ex);
            }
        }

        private void EnableLimits()
        {
            foreach (NumericUpDown box in this.safe.Concat(this.none))
                box.Enabled = this.connected && this.ownLimits.Checked;
        }

        private void ShowOutlook()
        {
            string[] leagues = TvLeague.All().Where(l => l.Country == LicenceCode.Country).Select(l => l.Name).ToArray();
            CultureInfo german = CultureInfo.GetCultureInfo("de-DE");
            this.list.BeginUpdate();
            this.list.Items.Clear();
            foreach (LicenceOutlook club in this.outlook)
                if (!this.atRisk.Checked || club.Chance < 100)
                    this.list.Items.Add(new ListViewItem(new[]
                    {
                        club.Name, leagues[club.Level], club.Wealth.ToString("N0", german), club.Chance + " %", club.Margin.ToString("N0", german),
                    }));
            this.list.EndUpdate();
        }

        private void Save()
        {
            if (!this.connected || !this.IsGameRunning())
                return;
            LicenceLimit[] wanted = !this.ownLimits.Checked ? null : Enumerable.Range(0, LevelNames.Length).Select(i => new LicenceLimit
            {
                Safe = (int)(this.safe[i].Value * Million),
                None = (int)(this.none[i].Value * Million),
            }).ToArray();
            if (wanted != null && !LicenceRules.AreValid(wanted))
            {
                this.status.Text = "„Keine ab“ darf nicht unter „Sicher bis“ liegen";
                return;
            }
            try
            {
                if (!this.Rules.Set(wanted))
                {
                    this.status.Text = "Die Grenzen ließen sich nicht setzen";
                    return;
                }
                this.saved = wanted;
                this.LimitsChanged?.Invoke();
                Logger.Debug("Lizenzgrenzen gespeichert");
                this.RefreshValues();
                this.status.Text = "Gespeichert";
            }
            catch (Exception ex)
            {
                Logger.Error("Lizenzgrenzen konnten nicht gespeichert werden", ex);
                this.status.Text = "Fehler beim Speichern";
            }
        }
    }
}
