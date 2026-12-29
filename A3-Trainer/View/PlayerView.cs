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
    /// <summary>Squad list of a club plus an editor for the selected player.</summary>
    internal sealed class PlayerView : TrainerView
    {
        private readonly A3Game game;

        // Club selection above the list: country, then one of its clubs.
        private readonly ComboBox countryBox = Combo();
        private readonly ComboBox clubBox = Combo();
        private readonly ListView list = new ListView();
        private readonly TabControl tabs = new TabControl();
        // Names are entries of the game's shared name table; a changed name gets its own (A3Game.NameIndex).
        private readonly TextBox lastNameValue = NameBox();
        private readonly TextBox firstNameValue = NameBox();
        private readonly TextBox artistNameValue = NameBox();
        private readonly NumericUpDown birthDay = Number(0, 31);
        private readonly NumericUpDown birthMonth = Number(0, 12);
        private readonly NumericUpDown birthYear = Number(0, 3000);
        private readonly Label ageValue = new Label();
        private readonly Label teamValue = new Label();
        private readonly Label notLoaded = new Label { Text = "Spieler nicht geladen" };
        private readonly ComboBox nationality = Combo();
        private readonly ComboBox secondNationality = Combo();
        private RadioButton[] skinRadios;
        private RadioButton[] hairColorRadios;
        private RadioButton[] hairTypeRadios;
        private CheckBox[] beardChecks;
        private readonly CheckBox homegrownForeigner = new CheckBox { Text = "Fußballinländer" };
        private readonly CheckBox nationalPlayer = new CheckBox { Text = "Nationalspieler" };
        private readonly CheckBox nationalTeamRetired = new CheckBox { Text = "Aus Nationalmannschaft zurückgetreten" };
        private readonly CheckBox captainRetired = new CheckBox { Text = "Als Kapitän zurückgetreten" };
        private RadioButton[] audienceRadios;
        private RadioButton[] healthRadios;
        private readonly RadioButton[] positionRadios = new RadioButton[Tables.EditorPositions.Length];
        private readonly CheckBox[] sideChecks = new CheckBox[Tables.EditorPositions.Length - 1];
        private readonly NumericUpDown strength = Number(1, Tables.MaxStrength);
        private readonly ComboBox talent = DropDown(Tables.Talents);
        private readonly NumericUpDown condition = Number(0, 100);
        private readonly NumericUpDown freshness = Number(0, 100);
        // Motivation is recomputed by the game from seven factors whenever it shows a player
        // (FUN_0070147E), so a written value wouldn't stick - shown only.
        private readonly Label morale = new Label();
        private readonly NumericUpDown formBase = Number(0, Tables.MaxFormBase);
        private readonly ComboBox foot = DropDown(Tables.Feet.Skip(1));
        private readonly NumericUpDown shirt = Number(0, 99);
        private readonly Label injuryValue = new Label();
        private readonly Button heal = new Button { Text = "Heilen" };
        // "+" and "−" columns of the field player and goalkeeper skills (Skills / Skills2 of the player).
        private readonly CheckBox[] fieldPlus = new CheckBox[Tables.FieldSkills.Length];
        private readonly CheckBox[] fieldMinus = new CheckBox[Tables.FieldSkills.Length];
        private readonly CheckBox[] keeperPlus = new CheckBox[Tables.GoalkeeperSkills.Length];
        private readonly CheckBox[] keeperMinus = new CheckBox[Tables.GoalkeeperSkills.Length];
        private GroupBox fieldGroup;
        private GroupBox keeperGroup;
        private readonly CheckedListBox traits = new CheckedListBox { CheckOnClick = true };
        private readonly CheckedListBox character = new CheckedListBox { CheckOnClick = true };
        private readonly NumericUpDown salary = Number(0, 65535);
        private readonly NumericUpDown matchBonus = Number(0, 65535);
        private readonly NumericUpDown goalBonus = Number(0, 65535);
        private readonly NumericUpDown releaseClause = Number(0, 65535);
        private readonly NumericUpDown contractEnd = Number(1990, ushort.MaxValue);   // Save checks against the game's year
        private readonly ComboBox validity = DropDown(Tables.ContractValidity);
        private readonly CheckBox clubOption = new CheckBox { Text = "Option Verein auf Verlängerung" };
        private readonly CheckBox playerOption = new CheckBox { Text = "Option Spieler auf Verlängerung" };
        private readonly CheckBox regularPlace = new CheckBox { Text = "Stammplatzgarantie" };
        private readonly ComboBox relationship = DropDown(Tables.Relationships);
        private readonly ComboBox relationshipState = DropDown(Tables.RelationshipStates);
        // Partner and children are named from one of the game's first-name lists (A3Game.ReadFirstNameList).
        private readonly ComboBox partner = Combo();
        private readonly NumericUpDown childCount = Number(0, A3Addresses.MaxChildren);
        private readonly ComboBox[] childNames = new ComboBox[A3Addresses.MaxChildren];
        private readonly NumericUpDown[] childDays = new NumericUpDown[A3Addresses.MaxChildren];
        private readonly NumericUpDown[] childMonths = new NumericUpDown[A3Addresses.MaxChildren];
        private readonly NumericUpDown[] childYears = new NumericUpDown[A3Addresses.MaxChildren];
        private int firstNamesOf = -1;
        private bool showingChildren;
        private readonly ComboBox hobby = DropDown(Tables.Hobbies);
        private readonly NumericUpDown[] seasonStats = new NumericUpDown[SeasonStat.All.Length];
        // Moving the player to another club through the game's own transfer (TransferInjector).
        private readonly ComboBox transferCountry = Combo();
        private readonly ComboBox transferClub = Combo();
        // In Mio. DM to two places; the game's fee is a 32-bit amount in DM.
        private readonly NumericUpDown transferFee = new NumericUpDown { Minimum = 0, Maximum = 2000, DecimalPlaces = 2, Increment = 0.5m };
        private readonly CheckBox transferNow = new CheckBox { Text = "sofort (sonst zum Saisonende)" };
        private readonly CheckBox transferListed = new CheckBox { Text = "Auf der Transferliste (mit Speichern)" };
        private readonly Button transferRequest = new Button { Text = "Wechsel anfordern" };
        private readonly Label transferStatus = new Label();

        // A new player after the model of the shown one (A3Game.CreatePlayer).
        private readonly TextBox newFirstName = NameBox();
        private readonly TextBox newLastName = NameBox();
        private readonly NumericUpDown newAge = Number(15, 40);
        private readonly Button newCreate = new Button { Text = "Spieler anlegen" };
        private readonly Label newStatus = new Label();
        private GroupBox newGroup;
        private string transferNote = "";
        private GroupBox transferGroup;
        private readonly Button save = new Button { Text = "Speichern" };
        private readonly Button reload = new Button { Text = "Neu laden" };
        private readonly Label status = new Label();
        // Values for the whole squad: a filled field is set for every player, an empty one stays; condition and
        // freshness can also be frozen (written back every second).
        private readonly TextBox teamStrength = new TextBox();
        private readonly ComboBox teamTalent = DropDown(new[] { "" }.Concat(Tables.Talents));
        private readonly TextBox teamForm = new TextBox();
        private readonly TextBox teamAge = new TextBox();
        private readonly TextBox teamContractEnd = new TextBox();
        private readonly TextBox teamYearsAtClub = new TextBox();
        private readonly TextBox teamCondition = new TextBox();
        private readonly TextBox teamFreshness = new TextBox();
        private readonly CheckBox freezeCondition = new CheckBox { Text = "einfrieren" };
        private readonly CheckBox freezeFreshness = new CheckBox { Text = "einfrieren" };
        private readonly Button teamApply = new Button { Text = "Für alle setzen" };
        private readonly Timer freezeTimer = new Timer { Interval = 1000 };
        private GroupBox teamGroup;

        private ClubKey? club;
        private ClubKey? frozenClub;
        private readonly ClubPicker picker;
        private List<Player> players = new List<Player>();
        private Player shown;
        private Player healed;
        private GameDate? today;

        /// <summary>Creates the squad page, reading through <paramref name="game"/>; it stays empty until <see cref="ShowClub"/>.</summary>
        internal PlayerView(ProcessMemory memory, A3Game game) : base(memory)
        {
            this.game = game;
            this.picker = new ClubPicker(this.countryBox, this.clubBox) { WithNationalTeams = true };
            this.picker.Picked += this.ClubPicked;
            this.Size = new Size(630, 423);
            this.Font = new Font("Microsoft Sans Serif", 8.25f);
            this.BuildLayout();
            A3Theme.Apply(this);
            this.ShowPlayer(null);
            this.freezeTimer.Tick += (s, e) => this.Freeze();
            this.Disposed += (s, e) => this.freezeTimer.Dispose();
        }

        protected override string GameDisplayName => "Anstoss-3";

        /// <summary>Requests transfers in the game; without it the "Wechsel" tab can't request any.</summary>
        internal TransferInjector Transfers { get; set; }

        /// <summary>Raised when the user picks another club in the club selection.</summary>
        internal event Action<ClubKey> ClubChosen;

        /// <summary>Shows the squad of <paramref name="club"/>, or clears the view if null.</summary>
        internal void ShowClub(ClubKey? club)
        {
            if (!Equals(club, this.club))
                this.StopFreezing();
            this.club = club;
            this.FillClubs();
            this.RefreshList();
        }

        /// <summary>Ends freezing condition and freshness (e.g. when the game is gone).</summary>
        internal void StopFreezing()
        {
            this.freezeCondition.Checked = false;
            this.freezeFreshness.Checked = false;
        }

        private void BuildLayout()
        {
            this.picker.PlaceIn(this);

            this.list.SetBounds(4, 4 + ClubPicker.RowHeight, 236, 389);
            this.list.View = System.Windows.Forms.View.Details;
            this.list.FullRowSelect = true;
            this.list.HideSelection = false;
            this.list.MultiSelect = false;
            this.list.Columns.Add("Pos", 34);
            // Narrow enough for the vertical scroll bar, so no horizontal one appears.
            this.list.Columns.Add("Spieler", 101);
            this.list.Columns.Add("Stärke", 42);
            this.list.Columns.Add("Alter", 36);
            this.list.SelectedIndexChanged += (s, e) => this.ShowPlayer(this.SelectedPlayer());
            this.Controls.Add(this.list);

            // Tabs as in the game's player editor.
            this.tabs.SetBounds(246, 4, 380, 386);
            this.tabs.ItemSize = new Size(62, 18);
            this.tabs.TabPages.Add(this.Data1Page());
            this.tabs.TabPages.Add(this.Data2Page());
            this.tabs.TabPages.Add(this.PositionsPage());
            this.tabs.TabPages.Add(this.SkillsPage());
            this.tabs.TabPages.Add(this.TraitsPage());
            this.tabs.TabPages.Add(this.HealthPage());
            this.tabs.TabPages.Add(this.ConditionPage());
            this.tabs.TabPages.Add(this.TeamPage());
            this.tabs.TabPages.Add(this.SeasonPage());
            this.tabs.TabPages.Add(this.ContractPage());
            this.tabs.TabPages.Add(this.PrivatePage());
            this.tabs.TabPages.Add(this.TransferPage());
            this.tabs.TabPages.Add(this.NewPlayerPage());
            this.Controls.Add(this.tabs);

            this.save.SetBounds(246, 394, 110, 25);
            this.save.Click += (s, e) => this.Save();
            this.reload.SetBounds(362, 394, 110, 25);
            this.reload.Click += (s, e) => this.RefreshList();
            this.status.SetBounds(478, 398, 148, 20);
            this.Controls.AddRange(new Control[] { this.save, this.reload, this.status });

            this.heal.Click += (s, e) => this.Heal();
        }

        private static GroupBox Group(TabPage page, string title, int top, int height)
        {
            var group = new GroupBox { Text = title, Bounds = new Rectangle(6, top, 358, height) };
            page.Controls.Add(group);
            return group;
        }

        /// <summary>Adds a caption and its input to <paramref name="parent"/> and returns the next row's top.</summary>
        private static int Row(Control parent, int y, string caption, Control input, int width)
        {
            parent.Controls.Add(new Label { Text = caption, Bounds = new Rectangle(10, y + 3, 100, 18) });
            input.SetBounds(115, y, width, 21);
            parent.Controls.Add(input);
            return y + 26;
        }

        private static Label Caption(string text, int x, int y, int width = 100) =>
            new Label { Text = text, Bounds = new Rectangle(x, y, width, 15) };

        private TabPage Data1Page()
        {
            var page = new TabPage("Daten 1");
            GroupBox group = Group(page, "Persönliche Daten 1", 6, 296);

            // Caption above each name field, as in the game's editor.
            int y = 18;
            void NameField(string caption, TextBox box)
            {
                group.Controls.Add(Caption(caption, 10, y));
                box.SetBounds(10, y + 15, 336, 21);
                group.Controls.Add(box);
                y += 42;
            }
            NameField("Name", this.lastNameValue);
            NameField("Künstlername", this.artistNameValue);
            NameField("Vorname", this.firstNameValue);

            group.Controls.Add(Caption("Geburtsdatum", 10, y + 3));
            this.birthDay.SetBounds(110, y, 46, 21);
            this.birthMonth.SetBounds(160, y, 46, 21);
            this.birthYear.SetBounds(210, y, 62, 21);
            group.Controls.AddRange(new Control[] { this.birthDay, this.birthMonth, this.birthYear });
            foreach (NumericUpDown part in new[] { this.birthDay, this.birthMonth, this.birthYear })
                part.ValueChanged += (s, e) => this.ageValue.Text = this.AgeText(this.EnteredBirthDate());
            y += 28;

            y = Row(group, y, "Stärke", this.strength, 60);
            group.Controls.Add(Caption("Alter", 200, y - 23, 40));
            this.ageValue.SetBounds(245, y - 23, 60, 18);
            group.Controls.Add(this.ageValue);
            y = Row(group, y, "Talent", this.talent, 100);
            y = Row(group, y, "Starker Fuß", this.foot, 100);
            y = Row(group, y, "Rückennummer", this.shirt, 60);
            group.Controls.Add(Caption("Mannschaft", 200, y - 23, 70));
            this.teamValue.SetBounds(275, y - 23, 80, 18);
            group.Controls.Add(this.teamValue);

            this.notLoaded.SetBounds(10, 306, 350, 18);
            page.Controls.Add(this.notLoaded);
            return page;
        }

        private TabPage Data2Page()
        {
            var page = new TabPage("Daten 2");
            GroupBox group = Group(page, "Persönliche Daten 2", 6, 346);

            group.Controls.Add(Caption("Nationalität", 10, 18, 200));
            this.nationality.SetBounds(10, 33, 336, 21);
            group.Controls.Add(this.nationality);
            group.Controls.Add(Caption("Zweite Nationalität", 10, 60, 200));
            this.secondNationality.SetBounds(10, 75, 336, 21);
            group.Controls.Add(this.secondNationality);

            this.homegrownForeigner.Bounds = new Rectangle(14, 104, 150, 18);
            this.nationalPlayer.Bounds = new Rectangle(190, 104, 150, 18);
            this.nationalTeamRetired.Bounds = new Rectangle(14, 126, 330, 18);
            this.captainRetired.Bounds = new Rectangle(14, 148, 330, 18);
            group.Controls.AddRange(new Control[] { this.homegrownForeigner, this.nationalPlayer, this.nationalTeamRetired, this.captainRetired });

            this.skinRadios = Options(group, "Hautfarbe", new Rectangle(10, 174, 100, 108), false, 1, Tables.SkinColors).Controls.Cast<RadioButton>().ToArray();
            this.hairTypeRadios = Options(group, "Haartyp", new Rectangle(116, 174, 120, 108), false, 1, Tables.HairTypes).Controls.Cast<RadioButton>().ToArray();
            this.beardChecks = Options(group, "Bart", new Rectangle(242, 174, 104, 108), true, 1, Tables.Beards).Controls.Cast<CheckBox>().ToArray();
            this.hairColorRadios = Options(group, "Haarfarbe", new Rectangle(10, 286, 336, 56), false, 4, Tables.HairColors).Controls.Cast<RadioButton>().ToArray();

            // The player info picks its portrait from a table without a row after "asiatisch", so hair type 4 would read past it.
            RadioButton asian = this.skinRadios[Tables.SkinColors.Length - 1], special = this.hairTypeRadios[Tables.HairTypes.Length - 1];
            asian.CheckedChanged += (s, e) =>
            {
                special.Enabled = !asian.Checked;
                if (asian.Checked)
                    special.Checked = false;
            };
            return page;
        }

        /// <summary>Text colour of youth players: the theme's dark green (injured ones stay dark red).</summary>
        internal static readonly Color YouthColor = A3Theme.GreenDark;

        private static ComboBox Combo() => new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };

        // The country names come from the running game; the lists are filled once they are readable.
        private void FillCountries()
        {
            if (this.nationality.Items.Count > 0 || !this.IsGameRunning(silent: true))
                return;
            List<string> names = this.game.ReadCountryNames();
            this.nationality.Items.AddRange(names.Cast<object>().ToArray());
            // Value 0 means "none" for the second nationality.
            this.secondNationality.Items.AddRange(names.Select((n, i) => i == 0 ? "Keine" : n).Cast<object>().ToArray());
        }

        /// <summary>Radio buttons (or check boxes) in a group box, filled column by column.</summary>
        private static GroupBox Options(Control parent, string title, Rectangle bounds, bool checks, int columns, params string[] names)
        {
            var box = new GroupBox { Text = title, Bounds = bounds };
            int rows = (names.Length + columns - 1) / columns;
            int width = (bounds.Width - 12) / columns;
            for (int i = 0; i < names.Length; i++)
            {
                var at = new Rectangle(8 + i / rows * width, 14 + i % rows * 18, width, 18);
                box.Controls.Add(checks ? (Control)new CheckBox { Text = names[i], Bounds = at } : new RadioButton { Text = names[i], Bounds = at });
            }
            parent.Controls.Add(box);
            return box;
        }

        private TabPage PositionsPage()
        {
            var page = new TabPage("Positionen");
            var main = new GroupBox { Text = "Hauptposition", Bounds = new Rectangle(6, 6, 180, 250) };
            var side = new GroupBox { Text = "Nebenposition", Bounds = new Rectangle(190, 6, 174, 250) };
            for (int i = 0; i < Tables.EditorPositions.Length; i++)
            {
                var radio = new RadioButton { Text = Tables.EditorPositionNames[i], Bounds = new Rectangle(10, 20 + i * 22, 168, 18), Tag = Tables.EditorPositions[i] };
                radio.CheckedChanged += (s, e) =>
                {
                    if (((RadioButton)s).Checked)
                        this.ShowSkills(this.SelectedPosition(), this.shown?.Skills ?? 0, this.shown?.Skills2 ?? 0);
                };
                this.positionRadios[i] = radio;
                main.Controls.Add(radio);

                if (i == 0)
                    continue; // the goalkeeper has no secondary position
                var check = new CheckBox { Text = Tables.EditorPositionNames[i], Bounds = new Rectangle(10, 20 + (i - 1) * 22, 162, 18), Tag = Tables.EditorPositions[i] };
                check.CheckedChanged += (s, e) =>
                {
                    // The game stores two secondary positions.
                    if (((CheckBox)s).Checked && this.sideChecks.Count(c => c.Checked) > 2)
                        ((CheckBox)s).Checked = false;
                };
                this.sideChecks[i - 1] = check;
                side.Controls.Add(check);
            }
            page.Controls.AddRange(new Control[] { main, side });
            return page;
        }

        private TabPage SkillsPage()
        {
            var page = new TabPage("Fähigkeiten");
            this.fieldGroup = this.SkillGroup("Feldspieler", 6, Tables.FieldSkills, this.fieldPlus, this.fieldMinus);
            this.keeperGroup = this.SkillGroup("Torwart", 187, Tables.GoalkeeperSkills, this.keeperPlus, this.keeperMinus);
            page.Controls.AddRange(new Control[] { this.fieldGroup, this.keeperGroup });
            return page;
        }

        /// <summary>A skill table with a "+" and a "−" check box per skill, as in the game's editor.</summary>
        private GroupBox SkillGroup(string title, int x, string[] names, CheckBox[] plus, CheckBox[] minus)
        {
            var group = new GroupBox { Text = title, Bounds = new Rectangle(x, 6, 177, 344) };
            group.Controls.Add(Caption("+", 10, 17, 14));
            group.Controls.Add(Caption("–", 30, 17, 14));
            for (int i = 0; i < names.Length; i++)
            {
                int y = 34 + i * 18;
                plus[i] = new CheckBox { Bounds = new Rectangle(8, y, 16, 16) };
                minus[i] = new CheckBox { Bounds = new Rectangle(28, y, 16, 16) };
                group.Controls.Add(plus[i]);
                group.Controls.Add(minus[i]);
                group.Controls.Add(Caption(names[i], 50, y + 2, 122));
            }
            return group;
        }

        private TabPage TraitsPage()
        {
            var page = new TabPage("Eig. 1");
            var traitGroup = new GroupBox { Text = "Eigenschaften", Bounds = new Rectangle(6, 6, 177, 344) };
            var characterGroup = new GroupBox { Text = "Charakter", Bounds = new Rectangle(187, 6, 177, 344) };
            this.traits.SetBounds(8, 18, 161, 318);
            this.character.SetBounds(8, 18, 161, 318);
            this.traits.Items.AddRange(Tables.Traits);
            this.character.Items.AddRange(Tables.Character);
            traitGroup.Controls.Add(this.traits);
            characterGroup.Controls.Add(this.character);
            page.Controls.AddRange(new Control[] { traitGroup, characterGroup });
            return page;
        }

        // The audience shows what the player info shows: the current crowd flag, else the lasting reputation.
        private TabPage HealthPage()
        {
            var page = new TabPage("Eig. 2");
            GroupBox health = Options(page, "Gesundheitszustand", new Rectangle(6, 6, 177, 186), false, 1, Tables.HealthTypes);
            GroupBox audience = Options(page, "Publikum", new Rectangle(187, 6, 177, 90), false, 1, "normal", "Liebling", "Haßfigur");
            this.healthRadios = health.Controls.Cast<RadioButton>().ToArray();
            this.audienceRadios = audience.Controls.Cast<RadioButton>().ToArray();
            return page;
        }

        private TabPage ConditionPage()
        {
            var page = new TabPage("Verfassung");
            GroupBox group = Group(page, "Verfassung", 6, 176);
            int y = 20;
            y = Row(group, y, "Kondition", this.condition, 70);
            y = Row(group, y, "Frische", this.freshness, 70);
            y = Row(group, y, "Motivation", this.morale, 70);
            group.Controls.Add(new Label { Text = "0 bis 20, Start 10", Bounds = new Rectangle(200, y + 3, 150, 18) });
            y = Row(group, y, "Form", this.formBase, 70);
            Row(group, y, "Verletzung", this.injuryValue, 140);
            this.heal.SetBounds(270, y, 75, 23);
            group.Controls.Add(this.heal);
            return page;
        }

        // Values for every player in the list, as the A2G trainer's team page.
        private TabPage TeamPage()
        {
            var page = new TabPage("Mannschaft");
            GroupBox team = this.teamGroup = Group(page, "Ganze Mannschaft", 6, 296);
            team.Controls.Add(new Label
            {
                Text = "Ausgefüllte Felder gelten für alle Spieler der Liste, leere bleiben unverändert.",
                Bounds = new Rectangle(10, 18, 340, 30),
            });
            int y = 50;
            void Field(string caption, Control input, string hint)
            {
                team.Controls.Add(new Label { Text = hint, Bounds = new Rectangle(200, y + 3, 150, 18) });
                y = Row(team, y, caption, input, 70);
            }
            Field("Stärke", this.teamStrength, $"1 bis {Tables.MaxStrength}");
            y = Row(team, y, "Talent", this.teamTalent, 80);
            Field("Form", this.teamForm, $"0 bis {Tables.MaxFormBase}, Start 10");
            Field("Alter", this.teamAge, "Jahre, Geburtstag bleibt");
            Field("Vertrag bis", this.teamContractEnd, "30.6. des Jahres");
            Field("Im Verein seit", this.teamYearsAtClub, "Jahre (Eingespieltheit)");
            this.freezeCondition.SetBounds(200, y + 1, 100, 20);
            y = Row(team, y, "Kondition", this.teamCondition, 70);
            this.freezeFreshness.SetBounds(200, y + 1, 100, 20);
            y = Row(team, y, "Frische", this.teamFreshness, 70);
            this.teamApply.SetBounds(115, y + 4, 110, 23);
            team.Controls.AddRange(new Control[] { this.freezeCondition, this.freezeFreshness, this.teamApply });
            this.teamApply.Click += (s, e) => this.SetTeam();
            this.freezeCondition.CheckedChanged += (s, e) => this.FreezeChanged();
            this.freezeFreshness.CheckedChanged += (s, e) => this.FreezeChanged();
            return page;
        }

        // As the player info's season page; each value is one byte (or its low bits) of record and working copy.
        private TabPage SeasonPage()
        {
            var page = new TabPage("Saison");
            GroupBox group = Group(page, "Saisonstatistik", 6, 340);
            int half = (SeasonStat.All.Length + 1) / 2;
            for (int i = 0; i < SeasonStat.All.Length; i++)
            {
                int x = i < half ? 10 : 184, y = 16 + (i % half) * 23;
                group.Controls.Add(new Label { Text = SeasonStat.All[i].Caption, Bounds = new Rectangle(x, y + 3, 118, 18) });
                this.seasonStats[i] = Number(0, SeasonStat.All[i].Maximum);
                this.seasonStats[i].SetBounds(x + 120, y, 48, 21);
                group.Controls.Add(this.seasonStats[i]);
            }
            return page;
        }

        private TabPage ContractPage()
        {
            var page = new TabPage("Vertrag");
            GroupBox group = Group(page, "Vertrag", 6, 248);
            int y = 20;
            void Contract(string caption, Control input, string unit)
            {
                group.Controls.Add(new Label { Text = unit, Bounds = new Rectangle(200, y + 3, 150, 18) });
                y = Row(group, y, caption, input, 80);
            }

            Contract("Festgehalt", this.salary, "× 1.000 DM pro Jahr");
            Contract("Auflaufprämie", this.matchBonus, "× 100 DM pro Spiel");
            Contract("Torprämie", this.goalBonus, "× 100 DM pro Tor");
            Contract("Ausstiegsklausel", this.releaseClause, "× 10.000 DM, 0 = keine");
            Contract("Vertrag bis", this.contractEnd, "30.6. des Jahres");
            y = Row(group, y, "Vertrag gilt", this.validity, 120);
            foreach (CheckBox check in new[] { this.clubOption, this.playerOption, this.regularPlace })
            {
                check.SetBounds(14, y, 330, 18);
                group.Controls.Add(check);
                y += 22;
            }
            return page;
        }

        private TabPage PrivatePage()
        {
            var page = new TabPage("Privat");
            GroupBox group = Group(page, "Privat", 6, 340);
            int y = 20;
            y = Row(group, y, "Beziehung", this.relationship, 120);
            y = Row(group, y, "Stand", this.relationshipState, 120);
            y = Row(group, y, "Partnerin", this.partner, 120);
            y = Row(group, y, "Hobby", this.hobby, 230);
            group.Controls.Add(Caption("Name, Geburtstag", 200, y + 3, 150));
            y = Row(group, y, "Kinder", this.childCount, 50);
            for (int i = 0; i < A3Addresses.MaxChildren; i++)
            {
                group.Controls.Add(Caption((i + 1) + ". Kind", 10, y + 3));
                this.childNames[i] = Combo();
                this.childNames[i].SetBounds(115, y, 110, 21);
                this.childDays[i] = Number(0, 31);
                this.childDays[i].SetBounds(230, y, 36, 21);
                this.childMonths[i] = Number(0, 12);
                this.childMonths[i].SetBounds(268, y, 36, 21);
                this.childYears[i] = Number(0, 3000);
                this.childYears[i].SetBounds(306, y, 46, 21);
                group.Controls.AddRange(new Control[] { this.childNames[i], this.childDays[i], this.childMonths[i], this.childYears[i] });
                y += 26;
            }
            this.childCount.ValueChanged += (s, e) => this.ShowChildRows();
            return page;
        }

        private TabPage TransferPage()
        {
            var page = new TabPage("Wechsel");
            GroupBox group = this.transferGroup = Group(page, "Wechsel", 6, 214);
            int y = 20;
            y = Row(group, y, "Land", this.transferCountry, 160);
            y = Row(group, y, "Neuer Verein", this.transferClub, 230);
            group.Controls.Add(new Label { Text = "Mio. DM", Bounds = new Rectangle(200, y + 3, 150, 18) });
            y = Row(group, y, "Ablöse", this.transferFee, 80);
            this.transferNow.SetBounds(14, y, 330, 18);
            group.Controls.Add(this.transferNow);
            y += 26;
            this.transferRequest.SetBounds(14, y, 130, 25);
            group.Controls.Add(this.transferRequest);
            this.transferStatus.SetBounds(14, y + 32, 336, 44);
            group.Controls.Add(this.transferStatus);
            page.Controls.Add(new Label
            {
                Text = "Der Wechsel geschieht beim nächsten Tagesabschluss mit den Funktionen des Spiels: " +
                       "Kader, Vertrag beim neuen Verein, Ablöse und Meldungen wie bei seinen eigenen Wechseln.",
                Bounds = new Rectangle(10, 228, 352, 60),
            });
            this.transferListed.SetBounds(14, 292, 350, 18);
            page.Controls.Add(this.transferListed);
            this.transferCountry.SelectedIndexChanged += (s, e) => this.FillTransferClubs();
            this.transferRequest.Click += (s, e) => this.RequestTransfer();
            return page;
        }

        private TabPage NewPlayerPage()
        {
            var page = new TabPage("Neu");
            GroupBox group = this.newGroup = Group(page, "Neuer Spieler", 6, 214);
            int y = 20;
            y = Row(group, y, "Vorname", this.newFirstName, 230);
            y = Row(group, y, "Nachname", this.newLastName, 230);
            group.Controls.Add(new Label { Text = "Jahre", Bounds = new Rectangle(200, y + 3, 150, 18) });
            y = Row(group, y, "Alter", this.newAge, 70);
            this.newAge.Value = 18;
            this.newCreate.SetBounds(14, y + 4, 130, 25);
            group.Controls.Add(this.newCreate);
            this.newStatus.SetBounds(14, y + 36, 336, 58);
            group.Controls.Add(this.newStatus);
            page.Controls.Add(new Label
            {
                Text = "Der neue Spieler übernimmt Position, Stärke, Fähigkeiten, Aussehen, Nationalität und Vertrag " +
                       "des gewählten Spielers. Alles andere lässt sich danach wie bei jedem Spieler ändern.",
                Bounds = new Rectangle(10, 228, 352, 60),
            });
            this.newCreate.Click += (s, e) => this.CreatePlayer();
            return page;
        }

        private void CreatePlayer()
        {
            if (this.shown == null || !this.club.HasValue || !this.IsGameRunning())
                return;
            ClubKey club = this.club.Value;
            string first = this.newFirstName.Text.Trim(), last = this.newLastName.Text.Trim();
            if (club.IsNational)
            {
                this.newStatus.Text = "Neue Spieler lassen sich nur bei einem Verein anlegen.";
                return;
            }
            if (first.Length == 0 || last.Length == 0)
            {
                this.newStatus.Text = "Bitte Vor- und Nachnamen eingeben.";
                return;
            }
            try
            {
                NewPlayer created = this.game.CreatePlayer(this.shown, club, first, last, (int)this.newAge.Value);
                if (created == null)
                {
                    this.newStatus.Text = "Kein Platz für einen neuen Spieler: Der Kader ist voll oder das Spiel hat keinen freien Spielerplatz mehr.";
                    return;
                }
                this.newFirstName.Text = this.newLastName.Text = "";
                if (created.NeedsTransfer)
                {
                    // The game holds this club's squad itself; the player joins it through a transfer.
                    TransferInjector.RequestResult result = this.Transfers?.Request(created.Index, created.PlacedIn, club, 0, true)
                        ?? TransferInjector.RequestResult.HookFailed;
                    this.newStatus.Text = result == TransferInjector.RequestResult.Requested
                        ? $"{first} {last} ist angelegt und kommt beim nächsten Tagesabschluss von {this.game.ClubName(created.PlacedIn)} zu {this.game.ClubName(club)}."
                        : $"{first} {last} ist bei {this.game.ClubName(created.PlacedIn)} angelegt. Der Wechsel zu {this.game.ClubName(club)} ließ sich nicht anfordern.";
                    return;
                }
                this.RefreshList();
                this.SelectPlayer(created.Index);
                this.newStatus.Text = $"{first} {last} ist angelegt.";
            }
            catch (Exception ex)
            {
                Logger.Error("Spieler konnte nicht angelegt werden", ex);
                this.newStatus.Text = "Fehler beim Anlegen";
            }
        }

        private void SelectPlayer(int index)
        {
            foreach (ListViewItem item in this.list.Items)
            {
                item.Selected = ((Player)item.Tag).Index == index;
                if (item.Selected)
                {
                    item.Focused = true;
                    item.EnsureVisible();
                }
            }
        }

        private void RefreshList()
        {
            this.list.BeginUpdate();
            try
            {
                int? selectedIndex = this.SelectedPlayer()?.Index;
                this.list.Items.Clear();
                this.players = new List<Player>();
                this.today = null;

                if (this.club.HasValue && this.IsGameRunning(silent: true))
                {
                    this.FillCountries();
                    List<TransferInjector.Outcome> outcomes = this.Transfers?.TakeOutcomes();
                    if (outcomes != null && outcomes.Count > 0)
                        this.transferNote = OutcomeText(outcomes);
                    this.today = this.game.Today();
                    this.players = this.game.ReadPlayers(this.club.Value);
                }

                foreach (Player player in this.players)
                {
                    var item = new ListViewItem(new[]
                    {
                        Tables.PositionName(player.Position),
                        player.ListName,
                        player.Strength.ToString(),
                        this.AgeText(player),
                    }) { Tag = player };
                    if (player.IsYouth)
                        item.ForeColor = YouthColor;
                    if (player.IsInjured)
                        item.ForeColor = Color.DarkRed;
                    this.list.Items.Add(item);
                }

                // Keep the player shown before, otherwise preselect the first one (as the A2G trainer does).
                ListViewItem again = this.list.Items.Cast<ListViewItem>().FirstOrDefault(i => ((Player)i.Tag).Index == selectedIndex)
                    ?? (this.list.Items.Count > 0 ? this.list.Items[0] : null);
                if (again != null)
                {
                    again.Selected = true;
                    again.Focused = true;
                    again.EnsureVisible();
                }
                else
                    this.ShowPlayer(null);

                this.status.Text = this.club.HasValue ? $"{this.players.Count} Spieler" : "Kein Spiel verbunden";
            }
            finally
            {
                this.list.EndUpdate();
            }
        }

        // Countries and clubs as the game numbers them; the shown club is selected.
        private void FillClubs()
        {
            bool running = this.club.HasValue && this.IsGameRunning(silent: true);
            if (running)
                this.FillCountries();
            this.picker.Fill(this.game, this.nationality.Items.Cast<string>().ToList(), running ? this.club : null);
            this.transferCountry.Items.Clear();
            this.transferCountry.Items.AddRange(this.picker.Countries.Cast<object>().ToArray());
        }

        private void ClubPicked(ClubKey club)
        {
            this.StopFreezing();
            this.club = club;
            this.RefreshList();
            this.ClubChosen?.Invoke(club);
        }

        private void SetTeam()
        {
            if (!this.club.HasValue || !this.IsGameRunning())
                return;
            TeamValues values = this.EnteredTeamValues(out string problem);
            if (values == null)
            {
                this.status.Text = problem;
                return;
            }
            try
            {
                int changed = this.game.SetTeamValues(this.club.Value, values);
                Logger.Debug($"Mannschaftswerte für {changed} Spieler von {this.club.Value} gesetzt");
                this.RefreshList();
                this.status.Text = $"{changed} Spieler geändert";
            }
            catch (Exception ex)
            {
                Logger.Error("Mannschaftswerte konnten nicht gesetzt werden", ex);
                this.status.Text = "Fehler beim Speichern";
            }
        }

        // The values entered on the team page, or null with the reason if a field is out of range or all are empty.
        private TeamValues EnteredTeamValues(out string problem)
        {
            var values = new TeamValues();
            string error = null;
            int? Field(TextBox box, int min, int max, string name)
            {
                string text = box.Text.Trim();
                if (error != null || text.Length == 0)
                    return null;
                if (int.TryParse(text, out int value) && value >= min && value <= max)
                    return value;
                error = $"{name}: {min} bis {max}";
                return null;
            }
            values.Strength = Field(this.teamStrength, 1, Tables.MaxStrength, "Stärke");
            values.Talent = this.teamTalent.SelectedIndex > 0 ? this.teamTalent.SelectedIndex - 1 : (int?)null;
            values.FormBase = Field(this.teamForm, 0, Tables.MaxFormBase, "Form");
            values.Age = Field(this.teamAge, 14, 50, "Alter");
            values.ContractEndYear = Field(this.teamContractEnd, this.game.FirstContractEndYear(), this.game.LastContractEndYear(), "Vertrag bis");
            values.YearsAtClub = Field(this.teamYearsAtClub, 0, 20, "Im Verein seit");
            values.Condition = Field(this.teamCondition, 0, 100, "Kondition") * 100;
            values.Freshness = Field(this.teamFreshness, 0, 100, "Frische") * 100;
            if (error == null && values.IsEmpty)
                error = "Kein Wert eingetragen";
            problem = error;
            return error == null ? values : null;
        }

        // A percentage typed into a team field, in hundredths, or null if it isn't one.
        private static int? Percent(TextBox box) =>
            int.TryParse(box.Text.Trim(), out int value) && value >= 0 && value <= 100 ? value * 100 : (int?)null;

        // Freezing holds the club shown when it was switched on; showing another club ends it. A freeze box
        // needs a value in its field.
        private void FreezeChanged()
        {
            CheckBox[] checks = { this.freezeCondition, this.freezeFreshness };
            TextBox[] boxes = { this.teamCondition, this.teamFreshness };
            for (int i = 0; i < checks.Length; i++)
            {
                if (checks[i].Checked && !Percent(boxes[i]).HasValue)
                {
                    checks[i].Checked = false;
                    this.status.Text = "Zum Einfrieren 0 bis 100 eintragen";
                }
            }
            bool any = this.freezeCondition.Checked || this.freezeFreshness.Checked;
            if (any && !this.frozenClub.HasValue)
                this.frozenClub = this.club;
            if (!any)
                this.frozenClub = null;
            this.freezeTimer.Enabled = any && this.frozenClub.HasValue;
            if (this.freezeTimer.Enabled)
                this.Freeze();
        }

        private void Freeze()
        {
            if (!this.frozenClub.HasValue || !this.IsGameRunning(silent: true))
                return;
            try
            {
                this.game.SetTeamFitness(this.frozenClub.Value,
                    this.freezeCondition.Checked ? Percent(this.teamCondition) : null,
                    this.freezeFreshness.Checked ? Percent(this.teamFreshness) : null);
            }
            catch (Exception ex)
            {
                Logger.Warn("Einfrieren fehlgeschlagen", ex);
            }
        }

        private string AgeText(Player player) => this.AgeText(player.BirthDate);

        private string AgeText(GameDate birth) =>
            this.today.HasValue && birth.IsValid ? birth.AgeOn(this.today.Value).ToString() : "";

        private GameDate EnteredBirthDate() =>
            new GameDate((int)this.birthYear.Value, (int)this.birthMonth.Value, (int)this.birthDay.Value);

        private Player SelectedPlayer() =>
            this.list.SelectedItems.Count > 0 ? (Player)this.list.SelectedItems[0].Tag : null;

        private void ShowPlayer(Player player)
        {
            this.shown = player;
            this.healed = null;
            bool has = player != null;
            this.tabs.Enabled = has;
            this.save.Enabled = has;
            if (!has)
            {
                this.ClearAllFields(this.tabs, new HashSet<Control> { this.teamGroup, this.transferGroup, this.newGroup });
                this.ageValue.Text = "";
                this.teamValue.Text = "";
                this.notLoaded.Visible = false;
                this.injuryValue.Text = "";
                this.morale.Text = "";
                this.birthDay.Value = this.birthMonth.Value = this.birthYear.Value = 0;
                return;
            }

            this.lastNameValue.Text = player.LastName;
            this.firstNameValue.Text = player.FirstName;
            this.notLoaded.Visible = !player.HasWorkingCopy;
            this.birthDay.Value = player.BirthDate.IsValid ? player.BirthDate.Day : 0;
            this.birthMonth.Value = player.BirthDate.IsValid ? player.BirthDate.Month : 0;
            SetNumber(this.birthYear, player.BirthDate.IsValid ? player.BirthDate.Year : 0);
            this.ageValue.Text = this.AgeText(player);
            this.teamValue.Text = Tables.Team(player.YouthTeam);
            this.nationality.SelectedIndex = Clamp(player.Nationality, this.nationality.Items.Count);
            this.secondNationality.SelectedIndex = Clamp(player.SecondNationality, this.secondNationality.Items.Count);
            this.artistNameValue.Text = player.ArtistName;
            for (int i = 0; i < this.skinRadios.Length; i++)
                this.skinRadios[i].Checked = i == player.SkinColor;
            for (int i = 0; i < this.hairColorRadios.Length; i++)
                this.hairColorRadios[i].Checked = i == player.HairColor;
            for (int i = 0; i < this.hairTypeRadios.Length; i++)
                this.hairTypeRadios[i].Checked = i == player.HairType;
            SetBits(this.beardChecks, player.Beard);
            this.homegrownForeigner.Checked = player.HomegrownForeigner;
            this.nationalPlayer.Checked = player.NationalPlayer;
            this.nationalTeamRetired.Checked = (player.NationalTeam & StatusFlag.NationalTeamRetired) != 0;
            this.transferListed.Checked = player.OnTransferList;
            this.captainRetired.Checked = player.CaptainRetired;
            int audience = Audience(player); // normal, Liebling, Haßfigur
            for (int i = 0; i < this.audienceRadios.Length; i++)
                this.audienceRadios[i].Checked = i == audience;
            foreach (RadioButton radio in this.positionRadios)
                radio.Checked = (int)radio.Tag == player.Position;
            foreach (CheckBox check in this.sideChecks)
                check.Checked = (int)check.Tag == player.SidePosition1 || (int)check.Tag == player.SidePosition2;
            SetNumber(this.strength, player.Strength);
            this.talent.SelectedIndex = Clamp(player.Talent, this.talent.Items.Count);
            SetNumber(this.condition, player.Condition / 100);
            SetNumber(this.freshness, player.Freshness / 100);
            this.morale.Text = player.Morale.ToString();
            SetNumber(this.formBase, player.FormBase);
            int healthType = player.Health & Tables.HealthTypeMask;
            for (int i = 0; i < this.healthRadios.Length; i++)
                this.healthRadios[i].Checked = healthType == 1 << i;
            this.foot.SelectedIndex = player.Foot >= 1 && player.Foot <= 3 ? player.Foot - 1 : -1;
            SetNumber(this.shirt, player.ShirtNumber);
            this.ShowInjury(player);
            this.ShowSkills(player.Position, player.Skills, player.Skills2);
            SetBits(this.traits, player.Traits);
            SetBits(this.character, player.Character);
            SetNumber(this.salary, player.Salary);
            SetNumber(this.matchBonus, player.MatchBonus);
            SetNumber(this.goalBonus, player.GoalBonus);
            SetNumber(this.releaseClause, player.ReleaseClause);
            SetNumber(this.contractEnd, player.ContractEndYear);
            this.validity.SelectedIndex = player.ContractFlags & ContractFlag.ValidityMask;
            this.clubOption.Checked = (player.ContractFlags & ContractFlag.ClubOption) != 0;
            this.playerOption.Checked = (player.ContractFlags & ContractFlag.PlayerOption) != 0;
            this.regularPlace.Checked = (player.ContractFlags & ContractFlag.RegularPlace) != 0;
            this.relationship.SelectedIndex = player.Relationship & Tables.RelationshipMask;
            this.relationshipState.SelectedIndex = Clamp((player.Relationship & Tables.RelationshipStateMask) >> Tables.RelationshipStateShift, this.relationshipState.Items.Count);
            this.ShowPrivateNames(player);
            this.hobby.SelectedIndex = Clamp(player.Hobby, this.hobby.Items.Count);
            for (int i = 0; i < SeasonStat.All.Length; i++)
                SetNumber(this.seasonStats[i], SeasonStat.All[i].Value(player.SeasonStats[i]));
            this.ShowTransfer(player);
        }

        // The target stays as picked for the next player; until one is picked it starts at the player's country.
        private void ShowTransfer(Player player)
        {
            if (this.transferCountry.SelectedIndex < 0)
            {
                this.transferNow.Checked = true;
                this.transferCountry.SelectedItem = this.transferCountry.Items.Cast<ClubChoice>().FirstOrDefault(c => c.Club.Country == player.ClubCountry);
            }
            if (this.transferClub.SelectedIndex < 0 && this.transferClub.Items.Count > 0)
                this.transferClub.SelectedIndex = 0;
            this.transferFee.Text = this.transferFee.Value.ToString("N2");
            this.transferStatus.Text = this.Transfers != null && this.Transfers.IsPending(player.Index)
                ? "Wechsel angefordert, er geschieht beim nächsten Tagesabschluss."
                : this.transferNote;
        }

        private void FillTransferClubs()
        {
            this.transferClub.Items.Clear();
            if (this.transferCountry.SelectedItem is ClubChoice country)
                this.transferClub.Items.AddRange(this.picker.ClubsOf(country.Club.Country).Cast<object>().ToArray());
            if (this.transferClub.Items.Count > 0)
                this.transferClub.SelectedIndex = 0;
        }

        private void RequestTransfer()
        {
            if (this.shown == null || !(this.transferClub.SelectedItem is ClubChoice target) || !this.IsGameRunning())
                return;
            if (this.Transfers == null)
            {
                this.transferStatus.Text = "Wechsel nicht verfügbar";
                return;
            }
            var from = new ClubKey(this.shown.ClubCountry, this.shown.ClubNumber);
            TransferInjector.RequestResult result = this.Transfers.Request(
                this.shown.Index, from, target.Club, (int)Math.Round(this.transferFee.Value * 1000000m), this.transferNow.Checked);
            this.transferNote = "";
            this.transferStatus.Text =
                result == TransferInjector.RequestResult.Requested ? $"Wechsel zu {target.Text} angefordert, er geschieht beim nächsten Tagesabschluss." :
                result == TransferInjector.RequestResult.SameClub ? "Der Spieler spielt schon bei diesem Verein." :
                result == TransferInjector.RequestResult.QueueFull ? $"Es warten schon {TransferInjector.Slots} Wechsel auf den nächsten Tagesabschluss." :
                "Wechsel nicht möglich: Der Code des Spiels ist nicht wie erwartet.";
        }

        // Reported once, after the daily processing that ran the requests.
        private static string OutcomeText(List<TransferInjector.Outcome> outcomes)
        {
            int done = outcomes.Count(o => o == TransferInjector.Outcome.Done);
            int notInClub = outcomes.Count(o => o == TransferInjector.Outcome.NotInClub);
            int squadFull = outcomes.Count(o => o == TransferInjector.Outcome.SquadFull);
            var parts = new List<string>();
            if (done > 0)
                parts.Add(done == 1 ? "Ein angeforderter Wechsel wurde ausgeführt." : $"{done} angeforderte Wechsel wurden ausgeführt.");
            if (notInClub > 0)
                parts.Add(Failed(notInClub) + "Der Spieler war nicht mehr beim alten Verein.");
            if (squadFull > 0)
                parts.Add(Failed(squadFull) + $"Der neue Verein hatte schon {TransferCode.SquadCapacity} Spieler.");
            return string.Join(" ", parts.ToArray());
        }

        private static string Failed(int count) => count == 1 ? "Ein Wechsel fiel aus: " : $"{count} Wechsel fielen aus: ";

        // Partner and children into edited; false (with the reason in the status) if changed children
        // have an impossible birth date or share a name, which the game never does.
        private bool ReadChildren(Player edited)
        {
            if (this.partner.SelectedIndex >= 0)
                edited.Partner = this.partner.SelectedIndex;
            int count = (int)this.childCount.Value;
            for (int i = 0; i < count; i++)
            {
                if (this.childNames[i].SelectedIndex >= 0)
                    edited.ChildNames[i] = this.childNames[i].SelectedIndex;
                edited.ChildBirthDates[i] = this.ChildDate(i);
            }
            edited.ChildCount = count;
            if (count == this.shown.ChildCount && edited.ChildNames.SequenceEqual(this.shown.ChildNames) &&
                edited.ChildBirthDates.SequenceEqual(this.shown.ChildBirthDates))
                return true;
            if (edited.ChildBirthDates.Take(count).Any(d => !d.Exists))
                this.status.Text = "Ungültiges Geburtsdatum eines Kindes";
            else if (edited.ChildNames.Take(count).Distinct().Count() < count)
                this.status.Text = "Kinder brauchen verschiedene Namen";
            else
                return true;
            return false;
        }

        // The first-name list is read once per name country; partner and children pick from it.
        private void ShowPrivateNames(Player player)
        {
            if (this.firstNamesOf != player.NameCountry)
            {
                object[] names = this.game.ReadFirstNameList(player.NameCountry).Cast<object>().ToArray();
                foreach (ComboBox combo in new[] { this.partner }.Concat(this.childNames))
                {
                    combo.Items.Clear();
                    combo.Items.AddRange(names);
                }
                this.firstNamesOf = player.NameCountry;
            }
            this.partner.SelectedIndex = Clamp(player.Partner, this.partner.Items.Count);
            for (int i = 0; i < A3Addresses.MaxChildren; i++)
            {
                this.childNames[i].SelectedIndex = Clamp(player.ChildNames[i], this.childNames[i].Items.Count);
                this.SetChildDate(i, player.ChildBirthDates[i]);
            }
            this.showingChildren = true;
            SetNumber(this.childCount, player.ChildCount);
            this.ShowChildRows();
            this.showingChildren = false;
        }

        // Only the rows of existing children are active. A row the user adds gets a free name and,
        // unless the slot still holds a date, today's date.
        private void ShowChildRows()
        {
            int count = (int)this.childCount.Value;
            for (int i = 0; i < A3Addresses.MaxChildren; i++)
            {
                bool active = i < count;
                foreach (Control input in new Control[] { this.childNames[i], this.childDays[i], this.childMonths[i], this.childYears[i] })
                    input.Enabled = active;
                if (!active || this.showingChildren || this.ChildDate(i).Exists)
                    continue;
                if (this.today.HasValue)
                    this.SetChildDate(i, this.today.Value);
                int[] taken = Enumerable.Range(0, count).Where(j => j != i).Select(j => this.childNames[j].SelectedIndex).ToArray();
                this.childNames[i].SelectedIndex = Enumerable.Range(0, this.childNames[i].Items.Count).Where(n => !taken.Contains(n)).DefaultIfEmpty(-1).First();
            }
        }

        private GameDate ChildDate(int i) =>
            new GameDate((int)this.childYears[i].Value, (int)this.childMonths[i].Value, (int)this.childDays[i].Value);

        private void SetChildDate(int i, GameDate date)
        {
            this.childDays[i].Value = date.IsValid ? date.Day : 0;
            this.childMonths[i].Value = date.IsValid ? date.Month : 0;
            SetNumber(this.childYears[i], date.IsValid ? date.Year : 0);
        }

        private void ShowInjury(Player player)
        {
            if (player.HasWorkingCopy && player.InjuryDays > 0)
                this.injuryValue.Text = $"noch {player.InjuryDays} Tage (Art {player.InjuryType})";
            else if (player.IsInjured)
                this.injuryValue.Text = "verletzt";
            else if (player.Groggy)
                this.injuryValue.Text = "angeschlagen";
            else
                this.injuryValue.Text = "gesund";
            this.heal.Enabled = player.IsInjured || player.Groggy;
        }

        // As in the game, only the table of the player's kind (field player or goalkeeper) is active.
        private void ShowSkills(int position, int plusBits, int minusBits)
        {
            bool keeper = position == Tables.Goalkeeper;
            this.fieldGroup.Enabled = !keeper;
            this.keeperGroup.Enabled = keeper;
            SetBits(this.fieldPlus, keeper ? 0 : plusBits);
            SetBits(this.fieldMinus, keeper ? 0 : minusBits);
            SetBits(this.keeperPlus, keeper ? plusBits : 0);
            SetBits(this.keeperMinus, keeper ? minusBits : 0);
        }

        private void Heal()
        {
            if (this.shown == null)
                return;
            this.healed = this.shown.Clone();
            this.healed.InjuryDays = 0;
            this.healed.RecordInjured = false;
            this.healed.Groggy = false;
            this.ShowInjury(this.healed);
            this.injuryValue.Text = "gesund (nach Speichern)";
        }

        private void Save()
        {
            if (this.shown == null || !this.IsGameRunning())
                return;

            Player edited = (this.healed ?? this.shown).Clone();
            edited.LastName = this.lastNameValue.Text;
            edited.FirstName = this.firstNameValue.Text;
            edited.ArtistName = this.artistNameValue.Text;
            edited.BirthDate = this.EnteredBirthDate();
            if (!edited.BirthDate.Equals(this.shown.BirthDate) && !edited.BirthDate.Exists)
            {
                this.status.Text = "Ungültiges Geburtsdatum";
                return;
            }
            if (!this.ReadChildren(edited))
                return;
            // An untouched end stays, even one that has passed or that the field can't show; a new one has to leave the
            // player eligible.
            int contractEnd = (int)this.contractEnd.Value;
            if (contractEnd != Math.Min(Math.Max(this.shown.ContractEndYear, (int)this.contractEnd.Minimum), (int)this.contractEnd.Maximum))
            {
                int first = this.game.FirstContractEndYear();
                if (contractEnd < first)
                {
                    this.status.Text = $"Vertrag bis: frühestens {first}";
                    return;
                }
                int last = this.game.LastContractEndYear();
                if (contractEnd > last)
                {
                    this.status.Text = $"Vertrag bis: spätestens {last}";
                    return;
                }
                edited.ContractEndYear = contractEnd;
            }
            edited.Position = this.SelectedPosition();
            if (this.nationality.SelectedIndex >= 0)
                edited.Nationality = this.nationality.SelectedIndex;
            if (this.secondNationality.SelectedIndex >= 0)
                edited.SecondNationality = this.secondNationality.SelectedIndex;
            int skin = Array.FindIndex(this.skinRadios, r => r.Checked);
            if (skin >= 0)
                edited.SkinColor = skin;
            // A value without a matching button (e.g. hair type 4, which the game sets itself) stays unless one is picked.
            int hairColor = Array.FindIndex(this.hairColorRadios, r => r.Checked);
            if (hairColor >= 0)
                edited.HairColor = hairColor;
            int hairType = Array.FindIndex(this.hairTypeRadios, r => r.Checked);
            if (hairType >= 0)
                edited.HairType = hairType;
            edited.Beard = GetBits(this.beardChecks);
            edited.HomegrownForeigner = this.homegrownForeigner.Checked;
            edited.NationalPlayer = this.nationalPlayer.Checked;
            edited.CaptainRetired = this.captainRetired.Checked;
            edited.NationalTeam = this.nationalTeamRetired.Checked
                ? edited.NationalTeam | StatusFlag.NationalTeamRetired
                : edited.NationalTeam & ~StatusFlag.NationalTeamRetired;
            edited.NationalTeam = this.transferListed.Checked
                ? edited.NationalTeam | StatusFlag.OnTransferList
                : edited.NationalTeam & ~StatusFlag.OnTransferList;
            int[] sides =this.sideChecks.Where(c => c.Checked).Select(c => (int)c.Tag).ToArray();
            edited.SidePosition1 = sides.Length > 0 ? sides[0] : 0;
            edited.SidePosition2 = sides.Length > 1 ? sides[1] : 0;
            edited.Strength = (int)this.strength.Value;
            edited.Talent = Math.Max(this.talent.SelectedIndex, 0);
            edited.Condition = KeepHundredths(this.shown.Condition, (int)this.condition.Value);
            edited.Freshness = KeepHundredths(this.shown.Freshness, (int)this.freshness.Value);
            if (this.foot.SelectedIndex >= 0)
                edited.Foot = this.foot.SelectedIndex + 1;
            edited.ShirtNumber = (int)this.shirt.Value;
            bool keeper = edited.Position == Tables.Goalkeeper;
            edited.Skills = GetBits(keeper ? this.keeperPlus : this.fieldPlus);
            edited.Skills2 = GetBits(keeper ? this.keeperMinus : this.fieldMinus);
            edited.Traits = GetBits(this.traits);
            edited.Character = GetBits(this.character);
            edited.Salary = (int)this.salary.Value;
            edited.MatchBonus = (int)this.matchBonus.Value;
            edited.GoalBonus = (int)this.goalBonus.Value;
            edited.ReleaseClause = (int)this.releaseClause.Value;
            int flags = edited.ContractFlags & ~(ContractFlag.ValidityMask | ContractFlag.ClubOption | ContractFlag.PlayerOption | ContractFlag.RegularPlace);
            flags |= Math.Max(this.validity.SelectedIndex, 0);
            if (this.clubOption.Checked)
                flags |= ContractFlag.ClubOption;
            if (this.playerOption.Checked)
                flags |= ContractFlag.PlayerOption;
            if (this.regularPlace.Checked)
                flags |= ContractFlag.RegularPlace;
            edited.ContractFlags = flags;
            // A changed audience sets the lasting reputation and the current flag, so it shows right away
            // and outlasts the game's check after the next match.
            int crowd = Array.FindIndex(this.audienceRadios, r => r.Checked);
            if (crowd >= 0 && crowd != Audience(this.shown))
            {
                edited.Reputation = crowd + 1;
                edited.Flags = edited.Flags & ~(CrowdFlag.Darling | CrowdFlag.Hated)
                    | (crowd == 1 ? CrowdFlag.Darling : crowd == 2 ? CrowdFlag.Hated : 0);
            }
            // Only the relationship bits are replaced; a state without a name (5-7) stays unless one is picked.
            int relation = edited.Relationship & ~Tables.RelationshipMask | Math.Max(this.relationship.SelectedIndex, 0);
            if (this.relationshipState.SelectedIndex >= 0)
                relation = relation & ~Tables.RelationshipStateMask | this.relationshipState.SelectedIndex << Tables.RelationshipStateShift;
            edited.Relationship = relation;
            if (this.hobby.SelectedIndex >= 0)
                edited.Hobby = this.hobby.SelectedIndex;
            // Only the value bits are replaced; the rest of each byte is game state.
            for (int i = 0; i < SeasonStat.All.Length; i++)
                edited.SeasonStats[i] = SeasonStat.All[i].WithValue(edited.SeasonStats[i], (int)this.seasonStats[i].Value);
            // A form outside 0..20 (not set by the game) stays unless it is changed.
            if ((int)this.formBase.Value != Math.Min(Math.Max(this.shown.FormBase, 0), Tables.MaxFormBase))
                edited.FormBase = (int)this.formBase.Value;
            // Only the health type bits are replaced; a word without exactly one type stays unless one is picked.
            int health = Array.FindIndex(this.healthRadios, r => r.Checked);
            if (health >= 0 && (edited.Health & Tables.HealthTypeMask) != 1 << health)
                edited.Health = edited.Health & ~Tables.HealthTypeMask | 1 << health;

            string result;
            try
            {
                this.game.SavePlayer(this.shown, edited);
                Logger.Debug($"Spieler {edited.Index} ({edited.FullName}) gespeichert");
                result = "Gespeichert";
            }
            catch (Exception ex)
            {
                Logger.Error("Spieler konnte nicht gespeichert werden", ex);
                result = "Fehler beim Speichern";
            }
            // Reloading shows what the game now holds; the result goes in the status afterwards,
            // which the reload would otherwise overwrite with the player count.
            this.RefreshList();
            this.status.Text = result;
        }

        // As the player info (FUN_0055A57E): darling flag, hated flag, then the lasting reputation.
        private static int Audience(Player player)
        {
            if (player.Darling)
                return 1;
            if (player.Hated)
                return 2;
            return player.Reputation == 2 ? 1 : player.Reputation == 3 ? 2 : 0;
        }

        private int SelectedPosition() =>
            this.positionRadios.Where(r => r.Checked).Select(r => (int)r.Tag).DefaultIfEmpty(this.shown?.Position ?? Tables.Goalkeeper).First();

        // Kondition/Frische are kept in hundredths; an untouched value keeps its fraction.
        private static int KeepHundredths(int original, int shownValue) =>
            shownValue == original / 100 ? original : shownValue * 100;

        private static ComboBox DropDown(IEnumerable<string> items)
        {
            var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
            combo.Items.AddRange(items.Cast<object>().ToArray());
            return combo;
        }

        private static TextBox NameBox() => new TextBox { MaxLength = A3Addresses.MaxNameLength };

        private static NumericUpDown Number(int min, int max) => new NumericUpDown { Minimum = min, Maximum = max };

        // Setting the value it already has doesn't redraw the text, which ClearAllFields may have emptied.
        private static void SetNumber(NumericUpDown number, int value)
        {
            number.Value = Math.Min(Math.Max(value, (int)number.Minimum), (int)number.Maximum);
            number.Text = number.Value.ToString();
        }

        private static int Clamp(int index, int count) => index >= 0 && index < count ? index : -1;

        private static void SetBits(CheckedListBox box, int bits)
        {
            for (int i = 0; i < box.Items.Count; i++)
                box.SetItemChecked(i, (bits & (1 << i)) != 0);
        }

        private static int GetBits(CheckedListBox box)
        {
            int bits = 0;
            foreach (int i in box.CheckedIndices)
                bits |= 1 << i;
            return bits;
        }

        private static void SetBits(CheckBox[] boxes, int bits)
        {
            for (int i = 0; i < boxes.Length; i++)
                boxes[i].Checked = (bits & (1 << i)) != 0;
        }

        private static int GetBits(CheckBox[] boxes)
        {
            int bits = 0;
            for (int i = 0; i < boxes.Length; i++)
                if (boxes[i].Checked)
                    bits |= 1 << i;
            return bits;
        }
    }
}
