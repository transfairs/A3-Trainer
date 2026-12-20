using A3_Trainer.Controller;
using A3_Trainer.Model;
using A3_Trainer.View;
using AnstossTrainer.Shared;
using AnstossTrainer.Shared.Tests;
using System;
using System.Diagnostics;
using System.Linq;
using System.Windows.Forms;
using Xunit;

namespace A3_Trainer.Tests
{
    /// <summary>New players: a free record, the copied and reset template, the squad list, and the "Neu" tab.</summary>
    public class NewPlayerTests
    {
        private static uint Record(int index) => A3Addresses.PlayerArray + (uint)(index * A3Addresses.PlayerSize);

        private static uint Club(int number) => A3Addresses.ClubArray + (uint)(number * A3Addresses.ClubSize);

        // The clubs of ClubSelectionTests with a name pool, and the squad lists the records hold.
        private static FakeGameMemory Game()
        {
            FakeGameMemory m = A3GameTests.WithNamePool(ClubSelectionTests.Clubs());
            PutList(m, 1, 1039, 1041);
            PutList(m, 10, 1255);
            return m;
        }

        private static void PutList(FakeGameMemory m, int club, params int[] players)
        {
            m.PutUInt16(Club(club) + A3Addresses.SquadCount, players.Length);
            for (int i = 0; i < players.Length; i++)
                m.PutUInt16(Club(club) + A3Addresses.SquadPlayers + (uint)(i * 2), players[i]);
        }

        // The game has loaded the club (own club or next opponent).
        private static void Load(FakeGameMemory m, int country, int number)
        {
            m.Map(A3Addresses.ClubCache, A3Addresses.ClubCacheSlots * A3Addresses.ClubCacheEntrySize);
            m.Put(A3Addresses.ClubCache, 1, (byte)country, (byte)number);
            m.PutUInt32(A3Addresses.ClubCache + A3Addresses.ClubCacheObject, 0x0A6BFB8);
        }

        private static Player Template(A3Game game, ClubKey club, int index) => game.ReadPlayers(club).Single(p => p.Index == index);

        [Fact]
        public void FreePlayerSlot_TakesTheFirstAfterTheLastUsed_ThenAnyFreeOne()
        {
            FakeGameMemory m = Game();
            var game = new A3Game(m);
            Assert.Equal(9701, game.FreePlayerSlot());

            A3GameTests.PutPlayer(m, A3Addresses.PlayerSlots - 1, 14, 1, 1, 10);
            Assert.Equal(1, game.FreePlayerSlot());

            byte[] all = new byte[A3Addresses.PlayerSlots * A3Addresses.PlayerSize];
            for (int index = 0; index < A3Addresses.PlayerSlots; index++)
                all[index * A3Addresses.PlayerSize + RecordOffset.Used] = 1;
            m.Put(A3Addresses.PlayerArray, all);
            Assert.Null(game.FreePlayerSlot());

            Assert.Null(new A3Game(new FakeGameMemory()).FreePlayerSlot());
        }

        [Fact]
        public void CreatePlayer_CopiesTheTemplate_IntoAFreeRecordAndTheSquadList()
        {
            FakeGameMemory m = Game();
            var game = new A3Game(m);
            var hamburg = new ClubKey(14, 10);

            NewPlayer created = game.CreatePlayer(Template(game, hamburg, 1255), hamburg, " Oliver ", "Neumann", 18);

            Assert.Equal(9701, created.Index);
            Assert.Equal(hamburg, created.PlacedIn);
            Assert.False(created.NeedsTransfer);
            Assert.Equal(new[] { 1255, 9701 }, game.SquadList(hamburg));
            Player player = Template(game, hamburg, 9701);
            Assert.Equal("Oliver", player.FirstName);
            Assert.Equal("Neumann", player.LastName);
            Assert.Equal(1999 - 18, m.GetUInt16(Record(9701) + RecordOffset.BirthYear));
            Assert.Equal(m.Read(Record(1255) + RecordOffset.Strength, 1), m.Read(Record(9701) + RecordOffset.Strength, 1));
            Assert.Equal(9701, m.GetUInt16(Record(9701) + RecordOffset.Index));
        }

        [Fact]
        public void CreatePlayer_ForALoadedClub_PutsHimIntoAnotherClubOfTheCountry()
        {
            FakeGameMemory m = Game();
            Load(m, 14, 1);
            var game = new A3Game(m);
            var munich = new ClubKey(14, 1);

            NewPlayer created = game.CreatePlayer(Template(game, munich, 1041), munich, "Probe", "Zugang", 20);

            Assert.Equal(new ClubKey(14, 10), created.PlacedIn);
            Assert.True(created.NeedsTransfer);
            Assert.Equal(new[] { 1039, 1041 }, game.SquadList(munich));
            Assert.Equal(new[] { 1255, created.Index }, game.SquadList(new ClubKey(14, 10)));
            Assert.Equal(new byte[] { 14, 10 }, m.Read(Record(created.Index) + RecordOffset.ClubCountry, 2));
        }

        [Fact]
        public void CreatePlayer_NeedsAClubWithRoom()
        {
            FakeGameMemory m = Game();
            var game = new A3Game(m);
            var hamburg = new ClubKey(14, 10);
            Player template = Template(game, hamburg, 1255);

            Assert.Null(game.CreatePlayer(template, ClubKey.National(14), "A", "B", 20));
            Assert.Null(game.CreatePlayer(template, new ClubKey(14, 77), "A", "B", 20));
            PutList(m, 10, Enumerable.Range(2000, A3Game.MaxSquad).ToArray());
            Assert.Null(game.CreatePlayer(template, hamburg, "A", "B", 20));

            // A loaded club without another club of its country that could take him.
            PutList(m, 10, 1255);
            Load(m, 13, 0);
            Assert.Null(game.CreatePlayer(template, new ClubKey(13, 0), "A", "B", 20));
            Assert.Null(game.SquadList(new ClubKey(14, 77)));
        }

        [Fact]
        public void ResetPerson_KeepsTheFootballer_AndClearsHisLife()
        {
            byte[] record = PlayerCodecTests.HuhnRecord();
            void Set(int offset, uint value) => BitConverter.GetBytes(value).CopyTo(record, offset);
            Set(RecordOffset.MoreFlags, MoreFlag.HasArtistName);
            Set(RecordOffset.Flags, CrowdFlag.Darling | CrowdFlag.Hated);
            record[RecordOffset.FootAndReputation] |= StatusFlag.NationalPlayer;
            record[RecordOffset.NationalTeam] |= StatusFlag.OnTransferList;
            record[RecordOffset.InjuryType] = 3;
            record[RecordOffset.Relationship] = 2;
            BitConverter.GetBytes((ushort)2).CopyTo(record, RecordOffset.ChildCount);
            byte strength = record[RecordOffset.Strength];

            A3Game.ResetPerson(record, 9701, new ClubKey(14, 10), 5, 6, 1981);

            Assert.Equal(9701, BitConverter.ToUInt16(record, RecordOffset.Index));
            Assert.Equal(5, BitConverter.ToUInt16(record, RecordOffset.FirstName));
            Assert.Equal(6, BitConverter.ToUInt16(record, RecordOffset.LastName));
            Assert.Equal(0, BitConverter.ToUInt16(record, RecordOffset.ArtistName));
            Assert.Equal(1981, BitConverter.ToUInt16(record, RecordOffset.BirthYear));
            Assert.Equal(new byte[] { 14, 10 }, new[] { record[RecordOffset.ClubCountry], record[RecordOffset.ClubNumber] });
            Assert.Equal(0u, BitConverter.ToUInt32(record, RecordOffset.MoreFlags) & MoreFlag.HasArtistName);
            Assert.Equal(0u, BitConverter.ToUInt32(record, RecordOffset.Flags) & (CrowdFlag.Darling | CrowdFlag.Hated));
            Assert.Equal(0, record[RecordOffset.FootAndReputation] & StatusFlag.NationalPlayer);
            Assert.Equal(0, record[RecordOffset.NationalTeam] & StatusFlag.OnTransferList);
            Assert.Equal(10000, BitConverter.ToUInt16(record, RecordOffset.Condition));
            Assert.Equal(0, record[RecordOffset.InjuryType]);
            Assert.Equal(0, record[RecordOffset.Relationship]);
            Assert.Equal(0, BitConverter.ToUInt16(record, RecordOffset.ChildCount));
            Assert.Equal(strength, record[RecordOffset.Strength]);
        }

        private static PlayerView View(FakeGameMemory m, TransferInjector transfers, int country, int number)
        {
            var memory = new ProcessMemory();
            memory.mProc.Process = Process.GetCurrentProcess();
            var view = new PlayerView(memory, new A3Game(m)) { Transfers = transfers };
            _ = TestHelpers.Get<ListView>(view, "list").Handle;
            view.ShowClub(new ClubKey(country, number));
            return view;
        }

        private static ListView List(PlayerView view) => TestHelpers.Get<ListView>(view, "list");

        private static void Select(PlayerView view, int index) =>
            List(view).Items.Cast<ListViewItem>().Single(i => ((Player)i.Tag).Index == index).Selected = true;

        private static string Status(PlayerView view) => TestHelpers.Get<Label>(view, "newStatus").Text;

        private static void Create(PlayerView view, string first, string last)
        {
            TestHelpers.Get<TextBox>(view, "newFirstName").Text = first;
            TestHelpers.Get<TextBox>(view, "newLastName").Text = last;
            TestHelpers.Click(TestHelpers.Get<Button>(view, "newCreate"));
        }

        [Fact]
        public void NewTab_CreatesThePlayer_AndSelectsHim() => StaThread.Run(() =>
        {
            FakeGameMemory m = Game();
            using (PlayerView view = View(m, null, 14, 10))
            {
                Select(view, 1255);
                Create(view, "Oliver", " ");
                Assert.Equal("Bitte Vor- und Nachnamen eingeben.", Status(view));

                Create(view, "Oliver", "Neumann");
                Assert.Equal("Oliver Neumann ist angelegt.", Status(view));
                Assert.Equal("", TestHelpers.Get<TextBox>(view, "newFirstName").Text);
                Assert.Equal(new[] { 9701 }, List(view).SelectedItems.Cast<ListViewItem>().Select(i => ((Player)i.Tag).Index));

                PutList(m, 10, Enumerable.Range(2000, A3Game.MaxSquad).ToArray());
                Create(view, "Noch", "Einer");
                Assert.StartsWith("Kein Platz für einen neuen Spieler", Status(view));
            }
        });

        [Fact]
        public void NewTab_ForALoadedClub_RequestsTheMoveFromTheOtherClub() => StaThread.Run(() =>
        {
            FakeGameMemory m = Game();
            Load(m, 14, 1);
            var transfers = new TransferInjector(m, new TransferInjectorTests.FakeCode(m));
            using (PlayerView view = View(m, transfers, 14, 1))
            {
                Select(view, 1041);
                Create(view, "Probe", "Zugang");
                Assert.Equal("Probe Zugang ist angelegt und kommt beim nächsten Tagesabschluss von Hamburger FC zu 1.FV München.", Status(view));
                Assert.Equal(new[] { 9701 }, transfers.PendingPlayers());
            }
            using (PlayerView view = View(m, null, 14, 1))
            {
                Select(view, 1041);
                Create(view, "Ohne", "Wechsel");
                Assert.Equal("Ohne Wechsel ist bei Hamburger FC angelegt. Der Wechsel zu 1.FV München ließ sich nicht anfordern.", Status(view));
            }
        });

        [Fact]
        public void NewTab_OnlyForClubs() => StaThread.Run(() =>
        {
            FakeGameMemory m = Game();
            NationalTeamTests.PutSquad(m, 14, 1041, 1255);
            var memory = new ProcessMemory();
            memory.mProc.Process = Process.GetCurrentProcess();
            using (var view = new PlayerView(memory, new A3Game(m)))
            {
                _ = List(view).Handle;
                view.ShowClub(ClubKey.National(14));
                Select(view, 1041);
                Create(view, "A", "B");
                Assert.Equal("Neue Spieler lassen sich nur bei einem Verein anlegen.", Status(view));
            }
        });
    
        [Fact]
        public void CreatePlayer_NeedsAFreeRecord_AndAReadableTemplate()
        {
            FakeGameMemory m = Game();
            var game = new A3Game(m);
            var hamburg = new ClubKey(14, 10);
            Player template = Template(game, hamburg, 1255);

            template.Index = 200000;   // far outside the records
            Assert.Null(game.CreatePlayer(template, hamburg, "A", "B", 20));

            template.Index = 1255;
            byte[] all = m.Read(A3Addresses.PlayerArray, A3Addresses.PlayerSlots * A3Addresses.PlayerSize);
            for (int index = 0; index < A3Addresses.PlayerSlots; index++)
                all[index * A3Addresses.PlayerSize + RecordOffset.Used] = 1;
            m.Put(A3Addresses.PlayerArray, all);
            Assert.Null(game.CreatePlayer(template, hamburg, "A", "B", 20));
        }

        [Fact]
        public void NewTab_WithoutAPlayer_DoesNothing_AndReportsErrors() => StaThread.Run(() =>
        {
            FakeGameMemory m = Game();
            using (PlayerView view = View(m, null, 14, 10))
            {
                List(view).SelectedItems.Clear();
                Create(view, "Oliver", "Neumann");
                Assert.Equal("", Status(view));
            }
            var memory = new ProcessMemory();
            memory.mProc.Process = Process.GetCurrentProcess();
            using (var view = new PlayerView(memory, new A3Game(new ReadOnlyGameMemory(m))))
            {
                _ = List(view).Handle;
                view.ShowClub(new ClubKey(14, 10));
                Select(view, 1255);
                Create(view, "Oliver", "Neumann");
                Assert.Equal("Fehler beim Anlegen", Status(view));
            }
        });
}
}
