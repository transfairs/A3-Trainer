using A3_Trainer.Controller;
using A3_Trainer.Model;
using A3_Trainer.View;
using AnstossTrainer.Shared;
using AnstossTrainer.Shared.Tests;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Xunit;

namespace A3_Trainer.Tests
{
    /// <summary>The finalists of the cups and the cup winners of the countries whose leagues aren't played.</summary>
    public class CupTests
    {
        private const uint GermanCup = CupCode.Cups + CupCode.CupSize;
        private static readonly uint[] Sites = { CupCode.FinalTablesSite, CupCode.DrawSite, CupCode.ChampionsLeagueSite, CupCode.UefaSite };
        private static readonly uint[] Originals = { LeagueCode.FinalTables, CupCode.Draw, CupCode.Winner, CupCode.UefaDraw };
        private static readonly byte[] Munich = { 14, 0, 1, 0 }, Hamburg = { 14, 1, 10, 0 }, Aarhus = { 13, 0, 0, 0 };
        private static readonly CupFinal ChampionsLeague = new CupFinal { Kind = CupKind.ChampionsLeague };
        private static readonly CupFinal Uefa = new CupFinal { Kind = CupKind.Uefa };
        private static readonly CupFinal German = new CupFinal { Kind = CupKind.Domestic, Country = 14 };

        private static uint Club(int number) => A3Addresses.ClubArray + (uint)(number * A3Addresses.ClubSize);

        private static byte[] Call(uint site, uint target) =>
            new byte[] { 0xE8 }.Concat(BitConverter.GetBytes(unchecked((int)(target - (site + 5))))).ToArray();

        private static uint CallTarget(IGameMemory m, uint site) => unchecked((uint)(site + 5 + BitConverter.ToInt32(m.Read(site, 5), 1)));

        // Germany as main country with München (14/1), Hamburg (14/10) and an amateur team (14/2), its cup is object 1
        // of format 2 with match 62 as final; Denmark has a simple table. Season day 100.
        private static FakeGameMemory WithCups()
        {
            FakeGameMemory m = ClubSelectionTests.Clubs();
            for (int i = 0; i < Sites.Length; i++)
            {
                m.Map(Sites[i], 5);
                m.Put(Sites[i], Call(Sites[i], Originals[i]));
            }
            m.Map(LeagueCode.MainCountry, 0x30);
            m.PutUInt16(LeagueCode.MainCountry, 14);
            m.PutUInt16(LeagueCode.SideCountryCount, 1);
            m.PutUInt16(LeagueCode.SideCountries, 9);               // without a cup
            m.Map(LeagueCode.ClubCounts, LeagueCode.CountryCount * 2);
            m.PutUInt16(LeagueCode.ClubCounts + 28, 11);
            m.Map(ManagerMoveCode.CountryKinds, A3Addresses.CountrySlots);
            m.Put(ManagerMoveCode.CountryKinds + 13, 2, 1);
            m.Map(LeagueCode.EuropeanPlaces, 0x100);
            m.Put(LeagueCode.EuropeanPlaces + 13, 8);
            m.Map(LeagueCode.SimpleTables, LeagueCode.CountryCount * LeagueCode.SimpleTableSize);
            m.Put(LeagueCode.SimpleTables + 13 * 12, 13);
            for (int number = 0; number < 11; number++)
            {
                m.Put(Club(number) + ManagerMoveCode.ClubLeague, 10);
                m.Put(Club(number) + ManagerMoveCode.ClubParent, 0xFF);
            }
            A3GameTests.PutClub(m, 2, "1.FV München (A)");
            m.Put(Club(1) + ManagerMoveCode.ClubLeague, 0);
            m.Put(Club(2) + ManagerMoveCode.ClubLeague, 2);
            m.Put(Club(2) + ManagerMoveCode.ClubParent, 1);
            m.Put(Club(10) + ManagerMoveCode.ClubLeague, 1);
            m.Put(Club(220) + ManagerMoveCode.ClubLeague, 0);
            m.Map(CupCode.CountryIndex, LeagueCode.CountryCount);
            m.Put(CupCode.CountryIndex + 14, 1);
            m.Put(CupCode.CountryIndex + 9, 77);
            m.Map(CupCode.Cups, CupCode.CupCount * CupCode.CupSize);
            m.PutUInt16(GermanCup + CupCode.CupCountry, 14);
            m.PutUInt16(GermanCup + CupCode.CupFormat, 2);
            m.PutUInt32(CupCode.FinalMatch + 2 * CupCode.FormatSize, 62);
            m.PutUInt16(CupCode.SeasonDay, 100);
            m.Map(CupCode.ChampionsLeagueFinal, CupCode.MatchSize);
            m.Map(CupCode.UefaFinal, CupCode.MatchSize);
            return m;
        }

        private static CupWishes Wishes(FakeGameMemory m) => new CupWishes(m, new TransferInjectorTests.FakeCode(m));

        private static ProcessMemory Attached()
        {
            var memory = new ProcessMemory();
            memory.mProc.Process = Process.GetCurrentProcess();
            return memory;
        }

        private static T Field<T>(object owner, string name) => TestHelpers.Get<T>(owner, name);

        [Fact]
        public void CupFinals_ListTheCups_WithTheirTeamsOnceSet()
        {
            FakeGameMemory m = WithCups();
            var game = new A3Game(m);
            List<CupFinal> finals = game.CupFinals();
            Assert.Equal(new[] { CupKind.ChampionsLeague, CupKind.Uefa, CupKind.Domestic }, finals.Select(f => f.Kind));
            Assert.Equal(14, finals[2].Country);
            Assert.All(finals, f => Assert.Null(f.Teams));

            m.PutUInt16(CupCode.SeasonDay, CupCode.FinalsDay);
            m.PutUInt16(GermanCup + CupCode.CupRound, CupCode.FinalRound);
            m.Put(GermanCup + CupCode.CupMatches + 62 * CupCode.MatchSize, Munich.Concat(Hamburg).ToArray());
            m.Put(CupCode.ChampionsLeagueFinal, Aarhus.Concat(Munich).ToArray());
            finals = game.CupFinals();
            Assert.Equal(new[] { new ClubKey(13, 0), new ClubKey(14, 1) }, finals[0].Teams);
            Assert.Null(finals[1].Teams);                           // nothing there
            Assert.Equal(new[] { new ClubKey(14, 1), new ClubKey(14, 10) }, finals[2].Teams);
            Assert.Empty(new A3Game(new FakeGameMemory()).CupFinals());
        }

        [Fact]
        public void CupClubs_LeaveAmateurTeamsOutOfEurope()
        {
            var game = new A3Game(WithCups());
            Assert.Equal(new[] { 14, 9, 13 }, game.EuropeanCountries());
            Assert.Equal(new[] { 1, 2, 10 }, game.CupClubs(14, european: false).Select(c => c.Number));
            Assert.Equal(new[] { 1, 10 }, game.CupClubs(14, european: true).Select(c => c.Number));
            Assert.Equal(new[] { 0 }, game.CupClubs(13, european: true).Select(c => c.Number));   // the others have no record
            Assert.Equal(Hamburg, game.CupTeam(new ClubKey(14, 10)));
            Assert.Null(game.CupTeam(new ClubKey(14, 90)));
        }

        [Fact]
        public void Wishes_InstallTheStubOnce_AndAreKeptThere()
        {
            FakeGameMemory m = WithCups();
            CupWishes wishes = Wishes(m);
            Assert.Null(wishes.FinalWish(German));
            Assert.Null(wishes.CupWinner(13));
            Assert.True(wishes.SetFinalWish(German, null, null));    // nothing to clear: no stub yet
            Assert.True(wishes.SetCupWinner(13, null));
            Assert.Equal(CupCode.Draw, CallTarget(m, CupCode.DrawSite));

            Assert.True(wishes.SetFinalWish(German, Munich, Hamburg));
            Assert.True(wishes.SetFinalWish(ChampionsLeague, Aarhus, Munich));
            Assert.True(wishes.SetFinalWish(Uefa, Hamburg, Aarhus));
            Assert.True(wishes.SetCupWinner(13, 5));
            uint stub = CallTarget(m, CupCode.FinalTablesSite) - CupWishes.CodeOffset;
            for (int i = 0; i < Sites.Length; i++)
                Assert.Equal(stub + CupWishes.CodeOffset + (uint)(i * CupWishes.ThunkSize), CallTarget(m, Sites[i]));

            wishes = Wishes(m);                                     // a second trainer
            Assert.Equal(new[] { new ClubKey(14, 1), new ClubKey(14, 10) }, wishes.FinalWish(German));
            Assert.Equal(new[] { new ClubKey(13, 0), new ClubKey(14, 1) }, wishes.FinalWish(ChampionsLeague));
            Assert.Equal(new[] { new ClubKey(14, 10), new ClubKey(13, 0) }, wishes.FinalWish(Uefa));
            Assert.Equal(5, wishes.CupWinner(13));
            Assert.Null(wishes.CupWinner(12));
            m.Put(CupCode.DrawSite, Call(CupCode.DrawSite, CupCode.Draw));
            Assert.Equal(stub, wishes.EnsureInstalled());           // a half-done install is finished
            Assert.NotEqual(CupCode.Draw, CallTarget(m, CupCode.DrawSite));

            Assert.True(wishes.SetFinalWish(German, null, null));
            Assert.Null(wishes.FinalWish(German));
            Assert.True(wishes.SetCupWinner(13, null));
            Assert.Null(wishes.CupWinner(13));
            Assert.False(wishes.SetFinalWish(German, Munich, null));
            Assert.False(wishes.SetFinalWish(German, Munich, Munich));
            Assert.False(wishes.SetCupWinner(0, 1));
            Assert.False(wishes.SetCupWinner(LeagueCode.CountryCount, 1));
            Assert.False(wishes.SetCupWinner(13, 8));
        }

        [Fact]
        public void Wishes_LeaveForeignCodeAlone()
        {
            FakeGameMemory m = WithCups();
            m.Put(CupCode.UefaSite, Call(CupCode.UefaSite, 0x00401000));
            Assert.False(Wishes(m).SetFinalWish(German, Munich, Hamburg));
            Assert.False(Wishes(m).SetCupWinner(13, 1));
            m.Put(CupCode.UefaSite, 0x90, 0x90, 0x90, 0x90, 0x90);
            Assert.Null(Wishes(m).EnsureInstalled());

            m = WithCups();
            Assert.Null(new CupWishes(m, new TransferInjectorTests.FakeCode(m) { Refuse = true }).EnsureInstalled());
            Assert.Null(new CupWishes(m, new TransferInjectorTests.FakeCode(m) { RefuseWrites = true }).EnsureInstalled());
        }

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate void Three(uint a, uint b, uint c);

        // The stub in this process with stand-ins for the game: functions that log their arguments (each call: number of
        // the function and up to four arguments), a Winner that also copies the first team to its target.
        private sealed class Game
        {
            internal readonly uint Stub, Cups, CountryIndex, Uefa, Winners, Match;
            private readonly uint log, count;
            private readonly LiveGameMemory memory;
            private readonly ProcessMemory process = new ProcessMemory();

            internal Game()
            {
                Assert.True(this.process.OpenProcess(Process.GetCurrentProcess().Id));
                this.memory = new LiveGameMemory(this.process);
                this.Stub = this.memory.AllocateExecutable(CupWishes.StubSize + 0x6000).Value;
                uint code = this.Stub + CupWishes.StubSize;
                this.count = code + 0x800;
                this.log = code + 0x900;
                this.CountryIndex = code + 0x1000;
                this.Uefa = code + 0x1100;
                this.Match = code + 0x1200;
                this.Winners = code + 0x1400;
                this.Cups = code + 0x2000;
                var t = new CupWishes.Targets
                {
                    FinalTables = this.Function(code, 1),
                    Draw = this.Function(code, 2),
                    Winner = this.Function(code, 3),
                    UefaDraw = this.Function(code, 4),
                    SetFlags = this.Function(code, 5),
                    NewRound = this.Function(code, 6),
                    CupWinners = this.Winners,
                    Cups = this.Cups,
                    CountryIndex = this.CountryIndex,
                    UefaFinal = this.Uefa,
                };
                this.Write(this.Stub, CupWishes.BuildStub(this.Stub, t));
            }

            // Logs {number, four arguments} at log + count * 20; changes eax, ecx and edx as a real function may.
            private uint Function(uint code, int number)
            {
                uint at = code + (uint)(number * 0x80);
                var c = new X86();
                c.Op(0x6B, 0x0D).U32(this.count).Op(20).Op(0x81, 0xC1).U32(this.log);     // imul ecx, [count], 20; add ecx, log
                c.Op(0xC7, 0x01).U32((uint)number);
                for (byte i = 1; i <= 4; i++)
                    c.Op(0x8B, 0x44, 0x24, (byte)(i * 4)).Op(0x89, 0x41, (byte)(i * 4));  // mov eax, [esp+4i]; mov [ecx+4i], eax
                c.Op(0xFF, 0x05).U32(this.count).Op(0x83, 0xCA, 0xFF, 0xC3);              // inc [count]; or edx, -1; ret
                this.Write(at, c.Build());
                return at;
            }

            internal void Write(uint address, params byte[] bytes) => this.memory.Write(address, bytes);
            internal byte[] Read(uint address, int length) => this.memory.Read(address, length);

            internal void Run(int thunk, uint a, uint b, uint c) =>
                Marshal.GetDelegateForFunctionPointer<Three>(new IntPtr(this.Stub + CupWishes.CodeOffset + (uint)(thunk * CupWishes.ThunkSize)))(a, b, c);

            /// <summary>The calls so far as "number:arguments".</summary>
            internal string[] Calls(int arguments)
            {
                int calls = BitConverter.ToInt32(this.Read(this.count, 4), 0);
                return Enumerable.Range(0, calls).Select(i =>
                {
                    byte[] entry = this.Read(this.log + (uint)(i * 20), 20);
                    uint[] values = Enumerable.Range(0, 5).Select(n => BitConverter.ToUInt32(entry, n * 4)).ToArray();
                    return values[0] + ":" + string.Join(",", values.Skip(1).Take(values[0] == 5 ? 4 : arguments).Select(v => v.ToString("X")));
                }).ToArray();
            }
        }

        [Fact]
        public void SeasonEndThunk_SetsTheWishedWinners_AndClearsAllWishes()
        {
            var game = new Game();
            game.Write(game.Winners + 13 * 12, 2);
            game.Write(game.Winners + 12 * 12, 3);
            game.Write(game.Stub + CupWishes.WinnerOffset + 13, 7);
            game.Write(game.Stub + CupWishes.UefaOffset, Munich);
            game.Write(game.Stub + CupWishes.DomesticOffset + 116 * 8, Munich.Concat(Hamburg).ToArray());

            game.Run(0, 1, 0, 0);                                   // the first season's tables: the wishes wait
            Assert.Equal(2, game.Read(game.Winners + 13 * 12, 1)[0]);
            Assert.Equal(7, game.Read(game.Stub + CupWishes.WinnerOffset + 13, 1)[0]);
            game.Run(0, 0, 0, 0);

            Assert.Equal(new[] { "1:1", "1:0" }, game.Calls(1));
            Assert.Equal(7, game.Read(game.Winners + 13 * 12, 1)[0]);
            Assert.Equal(3, game.Read(game.Winners + 12 * 12, 1)[0]);
            Assert.All(game.Read(game.Stub + CupWishes.ChampionsLeagueOffset, CupWishes.WinnerOffset - CupWishes.ChampionsLeagueOffset), b => Assert.Equal(0, b));
            Assert.All(game.Read(game.Stub + CupWishes.WinnerOffset, LeagueCode.CountryCount), b => Assert.Equal(0xFF, b));
            Assert.Equal(0, game.Read(game.Stub + CupWishes.WinnerOffset + LeagueCode.CountryCount, 1)[0]);
        }

        [Fact]
        public void DomesticThunk_PutsTheWishedClubsInTheFinal_OfTheirCupOnly()
        {
            var game = new Game();
            byte[] others = { 14, 0, 5, 0, 14, 2, 6, 1 };
            game.Write(game.CountryIndex + 14, 1);
            game.Write(game.CountryIndex + 16, 2);
            uint german = game.Cups + CupCode.CupSize + CupCode.CupMatches + 62 * CupCode.MatchSize;
            uint english = game.Cups + 2 * CupCode.CupSize + CupCode.CupMatches;
            game.Write(german, others);
            game.Write(english, others);
            game.Write(game.Stub + CupWishes.DomesticOffset + 14 * 8, Munich.Concat(Hamburg).ToArray());

            game.Run(1, german, 0xABCD0004, 1);                     // a semi-final
            game.Run(1, english, 2, 1);
            Assert.Equal(others, game.Read(german, 8));
            Assert.Equal(others, game.Read(english, 8));
            Assert.Equal(2, game.Calls(0).Length);

            game.Run(1, german, 0xABCD0002, 1);
            Assert.Equal(Munich.Concat(Hamburg), game.Read(german, 8));
            Assert.Equal(new[] { "5:E,5,0,8000", "5:E,106,0,8000", "5:E,1,8000,0", "5:E,A,8000,0", $"2:{german:X},ABCD0002,1" }, game.Calls(3).Skip(2));
        }

        [Fact]
        public void ChampionsLeagueThunk_OverwritesBothTeams_IfWished()
        {
            var game = new Game();
            byte[] others = { 28, 0, 5, 0, 63, 0, 6, 0 };
            game.Write(game.Match, others);
            game.Run(2, 0x1234, game.Match + 4, 0);
            Assert.Equal(others, game.Read(game.Match, 8));
            game.Write(game.Stub + CupWishes.ChampionsLeagueOffset, Munich.Concat(Aarhus).ToArray());
            game.Run(2, 0x1234, game.Match + 4, 0);
            Assert.Equal(Munich.Concat(Aarhus), game.Read(game.Match, 8));
            Assert.Equal(new[] { $"3:1234,{game.Match + 4:X}", $"3:1234,{game.Match + 4:X}" }, game.Calls(2));
        }

        [Fact]
        public void UefaThunk_PreparesTheWishedClubs_ForTheFinalOnly()
        {
            var game = new Game();
            byte[] others = { 28, 0, 5, 0, 63, 0, 6, 0 };
            game.Write(game.Uefa, others);
            game.Run(3, game.Uefa, 2, 0);                           // no wish
            Assert.Equal(others, game.Read(game.Uefa, 8));
            game.Write(game.Stub + CupWishes.UefaOffset, Munich.Concat(Aarhus).ToArray());
            game.Run(3, game.Uefa - CupCode.MatchSize, 4, 0);       // the semi-finals
            game.Run(3, game.Uefa, 2, 0);
            Assert.Equal(Munich.Concat(Aarhus), game.Read(game.Uefa, 8));
            Assert.Equal(new[] { "5:1C,5,0,4000", "5:3F,6,0,4000", "5:E,1,4000,0", "5:D,0,4000,0" }, game.Calls(3).Skip(2).Take(4));
            Assert.Equal(new[] { $"6:{game.Uefa:X}", $"6:{game.Uefa + 4:X}", $"4:{game.Uefa:X}" }, game.Calls(1).Skip(6));
        }

        [Fact]
        public void CupView_SavesFinalistsAndWinner_AndShowsThemAgain() => StaThread.Run(() =>
        {
            FakeGameMemory m = WithCups();
            using (var view = new CupView(Attached(), new A3Game(m)) { Wishes = Wishes(m) })
            {
                view.RefreshValues();
                ComboBox cup = Field<ComboBox>(view, "competition");
                CheckBox fix = Field<CheckBox>(view, "fix");
                object first = Field<object>(view, "first"), second = Field<object>(view, "second");
                ComboBox Box(object finalist, string name) => (ComboBox)finalist.GetType().GetProperty(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(finalist);
                Assert.Equal(new[] { "EU-Meisterpokal", "EU-Vereinspokal", "Pokal Deutschland" }, cup.Items.Cast<object>().Select(i => i.ToString()));
                Assert.False(fix.Checked);
                Assert.False(Box(first, "Club").Enabled);

                cup.SelectedIndex = 2;
                fix.Checked = true;
                Assert.False(Box(first, "Country").Enabled);        // only Germany
                Assert.True(Box(first, "Club").Enabled);
                Box(first, "Club").SelectedIndex = 2;
                Box(second, "Club").SelectedIndex = 2;
                TestHelpers.Click(Field<Button>(view, "save"));
                Assert.Equal("Zwei verschiedene Vereine wählen", Field<Label>(view, "status").Text);
                Box(second, "Club").SelectedIndex = 0;
                ComboBox winner = Field<ComboBox>(view, "winner");
                Assert.Equal("vom Spiel ausgelost", winner.Text);
                winner.SelectedItem = winner.Items.OfType<ClubChoice>().Single(c => c.Text == "Aarhus IL");
                TestHelpers.Click(Field<Button>(view, "save"));
                Assert.StartsWith("Gespeichert", Field<Label>(view, "status").Text);
                CupWishes wishes = Wishes(m);
                Assert.Equal(0, wishes.CupWinner(13));
                Assert.Equal(2, wishes.FinalWish(German).Distinct().Count());

                view.RefreshValues();
                Assert.Equal(2, cup.SelectedIndex);
                Assert.True(fix.Checked);
                Assert.Equal(wishes.FinalWish(German)[0], ((ClubChoice)Box(first, "Club").SelectedItem).Club);
                Assert.Equal("Aarhus IL", winner.Text);

                // The same club can't play both European finals.
                cup.SelectedIndex = 0;
                fix.Checked = true;
                Box(second, "Country").SelectedItem = Box(second, "Country").Items.Cast<ClubChoice>().Single(c => c.Text == "Dänemark" || c.Club.Country == 13);
                Box(first, "Country").SelectedItem = Box(first, "Country").Items.Cast<ClubChoice>().Single(c => c.Club.Country == 14);
                TestHelpers.Click(Field<Button>(view, "save"));
                Assert.StartsWith("Gespeichert", Field<Label>(view, "status").Text);
                cup.SelectedIndex = 1;
                fix.Checked = true;
                Box(second, "Country").SelectedItem = Box(second, "Country").Items.Cast<ClubChoice>().Single(c => c.Club.Country == 13);
                Box(first, "Country").SelectedItem = Box(first, "Country").Items.Cast<ClubChoice>().Single(c => c.Club.Country == 14);
                TestHelpers.Click(Field<Button>(view, "save"));
                Assert.Equal("Ein Verein steht schon im Finale: EU-Meisterpokal", Field<Label>(view, "status").Text);

                cup.SelectedIndex = 2;
                fix.Checked = false;
                TestHelpers.Click(Field<Button>(view, "save"));
                Assert.Null(wishes.FinalWish(German));
            }
        });

        [Fact]
        public void CupView_ShowsAFinalThatIsSet_AndCannotChangeIt() => StaThread.Run(() =>
        {
            FakeGameMemory m = WithCups();
            m.PutUInt16(CupCode.SeasonDay, CupCode.FinalsDay);
            m.Put(CupCode.ChampionsLeagueFinal, Hamburg.Concat(Munich).ToArray());
            using (var view = new CupView(Attached(), new A3Game(m)) { Wishes = Wishes(m) })
            {
                view.RefreshValues();
                Assert.False(Field<CheckBox>(view, "fix").Enabled);
                Assert.Contains("1.FV München", Field<Label>(view, "finalNote").Text);
                TestHelpers.Click(Field<Button>(view, "save"));
                Assert.StartsWith("Gespeichert", Field<Label>(view, "status").Text);
                Assert.Null(Wishes(m).FinalWish(ChampionsLeague));
            }
        });

        [Fact]
        public void CupView_WithNothingChosen_ListsNoClubs() => StaThread.Run(() =>
        {
            FakeGameMemory m = WithCups();
            using (var view = new CupView(Attached(), new A3Game(m)) { Wishes = Wishes(m) })
            {
                view.RefreshValues();
                object first = Field<object>(view, "first");
                ComboBox Box(string name) => (ComboBox)first.GetType().GetProperty(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(first);
                Assert.NotEmpty(Box("Club").Items);
                Box("Country").SelectedIndex = -1;
                Assert.Empty(Box("Club").Items);
                Field<CheckBox>(view, "fix").Checked = true;
                TestHelpers.Click(Field<Button>(view, "save"));
                Assert.Equal("Zwei verschiedene Vereine wählen", Field<Label>(view, "status").Text);

                Field<ComboBox>(view, "winnerCountry").SelectedIndex = -1;
                Assert.Empty(Field<ComboBox>(view, "winner").Items);
                Field<ComboBox>(view, "competition").SelectedIndex = -1;
                TestHelpers.Click(Field<Button>(view, "save"));
                Assert.StartsWith("Gespeichert", Field<Label>(view, "status").Text);
                CupWishes wishes = Wishes(m);
                Assert.Null(wishes.FinalWish(ChampionsLeague));
                Assert.Null(wishes.CupWinner(13));
            }
        });

        [Fact]
        public void CupView_WithoutAGame_IsEmpty_AndReportsFailures() => StaThread.Run(() =>
        {
            FakeGameMemory m = WithCups();
            using (var view = new CupView(new ProcessMemory(), new A3Game(m)) { Wishes = Wishes(m) })
            {
                view.RefreshValues();
                Assert.False(Field<Button>(view, "save").Enabled);
                Assert.Empty(Field<ComboBox>(view, "competition").Items);
                Assert.Equal("Kein Spiel verbunden", Field<Label>(view, "status").Text);
            }
            using (var view = new CupView(Attached(), new A3Game(m)) { Wishes = new CupWishes(m, new TransferInjectorTests.FakeCode(m) { Refuse = true }) })
            {
                view.RefreshValues();
                Field<ComboBox>(view, "competition").SelectedIndex = 2;
                Field<CheckBox>(view, "fix").Checked = true;
                TestHelpers.Click(Field<Button>(view, "save"));
                Assert.Equal("Ließ sich im Spiel nicht einrichten", Field<Label>(view, "status").Text);
            }
            using (var view = new CupView(Attached(), new A3Game(m)))   // the wishes can't be used
            {
                view.RefreshValues();
                Assert.False(Field<Button>(view, "save").Enabled);
                TestHelpers.Click(Field<Button>(view, "save"));
                Assert.Equal("", Field<Label>(view, "status").Text);
            }
            var readOnly = new ReadOnlyGameMemory(m);
            using (var view = new CupView(Attached(), new A3Game(m)) { Wishes = new CupWishes(readOnly, new TransferInjectorTests.FakeCode(m)) })
            {
                view.RefreshValues();
                Field<ComboBox>(view, "competition").SelectedIndex = 2;
                Field<CheckBox>(view, "fix").Checked = true;
                TestHelpers.Click(Field<Button>(view, "save"));
                Assert.Equal("Fehler beim Speichern", Field<Label>(view, "status").Text);
            }
        });
    }
}
