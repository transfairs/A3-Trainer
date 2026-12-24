using A3_Trainer.Controller;
using A3_Trainer.Model;
using A3_Trainer.View;
using AnstossTrainer.Shared;
using AnstossTrainer.Shared.Tests;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows.Forms;
using Xunit;

namespace A3_Trainer.Tests
{
    /// <summary>Reading and editing the league TV money.</summary>
    public class TvMoneyTests
    {
        private const uint Copy = 0x07100000;
        private static readonly int[] GameFactors = { 800, 500, 90, 90, 90, 90, 600, 200, 50, 20, 400, 120, 1000, 120, 1000, 120, 200, 400, 100, 100, 100, 200, 500 };

        private static uint Club(int number) => A3Addresses.ClubArray + (uint)(number * A3Addresses.ClubSize);
        private static uint Factor(int slot) => A3Addresses.TvMoneyFactors + (uint)(slot * 4);

        // Germany as main country with München (14/1, top league, loaded) and Hamburg (14/10, second league), England
        // (clubs from 300) as side country, Italy (clubs from 400) not played. Every club has last season's money.
        internal static FakeGameMemory WithTvMoney()
        {
            FakeGameMemory m = ClubSelectionTests.Clubs();
            m.Map(A3Addresses.TvMoneyFactors, A3Addresses.TvMoneySlots * 4);
            for (int slot = 0; slot < GameFactors.Length; slot++)
                m.PutUInt32(Factor(slot), (uint)GameFactors[slot]);
            m.Map(A3Addresses.TvMoneyUnit, 4);
            m.PutUInt32(A3Addresses.TvMoneyUnit, 10000);
            m.Map(LeagueCode.MainCountry, 0x30);
            m.PutUInt16(LeagueCode.MainCountry, 14);
            m.PutUInt16(LeagueCode.SideCountryCount, 1);
            m.PutUInt16(LeagueCode.SideCountries, 16);
            m.Map(LeagueCode.ClubCounts, LeagueCode.CountryCount * 2);
            m.PutUInt16(LeagueCode.ClubCounts + 14 * 2, 11);
            m.PutUInt16(LeagueCode.ClubCounts + 16 * 2, 1);
            m.PutUInt16(LeagueCode.ClubCounts + 28 * 2, 1);
            m.PutUInt16(A3Addresses.ClubIndexTable + 16 * 2, 300);
            m.PutUInt16(A3Addresses.ClubIndexTable + 28 * 2, 400);
            A3GameTests.PutClub(m, 300, "Arsenal Town");
            A3GameTests.PutClub(m, 400, "AC Torino");
            for (int number = 0; number <= 10; number++)
                m.Put(Club(number) + ManagerMoveCode.ClubLeague, 10);
            m.Put(Club(1) + ManagerMoveCode.ClubLeague, 0);
            m.Put(Club(10) + ManagerMoveCode.ClubLeague, 1);
            foreach (int number in new[] { 1, 10, 300, 400 })
            {
                m.PutUInt32(Club(number) + A3Addresses.ClubTvMoneyPlan, 1234);
                m.PutUInt32(Club(number) + A3Addresses.ClubTvMoney, 1234);
            }
            m.Map(A3Addresses.ClubCache, A3Addresses.ClubCacheSlots * A3Addresses.ClubCacheEntrySize);
            m.Put(A3Addresses.ClubCache, 1, 14, 1);
            m.PutUInt32(A3Addresses.ClubCache + A3Addresses.ClubCacheObject, Copy);
            m.Map(Copy, 0x300);
            return m;
        }

        private static ProcessMemory Attached()
        {
            var memory = new ProcessMemory();
            memory.mProc.Process = Process.GetCurrentProcess();
            return memory;
        }

        private static T Field<T>(object owner, string name) => TestHelpers.Get<T>(owner, name);

        private static int Int(FakeGameMemory m, uint address) => BitConverter.ToInt32(m.Read(address, 4), 0);

        private static uint CopyField(int recordOffset) => Copy - (uint)A3Addresses.ClubCopyFinanceShift + (uint)recordOffset;

        [Fact]
        public void ReadTvMoney_ListsEveryLeagueOfTheTable_WithItsFactor()
        {
            var game = new A3Game(WithTvMoney());
            List<TvLeague> leagues = game.ReadTvMoney();

            Assert.Equal(22, leagues.Count);
            Assert.Equal(Enumerable.Range(0, 22), leagues.Select(l => l.Slot));
            Assert.Equal(GameFactors.Take(22), leagues.Select(l => l.Factor));
            Assert.Equal(new object[] { 14, 0, "1. Bundesliga" }, new object[] { leagues[0].Country, leagues[0].Level, leagues[0].Name });
            Assert.Equal(new object[] { 14, 5, "Regionalliga West/Südwest" }, new object[] { leagues[5].Country, leagues[5].Level, leagues[5].Name });
            Assert.Equal(new object[] { 16, 3, "Division Three" }, new object[] { leagues[9].Country, leagues[9].Level, leagues[9].Name });
            Assert.Equal(new object[] { 67, 0, "1. Liga" }, new object[] { leagues[21].Country, leagues[21].Level, leagues[21].Name });
            Assert.Equal(10000, game.TvMoneyUnit());

            Assert.Empty(new A3Game(new FakeGameMemory()).ReadTvMoney());
            Assert.Equal(0, new A3Game(new FakeGameMemory()).TvMoneyUnit());
        }

        [Fact]
        public void SaveTvMoney_WritesTheChangedFactors_AndLeavesTheRunningSeason()
        {
            FakeGameMemory m = WithTvMoney();
            var game = new A3Game(m);
            List<TvLeague> original = game.ReadTvMoney();
            List<TvLeague> edited = original.ConvertAll(l => l.Clone());
            edited[0].Factor = 1500;
            // Meanwhile something else sets the second league; the trainer keeps that.
            m.PutUInt32(Factor(1), 550);

            game.SaveTvMoney(original, edited, runningSeason: false);

            Assert.Equal(1500, Int(m, Factor(0)));
            Assert.Equal(550, Int(m, Factor(1)));
            Assert.Equal(1234, Int(m, Club(1) + A3Addresses.ClubTvMoney));
            Assert.Equal(0, Int(m, CopyField(A3Addresses.ClubTvMoney)));
        }

        [Fact]
        public void SaveTvMoney_InTheRunningSeason_GivesTheClubsOfThePlayedLeaguesTheirAmount()
        {
            FakeGameMemory m = WithTvMoney();
            var game = new A3Game(m);
            List<TvLeague> original = game.ReadTvMoney();
            List<TvLeague> edited = original.ConvertAll(l => l.Clone());
            edited[0].Factor = 1500;

            game.SaveTvMoney(original, edited, runningSeason: true);

            foreach (int offset in new[] { A3Addresses.ClubTvMoneyPlan, A3Addresses.ClubTvMoney })
            {
                Assert.Equal(15000000, Int(m, Club(1) + (uint)offset));        // München: record and loaded copy
                Assert.Equal(15000000, Int(m, CopyField(offset)));
                Assert.Equal(5000000, Int(m, Club(10) + (uint)offset));        // Hamburg: the second league's amount
                Assert.Equal(6000000, Int(m, Club(300) + (uint)offset));       // England's top league
                Assert.Equal(1234, Int(m, Club(400) + (uint)offset));          // Italy isn't played
            }
            Assert.Equal(0, Int(m, Club(2) + A3Addresses.ClubTvMoney));          // in no league
        }

        [Fact]
        public void SaveTvMoney_InTheRunningSeason_SkipsSideCountriesOutsideTheCountryTable()
        {
            FakeGameMemory m = WithTvMoney();
            m.PutUInt16(LeagueCode.SideCountryCount, 3);
            m.PutUInt16(LeagueCode.SideCountries + 2, 0);
            m.PutUInt16(LeagueCode.SideCountries + 4, (ushort)LeagueCode.CountryCount);
            var game = new A3Game(m);
            List<TvLeague> original = game.ReadTvMoney();

            game.SaveTvMoney(original, original.ConvertAll(l => l.Clone()), runningSeason: true);

            Assert.Equal(8000000, Int(m, Club(1) + A3Addresses.ClubTvMoney));
            Assert.Equal(6000000, Int(m, Club(300) + A3Addresses.ClubTvMoney));
        }

        [Fact]
        public void TvMoneyView_ShowsTheLeagues_EditsSaves_AndSetsThemAgainAfterARestart() => StaThread.Run(() =>
        {
            FakeGameMemory m = WithTvMoney();
            using (var view = new TvMoneyView(Attached(), new A3Game(m)))
            {
                view.RefreshValues();
                ListView list = Field<ListView>(view, "list");
                Assert.Equal(22, list.Items.Count);
                Assert.Equal(new[] { "Deutschland", "1. Bundesliga", "8.000.000" }, list.Items[0].SubItems.Cast<ListViewItem.ListViewSubItem>().Select(s => s.Text));
                Assert.Equal("Land 16", list.Items[6].SubItems[0].Text);
                Assert.Equal("Deutschland: 1. Bundesliga", Field<Label>(view, "league").Text);
                NumericUpDown money = Field<NumericUpDown>(view, "money");
                Assert.Equal(8000000, money.Value);
                Assert.Equal(10000, money.Increment);

                list.Items[0].Selected = false;
                list.Items[1].Selected = true;
                TestHelpers.Invoke(view, "ShowSelected");
                Assert.Equal("Deutschland: 2. Bundesliga", Field<Label>(view, "league").Text);
                money.Value = 6500000;
                Assert.Equal("6.500.000", list.Items[1].SubItems[2].Text);
                Field<CheckBox>(view, "runningSeason").Checked = true;

                TestHelpers.Click(Field<Button>(view, "save"));

                Assert.Equal("Gespeichert", Field<Label>(view, "status").Text);
                Assert.Equal(650, Int(m, Factor(1)));
                Assert.Equal(6500000, Int(m, Club(10) + A3Addresses.ClubTvMoney));
                Assert.True(list.Items[1].Selected);
                Assert.Equal("6.500.000", list.Items[1].SubItems[2].Text);

                // The game restarts with its own table; the trainer sets the saved amount again.
                m.PutUInt32(Factor(1), 500);
                view.Reapply();
                Assert.Equal(650, Int(m, Factor(1)));
                Assert.Equal(800, Int(m, Factor(0)));
            }
        });

        [Fact]
        public void TvMoneyView_WithoutAGame_IsEmpty_AndReportsFailures() => StaThread.Run(() =>
        {
            using (var view = new TvMoneyView(new ProcessMemory(), new A3Game(WithTvMoney())))
            {
                view.RefreshValues();
                Assert.Empty(Field<ListView>(view, "list").Items);
                Assert.False(Field<Button>(view, "save").Enabled);
                Assert.False(Field<NumericUpDown>(view, "money").Enabled);
                Assert.Equal("Kein Spiel verbunden", Field<Label>(view, "status").Text);
                view.Reapply();   // nothing saved, nothing to set
            }
            FakeGameMemory m = WithTvMoney();
            var readOnly = new ReadOnlyGameMemory(m);
            using (var view = new TvMoneyView(Attached(), new A3Game(readOnly)))
            {
                view.RefreshValues();
                Field<NumericUpDown>(view, "money").Value = 9000000;
                TestHelpers.Click(Field<Button>(view, "save"));
                Assert.Equal("Fehler beim Speichern", Field<Label>(view, "status").Text);
                TestHelpers.Set(view, "saved", new List<TvLeague> { new TvLeague { Slot = 0, Factor = 900 } });
                view.Reapply();   // logged, not thrown
                Assert.Equal(800, Int(m, Factor(0)));
            }
        });
    }
}
