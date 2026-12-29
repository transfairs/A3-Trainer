using A3_Trainer.Controller;
using A3_Trainer.Model;
using A3_Trainer.View;
using AnstossTrainer.Shared;
using AnstossTrainer.Shared.Tests;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using Xunit;

namespace A3_Trainer.Tests
{
    /// <summary>Reading a club's manager and trainer and letting the board dismiss them.</summary>
    public class StaffTests
    {
        private static readonly uint Munich = A3Addresses.ClubArray + (uint)A3Addresses.ClubSize;
        private const uint Copy = 0x07000000;

        // München (club 1): computer manager 3 ("Huhn Oliver") and trainer 5 ("Oliver Huhn") in the record.
        private static FakeGameMemory WithStaff(bool loaded = false)
        {
            FakeGameMemory m = A3GameTests.WithNamePool(A3GameTests.Career());
            m.Map(A3Addresses.TrainerList, A3Addresses.TrainerSlots * A3Addresses.TrainerSize);
            m.Put(A3Addresses.TrainerList + 3 * A3Addresses.TrainerSize, 2, 0, 1, 0);
            m.Put(A3Addresses.TrainerList + 5 * A3Addresses.TrainerSize, 1, 0, 2, 0);
            m.PutUInt16(Munich + A3Addresses.ClubCoachManager, 3);
            m.PutUInt16(Munich + A3Addresses.ClubCoachTrainer, 5);
            m.Put(Munich + A3Addresses.ClubHumanManager, 0, 0);
            m.Put(Munich + A3Addresses.ClubDismissManager, 0, 0);
            if (loaded)
            {
                // The loaded copy has trainer 3 in both roles and a vote against him.
                m.Map(A3Addresses.ClubCache, A3Addresses.ClubCacheSlots * A3Addresses.ClubCacheEntrySize);
                m.Put(A3Addresses.ClubCache, 1, 14, 1);
                m.PutUInt32(A3Addresses.ClubCache + A3Addresses.ClubCacheObject, Copy);
                m.Map(Copy, 0x200);
                m.PutUInt16(Copy + A3Addresses.ClubCopyCoachBoth, 3);
                m.Put(Copy + A3Addresses.ClubCopyDismissManager, 70);
            }
            return m;
        }

        // München run by human manager 1 ("Test Coach") as manager and trainer.
        private static FakeGameMemory WithHuman()
        {
            FakeGameMemory m = WithStaff();
            m.Put(A3Addresses.ManagerFirstName, Encoding.ASCII.GetBytes("Test").Concat(new byte[6]).ToArray());
            m.Put(A3Addresses.ManagerLastName, Encoding.ASCII.GetBytes("Coach").Concat(new byte[11]).ToArray());
            m.PutUInt16(Munich + A3Addresses.ClubCoachManager, 0);
            m.Put(Munich + A3Addresses.ClubHumanManager, 1, 1);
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
        public void ReadStaff_ReadsTheRecord_OrTheLoadedCopy()
        {
            ClubStaff record = new A3Game(WithStaff()).ReadStaff(new ClubKey(14, 1));
            Assert.Equal(new[] { 3, 5, 0, 0, 0 }, new[] { record.Manager, record.Trainer, record.Both, record.HumanManager, record.DismissManager });
            Assert.Equal("Huhn Oliver", record.ManagerName);
            Assert.Equal("Oliver Huhn", record.TrainerName);
            Assert.True(record.ManagerDismissable && record.TrainerDismissable);
            Assert.False(record.SharedCoach);

            ClubStaff loaded = new A3Game(WithStaff(loaded: true)).ReadStaff(new ClubKey(14, 1));
            Assert.Equal(new[] { 0, 0, 3, 70 }, new[] { loaded.Manager, loaded.Trainer, loaded.Both, loaded.DismissManager });
            Assert.Equal("Huhn Oliver", loaded.ManagerName);
            Assert.Equal("Huhn Oliver", loaded.TrainerName);
            Assert.True(loaded.SharedCoach);

            Assert.Null(new A3Game(WithStaff()).ReadStaff(new ClubKey(14, 50)));
        }

        [Fact]
        public void ReadStaff_NamesAHumanManager_AndKeepsHimInOffice()
        {
            ClubStaff staff = new A3Game(WithHuman()).ReadStaff(new ClubKey(14, 1));
            Assert.Equal("Test Coach", staff.ManagerName);
            Assert.Equal("Test Coach", staff.TrainerName);
            Assert.False(staff.ManagerDismissable);
            Assert.False(staff.TrainerDismissable);
        }

        [Fact]
        public void ReadStaff_GivesNoNameForAnEmptyOrUnknownSlot()
        {
            FakeGameMemory m = WithStaff();
            m.PutUInt16(Munich + A3Addresses.ClubCoachManager, 0);
            m.PutUInt16(Munich + A3Addresses.ClubCoachTrainer, A3Addresses.TrainerSlots);
            ClubStaff staff = new A3Game(m).ReadStaff(new ClubKey(14, 1));
            Assert.Equal("", staff.ManagerName);
            Assert.Equal("", staff.TrainerName);
            Assert.False(staff.ManagerDismissable);
        }

        [Fact]
        public void SaveStaff_WritesTheVotes_ToRecordAndCopy_AndClearsThem()
        {
            FakeGameMemory m = WithStaff(loaded: true);
            var game = new A3Game(m);
            ClubStaff original = game.ReadStaff(new ClubKey(14, 1));

            game.SaveStaff(original, dismissManager: false, dismissTrainer: true);

            Assert.Equal(new byte[] { 0 }, m.WrittenAt(Munich + A3Addresses.ClubDismissManager));
            Assert.Equal(new byte[] { 0 }, m.WrittenAt(Copy + A3Addresses.ClubCopyDismissManager));
            Assert.Equal(new byte[] { A3Game.DismissVote }, m.WrittenAt(Munich + A3Addresses.ClubDismissTrainer));
            Assert.Equal(new byte[] { A3Game.DismissVote }, m.WrittenAt(Copy + A3Addresses.ClubCopyDismissTrainer));
        }

        [Fact]
        public void SaveStaff_LeavesAHumanManagerAlone()
        {
            FakeGameMemory m = WithHuman();
            var game = new A3Game(m);
            game.SaveStaff(game.ReadStaff(new ClubKey(14, 1)), true, true);

            Assert.Null(m.WrittenAt(Munich + A3Addresses.ClubDismissManager));
            Assert.Null(m.WrittenAt(Munich + A3Addresses.ClubDismissTrainer));
        }

        [Fact]
        public void StaffView_ShowsTheCoaches_AndSavesADismissal() => StaThread.Run(() =>
        {
            FakeGameMemory m = WithStaff();
            using (var view = new StaffView(Attached(), new A3Game(m)) { Club = new ClubKey(14, 1) })
            {
                view.RefreshValues();
                Assert.Equal("Huhn Oliver", Field<Label>(view, "manager").Text);
                Assert.Equal("Oliver Huhn", Field<Label>(view, "trainer").Text);
                CheckBox manager = Field<CheckBox>(view, "dismissManager");
                CheckBox trainer = Field<CheckBox>(view, "dismissTrainer");
                Assert.True(manager.Enabled && trainer.Enabled);
                Assert.False(manager.Checked || trainer.Checked);

                trainer.Checked = true;
                Assert.False(manager.Checked);
                TestHelpers.Click(Field<Button>(view, "save"));

                Assert.Equal("Gespeichert", Field<Label>(view, "status").Text);
                Assert.Equal(new byte[] { A3Game.DismissVote }, m.WrittenAt(Munich + A3Addresses.ClubDismissTrainer));
                Assert.Null(m.WrittenAt(Munich + A3Addresses.ClubDismissManager));
                Assert.True(trainer.Checked);
            }
        });

        [Fact]
        public void StaffView_CouplesTheBoxes_ForOneCoachInBothRoles() => StaThread.Run(() =>
        {
            using (var view = new StaffView(Attached(), new A3Game(WithStaff(loaded: true))) { Club = new ClubKey(14, 1) })
            {
                view.RefreshValues();
                CheckBox manager = Field<CheckBox>(view, "dismissManager");
                CheckBox trainer = Field<CheckBox>(view, "dismissTrainer");
                Assert.True(manager.Checked);
                Assert.True(trainer.Checked);

                trainer.Checked = false;
                Assert.False(manager.Checked);
                manager.Checked = true;
                Assert.True(trainer.Checked);
            }
        });

        [Fact]
        public void StaffView_MarksAHumanManager_AndDisablesTheBoxes() => StaThread.Run(() =>
        {
            using (var view = new StaffView(Attached(), new A3Game(WithHuman())) { Club = new ClubKey(14, 1) })
            {
                view.RefreshValues();
                Assert.Equal("Test Coach (Spieler 1)", Field<Label>(view, "manager").Text);
                Assert.False(Field<CheckBox>(view, "dismissManager").Enabled);
                Assert.False(Field<CheckBox>(view, "dismissTrainer").Enabled);
            }
            FakeGameMemory m = WithStaff();
            m.PutUInt16(Munich + A3Addresses.ClubCoachManager, 0);
            using (var view = new StaffView(Attached(), new A3Game(m)) { Club = new ClubKey(14, 1) })
            {
                view.RefreshValues();
                Assert.Equal("keiner", Field<Label>(view, "manager").Text);
            }
        });

        [Fact]
        public void StaffView_WithoutAClubOrGame_ShowsNothing() => StaThread.Run(() =>
        {
            using (var view = new StaffView(new ProcessMemory(), new A3Game(WithStaff())) { Club = new ClubKey(14, 1) })
            {
                view.RefreshValues();
                Assert.False(Field<Button>(view, "save").Enabled);
                Assert.Equal("Kein Verein gefunden", Field<Label>(view, "status").Text);
                TestHelpers.Click(Field<Button>(view, "reload"));
            }
        });

        [Fact]
        public void StaffView_ReportsAFailedSave() => StaThread.Run(() =>
        {
            using (var view = new StaffView(Attached(), new A3Game(new ReadOnlyGameMemory(WithStaff()))) { Club = new ClubKey(14, 1) })
            {
                view.RefreshValues();
                Field<CheckBox>(view, "dismissManager").Checked = true;
                TestHelpers.Click(Field<Button>(view, "save"));

                Assert.Equal("Fehler beim Speichern", Field<Label>(view, "status").Text);
            }
        });

        private static readonly uint Assistant = A3Addresses.TrainerList + 7u * A3Addresses.TrainerSize;
        private static readonly uint Goalkeeping = A3Addresses.GoalkeepingCoachList + 4u * A3Addresses.TrainerSize;

        // München with assistant coach 7 ("Oliver Huhn") and goalkeeping coach 4 ("Huhn Oliver"), base year 2000.
        private static FakeGameMemory WithAssistants(bool loaded = false)
        {
            FakeGameMemory m = WithStaff(loaded);
            m.PutUInt16(A3Addresses.BaseYear, 2000);
            m.Map(A3Addresses.GoalkeepingCoachList, A3Addresses.GoalkeepingCoachSlots * A3Addresses.TrainerSize);
            m.Put(Assistant, 1, 0, 2, 0, 8, 3, 4, 0, 1, 2, 0xA0, 7, 2, 0, 0, 0, 0x50, 0xC3, 0, 0);
            m.Put(Goalkeeping, 2, 0, 1, 0, 6, 0, 6, 0, 1, 2, 0xA0, 7, 1, 0, 0, 0, 0x10, 0x27, 0, 0);
            m.PutUInt16(Munich + A3Addresses.ClubAssistantCoach, loaded ? 0 : 7);
            m.PutUInt16(Munich + A3Addresses.ClubGoalkeepingCoach, loaded ? 0 : 4);
            if (loaded)
            {
                m.PutUInt16(Copy + A3Addresses.ClubCopyAssistantCoach, 7);
                m.PutUInt16(Copy + A3Addresses.ClubCopyGoalkeepingCoach, 4);
            }
            return m;
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void ReadAssistantCoach_ReadsBothKinds_FromRecordOrLoadedCopy(bool loaded)
        {
            var game = new A3Game(WithAssistants(loaded));
            AssistantCoach coach = game.ReadAssistantCoach(new ClubKey(14, 1), goalkeeping: false);
            Assert.Equal(new object[] { 7, "Oliver", "Huhn", 8, 4, 2002, 50000 },
                new object[] { coach.Number, coach.FirstName, coach.LastName, coach.Competence, coach.Reputation, coach.ContractEnd, coach.Salary });
            coach = game.ReadAssistantCoach(new ClubKey(14, 1), goalkeeping: true);
            Assert.Equal(new object[] { 4, "Huhn", 6, 2001, 10000 }, new object[] { coach.Number, coach.FirstName, coach.Competence, coach.ContractEnd, coach.Salary });
        }

        [Fact]
        public void ReadAssistantCoach_IsNull_WithoutClubOrCoach()
        {
            FakeGameMemory m = WithAssistants();
            Assert.Null(new A3Game(m).ReadAssistantCoach(new ClubKey(14, 50), false));
            m.PutUInt16(Munich + A3Addresses.ClubAssistantCoach, 0);
            m.PutUInt16(Munich + A3Addresses.ClubGoalkeepingCoach, A3Addresses.GoalkeepingCoachSlots);
            Assert.Null(new A3Game(m).ReadAssistantCoach(new ClubKey(14, 1), false));
            Assert.Null(new A3Game(m).ReadAssistantCoach(new ClubKey(14, 1), true));

            FakeGameMemory unreadable = WithStaff();   // without the goalkeeping coaches' list
            unreadable.PutUInt16(Munich + A3Addresses.ClubGoalkeepingCoach, 4);
            Assert.Null(new A3Game(unreadable).ReadAssistantCoach(new ClubKey(14, 1), true));
        }

        [Fact]
        public void StaffView_EditsTheAssistantCoaches() => StaThread.Run(() =>
        {
            FakeGameMemory m = WithAssistants();
            using (var view = new StaffView(Attached(), new A3Game(m)) { Club = new ClubKey(14, 1) })
            {
                view.RefreshValues();
                object assistant = Field<object>(view, "assistant"), goalkeeping = Field<object>(view, "goalkeeping");
                Assert.Equal("Oliver", Field<TextBox>(assistant, "firstName").Text);
                Assert.Equal("Schleifer", Field<ComboBox>(assistant, "reputation").Text);
                Assert.Equal(2005, Field<NumericUpDown>(assistant, "contractEnd").Maximum);
                TestHelpers.Click(Field<Button>(view, "save"));
                Assert.Empty(m.Writes);   // nothing changed

                Field<TextBox>(assistant, "firstName").Text = "Huhn";
                Field<TextBox>(assistant, "lastName").Text = " ";   // stays
                Field<NumericUpDown>(assistant, "competence").Value = 15;
                Field<ComboBox>(assistant, "reputation").SelectedIndex = 2;
                Field<NumericUpDown>(assistant, "salary").Value = 370000;
                Field<NumericUpDown>(assistant, "contractEnd").Value = 2004;
                Field<TextBox>(goalkeeping, "lastName").Text = "Huhn";
                Field<NumericUpDown>(goalkeeping, "competence").Value = 9;
                TestHelpers.Click(Field<Button>(view, "save"));

                Assert.Equal("Gespeichert", Field<Label>(view, "status").Text);
                Assert.Equal(new byte[] { 2, 0, 2, 0, 15, 3, 2, 0, 1, 2, 0xA0, 7, 4, 0, 0, 0 }, m.Read(Assistant, 16));
                Assert.Equal(370000u, m.ReadUInt32(Assistant + A3Addresses.CoachSalary));
                Assert.Equal(new byte[] { 2, 0, 2, 0, 9, 0, 6 }, m.Read(Goalkeeping, 7));

                m.PutUInt16(Munich + A3Addresses.ClubAssistantCoach, 0);
                view.RefreshValues();
                Assert.False(Field<TextBox>(assistant, "firstName").Enabled);
                Assert.Equal("", Field<TextBox>(assistant, "firstName").Text);
                TestHelpers.Click(Field<Button>(view, "save"));   // only the goalkeeping coach is left
                Assert.Equal("Gespeichert", Field<Label>(view, "status").Text);
            }
        });
    }
}
