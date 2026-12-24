using A3_Trainer.Controller;
using A3_Trainer.Model;
using AnstossTrainer.Shared;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace A3_Trainer.View
{
    /// <summary>The league TV money: what each club of a league gets per season.</summary>
    internal sealed class TvMoneyView : TrainerView
    {
        private readonly A3Game game;

        private readonly ListView list = new ListView { View = System.Windows.Forms.View.Details, FullRowSelect = true, HideSelection = false, MultiSelect = false };
        private readonly Label league = new Label();
        private readonly NumericUpDown money = new NumericUpDown { Minimum = 0, ThousandsSeparator = true };
        private readonly CheckBox runningSeason = new CheckBox { Text = "Auch in der laufenden Saison" };
        private readonly Button save = new Button { Text = "Speichern" };
        private readonly Button reload = new Button { Text = "Neu laden" };
        private readonly Label status = new Label();

        private List<TvLeague> shown = new List<TvLeague>();
        private List<TvLeague> edited = new List<TvLeague>();
        // The leagues saved with a changed amount, set again when the game has been restarted.
        private readonly List<TvLeague> saved = new List<TvLeague>();
        private List<string> countryNames = new List<string>();
        private int unit;
        private TvLeague selected;
        private bool filling;

        /// <summary>Creates the page, reading through <paramref name="game"/>.</summary>
        internal TvMoneyView(ProcessMemory memory, A3Game game) : base(memory)
        {
            this.game = game;
            this.Size = new Size(614, 389);
            this.Font = new Font("Microsoft Sans Serif", 8.25f);
            this.BuildLayout();
            A3Theme.Apply(this);
        }

        protected override string GameDisplayName => "Anstoss-3";

        private void BuildLayout()
        {
            this.list.Columns.Add("Land", 76);
            this.list.Columns.Add("Liga", 140);
            this.list.Columns.Add("DM", 70, HorizontalAlignment.Right);
            this.list.SetBounds(8, 8, 296, 340);
            this.list.SelectedIndexChanged += (s, e) => this.ShowSelected();
            this.Controls.Add(this.list);

            var box = new GroupBox { Text = "Fernsehgeld", Bounds = new Rectangle(310, 6, 296, 342) };
            this.league.SetBounds(12, 22, 272, 18);
            box.Controls.Add(this.league);
            box.Controls.Add(new Label { Text = "Pro Verein und Saison (DM)", Bounds = new Rectangle(12, 53, 150, 18) });
            this.money.SetBounds(170, 50, 110, 21);
            this.money.ValueChanged += (s, e) => this.Edit();
            box.Controls.Add(this.money);
            this.runningSeason.SetBounds(12, 82, 272, 20);
            box.Controls.Add(this.runningSeason);
            box.Controls.Add(new Label
            {
                Text = "Jeder Verein einer Liga erhält den Betrag zum Saisonstart als Fernseheinnahmen. Ein neuer Betrag gilt " +
                       "ab der nächsten Saison; mit Haken erhalten ihn die Vereine schon in der laufenden Saison, ihr Kontostand " +
                       "ändert sich um die Differenz.\n\nDie Beträge gelten, solange das Spiel läuft; nach einem Neustart des Spiels " +
                       "setzt der Trainer sie wieder, sobald er verbunden ist.",
                Bounds = new Rectangle(12, 112, 272, 150),
            });
            this.Controls.Add(box);

            this.save.SetBounds(8, 356, 110, 25);
            this.save.Click += (s, e) => this.Save();
            this.reload.SetBounds(124, 356, 110, 25);
            this.reload.Click += (s, e) => this.RefreshValues();
            this.status.SetBounds(240, 360, 366, 20);
            this.Controls.AddRange(new Control[] { this.save, this.reload, this.status });
        }

        /// <summary>Reads the TV money from the game (or clears the page if none is attached).</summary>
        internal void RefreshValues()
        {
            bool running = this.IsGameRunning(silent: true);
            this.unit = running ? this.game.TvMoneyUnit() : 0;
            this.shown = running && this.unit > 0 ? this.game.ReadTvMoney() : new List<TvLeague>();
            this.countryNames = this.shown.Count > 0 ? this.game.ReadCountryNames() : new List<string>();
            this.save.Enabled = this.shown.Count > 0;
            this.status.Text = this.shown.Count > 0 ? "" : "Kein Spiel verbunden";
            this.money.Increment = Math.Max(this.unit, 1);
            this.money.Maximum = this.unit > 0 ? int.MaxValue / this.unit * this.unit : 0;
            this.Show(this.selected?.Slot);
        }

        /// <summary>After the game has been restarted: sets the saved amounts again.</summary>
        internal void Reapply()
        {
            if (this.saved.Count == 0)
                return;
            try
            {
                this.game.WriteTvMoney(this.saved);
            }
            catch (Exception ex)
            {
                Logger.Error("Fernsehgeld konnte nicht wieder gesetzt werden", ex);
            }
        }

        private void Show(int? keep)
        {
            this.edited = this.shown.ConvertAll(entry => entry.Clone());
            this.list.BeginUpdate();
            this.list.Items.Clear();
            foreach (TvLeague entry in this.edited)
                this.list.Items.Add(new ListViewItem(new[] { this.CountryName(entry.Country), entry.Name, this.Format(entry) }) { Tag = entry });
            this.list.EndUpdate();
            int index = keep.HasValue ? this.edited.FindIndex(entry => entry.Slot == keep.Value) : -1;
            if (index < 0 && this.edited.Count > 0)
                index = 0;
            if (index >= 0)
                this.list.Items[index].Selected = true;
            this.ShowSelected();
        }

        private void ShowSelected()
        {
            ListViewItem item = this.SelectedItem();
            this.selected = item != null ? (TvLeague)item.Tag : null;
            this.filling = true;
            this.money.Enabled = this.selected != null;
            if (this.selected == null)
            {
                this.league.Text = "";
                this.money.Value = 0;
            }
            else
            {
                this.league.Text = this.CountryName(this.selected.Country) + ": " + this.selected.Name;
                this.money.Value = Math.Min(Math.Max((decimal)this.selected.Factor * this.unit, 0), this.money.Maximum);
            }
            this.filling = false;
        }

        private void Edit()
        {
            if (this.filling || this.selected == null)
                return;
            this.selected.Factor = (int)(this.money.Value / this.unit);
            this.SelectedItem().SubItems[2].Text = this.Format(this.selected);
        }

        private ListViewItem SelectedItem()
        {
            foreach (ListViewItem item in this.list.Items)
                if (item.Selected)
                    return item;
            return null;
        }

        private void Save()
        {
            if (this.shown.Count == 0 || !this.IsGameRunning())
                return;
            try
            {
                this.game.SaveTvMoney(this.shown, this.edited, this.runningSeason.Checked);
                Logger.Debug("Fernsehgeld gespeichert");
                for (int i = 0; i < this.edited.Count && i < this.shown.Count; i++)
                {
                    if (this.edited[i].Factor == this.shown[i].Factor)
                        continue;
                    int slot = this.edited[i].Slot;
                    this.saved.RemoveAll(entry => entry.Slot == slot);
                    this.saved.Add(this.edited[i].Clone());
                }
                this.RefreshValues();
                this.status.Text = "Gespeichert";
            }
            catch (Exception ex)
            {
                Logger.Error("Fernsehgeld konnte nicht gespeichert werden", ex);
                this.status.Text = "Fehler beim Speichern";
            }
        }

        private string CountryName(int number) =>
            number >= 0 && number < this.countryNames.Count && this.countryNames[number].Length > 0 ? this.countryNames[number] : "Land " + number;

        private string Format(TvLeague entry) => ((long)entry.Factor * this.unit).ToString("N0", CultureInfo.GetCultureInfo("de-DE"));
    }
}
