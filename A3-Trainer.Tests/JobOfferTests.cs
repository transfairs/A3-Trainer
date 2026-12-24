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
    /// <summary>A job offer from a chosen club among the game's weekly offers.</summary>
    public class JobOfferTests
    {
        private static readonly ClubKey Munich = new ClubKey(14, 1), Hamburg = new ClubKey(14, 10);

        private static FakeGameMemory WithCallSite(FakeGameMemory m = null)
        {
            m = m ?? new FakeGameMemory();
            m.Map(JobOfferCode.OfferCallSite, 5);
            m.Put(JobOfferCode.OfferCallSite, Call(JobOfferCode.OfferCallSite, JobOfferCode.Offers));
            return m;
        }

        private static byte[] Call(uint site, uint target) =>
            new byte[] { 0xE8 }.Concat(BitConverter.GetBytes(unchecked((int)(target - (site + 5))))).ToArray();

        private static uint CallTarget(IGameMemory m, uint site) => unchecked((uint)(site + 5 + BitConverter.ToInt32(m.Read(site, 5), 1)));

        [Fact]
        public void Request_RedirectsTheCall_AndStoresTheOffer()
        {
            FakeGameMemory m = WithCallSite();
            var offers = new JobOffer(m, new TransferInjectorTests.FakeCode(m));
            Assert.Null(offers.Pending(1));
            Assert.False(offers.PendingForNewSeason(1));
            Assert.Equal(JobOffer.Outcome.None, offers.TakeOutcome());
            Assert.Equal(JobOffer.RequestResult.SameClub, offers.Request(1, Munich, Munich, false));
            Assert.Null(m.WrittenAt(JobOfferCode.OfferCallSite + 1));

            Assert.Equal(JobOffer.RequestResult.Requested, offers.Request(1, Munich, Hamburg, true));
            uint stub = CallTarget(m, JobOfferCode.OfferCallSite) - JobOffer.CodeOffset;
            Assert.Equal(JobOffer.Signature, m.Read(stub, JobOffer.Signature.Length));
            Assert.Equal(new uint[] { 1, 0, 1, 14, 10, 1 }, Enumerable.Range(0, 6).Select(i => m.ReadUInt32(stub + 8 + (uint)i * 4)).ToArray());
            Assert.Equal(Hamburg, offers.Pending(1));
            Assert.True(offers.PendingForNewSeason(1));
            Assert.Null(offers.Pending(2));
            Assert.Equal(JobOffer.Outcome.None, offers.TakeOutcome());

            // A second request goes into the same stub.
            Assert.Equal(JobOffer.RequestResult.Requested, offers.Request(2, Munich, new ClubKey(14, 3), false));
            Assert.Equal(stub, CallTarget(m, JobOfferCode.OfferCallSite) - JobOffer.CodeOffset);
            Assert.False(offers.PendingForNewSeason(2));

            m.PutUInt32(stub + JobOffer.FlagOffset, 0);
            m.PutUInt32(stub + JobOffer.OutcomeOffset, (uint)JobOffer.Outcome.Offered);
            Assert.Equal(JobOffer.Outcome.Offered, offers.TakeOutcome());
            Assert.Equal(JobOffer.Outcome.None, offers.TakeOutcome());
        }

        [Fact]
        public void Request_LeavesForeignCodeAlone()
        {
            FakeGameMemory m = WithCallSite();
            m.Put(JobOfferCode.OfferCallSite, Call(JobOfferCode.OfferCallSite, 0x00401000));
            Assert.Equal(JobOffer.RequestResult.HookFailed, new JobOffer(m, new TransferInjectorTests.FakeCode(m)).Request(1, Munich, Hamburg, false));
            m.Put(JobOfferCode.OfferCallSite, 0x90, 0x90, 0x90, 0x90, 0x90);
            Assert.Equal(JobOffer.RequestResult.HookFailed, new JobOffer(m, new TransferInjectorTests.FakeCode(m)).Request(1, Munich, Hamburg, false));

            FakeGameMemory fresh = WithCallSite();
            Assert.Equal(JobOffer.RequestResult.HookFailed,
                new JobOffer(fresh, new TransferInjectorTests.FakeCode(fresh) { Refuse = true }).Request(1, Munich, Hamburg, false));
            Assert.Equal(JobOffer.RequestResult.HookFailed,
                new JobOffer(fresh, new TransferInjectorTests.FakeCode(fresh) { RefuseWrites = true }).Request(1, Munich, Hamburg, false));
            Assert.Null(new JobOffer(new FakeGameMemory(), null).Pending(1));
            Assert.Equal(JobOffer.Outcome.None, new JobOffer(new FakeGameMemory(), null).TakeOutcome());
        }

        [Fact]
        public void BuildStub_FitsAndStartsWithTheSignature()
        {
            byte[] stub = JobOffer.BuildStub(0x10000000, JobOffer.Game);
            Assert.Equal(JobOffer.StubSize, stub.Length);
            Assert.Equal(JobOffer.Signature, stub.Take(JobOffer.Signature.Length));
        }

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate void StubEntry();

        // Stand-ins for the game in this process: manager 2 at Munich (country 14 / 1), clubs of country 2 as targets,
        // the two lists of interested clubs and recording versions of every function the stub calls.
        private sealed class Game
        {
            internal readonly uint Stub, Record, Manager, Target, NowList, SeasonList, Appointments;
            private readonly LiveGameMemory memory;
            private readonly ProcessMemory process = new ProcessMemory();

            // Record slots (dwords): call counters, then arguments.
            internal const int FetchClub = 0, ReleaseClub = 1, FetchManager = 2, ReleaseManager = 3, HasAppointment = 4, Offers = 5,
                AppointmentThis = 6, AppointmentManager = 7, AppointmentAnswer = 8;

            internal Game()
            {
                Assert.True(this.process.OpenProcess(Process.GetCurrentProcess().Id));
                this.memory = new LiveGameMemory(this.process);
                uint block = this.memory.AllocateExecutable(JobOffer.StubSize + 0x4000).Value;
                this.Stub = block;
                uint code = block + JobOffer.StubSize;
                this.Record = code + 0x1000;
                uint clubTable = code + 0x1100;
                this.Manager = code + 0x1200;
                this.Target = code + 0x2000;
                this.NowList = code + 0x3000;
                this.SeasonList = code + 0x3100;
                this.Appointments = code + 0x3200;
                this.Write(clubTable + 2 * 4, BitConverter.GetBytes(this.Target));
                this.Write(clubTable + 14 * 4, BitConverter.GetBytes(this.Target + 0x800));
                this.Write(this.Manager + ManagerMoveCode.ManagerCountry, BitConverter.GetBytes((ushort)14));
                this.Write(this.Manager + ManagerMoveCode.ManagerClub, BitConverter.GetBytes((ushort)1));

                uint R(int slot) => this.Record + (uint)slot * 4;
                byte[] A(uint a) => BitConverter.GetBytes(a);
                byte[] Inc(int slot) => new byte[] { 0xFF, 0x05 }.Concat(A(R(slot))).ToArray();
                byte[] Concat(params byte[][] parts) => parts.SelectMany(p => p).ToArray();
                byte[] Ret = { 0xC3 };

                var t = new JobOffer.Targets { NowList = this.NowList, SeasonList = this.SeasonList, Appointments = this.Appointments };
                uint next = code;
                uint Place(byte[] bytes) { uint at = next; this.Write(at, bytes); next += 0x60; return at; }

                t.Offers = Place(Concat(Inc(Offers), Ret));
                t.FetchClub = Place(Concat(new byte[] { 0x8B, 0x44, 0x24, 0x04, 0x8B, 0x04, 0x85 }, A(clubTable), Inc(FetchClub), Ret));
                t.ReleaseClub = Place(Concat(Inc(ReleaseClub), Ret));
                t.FetchManager = Place(Concat(new byte[] { 0xB8 }, A(this.Manager), Inc(FetchManager), Ret));
                t.ReleaseManager = Place(Concat(Inc(ReleaseManager), Ret));
                // thiscall (ecx; manager), ret 4: records both, answers from a record slot.
                t.HasAppointment = Place(Concat(new byte[] { 0x89, 0x0D }, A(R(AppointmentThis)),
                    new byte[] { 0x8B, 0x44, 0x24, 0x04, 0xA3 }, A(R(AppointmentManager)),
                    new byte[] { 0xA1 }, A(R(AppointmentAnswer)), Inc(HasAppointment), new byte[] { 0xC2, 0x04, 0x00 }));
                t.OfferCallSite = Place(new byte[5]);

                this.Write(this.Stub, JobOffer.BuildStub(this.Stub, t));
            }

            internal void Write(uint address, params byte[] bytes) => this.memory.Write(address, bytes);
            internal uint U32(uint address) => BitConverter.ToUInt32(this.memory.Read(address, 4), 0);
            internal uint Rec(int slot) => this.U32(this.Record + (uint)slot * 4);
            internal uint[] Recs(int first, int count) => Enumerable.Range(first, count).Select(this.Rec).ToArray();

            internal void Request(uint country = 2, uint number = 7, bool newSeason = false, uint manager = 2)
            {
                uint[] fields = { manager, country, number, newSeason ? 1u : 0u };
                this.Write(this.Stub + JobOffer.ManagerOffset, fields.SelectMany(BitConverter.GetBytes).ToArray());
                this.Write(this.Stub + JobOffer.FlagOffset, BitConverter.GetBytes(1u));
            }

            internal void Run() => Marshal.GetDelegateForFunctionPointer<StubEntry>(new IntPtr(this.Stub + JobOffer.CodeOffset))();

            internal JobOffer.Outcome Outcome => (JobOffer.Outcome)this.U32(this.Stub + JobOffer.OutcomeOffset);

            // Manager 2's list: (country, club) pairs as the game keeps them.
            internal void PutList(uint list, params (int Country, int Club)[] entries)
            {
                this.Write(list + 2, BitConverter.GetBytes((ushort)entries.Length));
                uint at = list + JobOfferCode.ListEntries + JobOfferCode.ListStride;
                foreach ((int country, int club) in entries)
                {
                    this.Write(at, (byte)country, 0, (byte)club, (byte)(club >> 8), 3, 0);
                    at += JobOfferCode.EntrySize;
                }
            }

            internal (int Country, int Club)[] List(uint list)
            {
                int count = (int)(this.U32(list + 2) & 0xFFFF);
                uint at = list + JobOfferCode.ListEntries + JobOfferCode.ListStride;
                return Enumerable.Range(0, count).Select(i =>
                {
                    byte[] e = this.memory.Read(at + (uint)(i * JobOfferCode.EntrySize), JobOfferCode.EntrySize);
                    Assert.Equal(3, BitConverter.ToUInt16(e, 4));
                    return ((int)e[0], (int)BitConverter.ToUInt16(e, 2));
                }).ToArray();
            }
        }

        [Fact]
        public void Stub_PutsTheClubFirst_InTheListForRightAway()
        {
            var game = new Game();
            game.PutList(game.NowList, (14, 5), (14, 6));
            game.Request();
            game.Run();

            Assert.Equal(JobOffer.Outcome.Offered, game.Outcome);
            Assert.Equal(0u, game.U32(game.Stub + JobOffer.FlagOffset));
            Assert.Equal(new[] { (2, 7), (14, 5), (14, 6) }, game.List(game.NowList));
            Assert.Equal(new[] { game.Appointments, 2u }, game.Recs(Game.AppointmentThis, 2));
            // Club fetched and released, manager fetched and released, then on to the offers.
            Assert.Equal(new uint[] { 1, 1, 1, 1, 1, 1 }, game.Recs(0, 6));

            // Without a request it only jumps on.
            game.Run();
            Assert.Equal(new uint[] { 1, 1, 1, 1, 1, 2 }, game.Recs(0, 6));
        }

        [Fact]
        public void Stub_DropsTheThirdClub_AndMovesAListedClubToTheFront()
        {
            var game = new Game();
            game.PutList(game.NowList, (14, 5), (14, 6), (14, 8));
            game.Request();
            game.Run();
            Assert.Equal(new[] { (2, 7), (14, 5), (14, 6) }, game.List(game.NowList));

            game.Request(number: 300 % 256 + 256);   // a club number above 255
            game.Run();
            Assert.Equal(new[] { (2, 300), (2, 7), (14, 5) }, game.List(game.NowList));

            game.Request(country: 14, number: 5);
            game.Run();
            Assert.Equal(new[] { (14, 5), (2, 300), (2, 7) }, game.List(game.NowList));

            game.PutList(game.NowList);
            game.Request();
            game.Run();
            Assert.Equal(new[] { (2, 7) }, game.List(game.NowList));
        }

        [Fact]
        public void Stub_ForTheNewSeason_UsesTheSeasonList_AndEmptiesTheOneForRightAway()
        {
            var game = new Game();
            game.PutList(game.NowList, (14, 5));
            game.PutList(game.SeasonList, (14, 6), (2, 7));
            game.Request(newSeason: true);
            game.Run();

            Assert.Equal(JobOffer.Outcome.Offered, game.Outcome);
            Assert.Empty(game.List(game.NowList));
            Assert.Equal(new[] { (2, 7), (14, 6) }, game.List(game.SeasonList));
        }

        [Fact]
        public void Stub_RefusesWhatTheGameWouldNotOffer()
        {
            var game = new Game();
            game.PutList(game.NowList, (14, 5));

            game.Write(game.Target + ManagerMoveCode.ClubHuman, 1);
            game.Request();
            game.Run();
            Assert.Equal(JobOffer.Outcome.Taken, game.Outcome);
            Assert.Equal(0u, game.Rec(Game.FetchManager));
            game.Write(game.Target + ManagerMoveCode.ClubHuman, 0);

            game.Request(country: 3);
            game.Run();
            Assert.Equal(JobOffer.Outcome.NoClub, game.Outcome);

            game.Request(country: 14, number: 1);
            game.Run();
            Assert.Equal(JobOffer.Outcome.SameClub, game.Outcome);

            game.Write(game.Manager + ManagerMoveCode.ManagerMovePending, 14);
            game.Request();
            game.Run();
            Assert.Equal(JobOffer.Outcome.Booked, game.Outcome);
            game.Write(game.Manager + ManagerMoveCode.ManagerMovePending, 0);

            game.Write(game.Record + Game.AppointmentAnswer * 4, BitConverter.GetBytes(1u));
            game.Request();
            game.Run();
            Assert.Equal(JobOffer.Outcome.Appointment, game.Outcome);
            game.Write(game.Record + Game.AppointmentAnswer * 4, BitConverter.GetBytes(0u));

            game.Write(game.Manager + ManagerMoveCode.ManagerCountry, 0, 0);
            game.Request();
            game.Run();
            Assert.Equal(JobOffer.Outcome.NoJob, game.Outcome);

            // Nothing was added; every manager fetched was released.
            Assert.Equal(new[] { (14, 5) }, game.List(game.NowList));
            Assert.Equal(game.Rec(Game.FetchManager), game.Rec(Game.ReleaseManager));
            Assert.Equal(6u, game.Rec(Game.Offers));
        }

        // Career with the managers' club Munich and Hamburg in a league.
        private static FakeGameMemory Clubs()
        {
            FakeGameMemory m = ClubSelectionTests.Clubs();
            m.Map(ManagerMoveCode.CountryKinds, A3Addresses.CountrySlots);
            m.Put(ManagerMoveCode.CountryKinds + 14, 1);
            foreach (int number in new[] { 1, 10 })
                m.Put(A3Addresses.ClubArray + (uint)(number * A3Addresses.ClubSize) + ManagerMoveCode.ClubParent, 0xFF);
            foreach (uint site in ManagerMoveCode.OfferCallSites)
            {
                m.Map(site, 5);
                m.Put(site, Call(site, ManagerMoveCode.Offers));
            }
            return WithCallSite(m);
        }

        private static ProcessMemory Attached()
        {
            var memory = new ProcessMemory();
            memory.mProc.Process = Process.GetCurrentProcess();
            return memory;
        }

        [Fact]
        public void JobView_RequestsAnOffer_AndReportsTheOutcome() => StaThread.Run(() =>
        {
            FakeGameMemory m = Clubs();
            var offers = new JobOffer(m, new TransferInjectorTests.FakeCode(m));
            using (var view = new JobView(Attached(), new A3Game(m)) { Moves = new ManagerMove(m, new TransferInjectorTests.FakeCode(m)), Offers = offers })
            {
                view.RefreshValues();
                ComboBox kind = TestHelpers.Get<ComboBox>(view, "kind");
                Button request = TestHelpers.Get<Button>(view, "request");
                Label note = TestHelpers.Get<Label>(view, "note");
                Label status = TestHelpers.Get<Label>(view, "status");
                Assert.Equal("Sofort wechseln", kind.Text);
                Assert.StartsWith("Der Manager tritt", note.Text);

                kind.SelectedIndex = 2;
                Assert.Equal("Angebot anfordern", request.Text);
                Assert.Contains("zur neuen Saison", note.Text);
                TestHelpers.Click(request);
                Assert.Equal("Angebot von Hamburger FC zur neuen Saison angefordert, es kommt beim nächsten Wochenwechsel.", status.Text);
                Assert.Equal(Hamburg, offers.Pending(1));
                view.RefreshValues();
                Assert.Equal("Angebot von Hamburger FC zur neuen Saison angefordert, es kommt beim nächsten Wochenwechsel.", status.Text);

                kind.SelectedIndex = 1;
                TestHelpers.Click(request);
                Assert.Equal("Angebot von Hamburger FC mit sofortigem Antritt angefordert, es kommt beim nächsten Wochenwechsel.", status.Text);
                Assert.False(offers.PendingForNewSeason(1));

                uint stub = CallTarget(m, JobOfferCode.OfferCallSite) - JobOffer.CodeOffset;
                foreach (JobOffer.Outcome outcome in Enum.GetValues(typeof(JobOffer.Outcome)).Cast<JobOffer.Outcome>().Skip(1))
                {
                    m.PutUInt32(stub + JobOffer.FlagOffset, 0);
                    m.PutUInt32(stub + JobOffer.OutcomeOffset, (uint)outcome);
                    view.RefreshValues();
                    Assert.StartsWith(outcome == JobOffer.Outcome.Offered ? "Das Angebot ist im Spiel eingetroffen" : "Das Angebot fiel aus", status.Text);
                }
                view.RefreshValues();
                Assert.Equal("", status.Text);

                // The own club picked anyway, a missing hook, then back to the direct move.
                ComboBox club = TestHelpers.Get<ComboBox>(view, "club");
                club.Items.Add(new ClubChoice("1.FV München", Munich));
                club.SelectedIndex = club.Items.Count - 1;
                TestHelpers.Click(request);
                Assert.Equal("Der Manager arbeitet schon für diesen Verein.", status.Text);
                club.SelectedIndex = 0;
                m.Put(JobOfferCode.OfferCallSite, 0x90, 0x90, 0x90, 0x90, 0x90);
                TestHelpers.Click(request);
                Assert.Equal("Das Angebot ließ sich nicht anfordern.", status.Text);

                kind.SelectedIndex = 0;
                Assert.Equal("Wechsel anfordern", request.Text);
                TestHelpers.Click(request);
                Assert.StartsWith("Wechsel zu Hamburger FC angefordert", status.Text);
            }
        });

        [Fact]
        public void JobView_OffersNeedAClub_AWritableGame_AndTheHook() => StaThread.Run(() =>
        {
            FakeGameMemory m = Clubs();
            var game = new A3Game(m);

            // Writing fails.
            var readOnly = new ReadOnlyGameMemory(m);
            using (var view = new JobView(Attached(), new A3Game(readOnly)) { Offers = new JobOffer(readOnly, new TransferInjectorTests.FakeCode(m)) })
            {
                view.RefreshValues();
                TestHelpers.Get<ComboBox>(view, "kind").SelectedIndex = 1;
                TestHelpers.Click(TestHelpers.Get<Button>(view, "request"));
                Assert.Equal("Fehler beim Anfordern", TestHelpers.Get<Label>(view, "status").Text);
            }

            // Without the offers only the direct move can be requested.
            using (var view = new JobView(Attached(), game))
            {
                view.RefreshValues();
                TestHelpers.Get<ComboBox>(view, "kind").SelectedIndex = 1;
                Assert.False(TestHelpers.Get<Button>(view, "request").Enabled);
                TestHelpers.Click(TestHelpers.Get<Button>(view, "request"));
                Assert.Empty(m.Writes);
            }

            // A manager without a club gets no offers.
            m.PutUInt16(game.ManagerField(1, A3Addresses.ManagerClubCountry), 0);
            m.PutUInt16(game.ManagerField(1, A3Addresses.ManagerClubNumber), 0);
            using (var view = new JobView(Attached(), game) { Offers = new JobOffer(m, new TransferInjectorTests.FakeCode(m)) })
            {
                view.RefreshValues();
                TestHelpers.Get<ComboBox>(view, "kind").SelectedIndex = 2;
                TestHelpers.Click(TestHelpers.Get<Button>(view, "request"));
                Assert.Equal("Angebote bekommt nur ein Manager mit Verein.", TestHelpers.Get<Label>(view, "status").Text);
            }
        });
    }
}
