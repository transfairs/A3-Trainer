using A3_Trainer.Controller;
using A3_Trainer.Model;
using A3_Trainer.View;
using AnstossTrainer.Shared;
using AnstossTrainer.Shared.Tests;
using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Xunit;

namespace A3_Trainer.Tests
{
    /// <summary>Who rises from below and the final tables of the other countries at the next season end.</summary>
    public class LeagueWishesTests
    {
        private static readonly uint[] Sites =
        {
            LeagueCode.GermanyNorthSite, LeagueCode.GermanySouthSite, LeagueCode.GenericSite, LeagueCode.FinalTablesSite,
            LeagueCode.SpainSideSite, LeagueCode.SpainMainSite,
        };

        private static uint Original(uint site) =>
            site == LeagueCode.FinalTablesSite ? LeagueCode.FinalTables : site == LeagueCode.SpainMainSite ? LeagueCode.Pick : LeagueCode.Shuffle;

        private static byte[] Call(uint site, uint target) =>
            new byte[] { 0xE8 }.Concat(BitConverter.GetBytes(unchecked((int)(target - (site + 5))))).ToArray();

        private static uint CallTarget(IGameMemory m, uint site) => unchecked((uint)(site + 5 + BitConverter.ToInt32(m.Read(site, 5), 1)));

        // The six calls as in the game.
        private static FakeGameMemory WithCallSites(FakeGameMemory m = null)
        {
            m = m ?? new FakeGameMemory();
            foreach (uint site in Sites)
            {
                m.Map(site, 5);
                m.Put(site, Call(site, Original(site)));
            }
            return m;
        }

        [Fact]
        public void Wishes_InstallTheStubOnce_AndAreKeptThere()
        {
            FakeGameMemory m = WithCallSites();
            var wishes = new LeagueWishes(m, new TransferInjectorTests.FakeCode(m));
            Assert.Empty(wishes.PromotionWishes());
            Assert.Null(wishes.FinalOrder(6));
            Assert.True(wishes.SetPromotionWish(5, false));            // nothing to clear: no stub yet
            Assert.Null(m.WrittenAt(LeagueCode.GenericSite + 1));

            Assert.True(wishes.SetPromotionWish(5, true));
            Assert.True(wishes.SetPromotionWish(130, true));
            uint stub = CallTarget(m, LeagueCode.FinalTablesSite) - LeagueWishes.CodeOffset - 3 * LeagueWishes.ThunkSize;
            Assert.Equal(LeagueWishes.Signature, m.Read(stub, LeagueWishes.Signature.Length));
            for (int i = 0; i < Sites.Length; i++)
                Assert.Equal(stub + LeagueWishes.CodeOffset + (uint)(i * LeagueWishes.ThunkSize), CallTarget(m, Sites[i]));
            Assert.Equal(new[] { 5, 130 }, wishes.PromotionWishes().OrderBy(i => i));
            Assert.True(wishes.SetPromotionWish(5, false));
            Assert.Equal(new[] { 130 }, wishes.PromotionWishes());
            Assert.False(wishes.SetPromotionWish(LeagueWishes.WishSlots, true));

            Assert.True(wishes.SetFinalOrder(6, new[] { 3, 1, 0, 2, 4, 5, 6, 7 }));
            Assert.Equal(new[] { 3, 1, 0, 2, 4, 5, 6, 7 }, wishes.FinalOrder(6));
            Assert.Null(wishes.FinalOrder(7));
            Assert.False(wishes.SetFinalOrder(6, new[] { 1, 1, 0, 2, 4, 5, 6, 7 }));
            Assert.False(wishes.SetFinalOrder(6, new[] { 1, 2 }));
            Assert.False(wishes.SetFinalOrder(LeagueCode.CountryCount, null));
            Assert.True(wishes.SetFinalOrder(6, null));
            Assert.Null(wishes.FinalOrder(6));

            // A second trainer finds the same stub; a half-done install is finished.
            m.Put(LeagueCode.GermanySouthSite, Call(LeagueCode.GermanySouthSite, LeagueCode.Shuffle));
            Assert.Equal(stub, new LeagueWishes(m, new TransferInjectorTests.FakeCode(m)).EnsureInstalled());
            Assert.Equal(stub + LeagueWishes.CodeOffset + LeagueWishes.ThunkSize, CallTarget(m, LeagueCode.GermanySouthSite));
        }

        [Fact]
        public void Wishes_ReplaceAStubOfTheEarlierLayout_AndKeepItsWishes()
        {
            FakeGameMemory m = WithCallSites();
            const uint old = 0x09000000;
            m.Map(old, LeagueWishes.StubSize);
            m.Put(old, LeagueWishes.OldSignature);
            m.Put(old + LeagueWishes.WishOffset + 7, 1);
            m.Put(old + LeagueWishes.OrderOffset, Enumerable.Repeat((byte)0xFF, LeagueCode.CountryCount * 8).ToArray());
            m.Put(old + LeagueWishes.OrderOffset + 6 * 8, 3, 1, 0, 2, 4, 5, 6, 7);
            for (int i = 0; i < 4; i++)
                m.Put(Sites[i], Call(Sites[i], old + LeagueWishes.CodeOffset + (uint)(i * LeagueWishes.ThunkSize)));
            var wishes = new LeagueWishes(m, new TransferInjectorTests.FakeCode(m));
            Assert.Empty(wishes.PromotionWishes());                     // the earlier stub isn't read

            uint stub = wishes.EnsureInstalled().Value;
            Assert.NotEqual(old, stub);
            Assert.Equal(LeagueWishes.Signature, m.Read(stub, LeagueWishes.Signature.Length));
            for (int i = 0; i < Sites.Length; i++)
                Assert.Equal(stub + LeagueWishes.CodeOffset + (uint)(i * LeagueWishes.ThunkSize), CallTarget(m, Sites[i]));
            Assert.Equal(new[] { 7 }, wishes.PromotionWishes());
            Assert.Equal(new[] { 3, 1, 0, 2, 4, 5, 6, 7 }, wishes.FinalOrder(6));
            Assert.Null(wishes.FinalOrder(5));

            // Two earlier stubs at once, or one of them at a Spanish site, aren't ours to replace.
            FakeGameMemory mixed = WithCallSites();
            foreach (uint at in new uint[] { old, old + 0x2000 })
            {
                mixed.Map(at, LeagueWishes.StubSize);
                mixed.Put(at, LeagueWishes.OldSignature);
            }
            mixed.Put(Sites[0], Call(Sites[0], old + LeagueWishes.CodeOffset));
            mixed.Put(Sites[1], Call(Sites[1], old + 0x2000 + LeagueWishes.CodeOffset + LeagueWishes.ThunkSize));
            Assert.Null(new LeagueWishes(mixed, new TransferInjectorTests.FakeCode(mixed)).EnsureInstalled());
            mixed = WithCallSites();
            mixed.Map(old, LeagueWishes.StubSize);
            mixed.Put(old, LeagueWishes.OldSignature);
            mixed.Put(Sites[4], Call(Sites[4], old + LeagueWishes.CodeOffset + 4 * LeagueWishes.ThunkSize));
            Assert.Null(new LeagueWishes(mixed, new TransferInjectorTests.FakeCode(mixed)).EnsureInstalled());
        }

        [Fact]
        public void Wishes_LeaveForeignCodeAlone()
        {
            FakeGameMemory m = WithCallSites();
            m.Put(LeagueCode.GenericSite, Call(LeagueCode.GenericSite, 0x00401000));
            var wishes = new LeagueWishes(m, new TransferInjectorTests.FakeCode(m));
            Assert.False(wishes.SetPromotionWish(5, true));
            Assert.False(wishes.SetFinalOrder(6, Enumerable.Range(0, 8).ToArray()));
            m.Put(LeagueCode.GenericSite, 0x90, 0x90, 0x90, 0x90, 0x90);
            Assert.Null(wishes.EnsureInstalled());

            FakeGameMemory fresh = WithCallSites();
            Assert.Null(new LeagueWishes(fresh, new TransferInjectorTests.FakeCode(fresh) { Refuse = true }).EnsureInstalled());
            Assert.Null(new LeagueWishes(fresh, new TransferInjectorTests.FakeCode(fresh) { RefuseWrites = true }).EnsureInstalled());
        }

        [Fact]
        public void BuildStub_FitsAndStartsWithTheSignature()
        {
            byte[] stub = LeagueWishes.BuildStub(0x10000000, LeagueWishes.Game);
            Assert.Equal(LeagueWishes.StubSize, stub.Length);
            Assert.Equal(LeagueWishes.Signature, stub.Take(LeagueWishes.Signature.Length));
            Assert.Equal(0xFF, stub[LeagueWishes.OrderOffset]);
        }

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate void Entry();

        // The stub in this process with stand-ins: a shuffle that leaves the order the test put in, the final tables
        // counting their calls, a club index table, the simple tables, and a caller whose frame holds the candidates.
        private sealed class Game
        {
            internal readonly uint Stub, Frame, Permutation, IndexTable, Tables, Counter, Caller;
            private const int PickThunk = 5;
            private readonly LiveGameMemory memory;
            private readonly ProcessMemory process = new ProcessMemory();

            internal Game(int thunk)
            {
                Assert.True(this.process.OpenProcess(Process.GetCurrentProcess().Id));
                this.memory = new LiveGameMemory(this.process);
                uint block = this.memory.AllocateExecutable(LeagueWishes.StubSize + 0x10000).Value;
                this.Stub = block;
                uint code = block + LeagueWishes.StubSize;
                this.Counter = code + 0x100;
                this.IndexTable = code + 0x200;
                this.Tables = code + 0x400;
                this.Permutation = code + 0xC00;
                this.Frame = code + 0x8000;                   // the candidate lists lie below it, up to 0x4108
                this.Caller = code + 0x40;
                var t = new LeagueWishes.Targets
                {
                    Shuffle = code,
                    Pick = code + 0x10,
                    FinalTables = code + 0x20,
                    ClubIndexTable = this.IndexTable,
                    SimpleTables = this.Tables,
                };
                this.Write(t.Shuffle, 0xC3);                                                   // ret
                this.Write(t.Pick, 0xC3);
                this.Write(t.FinalTables, new byte[] { 0xFF, 0x05 }.Concat(BitConverter.GetBytes(this.Counter)).Concat(new byte[] { 0xC3 }).ToArray());
                this.Write(this.Stub, LeagueWishes.BuildStub(this.Stub, t));

                // The caller: push ebp; mov ebp, frame; push &permutation (or 0); push count; [push places;] call thunk;
                // add esp, 8 (12); pop ebp; ret
                uint target = this.Stub + LeagueWishes.CodeOffset + (uint)(thunk * LeagueWishes.ThunkSize);
                bool pick = thunk == PickThunk;
                byte[] caller = new byte[] { 0x55, 0xBD }.Concat(BitConverter.GetBytes(this.Frame))
                    .Concat(new byte[] { 0x68 }).Concat(BitConverter.GetBytes(this.Permutation))
                    .Concat(new byte[] { 0x68 }).Concat(BitConverter.GetBytes(0u))
                    .Concat(pick ? new byte[] { 0x68 }.Concat(BitConverter.GetBytes(0u)) : new byte[0])
                    .Concat(new byte[] { 0xB8 }).Concat(BitConverter.GetBytes(target))
                    .Concat(new byte[] { 0xFF, 0xD0, 0x83, 0xC4, (byte)(pick ? 0x0C : 0x08), 0x5D, 0xC3 }).ToArray();
                this.Write(this.Caller, caller);
            }

            internal void Write(uint address, params byte[] bytes) => this.memory.Write(address, bytes);
            internal byte[] Read(uint address, int length) => this.memory.Read(address, length);
            internal uint U32(uint address) => BitConverter.ToUInt32(this.Read(address, 4), 0);

            internal void Count(int count) => this.Write(this.Caller + 12, BitConverter.GetBytes((uint)count | 0xABCD0000)); // high word: junk as from the game's push

            internal void Places(int places) => this.Write(this.Caller + 17, BitConverter.GetBytes((uint)places));

            internal void Run() => Marshal.GetDelegateForFunctionPointer<Entry>(new IntPtr(this.Caller))();

            internal short[] Order(int count) =>
                Enumerable.Range(0, count).Select(i => BitConverter.ToInt16(this.Read(this.Permutation + (uint)(i * 2), 2), 0)).ToArray();

            internal void SetOrder(params short[] order) => this.Write(this.Permutation, order.SelectMany(BitConverter.GetBytes).ToArray());
        }

        [Fact]
        public void PromotionThunk_PutsTheWishedCandidatesFirst_EveryOtherCountry()
        {
            var game = new Game(thunk: 2);
            // Country 9 (word [ebp+8]), its clubs from number 100; candidates 5, 9, 2, 7; shuffled order 3, 2, 1, 0.
            game.Write(game.Frame + 8, 9, 0);
            game.Write(game.IndexTable + 9 * 2, 100, 0);
            game.Write(game.Frame + unchecked((uint)LeagueCode.GenericList), new short[] { 5, 9, 2, 7 }.SelectMany(BitConverter.GetBytes).ToArray());
            game.SetOrder(3, 2, 1, 0);
            game.Count(4);
            game.Write(game.Stub + LeagueWishes.WishOffset + 105, 1);   // club 5
            game.Write(game.Stub + LeagueWishes.WishOffset + 102, 1);   // club 2
            game.Run();
            Assert.Equal(new short[] { 0, 2, 1, 3 }, game.Order(4));

            // Without wishes the game's order stays.
            game.Write(game.Stub + LeagueWishes.WishOffset + 105, 0);
            game.Write(game.Stub + LeagueWishes.WishOffset + 102, 0);
            game.SetOrder(3, 2, 1, 0);
            game.Run();
            Assert.Equal(new short[] { 3, 2, 1, 0 }, game.Order(4));
        }

        [Fact]
        public void PromotionThunk_OfSpainAsASideCountry_ReadsItsList()
        {
            var game = new Game(thunk: 4);
            game.Write(game.IndexTable + LeagueCode.Spain * 2, 200, 0);
            game.Write(game.Frame + unchecked((uint)LeagueCode.SpainSideList), new short[] { 4, 6, 1 }.SelectMany(BitConverter.GetBytes).ToArray());
            game.SetOrder(2, 1, 0);
            game.Count(3);
            game.Write(game.Stub + LeagueWishes.WishOffset + 201, 1);   // club 1 = candidate 2
            game.Run();
            Assert.Equal(new short[] { 2, 1, 0 }, game.Order(3));
            game.Write(game.Stub + LeagueWishes.WishOffset + 206, 1);   // club 6 = candidate 1
            game.Run();
            Assert.Equal(new short[] { 1, 2, 0 }, game.Order(3));
        }

        [Fact]
        public void PickThunk_PutsTheWishedCandidates_IntoTheDrawnPlaces_OfSpainAsMainCountry()
        {
            var game = new Game(thunk: 5);
            game.Write(game.IndexTable + LeagueCode.Spain * 2, 200, 0);
            game.Write(game.Frame + unchecked((uint)LeagueCode.SpainMainList), new short[] { 10, 11, 12, 13, 14, 15 }.SelectMany(BitConverter.GetBytes).ToArray());
            game.Count(6);
            game.Places(3);

            // Drawn 4, 0, 5; wished clubs 12 and 15: 12 into the first place, 15 (drawn) moves up to the second.
            game.SetOrder(4, 0, 5, 77);
            game.Write(game.Stub + LeagueWishes.WishOffset + 212, 1);
            game.Write(game.Stub + LeagueWishes.WishOffset + 215, 1);
            game.Run();
            Assert.Equal(new short[] { 2, 5, 0, 77 }, game.Order(4));      // only the three places change

            // More wishes than places: the first ones by number.
            foreach (int club in new[] { 210, 211, 213, 214 })
                game.Write(game.Stub + LeagueWishes.WishOffset + (uint)club, 1);
            game.SetOrder(4, 0, 5);
            game.Run();
            Assert.Equal(new short[] { 0, 1, 2 }, game.Order(3));

            // Fewer candidates than places: as many places as candidates.
            game.Count(2);
            game.SetOrder(1, 0, 5);
            game.Run();
            Assert.Equal(new short[] { 0, 1, 5 }, game.Order(3));
        }

        [Fact]
        public void PromotionThunk_ReadsTheByteLists_OfGermany()
        {
            foreach (int thunk in new[] { 0, 1 })
            {
                var game = new Game(thunk);
                game.Write(game.IndexTable + LeagueCode.Germany * 2, 0, 0);
                int list = thunk == 0 ? LeagueCode.GermanyNorthList : LeagueCode.GermanySouthList;
                game.Write(game.Frame + unchecked((uint)list), 80, 81, 82, 83, 84);
                game.SetOrder(0, 1, 2, 3, 4);
                game.Count(5);
                game.Write(game.Stub + LeagueWishes.WishOffset + 84, 1);
                game.Write(game.Stub + LeagueWishes.WishOffset + 82, 1);
                game.Run();
                Assert.Equal(new short[] { 2, 4, 0, 3, 1 }, game.Order(5));
            }
        }

        [Fact]
        public void FinalTablesThunk_WritesTheWishedOrder_ClearsAllWishes_AndCallsTheGame()
        {
            var game = new Game(thunk: 3);
            uint table = game.Tables + 6 * LeagueCode.SimpleTableSize;
            game.Write(table, 6, 0, 0, 0, 10, 20, 30, 5, 0, 0, 0, 0);
            uint other = game.Tables + 9 * LeagueCode.SimpleTableSize;
            game.Write(other, 9, 0, 4, 0, 1, 2, 3, 4, 5, 6, 7, 8);
            game.Write(game.Stub + LeagueWishes.OrderOffset + 6 * 8, 3, 1, 0, 2, 4, 5, 6, 7);
            game.Write(game.Stub + LeagueWishes.WishOffset + 7, 1);
            game.Run();

            Assert.Equal(1u, game.U32(game.Counter));
            // Best 30 + 7 down by one per place; no round played yet: one counted, so the game sorts.
            Assert.Equal(new byte[] { 6, 0, 1, 0, 35, 36, 34, 37, 33, 32, 31, 30 }, game.Read(table, 12));
            Assert.Equal(new byte[] { 9, 0, 4, 0, 1, 2, 3, 4, 5, 6, 7, 8 }, game.Read(other, 12));
            Assert.All(game.Read(game.Stub + LeagueWishes.WishOffset, LeagueWishes.WishSlots), b => Assert.Equal(0, b));
            Assert.All(game.Read(game.Stub + LeagueWishes.OrderOffset, LeagueCode.CountryCount * 8), b => Assert.Equal(0xFF, b));
        }

        // Germany as main country with Munich, Hamburg and their amateur teams below the leagues, Denmark simple.
        private static FakeGameMemory Leagues()
        {
            FakeGameMemory m = ClubSelectionTests.Clubs();
            uint Club(int number) => A3Addresses.ClubArray + (uint)(number * A3Addresses.ClubSize);
            m.Map(LeagueCode.MainCountry, 0x30);
            m.PutUInt16(LeagueCode.MainCountry, 14);
            m.PutUInt16(LeagueCode.SideCountryCount, 2);
            m.PutUInt16(LeagueCode.SideCountries, 9);
            m.PutUInt16(LeagueCode.SideCountries + 2, 0x18);
            m.Map(LeagueCode.ClubCounts, LeagueCode.CountryCount * 2);
            m.Map(LeagueCode.LeagueCounts, LeagueCode.CountryCount * 2);
            m.Map(LeagueCode.FirstLeague, LeagueCode.CountryCount * 2);
            m.PutUInt16(LeagueCode.ClubCounts + 28, 60);
            for (int n = 0; n < 60; n++)
            {
                m.Put(Club(n) + ManagerMoveCode.ClubParent, 0xFF);
                m.Put(Club(n) + ManagerMoveCode.ClubLeague, 2);
            }
            A3GameTests.PutClub(m, 40, "Nordklub");
            A3GameTests.PutClub(m, 41, "Südklub");
            A3GameTests.PutClub(m, 42, "1.FV München (A)");
            A3GameTests.PutClub(m, 43, "Hamburger FC (A)");
            foreach (int n in new[] { 40, 41, 42, 43 })
                m.Put(Club(n) + ManagerMoveCode.ClubLeague, 10);
            m.Put(Club(41) + LeagueCode.ClubRegion, 2);
            m.Put(Club(1) + ManagerMoveCode.ClubLeague, 0);
            m.Put(Club(42) + ManagerMoveCode.ClubParent, 1);   // Munich plays in the top league
            m.Put(Club(43) + ManagerMoveCode.ClubParent, 10);  // Hamburg doesn't
            // Country 9: two leagues, the second with clubs 3 and 5 (clubs from number 300).
            m.PutUInt16(A3Addresses.ClubIndexTable + 18, 300);
            m.PutUInt16(LeagueCode.LeagueCounts + 18, 2);
            m.PutUInt16(LeagueCode.FirstLeague + 18, 4);
            uint second = LeagueCode.Leagues + 5u * LeagueCode.LeagueSize;
            m.Map(second, 0x40);
            m.PutUInt16(second, 2);
            m.PutUInt16(second + LeagueCode.LeagueClubs, 3);
            m.PutUInt16(second + LeagueCode.LeagueClubs + 2, 5);
            // Denmark (13): simple table with Aarhus first by number.
            m.Map(ManagerMoveCode.CountryKinds, A3Addresses.CountrySlots);
            m.Put(ManagerMoveCode.CountryKinds + 13, 2);
            m.Put(ManagerMoveCode.CountryKinds + 14, 1);
            m.Map(LeagueCode.EuropeanPlaces, 0x100);
            m.Put(LeagueCode.EuropeanPlaces + 13, 8);
            m.Map(LeagueCode.SimpleTables, LeagueCode.CountryCount * LeagueCode.SimpleTableSize);
            m.Put(LeagueCode.SimpleTables + 13 * 12, 13, 0, 5, 0, 15, 9, 3, 3, 0, 0, 0, 12);
            return m;
        }

        [Fact]
        public void Candidates_FollowTheGamesRules()
        {
            var game = new A3Game(Leagues());
            Assert.Equal(new[] { 14, 9 }, game.PromotionCountries());

            var germany = game.PromotionCandidates(14);
            Assert.Equal(new[] { 40, 41, 42 }, germany.Select(c => c.Club.Number));
            Assert.Equal(new[] { "Nord", "Süd", "Nord" }, germany.Select(c => c.Region));
            Assert.Equal(new[] { 3, 5 }, game.PromotionCandidates(9).Select(c => c.Club.Number));
            Assert.Equal(new[] { 303, 305 }, game.PromotionCandidates(9).Select(c => c.ArrayNumber));

            SimpleTable denmark = game.SimpleTables().Single();
            Assert.Equal(13, denmark.Country);
            Assert.Equal(5, denmark.Rounds);
            Assert.Equal(new[] { 15, 9, 3, 3, 0, 0, 0, 12 }, denmark.Points);
            Assert.Empty(new A3Game(new FakeGameMemory()).SimpleTables());
        }

        [Fact]
        public void Candidates_OfSpain_AreTheClubsInNoLeague_AsSideAndAsMainCountry()
        {
            FakeGameMemory m = Leagues();
            m.PutUInt16(LeagueCode.SideCountryCount, 3);
            m.PutUInt16(LeagueCode.SideCountries + 4, LeagueCode.Spain);
            m.PutUInt16(A3Addresses.ClubIndexTable + LeagueCode.Spain * 2, 400);
            m.PutUInt16(LeagueCode.ClubCounts + LeagueCode.Spain * 2, 3);
            m.PutUInt16(LeagueCode.LeagueCounts + LeagueCode.Spain * 2, 1);
            foreach (int n in new[] { 400, 401, 402 })
                m.Put(A3Addresses.ClubArray + (uint)(n * A3Addresses.ClubSize) + ManagerMoveCode.ClubLeague, (byte)(n == 402 ? 10 : 0));
            var game = new A3Game(m);
            Assert.Equal(new[] { 14, 9, LeagueCode.Spain }, game.PromotionCountries());
            Assert.Equal(new[] { 402 }, game.PromotionCandidates(LeagueCode.Spain).Select(c => c.ArrayNumber));

            // As main country Spain plays two leagues; the clubs below them are drawn for the second.
            m.PutUInt16(LeagueCode.MainCountry, LeagueCode.Spain);
            m.PutUInt16(LeagueCode.LeagueCounts + LeagueCode.Spain * 2, 2);
            Assert.Contains(LeagueCode.Spain, game.PromotionCountries());
            Assert.Equal(new[] { 402 }, game.PromotionCandidates(LeagueCode.Spain).Select(c => c.ArrayNumber));
        }

        [Fact]
        public void SeasonEndPage_SavesTheWishes() => StaThread.Run(() =>
        {
            FakeGameMemory m = WithCallSites(Leagues());
            var wishes = new LeagueWishes(m, new TransferInjectorTests.FakeCode(m));
            var memory = new ProcessMemory();
            memory.mProc.Process = Process.GetCurrentProcess();
            using (var view = new LeagueView(memory, new A3Game(m)) { Wishes = wishes })
            {
                view.RefreshValues();
                ComboBox country = TestHelpers.Get<ComboBox>(view, "promotionCountry");
                Assert.Equal("Deutschland", country.Text);
                CheckedListBox candidates = TestHelpers.Get<CheckedListBox>(view, "candidates");
                Assert.Equal(new[] { "1.FV München (A) (Nord)", "Nordklub (Nord)", "Südklub (Süd)" }, candidates.Items.Cast<object>().Select(i => i.ToString()));
                ListBox table = TestHelpers.Get<ListBox>(view, "table");
                Assert.Equal("Aarhus IL (15 Punkte)", table.Items[0].ToString());
                Assert.Equal("Gespielte Runden: 5 von 34", TestHelpers.Get<Label>(view, "rounds").Text);
                CheckBox fix = TestHelpers.Get<CheckBox>(view, "fixOrder");
                Assert.False(fix.Checked);

                candidates.SetItemChecked(2, true);
                table.SelectedIndex = 1;
                TestHelpers.Click(TestHelpers.Get<Button>(view, "up"));
                Assert.True(fix.Checked);
                TestHelpers.Click(TestHelpers.Get<Button>(view, "up"));       // already first
                TestHelpers.Click(TestHelpers.Get<Button>(view, "save"));
                Assert.Equal("Gespeichert, gilt zum nächsten Saisonende", TestHelpers.Get<Label>(view, "status").Text);
                Assert.Equal(new[] { 41 }, wishes.PromotionWishes());
                Assert.Equal(new[] { 7, 0, 1, 2, 3, 4, 5, 6 }, wishes.FinalOrder(13));

                // Shown again as saved; the order taken back.
                view.RefreshValues();
                Assert.True(candidates.GetItemChecked(2));
                Assert.True(fix.Checked);
                Assert.Equal("Aarhus IL (15 Punkte)", table.Items[1].ToString());
                TestHelpers.Click(TestHelpers.Get<Button>(view, "down"));      // nothing selected
                fix.Checked = false;
                TestHelpers.Click(TestHelpers.Get<Button>(view, "save"));
                Assert.Null(wishes.FinalOrder(13));

                Label note = TestHelpers.Get<Label>(view, "promotionNote");
                Assert.StartsWith("Angehakte Vereine", note.Text);
                country.SelectedIndex = 1;
                Assert.Equal(2, candidates.Items.Count);
                foreach (int n in new[] { 40, 41, 42 })
                    m.Put(A3Addresses.ClubArray + (uint)(n * A3Addresses.ClubSize) + ManagerMoveCode.ClubLeague, 3);
                country.SelectedIndex = 0;
                Assert.Empty(candidates.Items);
                Assert.Equal("In diesem Land steigt zum nächsten Saisonende kein Verein von unten auf.", note.Text);

                memory.mProc.Process = null;
                view.RefreshValues();
                Assert.Equal("Kein Spiel verbunden", TestHelpers.Get<Label>(view, "status").Text);
            }
        });
    
        [Fact]
        public void SimpleTables_SkipAnEntryOfAnotherCountry()
        {
            FakeGameMemory m = Leagues();
            m.Put(ManagerMoveCode.CountryKinds + 12, 2);
            m.Put(LeagueCode.EuropeanPlaces + 12, 4);
            m.PutUInt16(LeagueCode.SimpleTables + 12 * 12, 99);
            Assert.Equal(new[] { 13 }, new A3Game(m).SimpleTables().Select(t => t.Country));
        }

        [Fact]
        public void SeasonEndPage_WithoutTheHookOrASelection_ChangesNothing_AndReportsErrors() => StaThread.Run(() =>
        {
            FakeGameMemory m = WithCallSites(Leagues());
            var memory = new ProcessMemory();
            memory.mProc.Process = Process.GetCurrentProcess();
            using (var view = new LeagueView(memory, new A3Game(m)))
            {
                view.RefreshValues();
                Assert.False(TestHelpers.Get<Button>(view, "save").Enabled);
                TestHelpers.Invoke(view, "Save");
                Assert.Empty(m.Writes);

                TestHelpers.Get<ComboBox>(view, "promotionCountry").Items.Clear();
                TestHelpers.Get<ComboBox>(view, "tableCountry").Items.Clear();
                TestHelpers.Invoke(view, "FillCandidates");
                TestHelpers.Invoke(view, "FillTable");
                Assert.Empty(TestHelpers.Get<CheckedListBox>(view, "candidates").Items);
                Assert.Empty(TestHelpers.Get<ListBox>(view, "table").Items);
            }

            var readOnly = new ReadOnlyGameMemory(m);
            using (var view = new LeagueView(memory, new A3Game(readOnly)) { Wishes = new LeagueWishes(readOnly, new TransferInjectorTests.FakeCode(m)) })
            {
                view.RefreshValues();
                TestHelpers.Get<CheckedListBox>(view, "candidates").SetItemChecked(0, true);
                TestHelpers.Click(TestHelpers.Get<Button>(view, "save"));
                Assert.Equal("Fehler beim Speichern", TestHelpers.Get<Label>(view, "status").Text);
            }
        });
}
}
