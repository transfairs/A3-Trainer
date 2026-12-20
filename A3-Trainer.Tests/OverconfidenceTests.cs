using A3_Trainer.Controller;
using AnstossTrainer.Shared;
using AnstossTrainer.Shared.Tests;
using System.Diagnostics;
using System.Linq;
using System.Windows.Forms;
using Xunit;

namespace A3_Trainer.Tests
{
    /// <summary>The factor of the favourite's overconfidence chance in the game's code.</summary>
    public class OverconfidenceTests
    {
        // The four imul instructions as in the game: imul ecx, ecx, 3 (the third one imul eax, eax, 3).
        internal static FakeGameMemory WithCode()
        {
            var m = new FakeGameMemory();
            foreach (uint site in Overconfidence.FactorSites)
            {
                m.Map(site - 2, 3);
                m.Put(site - 2, 0x6B, site == 0x006F7564 ? (byte)0xC0 : (byte)0xC9, 3);
            }
            return m;
        }

        [Fact]
        public void Set_WritesTheFactorAtAllFourPlaces()
        {
            FakeGameMemory m = WithCode();
            var code = new TransferInjectorTests.FakeCode(m);
            var malus = new Overconfidence(m, code);
            Assert.Equal(3, malus.Current());

            Assert.True(malus.Set(3));
            Assert.Empty(m.Writes);
            Assert.True(malus.Set(0));
            Assert.Equal(0, malus.Current());
            Assert.All(Overconfidence.FactorSites, site => Assert.Equal(new byte[] { 0 }, m.Read(site, 1)));
            Assert.True(malus.Set(2));
            Assert.Equal(2, malus.Current());
            Assert.False(malus.Set(5));
            Assert.Equal(new[] { "Normal", "Seltener", "Viel seltener", "Aus" }, Overconfidence.Factors.Select(Overconfidence.Text));

            code.RefuseWrites = true;
            Assert.False(malus.Set(1));
        }

        [Fact]
        public void Current_NeedsTheExpectedCode()
        {
            Assert.Null(new Overconfidence(new FakeGameMemory(), null).Current());
            Assert.False(new Overconfidence(new FakeGameMemory(), null).Set(0));

            FakeGameMemory m = WithCode();
            m.Put(Overconfidence.FactorSites[1], 2);                  // places disagree
            Assert.Null(new Overconfidence(m, null).Current());
            m = WithCode();
            m.Put(Overconfidence.FactorSites[2] - 1, 0xC1);           // another instruction
            Assert.Null(new Overconfidence(m, null).Current());
            m = WithCode();
            m.Put(Overconfidence.FactorSites[0] - 2, 0x90);
            Assert.Null(new Overconfidence(m, null).Current());
            m = WithCode();
            foreach (uint site in Overconfidence.FactorSites)
                m.Put(site, 7);                                       // not a factor the trainer writes
            Assert.Null(new Overconfidence(m, null).Current());
        }

        [Fact]
        public void Menu_SetsTheFactorNow_OrWhenTheGameIsAttached() => StaThread.Run(() =>
        {
            FakeGameMemory m = WithCode();
            using (MainWindow window = MainWindowTests.Window(m, attached: false))
            {
                TestHelpers.Set(window, "overconfidence", new Overconfidence(m, new TransferInjectorTests.FakeCode(m)));
                var menu = (ToolStripMenuItem)MainWindowTests.MenuItem(window, "Spielmechaniken", "Überheblichkeit der Favoriten");
                ToolStripMenuItem Item(string text) => menu.DropDownItems.Cast<ToolStripMenuItem>().Single(i => i.Text == text);
                Assert.True(Item("Normal").Checked);

                TestHelpers.Click(Item("Aus"));                       // no game yet: only remembered
                Assert.True(Item("Aus").Checked);
                Assert.Empty(m.Writes);

                TestHelpers.Get<ProcessMemory>(window, "memory").mProc.Process = Process.GetCurrentProcess();
                TestHelpers.Invoke(window, "ApplyOverconfidence");    // as on attaching
                Assert.Equal(0, new Overconfidence(m, null).Current());
                TestHelpers.Click(Item("Seltener"));
                Assert.Equal(2, new Overconfidence(m, null).Current());
                Assert.False(Item("Aus").Checked);

                // Another game version: the menu shows the game's own behaviour.
                TestHelpers.Set(window, "overconfidence", new Overconfidence(new FakeGameMemory(), null));
                TestHelpers.Click(Item("Aus"));
                Assert.True(Item("Normal").Checked);
                TestHelpers.Get<ProcessMemory>(window, "memory").mProc.Process = null;
            }
        });
    }
}
