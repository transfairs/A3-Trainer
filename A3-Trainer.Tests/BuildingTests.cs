using A3_Trainer.Controller;
using A3_Trainer.Model;
using A3_Trainer.View;
using AnstossTrainer.Shared;
using AnstossTrainer.Shared.Tests;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using Xunit;

namespace A3_Trainer.Tests
{
    /// <summary>Building prices and the grounds of the clubs.</summary>
    public class BuildingTests
    {
        private const uint TypeData = 0x07200000;
        private const int School = 27;
        private static readonly uint Munich = A3Addresses.ClubArray + (uint)A3Addresses.ClubSize;
        private static readonly uint Map = BuildingAddress.MapData + (uint)BuildingAddress.MapSize;   // the second map

        private static uint Type(int id) => TypeData + (uint)(id * 0x500);

        // Buildings 0 (Kiosk), 2 (a path) and 27 (Jugendinternat); 1 isn't made. München (14/1) has the second map:
        // a finished kiosk, a boarding school with 9 weeks left, a path, a planned kiosk and a removed one.
        private static FakeGameMemory WithBuildings()
        {
            FakeGameMemory m = A3GameTests.Career();
            m.Map(BuildingAddress.Types, BuildingAddress.TypeSlots * 4);
            m.PutUInt32(BuildingAddress.Ready, 1);
            m.PutUInt32(BuildingAddress.TypeCount, 28);
            PutType(m, 0, "Kiosk", 50000, 2);
            PutType(m, 2, "Weg", 100, 0);
            PutType(m, School, "Jugendinternat", 3000000, 20);
            m.Map(BuildingAddress.Maps, BuildingAddress.MapCount * 4);
            m.Put(BuildingAddress.Maps, 14, 0, 9, 0, 14, 0, 1, 0);
            m.Map(Map, BuildingAddress.Objects * BuildingAddress.ObjectSize);
            PutObject(m, 0, 0, 1, 1, 0);
            PutObject(m, 1, School, 1, 1, 9);
            PutObject(m, 2, 2, 1, 1, 0);
            PutObject(m, 3, 0, 0, 1, 2);
            PutObject(m, 4, 0, 1, 0, 0);
            m.PutUInt32(Munich + BuildingAddress.ClubFlags, 0x101);
            return m;
        }

        private static void PutType(FakeGameMemory m, int id, string name, int price, int weeks)
        {
            m.PutUInt32(BuildingAddress.Types + (uint)(id * 4), Type(id));
            m.Map(Type(id), 0x500);
            m.Put(Type(id) + BuildingAddress.TypeName, Encoding.ASCII.GetBytes(name));
            m.PutUInt32(Type(id) + BuildingAddress.TypePrice, (uint)price);
            m.PutUInt32(Type(id) + BuildingAddress.TypeAssetValue, (uint)price);
            m.Put(Type(id) + BuildingAddress.TypeWeeks, (byte)weeks);
        }

        private static void PutObject(FakeGameMemory m, int slot, int type, byte bought, byte used, byte weeks) =>
            m.Put(Map + (uint)(slot * BuildingAddress.ObjectSize), (byte)type, 0, 0, 0, 0, bought, used, weeks);

        private static byte WeeksLeft(FakeGameMemory m, int slot) => m.Get(Map + (uint)(slot * BuildingAddress.ObjectSize + BuildingAddress.ObjectWeeks));

        private static ProcessMemory Attached()
        {
            var memory = new ProcessMemory();
            memory.mProc.Process = Process.GetCurrentProcess();
            return memory;
        }

        private static T Field<T>(object owner, string name) => TestHelpers.Get<T>(owner, name);

        private static ListViewItem Item(ListView list, string name) => list.Items.Cast<ListViewItem>().Single(i => i.Text == name);

        [Fact]
        public void ReadBuildingTypes_ListsTheBuildings_OnceTheGameHasMadeThem()
        {
            FakeGameMemory m = WithBuildings();
            List<BuildingType> types = new A3Game(m).ReadBuildingTypes();
            Assert.Equal(new[] { 0, School }, types.Select(t => t.Id));
            Assert.Equal(new object[] { "Jugendinternat", 3000000, 20 }, new object[] { types[1].Name, types[1].Price, types[1].Weeks });

            m.PutUInt32(BuildingAddress.Ready, 0);
            Assert.Empty(new A3Game(m).ReadBuildingTypes());
            Assert.Empty(new A3Game(new FakeGameMemory()).ReadBuildingTypes());
        }

        [Fact]
        public void WriteBuildingTypes_SetsPriceValueAndTime_AndSkipsUnknownOnes()
        {
            FakeGameMemory m = WithBuildings();
            new A3Game(m).WriteBuildingTypes(new[]
            {
                new BuildingType { Id = School, Price = 0, Weeks = 1 },
                new BuildingType { Id = 1, Price = 5 },
                new BuildingType { Id = 90, Price = 5 },
            });
            Assert.Equal(0u, m.ReadUInt32(Type(School) + BuildingAddress.TypePrice));
            Assert.Equal(0u, m.ReadUInt32(Type(School) + BuildingAddress.TypeAssetValue));
            Assert.Equal(1, m.Get(Type(School) + BuildingAddress.TypeWeeks));
            Assert.Equal(3, m.Writes.Count);
        }

        [Fact]
        public void ReadGrounds_ListsTheBuildings_OfAClubWithAMap()
        {
            var game = new A3Game(WithBuildings());
            ClubGrounds grounds = game.ReadGrounds(new ClubKey(14, 1));
            Assert.True(grounds.HasMap);
            Assert.False(grounds.BoardingSchool);
            Assert.Equal(new[] { "Kiosk:0", "Jugendinternat:9" }, grounds.Buildings.Select(b => b.Name + ":" + b.WeeksLeft));

            ClubGrounds other = game.ReadGrounds(new ClubKey(14, 10));
            Assert.False(other.HasMap);
            Assert.Empty(other.Buildings);
            Assert.Null(game.ReadGrounds(new ClubKey(14, 50)));
        }

        [Fact]
        public void FinishBuilding_LeavesTheLastWeekToTheGame()
        {
            FakeGameMemory m = WithBuildings();
            var game = new A3Game(m);
            var key = new ClubKey(14, 1);
            List<Building> buildings = game.ReadGrounds(key).Buildings;
            Assert.False(game.FinishBuilding(key, buildings[0]));   // stands already
            Assert.True(game.FinishBuilding(key, buildings[1]));
            Assert.Equal(1, WeeksLeft(m, 1));
            Assert.False(game.FinishBuilding(new ClubKey(14, 10), buildings[1]));
            PutObject(m, 1, 0, 1, 1, 9);                            // something else stands there now
            Assert.False(game.FinishBuilding(key, buildings[1]));
            Assert.Equal(9, WeeksLeft(m, 1));
        }

        [Fact]
        public void SetBoardingSchool_ChangesOnlyItsFlag_OfAClubWithoutAMap()
        {
            FakeGameMemory m = WithBuildings();
            uint hamburg = A3Addresses.ClubArray + 10u * A3Addresses.ClubSize;
            m.PutUInt32(hamburg + BuildingAddress.ClubFlags, 0x101);
            var game = new A3Game(m);
            Assert.True(game.SetBoardingSchool(new ClubKey(14, 10), true));
            Assert.Equal(0x103u, m.ReadUInt32(hamburg + BuildingAddress.ClubFlags));
            Assert.True(game.SetBoardingSchool(new ClubKey(14, 10), false));
            Assert.Equal(0x101u, m.ReadUInt32(hamburg + BuildingAddress.ClubFlags));
            Assert.False(game.SetBoardingSchool(new ClubKey(14, 1), true));
            Assert.Equal(0x101u, m.ReadUInt32(Munich + BuildingAddress.ClubFlags));
        }

        [Fact]
        public void BuildingView_EditsAndScales_AndSetsThePricesAgainAfterARestart() => StaThread.Run(() =>
        {
            FakeGameMemory m = WithBuildings();
            using (var view = new BuildingView(Attached(), new A3Game(m)))
            {
                view.Reapply();   // nothing saved, nothing to set
                Assert.Empty(m.Writes);
                view.RefreshValues();
                ListView list = Field<ListView>(view, "list");
                Assert.Equal(new[] { "Jugendinternat", "3.000.000", "20" }, list.Items[0].SubItems.Cast<ListViewItem.ListViewSubItem>().Select(s => s.Text));
                Assert.Equal("Jugendinternat", Field<Label>(view, "building").Text);

                Field<NumericUpDown>(view, "percent").Value = 50;
                TestHelpers.Click(Field<Button>(view, "scale"));
                TestHelpers.Click(Field<Button>(view, "scale"));   // half of the game's price, not of the half
                Assert.Equal(1500000, Field<NumericUpDown>(view, "price").Value);
                Assert.Equal("25.000", Item(list, "Kiosk").SubItems[1].Text);
                Field<NumericUpDown>(view, "weeks").Value = 3;
                Assert.Equal("3", list.Items[0].SubItems[2].Text);
                TestHelpers.Click(Field<Button>(view, "save"));

                Assert.Equal("Gespeichert", Field<Label>(view, "status").Text);
                Assert.Equal(1500000u, m.ReadUInt32(Type(School) + BuildingAddress.TypePrice));
                Assert.Equal(3, m.Get(Type(School) + BuildingAddress.TypeWeeks));
                Assert.Equal(25000u, m.ReadUInt32(Type(0) + BuildingAddress.TypePrice));

                m.PutUInt32(Type(School) + BuildingAddress.TypePrice, 3000000);
                view.Reapply();
                Assert.Equal(1500000u, m.ReadUInt32(Type(School) + BuildingAddress.TypePrice));
            }
        });

        [Fact]
        public void BuildingView_WithoutAGame_IsEmpty_AndReportsFailures() => StaThread.Run(() =>
        {
            using (var view = new BuildingView(new ProcessMemory(), new A3Game(WithBuildings())))
            {
                view.RefreshValues();
                Assert.Empty(Field<ListView>(view, "list").Items);
                Assert.False(Field<Button>(view, "save").Enabled);
                Assert.False(Field<NumericUpDown>(view, "price").Enabled);
                TestHelpers.Click(Field<Button>(view, "save"));   // nothing to save
                Assert.Equal("Kein Spiel verbunden", Field<Label>(view, "status").Text);
            }
            using (var view = new BuildingView(Attached(), new A3Game(new ReadOnlyGameMemory(WithBuildings()))))
            {
                view.RefreshValues();
                Field<NumericUpDown>(view, "price").Value = 9;
                TestHelpers.Click(Field<Button>(view, "save"));
                Assert.Equal("Fehler beim Speichern", Field<Label>(view, "status").Text);
                TestHelpers.Set(view, "saved", new List<BuildingType> { new BuildingType { Id = 0 } });
                view.Reapply();   // logged, not thrown
            }
        });

        [Fact]
        public void GroundsView_FinishesOnlyWhatIsUnderConstruction() => StaThread.Run(() =>
        {
            FakeGameMemory m = WithBuildings();
            using (var view = new GroundsView(Attached(), new A3Game(m)) { Club = new ClubKey(14, 1) })
            {
                view.CreateControl();
                view.RefreshValues();
                ListView list = Field<ListView>(view, "list");
                Assert.Equal(new[] { "Jugendinternat:9 Wochen", "Kiosk:steht" }, list.Items.Cast<ListViewItem>().Select(i => i.Text + ":" + i.SubItems[1].Text));
                Assert.False(Field<CheckBox>(view, "boardingSchool").Enabled);
                var standing = new ItemCheckEventArgs(1, CheckState.Checked, CheckState.Unchecked);
                TestHelpers.Invoke(view, "OnItemCheck", list, standing);
                Assert.Equal(CheckState.Unchecked, standing.NewValue);

                list.Items[0].Checked = true;
                TestHelpers.Click(Field<Button>(view, "save"));
                Assert.Equal("Gespeichert", Field<Label>(view, "status").Text);
                Assert.Equal("1 Woche", list.Items[0].SubItems[1].Text);
                Assert.Equal(1, WeeksLeft(m, 1));

                list.Items[0].Checked = true;
                PutObject(m, 1, School, 1, 1, 0);   // the game finished it meanwhile
                TestHelpers.Click(Field<Button>(view, "save"));
                Assert.StartsWith("Das Gelände hat sich", Field<Label>(view, "status").Text);
            }
        });

        [Fact]
        public void GroundsView_SwitchesTheBoardingSchool_OfAClubWithoutAMap() => StaThread.Run(() =>
        {
            FakeGameMemory m = WithBuildings();
            uint hamburg = A3Addresses.ClubArray + 10u * A3Addresses.ClubSize;
            using (var view = new GroundsView(Attached(), new A3Game(m)) { Club = new ClubKey(14, 10) })
            {
                view.RefreshValues();
                CheckBox school = Field<CheckBox>(view, "boardingSchool");
                Assert.True(school.Enabled);
                school.Checked = true;
                TestHelpers.Click(Field<Button>(view, "save"));
                Assert.Equal((uint)BuildingAddress.BoardingSchoolFlag, m.ReadUInt32(hamburg + BuildingAddress.ClubFlags));
                Assert.True(school.Checked);
            }
            using (var view = new GroundsView(Attached(), new A3Game(new ReadOnlyGameMemory(m))) { Club = new ClubKey(14, 10) })
            {
                view.RefreshValues();
                Field<CheckBox>(view, "boardingSchool").Checked = false;
                TestHelpers.Click(Field<Button>(view, "save"));
                Assert.Equal("Fehler beim Speichern", Field<Label>(view, "status").Text);
            }
            using (var view = new GroundsView(new ProcessMemory(), new A3Game(m)) { Club = new ClubKey(14, 10) })
            {
                view.RefreshValues();
                Assert.False(Field<Button>(view, "save").Enabled);
                TestHelpers.Click(Field<Button>(view, "save"));   // nothing to save
                Assert.Equal("Kein Verein gefunden", Field<Label>(view, "status").Text);
            }
        });
    }
}
