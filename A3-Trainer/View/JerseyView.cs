using A3_Trainer.Controller;
using A3_Trainer.Model;
using AnstossTrainer.Shared;
using System;
using System.Drawing;
using System.Windows.Forms;

namespace A3_Trainer.View
{
    /// <summary>A club's two jersey sets, like the "Trikotsätze" page of the game's club editor, with a preview of each.</summary>
    internal sealed class JerseyView : TrainerView
    {
        private readonly A3Game game;

        private readonly ComboBox[] pattern = new ComboBox[2];
        private readonly ComboBox[] shirt = new ComboBox[2];
        private readonly ComboBox[] stripes = new ComboBox[2];
        private readonly ComboBox[] shorts = new ComboBox[2];
        private readonly ComboBox[] socks = new ComboBox[2];
        private readonly CheckBox[] ringed = new CheckBox[2];
        private readonly JerseyPreview[] preview = new JerseyPreview[2];
        private readonly Button save = new Button { Text = "Speichern" };
        private readonly Button reload = new Button { Text = "Neu laden" };
        private readonly Label status = new Label();

        private ClubJerseys shown;
        private bool showing;

        /// <summary>Creates the jersey page, reading through <paramref name="game"/>.</summary>
        internal JerseyView(ProcessMemory memory, A3Game game) : base(memory)
        {
            this.game = game;
            this.Size = new Size(614, 389);
            this.Font = new Font("Microsoft Sans Serif", 8.25f);
            this.BuildLayout();
            A3Theme.Apply(this);
        }

        protected override string GameDisplayName => "Anstoss-3";

        /// <summary>The club the page shows.</summary>
        internal ClubKey Club { get; set; }

        private void BuildLayout()
        {
            for (int set = 0; set < 2; set++)
            {
                var group = new GroupBox { Text = set == 0 ? "1. Trikotsatz" : "2. Trikotsatz", Bounds = new Rectangle(8 + set * 303, 6, 295, 318) };
                int y = 22;
                void Row(string caption, Control input)
                {
                    group.Controls.Add(new Label { Text = caption, Bounds = new Rectangle(10, y + 3, 76, 18) });
                    input.SetBounds(88, y, 108, 21);
                    group.Controls.Add(input);
                    input.TabIndex = group.Controls.Count;
                    y += 27;
                }
                this.pattern[set] = DropDown();
                this.pattern[set].Items.AddRange(Tables.ShirtPatterns);
                this.shirt[set] = ColorDropDown();
                this.stripes[set] = ColorDropDown();
                this.shorts[set] = ColorDropDown();
                this.socks[set] = ColorDropDown();
                this.ringed[set] = new CheckBox { Text = "Ringelsocken" };
                Row("Muster", this.pattern[set]);
                Row("Trikotfarbe 1", this.shirt[set]);
                Row("Trikotfarbe 2", this.stripes[set]);
                Row("Hose", this.shorts[set]);
                Row("Stutzen", this.socks[set]);
                Row("", this.ringed[set]);
                foreach (ComboBox list in new[] { this.pattern[set], this.shirt[set], this.stripes[set], this.shorts[set], this.socks[set] })
                    list.SelectedIndexChanged += (s, e) => this.ShowPreview();
                this.ringed[set].CheckedChanged += (s, e) => this.ShowPreview();

                this.preview[set] = new JerseyPreview { Set = set, Bounds = new Rectangle(200, 16, 90, 296) };
                group.Controls.Add(this.preview[set]);
                this.Controls.Add(group);
            }

            this.save.SetBounds(8, 332, 110, 25);
            this.save.Click += (s, e) => this.Save();
            this.reload.SetBounds(124, 332, 110, 25);
            this.reload.Click += (s, e) => this.RefreshValues();
            this.status.SetBounds(240, 336, 366, 20);
            this.Controls.AddRange(new Control[] { this.save, this.reload, this.status });
        }

        /// <summary>Reads the club's jerseys from the game (or clears the view if there are none).</summary>
        internal void RefreshValues()
        {
            this.shown = this.IsGameRunning(silent: true) ? this.game.ReadJerseys(this.Club) : null;
            this.save.Enabled = this.shown != null;
            this.showing = true;
            try
            {
                if (this.shown == null)
                {
                    this.ClearAllFields(this);
                    this.status.Text = "Kein Verein gefunden";
                }
                else
                {
                    for (int set = 0; set < 2; set++)
                    {
                        Select(this.pattern[set], this.shown.Pattern(set));
                        Select(this.shirt[set], this.shown.ShirtColor(set));
                        Select(this.stripes[set], this.shown.StripeColor(set));
                        Select(this.shorts[set], this.shown.ShortsColor(set));
                        Select(this.socks[set], this.shown.SocksColor(set));
                        this.ringed[set].Checked = this.shown.RingedSocks(set);
                    }
                    this.status.Text = "";
                }
            }
            finally
            {
                this.showing = false;
            }
            this.ShowPreview();
        }

        // The inputs as jerseys; a value the lists don't have stays as it was.
        private ClubJerseys Picked()
        {
            ClubJerseys jerseys = this.shown.Clone();
            for (int set = 0; set < 2; set++)
                jerseys.SetSet(set,
                    Picked(this.pattern[set], this.shown.Pattern(set)),
                    Picked(this.shirt[set], this.shown.ShirtColor(set)),
                    Picked(this.stripes[set], this.shown.StripeColor(set)),
                    Picked(this.shorts[set], this.shown.ShortsColor(set)),
                    Picked(this.socks[set], this.shown.SocksColor(set)),
                    this.ringed[set].Checked);
            return jerseys;
        }

        private void ShowPreview()
        {
            if (this.showing)
                return;
            ClubJerseys jerseys = this.shown == null ? null : this.Picked();
            foreach (JerseyPreview figure in this.preview)
                figure.Jerseys = jerseys;
        }

        private void Save()
        {
            if (this.shown == null || !this.IsGameRunning())
                return;

            try
            {
                this.game.SaveJerseys(this.shown, this.Picked());
                Logger.Debug("Trikots gespeichert");
                this.RefreshValues();
                this.status.Text = "Gespeichert";
            }
            catch (Exception ex)
            {
                Logger.Error("Trikots konnten nicht gespeichert werden", ex);
                this.status.Text = "Fehler beim Speichern";
            }
        }

        private static ComboBox DropDown() => new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };

        // A colour list with a swatch in front of each name.
        private static ComboBox ColorDropDown()
        {
            var list = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, DrawMode = DrawMode.OwnerDrawFixed };
            list.Items.AddRange(Tables.JerseyColors);
            list.DrawItem += DrawColorItem;
            return list;
        }

        /// <summary>Draws a colour list entry: swatch and name.</summary>
        internal static void DrawColorItem(object sender, DrawItemEventArgs e)
        {
            e.DrawBackground();
            if (e.Index >= 0)
            {
                var list = (ComboBox)sender;
                var swatch = new Rectangle(e.Bounds.Left + 2, e.Bounds.Top + 2, 18, e.Bounds.Height - 5);
                using (var fill = new SolidBrush(JerseyPreview.ToColor(e.Index)))
                    e.Graphics.FillRectangle(fill, swatch);
                e.Graphics.DrawRectangle(Pens.Black, swatch);
                TextRenderer.DrawText(e.Graphics, (string)list.Items[e.Index], e.Font,
                    new Rectangle(swatch.Right + 4, e.Bounds.Top, e.Bounds.Width - swatch.Width - 6, e.Bounds.Height), e.ForeColor,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
            }
            e.DrawFocusRectangle();
        }

        private static void Select(ComboBox list, int value) => list.SelectedIndex = value >= 0 && value < list.Items.Count ? value : -1;

        private static int Picked(ComboBox list, int old) => list.SelectedIndex >= 0 ? list.SelectedIndex : old;
    }
}
