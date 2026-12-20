using A3_Trainer.Controller;
using A3_Trainer.Model;
using AnstossTrainer.Shared;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace A3_Trainer.View
{
    /// <summary>The next season end: the clubs that rise from below, and the final tables of the other countries.</summary>
    internal sealed class LeagueView : TrainerView
    {
        private readonly A3Game game;

        private readonly ComboBox promotionCountry = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly CheckedListBox candidates = new CheckedListBox { CheckOnClick = true };
        private readonly ComboBox tableCountry = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly ListBox table = new ListBox();
        private readonly Button up = new Button { Text = "▲" };
        private readonly Button down = new Button { Text = "▼" };
        private const string PromotionText = "Angehakte Vereine steigen zum nächsten Saisonende zuerst auf, so viele, wie Plätze frei werden. " +
                                             "Die übrigen Plätze lost das Spiel wie gewohnt aus.";
        private const string NoPromotionText = "In diesem Land steigt zum nächsten Saisonende kein Verein von unten auf.";
        private readonly Label promotionNote = new Label { Text = PromotionText };
        private readonly CheckBox fixOrder = new CheckBox { Text = "Abschlusstabelle festlegen" };
        private readonly Label rounds = new Label();
        private readonly Button save = new Button { Text = "Speichern" };
        private readonly Button reload = new Button { Text = "Neu laden" };
        private readonly Label status = new Label();

        private List<SimpleTable> tables = new List<SimpleTable>();
        private List<string> countryNames = new List<string>();

        /// <summary>Creates the page, reading through <paramref name="game"/>.</summary>
        internal LeagueView(ProcessMemory memory, A3Game game) : base(memory)
        {
            this.game = game;
            this.Size = new Size(614, 389);
            this.Font = new Font("Microsoft Sans Serif", 8.25f);
            this.BuildLayout();
            A3Theme.Apply(this);
        }

        protected override string GameDisplayName => "Anstoss-3";

        /// <summary>Holds the wishes in the game; none disables the page.</summary>
        internal LeagueWishes Wishes { get; set; }

        private void BuildLayout()
        {
            var promotion = new GroupBox { Text = "Aufsteiger von unten", Bounds = new Rectangle(8, 6, 296, 342) };
            promotion.Controls.Add(new Label { Text = "Land", Bounds = new Rectangle(12, 23, 60, 18) });
            this.promotionCountry.SetBounds(76, 20, 208, 21);
            this.candidates.SetBounds(12, 50, 272, 214);
            this.promotionNote.SetBounds(12, 270, 272, 64);
            promotion.Controls.AddRange(new Control[] { this.promotionCountry, this.candidates, this.promotionNote });
            this.promotionCountry.SelectedIndexChanged += (s, e) => this.FillCandidates();

            var final = new GroupBox { Text = "Abschlusstabellen der übrigen Länder", Bounds = new Rectangle(310, 6, 296, 342) };
            final.Controls.Add(new Label { Text = "Land", Bounds = new Rectangle(12, 23, 60, 18) });
            this.tableCountry.SetBounds(76, 20, 208, 21);
            this.rounds.SetBounds(12, 48, 272, 18);
            this.table.SetBounds(12, 70, 228, 124);
            this.up.SetBounds(248, 70, 36, 25);
            this.down.SetBounds(248, 100, 36, 25);
            this.fixOrder.SetBounds(12, 202, 272, 20);
            final.Controls.Add(new Label
            {
                Text = "Mit Haken endet die Saison in der Reihenfolge der Liste: Der Erste wird Meister, die Plätze für den " +
                       "Europapokal folgen der Liste. Bis dahin vergibt das Spiel die Punkte wie gewohnt.",
                Bounds = new Rectangle(12, 228, 272, 78),
            });
            final.Controls.AddRange(new Control[] { this.tableCountry, this.rounds, this.table, this.up, this.down, this.fixOrder });
            this.tableCountry.SelectedIndexChanged += (s, e) => this.FillTable();
            this.up.Click += (s, e) => this.MoveEntry(-1);
            this.down.Click += (s, e) => this.MoveEntry(1);
            this.Controls.AddRange(new Control[] { promotion, final });

            this.save.SetBounds(8, 356, 110, 25);
            this.save.Click += (s, e) => this.Save();
            this.reload.SetBounds(124, 356, 110, 25);
            this.reload.Click += (s, e) => this.RefreshValues();
            this.status.SetBounds(240, 360, 366, 20);
            this.Controls.AddRange(new Control[] { this.save, this.reload, this.status });
        }

        /// <summary>Reads the countries, candidates, tables and wishes (or clears the view if no game is attached).</summary>
        internal void RefreshValues()
        {
            bool running = this.IsGameRunning(silent: true);
            this.save.Enabled = running && this.Wishes != null;
            this.promotionCountry.Items.Clear();
            this.tableCountry.Items.Clear();
            this.candidates.Items.Clear();
            this.table.Items.Clear();
            this.rounds.Text = "";
            this.fixOrder.Checked = false;
            if (!running)
            {
                this.status.Text = "Kein Spiel verbunden";
                return;
            }
            this.countryNames = this.game.ReadCountryNames();
            this.promotionCountry.Items.AddRange(this.game.PromotionCountries().Select(c => new ClubChoice(this.CountryName(c), new ClubKey(c, 0))).Cast<object>().ToArray());
            if (this.promotionCountry.Items.Count > 0)
                this.promotionCountry.SelectedIndex = 0;
            this.tables = this.game.SimpleTables();
            this.tableCountry.Items.AddRange(this.tables.Select(t => new ClubChoice(this.CountryName(t.Country), new ClubKey(t.Country, 0)))
                .OrderBy(c => c.Text, StringComparer.CurrentCulture).Cast<object>().ToArray());
            if (this.tableCountry.Items.Count > 0)
                this.tableCountry.SelectedIndex = 0;
            this.status.Text = "";
        }

        private string CountryName(int country) => country < this.countryNames.Count ? this.countryNames[country] : country.ToString();

        private void FillCandidates()
        {
            this.candidates.Items.Clear();
            if (!(this.promotionCountry.SelectedItem is ClubChoice country))
                return;
            HashSet<int> wished = this.Wishes?.PromotionWishes() ?? new HashSet<int>();
            foreach (PromotionCandidate candidate in this.game.PromotionCandidates(country.Club.Country)
                .OrderBy(c => c.Region).ThenBy(c => this.game.ClubName(c.Club), StringComparer.CurrentCulture))
            {
                string name = this.game.ClubName(candidate.Club) + (candidate.Region.Length > 0 ? $" ({candidate.Region})" : "");
                this.candidates.Items.Add(new Candidate(name, candidate), wished.Contains(candidate.ArrayNumber));
            }
            this.promotionNote.Text = this.candidates.Items.Count > 0 ? PromotionText : NoPromotionText;
        }

        private void FillTable()
        {
            this.table.Items.Clear();
            if (!(this.tableCountry.SelectedItem is ClubChoice country))
                return;
            SimpleTable shown = this.tables.First(t => t.Country == country.Club.Country);
            int[] order = this.Wishes?.FinalOrder(shown.Country);
            this.fixOrder.Checked = order != null;
            // Without a wish: the current order by points (ties by club number, as the game sorts).
            order = order ?? Enumerable.Range(0, LeagueCode.SimpleTableClubs).OrderByDescending(i => shown.Points[i]).ToArray();
            foreach (int number in order)
            {
                var club = new ClubKey(shown.Country, number);
                this.table.Items.Add(new ClubChoice($"{this.game.ClubName(club)} ({shown.Points[number]} Punkte)", club));
            }
            this.rounds.Text = $"Gespielte Runden: {shown.Rounds} von {LeagueCode.SimpleTableRoundsPerSeason}";
        }

        private void MoveEntry(int step)
        {
            int index = this.table.SelectedIndex;
            if (index < 0 || index + step < 0 || index + step >= this.table.Items.Count)
                return;
            object item = this.table.Items[index];
            this.table.Items.RemoveAt(index);
            this.table.Items.Insert(index + step, item);
            this.table.SelectedIndex = index + step;
            this.fixOrder.Checked = true;
        }

        private void Save()
        {
            if (this.Wishes == null || !this.IsGameRunning())
                return;
            try
            {
                bool saved = true;
                foreach (Candidate candidate in this.candidates.Items)
                    saved &= this.Wishes.SetPromotionWish(candidate.Value.ArrayNumber, this.candidates.CheckedItems.Contains(candidate));
                if (this.tableCountry.SelectedItem is ClubChoice country)
                {
                    int[] order = this.fixOrder.Checked ? this.table.Items.Cast<ClubChoice>().Select(c => c.Club.Number).ToArray() : null;
                    saved &= this.Wishes.SetFinalOrder(country.Club.Country, order);
                }
                this.status.Text = saved ? "Gespeichert, gilt zum nächsten Saisonende" : "Ließ sich im Spiel nicht einrichten";
            }
            catch (Exception ex)
            {
                Logger.Error("Saisonende-Wünsche konnten nicht gespeichert werden", ex);
                this.status.Text = "Fehler beim Speichern";
            }
        }

        // An entry of the candidate list.
        private sealed class Candidate
        {
            internal Candidate(string text, PromotionCandidate value)
            {
                this.Text = text;
                this.Value = value;
            }

            internal string Text { get; }
            internal PromotionCandidate Value { get; }

            public override string ToString() => this.Text;
        }
    }
}
