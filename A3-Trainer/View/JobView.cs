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
    /// <summary>
    /// A human manager's move to another club: made at the next daily processing, or offered by the club at the next
    /// change of week for the manager to accept in the game.
    /// </summary>
    internal sealed class JobView : TrainerView
    {
        private readonly A3Game game;

        private readonly Label currentClub = new Label();
        private readonly ComboBox country = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly ComboBox club = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly ComboBox kind = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly Label note = new Label();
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

        /// <summary>Has clubs make offers in the game; none leaves only the direct move.</summary>
        internal JobOffer Offers { get; set; }

        // The choices of the "Art" box, in order.
        private const int Direct = 0, OfferNow = 1, OfferNewSeason = 2;

        private static readonly string[] Notes =
        {
            "Der Manager tritt beim nächsten Tagesabschluss zurück und übernimmt den neuen Verein, wie bei einem " +
            "angenommenen Angebot mit sofortigem Antritt: mit Meldungen, Eintrag in der Laufbahn und dem Vertrag " +
            "und Saisonziel, die der neue Verein anbietet. Der alte Verein bekommt einen Trainer vom Computer.",
            "Beim nächsten Wochenwechsel macht der Verein dem Manager ein Angebot mit sofortigem Antritt, als erstes " +
            "der Angebote dieser Woche. Vertrag und Saisonziel legt der Verein fest; der Manager nimmt das Angebot " +
            "im Spiel an oder lehnt es ab. Angebote bekommt nur ein Manager mit Verein.",
            "Beim nächsten Wochenwechsel macht der Verein dem Manager ein Angebot zur neuen Saison; Angebote mit " +
            "sofortigem Antritt gibt es in dieser Woche dann nicht. Vertrag und Saisonziel legt der Verein fest; der " +
            "Manager nimmt das Angebot im Spiel an oder lehnt es ab. Angebote bekommt nur ein Manager mit Verein.",
        };

        private void BuildLayout()
        {
            var group = new GroupBox { Text = "Vereinswechsel", Bounds = new Rectangle(8, 6, 598, 138) };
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
            Row("Art", this.kind);
            this.kind.Width = 300;
            this.kind.Items.AddRange(new object[] { "Sofort wechseln", "Angebot mit sofortigem Antritt", "Angebot zur neuen Saison" });
            this.kind.SelectedIndex = Direct;
            this.kind.SelectedIndexChanged += (s, e) => this.ShowKind();
            this.Controls.Add(group);
            this.note.SetBounds(12, 152, 590, 48);
            this.note.Text = Notes[Direct];
            this.Controls.Add(this.note);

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
            this.request.Enabled = running && (this.Kind == Direct ? this.Moves != null : this.Offers != null);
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

        private int Kind => this.kind.SelectedIndex;

        private void ShowKind()
        {
            this.note.Text = Notes[this.Kind];
            this.request.Text = this.Kind == Direct ? "Wechsel anfordern" : "Angebot anfordern";
            this.request.Enabled = this.own.HasValue && (this.Kind == Direct ? this.Moves != null : this.Offers != null);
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

        // The outcome of the last move or offer, else a waiting request, else nothing.
        private string StatusText()
        {
            string offer = this.OfferStatus();
            if (offer.Length > 0 || this.Moves == null)
                return offer;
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

        private string OfferStatus()
        {
            if (this.Offers == null)
                return "";
            switch (this.Offers.TakeOutcome())
            {
                case JobOffer.Outcome.Offered: return "Das Angebot ist im Spiel eingetroffen.";
                case JobOffer.Outcome.Taken: return "Das Angebot fiel aus: Den Verein führt ein anderer Manager.";
                case JobOffer.Outcome.Booked: return "Das Angebot fiel aus: Zur neuen Saison steht schon ein Vereinswechsel an.";
                case JobOffer.Outcome.SameClub: return "Das Angebot fiel aus: Der Manager arbeitet schon für diesen Verein.";
                case JobOffer.Outcome.NoClub: return "Das Angebot fiel aus: Den Verein gibt es im Spiel nicht.";
                case JobOffer.Outcome.NoJob: return "Das Angebot fiel aus: Angebote bekommt nur ein Manager mit Verein.";
                case JobOffer.Outcome.Appointment: return "Das Angebot fiel aus: In dieser Woche steht schon ein anderes Angebot an.";
            }
            ClubKey? pending = this.Offers.Pending(this.Manager);
            return pending.HasValue ? OfferRequested(this.game.ClubName(pending.Value), this.Offers.PendingForNewSeason(this.Manager)) : "";
        }

        private static string OfferRequested(string club, bool newSeason) =>
            $"Angebot von {club} {(newSeason ? "zur neuen Saison" : "mit sofortigem Antritt")} angefordert, es kommt beim nächsten Wochenwechsel.";

        private void Request()
        {
            if (this.Kind != Direct)
            {
                this.RequestOffer();
                return;
            }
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

        private void RequestOffer()
        {
            if (this.Offers == null || !this.own.HasValue || !(this.club.SelectedItem is ClubChoice target) || !this.IsGameRunning())
                return;
            if (this.own.Value.Country == 0)
            {
                this.status.Text = "Angebote bekommt nur ein Manager mit Verein.";
                return;
            }
            bool newSeason = this.Kind == OfferNewSeason;
            try
            {
                switch (this.Offers.Request(this.Manager, this.own.Value, target.Club, newSeason))
                {
                    case JobOffer.RequestResult.Requested:
                        this.status.Text = OfferRequested(target.Text, newSeason);
                        break;
                    case JobOffer.RequestResult.SameClub:
                        this.status.Text = "Der Manager arbeitet schon für diesen Verein.";
                        break;
                    default:
                        this.status.Text = "Das Angebot ließ sich nicht anfordern.";
                        break;
                }
            }
            catch (Exception ex)
            {
                Logger.Error("Jobangebot konnte nicht angefordert werden", ex);
                this.status.Text = "Fehler beim Anfordern";
            }
        }
    }
}
