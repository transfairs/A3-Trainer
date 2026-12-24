using A3_Trainer.Controller;
using A3_Trainer.Model;
using A3_Trainer.View;
using AnstossTrainer.Shared;
using AnstossTrainer.Shared.Tests;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows.Forms;
using Xunit;

namespace A3_Trainer.Tests
{
    /// <summary>Reading and editing the five-year ranking of the European cups.</summary>
    public class RankingTests
    {
        private static uint Entry(int rank) => A3Addresses.CountryRanking + (uint)(rank * A3Addresses.CountryRankingSize);

        // Italy (28) 61 points, Germany (14) 52, England (63) 51 (two more than their five seasons), the other slots empty.
        internal static FakeGameMemory WithRanking()
        {
            FakeGameMemory m = ClubSelectionTests.Clubs();
            m.Map(A3Addresses.CountryRanking, A3Addresses.CountryRankingSlots * A3Addresses.CountryRankingSize);
            void Put(int rank, int country, float dropped, float[] seasons, float current)
            {
                uint entry = Entry(rank);
                m.PutUInt16(entry, (ushort)country);
                m.Put(entry + 2, 0x5A, 0x5A);   // game state that stays
                m.Put(entry + 8, BitConverter.GetBytes(dropped));
                for (int i = 0; i < seasons.Length; i++)
                    m.Put(entry + 0x0C + (uint)(i * 4), BitConverter.GetBytes(seasons[i]));
                m.Put(entry + 4, BitConverter.GetBytes(seasons.Sum() + 2));   // the first season still counts the one before
                m.Put(entry + 0x20, BitConverter.GetBytes(current));
            }
            Put(0, 28, 14, new float[] { 13, 9, 10, 13, 14 }, 0.857f);
            Put(1, 14, 11, new float[] { 10, 9, 9, 11, 11 }, 1.571f);
            Put(2, 63, 9, new float[] { 8, 11, 12, 9, 9 }, 2f);
            return m;
        }

        private static ProcessMemory Attached()
        {
            var memory = new ProcessMemory();
            memory.mProc.Process = Process.GetCurrentProcess();
            return memory;
        }

        private static T Field<T>(object owner, string name) => TestHelpers.Get<T>(owner, name);

        private static float Total(FakeGameMemory m, int rank) => BitConverter.ToSingle(m.Read(Entry(rank) + 4, 4), 0);

        [Fact]
        public void ReadCountryRanking_ListsTheEntriesInRankOrder()
        {
            List<CountryRanking> ranking = new A3Game(WithRanking()).ReadCountryRanking();

            Assert.Equal(A3Addresses.CountryRankingSlots, ranking.Count);
            Assert.Equal(new[] { 28, 14, 63, 0 }, ranking.Take(4).Select(e => e.Country));
            Assert.Equal(61f, ranking[0].Total);
            Assert.Equal(new[] { 13f, 9f, 10f, 13f, 14f }, Enumerable.Range(0, 5).Select(ranking[0].Season));
            Assert.Equal(0.857f, ranking[0].Current);

            Assert.Empty(new A3Game(new FakeGameMemory()).ReadCountryRanking());
        }

        [Fact]
        public void SaveCountryRanking_SumsTheEditedCountry_AndSortsLikeTheGame()
        {
            FakeGameMemory m = WithRanking();
            var game = new A3Game(m);
            List<CountryRanking> original = game.ReadCountryRanking();
            List<CountryRanking> edited = original.ConvertAll(e => e.Clone());
            edited[2].SetSeason(4, 25);   // England: 51 + 16 more = 67
            edited[2].Current = 3;
            // Meanwhile the game adds points for Germany; the trainer keeps them.
            m.Put(Entry(1) + 0x20, BitConverter.GetBytes(2.5f));

            List<CountryRanking> table = game.SaveCountryRanking(original, edited);

            Assert.Equal(new[] { 63, 28, 14 }, table.Take(3).Select(e => e.Country));
            Assert.Equal(63, m.GetUInt16(Entry(0)));
            Assert.Equal(67f, Total(m, 0));
            Assert.Equal(3f, BitConverter.ToSingle(m.Read(Entry(0) + 0x20, 4), 0));
            Assert.Equal(new byte[] { 0x5A, 0x5A }, m.Read(Entry(0) + 2, 2));
            Assert.Equal(9f, BitConverter.ToSingle(m.Read(Entry(0) + 8, 4), 0));
            Assert.Equal(61f, Total(m, 1));                        // Italy's total stays as the game had it
            Assert.Equal(2.5f, BitConverter.ToSingle(m.Read(Entry(2) + 0x20, 4), 0));
            Assert.Equal(0, m.GetUInt16(Entry(3)));
        }

        [Fact]
        public void SaveCountryRanking_OnEqualTotals_KeepsTheOrder()
        {
            FakeGameMemory m = WithRanking();
            var game = new A3Game(m);
            List<CountryRanking> original = game.ReadCountryRanking();
            List<CountryRanking> edited = original.ConvertAll(e => e.Clone());
            edited[2].SetSeason(4, 18);   // England 51 + 9 = 60
            edited[1].SetSeason(0, 18);   // Germany 52 + 8 = 60

            List<CountryRanking> table = game.SaveCountryRanking(original, edited);

            Assert.Equal(new[] { 28, 14, 63 }, table.Take(3).Select(e => e.Country));
        }

        [Fact]
        public void RankingView_ShowsTheSeasons_EditsAndSaves() => StaThread.Run(() =>
        {
            FakeGameMemory m = WithRanking();
            using (var view = new RankingView(Attached(), new A3Game(m)))
            {
                view.RefreshValues();
                ListView list = Field<ListView>(view, "list");
                Assert.Equal(3, list.Items.Count);
                Assert.Equal(new[] { "1.", "Land 28", "61" }, list.Items[0].SubItems.Cast<ListViewItem.ListViewSubItem>().Select(s => s.Text));
                Assert.Equal("Land 28", Field<Label>(view, "country").Text);
                Label[] names = Field<Label[]>(view, "seasonLabels");
                Assert.Equal("Saison 1994/95", names[0].Text);
                Assert.Equal("Saison 1998/99", names[4].Text);
                NumericUpDown[] seasons = Field<NumericUpDown[]>(view, "seasons");
                Assert.Equal(14, seasons[4].Value);
                Assert.Equal(0.857m, Field<NumericUpDown>(view, "current").Value);

                list.Items[0].Selected = false;
                list.Items[2].Selected = true;
                TestHelpers.Invoke(view, "ShowSelected");
                Assert.Equal("Land 63", Field<Label>(view, "country").Text);
                seasons[4].Value = 25;
                Assert.Equal("67", list.Items[2].SubItems[2].Text);
                Assert.Equal("Wertung: 67", Field<Label>(view, "total").Text);
                Field<NumericUpDown>(view, "current").Value = 1.5m;

                TestHelpers.Click(Field<Button>(view, "save"));

                Assert.Equal("Gespeichert", Field<Label>(view, "status").Text);
                Assert.Equal(63, m.GetUInt16(Entry(0)));
                Assert.Equal("Land 63", list.Items[0].SubItems[1].Text);
                Assert.True(list.Items[0].Selected);
                Assert.Equal(1.5f, BitConverter.ToSingle(m.Read(Entry(0) + 0x20, 4), 0));
            }
        });

        [Fact]
        public void RankingView_WithoutAGame_IsEmpty_AndReportsAFailedSave() => StaThread.Run(() =>
        {
            using (var view = new RankingView(new ProcessMemory(), new A3Game(WithRanking())))
            {
                view.RefreshValues();
                Assert.Empty(Field<ListView>(view, "list").Items);
                Assert.False(Field<Button>(view, "save").Enabled);
                Assert.Equal("Kein Spiel verbunden", Field<Label>(view, "status").Text);
                Assert.Equal("Saison 1", Field<Label[]>(view, "seasonLabels")[0].Text);
                Assert.False(Field<NumericUpDown>(view, "current").Enabled);
            }
            using (var view = new RankingView(Attached(), new A3Game(new ReadOnlyGameMemory(WithRanking()))))
            {
                view.RefreshValues();
                Field<NumericUpDown[]>(view, "seasons")[0].Value = 20;
                TestHelpers.Click(Field<Button>(view, "save"));
                Assert.Equal("Fehler beim Speichern", Field<Label>(view, "status").Text);
            }
        });
    }
}
