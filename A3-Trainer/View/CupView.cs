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
    /// <summary>The cups of the running season: the clubs in the finals, and the cup winners of the other countries.</summary>
    internal sealed class CupView : TrainerView
    {
        private const string OpenText = "Mit Haken stehen die beiden Vereine im Finale, sobald das Halbfinale gespielt ist, auch wenn sie " +
                                        "ausgeschieden sind oder nie dabei waren. Das Finale selbst wird normal gespielt.\n\n" +
                                        "Die Wahl gilt für die laufende Saison.";
        private const string SameClubText = "Zwei verschiedene Vereine wählen";

        private readonly A3Game game;

        private readonly ComboBox competition = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly CheckBox fix = new CheckBox { Text = "Finalisten festlegen" };
        private readonly Finalist first = new Finalist(), second = new Finalist();
        private readonly Label finalNote = new Label();
        private readonly ComboBox winnerCountry = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly ComboBox winner = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly Button save = new Button { Text = "Speichern" };
        private readonly Button reload = new Button { Text = "Neu laden" };
        private readonly Label status = new Label();

        private List<string> countryNames = new List<string>();

        /// <summary>Creates the page, reading through <paramref name="game"/>.</summary>
        internal CupView(ProcessMemory memory, A3Game game) : base(memory)
        {
            this.game = game;
            this.Size = new Size(614, 389);
            this.Font = new Font("Microsoft Sans Serif", 8.25f);
            this.BuildLayout();
            A3Theme.Apply(this);
        }

        protected override string GameDisplayName => "Anstoss-3";

        /// <summary>Holds the wishes in the game; none disables the page.</summary>
        internal CupWishes Wishes { get; set; }

        private void BuildLayout()
        {
            var finals = new GroupBox { Text = "Endspiele", Bounds = new Rectangle(8, 6, 296, 342) };
            finals.Controls.Add(new Label { Text = "Pokal", Bounds = new Rectangle(12, 23, 60, 18) });
            this.competition.SetBounds(76, 20, 208, 21);
            this.competition.SelectedIndexChanged += (s, e) => this.ShowFinal();
            this.fix.SetBounds(12, 50, 272, 20);
            this.fix.CheckedChanged += (s, e) => this.EnableFinalists();
            finals.Controls.AddRange(new Control[] { this.competition, this.fix });
            int y = 78;
            foreach (Finalist finalist in new[] { this.first, this.second })
            {
                finals.Controls.Add(new Label { Text = finalist == this.first ? "Verein 1" : "Verein 2", Bounds = new Rectangle(12, y + 3, 60, 18) });
                finalist.Country.SetBounds(76, y, 208, 21);
                finalist.Club.SetBounds(76, y + 25, 208, 21);
                finals.Controls.AddRange(new Control[] { finalist.Country, finalist.Club });
                Finalist changed = finalist;
                finalist.Country.SelectedIndexChanged += (s, e) => this.FillClubs(changed);
                y += 56;
            }
            this.finalNote.SetBounds(12, y + 4, 272, 138);
            finals.Controls.Add(this.finalNote);

            var winners = new GroupBox { Text = "Pokalsieger der übrigen Länder", Bounds = new Rectangle(310, 6, 296, 342) };
            winners.Controls.Add(new Label { Text = "Land", Bounds = new Rectangle(12, 23, 60, 18) });
            this.winnerCountry.SetBounds(76, 20, 208, 21);
            this.winnerCountry.SelectedIndexChanged += (s, e) => this.FillWinners();
            winners.Controls.Add(new Label { Text = "Sieger", Bounds = new Rectangle(12, 53, 60, 18) });
            this.winner.SetBounds(76, 50, 208, 21);
            winners.Controls.AddRange(new Control[] { this.winnerCountry, this.winner });
            winners.Controls.Add(new Label
            {
                Text = "In diesen Ländern lost das Spiel den Pokalsieger zum Saisonende aus. Ein hier gewählter Verein gewinnt den " +
                       "Pokal der laufenden Saison und erhält den Europapokalplatz des Pokalsiegers.",
                Bounds = new Rectangle(12, 84, 272, 90),
            });
            this.Controls.AddRange(new Control[] { finals, winners });

            this.save.SetBounds(8, 356, 110, 25);
            this.save.Click += (s, e) => this.Save();
            this.reload.SetBounds(124, 356, 110, 25);
            this.reload.Click += (s, e) => this.RefreshValues();
            this.status.SetBounds(240, 360, 366, 20);
            this.Controls.AddRange(new Control[] { this.save, this.reload, this.status });
        }

        /// <summary>Reads the cups, clubs and wishes (or clears the view if no game is attached).</summary>
        internal void RefreshValues()
        {
            bool running = this.IsGameRunning(silent: true);
            this.save.Enabled = running && this.Wishes != null;
            int competition = this.competition.SelectedIndex, country = this.winnerCountry.SelectedIndex;
            foreach (ComboBox box in new[] { this.competition, this.winnerCountry, this.winner, this.first.Country, this.first.Club, this.second.Country, this.second.Club })
                box.Items.Clear();
            this.fix.Checked = this.fix.Enabled = false;
            this.finalNote.Text = "";
            this.EnableFinalists();
            if (!running)
            {
                this.status.Text = "Kein Spiel verbunden";
                return;
            }
            this.countryNames = this.game.ReadCountryNames();
            this.competition.Items.AddRange(this.game.CupFinals().Select(f => new Choice(this.CupName(f), f)).Cast<object>().ToArray());
            Select(this.competition, competition);
            this.winnerCountry.Items.AddRange(this.Countries(this.game.SimpleTables().Select(t => t.Country)));
            Select(this.winnerCountry, country);
            this.status.Text = "";
        }

        private static void Select(ComboBox box, int index)
        {
            if (box.Items.Count > 0)
                box.SelectedIndex = index >= 0 && index < box.Items.Count ? index : 0;
        }

        private string CupName(CupFinal final) =>
            final.Kind == CupKind.ChampionsLeague ? "EU-Meisterpokal" : final.Kind == CupKind.Uefa ? "EU-Vereinspokal" : "Pokal " + this.CountryName(final.Country);

        private string CountryName(int country) => country < this.countryNames.Count ? this.countryNames[country] : country.ToString();

        private object[] Countries(IEnumerable<int> countries) =>
            countries.Select(c => new ClubChoice(this.CountryName(c), new ClubKey(c, 0))).OrderBy(c => c.Text, StringComparer.CurrentCulture).Cast<object>().ToArray();

        private object[] Clubs(IEnumerable<ClubKey> clubs) =>
            clubs.Select(c => new ClubChoice(this.game.ClubName(c), c)).OrderBy(c => c.Text, StringComparer.CurrentCulture).Cast<object>().ToArray();

        private CupFinal Final => (this.competition.SelectedItem as Choice)?.Final;

        private void ShowFinal()
        {
            CupFinal final = this.Final;
            if (final == null)
                return;
            ClubKey[] wish = this.Wishes?.FinalWish(final);
            ClubKey[] teams = final.Teams ?? wish;
            object[] countries = this.Countries(final.Kind == CupKind.Domestic ? new List<int> { final.Country } : this.game.EuropeanCountries());
            for (int i = 0; i < 2; i++)
            {
                Finalist finalist = i == 0 ? this.first : this.second;
                finalist.Country.Items.Clear();
                finalist.Country.Items.AddRange(countries);
                if (countries.Length == 0)
                    continue;
                finalist.Country.SelectedIndex = teams == null ? 0
                    : Math.Max(Array.FindIndex(countries, c => ((ClubChoice)c).Club.Country == teams[i].Country), 0);
                if (teams != null)
                    finalist.Club.SelectedItem = finalist.Club.Items.Cast<ClubChoice>().FirstOrDefault(c => c.Club.Equals(teams[i]));
                else if (finalist.Club.Items.Count > i)
                    finalist.Club.SelectedIndex = i;
            }
            this.fix.Enabled = final.Teams == null;
            this.fix.Checked = final.Teams == null && wish != null;
            this.finalNote.Text = final.Teams == null ? OpenText
                : $"Die Finalisten dieser Saison stehen fest:\n{this.game.ClubName(teams[0])}\n{this.game.ClubName(teams[1])}";
            this.EnableFinalists();
        }

        private void FillClubs(Finalist finalist)
        {
            finalist.Club.Items.Clear();
            if (!(finalist.Country.SelectedItem is ClubChoice country) || this.Final == null)
                return;
            finalist.Club.Items.AddRange(this.Clubs(this.game.CupClubs(country.Club.Country, european: this.Final.Kind != CupKind.Domestic)));
            Select(finalist.Club, 0);
        }

        private void EnableFinalists()
        {
            foreach (Finalist finalist in new[] { this.first, this.second })
            {
                finalist.Club.Enabled = this.fix.Checked;
                finalist.Country.Enabled = this.fix.Checked && finalist.Country.Items.Count > 1;
            }
        }

        private void FillWinners()
        {
            this.winner.Items.Clear();
            if (!(this.winnerCountry.SelectedItem is ClubChoice country))
                return;
            this.winner.Items.Add("vom Spiel ausgelost");
            this.winner.Items.AddRange(this.Clubs(this.game.CupClubs(country.Club.Country, european: true)));
            int? wished = this.Wishes?.CupWinner(country.Club.Country);
            int index = wished.HasValue ? this.winner.Items.Cast<object>().ToList().FindIndex(c => c is ClubChoice club && club.Club.Number == wished) : 0;
            this.winner.SelectedIndex = Math.Max(index, 0);
        }

        private void Save()
        {
            if (this.Wishes == null || !this.IsGameRunning())
                return;
            try
            {
                bool saved = true;
                CupFinal final = this.Final;
                if (final != null && final.Teams == null)
                {
                    string problem = this.fix.Checked ? this.Problem(final) : null;
                    if (problem != null)
                    {
                        this.status.Text = problem;
                        return;
                    }
                    saved = this.fix.Checked
                        ? this.Wishes.SetFinalWish(final, this.game.CupTeam(this.first.Key.Value), this.game.CupTeam(this.second.Key.Value))
                        : this.Wishes.SetFinalWish(final, null, null);
                }
                if (this.winnerCountry.SelectedItem is ClubChoice country)
                    saved &= this.Wishes.SetCupWinner(country.Club.Country, (this.winner.SelectedItem as ClubChoice)?.Club.Number);
                this.status.Text = saved ? "Gespeichert, gilt für die laufende Saison" : "Ließ sich im Spiel nicht einrichten";
            }
            catch (Exception ex)
            {
                Logger.Error("Pokale konnten nicht gespeichert werden", ex);
                this.status.Text = "Fehler beim Speichern";
            }
        }

        // What keeps the chosen clubs out of the final, or null. A club can only play one of the two European finals.
        private string Problem(CupFinal final)
        {
            ClubKey? one = this.first.Key, two = this.second.Key;
            if (!one.HasValue || !two.HasValue || one.Value.Equals(two.Value))
                return SameClubText;
            if (final.Kind == CupKind.Domestic)
                return null;
            CupFinal other = this.competition.Items.Cast<Choice>().Select(c => c.Final).First(f => f.Kind != CupKind.Domestic && f.Kind != final.Kind);
            ClubKey[] taken = this.Wishes.FinalWish(other) ?? new ClubKey[0];
            return taken.Contains(one.Value) || taken.Contains(two.Value) ? "Ein Verein steht schon im Finale: " + this.CupName(other) : null;
        }

        // The two boxes that name a finalist.
        private sealed class Finalist
        {
            /// <summary>The country the club is chosen from.</summary>
            internal ComboBox Country { get; } = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };

            /// <summary>The clubs of the chosen country.</summary>
            internal ComboBox Club { get; } = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };

            /// <summary>The chosen club, or null.</summary>
            internal ClubKey? Key => (this.Club.SelectedItem as ClubChoice)?.Club;
        }

        // An entry of the cup list.
        private sealed class Choice
        {
            private readonly string text;

            internal Choice(string text, CupFinal final)
            {
                this.text = text;
                this.Final = final;
            }

            /// <summary>The final the entry stands for.</summary>
            internal CupFinal Final { get; }

            public override string ToString() => this.text;
        }
    }
}
