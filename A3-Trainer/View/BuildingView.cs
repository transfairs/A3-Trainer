using A3_Trainer.Controller;
using A3_Trainer.Model;
using AnstossTrainer.Shared;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace A3_Trainer.View
{
    /// <summary>What the buildings for the club grounds cost and how long they take.</summary>
    internal sealed class BuildingView : TrainerView
    {
        private const int HighestPrice = 2000000000;

        private readonly A3Game game;

        private readonly ListView list = new ListView { View = System.Windows.Forms.View.Details, FullRowSelect = true, HideSelection = false, MultiSelect = false };
        private readonly Label building = new Label();
        private readonly NumericUpDown price = new NumericUpDown { Minimum = 0, Maximum = HighestPrice, Increment = 10000, ThousandsSeparator = true };
        private readonly NumericUpDown weeks = new NumericUpDown { Minimum = 0, Maximum = 255 };
        private readonly NumericUpDown percent = new NumericUpDown { Minimum = 0, Maximum = 1000, Value = 50, Increment = 10 };
        private readonly Button scale = new Button { Text = "Alle Preise ändern" };
        private readonly Button save = new Button { Text = "Speichern" };
        private readonly Button reload = new Button { Text = "Neu laden" };
        private readonly Label status = new Label();

        private List<BuildingType> shown = new List<BuildingType>();
        private List<BuildingType> edited = new List<BuildingType>();
        // The buildings saved with a change, set again when the game has been restarted.
        private readonly List<BuildingType> saved = new List<BuildingType>();
        private BuildingType selected;
        private bool filling;

        /// <summary>Creates the page, reading through <paramref name="game"/>.</summary>
        internal BuildingView(ProcessMemory memory, A3Game game) : base(memory)
        {
            this.game = game;
            this.Size = new Size(614, 389);
            this.Font = new Font("Microsoft Sans Serif", 8.25f);
            this.BuildLayout();
            A3Theme.Apply(this);
        }

        protected override string GameDisplayName => "Anstoss-3";

        private void BuildLayout()
        {
            this.list.Columns.Add("Gebäude", 146);
            this.list.Columns.Add("DM", 76, HorizontalAlignment.Right);
            this.list.Columns.Add("Wochen", 54, HorizontalAlignment.Right);
            this.list.SetBounds(8, 8, 296, 340);
            this.list.SelectedIndexChanged += (s, e) => this.ShowSelected();
            this.Controls.Add(this.list);

            var box = new GroupBox { Text = "Gebäude", Bounds = new Rectangle(310, 6, 296, 342) };
            this.building.SetBounds(12, 22, 272, 18);
            box.Controls.Add(this.building);
            box.Controls.Add(new Label { Text = "Preis (DM)", Bounds = new Rectangle(12, 53, 150, 18) });
            this.price.SetBounds(170, 50, 110, 21);
            this.price.ValueChanged += (s, e) => this.Edit();
            box.Controls.Add(new Label { Text = "Bauzeit (Wochen)", Bounds = new Rectangle(12, 82, 150, 18) });
            this.weeks.SetBounds(170, 79, 110, 21);
            this.weeks.ValueChanged += (s, e) => this.Edit();
            box.Controls.Add(new Label { Text = "Alle Preise auf (%)", Bounds = new Rectangle(12, 122, 150, 18) });
            this.percent.SetBounds(170, 119, 110, 21);
            this.scale.SetBounds(170, 146, 110, 25);
            this.scale.Click += (s, e) => this.ScalePrices();
            box.Controls.AddRange(new Control[] { this.price, this.weeks, this.percent, this.scale });
            box.Controls.Add(new Label
            {
                Text = "Preis und Bauzeit gelten für neue Bauaufträge aller Vereine. Der Abriss kostet ein Zwanzigstel des " +
                       "Preises, und mit dem Preis ändert sich auch der Wert, mit dem fertige Gebäude zum Vereinsvermögen " +
                       "zählen.\n\nDie Werte gelten, solange das Spiel läuft. Nach einem Neustart des Spiels setzt der " +
                       "Trainer sie wieder, sobald er verbunden ist.",
                Bounds = new Rectangle(12, 182, 272, 150),
            });
            this.Controls.Add(box);

            this.save.SetBounds(8, 356, 110, 25);
            this.save.Click += (s, e) => this.Save();
            this.reload.SetBounds(124, 356, 110, 25);
            this.reload.Click += (s, e) => this.RefreshValues();
            this.status.SetBounds(240, 360, 366, 20);
            this.Controls.AddRange(new Control[] { this.save, this.reload, this.status });
        }

        /// <summary>Reads the buildings from the game (or clears the page if none is attached).</summary>
        internal void RefreshValues()
        {
            this.shown = this.IsGameRunning(silent: true) ? this.game.ReadBuildingTypes() : new List<BuildingType>();
            this.save.Enabled = this.scale.Enabled = this.shown.Count > 0;
            this.status.Text = this.shown.Count > 0 ? "" : "Kein Spiel verbunden";
            this.Show(this.selected?.Id);
        }

        /// <summary>After the game has been restarted: sets the saved prices and times again.</summary>
        internal void Reapply()
        {
            if (this.saved.Count == 0)
                return;
            try
            {
                this.game.WriteBuildingTypes(this.saved);
            }
            catch (Exception ex)
            {
                Logger.Error("Baupreise konnten nicht wieder gesetzt werden", ex);
            }
        }

        private void Show(int? keep)
        {
            this.edited = this.shown.ConvertAll(type => type.Clone());
            this.list.BeginUpdate();
            this.list.Items.Clear();
            foreach (BuildingType type in this.edited.OrderBy(t => t.Name, StringComparer.CurrentCulture))
                this.list.Items.Add(new ListViewItem(new[] { type.Name, Format(type.Price), type.Weeks.ToString() }) { Tag = type });
            this.list.EndUpdate();
            ListViewItem item = this.list.Items.Cast<ListViewItem>().FirstOrDefault(i => ((BuildingType)i.Tag).Id == keep)
                ?? this.list.Items.Cast<ListViewItem>().FirstOrDefault();
            if (item != null)
                item.Selected = true;
            this.ShowSelected();
        }

        private void ShowSelected()
        {
            this.selected = (BuildingType)this.SelectedItem()?.Tag;
            this.filling = true;
            this.price.Enabled = this.weeks.Enabled = this.selected != null;
            this.building.Text = this.selected?.Name ?? "";
            this.price.Value = Math.Min(Math.Max(this.selected?.Price ?? 0, 0), HighestPrice);
            this.weeks.Value = this.selected?.Weeks ?? 0;
            this.filling = false;
        }

        private void Edit()
        {
            if (this.filling || this.selected == null)
                return;
            this.selected.Price = (int)this.price.Value;
            this.selected.Weeks = (int)this.weeks.Value;
            Describe(this.SelectedItem());
        }

        // Sets every price to the given share of the price read from the game.
        private void ScalePrices()
        {
            foreach (ListViewItem item in this.list.Items)
            {
                var type = (BuildingType)item.Tag;
                long now = this.shown.First(t => t.Id == type.Id).Price;
                type.Price = (int)Math.Min(now * (int)this.percent.Value / 100, HighestPrice);
                Describe(item);
            }
            this.ShowSelected();
        }

        private static void Describe(ListViewItem item)
        {
            var type = (BuildingType)item.Tag;
            item.SubItems[1].Text = Format(type.Price);
            item.SubItems[2].Text = type.Weeks.ToString();
        }

        private ListViewItem SelectedItem() => this.list.Items.Cast<ListViewItem>().FirstOrDefault(item => item.Selected);

        private void Save()
        {
            if (this.shown.Count == 0 || !this.IsGameRunning())
                return;
            try
            {
                List<BuildingType> changed = this.edited.Where(type =>
                {
                    BuildingType was = this.shown.First(t => t.Id == type.Id);
                    return was.Price != type.Price || was.Weeks != type.Weeks;
                }).ToList();
                this.game.WriteBuildingTypes(changed);
                Logger.Debug("Baupreise gespeichert");
                foreach (BuildingType type in changed)
                {
                    this.saved.RemoveAll(t => t.Id == type.Id);
                    this.saved.Add(type.Clone());
                }
                this.RefreshValues();
                this.status.Text = "Gespeichert";
            }
            catch (Exception ex)
            {
                Logger.Error("Baupreise konnten nicht gespeichert werden", ex);
                this.status.Text = "Fehler beim Speichern";
            }
        }

        private static string Format(int price) => price.ToString("N0", CultureInfo.GetCultureInfo("de-DE"));
    }
}
