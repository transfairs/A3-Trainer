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
    /// <summary>The five-year ranking of the European cups: points per country and season.</summary>
    internal sealed class RankingView : TrainerView
    {
        private readonly A3Game game;

        private readonly ListView list = new ListView { View = System.Windows.Forms.View.Details, FullRowSelect = true, HideSelection = false, MultiSelect = false };
        private readonly Label country = new Label();
        private readonly Label[] seasonLabels = new Label[CountryRanking.Seasons];
        private readonly NumericUpDown[] seasons = new NumericUpDown[CountryRanking.Seasons];
        private readonly NumericUpDown current = Points();
        private readonly Label total = new Label();
        private readonly Button save = new Button { Text = "Speichern" };
        private readonly Button reload = new Button { Text = "Neu laden" };
        private readonly Label status = new Label();

        private List<CountryRanking> shown = new List<CountryRanking>();
        private List<CountryRanking> edited = new List<CountryRanking>();
        private List<string> countryNames = new List<string>();
        private CountryRanking selected;
        private bool filling;

        /// <summary>Creates the page, reading through <paramref name="game"/>.</summary>
        internal RankingView(ProcessMemory memory, A3Game game) : base(memory)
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
            this.list.Columns.Add("Rang", 44);
            this.list.Columns.Add("Land", 150);
            this.list.Columns.Add("Punkte", 70, HorizontalAlignment.Right);
            this.list.SetBounds(8, 8, 296, 340);
            this.list.SelectedIndexChanged += (s, e) => this.ShowSelected();
            this.Controls.Add(this.list);

            var points = new GroupBox { Text = "Punkte", Bounds = new Rectangle(310, 6, 296, 342) };
            this.country.SetBounds(12, 22, 272, 18);
            points.Controls.Add(this.country);
            int y = 50;
            for (int i = 0; i < CountryRanking.Seasons; i++)
            {
                int season = i;
                this.seasonLabels[i] = new Label { Bounds = new Rectangle(12, y + 3, 150, 18) };
                this.seasons[i] = Points();
                this.seasons[i].SetBounds(170, y, 100, 21);
                this.seasons[i].ValueChanged += (s, e) => this.Edit(entry => entry.SetSeason(season, (float)this.seasons[season].Value));
                points.Controls.Add(this.seasonLabels[i]);
                points.Controls.Add(this.seasons[i]);
                y += 30;
            }
            points.Controls.Add(new Label { Text = "Laufende Saison", Bounds = new Rectangle(12, y + 3, 150, 18) });
            this.current.SetBounds(170, y, 100, 21);
            this.current.ValueChanged += (s, e) => this.Edit(entry => entry.Current = (float)this.current.Value);
            points.Controls.Add(this.current);
            y += 36;
            this.total.SetBounds(12, y, 272, 18);
            points.Controls.Add(this.total);
            points.Controls.Add(new Label
            {
                Text = "Die Wertung zählt die abgeschlossenen Spielzeiten; zum Saisonende rückt die laufende Saison nach. " +
                       "Beim Speichern ordnet der Trainer die Länder nach ihrer Wertung neu.",
                Bounds = new Rectangle(12, y + 26, 272, 80),
            });
            this.Controls.Add(points);

            this.save.SetBounds(8, 356, 110, 25);
            this.save.Click += (s, e) => this.Save();
            this.reload.SetBounds(124, 356, 110, 25);
            this.reload.Click += (s, e) => this.RefreshValues();
            this.status.SetBounds(240, 360, 366, 20);
            this.Controls.AddRange(new Control[] { this.save, this.reload, this.status });
        }

        /// <summary>Reads the ranking from the game (or clears the page if none is attached).</summary>
        internal void RefreshValues()
        {
            this.shown = this.IsGameRunning(silent: true) ? this.game.ReadCountryRanking() : new List<CountryRanking>();
            this.shown.RemoveAll(entry => entry.Country == 0);
            this.countryNames = this.shown.Count > 0 ? this.game.ReadCountryNames() : new List<string>();
            this.save.Enabled = this.shown.Count > 0;
            this.status.Text = this.shown.Count > 0 ? "" : "Kein Spiel verbunden";
            this.SetSeasonNames();
            this.Show(this.shown, this.selected?.Country);
        }

        // The finished seasons by their years, the last one ending in the year the running season starts.
        private void SetSeasonNames()
        {
            GameDate? today = this.shown.Count > 0 ? this.game.Today() : null;
            for (int i = 0; i < CountryRanking.Seasons; i++)
            {
                if (!today.HasValue)
                {
                    this.seasonLabels[i].Text = $"Saison {i + 1}";
                    continue;
                }
                int start = (today.Value.Month >= 7 ? today.Value.Year : today.Value.Year - 1) - CountryRanking.Seasons + i;
                this.seasonLabels[i].Text = $"Saison {start}/{(start + 1) % 100:00}";
            }
        }

        private void Show(List<CountryRanking> ranking, int? keep)
        {
            this.edited = ranking.ConvertAll(entry => entry.Clone());
            this.list.BeginUpdate();
            this.list.Items.Clear();
            for (int i = 0; i < this.edited.Count; i++)
            {
                CountryRanking entry = this.edited[i];
                var item = new ListViewItem(new[] { (i + 1) + ".", this.CountryName(entry.Country), Format(entry.Total) }) { Tag = entry };
                this.list.Items.Add(item);
            }
            this.list.EndUpdate();
            int index = keep.HasValue ? this.edited.FindIndex(entry => entry.Country == keep.Value) : -1;
            if (index < 0 && this.edited.Count > 0)
                index = 0;
            if (index >= 0)
                this.list.Items[index].Selected = true;
            this.ShowSelected();
        }

        private void ShowSelected()
        {
            ListViewItem item = this.SelectedItem();
            this.selected = item != null ? (CountryRanking)item.Tag : null;
            this.filling = true;
            foreach (NumericUpDown input in this.seasons)
                input.Enabled = this.selected != null;
            this.current.Enabled = this.selected != null;
            if (this.selected == null)
            {
                this.country.Text = this.total.Text = "";
                foreach (NumericUpDown input in this.seasons)
                    input.Value = 0;
                this.current.Value = 0;
            }
            else
            {
                this.country.Text = this.CountryName(this.selected.Country);
                for (int i = 0; i < CountryRanking.Seasons; i++)
                    this.seasons[i].Value = InRange(this.seasons[i], this.selected.Season(i));
                this.current.Value = InRange(this.current, this.selected.Current);
                this.ShowTotal();
            }
            this.filling = false;
        }

        // Applies an input to the selected country; its total follows as the game will work it out.
        private void Edit(Action<CountryRanking> change)
        {
            if (this.filling || this.selected == null)
                return;
            change(this.selected);
            CountryRanking was = this.shown.Find(entry => entry.Country == this.selected.Country);
            if (was != null)
                this.selected.UpdateTotal(was);
            this.SelectedItem().SubItems[2].Text = Format(this.selected.Total);
            this.ShowTotal();
        }

        private ListViewItem SelectedItem()
        {
            foreach (ListViewItem item in this.list.Items)
                if (item.Selected)
                    return item;
            return null;
        }

        private void ShowTotal() => this.total.Text = "Wertung: " + Format(this.selected.Total);

        private void Save()
        {
            if (this.shown.Count == 0 || !this.IsGameRunning())
                return;
            try
            {
                List<CountryRanking> table = this.game.SaveCountryRanking(this.shown, this.edited);
                Logger.Debug("5-Jahres-Wertung gespeichert");
                table.RemoveAll(entry => entry.Country == 0);
                this.shown = table;
                this.Show(table, this.selected?.Country);
                this.status.Text = "Gespeichert";
            }
            catch (Exception ex)
            {
                Logger.Error("5-Jahres-Wertung konnte nicht gespeichert werden", ex);
                this.status.Text = "Fehler beim Speichern";
            }
        }

        private string CountryName(int number) =>
            number >= 0 && number < this.countryNames.Count && this.countryNames[number].Length > 0 ? this.countryNames[number] : "Land " + number;

        private static string Format(float points) => points.ToString("0.###", CultureInfo.GetCultureInfo("de-DE"));

        private static decimal InRange(NumericUpDown input, float value) =>
            Math.Min(Math.Max((decimal)Math.Round(value, 3), input.Minimum), input.Maximum);

        private static NumericUpDown Points() => new NumericUpDown { Minimum = 0, Maximum = 999, DecimalPlaces = 3, Increment = 1 };
    }
}
