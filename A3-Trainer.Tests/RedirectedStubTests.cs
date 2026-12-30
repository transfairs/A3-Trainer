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
    /// <summary>What the tests of the licence and transfer rules share.</summary>
    internal static class Calls
    {
        internal static byte[] Rel32(uint site, uint target) =>
            new byte[] { 0xE8 }.Concat(BitConverter.GetBytes(unchecked((int)(target - (site + 5))))).ToArray();

        internal static void Put(FakeGameMemory m, uint site, uint target)
        {
            m.Map(site, 5);
            m.Put(site, Rel32(site, target));
        }

        /// <summary>A fake game with the calls of both features and the game's licence limits.</summary>
        internal static FakeGameMemory Game()
        {
            var m = new FakeGameMemory();
            foreach (uint site in LicenceRules.Game.CallSites)
                Put(m, site, LicenceRules.Game.Original);
            TransferRules.Targets t = TransferRules.Game;
            Put(m, t.StoreSite, t.Store);
            Put(m, t.ChanceSite, t.Chance);
            Put(m, t.WishSite, t.Bidder);
            Put(m, t.BidderSite, t.Bidder);
            Put(m, t.OfferSite, t.Offer);
            Put(m, t.TransferSite, t.Transfer);
            PutLimits(m);
            return m;
        }

        internal static void PutLimits(FakeGameMemory m)
        {
            foreach (KeyValuePair<uint, uint> value in new Dictionary<uint, uint>
            {
                { 0x00A3B2BC, 24000000 }, { 0x00A3B2CC, 12000000 }, { 0x00A3B2D0, 10000000 }, { 0x00A3B2E4, 6000000 },
                { 0x00A3B2F4, 4000000 }, { 0x00A3B308, 3000000 }, { 0x00A3B330, 1000000 }, { 0x00A3B37C, 100000 },
            })
                m.PutUInt32(value.Key, value.Value);
        }

        internal static ProcessMemory ThisProcess()
        {
            var process = new ProcessMemory();
            Assert.True(process.OpenProcess(Process.GetCurrentProcess().Id));
            return process;
        }

        internal static byte[] Join(params object[] parts) => parts.SelectMany(p => p is byte[] bytes ? bytes : BitConverter.GetBytes((uint)p)).ToArray();
    }

    /// <summary>Own debt limits for the licence.</summary>
    public class LicenceRulesTests
    {
        private static LicenceLimit Limit(int safe, int none) => new LicenceLimit { Safe = safe, None = none };
        private static LicenceLimit[] Good() => new[] { Limit(5000000, 10000000), Limit(1000000, 2000000), Limit(0, 100) };
        private static int[] Values(IEnumerable<LicenceLimit> limits) => limits.SelectMany(l => new[] { l.Safe, l.None }).ToArray();

        [Fact]
        public void Set_RedirectsEveryCall_AndNullSwitchesOff()
        {
            FakeGameMemory m = Calls.Game();
            var code = new TransferInjectorTests.FakeCode(m);
            var rules = new LicenceRules(m, code);
            Assert.Null(rules.Current());
            Assert.True(rules.Set(null));
            Assert.Empty(m.Writes);

            Assert.True(rules.Set(Good()));
            Assert.Equal(Values(Good()), Values(rules.Current()));
            uint[] targets = LicenceRules.Game.CallSites.Select(s => s + 5 + m.ReadUInt32(s + 1)).ToArray();
            Assert.Single(targets.Distinct());

            // A trainer started later finds the stub; a call set back by hand is sent to it again.
            Calls.Put(m, LicenceRules.Game.CallSites[0], LicenceRules.Game.Original);
            var later = new LicenceRules(m, code);
            Assert.True(later.Set(new[] { Limit(1, 2), Limit(3, 4), Limit(5, 5) }));
            Assert.Equal(new[] { 1, 2, 3, 4, 5, 5 }, Values(rules.Current()));
            Assert.Equal(targets, LicenceRules.Game.CallSites.Select(s => s + 5 + m.ReadUInt32(s + 1)));
            Assert.True(rules.Set(null));
            Assert.Null(rules.Current());
        }

        [Fact]
        public void Set_RefusesBadLimits_ForeignCode_AndMissingMemory()
        {
            FakeGameMemory m = Calls.Game();
            var rules = new LicenceRules(m, new TransferInjectorTests.FakeCode(m));
            foreach (LicenceLimit[] bad in new[]
            {
                new[] { Limit(0, 1) }, new[] { Limit(-1, 1), Limit(0, 1), Limit(0, 1) }, new[] { Limit(2, 1), Limit(0, 1), Limit(0, 1) },
                new[] { Limit(0, LicenceLimit.Max + 1), Limit(0, 1), Limit(0, 1) },
            })
                Assert.False(rules.Set(bad));
            Assert.Empty(m.Writes);

            Calls.Put(m, LicenceRules.Game.CallSites[2], 0x00401000);   // someone else's code
            Assert.False(rules.Set(Good()));
            m.Put(LicenceRules.Game.CallSites[2], 0x90);
            Assert.False(rules.Set(Good()));
            Assert.Null(rules.Current());
            Assert.False(new LicenceRules(new FakeGameMemory(), null).Set(Good()));

            m = Calls.Game();
            Assert.False(new LicenceRules(m, new TransferInjectorTests.FakeCode(m) { Refuse = true }).Set(Good()));
            Assert.False(new LicenceRules(m, new TransferInjectorTests.FakeCode(m) { RefuseWrites = true }).Set(Good()));
        }

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int Chance(uint club);

        [Theory]
        [InlineData(0, 1000L, 14)]
        [InlineData(0, 0L, 14)]
        [InlineData(0, -5000000L, 14)]
        [InlineData(0, -7500000L, 14)]
        [InlineData(0, -9999999L, 14)]
        [InlineData(0, -10000000L, 14)]
        [InlineData(0, -3000000000L, 14)]
        [InlineData(0, -9000000000L, 14)]
        [InlineData(0, 9000000000L, 14)]
        [InlineData(1, -1250000L, 14)]
        [InlineData(2, -50L, 14)]
        [InlineData(5, -51L, 14)]
        [InlineData(10, -100L, 14)]
        [InlineData(0, -9000000000L, 16)]
        public void Stub_GivesTheChanceTheTrainerShows(int level, long wealth, int country)
        {
            var memory = new LiveGameMemory(Calls.ThisProcess());
            uint block = memory.AllocateExecutable(0x1000).Value;
            uint site = block, original = block + 0x40, wealthCode = block + 0x60, club = block + 0x200;
            // push [esp+4]; call original; add esp, 4; ret
            memory.Write(block, Calls.Join(new byte[] { 0xFF, 0x74, 0x24, 0x04 }, Calls.Rel32(site + 4, original), new byte[] { 0x83, 0xC4, 0x04, 0xC3 }));
            memory.Write(original, Calls.Join(new byte[] { 0xB8 }, 77u, new byte[] { 0xC3 }));
            memory.Write(wealthCode, Calls.Join(new byte[] { 0xB8 }, unchecked((uint)wealth), new byte[] { 0xBA }, unchecked((uint)(wealth >> 32)), new byte[] { 0xC3 }));
            memory.Write(club + 0x104, new[] { (byte)country, (byte)level });
            var rules = new LicenceRules(memory, memory, new LicenceRules.Targets { CallSites = new[] { site + 4 }, Original = original, Wealth = wealthCode });
            Assert.True(rules.Set(Good()));
            var run = Marshal.GetDelegateForFunctionPointer<Chance>(new IntPtr(block));
            Assert.Equal(country == 14 ? Good()[Math.Min(level, 2)].Chance(wealth) : 77, run(club));
            Assert.True(rules.Set(null));
            Assert.Equal(77, run(club));
        }

        [Theory]
        [InlineData(-5000000L, 100)]
        [InlineData(-7500000L, 50)]
        [InlineData(-10000000L, 0)]
        public void OwnLimits_FallEvenly(long wealth, int expected) => Assert.Equal(expected, Good()[0].Chance(wealth));

        [Theory]
        // level, wealth, crowd, power, computer, first season, start, expected
        [InlineData(0, -11999999L, 3, 2, true, false, 0L, 100)]
        [InlineData(0, -12000000L, 3, 2, true, false, 0L, 100)]
        [InlineData(0, -15000000L, 3, 2, true, false, 0L, 70)]
        [InlineData(0, -15000000L, 0, 1, true, false, 0L, 85)]
        [InlineData(0, -15000000L, 5, 6, false, false, 0L, 55)]
        [InlineData(0, -15000000L, 5, 6, true, false, 0L, 100)]      // rich computer club
        [InlineData(0, -23000000L, 3, 2, true, false, 0L, 0)]
        [InlineData(0, -24000001L, 0, 0, true, false, 0L, 0)]
        [InlineData(0, -15000000L, 3, 2, true, true, -16000000L, 100)]
        [InlineData(0, -15000000L, 3, 2, true, true, -15000000L, 70)]
        [InlineData(0, -15000000L, 3, 2, true, true, -9000000L, 70)]
        [InlineData(1, -8000000L, 3, 2, true, false, 0L, 80)]
        [InlineData(1, -12000001L, 3, 2, true, false, 0L, 0)]
        [InlineData(2, -1000000L, 3, 2, true, false, 0L, 100)]
        [InlineData(3, -1251066L, 3, 2, true, true, -20000000L, 95)]
        [InlineData(4, -4000000L, 0, 0, true, false, 0L, 0)]
        public void GameChance_FollowsTheGame(int level, long wealth, int crowd, int power, bool computer, bool first, long start, int expected)
        {
            FakeGameMemory m = Calls.Game();
            LicenceLimit limit = new A3Game(m).GameLicenceLimits()[Math.Min(level, 2)];
            Assert.Equal(expected, LicenceOutlook.GameChance(level, wealth, limit, 100000, new LicenceOutlook.Circumstances
            {
                FanCrowd = crowd, FinancialPower = power, Computer = computer, FirstSeason = first, StartWealth = start, FirstSeasonDebts = 10000000,
            }));
        }
    }

    /// <summary>The computer clubs' transfers.</summary>
    public class TransferRulesTests
    {
        private static readonly int[] Safe = { 12000000, 6000000, 1000000 };

        private static ComputerTransfers Own(int activity = 150, int from = -2, int to = 3, bool power = false, bool means = true) =>
            new ComputerTransfers { Activity = activity, OwnStrength = true, From = from, To = to, ByFinancialPower = power, WithinMeans = means };

        private static object[] Values(ComputerTransfers r) => new object[] { r.Activity, r.OwnStrength, r.From, r.To, r.ByFinancialPower, r.WithinMeans };

        [Fact]
        public void Set_StoresTheRules_AndTheGamesOwnNeedNoStub()
        {
            FakeGameMemory m = Calls.Game();
            var rules = new TransferRules(m, new TransferInjectorTests.FakeCode(m));
            Assert.True(rules.Current().IsGame);
            Assert.True(rules.Set(new ComputerTransfers(), Safe));
            Assert.Empty(m.Writes);

            Assert.True(rules.Set(Own(power: true), Safe));
            Assert.Equal(Values(Own(power: true)), Values(rules.Current()));
            Assert.True(rules.Set(new ComputerTransfers(), Safe));
            Assert.True(rules.Current().IsGame);
            Assert.Equal(Values(Own()), Values(Own().Clone()));
        }

        [Fact]
        public void Set_RefusesBadValues_AndForeignCode()
        {
            FakeGameMemory m = Calls.Game();
            var rules = new TransferRules(m, new TransferInjectorTests.FakeCode(m));
            foreach (ComputerTransfers bad in new[] { Own(-1), Own(501), Own(from: -10), Own(to: 10), Own(from: 2, to: 1) })
                Assert.False(rules.Set(bad, Safe));
            foreach (int[] bad in new[] { new[] { 1 }, new[] { -1, 0, 0 }, new[] { 0, 0, LicenceLimit.Max + 1 } })
                Assert.False(rules.Set(Own(), bad));
            Assert.Empty(m.Writes);
            Calls.Put(m, TransferRules.Game.OfferSite, 0x00401000);
            Assert.False(rules.Set(Own(), Safe));
        }

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int Run(uint a, uint b, uint c, uint d, uint e, uint f);

        // The stub in this process with small stand-ins for the game's functions around it.
        private sealed class Bench
        {
            private readonly LiveGameMemory memory = new LiveGameMemory(Calls.ThisProcess());
            private readonly uint block;
            private readonly TransferRules.Targets t;
            internal readonly uint Club, Needs, Negotiation;
            internal readonly TransferRules Rules;

            internal Bench(long balance, long wealth, int average = 749, int random = 0, int price = 0, int bidder = 1)
            {
                this.block = this.memory.AllocateExecutable(0x4000).Value;
                uint next = this.block + 0x400;
                uint Code(params object[] parts)
                {
                    uint at = next;
                    this.memory.Write(at, Calls.Join(parts));
                    next += 0x20;
                    return at;
                }
                uint Returns(long value, params byte[] ret) => Code(new byte[] { 0xB8 }, unchecked((uint)value), new byte[] { 0xBA }, unchecked((uint)(value >> 32)), ret);
                this.Club = this.block + 0x1000;
                this.Needs = this.block + 0x3000;
                this.Negotiation = this.block + 0x3100;
                byte[] ret0 = { 0xC3 }, ret4 = { 0xC2, 4, 0 };
                this.t = new TransferRules.Targets
                {
                    Store = Returns(1, ret4), Chance = Returns(30, ret4), Bidder = Returns(bidder, ret0), Offer = Returns(0, ret0), Transfer = Returns(55, ret0),
                    Average = Returns(average, ret0), Random = Returns(random, ret0), Balance = Returns(balance, ret0), Wealth = Returns(wealth, ret0),
                    Price = Returns(price, ret0), Load = Returns(this.Club, ret0), Release = Returns(0, ret0),
                    Agreed = this.block + 0x3800, OfferUnit = this.block + 0x3700,
                };
                // Thiscall sites: mov ecx, [esp+4]; push [esp+8]; call; ret. Cdecl ones push all six arguments again.
                uint This(int slot, uint target) { uint at = this.block + (uint)(slot * 0x30); this.memory.Write(at, Calls.Join(new byte[] { 0x8B, 0x4C, 0x24, 4, 0xFF, 0x74, 0x24, 8 }, Calls.Rel32(at + 8, target), ret0)); return at + 8; }
                uint Plain(int slot, uint target)
                {
                    uint at = this.block + (uint)(slot * 0x30);
                    byte[] push = Enumerable.Repeat(new byte[] { 0xFF, 0x74, 0x24, 0x18 }, 6).SelectMany(p => p).ToArray();
                    this.memory.Write(at, Calls.Join(push, Calls.Rel32(at + 24, target), new byte[] { 0x83, 0xC4, 24, 0xC3 }));
                    return at + 24;
                }
                this.t.StoreSite = This(0, this.t.Store);
                this.t.ChanceSite = This(1, this.t.Chance);
                this.t.WishSite = Plain(2, this.t.Bidder);
                this.t.BidderSite = Plain(3, this.t.Bidder);
                this.t.OfferSite = Plain(4, this.t.Offer);
                this.t.TransferSite = Plain(5, this.t.Transfer);
                this.memory.Write(this.Club + 0x103, new byte[] { 7, 14, 0 });
                this.PutInt(this.t.OfferUnit, 1000);
                this.Rules = new TransferRules(this.memory, this.memory, this.t);
            }

            internal void PutInt(uint at, int value) => this.memory.Write(at, BitConverter.GetBytes(value));
            internal void Put(uint at, params byte[] data) => this.memory.Write(at, data);
            internal int Int(uint at) => BitConverter.ToInt32(this.memory.Read(at, 4), 0);
            internal byte[] Bytes(uint at, int count) => this.memory.Read(at, count);
            internal int Call(int slot, uint a, uint b, uint c = 0, uint d = 0) =>
                Marshal.GetDelegateForFunctionPointer<Run>(new IntPtr(this.block + slot * 0x30))(a, b, c, d, 0, 0);

            internal void Agree(params byte[][] transfers)
            {
                this.Put(this.t.Agreed, Calls.Join(BitConverter.GetBytes(transfers.Length), transfers.SelectMany(x => x).ToArray()));
            }

            internal void PutNeeds(int budget, int count)
            {
                this.PutInt(this.Needs, budget);
                this.Put(this.Needs + 0x12, (byte)count, 0, 2, 9, 5, 0, 1, 1, 5, 9, 5, 0, 1, 2, 8, 9, 1, 0, 1, 1);
            }
        }

        private static byte[] Agreed(int player, byte buyerCountry, byte buyer, int fee, byte loan = 0)
        {
            var entry = new byte[0x28];
            entry[0] = (byte)player;
            entry[8] = buyerCountry;
            entry[10] = buyer;
            BitConverter.GetBytes(fee).CopyTo(entry, 12);
            entry[0x25] = loan;
            return entry;
        }

        [Theory]
        [InlineData(749, false, 0, 0, 5)]     // 7 - 2
        [InlineData(750, false, 5, 0, 11)]    // 8 + 3
        [InlineData(750, true, 0, 0, 6)]
        [InlineData(750, true, 0, 3, 9)]
        [InlineData(750, true, 0, 6, 11)]
        [InlineData(80, false, 0, 0, 1)]      // never below 1
        public void Store_SetsTheWantedStrengths(int average, bool byPower, int random, int power, int expected)
        {
            var bench = new Bench(0, 0, average, random);
            bench.Put(bench.Club + 0x11E0, (byte)power, 0);
            bench.PutNeeds(500, 2);
            Assert.True(bench.Rules.Set(Own(power: byPower, means: false), Safe));
            bench.Call(0, bench.Club, bench.Needs);
            byte[] needs = bench.Bytes(bench.Needs + 0x14, 18);
            Assert.Equal(new[] { 2, expected, 5, expected, 8, 9 }, new[] { needs[0], needs[1], needs[6], needs[7], needs[12], needs[13] }.Select(b => (int)b));
            Assert.Equal(500, bench.Int(bench.Needs));
        }

        [Theory]
        [InlineData(1L, -2000000L, 0, 20000000, 10000000)]
        [InlineData(1L, -2000000L, 1, 20000000, 4000000)]
        [InlineData(1L, -2000000L, 10, 20000000, 0)]            // already beyond the limit
        [InlineData(1L, -2000000L, 0, 3000000, 3000000)]        // the budget is smaller
        [InlineData(1L, 5000000000L, 0, 3000000, 3000000)]
        [InlineData(1L, 2140000000L, 0, 3000000, 3000000)]
        [InlineData(0L, 9000000L, 0, 3000000, 0)]               // empty account
        [InlineData(-1L, 9000000L, 0, 3000000, 0)]
        [InlineData(-1L, 9000000L, 0, -500, -500)]
        public void Store_LimitsTheBudget(long balance, long wealth, int level, int budget, int expected)
        {
            var bench = new Bench(balance, wealth);
            bench.Put(bench.Club + 0x105, (byte)level);
            bench.PutNeeds(budget, 1);
            Assert.True(bench.Rules.Set(new ComputerTransfers { WithinMeans = true }, Safe));
            bench.Call(0, bench.Club, bench.Needs);
            Assert.Equal(expected, bench.Int(bench.Needs));
            Assert.Equal(9, bench.Bytes(bench.Needs + 0x15, 1)[0]);
        }

        [Fact]
        public void Store_CountsTheFeesOfAgreedPurchases()
        {
            var bench = new Bench(1, 0);
            bench.PutNeeds(20000000, 1);
            bench.Agree(Agreed(1, 14, 7, 1000000), Agreed(0, 14, 7, 5000000), Agreed(1, 13, 7, 5000000), Agreed(1, 14, 8, 5000000),
                        Agreed(1, 14, 7, 5000000, loan: 1), Agreed(2, 14, 7, 2000000));
            Assert.True(bench.Rules.Set(new ComputerTransfers { WithinMeans = true }, Safe));
            bench.Call(0, bench.Club, bench.Needs);
            Assert.Equal(9000000, bench.Int(bench.Needs));
        }

        [Theory]
        [InlineData(0, 0)]
        [InlineData(100, 30)]
        [InlineData(150, 45)]
        [InlineData(500, 150)]
        public void Chance_FollowsTheActivity(int activity, int expected)
        {
            var bench = new Bench(0, 0);
            Assert.True(bench.Rules.Set(Own(activity), Safe));
            Assert.Equal(expected, bench.Call(1, bench.Needs, bench.Club));
        }

        [Theory]
        [InlineData(1, 12000000, 0, true, 1)]
        [InlineData(1, 12000001, 0, true, 0)]
        [InlineData(1, 12000001, 1, true, 1)]    // a human manager decides alone
        [InlineData(1, 12000001, 0, false, 1)]
        [InlineData(1, 0, 0, true, 1)]
        [InlineData(0, 0, 0, true, 0)]           // the game's own no
        public void Bidder_NeedsTheMoney(int own, int price, int human, bool means, int expected)
        {
            var bench = new Bench(1, 0, price: price, bidder: own);
            bench.Put(bench.Club + 0x8B, (byte)human);
            Assert.True(bench.Rules.Set(Own(means: means), Safe));
            Assert.Equal(expected, bench.Call(2, 0, bench.Club));
            Assert.Equal(expected, bench.Call(3, 0, bench.Club));
        }

        [Theory]
        [InlineData(20000, 15000, 0, true, 12000, 12000)]
        [InlineData(20000, 9000, 0, true, 12000, 9000)]
        [InlineData(11000, 9000, 0, true, 11000, 9000)]
        [InlineData(20000, 15000, 1, true, 20000, 15000)]
        [InlineData(20000, 15000, 0, false, 20000, 15000)]
        public void Offer_StaysWithinTheMeans(int maximum, int bid, int human, bool means, int expectedMaximum, int expectedBid)
        {
            var bench = new Bench(1, 0);
            uint n = bench.Negotiation, row = n + 2 * 0x5C;
            bench.Put(n + 0x2B4, 2, 0);
            bench.PutInt(n + 0x300, maximum);
            bench.PutInt(row + 0x7C, bid);
            bench.Put(bench.Club + 0x8A, (byte)human);
            Assert.True(bench.Rules.Set(Own(means: means), Safe));
            bench.Call(4, n, 0);
            Assert.Equal(new[] { expectedMaximum, expectedBid }, new[] { bench.Int(n + 0x300), bench.Int(row + 0x7C) });
        }

        [Theory]
        [InlineData(12000000, 0, true, 55)]
        [InlineData(12000001, 0, true, 0)]
        [InlineData(12000001, 1, true, 55)]
        [InlineData(12000001, 0, false, 55)]
        [InlineData(0, 0, true, 55)]
        public void Transfer_FallsThroughIfTooExpensive(int fee, int human, bool means, int expected)
        {
            var bench = new Bench(1, 0);
            bench.Put(bench.Club + 0x8B, (byte)human);
            Assert.True(bench.Rules.Set(Own(means: means), Safe));
            Assert.Equal(expected, bench.Call(5, 0, bench.Club, 0, (uint)fee));
        }
    }

    /// <summary>The licence outlook read from the game and both pages.</summary>
    public class LicenceViewTests
    {
        private static T Field<T>(object owner, string name) => TestHelpers.Get<T>(owner, name);

        private static uint Record(FakeGameMemory m, int number) =>
            A3Addresses.ClubArray + (uint)((m.GetUInt16(A3Addresses.ClubIndexTable + 14 * 2) + number) * A3Addresses.ClubSize);

        private static void Licensed(FakeGameMemory m, int number, int level, int wealth)
        {
            uint club = Record(m, number);
            A3GameTests.PutPlayer(m, number, 14, number, 3, 7);
            m.Put(club + A3Addresses.ClubOwnCountry, 14);
            m.Put(club + ManagerMoveCode.ClubLeague, (byte)level);
            m.Put(club + A3Addresses.ClubFanCrowd, 3);
            m.Put(club + A3Addresses.ClubFinancialPower, 2);
            m.Put(club + A3Addresses.ClubSeasonStartMoney, BitConverter.GetBytes((long)wealth));
        }

        [Fact]
        public void Wealth_AddsTheSeasonsBookings()
        {
            FakeGameMemory m = A3GameTests.Career();
            Calls.PutLimits(m);
            m.PutUInt32(A3Addresses.TvMoneyUnit, 10000);
            m.Put(LicenceCode.FirstPrices, BitConverter.GetBytes((short)3));
            m.Put(LicenceCode.SecondPrices + 2, BitConverter.GetBytes((short)2));
            var game = new A3Game(m);
            var key = new ClubKey(14, 1);
            uint block = game.ClubAddress(key).Value + A3Addresses.ClubSeasonStartMoney;
            m.Put(block, new byte[LicenceCode.FinancesSize]);
            m.Put(block, BitConverter.GetBytes(1000000L));
            m.PutUInt32(block + 0x20, 500);           // income
            m.PutUInt32(block + 0xF8, 200);           // expense
            m.Put(block + 0xC8, BitConverter.GetBytes(50L));
            m.Put(block + LicenceCode.SecondCost, 1);
            uint loan = block + (uint)(A3Addresses.ClubLoans - A3Addresses.ClubSeasonStartMoney);
            m.Put(loan, BitConverter.GetBytes(7000L));
            m.Put(loan + A3Addresses.ClubLoanFlags, 1);
            uint investment = block + (uint)(A3Addresses.ClubInvestments - A3Addresses.ClubSeasonStartMoney);
            m.Put(investment + A3Addresses.InvestmentBase, BitConverter.GetBytes(4000L));
            m.Put(investment + A3Addresses.InvestmentIndex, BitConverter.GetBytes((short)100));
            m.Put(investment + A3Addresses.InvestmentFlags, 1);
            var indices = new int[Tables.InvestmentPartners.Length];
            indices[0] = 150;
            uint copy = game.ClubCopy(key);
            Assert.Equal(0u, copy);
            Assert.Equal(1000000 + 500 - 200 - 50 - 30000 - 200000 - 7000 + 6000, game.Wealth(key, indices, out long start));
            Assert.Equal(1000000, start);
        }

        [Fact]
        public void Outlook_ListsTheGermanClubsWithLicences()
        {
            FakeGameMemory m = A3GameTests.Career();
            var game = new A3Game(m);
            Assert.Empty(game.ReadLicenceOutlook(null));        // no limits known
            Calls.PutLimits(m);
            Licensed(m, 1, 0, -15000000);
            Licensed(m, 10, 3, -1251066);
            List<LicenceOutlook> clubs = game.ReadLicenceOutlook(null);
            Assert.Equal(new[] { "1.FV München", "Hamburger FC" }, clubs.Select(c => c.Name));
            Assert.Equal(new[] { -3000000L, -251066L }, clubs.Select(c => c.Margin));
            Assert.Equal(new[] { 70, 95 }, clubs.Select(c => c.Chance));

            // Clubs in trouble get the fees of their agreed transfers added, purchases and sales alike.
            byte[] Transfer(byte player, byte seller, byte buyer, byte loan)
            {
                var entry = new byte[LicenceCode.AgreedSize];
                entry[0] = player;
                entry[4] = 14;
                entry[6] = seller;
                entry[8] = 14;
                entry[10] = buyer;
                BitConverter.GetBytes(1000000).CopyTo(entry, 12);
                entry[0x25] = loan;
                return entry;
            }
            m.Map(LicenceCode.AgreedTransfers, 4 + LicenceCode.AgreedMax * LicenceCode.AgreedSize);
            m.Put(LicenceCode.AgreedTransfers, Calls.Join(5u, Transfer(1, 1, 5, 0), Transfer(2, 5, 1, 0), Transfer(3, 5, 1, 1), Transfer(0, 1, 5, 0), Transfer(4, 5, 6, 0)));
            LicenceOutlook club = game.ReadLicenceOutlook(null)[0];
            Assert.Equal(-13000000, club.Wealth);
            Assert.Equal(90, club.Chance);

            var own = new[] { 10000000, 0, 0 }.Select(safe => new LicenceLimit { Safe = safe, None = 16000000 }).ToArray();
            Assert.Equal(new[] { 50, 92 }, game.ReadLicenceOutlook(own).Select(c => c.Chance));

            m.Put(Record(m, 1) + ManagerMoveCode.ClubLeague, 10);     // in no league
            A3GameTests.PutPlayer(m, 20, 0, 5, 3, 7);                 // a club of another country
            A3GameTests.PutClub(m, 5, "RSC Genk");
            Assert.Single(game.ReadLicenceOutlook(null));
        }

        [Fact]
        public void Wealth_OfUnreadableFinances_IsZero()
        {
            var m = new FakeGameMemory();
            m.Map(A3Addresses.ClubIndexTable, 0x200);
            Assert.Equal(0, new A3Game(m).Wealth(new ClubKey(14, 1), new int[0], out long _));
        }

        private static FakeGameMemory Career()
        {
            FakeGameMemory m = A3GameTests.Career();
            foreach (uint site in LicenceRules.Game.CallSites)
                Calls.Put(m, site, LicenceRules.Game.Original);
            TransferRules.Targets t = TransferRules.Game;
            foreach (KeyValuePair<uint, uint> call in new Dictionary<uint, uint>
            {
                { t.StoreSite, t.Store }, { t.ChanceSite, t.Chance }, { t.WishSite, t.Bidder }, { t.BidderSite, t.Bidder },
                { t.OfferSite, t.Offer }, { t.TransferSite, t.Transfer },
            })
                Calls.Put(m, call.Key, call.Value);
            Calls.PutLimits(m);
            Licensed(m, 1, 0, 64681523);
            Licensed(m, 10, 3, -1251066);
            return m;
        }

        [Fact]
        public void Pages_SaveLimitsAndTransfers_NameProblems_AndSetThemAgain() => StaThread.Run(() =>
        {
            FakeGameMemory m = Career();
            var code = new TransferInjectorTests.FakeCode(m);
            var memory = new ProcessMemory();
            var game = new A3Game(m);
            using (var licence = new LicenceView(memory, game))
            using (var transfers = new ComputerTransfersView(memory, game))
            {
                foreach (object view in new object[] { licence, transfers })
                {
                    TestHelpers.Invoke(view, "RefreshValues");
                    Assert.Equal("Kein Spiel verbunden", Field<Label>(view, "status").Text);
                    TestHelpers.Invoke(view, "Save");
                    TestHelpers.Invoke(view, "Reapply");
                }
                transfers.UpdateLimits();

                memory.mProc.Process = Process.GetCurrentProcess();
                licence.Rules = transfers.Licences = new LicenceRules(m, code);
                transfers.Rules = new TransferRules(m, code);
                licence.LimitsChanged += transfers.UpdateLimits;
                licence.RefreshValues();
                transfers.RefreshValues();

                ListView list = Field<ListView>(licence, "list");
                Assert.Equal(new[] { "1.FV München", "1. Bundesliga", "64.681.523", "100 %", "76.681.523" }, list.Items[0].SubItems.Cast<ListViewItem.ListViewSubItem>().Select(i => i.Text));
                Field<CheckBox>(licence, "atRisk").Checked = true;
                Assert.Equal("Hamburger FC", Assert.Single(list.Items.Cast<ListViewItem>()).Text);

                // The computer clubs' purchases, first with the game's limits.
                Label status = Field<Label>(transfers, "status");
                Button save = Field<Button>(transfers, "save");
                NumericUpDown from = Field<NumericUpDown>(transfers, "from");
                Assert.False(from.Enabled);
                Field<RadioButton>(transfers, "ownStrength").Checked = true;
                Assert.True(from.Enabled);
                from.Value = 2;
                TestHelpers.Click(save);
                Assert.Equal("„Von“ darf nicht über „bis“ liegen", status.Text);
                from.Value = -2;
                Field<CheckBox>(transfers, "byPower").Checked = true;
                Field<CheckBox>(transfers, "withinMeans").Checked = true;
                Field<NumericUpDown>(transfers, "activity").Value = 200;
                TestHelpers.Click(save);
                Assert.Equal("Gespeichert", status.Text);
                ComputerTransfers current = transfers.Rules.Current();
                Assert.Equal(new object[] { 200, true, -2, 1, true, true }, new object[] { current.Activity, current.OwnStrength, current.From, current.To, current.ByFinancialPower, current.WithinMeans });
                int Safe() => (int)m.ReadUInt32(TransferRules.Game.StoreSite + 5 + m.ReadUInt32(TransferRules.Game.StoreSite + 1) - TransferRules.CodeOffset + TransferRules.SafeOffset);
                Assert.Equal(12000000, Safe());

                // Own licence limits, which the purchases follow.
                status = Field<Label>(licence, "status");
                NumericUpDown[] safe = Field<NumericUpDown[]>(licence, "safe"), none = Field<NumericUpDown[]>(licence, "none");
                Assert.Equal(new[] { 12m, 6m, 1m, 24m, 12m, 4m }, safe.Concat(none).Select(n => n.Value));
                Assert.False(safe[0].Enabled);
                Field<RadioButton>(licence, "ownLimits").Checked = true;
                Assert.True(safe[0].Enabled);
                safe[0].Value = 30;
                TestHelpers.Click(Field<Button>(licence, "save"));
                Assert.Equal("„Keine ab“ darf nicht unter „Sicher bis“ liegen", status.Text);
                safe[0].Value = 2.5m;
                TestHelpers.Click(Field<Button>(licence, "save"));
                Assert.Equal("Gespeichert", status.Text);
                Assert.Equal(2500000, licence.Rules.Current()[0].Safe);
                Assert.Equal(2500000, Safe());

                // A restarted game.
                m = Career();
                code = new TransferInjectorTests.FakeCode(m);
                licence.Rules = transfers.Licences = new LicenceRules(m, code);
                transfers.Rules = new TransferRules(m, code);
                licence.Reapply();
                transfers.Reapply();
                Assert.Equal(2500000, licence.Rules.Current()[0].Safe);
                Assert.Equal(200, transfers.Rules.Current().Activity);

                // Back to the game's.
                licence.RefreshValues();
                Field<RadioButton>(licence, "gameLimits").Checked = true;
                TestHelpers.Click(Field<Button>(licence, "save"));
                Assert.Null(licence.Rules.Current());
                Field<RadioButton>(licence, "ownLimits").Checked = true;

                licence.Rules = transfers.Licences = new LicenceRules(new FakeGameMemory(), null);   // another version
                transfers.Rules = new TransferRules(new FakeGameMemory(), null);
                TestHelpers.Click(Field<Button>(licence, "save"));
                Assert.Equal("Die Grenzen ließen sich nicht setzen", status.Text);
                TestHelpers.Click(save);
                Assert.Equal("Die Werte ließen sich nicht setzen", Field<Label>(transfers, "status").Text);
                TestHelpers.Set(licence, "saved", new LicenceLimit[0]);
                licence.Reapply();
                transfers.Reapply();

                licence.Rules = new LicenceRules(new BrokenGameMemory(), null);
                transfers.Rules = new TransferRules(new BrokenGameMemory(), null);
                TestHelpers.Click(Field<Button>(licence, "save"));
                Assert.Equal("Fehler beim Speichern", status.Text);
                TestHelpers.Click(save);
                Assert.Equal("Fehler beim Speichern", Field<Label>(transfers, "status").Text);
                TestHelpers.Set(licence, "saved", new[] { 1, 2, 3 }.Select(i => new LicenceLimit { Safe = i, None = i }).ToArray());
                licence.Reapply();
                transfers.Reapply();
                memory.mProc.Process = null;
            }
        });
    }
}
