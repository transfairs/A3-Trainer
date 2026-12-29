using A3_Trainer.Controller;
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
    /// <summary>Own rules for the strength favourites and outsiders play with.</summary>
    public class FavouriteStrengthTests
    {
        private static FavouriteRule Rule(int lead, int chance, int favourite, int opponent) =>
            new FavouriteRule { Lead = lead, Chance = chance, Favourite = favourite, Opponent = opponent };

        private static int[] Values(IEnumerable<FavouriteRule> rules) =>
            rules.SelectMany(r => new[] { r.Lead, r.Chance, r.Favourite, r.Opponent }).ToArray();

        private static byte[] Call(uint site, uint target) =>
            new byte[] { 0xE8 }.Concat(BitConverter.GetBytes(unchecked((int)(target - (site + 5))))).ToArray();

        private static FakeGameMemory WithCallSite()
        {
            var m = new FakeGameMemory();
            m.Map(FavouriteStrength.Game.CallSite, 5);
            m.Put(FavouriteStrength.Game.CallSite, Call(FavouriteStrength.Game.CallSite, FavouriteStrength.Game.Original));
            return m;
        }

        [Fact]
        public void Set_StoresTheRulesByFallingLead_AndNullSwitchesThemOff()
        {
            FakeGameMemory m = WithCallSite();
            var strengths = new FavouriteStrength(m, new TransferInjectorTests.FakeCode(m));
            Assert.Null(strengths.Current());
            Assert.True(strengths.Set(null));
            Assert.Empty(m.Writes);

            Assert.True(strengths.Set(new[] { Rule(10, 50, 110, 90), Rule(40, 100, 300, 10) }));
            Assert.Equal(new[] { 40, 100, 300, 10, 10, 50, 110, 90 }, Values(strengths.Current()));
            byte[] call = m.Read(FavouriteStrength.Game.CallSite, 5);

            Assert.True(strengths.Set(new[] { Rule(5, 1, 100, 100) }));       // same stub
            Assert.Equal(call, m.Read(FavouriteStrength.Game.CallSite, 5));
            Assert.Equal(new[] { 5, 1, 100, 100 }, Values(strengths.Current()));
            Assert.True(strengths.Set(null));
            Assert.Null(strengths.Current());
        }

        [Fact]
        public void Set_RefusesBadRules_ForeignCode_AndMissingMemory()
        {
            FakeGameMemory m = WithCallSite();
            var strengths = new FavouriteStrength(m, new TransferInjectorTests.FakeCode(m));
            var good = new[] { Rule(10, 50, 110, 90) };
            foreach (FavouriteRule[] bad in new[]
            {
                new FavouriteRule[0], new[] { Rule(0, 50, 100, 100) }, new[] { Rule(1000, 50, 100, 100) }, new[] { Rule(1, -1, 100, 100) },
                new[] { Rule(1, 101, 100, 100) }, new[] { Rule(1, 50, 9, 100) }, new[] { Rule(1, 50, 100, 301) },
                new[] { Rule(1, 50, 100, 100), Rule(1, 60, 100, 100) }, Enumerable.Range(1, 4).Select(i => Rule(i, 50, 100, 100)).ToArray(),
            })
                Assert.False(strengths.Set(bad));
            Assert.Empty(m.Writes);

            m.Put(FavouriteStrength.Game.CallSite, Call(FavouriteStrength.Game.CallSite, 0x00401000)); // someone else's code
            Assert.False(strengths.Set(good));
            Assert.Null(strengths.Current());
            m.Put(FavouriteStrength.Game.CallSite, 0x90);
            Assert.False(strengths.Set(good));
            Assert.False(new FavouriteStrength(new FakeGameMemory(), null).Set(good));

            m = WithCallSite();
            Assert.False(new FavouriteStrength(m, new TransferInjectorTests.FakeCode(m) { Refuse = true }).Set(good));
            Assert.False(new FavouriteStrength(m, new TransferInjectorTests.FakeCode(m) { RefuseWrites = true }).Set(good));
        }

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate void Prepare(uint match, uint home, uint away);

        // Runs the stub in this process from a function with the frame of FUN_006F6FC7: returns both percentages,
        // which start at 70 and 71 as if the game's malus had set them.
        private static int[] Play(int home, int away, int random, bool on, params FavouriteRule[] rules)
        {
            var process = new ProcessMemory();
            Assert.True(process.OpenProcess(Process.GetCurrentProcess().Id));
            var memory = new LiveGameMemory(process);
            uint block = memory.AllocateExecutable(0x4000).Value;
            uint caller = block + 0x200, original = block + 0x240, randomCode = block + 0x250;
            uint match = block + 0x1000, homeTeam = block + 0x2000, awayTeam = block + 0x3000;
            byte[] U(uint value) => BitConverter.GetBytes(value);
            void Write(uint address, params byte[][] parts) => memory.Write(address, parts.SelectMany(p => p).ToArray());

            var t = new FavouriteStrength.Targets { CallSite = caller + 6, Original = original, Random = randomCode };
            // push ebp; mov ebp, esp; push [ebp+0xC]; call original; add esp, 4; pop ebp; ret
            Write(caller, new byte[] { 0x55, 0x8B, 0xEC, 0xFF, 0x75, 0x0C }, Call(caller + 6, original), new byte[] { 0x83, 0xC4, 0x04, 0x5D, 0xC3 });
            Write(original, new byte[] { 0xC3 });
            Write(randomCode, new byte[] { 0xB8 }, U((uint)random), new byte[] { 0xC3 });
            Write(match + 0x78, BitConverter.GetBytes((short)70));
            Write(match + 0x26C, BitConverter.GetBytes((short)71));
            Write(homeTeam + 0xDF2, BitConverter.GetBytes((short)home));
            Write(awayTeam + 0xDF2, BitConverter.GetBytes((short)away));

            var strengths = new FavouriteStrength(memory, memory, t);
            Assert.True(strengths.Set(rules));
            if (!on)
                Assert.True(strengths.Set(null));
            Marshal.GetDelegateForFunctionPointer<Prepare>(new IntPtr(caller))(match, homeTeam, awayTeam);
            return new[] { 0x78u, 0x26Cu }.Select(o => (int)BitConverter.ToInt16(memory.Read(match + o, 2), 0)).ToArray();
        }

        [Theory]
        [InlineData(120, 80, 0, 300, 10)]    // 40 ahead at home: the highest rule
        [InlineData(80, 120, 0, 10, 300)]    // the same away
        [InlineData(119, 80, 0, 110, 90)]    // 39: the next one
        [InlineData(90, 80, 49, 110, 90)]    // exactly 10
        [InlineData(90, 80, 50, 100, 100)]   // the chance missed
        [InlineData(89, 80, 0, 100, 100)]    // no rule reached
        [InlineData(80, 80, 0, 100, 100)]
        public void Stub_SetsBothPercentages(int home, int away, int random, int expectedHome, int expectedAway) =>
            Assert.Equal(new[] { expectedHome, expectedAway }, Play(home, away, random, true, Rule(10, 50, 110, 90), Rule(40, 100, 300, 10)));

        [Fact]
        public void Stub_SwitchedOff_KeepsTheGamesPercentages() =>
            Assert.Equal(new[] { 70, 71 }, Play(120, 80, 0, false, Rule(10, 100, 110, 90)));

        private static T Field<T>(object owner, string name) => TestHelpers.Get<T>(owner, name);

        [Fact]
        public void View_SavesRules_NamesProblems_AndSetsThemAgainAfterARestart() => StaThread.Run(() =>
        {
            FakeGameMemory m = WithCallSite();
            var strengths = new FavouriteStrength(m, new TransferInjectorTests.FakeCode(m));
            var memory = new ProcessMemory();
            using (var view = new FavouriteView(memory))
            {
                view.RefreshValues();
                Assert.Equal("Kein Spiel verbunden", Field<Label>(view, "status").Text);
                TestHelpers.Invoke(view, "Save");
                view.Reapply();

                memory.mProc.Process = Process.GetCurrentProcess();
                view.Strengths = strengths;
                view.RefreshValues();
                Label status = Field<Label>(view, "status");
                Button save = Field<Button>(view, "save");
                CheckBox[] used = Field<CheckBox[]>(view, "used");
                NumericUpDown[] leads = Field<NumericUpDown[]>(view, "leads");
                Assert.True(Field<RadioButton>(view, "gameRules").Checked);
                Assert.False(leads[0].Enabled);
                TestHelpers.Click(save);
                Assert.Equal("Gespeichert", status.Text);
                Assert.Null(strengths.Current());

                Field<RadioButton>(view, "ownRules").Checked = true;
                Assert.True(leads[0].Enabled);
                leads[0].Value = 20;
                TestHelpers.Click(save);
                Assert.Equal("Zwei Regeln haben denselben Vorsprung", status.Text);
                foreach (CheckBox box in used)
                    box.Checked = false;
                Assert.False(leads[0].Enabled);
                TestHelpers.Click(save);
                Assert.Equal("Keine Regel ausgewählt", status.Text);
                used[0].Checked = true;
                Field<NumericUpDown[]>(view, "favourites")[0].Value = 150;
                TestHelpers.Click(save);
                Assert.Equal("Gespeichert", status.Text);
                Assert.Equal(new[] { 20, 100, 150, 100 }, Values(strengths.Current()));
                Assert.Equal(new[] { true, false, false }, used.Select(u => u.Checked));

                FakeGameMemory restarted = WithCallSite();
                view.Strengths = new FavouriteStrength(restarted, new TransferInjectorTests.FakeCode(restarted));
                view.Reapply();
                Assert.Equal(new[] { 20, 100, 150, 100 }, Values(view.Strengths.Current()));

                view.Strengths = new FavouriteStrength(new FakeGameMemory(), null);   // another version
                view.Reapply();
                TestHelpers.Click(save);
                Assert.Equal("Die Regeln ließen sich nicht setzen", status.Text);
                view.Strengths = new FavouriteStrength(new BrokenGameMemory(), null);
                view.Reapply();
                TestHelpers.Click(save);
                Assert.Equal("Fehler beim Speichern", status.Text);
                memory.mProc.Process = null;
            }
        });
    }
}
