using A3_Trainer.Controller;
using A3_Trainer.Model;
using A3_Trainer.View;
using AnstossTrainer.Shared;
using AnstossTrainer.Shared.Tests;
using System;
using System.Diagnostics;
using System.Windows.Forms;
using Xunit;

namespace A3_Trainer.Tests
{
    /// <summary>Reading and editing a club's will to win, mood and respect.</summary>
    public class SpiritTests
    {
        private static readonly uint Munich = A3Addresses.ClubArray + (uint)A3Addresses.ClubSize;
        private const uint Copy = 0x07000000;

        // München (club 1): will to win 90 from the squad, -3 from events; mood 120 and respect 60 in the record.
        private static FakeGameMemory WithSpirit(bool loaded)
        {
            FakeGameMemory m = A3GameTests.Career();
            m.PutUInt16(Munich + A3Addresses.ClubWinningBase, 90);
            m.PutUInt16(Munich + A3Addresses.ClubWinningBonus, unchecked((ushort)-3));
            m.Put(Munich + A3Addresses.ClubMood, 120);
            m.PutUInt16(Munich + A3Addresses.ClubRespect, 60);
            if (loaded)
            {
                // The loaded copy is ahead of the record: mood 134, respect 140.
                m.Map(A3Addresses.ClubCache, A3Addresses.ClubCacheSlots * A3Addresses.ClubCacheEntrySize);
                m.Put(A3Addresses.ClubCache, 1, 14, 1);
                m.PutUInt32(A3Addresses.ClubCache + A3Addresses.ClubCacheObject, Copy);
                m.Map(Copy, 0x200);
                m.Put(Copy + A3Addresses.ClubCopyMood, 134);
                m.PutUInt16(Copy + A3Addresses.ClubCopyRespect, 140);
            }
            return m;
        }

        private static ProcessMemory Attached()
        {
            var memory = new ProcessMemory();
            memory.mProc.Process = Process.GetCurrentProcess();
            return memory;
        }

        private static T Field<T>(object owner, string name) => TestHelpers.Get<T>(owner, name);

        [Fact]
        public void ReadSpirit_TakesTheWillToWinFromTheRecord_AndMoodAndRespectFromTheLoadedCopy()
        {
            ClubSpirit record = new A3Game(WithSpirit(false)).ReadSpirit(new ClubKey(14, 1));
            Assert.Equal(new[] { 90, -3, 87, 120, 60 }, new[] { record.WinningBase, record.WinningBonus, record.Winning, record.Mood, record.Respect });

            ClubSpirit loaded = new A3Game(WithSpirit(true)).ReadSpirit(new ClubKey(14, 1));
            Assert.Equal(new[] { 87, 134, 140 }, new[] { loaded.Winning, loaded.Mood, loaded.Respect });

            Assert.Null(new A3Game(WithSpirit(false)).ReadSpirit(new ClubKey(14, 50)));
        }

        [Fact]
        public void Winning_IsLimitedTo0To200_AndSetByTheBonus()
        {
            var spirit = new ClubSpirit { WinningBase = 150, WinningBonus = 80 };
            Assert.Equal(200, spirit.Winning);
            spirit.WinningBonus = -170;
            Assert.Equal(0, spirit.Winning);

            spirit.SetWinning(120);
            Assert.Equal(-30, spirit.WinningBonus);
            spirit.SetWinning(250);
            Assert.Equal(50, spirit.WinningBonus);
        }

        [Fact]
        public void SaveSpirit_WritesTheBonus_AndMoodAndRespectToRecordAndCopy()
        {
            FakeGameMemory m = WithSpirit(true);
            var game = new A3Game(m);
            ClubSpirit original = game.ReadSpirit(new ClubKey(14, 1));
            ClubSpirit edited = original.Clone();
            edited.SetWinning(100);
            edited.Mood = 180;
            edited.Respect = 200;

            game.SaveSpirit(original, edited);

            Assert.Equal(BitConverter.GetBytes((short)10), m.WrittenAt(Munich + A3Addresses.ClubWinningBonus));
            Assert.Null(m.WrittenAt(Munich + A3Addresses.ClubWinningBase));
            Assert.Equal(new byte[] { 180 }, m.WrittenAt(Munich + A3Addresses.ClubMood));
            Assert.Equal(new byte[] { 180 }, m.WrittenAt(Copy + A3Addresses.ClubCopyMood));
            Assert.Equal(BitConverter.GetBytes((short)200), m.WrittenAt(Munich + A3Addresses.ClubRespect));
            Assert.Equal(BitConverter.GetBytes((short)200), m.WrittenAt(Copy + A3Addresses.ClubCopyRespect));
        }

        [Fact]
        public void SaveSpirit_WithoutALoadedCopy_WritesTheRecord_AndNothingUnchanged()
        {
            FakeGameMemory m = WithSpirit(false);
            var game = new A3Game(m);
            ClubSpirit original = game.ReadSpirit(new ClubKey(14, 1));
            ClubSpirit edited = original.Clone();
            edited.Respect = 99;

            game.SaveSpirit(original, edited);

            Assert.Equal(BitConverter.GetBytes((short)99), m.WrittenAt(Munich + A3Addresses.ClubRespect));
            Assert.Null(m.WrittenAt(Munich + A3Addresses.ClubWinningBonus));
            Assert.Null(m.WrittenAt(Munich + A3Addresses.ClubMood));

            game.SaveSpirit(edited, edited.Clone());
        }

        [Fact]
        public void SpiritView_ShowsEditsAndSaves() => StaThread.Run(() =>
        {
            FakeGameMemory m = WithSpirit(true);
            using (var view = new SpiritView(Attached(), new A3Game(m)) { Club = new ClubKey(14, 1) })
            {
                view.RefreshValues();
                NumericUpDown winning = Field<NumericUpDown>(view, "winning");
                Assert.Equal(87, winning.Value);
                Assert.Equal("davon aus dem Kader: 90", Field<Label>(view, "winningBase").Text);
                Assert.Equal(134, Field<NumericUpDown>(view, "mood").Value);
                Assert.Equal(140, Field<NumericUpDown>(view, "respect").Value);

                winning.Value = 150;
                Field<NumericUpDown>(view, "mood").Value = 20;
                TestHelpers.Click(Field<Button>(view, "save"));

                Assert.Equal("Gespeichert", Field<Label>(view, "status").Text);
                Assert.Equal(BitConverter.GetBytes((short)60), m.WrittenAt(Munich + A3Addresses.ClubWinningBonus));
                Assert.Equal(new byte[] { 20 }, m.WrittenAt(Copy + A3Addresses.ClubCopyMood));
                Assert.Null(m.WrittenAt(Copy + A3Addresses.ClubCopyRespect));
            }
        });

        [Fact]
        public void SpiritView_LeavesValuesOutsideTheRange_UntilEdited() => StaThread.Run(() =>
        {
            FakeGameMemory m = WithSpirit(false);
            m.PutUInt16(Munich + A3Addresses.ClubWinningBonus, 150);   // 240 before the limit
            m.Put(Munich + A3Addresses.ClubMood, 230);
            m.PutUInt16(Munich + A3Addresses.ClubRespect, unchecked((ushort)-5));
            using (var view = new SpiritView(Attached(), new A3Game(m)) { Club = new ClubKey(14, 1) })
            {
                view.RefreshValues();
                Assert.Equal(200, Field<NumericUpDown>(view, "winning").Value);
                Assert.Equal(200, Field<NumericUpDown>(view, "mood").Value);
                Assert.Equal(0, Field<NumericUpDown>(view, "respect").Value);

                TestHelpers.Click(Field<Button>(view, "save"));

                Assert.Null(m.WrittenAt(Munich + A3Addresses.ClubWinningBonus));
                Assert.Null(m.WrittenAt(Munich + A3Addresses.ClubMood));
                Assert.Null(m.WrittenAt(Munich + A3Addresses.ClubRespect));

                Field<NumericUpDown>(view, "respect").Value = 50;
                TestHelpers.Click(Field<Button>(view, "save"));
                Assert.Equal(BitConverter.GetBytes((short)50), m.WrittenAt(Munich + A3Addresses.ClubRespect));
            }
        });

        [Fact]
        public void SpiritView_WithoutAClubOrGame_ShowsNothing() => StaThread.Run(() =>
        {
            using (var view = new SpiritView(new ProcessMemory(), new A3Game(WithSpirit(false))) { Club = new ClubKey(14, 1) })
            {
                view.RefreshValues();
                Assert.False(Field<Button>(view, "save").Enabled);
                Assert.Equal("Kein Verein gefunden", Field<Label>(view, "status").Text);
            }
            using (var view = new SpiritView(Attached(), new A3Game(WithSpirit(false))) { Club = new ClubKey(14, 50) })
            {
                view.RefreshValues();
                Assert.Equal("", Field<Label>(view, "winningBase").Text);
            }
        });

        [Fact]
        public void SpiritView_ReportsAFailedSave() => StaThread.Run(() =>
        {
            using (var view = new SpiritView(Attached(), new A3Game(new ReadOnlyGameMemory(WithSpirit(false)))) { Club = new ClubKey(14, 1) })
            {
                view.RefreshValues();
                Field<NumericUpDown>(view, "respect").Value = 1;
                TestHelpers.Click(Field<Button>(view, "save"));

                Assert.Equal("Fehler beim Speichern", Field<Label>(view, "status").Text);
            }
        });
    }
}
