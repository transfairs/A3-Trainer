using A3_Trainer.Controller;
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
    /// <summary>The talent distribution of new youth players.</summary>
    public class YouthTalentTests
    {
        private static readonly int[] Own = { 10, 20, 30, 25, 15 };

        // A different first talent chance per row: 1 to 6 percent.
        private static YouthChances Staged() => new YouthChances
        {
            Budgets = new[] { 0, 1000, 2000 },
            Rows = Enumerable.Range(1, 6).Select(i => new[] { i, 20, 30, 25, 25 - i }).ToArray(),
        };

        private static void AssertSame(YouthChances expected, YouthChances actual)
        {
            Assert.Equal(expected.Budgets, actual.Budgets);
            Assert.Equal(expected.Rows, actual.Rows);
        }

        // The youth generators' calls as in the game, and the game's divisors.
        private static FakeGameMemory WithCallSites(FakeGameMemory m = null)
        {
            m = m ?? new FakeGameMemory();
            foreach (uint site in YouthTalent.Game.CreateCallSites)
            {
                m.Map(site, 5);
                m.Put(site, Call(site, YouthTalent.Game.CreatePlayer));
            }
            foreach (uint site in YouthTalent.Game.RollCallSites)
            {
                m.Map(site, 5);
                m.Put(site, Call(site, YouthTalent.Game.RollTalent));
            }
            foreach (uint site in YouthTalent.Game.DiscoverCallSites)
                m.Put(site, Call(site, YouthTalent.Game.RollDiscovered));
            m.Map(YouthTalent.Divisors200, 0x14);
            m.PutUInt32(YouthTalent.Divisors200, 200000);
            m.PutUInt32(YouthTalent.Divisors150, 150000);
            m.PutUInt32(YouthTalent.Divisors100, 100000);
            return m;
        }

        private static byte[] Call(uint site, uint target) =>
            new byte[] { 0xE8 }.Concat(BitConverter.GetBytes(unchecked((int)(target - (site + 5))))).ToArray();

        private static uint CallTarget(IGameMemory m, uint site) => unchecked((uint)(site + 5 + BitConverter.ToInt32(m.Read(site, 5), 1)));

        [Theory]
        [InlineData(0, new[] { 5, 10, 45, 25, 15 })]
        [InlineData(500000, new[] { 7, 13, 47, 20, 13 })]
        [InlineData(1000000, new[] { 10, 16, 49, 15, 10 })]
        [InlineData(3000000, new[] { 20, 30, 50, 0, 0 })]
        public void GameDistribution_FollowsTheGamesRoll(int budget, int[] expected)
        {
            Assert.Equal(expected, YouthTalent.GameDistribution(budget, 200000, 150000, 100000));
            Assert.Equal(expected, new YouthTalent(WithCallSites(), null).GameDistribution(budget));
        }

        [Fact]
        public void GameDistribution_WithoutTheDivisors_IsUnknown() =>
            Assert.Null(new YouthTalent(new FakeGameMemory(), null).GameDistribution(0));

        [Fact]
        public void Set_RedirectsTheYouthGenerators_AndStoresTheLimits()
        {
            FakeGameMemory m = WithCallSites();
            var talents = new YouthTalent(m, new TransferInjectorTests.FakeCode(m));
            Assert.Null(talents.Current());
            Assert.True(talents.Set(null));                      // the game's chances: nothing to install
            Assert.Null(m.WrittenAt(YouthTalent.Game.CreateCallSites[0] + 1));

            Assert.True(talents.Set(Staged()));
            uint stub = CallTarget(m, YouthTalent.Game.CreateCallSites[0]) - YouthTalent.CreateOffset;
            Assert.Equal(YouthTalent.Signature, m.Read(stub, YouthTalent.Signature.Length));
            Assert.All(YouthTalent.Game.CreateCallSites, site => Assert.Equal(stub + YouthTalent.CreateOffset, CallTarget(m, site)));
            Assert.Equal(stub + YouthTalent.RollOffset, CallTarget(m, YouthTalent.Game.RollCallSites[0]));
            Assert.Equal(stub + YouthTalent.DiscoverOffset, CallTarget(m, YouthTalent.Game.DiscoverCallSites[0]));
            Assert.Equal(new uint[] { 1, 0, 1000, 2000, 1, 21, 51, 76, 2, 22 }, Enumerable.Range(0, 10).Select(i => m.ReadUInt32(stub + 8 + (uint)i * 4)).ToArray());
            AssertSame(Staged(), talents.Current());

            // Other chances go into the same stub; the game's switch it off.
            Assert.True(talents.Set(YouthChances.Same(new[] { 0, 0, 100, 0, 0 })));
            Assert.Equal(stub, CallTarget(m, YouthTalent.Game.RollCallSites[0]) - YouthTalent.RollOffset);
            AssertSame(YouthChances.Same(new[] { 0, 0, 100, 0, 0 }), talents.Current());
            Assert.True(talents.Set(null));
            Assert.Null(talents.Current());
            Assert.Equal(0u, m.ReadUInt32(stub + YouthTalent.SwitchOffset));
        }

        [Fact]
        public void Set_RefusesBadDistributions_ForeignCode_AndMissingMemory()
        {
            FakeGameMemory m = WithCallSites();
            var talents = new YouthTalent(m, new TransferInjectorTests.FakeCode(m));
            Assert.False(talents.Set(YouthChances.Same(new[] { 10, 20, 30, 40 })));
            Assert.False(talents.Set(YouthChances.Same(new[] { 10, 20, 30, 40, 10 })));
            Assert.False(talents.Set(YouthChances.Same(new[] { -10, 20, 30, 40, 20 })));
            Assert.False(talents.Set(YouthChances.Same(new[] { 101, 0, 0, 0, -1 })));
            foreach (int[] budgets in new[] { new[] { 0, 5 }, new[] { 1, 2, 3 }, new[] { 0, 0, 5 }, new[] { 0, 5, 5 } })
            {
                YouthChances wrong = Staged();
                wrong.Budgets = budgets;
                Assert.False(talents.Set(wrong));
            }
            YouthChances missing = Staged();
            missing.Rows = missing.Rows.Take(5).ToArray();
            Assert.False(talents.Set(missing));
            Assert.Empty(m.Writes);

            // A partial install is finished.
            Assert.True(talents.Set(YouthChances.Same(Own)));
            uint target = CallTarget(m, YouthTalent.Game.RollCallSites[0]);
            m.Put(YouthTalent.Game.RollCallSites[0], Call(YouthTalent.Game.RollCallSites[0], YouthTalent.Game.RollTalent));
            Assert.True(talents.Set(YouthChances.Same(Own)));
            Assert.Equal(target, CallTarget(m, YouthTalent.Game.RollCallSites[0]));

            // Someone else's code at a site, or no call at all.
            m.Put(YouthTalent.Game.RollCallSites[0], Call(YouthTalent.Game.RollCallSites[0], 0x00401000));
            Assert.False(talents.Set(YouthChances.Same(Own)));
            m.Put(YouthTalent.Game.RollCallSites[0], 0x90, 0x90, 0x90, 0x90, 0x90);
            Assert.False(talents.Set(YouthChances.Same(Own)));

            FakeGameMemory fresh = WithCallSites();
            Assert.False(new YouthTalent(fresh, new TransferInjectorTests.FakeCode(fresh) { Refuse = true }).Set(YouthChances.Same(Own)));
            Assert.False(new YouthTalent(fresh, new TransferInjectorTests.FakeCode(fresh) { RefuseWrites = true }).Set(YouthChances.Same(Own)));
            Assert.Null(new YouthTalent(new FakeGameMemory(), null).Current());
        }

        [Fact]
        public void BuildStub_FitsAndStartsWithTheSignature()
        {
            byte[] stub = YouthTalent.BuildStub(0x10000000, YouthTalent.Game);
            Assert.Equal(YouthTalent.StubSize, stub.Length);
            Assert.Equal(YouthTalent.Signature, stub.Take(YouthTalent.Signature.Length));
        }

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int RollEntry(int amount);

        // Stand-ins for the game in this process: a random function returning the number in a cell, the game's roll
        // returning 77 and a generator that returns the player in another cell; all of them note their arguments.
        private sealed class Game
        {
            internal readonly uint Stub, Record, Player, Club;
            private readonly uint caller;
            private readonly LiveGameMemory memory;
            private readonly ProcessMemory process = new ProcessMemory();

            // Record slots (dwords): random number, random's argument, game roll's argument, generator's result, generator's 5 arguments.
            internal const int Random = 0, RandomArg = 1, RollArg = 2, Created = 3, CreateArgs = 4, SchoolArg = 9, School = 10;

            internal Game()
            {
                Assert.True(this.process.OpenProcess(Process.GetCurrentProcess().Id));
                this.memory = new LiveGameMemory(this.process);
                uint block = this.memory.AllocateExecutable(YouthTalent.StubSize + 0x1000).Value;
                this.Stub = block;
                uint code = block + YouthTalent.StubSize;
                this.Record = code + 0x800;
                this.Player = code + 0x900;
                this.Club = code + 0xA00;
                this.caller = code + 0x600;

                uint R(int slot) => this.Record + (uint)slot * 4;
                byte[] A(uint a) => BitConverter.GetBytes(a);
                byte[] Concat(params byte[][] parts) => parts.SelectMany(p => p).ToArray();
                byte[] StoreArgs(int first, int count) => Concat(Enumerable.Range(0, count).Select(i =>
                    Concat(new byte[] { 0x8B, 0x44, 0x24, (byte)(4 + i * 4), 0xA3 }, A(R(first + i)))).ToArray());

                var t = new YouthTalent.Targets { CreateCallSites = new uint[0], RollCallSites = new uint[0], DiscoverCallSites = new uint[0] };
                t.Random = code;
                this.Write(t.Random, Concat(StoreArgs(RandomArg, 1), new byte[] { 0xA1 }, A(R(Random)), new byte[] { 0xC3 }));
                t.RollTalent = code + 0x100;
                this.Write(t.RollTalent, Concat(StoreArgs(RollArg, 1), new byte[] { 0xB8 }, A(77), new byte[] { 0xC3 }));
                t.CreatePlayer = code + 0x200;
                this.Write(t.CreatePlayer, Concat(StoreArgs(CreateArgs, 5), new byte[] { 0xA1 }, A(R(Created)), new byte[] { 0xC3 }));
                t.RollDiscovered = code + 0x300;
                this.Write(t.RollDiscovered, Concat(new byte[] { 0xB8 }, A(88), new byte[] { 0xC3 }));
                t.HasSchool = code + 0x400;                       // mov [arg], ecx; mov eax, [school]; ret
                this.Write(t.HasSchool, Concat(new byte[] { 0x89, 0x0D }, A(R(SchoolArg)), new byte[] { 0xA1 }, A(R(School)), new byte[] { 0xC3 }));
                this.Write(this.Stub, YouthTalent.BuildStub(this.Stub, t));
            }

            // Calls an entry of the stub from a function whose first argument is the club, as the game's generators do.
            private uint CallFromGenerator(int entry, params int[] arguments)
            {
                byte[] pushes = arguments.Reverse().SelectMany(a => new byte[] { 0x68 }.Concat(BitConverter.GetBytes(a))).ToArray();
                byte[] code = new byte[] { 0x55, 0x8B, 0xEC }.Concat(pushes)                    // push ebp; mov ebp, esp; push arguments
                    .Concat(new byte[] { 0xB8 }).Concat(BitConverter.GetBytes(this.Stub + (uint)entry))
                    .Concat(new byte[] { 0xFF, 0xD0, 0x8B, 0xE5, 0x5D, 0xC3 }).ToArray();       // call; mov esp, ebp; pop ebp; ret
                this.Write(this.caller, code);
                return (uint)Marshal.GetDelegateForFunctionPointer<RollEntry>(new IntPtr(this.caller))((int)this.Club);
            }

            internal void SetBudget(int budget) => this.Write(this.Club + 0x1A8, BitConverter.GetBytes(budget));

            internal void Write(uint address, params byte[] bytes) => this.memory.Write(address, bytes);
            internal uint U32(uint address) => BitConverter.ToUInt32(this.memory.Read(address, 4), 0);
            internal byte Byte(uint address) => this.memory.Read(address, 1)[0];
            internal uint Rec(int slot) => this.U32(this.Record + (uint)slot * 4);
            internal void SetRec(int slot, uint value) => this.Write(this.Record + (uint)slot * 4, BitConverter.GetBytes(value));

            // The same upper limits in every row.
            internal void Switch(params int[] limits)
            {
                this.Write(this.Stub + YouthTalent.LimitsOffset, Enumerable.Range(0, 6).SelectMany(i => limits).SelectMany(BitConverter.GetBytes).ToArray());
                this.Write(this.Stub + YouthTalent.SwitchOffset, BitConverter.GetBytes(1));
            }

            internal int Roll(int amount) => (int)this.CallFromGenerator(YouthTalent.RollOffset, amount);

            internal int Discover() => (int)this.CallFromGenerator(YouthTalent.DiscoverOffset);

            internal uint Create() => this.CallFromGenerator(YouthTalent.CreateOffset, 14, 1, 3, 500000, 0);
        }

        [Theory]
        [InlineData(0, 0)]
        [InlineData(9, 0)]
        [InlineData(10, 1)]
        [InlineData(29, 1)]
        [InlineData(30, 2)]
        [InlineData(84, 3)]
        [InlineData(85, 4)]
        [InlineData(99, 4)]
        public void Stub_RollsTheTalentFromTheLimits(uint random, int expected)
        {
            var game = new Game();
            game.Switch(10, 30, 60, 85);
            game.SetRec(Game.Random, random);
            Assert.Equal(expected, game.Roll(500000));
            Assert.Equal(expected, game.Discover());
            Assert.Equal(100u, game.Rec(Game.RandomArg));
            Assert.Equal(0u, game.Rec(Game.RollArg));          // the game's roll isn't asked
        }

        [Theory]
        [InlineData(0, 0, 0)]
        [InlineData(999, 1, 1)]
        [InlineData(1000, 0, 2)]
        [InlineData(1999, 1, 3)]
        [InlineData(2000, 0, 4)]
        [InlineData(5000000, 1, 5)]
        public void Stub_PicksTheRowByYouthBudgetAndBoardingSchool(int budget, uint school, int row)
        {
            // Row r gives talent 0 below r + 1 percent: a random number of r is just in, r + 1 just out.
            var game = new Game();
            game.Write(game.Stub + YouthTalent.BudgetsOffset, new[] { 0, 1000, 2000 }.SelectMany(BitConverter.GetBytes).ToArray());
            game.Write(game.Stub + YouthTalent.LimitsOffset, Enumerable.Range(1, 6).SelectMany(i => new[] { i, 50, 75, 90 }).SelectMany(BitConverter.GetBytes).ToArray());
            game.Write(game.Stub + YouthTalent.SwitchOffset, 1);
            game.SetBudget(budget);
            game.SetRec(Game.School, school);
            game.SetRec(Game.Random, (uint)row);
            Assert.Equal(0, game.Roll(0));
            Assert.Equal(game.Club, game.Rec(Game.SchoolArg));
            game.SetRec(Game.Random, (uint)row + 1);
            Assert.Equal(1, game.Roll(0));
        }

        [Fact]
        public void Stub_SwitchedOff_HandsOnToTheGame()
        {
            var game = new Game();
            Assert.Equal(77, game.Roll(500000));
            Assert.Equal(500000u, game.Rec(Game.RollArg));
            Assert.Equal(88, game.Discover());

            game.SetRec(Game.Created, game.Player);
            game.Write(game.Player + 8, 2);
            Assert.Equal(game.Player, game.Create());
            Assert.Equal(new uint[] { 14, 1, 3, 500000, 0 }, Enumerable.Range(Game.CreateArgs, 5).Select(game.Rec).ToArray());
            Assert.Equal(2, game.Byte(game.Player + 8));
            Assert.Equal(0u, game.Rec(Game.RandomArg));
        }

        [Fact]
        public void Stub_GivesTheGeneratedPlayerATalentOfTheDistribution()
        {
            var game = new Game();
            game.Switch(0, 0, 100, 100);                        // all "mittel"
            game.SetRec(Game.Random, 42);
            game.SetRec(Game.Created, game.Player);
            game.Write(game.Player + 8, 0);
            Assert.Equal(game.Player, game.Create());
            Assert.Equal(new uint[] { 14, 1, 3, 500000, 0 }, Enumerable.Range(Game.CreateArgs, 5).Select(game.Rec).ToArray());
            Assert.Equal(2, game.Byte(game.Player + 8));

            // No player made: nothing to roll.
            game.SetRec(Game.Created, 0);
            game.SetRec(Game.RandomArg, 0);
            Assert.Equal(0u, game.Create());
            Assert.Equal(0u, game.Rec(Game.RandomArg));
        }

        private static ProcessMemory Attached()
        {
            var memory = new ProcessMemory();
            memory.mProc.Process = Process.GetCurrentProcess();
            return memory;
        }

        private static T Field<T>(object owner, string name) => TestHelpers.Get<T>(owner, name);

        // Munich (14/1, loaded) with a youth budget of 500,000 DM.
        private static FakeGameMemory WithClub()
        {
            FakeGameMemory m = WithCallSites(TvMoneyTests.WithTvMoney());
            m.PutUInt32(0x07100000 + 0x1A8, 500000);
            return m;
        }

        private static int[] Shown(YouthTalentView view, string field) =>
            Field<NumericUpDown[][]>(view, field)[0].Select(c => (int)c.Value).ToArray();

        [Fact]
        public void View_ShowsTheGamesChances_SavesAnOwnDistribution_AndSetsItAgainAfterARestart() => StaThread.Run(() =>
        {
            FakeGameMemory m = WithClub();
            var talents = new YouthTalent(m, new TransferInjectorTests.FakeCode(m));
            using (var view = new YouthTalentView(Attached(), new A3Game(m)) { Talents = talents })
            {
                view.RefreshValues();
                Assert.True(Field<RadioButton>(view, "gameChances").Checked);
                Assert.Equal(new[] { "7", "13", "47", "20", "13" }, Field<Label[]>(view, "gameValues").Select(l => l.Text));
                Assert.Equal(new[] { 5, 10, 45, 25, 15 }, Shown(view, "chances"));     // the game's at 0 DM
                Assert.False(Field<NumericUpDown[][]>(view, "chances")[0][0].Enabled);
                Assert.Equal("Im Spiel bei Ihrem Etat (500.000 DM)", Field<Label>(view, "budget").Text);
                Label[] sums = Field<Label[]>(view, "sums");
                Assert.All(sums, sum => Assert.Equal("100 %", sum.Text));

                Field<RadioButton>(view, "ownChances").Checked = true;
                NumericUpDown[] chances = Field<NumericUpDown[][]>(view, "chances")[0];
                Assert.True(chances[0].Enabled);
                chances[0].Value = 30;
                Assert.Equal("125 %", sums[0].Text);
                TestHelpers.Click(Field<Button>(view, "save"));
                Assert.Equal("Jede Zeile muss 100 % ergeben", Field<Label>(view, "status").Text);
                Assert.Null(talents.Current());

                for (int i = 0; i < Own.Length; i++)
                    chances[i].Value = Own[i];
                TestHelpers.Click(Field<Button>(view, "copy"));
                NumericUpDown[] budgets = Field<NumericUpDown[]>(view, "budgets");
                Assert.False(budgets[0].Enabled);
                budgets[1].Value = 5000000;
                TestHelpers.Click(Field<Button>(view, "save"));
                Assert.Equal("Der Jugendetat muss von Stufe zu Stufe steigen", Field<Label>(view, "status").Text);
                budgets[1].Value = 2500000;
                TestHelpers.Click(Field<Button>(view, "save"));
                Assert.Equal("Gespeichert", Field<Label>(view, "status").Text);
                AssertSame(YouthChances.Same(Own), talents.Current());
                Assert.True(Field<RadioButton>(view, "ownChances").Checked);
                Assert.Equal(Own, Shown(view, "chances"));

                // The game restarts with its own code; the trainer sets the distribution again.
                FakeGameMemory restarted = WithCallSites();
                var fresh = new YouthTalent(restarted, new TransferInjectorTests.FakeCode(restarted));
                view.Talents = fresh;
                view.Reapply();
                AssertSame(YouthChances.Same(Own), fresh.Current());

                // Back to the game's chances.
                view.Talents = talents;
                view.RefreshValues();
                Field<RadioButton>(view, "gameChances").Checked = true;
                TestHelpers.Click(Field<Button>(view, "save"));
                Assert.Null(talents.Current());
                view.Reapply();   // nothing saved: nothing to set
                Assert.Null(talents.Current());
            }
        });

        [Fact]
        public void View_WithoutAGame_IsEmpty_AndReportsFailures() => StaThread.Run(() =>
        {
            using (var view = new YouthTalentView(new ProcessMemory(), new A3Game(WithClub())))
            {
                view.RefreshValues();
                Assert.False(Field<Button>(view, "save").Enabled);
                Assert.False(Field<RadioButton>(view, "ownChances").Enabled);
                Assert.Equal("Kein Spiel verbunden", Field<Label>(view, "status").Text);
                Assert.Equal("", Field<Label>(view, "budget").Text);
                TestHelpers.Click(Field<Button>(view, "save"));
                view.Reapply();
            }

            // The code isn't the expected one: the distribution can't be set, also not again after a restart.
            FakeGameMemory m = WithClub();
            m.Put(YouthTalent.Game.CreateCallSites[0], 0x90, 0x90, 0x90, 0x90, 0x90);
            using (var view = new YouthTalentView(Attached(), new A3Game(m)) { Talents = new YouthTalent(m, new TransferInjectorTests.FakeCode(m)) })
            {
                view.RefreshValues();
                Field<RadioButton>(view, "ownChances").Checked = true;
                TestHelpers.Click(Field<Button>(view, "save"));
                Assert.Equal("Die Verteilung ließ sich nicht setzen", Field<Label>(view, "status").Text);
                TestHelpers.Set(view, "saved", YouthChances.Same(Own));
                view.Reapply();   // logged
            }

            // Writing fails.
            FakeGameMemory w = WithClub();
            var readOnly = new ReadOnlyGameMemory(w);
            using (var view = new YouthTalentView(Attached(), new A3Game(readOnly)) { Talents = new YouthTalent(readOnly, new TransferInjectorTests.FakeCode(w)) })
            {
                view.RefreshValues();
                Field<RadioButton>(view, "ownChances").Checked = true;
                TestHelpers.Click(Field<Button>(view, "save"));
                Assert.Equal("Fehler beim Speichern", Field<Label>(view, "status").Text);
                TestHelpers.Set(view, "saved", YouthChances.Same(Own));
                view.Reapply();   // logged, not thrown
            }

            // A club without a loaded copy or budget: no game values shown.
            using (var view = new YouthTalentView(Attached(), new A3Game(WithCallSites())) { Talents = new YouthTalent(WithCallSites(), null) })
            {
                view.RefreshValues();
                Assert.Equal("", Field<Label[]>(view, "gameValues")[0].Text);
                Assert.Equal(0, Shown(view, "chances").Sum());
                Assert.Equal("0 %", Field<Label[]>(view, "sums")[0].Text);
            }
        });
    }
}
