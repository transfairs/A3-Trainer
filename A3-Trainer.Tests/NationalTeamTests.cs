using A3_Trainer.Controller;
using A3_Trainer.Model;
using A3_Trainer.View;
using AnstossTrainer.Shared;
using AnstossTrainer.Shared.Tests;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows.Forms;
using Xunit;

namespace A3_Trainer.Tests
{
    /// <summary>National teams: their squad lists, and showing them on the player page like a club.</summary>
    public class NationalTeamTests
    {
        private static uint Record(int index) => A3Addresses.PlayerArray + (uint)(index * A3Addresses.PlayerSize);

        internal static uint National(int country) => A3Addresses.NationalArray + (uint)(country * A3Addresses.NationalSize);

        // The clubs of ClubSelectionTests plus a German national team of two players (one of Munich, one of Hamburg).
        internal static FakeGameMemory WithNationalTeam()
        {
            FakeGameMemory m = ClubSelectionTests.Clubs();
            PutSquad(m, 14, 1041, 1255);
            return m;
        }

        internal static void PutSquad(FakeGameMemory m, int country, params int[] players)
        {
            uint record = National(country);
            m.Map(record, A3Addresses.NationalSize);
            m.PutUInt32(record, A3Addresses.ClubVtable);
            m.PutUInt16(record + A3Addresses.SquadCount, players.Length);
            for (int i = 0; i < players.Length; i++)
                m.PutUInt16(record + A3Addresses.SquadPlayers + (uint)(i * 2), players[i]);
        }

        [Fact]
        public void NationalSquad_ComesFromTheTeamsList()
        {
            FakeGameMemory m = WithNationalTeam();
            var game = new A3Game(m);

            Assert.Equal(new[] { 1041, 1255 }, game.NationalSquad(14));
            Assert.Equal(new[] { ClubKey.National(14) }, game.ReadNationalTeams());
            Assert.Equal(new[] { 1041, 1255 }, game.ReadPlayers(ClubKey.National(14)).Select(p => p.Index).OrderBy(i => i));
            Assert.Equal("Nationalmannschaft", game.ClubName(ClubKey.National(14)));
            Assert.Null(game.ClubAddress(ClubKey.National(14)));

            // Condition for the whole national team, as for a club; a club mate outside it stays.
            int other = m.GetUInt16(Record(1039) + RecordOffset.Condition);
            Assert.Equal(2, game.SetTeamFitness(ClubKey.National(14), 8800, null));
            Assert.Equal(8800, m.GetUInt16(Record(1255) + RecordOffset.Condition));
            Assert.Equal(8800, m.GetUInt16(Record(1041) + RecordOffset.Condition));
            Assert.Equal(other, m.GetUInt16(Record(1039) + RecordOffset.Condition));
        }

        [Fact]
        public void NationalAddress_NeedsAVtableAndAPlausibleSquad()
        {
            FakeGameMemory m = WithNationalTeam();
            var game = new A3Game(m);
            Assert.Null(game.NationalAddress(-1));
            Assert.Null(game.NationalAddress(A3Addresses.NationalCount));
            Assert.Null(game.NationalAddress(13));
            Assert.Equal("", game.ClubName(ClubKey.National(13)));
            Assert.Empty(game.NationalSquad(13));

            m.PutUInt16(National(14) + A3Addresses.SquadCount, A3Addresses.MaxNationalSquad + 1);
            Assert.Null(game.NationalAddress(14));
            m.PutUInt16(National(14) + A3Addresses.SquadCount, 2);
            m.PutUInt32(National(14), 0);
            Assert.Null(game.NationalAddress(14));
            Assert.True(ClubKey.National(14).IsNational);
            Assert.False(new ClubKey(14, 1).IsNational);
        }

        [Fact]
        public void PlayerPage_OffersTheNationalTeamFirst_ButNotAsATransferTarget() => StaThread.Run(() =>
        {
            var memory = new ProcessMemory();
            memory.mProc.Process = Process.GetCurrentProcess();
            using (var view = new PlayerView(memory, new A3Game(WithNationalTeam())))
            {
                _ = TestHelpers.Get<ListView>(view, "list").Handle;
                view.ShowClub(ClubKey.National(14));

                ComboBox clubs = TestHelpers.Get<ComboBox>(view, "clubBox");
                Assert.Equal(new[] { "Nationalmannschaft", "1.FV München", "Hamburger FC" }, clubs.Items.Cast<object>().Select(i => i.ToString()));
                Assert.Equal("Nationalmannschaft", clubs.Text);
                Assert.Equal(new[] { 1041, 1255 }.OrderBy(i => i),
                    TestHelpers.Get<ListView>(view, "list").Items.Cast<ListViewItem>().Select(i => ((Player)i.Tag).Index).OrderBy(i => i));
                Assert.DoesNotContain("Nationalmannschaft", TestHelpers.Get<ComboBox>(view, "transferClub").Items.Cast<object>().Select(i => i.ToString()));
            }
        });
    }
}
