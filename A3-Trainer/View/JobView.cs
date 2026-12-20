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
    /// <summary>A human manager's move to another club, made by the game at the next daily processing.</summary>
    internal sealed class JobView : TrainerView
    {
        private readonly A3Game game;

        private readonly Label currentClub = new Label();
        private readonly ComboBox country = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly ComboBox club = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly Button request = new Button { Text = "Wechsel anfordern" };
        private readonly Button reload = new Button { Text = "Neu laden" };
        private readonly Label status = new Label();

        private List<ClubKey> targets = new List<ClubKey>();
        private ClubKey? own;

        /// <summary>Creates the page, reading through <paramref name="game"/>.</summary>
        internal JobView(ProcessMemory memory, A3Game game) : base(memory)
        {
            this.game = game;
            this.Size = new Size(614, 389);
            this.Font = new Font("Microsoft Sans Serif", 8.25f);
            this.BuildLayout();
            A3Theme.Apply(this);
        }

        protected override string GameDisplayName => "Anstoss-3";

        /// <summary>The human manager (1-4) the page is for.</summary>
        internal int Manager { get; set; } = 1;

        /// <summary>Makes the moves in the game; none disables the page.</summary>
        internal ManagerMove Moves { get; set; }

        private void BuildLayout()
        {
            var group = new GroupBox { Text = "Vereinswechsel", Bounds = new Rectangle(8, 6, 598, 112) };
            int y = 20;
            void Row(string caption, Control input)
            {
                group.Controls.Add(new Label { Text = caption, Bounds = new Rectangle(12, y + 3, 170, 18) });
                input.SetBounds(190, y, 220, 21);
                group.Controls.Add(input);
                y += 26;
            }
            Row("Aktueller Verein", this.currentClub);
            Row("Land", this.country);
            Row("Neuer Verein", this.club);
            this.Controls.Add(group);
            this.Controls.Add(new Label
            {
                Text = "Der Manager tritt beim nächsten Tagesabschluss zurück und übernimmt den neuen Verein, wie bei einem " +
                       "angenommenen Angebot mit sofortigem Antritt: mit Meldungen, Eintrag in der Laufbahn und dem Vertrag " +
                       "und Saisonziel, die der neue Verein anbietet. Der alte Verein bekommt einen Trainer vom Computer.",
                Bounds = new Rectangle(12, 126, 590, 48),
            });

            this.country.SelectedIndexChanged += (s, e) => this.FillClubs();
            this.request.SetBounds(8, 356, 130, 25);
            this.request.Click += (s, e) => this.Request();
            this.reload.SetBounds(144, 356, 110, 25);
            this.reload.Click += (s, e) => this.RefreshValues();
            this.status.SetBounds(260, 360, 346, 20);
            this.Controls.AddRange(new Control[] { this.request, this.reload, this.status });
        }

        /// <summary>Reads the manager's club and the clubs he can move to (or clears the view if no game is attached).</summary>
        internal void RefreshValues()
        {
            bool running = this.IsGameRunning(silent: true);
            this.own = running ? this.game.ManagerClub(this.Manager) : (ClubKey?)null;
            this.request.Enabled = running && this.Moves != null;
            this.country.Items.Clear();
            this.club.Items.Clear();
            if (!running)
            {
                this.currentClub.Text = "";
                this.status.Text = "Kein Spiel verbunden";
                return;
            }
            this.currentClub.Text = this.own.Value.Country == 0 ? "keiner" : this.game.ClubName(this.own.Value);
            this.targets = this.game.JobTargets();
            List<string> names = this.game.ReadCountryNames();
            this.country.Items.AddRange(this.targets.Select(c => c.Country).Distinct()
                .Select(n => new ClubChoice(n < names.Count ? names[n] : n.ToString(), new ClubKey(n, 0)))
                .OrderBy(c => c.Text, StringComparer.CurrentCulture).Cast<object>().ToArray());
            this.country.SelectedItem = this.country.Items.Cast<ClubChoice>().FirstOrDefault(c => c.Club.Country == this.own.Value.Country);
            if (this.country.SelectedIndex < 0 && this.country.Items.Count > 0)
                this.country.SelectedIndex = 0;
            this.status.Text = this.StatusText();
        }

        private void FillClubs()
        {
            this.club.Items.Clear();
            if (!(this.country.SelectedItem is ClubChoice picked))
                return;
            this.club.Items.AddRange(this.targets.Where(c => c.Country == picked.Club.Country)
                .Select(c => new ClubChoice(this.game.ClubName(c), c))
                .OrderBy(c => c.Text, StringComparer.CurrentCulture).Cast<object>().ToArray());
            if (this.club.Items.Count > 0)
                this.club.SelectedIndex = 0;
        }

        // The outcome of the last move, else a waiting request, else nothing.
        private string StatusText()
        {
            if (this.Moves == null)
                return "";
            switch (this.Moves.TakeOutcome())
            {
                case ManagerMove.Outcome.Done: return "Der Vereinswechsel ist vollzogen.";
                case ManagerMove.Outcome.Taken: return "Der Wechsel fiel aus: Den Verein führt ein anderer Manager.";
                case ManagerMove.Outcome.Booked: return "Der Wechsel fiel aus: Zur neuen Saison steht schon ein Vereinswechsel an.";
                case ManagerMove.Outcome.SameClub: return "Der Wechsel fiel aus: Der Manager arbeitet schon für diesen Verein.";
                case ManagerMove.Outcome.NoClub: return "Der Wechsel fiel aus: Den Verein gibt es im Spiel nicht.";
            }
            ClubKey? pending = this.Moves.Pending(this.Manager);
            return pending.HasValue ? $"Wechsel zu {this.game.ClubName(pending.Value)} angefordert, er geschieht beim nächsten Tagesabschluss." : "";
        }

        private void Request()
        {
            if (this.Moves == null || !this.own.HasValue || !(this.club.SelectedItem is ClubChoice target) || !this.IsGameRunning())
                return;
            try
            {
                switch (this.Moves.Request(this.Manager, this.own.Value, target.Club))
                {
                    case ManagerMove.RequestResult.Requested:
                        this.status.Text = $"Wechsel zu {target.Text} angefordert, er geschieht beim nächsten Tagesabschluss.";
                        break;
                    case ManagerMove.RequestResult.SameClub:
                        this.status.Text = "Der Manager arbeitet schon für diesen Verein.";
                        break;
                    default:
                        this.status.Text = "Der Wechsel ließ sich nicht anfordern.";
                        break;
                }
            }
            catch (Exception ex)
            {
                Logger.Error("Vereinswechsel konnte nicht angefordert werden", ex);
                this.status.Text = "Fehler beim Anfordern";
            }
        }
    }
}
