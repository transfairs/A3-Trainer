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
    /// <summary>A human manager's move to another club through the game's own code at the daily processing.</summary>
    public class ManagerMoveTests
    {
        private static readonly ClubKey Munich = new ClubKey(14, 1), Hamburg = new ClubKey(14, 10);

        // The two job offer calls as in the game.
        private static FakeGameMemory WithCallSites()
        {
            var m = new FakeGameMemory();
            foreach (uint site in ManagerMoveCode.OfferCallSites)
            {
                m.Map(site, 5);
                m.Put(site, Call(site, ManagerMoveCode.Offers));
            }
            return m;
        }

        private static byte[] Call(uint site, uint target) =>
            new byte[] { 0xE8 }.Concat(BitConverter.GetBytes(unchecked((int)(target - (site + 5))))).ToArray();

        private static uint CallTarget(IGameMemory m, uint site) => unchecked((uint)(site + 5 + BitConverter.ToInt32(m.Read(site, 5), 1)));

        [Fact]
        public void Request_RedirectsBothCalls_AndStoresTheMove()
        {
            FakeGameMemory m = WithCallSites();
            var moves = new ManagerMove(m, new TransferInjectorTests.FakeCode(m));
            Assert.Null(moves.Pending(1));
            Assert.Equal(ManagerMove.Outcome.None, moves.TakeOutcome());
            Assert.Equal(ManagerMove.RequestResult.SameClub, moves.Request(1, Munich, Munich));
            Assert.Null(m.WrittenAt(ManagerMoveCode.OfferCallSites[0] + 1));

            Assert.Equal(ManagerMove.RequestResult.Requested, moves.Request(1, Munich, Hamburg));
            uint stub = CallTarget(m, ManagerMoveCode.OfferCallSites[0]) - ManagerMove.CodeOffset;
            Assert.Equal(ManagerMove.Signature, m.Read(stub, ManagerMove.Signature.Length));
            Assert.Equal(stub + ManagerMove.CodeOffset, CallTarget(m, ManagerMoveCode.OfferCallSites[1]));
            Assert.Equal(new uint[] { 1, 0, 1, 14, 10 }, Enumerable.Range(0, 5).Select(i => m.ReadUInt32(stub + 8 + (uint)i * 4)).ToArray());
            Assert.Equal(Hamburg, moves.Pending(1));
            Assert.Null(moves.Pending(2));
            Assert.Equal(ManagerMove.Outcome.None, moves.TakeOutcome());    // still waiting

            // A second request replaces it in the same stub.
            Assert.Equal(ManagerMove.RequestResult.Requested, moves.Request(2, Munich, new ClubKey(14, 3)));
            Assert.Equal(stub, CallTarget(m, ManagerMoveCode.OfferCallSites[1]) - ManagerMove.CodeOffset);
            Assert.Null(moves.Pending(1));
            Assert.Equal(new ClubKey(14, 3), moves.Pending(2));

            // Made by the game: reported once.
            m.PutUInt32(stub + ManagerMove.FlagOffset, 0);
            m.PutUInt32(stub + ManagerMove.OutcomeOffset, (uint)ManagerMove.Outcome.Done);
            Assert.Equal(ManagerMove.Outcome.Done, moves.TakeOutcome());
            Assert.Equal(ManagerMove.Outcome.None, moves.TakeOutcome());
        }

        [Fact]
        public void Request_FinishesAPartialInstall_AndLeavesForeignCodeAlone()
        {
            FakeGameMemory m = WithCallSites();
            var moves = new ManagerMove(m, new TransferInjectorTests.FakeCode(m));
            moves.Request(1, Munich, Hamburg);
            uint target = CallTarget(m, ManagerMoveCode.OfferCallSites[0]);
            m.Put(ManagerMoveCode.OfferCallSites[1], Call(ManagerMoveCode.OfferCallSites[1], ManagerMoveCode.Offers));
            Assert.Equal(ManagerMove.RequestResult.Requested, moves.Request(1, Munich, Hamburg));
            Assert.Equal(target, CallTarget(m, ManagerMoveCode.OfferCallSites[1]));

            m.Put(ManagerMoveCode.OfferCallSites[1], Call(ManagerMoveCode.OfferCallSites[1], 0x00401000));
            Assert.Equal(ManagerMove.RequestResult.HookFailed, moves.Request(1, Munich, Hamburg));
            m.Put(ManagerMoveCode.OfferCallSites[1], 0x90, 0x90, 0x90, 0x90, 0x90);
            Assert.Equal(ManagerMove.RequestResult.HookFailed, moves.Request(1, Munich, Hamburg));

            FakeGameMemory fresh = WithCallSites();
            Assert.Equal(ManagerMove.RequestResult.HookFailed,
                new ManagerMove(fresh, new TransferInjectorTests.FakeCode(fresh) { Refuse = true }).Request(1, Munich, Hamburg));
            Assert.Equal(ManagerMove.RequestResult.HookFailed,
                new ManagerMove(fresh, new TransferInjectorTests.FakeCode(fresh) { RefuseWrites = true }).Request(1, Munich, Hamburg));
            Assert.Null(new ManagerMove(new FakeGameMemory(), null).Pending(1));
        }

        [Fact]
        public void BuildStub_FitsAndStartsWithTheSignature()
        {
            byte[] stub = ManagerMove.BuildStub(0x10000000, ManagerMove.Game);
            Assert.Equal(ManagerMove.StubSize, stub.Length);
            Assert.Equal(ManagerMove.Signature, stub.Take(ManagerMove.Signature.Length));
        }

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate void StubEntry();

        // Stand-ins for the game in this process: manager 1 at Munich (country 14 / 1), the club of country 2 / 7
        // as the target, and recording versions of every function the stub calls.
        private sealed class Game
        {
            internal readonly uint Stub, Record, Manager, Target, Old;
            private readonly LiveGameMemory memory;
            private readonly ProcessMemory process = new ProcessMemory();
            private readonly uint clubTable;

            // Record slots (dwords): call counters, then arguments.
            internal const int FetchClub = 0, ReleaseClub = 1, FetchManager = 2, StoreManager = 3, ReleaseManager = 4,
                BuildOffer = 5, Resign = 6, ClearCoaches = 7, TakeOver = 8, CopyContract = 9, ClearRequest = 10, Offers = 11,
                TakeOverArgs = 12, CopyContractArgs = 16, ClearRequestThis = 19, BuildOfferArgs = 20;

            internal Game()
            {
                Assert.True(this.process.OpenProcess(Process.GetCurrentProcess().Id));
                this.memory = new LiveGameMemory(this.process);
                uint block = this.memory.AllocateExecutable(ManagerMove.StubSize + 0x4000).Value;
                this.Stub = block;
                uint code = block + ManagerMove.StubSize;
                this.Record = code + 0x1000;
                this.clubTable = code + 0x1100;
                this.Manager = code + 0x1200;
                this.Target = code + 0x2000;
                this.Old = code + 0x3000;
                this.Write(this.clubTable + 2 * 4, BitConverter.GetBytes(this.Target));
                this.Write(this.clubTable + 14 * 4, BitConverter.GetBytes(this.Old));
                this.Write(this.Manager + ManagerMoveCode.ManagerCountry, BitConverter.GetBytes((ushort)14));
                this.Write(this.Manager + ManagerMoveCode.ManagerClub, BitConverter.GetBytes((ushort)1));

                uint R(int slot) => this.Record + (uint)slot * 4;
                byte[] A(uint a) => BitConverter.GetBytes(a);
                byte[] Inc(int slot) => new byte[] { 0xFF, 0x05 }.Concat(A(R(slot))).ToArray();
                byte[] Concat(params byte[][] parts) => parts.SelectMany(p => p).ToArray();
                byte[] StoreArgs(int first, int count) => Concat(Enumerable.Range(0, count).Select(i =>
                    Concat(new byte[] { 0x8B, 0x44, 0x24, (byte)(4 + i * 4), 0xA3 }, A(R(first + i)))).ToArray());
                byte[] Ret = { 0xC3 };

                var t = new ManagerMove.Targets();
                uint next = code;
                uint Place(byte[] bytes) { uint at = next; this.Write(at, bytes); next += 0x60; return at; }

                t.Offers = Place(Concat(Inc(Offers), Ret));
                t.FetchClub = Place(Concat(new byte[] { 0x8B, 0x44, 0x24, 0x04, 0x8B, 0x04, 0x85 }, A(this.clubTable), Inc(FetchClub), Ret));
                t.ReleaseClub = Place(Concat(Inc(ReleaseClub), Ret));
                t.FetchManager = Place(Concat(new byte[] { 0xB8 }, A(this.Manager), Inc(FetchManager), Ret));
                t.StoreManager = Place(Concat(Inc(StoreManager), Ret));
                t.ReleaseManager = Place(Concat(Inc(ReleaseManager), Ret));
                // FUN_007565F9: salary 1234 and season goal 5 into the offer.
                t.BuildOffer = Place(Concat(StoreArgs(BuildOfferArgs, 2), new byte[] { 0x8B, 0x44, 0x24, 0x08, 0xC7, 0x40, 0x04 }, A(1234),
                    new byte[] { 0xC6, 0x40, 0x26, 5 }, Inc(BuildOffer), Ret));
                t.Resign = Place(Concat(Inc(Resign), Ret));
                t.ClearCoaches = Place(Concat(Inc(ClearCoaches), Ret));
                t.TakeOver = Place(Concat(StoreArgs(TakeOverArgs, 4), Inc(TakeOver), Ret));
                t.CopyContract = Place(Concat(StoreArgs(CopyContractArgs, 3), Inc(CopyContract), Ret));
                // thiscall, one argument: records ecx, cleans up its argument.
                t.ClearRequest = Place(Concat(new byte[] { 0x89, 0x0D }, A(R(ClearRequestThis)), Inc(ClearRequest), new byte[] { 0xC2, 0x04, 0x00 }));
                t.OfferCallSites = new[] { Place(new byte[5]) };

                this.Write(this.Stub, ManagerMove.BuildStub(this.Stub, t));
            }

            internal void Write(uint address, params byte[] bytes) => this.memory.Write(address, bytes);
            internal uint U32(uint address) => BitConverter.ToUInt32(this.memory.Read(address, 4), 0);
            internal byte Byte(uint address) => this.memory.Read(address, 1)[0];
            internal uint Rec(int slot) => this.U32(this.Record + (uint)slot * 4);
            internal uint[] Recs(int first, int count) => Enumerable.Range(first, count).Select(this.Rec).ToArray();
            internal uint Offer => this.Stub + ManagerMove.OfferOffset;

            internal void Request(uint country = 2, uint number = 7)
            {
                uint[] fields = { 1, country, number };
                this.Write(this.Stub + ManagerMove.ManagerOffset, fields.SelectMany(BitConverter.GetBytes).ToArray());
                this.Write(this.Stub + ManagerMove.FlagOffset, BitConverter.GetBytes(1u));
            }

            internal void Run() => Marshal.GetDelegateForFunctionPointer<StubEntry>(new IntPtr(this.Stub + ManagerMove.CodeOffset))();

            internal ManagerMove.Outcome Outcome => (ManagerMove.Outcome)this.U32(this.Stub + ManagerMove.OutcomeOffset);
        }

        [Fact]
        public void Stub_MovesTheManagerAsTheGameDoes_ThenOnlyJumpsOn()
        {
            var game = new Game();
            game.Write(game.Offer, Enumerable.Repeat((byte)0xEE, ManagerMoveCode.OfferSize).ToArray());
            game.Request();
            game.Run();

            Assert.Equal(ManagerMove.Outcome.Done, game.Outcome);
            Assert.Equal(0u, game.U32(game.Stub + ManagerMove.FlagOffset));
            // Offer: country 2, club 7, right away, kind 3, the rest zeroed before the game filled it.
            Assert.Equal(2, game.Byte(game.Offer));
            Assert.Equal(7u, game.U32(game.Offer) >> 16);
            Assert.Equal(0u, game.U32(game.Offer + ManagerMoveCode.OfferWhen) & 0xFFFF);
            Assert.Equal(3u, game.U32(game.Offer + ManagerMoveCode.OfferKind) & 0xFFFF);
            Assert.Equal(0u, game.U32(game.Offer + ManagerMoveCode.OfferSize - 4));
            Assert.Equal(new[] { game.Manager, game.Offer }, game.Recs(Game.BuildOfferArgs, 2));
            // FUN_006FD390(manager, 3, country, number); the contract from the offer; the request cleared on the manager.
            Assert.Equal(new uint[] { 1, 3, 2, 7 }, game.Recs(Game.TakeOverArgs, 4));
            Assert.Equal(new[] { game.Manager + ManagerMoveCode.ManagerContract, game.Offer + ManagerMoveCode.OfferContract, 0u },
                game.Recs(Game.CopyContractArgs, 3));
            Assert.Equal(game.Manager, game.Rec(Game.ClearRequestThis));
            Assert.Equal(5, game.Byte(game.Target + ManagerMoveCode.ClubSeasonGoal));
            // A one-season contract is raised to two.
            Assert.Equal((uint)ManagerMove.MinimumYears, game.U32(game.Manager + ManagerMoveCode.ManagerContract + ContractOffset.Years) & 0xFFFF);
            // Calls: club fetched three times and released as often, manager fetched twice and stored twice.
            Assert.Equal(new uint[] { 3, 3, 2, 2, 0, 1, 1, 1, 1, 1, 1, 1 }, game.Recs(0, 12));

            game.Run();
            Assert.Equal(2u, game.Rec(Game.Offers));
            Assert.Equal(1u, game.Rec(Game.TakeOver));
        }

        [Theory]
        [InlineData(1, 2)]
        [InlineData(2, 2)]
        [InlineData(4, 4)]
        public void Stub_GivesAContractOfAtLeastTwoSeasons(int offered, int expected)
        {
            var game = new Game();
            uint years = game.Manager + ManagerMoveCode.ManagerContract + ContractOffset.Years;
            // The stand-in CopyContract leaves the contract alone, so this is what the offer brought.
            game.Write(years, BitConverter.GetBytes((ushort)offered));
            game.Request();
            game.Run();

            Assert.Equal(ManagerMove.Outcome.Done, game.Outcome);
            Assert.Equal(expected, BitConverter.ToUInt16(BitConverter.GetBytes(game.U32(years)), 0));
        }

        [Fact]
        public void Stub_RefusesAClubOfAnotherHuman_AnUnknownClub_ABookedMove_AndHisOwnClub()
        {
            var game = new Game();
            game.Write(game.Target + ManagerMoveCode.ClubHuman, 2);
            game.Request();
            game.Run();
            Assert.Equal(ManagerMove.Outcome.Taken, game.Outcome);
            Assert.Equal(1u, game.Rec(Game.ReleaseClub));
            Assert.Equal(0u, game.Rec(Game.FetchManager));

            game.Request(country: 3);
            game.Run();
            Assert.Equal(ManagerMove.Outcome.NoClub, game.Outcome);
            Assert.Equal(1u, game.Rec(Game.ReleaseClub));

            game.Write(game.Target + ManagerMoveCode.ClubHuman, 0);
            game.Write(game.Manager + ManagerMoveCode.ManagerMovePending, 14);
            game.Request();
            game.Run();
            Assert.Equal(ManagerMove.Outcome.Booked, game.Outcome);
            Assert.Equal(1u, game.Rec(Game.ReleaseManager));

            game.Write(game.Manager + ManagerMoveCode.ManagerMovePending, 0);
            game.Request(country: 14, number: 1);
            game.Run();
            Assert.Equal(ManagerMove.Outcome.SameClub, game.Outcome);
            Assert.Equal(2u, game.Rec(Game.ReleaseManager));
            // Same country, other club: moves.
            game.Request(country: 14, number: 2);
            game.Run();
            Assert.Equal(ManagerMove.Outcome.Done, game.Outcome);

            Assert.Equal(1u, game.Rec(Game.Resign));
            Assert.Equal(5u, game.Rec(Game.Offers));
        }

        // Career with the managers' club Munich, Hamburg in a league and an amateur team (number 50).
        private static FakeGameMemory Clubs()
        {
            FakeGameMemory m = ClubSelectionTests.Clubs();
            m.Map(ManagerMoveCode.CountryKinds, A3Addresses.CountrySlots);
            m.Put(ManagerMoveCode.CountryKinds + 14, 1);
            uint Club(int number) => A3Addresses.ClubArray + (uint)(number * A3Addresses.ClubSize);
            foreach (int number in new[] { 1, 10, 50 })
                m.Put(Club(number) + ManagerMoveCode.ClubParent, 0xFF);
            A3GameTests.PutClub(m, 50, "1.FV München (A)");
            m.Put(Club(50) + ManagerMoveCode.ClubParent, 1);
            return m;
        }

        [Fact]
        public void JobTargets_AreLeagueClubsOfPlayedCountries_WithoutHumansAndAmateurs()
        {
            FakeGameMemory m = Clubs();
            var game = new A3Game(m);
            Assert.Equal(new[] { Hamburg }, game.JobTargets());

            m.Put(A3Addresses.ClubArray + 10u * A3Addresses.ClubSize + ManagerMoveCode.ClubLeague, 10);
            Assert.Empty(game.JobTargets());
            Assert.Empty(new A3Game(new FakeGameMemory()).JobTargets());
        }

        [Fact]
        public void JobView_RequestsTheMove_AndReportsTheOutcome() => StaThread.Run(() =>
        {
            FakeGameMemory m = Clubs();
            foreach (uint site in ManagerMoveCode.OfferCallSites)
            {
                m.Map(site, 5);
                m.Put(site, Call(site, ManagerMoveCode.Offers));
            }
            var moves = new ManagerMove(m, new TransferInjectorTests.FakeCode(m));
            var memory = new ProcessMemory();
            memory.mProc.Process = Process.GetCurrentProcess();
            using (var view = new JobView(memory, new A3Game(m)) { Moves = moves })
            {
                view.RefreshValues();
                Assert.Equal("1.FV München", TestHelpers.Get<Label>(view, "currentClub").Text);
                Assert.Equal("Deutschland", TestHelpers.Get<ComboBox>(view, "country").Text);
                Assert.Equal(new[] { "Hamburger FC" }, TestHelpers.Get<ComboBox>(view, "club").Items.Cast<object>().Select(i => i.ToString()));
                Label status = TestHelpers.Get<Label>(view, "status");
                Assert.Equal("", status.Text);

                TestHelpers.Click(TestHelpers.Get<Button>(view, "request"));
                Assert.Equal("Wechsel zu Hamburger FC angefordert, er geschieht beim nächsten Tagesabschluss.", status.Text);
                Assert.Equal(Hamburg, moves.Pending(1));
                view.RefreshValues();
                Assert.Equal("Wechsel zu Hamburger FC angefordert, er geschieht beim nächsten Tagesabschluss.", status.Text);

                uint stub = CallTarget(m, ManagerMoveCode.OfferCallSites[0]) - ManagerMove.CodeOffset;
                foreach (ManagerMove.Outcome outcome in new[] { ManagerMove.Outcome.Done, ManagerMove.Outcome.Taken, ManagerMove.Outcome.Booked,
                    ManagerMove.Outcome.SameClub, ManagerMove.Outcome.NoClub })
                {
                    m.PutUInt32(stub + ManagerMove.FlagOffset, 0);
                    m.PutUInt32(stub + ManagerMove.OutcomeOffset, (uint)outcome);
                    view.RefreshValues();
                    Assert.StartsWith(outcome == ManagerMove.Outcome.Done ? "Der Vereinswechsel ist vollzogen" : "Der Wechsel fiel aus", status.Text);
                }
                view.RefreshValues();
                Assert.Equal("", status.Text);

                // Without the hook nothing is requested.
                m.Put(ManagerMoveCode.OfferCallSites[0], 0x90, 0x90, 0x90, 0x90, 0x90);
                TestHelpers.Click(TestHelpers.Get<Button>(view, "request"));
                Assert.Equal("Der Wechsel ließ sich nicht anfordern.", status.Text);

                memory.mProc.Process = null;
                view.RefreshValues();
                Assert.Equal("Kein Spiel verbunden", status.Text);
            }
        });
    
        [Fact]
        public void JobView_WithoutAClub_StartsWithTheFirstCountry_AndHandlesEveryResult() => StaThread.Run(() =>
        {
            FakeGameMemory m = Clubs();
            foreach (uint site in ManagerMoveCode.OfferCallSites)
            {
                m.Map(site, 5);
                m.Put(site, Call(site, ManagerMoveCode.Offers));
            }
            var game = new A3Game(m);
            var memory = new ProcessMemory();
            memory.mProc.Process = Process.GetCurrentProcess();

            // Without the hook the page only shows.
            using (var view = new JobView(memory, game))
            {
                view.RefreshValues();
                Assert.Equal("", TestHelpers.Get<Label>(view, "status").Text);
                TestHelpers.Click(TestHelpers.Get<Button>(view, "request"));
                Assert.Empty(m.Writes);
                TestHelpers.Get<ComboBox>(view, "country").Items.Clear();
                TestHelpers.Invoke(view, "FillClubs");
                Assert.Empty(TestHelpers.Get<ComboBox>(view, "club").Items);
            }

            // The own club picked anyway.
            using (var view = new JobView(memory, game) { Moves = new ManagerMove(m, new TransferInjectorTests.FakeCode(m)) })
            {
                view.RefreshValues();
                ComboBox club = TestHelpers.Get<ComboBox>(view, "club");
                club.Items.Add(new ClubChoice("1.FV München", Munich));
                club.SelectedIndex = club.Items.Count - 1;
                TestHelpers.Click(TestHelpers.Get<Button>(view, "request"));
                Assert.Equal("Der Manager arbeitet schon für diesen Verein.", TestHelpers.Get<Label>(view, "status").Text);
            }

            // Writing fails.
            var readOnly = new ReadOnlyGameMemory(m);
            using (var view = new JobView(memory, new A3Game(readOnly)) { Moves = new ManagerMove(readOnly, new TransferInjectorTests.FakeCode(m)) })
            {
                view.RefreshValues();
                TestHelpers.Click(TestHelpers.Get<Button>(view, "request"));
                Assert.Equal("Fehler beim Anfordern", TestHelpers.Get<Label>(view, "status").Text);
            }

            // A manager without a club: no country of his, the first one is picked.
            m.PutUInt16(game.ManagerField(1, A3Addresses.ManagerClubCountry), 0);
            m.PutUInt16(game.ManagerField(1, A3Addresses.ManagerClubNumber), 0);
            using (var view = new JobView(memory, game))
            {
                view.RefreshValues();
                Assert.Equal("keiner", TestHelpers.Get<Label>(view, "currentClub").Text);
                Assert.Equal(0, TestHelpers.Get<ComboBox>(view, "country").SelectedIndex);
            }
        });
}
}
