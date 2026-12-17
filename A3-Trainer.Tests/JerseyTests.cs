using A3_Trainer.Controller;
using A3_Trainer.Model;
using A3_Trainer.View;
using AnstossTrainer.Shared;
using AnstossTrainer.Shared.Tests;
using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Xunit;

namespace A3_Trainer.Tests
{
    /// <summary>Reading, editing and drawing a club's two jersey sets.</summary>
    public class JerseyTests
    {
        private const uint Copy = 0x00A6BFB8;
        // München as the game has it: red with blue shoulders, red shorts, ringed red socks; the second set inverted.
        private static readonly byte[] Munich = { 0x41, 1, 0x11, 3, 0x43, 3, 0x13, 1 };

        private static uint Club(int index) => A3Addresses.ClubArray + (uint)(index * A3Addresses.ClubSize);

        // München (14/1) is loaded and its working copy holds the current jerseys; Hamburg (14/10) is not loaded.
        private static FakeGameMemory WithJerseys()
        {
            FakeGameMemory m = A3GameTests.Career();
            m.Put(Club(1) + A3Addresses.ClubJerseys, 0, 0, 0, 0, 0, 0, 0, 0);    // stale record
            m.Put(Club(10) + A3Addresses.ClubJerseys, 0x60, 1, 3, 1, 0x73, 3, 3, 11);
            m.Map(A3Addresses.ClubCache, A3Addresses.ClubCacheSlots * A3Addresses.ClubCacheEntrySize);
            m.Put(A3Addresses.ClubCache, 1, 14, 1);
            m.PutUInt32(A3Addresses.ClubCache + A3Addresses.ClubCacheObject, Copy);
            m.Map(Copy, 0x1390);
            m.Put(Copy + A3Addresses.ClubCopyJerseys, Munich);
            return m;
        }

        private static ProcessMemory Attached()
        {
            var memory = new ProcessMemory();
            memory.mProc.Process = Process.GetCurrentProcess();
            return memory;
        }

        [Fact]
        public void Jerseys_SplitTheBytesLikeTheEditor()
        {
            var jerseys = new ClubJerseys { Bytes = (byte[])Munich.Clone() };
            Assert.Equal(4, jerseys.Pattern(0));
            Assert.Equal("Schulter", Tables.ShirtPatterns[jerseys.Pattern(0)]);
            Assert.Equal(1, jerseys.ShirtColor(0));
            Assert.Equal(1, jerseys.ShortsColor(0));
            Assert.Equal(1, jerseys.SocksColor(0));
            Assert.True(jerseys.RingedSocks(0));
            Assert.Equal(3, jerseys.StripeColor(0));
            Assert.Equal(3, jerseys.ShirtColor(1));
            Assert.Equal(3, jerseys.SocksColor(1));

            ClubJerseys copy = jerseys.Clone();
            copy.Bytes[6] = 0xE3;                       // unknown high bits of the socks byte
            copy.SetSet(1, 9, 12, 0, 11, 2, false);
            Assert.Equal(new byte[] { 0x9C, 11, 0xE2, 0 }, copy.Bytes.Skip(4).ToArray());
            Assert.Equal(Munich, jerseys.Bytes);        // the clone has its own bytes
            Assert.Throws<ArgumentException>(() => jerseys.Bytes = new byte[4]);
            Assert.Throws<ArgumentException>(() => jerseys.Bytes = null);
            Assert.Equal(13, Tables.JerseyColors.Length);
            Assert.Equal(10, Tables.ShirtPatterns.Length);
        }

        [Fact]
        public void ReadJerseys_PrefersTheWorkingCopy()
        {
            var game = new A3Game(WithJerseys());
            Assert.Equal(Munich, game.ReadJerseys(new ClubKey(14, 1)).Bytes);
            ClubJerseys hamburg = game.ReadJerseys(new ClubKey(14, 10));
            Assert.Equal(new ClubKey(14, 10), hamburg.Key);
            Assert.Equal(6, hamburg.Pattern(0));
            Assert.Null(game.ReadJerseys(new ClubKey(14, 5)));
        }

        [Fact]
        public void ReadJerseys_WithoutMemory_IsNull()
        {
            FakeGameMemory m = A3GameTests.Career();
            m.Map(A3Addresses.ClubCache, A3Addresses.ClubCacheSlots * A3Addresses.ClubCacheEntrySize);
            m.Put(A3Addresses.ClubCache, 1, 14, 1);
            m.PutUInt32(A3Addresses.ClubCache + A3Addresses.ClubCacheObject, 0x00100000);   // not mapped
            Assert.Null(new A3Game(m).ReadJerseys(new ClubKey(14, 1)));
        }

        [Fact]
        public void SaveJerseys_WritesRecordAndWorkingCopy_OnlyWhenChanged()
        {
            FakeGameMemory m = WithJerseys();
            var game = new A3Game(m);
            ClubJerseys original = game.ReadJerseys(new ClubKey(14, 1));

            game.SaveJerseys(original, original.Clone());
            Assert.Empty(m.Writes);

            ClubJerseys edited = original.Clone();
            edited.SetSet(0, 1, 2, 11, 11, 2, false);
            game.SaveJerseys(original, edited);
            byte[] expected = { 0x12, 11, 2, 11, 0x43, 3, 0x13, 1 };
            Assert.Equal(expected, m.Read(Club(1) + A3Addresses.ClubJerseys, 8));
            Assert.Equal(expected, m.Read(Copy + A3Addresses.ClubCopyJerseys, 8));

            // A club the game hasn't loaded has only its record.
            ClubJerseys hamburg = game.ReadJerseys(new ClubKey(14, 10));
            ClubJerseys changed = hamburg.Clone();
            changed.SetSet(1, 0, 0, 0, 0, 0, true);
            game.SaveJerseys(hamburg, changed);
            Assert.Equal(new byte[] { 0, 0, 0x10, 0 }, m.Read(Club(10) + A3Addresses.ClubJerseys + 4, 4));
        }

        [Fact]
        public void View_ShowsAndSavesTheJerseys() => StaThread.Run(() =>
        {
            FakeGameMemory m = WithJerseys();
            using (var view = new JerseyView(Attached(), new A3Game(m)) { Club = new ClubKey(14, 1) })
            {
                view.RefreshValues();
                ComboBox[] pattern = TestHelpers.Get<ComboBox[]>(view, "pattern");
                ComboBox[] shirt = TestHelpers.Get<ComboBox[]>(view, "shirt");
                ComboBox[] stripes = TestHelpers.Get<ComboBox[]>(view, "stripes");
                ComboBox[] shorts = TestHelpers.Get<ComboBox[]>(view, "shorts");
                ComboBox[] socks = TestHelpers.Get<ComboBox[]>(view, "socks");
                CheckBox[] ringed = TestHelpers.Get<CheckBox[]>(view, "ringed");
                JerseyPreview[] preview = TestHelpers.Get<JerseyPreview[]>(view, "preview");
                Assert.Equal("Schulter", pattern[0].Text);
                Assert.Equal("rot", shirt[0].Text);
                Assert.Equal("blau", stripes[0].Text);
                Assert.Equal("rot", shorts[0].Text);
                Assert.Equal("rot", socks[0].Text);
                Assert.True(ringed[0].Checked);
                Assert.Equal("blau", shirt[1].Text);
                Assert.Equal(Munich, preview[1].Jerseys.Bytes);
                Assert.Equal(1, preview[1].Set);

                // The previews follow the inputs before saving.
                pattern[1].SelectedIndex = 8;
                Assert.Equal(8, preview[0].Jerseys.Pattern(1));
                Assert.Empty(m.Writes);

                shirt[0].SelectedIndex = 2;
                stripes[0].SelectedIndex = 11;
                shorts[0].SelectedIndex = 11;
                socks[0].SelectedIndex = 2;
                ringed[0].Checked = false;
                TestHelpers.Click(TestHelpers.Get<Button>(view, "save"));

                Assert.Equal("Gespeichert", TestHelpers.Get<Label>(view, "status").Text);
                byte[] expected = { 0x42, 11, 2, 11, 0x83, 3, 0x13, 1 };
                Assert.Equal(expected, m.Read(Copy + A3Addresses.ClubCopyJerseys, 8));
                Assert.Equal(expected, m.Read(Club(1) + A3Addresses.ClubJerseys, 8));
                Assert.Equal("gelb", shirt[0].Text);
            }
        });

        [Fact]
        public void View_KeepsUnknownValues_AndReportsErrors() => StaThread.Run(() =>
        {
            FakeGameMemory m = WithJerseys();
            m.Put(Copy + A3Addresses.ClubCopyJerseys, 0xF1, 40, 0x11, 3);    // pattern 15, shorts 40: not in the lists
            using (var view = new JerseyView(Attached(), new A3Game(m)) { Club = new ClubKey(14, 1) })
            {
                view.RefreshValues();
                Assert.Equal(-1, TestHelpers.Get<ComboBox[]>(view, "pattern")[0].SelectedIndex);
                Assert.Equal(-1, TestHelpers.Get<ComboBox[]>(view, "shorts")[0].SelectedIndex);
                TestHelpers.Click(TestHelpers.Get<Button>(view, "save"));
                Assert.Empty(m.Writes);

                TestHelpers.Set(view, "game", new A3Game(new ReadOnlyGameMemory(m)));
                TestHelpers.Get<ComboBox[]>(view, "socks")[1].SelectedIndex = 0;
                TestHelpers.Click(TestHelpers.Get<Button>(view, "save"));
                Assert.Equal("Fehler beim Speichern", TestHelpers.Get<Label>(view, "status").Text);

                view.Club = new ClubKey(14, 5);
                view.RefreshValues();
                Assert.Equal("Kein Verein gefunden", TestHelpers.Get<Label>(view, "status").Text);
                Assert.False(TestHelpers.Get<Button>(view, "save").Enabled);
                Assert.Null(TestHelpers.Get<JerseyPreview[]>(view, "preview")[0].Jerseys);
                Assert.Equal(-1, TestHelpers.Get<ComboBox[]>(view, "shirt")[0].SelectedIndex);
            }
        });

        [Fact]
        public void View_Save_AsksForTheGame_WhenItIsGone() => StaThread.Run(() =>
        {
            FakeGameMemory m = WithJerseys();
            ProcessMemory memory = Attached();
            using (var view = new JerseyView(memory, new A3Game(m)) { Club = new ClubKey(14, 1) })
            {
                view.RefreshValues();
                memory.mProc.Process = null;
                TestHelpers.ExpectDialog("Error", () => TestHelpers.Click(TestHelpers.Get<Button>(view, "save")));
                Assert.Empty(m.Writes);
            }
        });

        [Fact]
        public void Preview_DrawsEveryPatternAndRingedSocks() => StaThread.Run(() =>
        {
            using (var preview = new JerseyPreview { Size = new Size(70, 150), BackColor = Color.White })
            using (var bitmap = new Bitmap(70, 150))
            {
                preview.DrawToBitmap(bitmap, new Rectangle(0, 0, 70, 150));    // no jerseys: nothing drawn
                Assert.Equal(Color.White.ToArgb(), bitmap.GetPixel(35, 50).ToArgb());

                for (int pattern = 0; pattern < Tables.ShirtPatterns.Length; pattern++)
                {
                    var jerseys = new ClubJerseys();
                    jerseys.SetSet(0, pattern, 0, 1, 3, 11, pattern % 2 == 0);
                    preview.Jerseys = jerseys;
                    preview.DrawToBitmap(bitmap, new Rectangle(0, 0, 70, 150));
                    Assert.Equal(pattern == 0, !JerseyPreview.PatternAreas(pattern).Any());
                }
                // The shirt middle of the last (diagonal) one is drawn, not background.
                Assert.NotEqual(Color.White.ToArgb(), bitmap.GetPixel(35, 45).ToArgb());
                Assert.Equal(Color.Gray, JerseyPreview.ToColor(13));
                Assert.Equal(Color.Gray, JerseyPreview.ToColor(-1));
                Assert.Equal(Tables.JerseyColors.Length, JerseyPreview.Colors.Length);
            }
        });

        [Fact]
        public void ColorList_DrawsSwatchAndName() => StaThread.Run(() =>
        {
            using (var list = new ComboBox())
            using (var bitmap = new Bitmap(120, 20))
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                list.Items.AddRange(Tables.JerseyColors);
                var bounds = new Rectangle(0, 0, 120, 20);
                JerseyView.DrawColorItem(list, new DrawItemEventArgs(g, list.Font, bounds, 1, DrawItemState.None, Color.Black, Color.White));
                Assert.Equal(JerseyPreview.Colors[1].ToArgb(), bitmap.GetPixel(10, 10).ToArgb());
                JerseyView.DrawColorItem(list, new DrawItemEventArgs(g, list.Font, bounds, -1, DrawItemState.None, Color.Black, Color.Blue));
                Assert.Equal(Color.Blue.ToArgb(), bitmap.GetPixel(10, 10).ToArgb());
            }
        });
    }
}
