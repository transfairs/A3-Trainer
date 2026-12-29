using A3_Trainer.Controller;
using A3_Trainer.Model;
using AnstossTrainer.Shared;
using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace A3_Trainer.View
{
    /// <summary>A club's grounds: the buildings, those under construction, and the boarding school.</summary>
    internal sealed class GroundsView : TrainerView
    {
        private const string MapText = "Angehakte Baustellen werden zum nächsten Wochenwechsel fertig, das Spiel meldet sie wie gewohnt. " +
                                       "Das Vereinsgelände darf dabei im Spiel nicht geöffnet sein.\n\nEin Jugendinternat hat der Verein, " +
                                       "sobald eines auf seinem Gelände fertig ist.";
        private const string NoMapText = "Für diesen Verein führt das Spiel kein Gelände mit einzelnen Gebäuden. Das Jugendinternat lässt sich hier " +
                                         "direkt ein- und ausschalten.";

        private readonly A3Game game;

        private readonly ListView list = new ListView { View = System.Windows.Forms.View.Details, FullRowSelect = true, CheckBoxes = true };
        private readonly CheckBox boardingSchool = new CheckBox { Text = "Jugendinternat" };
        private readonly Label note = new Label();
        private readonly Button save = new Button { Text = "Speichern" };
        private readonly Button reload = new Button { Text = "Neu laden" };
        private readonly Label status = new Label();

        private ClubGrounds shown;
        private bool filling;

        /// <summary>Creates the page, reading through <paramref name="game"/>.</summary>
        internal GroundsView(ProcessMemory memory, A3Game game) : base(memory)
        {
            this.game = game;
            this.Size = new Size(630, 423);
            this.Font = new Font("Microsoft Sans Serif", 8.25f);
            this.BuildLayout();
            A3Theme.Apply(this);
        }

        protected override string GameDisplayName => "Anstoss-3";

        /// <summary>The club the page shows.</summary>
        internal ClubKey Club { get; set; }

        private void BuildLayout()
        {
            this.list.Columns.Add("Gebäude", 176);
            this.list.Columns.Add("Fertig in", 90);
            this.list.SetBounds(8, 12, 296, 312);
            this.list.ItemCheck += this.OnItemCheck;
            var box = new GroupBox { Text = "Vereinsgelände", Bounds = new Rectangle(310, 6, 296, 318) };
            this.boardingSchool.SetBounds(12, 24, 272, 20);
            this.note.SetBounds(12, 56, 272, 150);
            box.Controls.AddRange(new Control[] { this.boardingSchool, this.note });
            this.Controls.AddRange(new Control[] { this.list, box });

            this.save.SetBounds(8, 332, 110, 25);
            this.save.Click += (s, e) => this.Save();
            this.reload.SetBounds(124, 332, 110, 25);
            this.reload.Click += (s, e) => this.RefreshValues();
            this.status.SetBounds(240, 336, 366, 20);
            this.Controls.AddRange(new Control[] { this.save, this.reload, this.status });
        }

        /// <summary>Reads the grounds from the game (or clears the view if there is no club).</summary>
        internal void RefreshValues()
        {
            this.shown = this.IsGameRunning(silent: true) ? this.game.ReadGrounds(this.Club) : null;
            this.save.Enabled = this.shown != null;
            this.boardingSchool.Enabled = this.shown != null && !this.shown.HasMap;
            this.boardingSchool.Checked = this.shown != null && this.shown.BoardingSchool;
            this.note.Text = this.shown == null ? "" : this.shown.HasMap ? MapText : NoMapText;
            this.status.Text = this.shown == null ? "Kein Verein gefunden" : "";
            this.filling = true;
            this.list.BeginUpdate();
            this.list.Items.Clear();
            if (this.shown != null)
                foreach (Building building in this.shown.Buildings.OrderBy(b => b.WeeksLeft == 0).ThenBy(b => b.Name, StringComparer.CurrentCulture))
                    this.list.Items.Add(new ListViewItem(new[] { building.Name, Remaining(building.WeeksLeft) }) { Tag = building });
            this.list.EndUpdate();
            this.filling = false;
        }

        private static string Remaining(int weeks) => weeks == 0 ? "steht" : weeks == 1 ? "1 Woche" : weeks + " Wochen";

        // Only a building still under construction can be finished.
        private void OnItemCheck(object sender, ItemCheckEventArgs e)
        {
            if (!this.filling && ((Building)this.list.Items[e.Index].Tag).WeeksLeft == 0)
                e.NewValue = CheckState.Unchecked;
        }

        private void Save()
        {
            if (this.shown == null || !this.IsGameRunning())
                return;
            try
            {
                bool saved = true;
                foreach (ListViewItem item in this.list.Items)
                    if (item.Checked)
                        saved &= this.game.FinishBuilding(this.shown.Key, (Building)item.Tag);
                if (!this.shown.HasMap && this.boardingSchool.Checked != this.shown.BoardingSchool)
                    saved &= this.game.SetBoardingSchool(this.shown.Key, this.boardingSchool.Checked);
                Logger.Debug("Vereinsgelände gespeichert");
                this.RefreshValues();
                this.status.Text = saved ? "Gespeichert" : "Das Gelände hat sich im Spiel geändert, bitte noch einmal wählen";
            }
            catch (Exception ex)
            {
                Logger.Error("Vereinsgelände konnte nicht gespeichert werden", ex);
                this.status.Text = "Fehler beim Speichern";
            }
        }
    }
}
