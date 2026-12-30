using A3_Trainer.Controller;
using A3_Trainer.View;
using AnstossTrainer.Shared;
using AnstossTrainer.Shared.Tests;
using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Xunit;

namespace A3_Trainer.Tests
{
    /// <summary>The main window: menu, pages, waiting screen, online help and About.</summary>
    public class MainWindowTests
    {
        // The window with its game (and the views' games) reading from the fake memory instead of
        // a real process; attached means the test process stands in for the game.
        // Whether any pixel inside the item's bounds has exactly the given colour.
        private static bool Shows(Bitmap strip, ToolStripItem item, Color colour)
        {
            for (int x = item.Bounds.Left; x < item.Bounds.Right; x++)
                for (int y = item.Bounds.Top; y < item.Bounds.Bottom; y++)
                    if (strip.GetPixel(x, y).ToArgb() == colour.ToArgb())
                        return true;
            return false;
        }

        internal static MainWindow Window(FakeGameMemory m, bool attached = true)
        {
            var window = new MainWindow();
            var game = new A3Game(m);
            TestHelpers.Set(window, "game", game);
            foreach (string view in new[] { "playerView", "clubView", "identityView", "stadiumView", "boardView", "financesView", "investmentsView", "managerView", "personView", "careerView", "stocksView", "jobView", "leagueView", "cupView", "rankingView", "tvMoneyView", "buildingView", "staffView", "groundsView", "youthTalentView" })
                TestHelpers.Set(TestHelpers.Get<object>(window, view), "game", game);
            if (attached)
                TestHelpers.Get<ProcessMemory>(window, "memory").mProc.Process = Process.GetCurrentProcess();
            return window;
        }

        private static FakeGameMemory WithOpponent()
        {
            FakeGameMemory m = A3GameTests.Career();
            A3GameTests.PutPlayer(m, 1039, 14, 1, 1, 11);
            A3GameTests.PutPlayer(m, 1255, 14, 10, 1, 10);
            A3GameTests.PutCache(m, 1039, 1255);
            return m;
        }

        internal static ToolStripItem MenuItem(MainWindow window, string menu, string item) =>
            window.MainMenuStrip.Items.Cast<ToolStripMenuItem>().Single(i => i.Text == menu)
                .DropDownItems.Cast<ToolStripItem>().Single(i => i.Text == item);

        private static Control Shown(MainWindow window) => TestHelpers.Get<Panel>(window, "content").Controls.Cast<Control>().Single();

        [Fact]
        public void Starts_OnTheWaitingScreen() => StaThread.Run(() =>
        {
            using (MainWindow window = Window(A3GameTests.Career()))
            {
                Assert.Equal("A3-Trainer", window.Text);
                Assert.Same(TestHelpers.Get<Label>(window, "waiting"), Shown(window));
                Assert.NotNull(window.Icon);
            }
        });

        [Fact]
        public void Menu_ShowsEachPageWithItsTitle() => StaThread.Run(() =>
        {
            using (MainWindow window = Window(WithOpponent()))
            {
                TestHelpers.Click(MenuItem(window, "Verein", "Eigener Verein"));
                Assert.IsType<PagesView>(Shown(window));
                Assert.Equal("A3-Trainer :: Verein: 1.FV München", window.Text);

                TestHelpers.Click(MenuItem(window, "Trainer", "Manager"));
                Assert.Same(TestHelpers.Get<PagesView>(window, "managerPages"), Shown(window));
                Assert.Equal("A3-Trainer :: Manager (Spieler 1)", window.Text);

                TestHelpers.Click(MenuItem(window, "Spieler", "Nächster Gegner"));
                Assert.IsType<PlayerView>(Shown(window));
                Assert.Equal("A3-Trainer :: Nächster Gegner: Hamburger FC", window.Text);

                TestHelpers.Click(MenuItem(window, "Spieler", "Eigener Kader"));
                Assert.Equal("A3-Trainer :: Eigener Kader: 1.FV München", window.Text);

                TestHelpers.Click(MenuItem(window, "?", "Hilfe"));
                Assert.IsType<HelpView>(Shown(window));
                Assert.Equal("A3-Trainer :: Hilfe", window.Text);
                Assert.True(TestHelpers.Get<TabControl>(Shown(window), "pages").TabCount > 0);

                // About is a dialog over the page shown.
                Form shownDialog = null;
                window.ShowDialogBox = dialog => { shownDialog = dialog; return DialogResult.OK; };
                TestHelpers.Click(MenuItem(window, "?", "Über"));
                Assert.IsType<AboutDialog>(shownDialog);
                Assert.Equal("A3-Trainer :: Hilfe", window.Text);
            }
        });

        [Fact]
        public void History_GoesBackAndForward_ThroughMenuButtonsAndAltArrows() => StaThread.Run(() =>
        {
            using (MainWindow window = Window(WithOpponent()))
            {
                ToolStripItem back = window.MainMenuStrip.Items[0];
                ToolStripItem forward = window.MainMenuStrip.Items[1];
                Assert.Equal("◀", back.Text);
                Assert.False(back.Enabled);

                window.OnGameAttached(); // the squad page is the first entry
                TestHelpers.Click(MenuItem(window, "Verein", "Eigener Verein"));
                TestHelpers.Click(MenuItem(window, "?", "Hilfe"));
                Assert.True(back.Enabled);
                Assert.False(forward.Enabled);

                // The arrows are drawn (fonts on old Windows lack the characters): in the menu's text
                // colour, grey while there is nowhere to go.
                MenuStrip menu = window.MainMenuStrip;
                menu.CreateControl();
                menu.PerformLayout();
                using (Bitmap strip = new Bitmap(menu.Width, menu.Height))
                {
                    menu.DrawToBitmap(strip, new Rectangle(Point.Empty, strip.Size));
                    Assert.True(Shows(strip, back, menu.ForeColor));
                    Assert.True(Shows(strip, forward, SystemColors.GrayText));
                }

                TestHelpers.Click(back);
                Assert.Equal("A3-Trainer :: Verein: 1.FV München", window.Text);
                Assert.True(window.GoBack());
                Assert.Equal("A3-Trainer :: Eigener Kader: 1.FV München", window.Text);
                Assert.False(window.GoBack());

                TestHelpers.Click(forward);
                Assert.Equal("A3-Trainer :: Verein: 1.FV München", window.Text);
                Message msg = default(Message);
                Assert.True((bool)TestHelpers.Invoke(window, "ProcessCmdKey", msg, Keys.Alt | Keys.Right));
                Assert.Equal("A3-Trainer :: Hilfe", window.Text);

                // A new page drops what lay ahead.
                window.GoBack();
                TestHelpers.Click(MenuItem(window, "Trainer", "Manager"));
                Assert.False(window.CanGoForward);
            }
        });

        [Fact]
        public void History_KeepsTheClubPickedInThePlayerView() => StaThread.Run(() =>
        {
            using (MainWindow window = Window(WithOpponent()))
            {
                TestHelpers.Click(MenuItem(window, "Spieler", "Eigener Kader"));
                TestHelpers.Invoke(window, "OnClubChosen", new A3_Trainer.Model.ClubKey(14, 10));
                Assert.Equal("A3-Trainer :: Verein: Hamburger FC", window.Text);
                TestHelpers.Click(MenuItem(window, "Verein", "Eigener Verein"));

                window.GoBack();
                Assert.Equal("A3-Trainer :: Verein: Hamburger FC", window.Text);
                window.GoBack();
                Assert.Equal("A3-Trainer :: Eigener Kader: 1.FV München", window.Text);
            }
        });

        [Fact]
        public void ClubPage_PicksAnyClub_AndAllTabsFollowIt() => StaThread.Run(() =>
        {
            using (MainWindow window = Window(ClubSelectionTests.Clubs()))
            {
                TestHelpers.Click(MenuItem(window, "Verein", "Anderer Verein")); // nothing picked yet: the own club
                Assert.Equal("A3-Trainer :: Verein: 1.FV München", window.Text);
                ComboBox countries = TestHelpers.Get<ComboBox>(window, "clubCountryBox");
                ComboBox clubs = TestHelpers.Get<ComboBox>(window, "clubClubBox");
                Assert.Equal("Deutschland", countries.Text);
                Assert.Equal("1.FV München", clubs.Text);
                Assert.Same(TestHelpers.Get<PagesView>(window, "clubPages"), countries.Parent);

                clubs.SelectedIndex = 1;
                var hamburg = new A3_Trainer.Model.ClubKey(14, 10);
                Assert.Equal("A3-Trainer :: Verein: Hamburger FC", window.Text);
                Assert.Equal(hamburg, TestHelpers.Get<ClubView>(window, "clubView").Club);
                Assert.Equal(hamburg, TestHelpers.Get<IdentityView>(window, "identityView").Club);
                Assert.Equal(hamburg, TestHelpers.Get<StadiumView>(window, "stadiumView").Club);
                Assert.Equal(hamburg, TestHelpers.Get<SpiritView>(window, "spiritView").Club);
                Assert.Equal(hamburg, TestHelpers.Get<StaffView>(window, "staffView").Club);
                Assert.Equal("Hamburger FC", TestHelpers.Get<TextBox>(TestHelpers.Get<ClubView>(window, "clubView"), "clubName").Text);

                countries.SelectedIndex = 0; // Dänemark
                Assert.Equal("A3-Trainer :: Verein: Aarhus IL", window.Text);

                // The own club comes back from the menu and the history, the picked one stays for "Anderer Verein".
                TestHelpers.Click(MenuItem(window, "Verein", "Eigener Verein"));
                Assert.Equal("1.FV München", clubs.Text);
                window.GoBack();
                Assert.Equal("A3-Trainer :: Verein: Aarhus IL", window.Text);
                window.GoBack();
                Assert.Equal("A3-Trainer :: Verein: Hamburger FC", window.Text);
                TestHelpers.Click(MenuItem(window, "Verein", "Anderer Verein"));
                Assert.Equal("A3-Trainer :: Verein: Hamburger FC", window.Text);

                // The player page's choice carries over.
                TestHelpers.Click(MenuItem(window, "Spieler", "Anderer Verein"));
                Assert.Equal("A3-Trainer :: Verein: Hamburger FC", window.Text);
                Assert.Equal(hamburg, TestHelpers.Get<A3_Trainer.Model.ClubKey?>(window, "otherClub"));
            }
        });

        [Fact]
        public void Mechanics_InterviewEffects_SwitchTheTimerAndLabelWhileTheGameRuns() => StaThread.Run(() =>
        {
            FakeGameMemory m = InterviewEffectsTests.WithInterview(out uint[] slots);
            using (MainWindow window = Window(m, attached: false))
            {
                var effects = new InterviewEffects(m, new TransferInjectorTests.FakeCode(m));
                TestHelpers.Set(window, "interviewEffects", effects);
                var item = (ToolStripMenuItem)MenuItem(window, "Spielmechaniken", "Interviews: Wirkung der Antworten zeigen");
                Timer timer = TestHelpers.Get<Timer>(window, "mechanicsTimer");
                uint original = m.ReadUInt32(slots[0]);

                item.Checked = true;                   // no game yet: only the timer runs
                Assert.True(timer.Enabled);
                TestHelpers.Invoke(window, "TickMechanics");
                Assert.Equal(original, m.ReadUInt32(slots[0]));

                TestHelpers.Get<ProcessMemory>(window, "memory").mProc.Process = Process.GetCurrentProcess();
                TestHelpers.Invoke(window, "TickMechanics");
                Assert.NotEqual(original, m.ReadUInt32(slots[0]));

                item.Checked = false;
                Assert.False(timer.Enabled);
                Assert.Equal(original, m.ReadUInt32(slots[0]));

                TestHelpers.Get<ProcessMemory>(window, "memory").mProc.Process = null;
                item.Checked = true;
                item.Checked = false;
                window.OnGameLost();
            }
        });

        [Fact]
        public void Mechanics_GameSpeed_IsSetNow_OrWhenTheGameIsAttached() => StaThread.Run(() =>
        {
            FakeGameMemory m = GameSpeedTests.WithClock();
            using (MainWindow window = Window(m, attached: false))
            {
                TestHelpers.Set(window, "gameSpeed", new GameSpeed(m, new TransferInjectorTests.FakeCode(m)));
                var menu = (ToolStripMenuItem)MenuItem(window, "Spielmechaniken", "Spielgeschwindigkeit");
                ToolStripMenuItem Item(string text) => menu.DropDownItems.Cast<ToolStripMenuItem>().Single(i => i.Text == text);
                Assert.Equal(GameSpeed.Rates.Length, menu.DropDownItems.Count);
                Assert.True(Item("Normal").Checked);

                TestHelpers.Click(Item("0,5-fach"));                // no game yet: only remembered
                Assert.True(Item("0,5-fach").Checked);
                Assert.Empty(m.Writes);

                TestHelpers.Get<ProcessMemory>(window, "memory").mProc.Process = Process.GetCurrentProcess();
                TestHelpers.Invoke(window, "ApplySpeed");           // as on attaching
                Assert.Equal(500, new GameSpeed(m, null).CurrentRate());

                TestHelpers.Click(Item("2-fach"));
                Assert.Equal(2000, new GameSpeed(m, null).CurrentRate());
                Assert.False(Item("0,5-fach").Checked);

                // The shortcuts in the game step the same speeds and tick the menu.
                var down = new System.Collections.Generic.HashSet<int> { 0x11, 0xBD };
                TestHelpers.Set(window, "speedKeys", SpeedKeysTests.Keys(down, Process.GetCurrentProcess().Id));
                TestHelpers.Invoke(window, "PollSpeedKeys");
                Assert.Equal(1500, new GameSpeed(m, null).CurrentRate());
                Assert.True(Item("1,5-fach").Checked);
                TestHelpers.Invoke(window, "PollSpeedKeys");        // still held: nothing more
                Assert.Equal(1500, new GameSpeed(m, null).CurrentRate());
                TestHelpers.Get<ProcessMemory>(window, "memory").mProc.Process = null;
                TestHelpers.Invoke(window, "PollSpeedKeys");
                TestHelpers.Get<ProcessMemory>(window, "memory").mProc.Process = Process.GetCurrentProcess();

                // A speed that can't be set falls back to normal.
                FakeGameMemory empty = new FakeGameMemory();
                TestHelpers.Set(window, "gameSpeed", new GameSpeed(empty, new TransferInjectorTests.FakeCode(empty)));
                TestHelpers.Click(Item("3-fach"));
                Assert.True(Item("Normal").Checked);
            }
        });

        [Fact]
        public void Opponent_WhenNoneIsLoaded_SaysSo() => StaThread.Run(() =>
        {
            using (MainWindow window = Window(A3GameTests.Career()))
            {
                TestHelpers.Click(MenuItem(window, "Spieler", "Nächster Gegner"));

                Assert.Equal("A3-Trainer :: Nächster Gegner (keiner geladen)", window.Text);
            }
        });

        [Fact]
        public void HotSeat_FollowsTheTurn_AndTheMenuPicksAnotherManager() => StaThread.Run(() =>
        {
            FakeGameMemory m = A3GameEdgeTests.HotSeat();
            m.Put(A3Addresses.ManagerFirstName, System.Text.Encoding.ASCII.GetBytes("Test".PadRight(10, '\0')));
            m.Put(A3Addresses.ManagerLastName, System.Text.Encoding.ASCII.GetBytes("Trainer".PadRight(16, '\0')));
            using (MainWindow window = Window(m))
            {
                window.OnGameAttached(); // manager 3 has the turn
                Assert.Equal("A3-Trainer :: Eigener Kader: Hamburger FC", window.Text);

                var trainer = window.MainMenuStrip.Items.Cast<ToolStripMenuItem>().Single(i => i.Text == "Trainer");
                TestHelpers.Invoke(window, "ListManagers");
                string[] items = trainer.DropDownItems.Cast<ToolStripItem>().Select(i => i.Text).ToArray();
                Assert.Equal(new[] { "Manager", "", "Spieler 1: Test Trainer (1.FV München)", "Spieler 3: Zweiter (Hamburger FC)" }, items);
                Assert.True(((ToolStripMenuItem)trainer.DropDownItems[3]).Checked);

                TestHelpers.Click(trainer.DropDownItems[2]);
                Assert.Equal("A3-Trainer :: Eigener Kader: 1.FV München", window.Text);
                TestHelpers.Click(MenuItem(window, "Verein", "Eigener Verein"));
                Assert.Equal("A3-Trainer :: Verein: 1.FV München", window.Text);
                TestHelpers.Click(trainer.DropDownItems[3]);
                Assert.Equal("A3-Trainer :: Verein: Hamburger FC", window.Text);
                TestHelpers.Click(MenuItem(window, "Trainer", "Manager"));
                Assert.Equal("A3-Trainer :: Manager (Spieler 3)", window.Text);
                TestHelpers.Click(trainer.DropDownItems[2]);
                Assert.Equal("A3-Trainer :: Manager (Spieler 1)", window.Text);

                // A single manager adds no list; the next opening removes the old one.
                m.PutUInt16(A3Addresses.ManagerCount, 1);
                TestHelpers.Invoke(window, "ListManagers");
                Assert.Single(trainer.DropDownItems);
            }
        });

        [Fact]
        public void GameEvents_SwitchBetweenTheLastPageAndTheWaitingScreen() => StaThread.Run(() =>
        {
            using (MainWindow window = Window(WithOpponent()))
            {
                TestHelpers.Click(MenuItem(window, "Trainer", "Manager"));

                window.OnGameLost();
                Assert.IsType<Label>(Shown(window));
                Assert.Equal("A3-Trainer", window.Text);

                window.ShowStatus("Nicht unterstützt");
                Assert.Equal("Nicht unterstützt", Shown(window).Text);

                window.OnGameAttached();
                Assert.Same(TestHelpers.Get<PagesView>(window, "managerPages"), Shown(window));
            }
        });

        [Fact]
        public void Pages_WithoutAGameOrCareer_ShowTheWaitingScreen() => StaThread.Run(() =>
        {
            using (MainWindow detached = Window(A3GameTests.Career(), attached: false))
            {
                TestHelpers.Click(MenuItem(detached, "Verein", "Eigener Verein"));
                Assert.IsType<Label>(Shown(detached));
            }

            FakeGameMemory noCareer = A3GameTests.Career();
            noCareer.PutUInt16(A3Addresses.ManagerClubNumber, 2);
            using (MainWindow window = Window(noCareer))
            {
                TestHelpers.Click(MenuItem(window, "Verein", "Eigener Verein"));
                Assert.IsType<Label>(Shown(window));
            }
        });

        [Fact]
        public void WithoutAClub_OwnClubPagesSaySo_AndAllOthersWork() => StaThread.Run(() =>
        {
            FakeGameMemory m = A3GameTests.WithoutClub();
            A3GameTests.PutPlayer(m, 1255, 14, 10, 1, 10);
            m.PutUInt32(A3Addresses.ManagerPrivateMoney, 5000);
            using (MainWindow window = Window(m))
            {
                window.OnGameAttached();
                Label none = TestHelpers.Get<Label>(window, "withoutClub");
                Assert.Same(none, Shown(window));
                foreach (var (menu, item) in new[] { ("Verein", "Eigener Verein"), ("Spieler", "Eigener Kader"), ("Spieler", "Nächster Gegner"), ("Spieler", "Amateure") })
                {
                    TestHelpers.Click(MenuItem(window, menu, item));
                    Assert.Same(none, Shown(window));
                }

                TestHelpers.Click(MenuItem(window, "Verein", "Anderer Verein"));
                Assert.StartsWith("A3-Trainer :: Verein: ", window.Text);
                TestHelpers.Click(MenuItem(window, "Spieler", "Anderer Verein"));
                Assert.IsType<PlayerView>(Shown(window));
                foreach (string item in new[] { "Saisonende", "5-Jahres-Wertung", "Fernsehgeld" })
                {
                    TestHelpers.Click(MenuItem(window, "Verein", item));
                    Assert.IsNotType<Label>(Shown(window));
                }
                TestHelpers.Click(MenuItem(window, "Spielmechaniken", "Jugendtalente"));
                Assert.IsType<YouthTalentView>(Shown(window));

                TestHelpers.Click(MenuItem(window, "Spielmechaniken", "Favoriten und Außenseiter"));
                Assert.IsType<FavouriteView>(Shown(window));
                TestHelpers.Click(MenuItem(window, "Verein", "Lizenz"));
                Assert.IsType<LicenceView>(Shown(window));
                TestHelpers.Click(MenuItem(window, "Spielmechaniken", "Transfers der Computervereine"));
                Assert.IsType<ComputerTransfersView>(Shown(window));

                // The manager himself can be edited, his contract and the board's trust can't.
                TestHelpers.Click(MenuItem(window, "Trainer", "Manager"));
                Assert.Equal("A3-Trainer :: Manager (Spieler 1)", window.Text);
                ManagerView manager = TestHelpers.Get<ManagerView>(window, "managerView");
                Assert.Equal("Der Manager hat zurzeit keinen Verein", TestHelpers.Get<Label>(manager, "status").Text);
                Assert.False(TestHelpers.Get<GroupBox>(manager, "contract").Enabled);
                Assert.False(TestHelpers.Get<NumericUpDown>(manager, "boardTrust").Enabled);
                Assert.Equal(5000, TestHelpers.Get<NumericUpDown>(manager, "privateMoney").Value);
                TestHelpers.Get<NumericUpDown>(manager, "privateMoney").Value = 6000;
                TestHelpers.Click(TestHelpers.Get<Button>(manager, "save"));
                Assert.Equal(6000, new A3Game(m).ReadClubInfo(1).ManagerPrivateMoney);
                Assert.Equal("keiner", TestHelpers.Get<Control>(TestHelpers.Get<JobView>(window, "jobView"), "currentClub").Text);

                // A new job brings everything back.
                m.PutUInt16(A3Addresses.ManagerClubCountry, 14);
                m.PutUInt16(A3Addresses.ManagerClubNumber, 1);
                window.OnGameAttached();
                Assert.True(TestHelpers.Get<GroupBox>(manager, "contract").Enabled);
                TestHelpers.Click(MenuItem(window, "Spieler", "Eigener Kader"));
                Assert.Equal("A3-Trainer :: Eigener Kader: 1.FV München", window.Text);
            }
        });

        [Fact]
        public void HotSeat_ListsAManagerWithoutAClub() => StaThread.Run(() =>
        {
            FakeGameMemory m = A3GameEdgeTests.HotSeat();
            m.PutUInt16(A3Addresses.ManagerClubCountry, 0);
            using (MainWindow window = Window(m))
            {
                TestHelpers.Invoke(window, "ListManagers");
                var trainer = window.MainMenuStrip.Items.Cast<ToolStripMenuItem>().Single(i => i.Text == "Trainer");
                Assert.EndsWith("(ohne Verein)", trainer.DropDownItems[2].Text);
            }
        });

        [Fact]
        public void OnlineHelp_OpensTheHelpPage_OrSaysWhereItIs() => StaThread.Run(() =>
        {
            using (MainWindow window = Window(A3GameTests.Career()))
            {
                string opened = null;
                window.StartProcess = url => opened = url;
                TestHelpers.Click(MenuItem(window, "?", "Onlinehilfe"));
                Assert.Equal(MainWindow.HelpUrl, opened);

                window.StartProcess = url => throw new InvalidOperationException("kein Browser");
                TestHelpers.ExpectDialog("Hilfe", () => TestHelpers.Click(MenuItem(window, "?", "Onlinehilfe")));
            }
        });

        [Fact]
        public void Layout_ClubChoiceSitsAboveTheTabsLikeOnTheSquadPage_ViewsFitTheirTabs_SquadListNeedsNoHorizontalScrolling() => StaThread.Run(() =>
        {
            using (MainWindow window = Window(ClubSelectionTests.Clubs()))
            {
                TestHelpers.Click(MenuItem(window, "Verein", "Anderer Verein"));
                window.CreateControl();
                foreach (string name in new[] { "clubPages", "managerPages" })
                {
                    TabControl tabs = TestHelpers.Get<TabControl>(TestHelpers.Get<PagesView>(window, name), "tabs");
                    tabs.CreateControl();
                    foreach (TabPage page in tabs.TabPages)
                    {
                        // Every control of the view lies inside its tab page.
                        Control view = page.Controls[0];
                        Assert.All(view.Controls.Cast<Control>(), c => Assert.True(c.Bottom <= tabs.DisplayRectangle.Height && c.Right <= tabs.DisplayRectangle.Width, page.Text + ": " + c.Text));
                    }
                }

                // Same place and size on the club and the squad page, the tabs below.
                PlayerView squad = TestHelpers.Get<PlayerView>(window, "playerView");
                TabControl clubTabs = TestHelpers.Get<TabControl>(TestHelpers.Get<PagesView>(window, "clubPages"), "tabs");
                Assert.Equal(TestHelpers.Get<ComboBox>(squad, "countryBox").Bounds, TestHelpers.Get<ComboBox>(window, "clubCountryBox").Bounds);
                Assert.Equal(TestHelpers.Get<ComboBox>(squad, "clubBox").Bounds, TestHelpers.Get<ComboBox>(window, "clubClubBox").Bounds);
                Assert.True(TestHelpers.Get<ComboBox>(window, "clubClubBox").Bottom < clubTabs.Top);
                Assert.Equal(TestHelpers.Get<ListView>(squad, "list").Top, clubTabs.Top);

                ListView list = TestHelpers.Get<ListView>(TestHelpers.Get<PlayerView>(window, "playerView"), "list");
                int columns = list.Columns.Cast<ColumnHeader>().Sum(c => c.Width);
                Assert.True(columns + SystemInformation.VerticalScrollBarWidth <= list.ClientSize.Width,
                    $"{columns} + scroll bar > {list.ClientSize.Width}");
            }
        });

        [Fact]
        public void History_AltLeftGoesBack_OtherKeysPassOn() => StaThread.Run(() =>
        {
            using (MainWindow window = Window(WithOpponent()))
            {
                window.OnGameAttached();
                TestHelpers.Click(MenuItem(window, "?", "Hilfe"));
                Message msg = default(Message);

                Assert.True((bool)TestHelpers.Invoke(window, "ProcessCmdKey", msg, Keys.Alt | Keys.Left));
                Assert.Equal("A3-Trainer :: Eigener Kader: 1.FV München", window.Text);
                Assert.False((bool)TestHelpers.Invoke(window, "ProcessCmdKey", msg, Keys.F12));
            }
        });

        [Fact]
        public void Mechanics_AFailedInterviewTick_IsLogged_AndTheEffectsStayOn() => StaThread.Run(() =>
        {
            FakeGameMemory m = InterviewEffectsTests.WithInterview(out _);
            using (MainWindow window = Window(m))
            {
                var effects = new InterviewEffects(m, new TransferInjectorTests.FakeCode(m));
                effects.SetEnabled(true);
                TestHelpers.Set(effects, "memory", new BrokenGameMemory());
                TestHelpers.Set(window, "interviewEffects", effects);

                TestHelpers.Invoke(window, "TickMechanics");

                Assert.True(effects.Enabled);
            }
        });

        [Fact]
        public void Views_ZoomWithTheWindow_FromTheDesignedSizeUpwards() => StaThread.Run(() =>
        {
            using (MainWindow window = Window(WithOpponent()))
            {
                window.CreateControl();
                TestHelpers.Click(MenuItem(window, "Verein", "Eigener Verein"));
                var club = (PagesView)Shown(window);
                float designed = club.Font.Size;

                // Until the window has loaded, views keep their designed size.
                window.ClientSize = new Size(window.ClientSize.Width * 5 / 4, window.ClientSize.Height * 5 / 4);
                Assert.Equal(designed, club.Font.Size);

                // Once loaded, the size it has then is the minimum, and the shown view fills it.
                TestHelpers.Invoke(window, "EnableScaling");
                Assert.Equal(window.Size, window.MinimumSize);
                float loaded = club.Font.Size;
                Assert.True(loaded > designed);

                // A view shown afterwards comes in at the window's size, and grows with it.
                var manager = TestHelpers.Get<PagesView>(window, "managerPages");
                float managerDesigned = manager.Font.Size;
                TestHelpers.Click(MenuItem(window, "Trainer", "Manager"));
                Assert.True(manager.Font.Size > managerDesigned);
                window.ClientSize = new Size(window.ClientSize.Width * 5 / 4, window.ClientSize.Height * 5 / 4);
                TestHelpers.Click(MenuItem(window, "Verein", "Eigener Verein"));
                Assert.True(club.Font.Size > loaded);
            }
        });

        [Fact]
        public void FitInto_ShrinksTheWindowAndItsPages_WhereTheScreenIsSmaller() => StaThread.Run(() =>
        {
            using (MainWindow window = Window(WithOpponent()))
            {
                window.CreateControl();
                TestHelpers.Click(MenuItem(window, "Verein", "Eigener Verein"));
                TestHelpers.Invoke(window, "EnableScaling");
                var club = (PagesView)Shown(window);
                Rectangle before = window.Bounds;
                float font = club.Font.Size;

                window.FitInto(new Rectangle(0, 0, before.Width + 10, before.Height + 10));
                Assert.Equal(before, window.Bounds);

                window.Location = new Point(300, 200);
                var area = new Rectangle(0, 0, before.Width * 4 / 5, before.Height * 4 / 5);
                window.FitInto(area);
                Assert.Equal(area, window.Bounds);
                Assert.Equal(area.Size, window.MinimumSize);
                Assert.True(club.Font.Size < font);
            }
        });

        [Fact]
        public void DesignScale_IsOne_ForViewsThatScaleThemselves() => StaThread.Run(() =>
        {
            using (MainWindow window = Window(A3GameTests.Career()))
            using (var byFont = new UserControl { AutoScaleMode = AutoScaleMode.Font })
            using (var byDpi = new UserControl { AutoScaleMode = AutoScaleMode.Dpi })
            using (var fixedLayout = new UserControl { AutoScaleMode = AutoScaleMode.None })
            {
                SizeF screen = window.DesignScale(fixedLayout);   // the screen's DPI scaling, 1 at 96 dpi
                window.Scale(new SizeF(1.5f, 1.25f));
                Assert.Equal(new SizeF(1f, 1f), window.DesignScale(byFont));
                Assert.Equal(new SizeF(1f, 1f), window.DesignScale(byDpi));
                Assert.Equal(new SizeF(screen.Width * 1.5f, screen.Height * 1.25f), window.DesignScale(fixedLayout));
            }
        });
    
        [Fact]
        public void Menu_ShowsTheSeasonEnd_AndNamesANationalTeam() => StaThread.Run(() =>
        {
            using (MainWindow window = Window(WithOpponent()))
            {
                TestHelpers.Click(MenuItem(window, "Verein", "Saisonende"));
                Assert.IsType<LeagueView>(Shown(window));
                Assert.Equal("A3-Trainer :: Saisonende: Aufsteiger und Abschlusstabellen", window.Text);

                TestHelpers.Click(MenuItem(window, "Verein", "Pokale"));
                Assert.IsType<CupView>(Shown(window));
                Assert.Equal("A3-Trainer :: Pokale: Endspiele und Pokalsieger", window.Text);

                TestHelpers.Click(MenuItem(window, "Verein", "5-Jahres-Wertung"));
                Assert.IsType<RankingView>(Shown(window));
                Assert.Equal("A3-Trainer :: 5-Jahres-Wertung der Europapokale", window.Text);

                TestHelpers.Click(MenuItem(window, "Verein", "Fernsehgeld"));
                Assert.IsType<TvMoneyView>(Shown(window));
                Assert.Equal("A3-Trainer :: Fernsehgeld der Ligen", window.Text);

                TestHelpers.Click(MenuItem(window, "Verein", "Baupreise"));
                Assert.IsType<BuildingView>(Shown(window));
                Assert.Equal("A3-Trainer :: Baupreise", window.Text);

                TestHelpers.Click(MenuItem(window, "Spielmechaniken", "Jugendtalente"));
                Assert.IsType<YouthTalentView>(Shown(window));
                Assert.Equal("A3-Trainer :: Talente neuer Jugendspieler", window.Text);

                TestHelpers.Invoke(window, "OnClubChosen", A3_Trainer.Model.ClubKey.National(14));
                Assert.Equal("A3-Trainer :: Nationalmannschaft: 14", window.Text);
            }
            using (MainWindow window = Window(ClubSelectionTests.Clubs()))
            {
                TestHelpers.Invoke(window, "OnClubChosen", A3_Trainer.Model.ClubKey.National(14));
                Assert.Equal("A3-Trainer :: Nationalmannschaft: Deutschland", window.Text);
            }
        });
}
}
