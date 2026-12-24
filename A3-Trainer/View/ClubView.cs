using A3_Trainer.Controller;
using A3_Trainer.Model;
using AnstossTrainer.Shared;
using System;
using System.Drawing;
using System.Windows.Forms;

namespace A3_Trainer.View
{
    /// <summary>Any club: name, city, money, sponsor income, image, standing with the association, points deduction and licence.</summary>
    internal sealed class ClubView : TrainerView
    {
        private readonly A3Game game;

        private readonly TextBox clubName = new TextBox { MaxLength = A3Addresses.ClubNameSize - 1 };
        private readonly TextBox clubShortName = new TextBox { MaxLength = A3Addresses.ClubShortNameSize - 1 };
        private readonly TextBox clubCity = new TextBox { MaxLength = A3Addresses.ClubNameSize - 1 };
        private readonly NumericUpDown seasonStartMoney = Money();
        private readonly NumericUpDown ads = Money();
        private readonly NumericUpDown outfitter = Money();
        private readonly NumericUpDown adsYears = Years();
        private readonly NumericUpDown outfitterYears = Years();
        private readonly NumericUpDown image = new NumericUpDown { Minimum = 0, Maximum = 255 };
        private readonly Label imageLevel = new Label();
        private readonly NumericUpDown trouble = new NumericUpDown { Minimum = 0, Maximum = Tables.AssociationTroubleMask };
        private readonly Label troubleLevel = new Label();
        private readonly ComboBox deduction = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly CheckBox revoked = new CheckBox { Text = "Lizenz entzogen" };
        private readonly Button save = new Button { Text = "Speichern" };
        private readonly Button reload = new Button { Text = "Neu laden" };
        private readonly Label status = new Label();

        private ClubInfo shown;

        /// <summary>Creates the club page, reading through <paramref name="game"/>.</summary>
        internal ClubView(ProcessMemory memory, A3Game game) : base(memory)
        {
            this.game = game;
            this.Size = new Size(630, 423);
            this.Font = new Font("Microsoft Sans Serif", 8.25f);
            this.BuildLayout();
            A3Theme.Apply(this);
        }

        protected override string GameDisplayName => "Anstoss-3";

        /// <summary>The club the page shows; none clears it.</summary>
        internal ClubKey? Club { get; set; }

        private void BuildLayout()
        {
            var club = new GroupBox { Text = "Verein", Bounds = new Rectangle(8, 8, 598, 316) };
            int y = 22;
            void ClubRow(string caption, Control input)
            {
                club.Controls.Add(new Label { Text = caption, Bounds = new Rectangle(12, y + 3, 186, 18) });
                input.SetBounds(200, y, 160, 21);
                club.Controls.Add(input);
                y += 32;
            }
            // A value with the level the game shows for it next to it.
            void Rated(string caption, NumericUpDown input, Label level, Func<int, string> name)
            {
                level.SetBounds(370, y + 3, 220, 18);
                club.Controls.Add(level);
                input.ValueChanged += (s, e) => level.Text = name((int)input.Value);
                ClubRow(caption, input);
            }
            ClubRow("Name", this.clubName);
            ClubRow("Kurzname", this.clubShortName);
            ClubRow("Stadt", this.clubCity);
            ClubRow("Vermögen Saisonbeginn (DM)", this.seasonStartMoney);
            // The contract's years left next to its amount.
            void Contract(string caption, NumericUpDown amount, NumericUpDown years)
            {
                club.Controls.Add(new Label { Text = "Laufzeit (Jahre)", Bounds = new Rectangle(370, y + 3, 100, 18) });
                years.SetBounds(474, y, 60, 21);
                club.Controls.Add(years);
                ClubRow(caption, amount);
            }
            Contract("Bandenwerbung (DM/Saison)", this.ads, this.adsYears);
            Contract("Ausrüster (DM/Saison)", this.outfitter, this.outfitterYears);
            Rated("Vereinsimage (10 bis 50)", this.image, this.imageLevel, Tables.ClubImage);
            Rated("Ärger mit dem Verband (0 bis 31)", this.trouble, this.troubleLevel, Tables.Association);
            this.deduction.Items.AddRange(Tables.PointDeductions);
            this.revoked.SetBounds(370, y + 1, 220, 20);
            club.Controls.Add(this.revoked);
            ClubRow("Punktabzug in dieser Saison", this.deduction);
            this.Controls.Add(club);

            this.save.SetBounds(8, 332, 110, 25);
            this.save.Click += (s, e) => this.Save();
            this.reload.SetBounds(124, 332, 110, 25);
            this.reload.Click += (s, e) => this.RefreshValues();
            this.status.SetBounds(240, 336, 366, 20);
            this.Controls.AddRange(new Control[] { this.save, this.reload, this.status });
        }

        /// <summary>Reads the values from the game (or clears the view if none is attached).</summary>
        internal void RefreshValues()
        {
            this.shown = this.Club.HasValue && this.IsGameRunning(silent: true) ? this.game.ReadClub(this.Club.Value) : null;
            this.save.Enabled = this.shown != null;
            if (this.shown == null)
            {
                this.ClearAllFields(this);
                this.deduction.SelectedIndex = -1;
                this.revoked.Checked = false;
                this.imageLevel.Text = this.troubleLevel.Text = "";
                this.status.Text = "Kein Spiel verbunden";
                return;
            }

            this.clubName.Text = this.shown.Name;
            this.clubShortName.Text = this.shown.ShortName;
            this.clubCity.Text = this.shown.City;
            this.seasonStartMoney.Value = this.shown.SeasonStartMoney;
            // Without a contract the game doesn't use the amount (boards are then paid one by one).
            this.ads.Value = this.shown.Ads;
            this.ads.Enabled = this.adsYears.Enabled = this.shown.HasAdsContract;
            this.adsYears.Value = Math.Min(this.shown.AdsYears, this.adsYears.Maximum);
            this.outfitter.Value = this.shown.Outfitter;
            this.outfitter.Enabled = this.outfitterYears.Enabled = this.shown.HasOutfitter;
            this.outfitterYears.Value = Math.Min(this.shown.OutfitterYears, this.outfitterYears.Maximum);
            this.image.Value = this.shown.Image;
            this.trouble.Value = this.shown.Trouble & Tables.AssociationTroubleMask;
            this.imageLevel.Text = Tables.ClubImage(this.shown.Image);
            this.troubleLevel.Text = Tables.Association(this.shown.Trouble & Tables.AssociationTroubleMask);
            this.deduction.SelectedIndex = this.shown.Licence & Tables.DeductionMask;
            this.revoked.Checked = (this.shown.Licence & Tables.LicenceRevoked) != 0;
            this.status.Text = "";
        }

        private void Save()
        {
            if (this.shown == null || !this.IsGameRunning())
                return;

            ClubInfo edited = this.shown.Clone();
            edited.SeasonStartMoney = (int)this.seasonStartMoney.Value;
            edited.Ads = (int)this.ads.Value;
            edited.Outfitter = (int)this.outfitter.Value;
            // Without a contract there is no partner to run it with, so the years stay 0; a running one keeps at least one.
            if (this.shown.HasAdsContract)
                edited.AdsYears = Math.Max(1, (int)this.adsYears.Value);
            if (this.shown.HasOutfitter)
                edited.OutfitterYears = Math.Max(1, (int)this.outfitterYears.Value);
            // An emptied name stays as it was.
            edited.Name = Filled(this.clubName.Text, this.shown.Name);
            edited.ShortName = Filled(this.clubShortName.Text, this.shown.ShortName);
            edited.City = Filled(this.clubCity.Text, this.shown.City);
            edited.Image = (int)this.image.Value;
            edited.Trouble = edited.Trouble & ~Tables.AssociationTroubleMask | (int)this.trouble.Value;
            edited.Licence = edited.Licence & ~Tables.DeductionMask | Math.Max(this.deduction.SelectedIndex, 0);
            // Taking the licence away sets only the bit the game acts on; giving it back clears the news bits too.
            if (this.revoked.Checked != ((edited.Licence & Tables.LicenceRevoked) != 0))
                edited.Licence = this.revoked.Checked ? edited.Licence | Tables.LicenceRevoked : edited.Licence & ~Tables.LicenceRevokedBits;
            try
            {
                this.game.SaveClub(this.shown, edited);
                Logger.Debug("Verein gespeichert");
                this.RefreshValues();
                this.status.Text = "Gespeichert";
            }
            catch (Exception ex)
            {
                Logger.Error("Verein konnte nicht gespeichert werden", ex);
                this.status.Text = "Fehler beim Speichern";
            }
        }

        private static string Filled(string text, string old) => text.Trim().Length > 0 ? text.Trim() : old;

        /// <summary>Years left on a sponsor contract; 0 shows that there is none.</summary>
        private static NumericUpDown Years() => new NumericUpDown { Minimum = 0, Maximum = 99 };

        /// <summary>A money input: whole DM, thousands separators, steps of 100,000.</summary>
        internal static NumericUpDown Money() => new NumericUpDown
        {
            Minimum = int.MinValue,
            Maximum = int.MaxValue,
            ThousandsSeparator = true,
            Increment = 100000,
        };
    }
}
