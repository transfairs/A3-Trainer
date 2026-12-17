using A3_Trainer.Model;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace A3_Trainer.View
{
    /// <summary>A player in one jersey set: shirt with its pattern, shorts and socks, scaled to the control.</summary>
    internal sealed class JerseyPreview : Control
    {
        /// <summary>Screen colours of <see cref="Tables.JerseyColors"/>.</summary>
        internal static readonly Color[] Colors =
        {
            Color.FromArgb(240, 242, 244),  // weiß
            Color.FromArgb(200, 16, 30),    // rot
            Color.FromArgb(246, 222, 20),   // gelb
            Color.FromArgb(16, 40, 170),    // blau
            Color.FromArgb(110, 210, 40),   // hellgrün
            Color.FromArgb(0, 120, 40),     // grün
            Color.FromArgb(0, 160, 150),    // türkis
            Color.FromArgb(120, 190, 240),  // hellblau
            Color.FromArgb(120, 70, 30),    // braun
            Color.FromArgb(130, 50, 170),   // lila
            Color.FromArgb(250, 130, 20),   // orange
            Color.FromArgb(30, 30, 30),     // schwarz
            Color.FromArgb(130, 20, 50),    // weinrot
        };

        private const float FigureWidth = 140, FigureHeight = 300;
        private static readonly Color Skin = Color.FromArgb(232, 184, 150);
        private static readonly Color Hair = Color.FromArgb(70, 45, 25);

        private ClubJerseys jerseys;

        /// <summary>Creates an empty preview.</summary>
        internal JerseyPreview()
        {
            this.SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        /// <summary>The set (0 or 1) to show.</summary>
        internal int Set { get; set; }

        /// <summary>The jerseys to show; null draws no figure.</summary>
        internal ClubJerseys Jerseys
        {
            get => this.jerseys;
            set
            {
                this.jerseys = value;
                this.Invalidate();
            }
        }

        /// <summary>Screen colour of a stored colour; values outside the list show grey.</summary>
        internal static Color ToColor(int color) => color >= 0 && color < Colors.Length ? Colors[color] : Color.Gray;

        /// <inheritdoc/>
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (this.jerseys == null)
                return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float scale = Math.Min(this.Width / FigureWidth, this.Height / FigureHeight);
            g.TranslateTransform((this.Width - FigureWidth * scale) / 2, (this.Height - FigureHeight * scale) / 2);
            g.ScaleTransform(scale, scale);
            this.PaintFigure(g);
        }

        // The figure's parts in figure units (140 x 300).
        private static GraphicsPath Torso() => Polygon(38, 52, 102, 52, 106, 138, 34, 138);
        private static GraphicsPath LeftSleeve() => Polygon(38, 52, 22, 62, 10, 100, 28, 106, 36, 80);
        private static GraphicsPath RightSleeve() => Polygon(102, 52, 118, 62, 130, 100, 112, 106, 104, 80);
        private static GraphicsPath Shorts() => Polygon(34, 136, 106, 136, 112, 190, 74, 194, 70, 168, 66, 194, 28, 190);
        private static readonly RectangleF[] SockAreas = { new RectangleF(38, 238, 22, 42), new RectangleF(80, 238, 22, 42) };

        private static GraphicsPath Shirt()
        {
            var path = new GraphicsPath(FillMode.Winding);
            using (GraphicsPath torso = Torso())
            using (GraphicsPath left = LeftSleeve())
            using (GraphicsPath right = RightSleeve())
            {
                path.AddPath(torso, false);
                path.AddPath(left, false);
                path.AddPath(right, false);
            }
            return path;
        }

        private static GraphicsPath Polygon(params float[] xy)
        {
            var points = new PointF[xy.Length / 2];
            for (int i = 0; i < points.Length; i++)
                points[i] = new PointF(xy[2 * i], xy[2 * i + 1]);
            var path = new GraphicsPath();
            path.AddPolygon(points);
            return path;
        }

        private void PaintFigure(Graphics g)
        {
            int set = this.Set;
            using (var outline = new Pen(Color.FromArgb(120, 0, 0, 0), 1.2f) { LineJoin = LineJoin.Round })
            using (Brush skin = new SolidBrush(Skin))
            using (Brush shirt = new SolidBrush(ToColor(this.jerseys.ShirtColor(set))))
            using (Brush stripes = new SolidBrush(ToColor(this.jerseys.StripeColor(set))))
            using (Brush shorts = new SolidBrush(ToColor(this.jerseys.ShortsColor(set))))
            using (Brush socks = new SolidBrush(ToColor(this.jerseys.SocksColor(set))))
            {
                // Arms, legs, head.
                g.FillPolygon(skin, new[] { new PointF(10, 100), new PointF(28, 106), new PointF(24, 150), new PointF(14, 150) });
                g.FillPolygon(skin, new[] { new PointF(130, 100), new PointF(112, 106), new PointF(116, 150), new PointF(126, 150) });
                g.FillEllipse(skin, 11, 146, 16, 16);
                g.FillEllipse(skin, 113, 146, 16, 16);
                g.FillPolygon(skin, new[] { new PointF(36, 188), new PointF(64, 190), new PointF(60, 240), new PointF(38, 240) });
                g.FillPolygon(skin, new[] { new PointF(76, 190), new PointF(104, 188), new PointF(102, 240), new PointF(80, 240) });
                g.FillRectangle(skin, 62, 40, 16, 16);
                g.FillEllipse(skin, 52, 6, 36, 42);
                using (Brush hair = new SolidBrush(Hair))
                    g.FillPie(hair, 50, 3, 40, 30, 180, 180);

                // The shirt, its pattern in the second colour clipped to it.
                using (GraphicsPath shirtPath = Shirt())
                {
                    g.FillPath(shirt, shirtPath);
                    Region clip = g.Clip;
                    g.SetClip(shirtPath, CombineMode.Intersect);
                    foreach (PointF[] area in PatternAreas(this.jerseys.Pattern(set)))
                        g.FillPolygon(stripes, area);
                    g.Clip = clip;
                    g.DrawPath(outline, shirtPath);
                }
                using (GraphicsPath path = Shorts())
                {
                    g.FillPath(shorts, path);
                    g.DrawPath(outline, path);
                }
                // Ringed socks show rings in the shorts' colour.
                bool ringed = this.jerseys.RingedSocks(set);
                foreach (RectangleF sock in SockAreas)
                {
                    g.FillRectangle(socks, sock);
                    if (ringed)
                        for (float y = sock.Top + 4; y < sock.Bottom - 4; y += 10)
                            g.FillRectangle(shorts, sock.Left, y, sock.Width, 5);
                    g.DrawRectangle(outline, sock.X, sock.Y, sock.Width, sock.Height);
                }
                g.FillEllipse(Brushes.Black, 30, 276, 32, 14);
                g.FillEllipse(Brushes.Black, 78, 276, 32, 14);
            }
        }

        private static PointF[] Box(float x, float y, float width, float height) =>
            new[] { new PointF(x, y), new PointF(x + width, y), new PointF(x + width, y + height), new PointF(x, y + height) };

        /// <summary>The areas of the shirt a pattern paints in the second colour (to be clipped to the shirt).</summary>
        internal static IEnumerable<PointF[]> PatternAreas(int pattern)
        {
            switch (pattern)
            {
                case 1:   // längs gestreift
                    for (float x = 42; x < 106; x += 16)
                        yield return Box(x, 40, 8, 110);
                    break;
                case 2:   // quer gestreift
                    for (float y = 60; y < 140; y += 18)
                        yield return Box(0, y, 140, 9);
                    break;
                case 3:   // Halb/Halb gestreift
                    yield return Box(0, 40, 70, 110);
                    break;
                case 4:   // Schulter
                    yield return Box(0, 40, 140, 30);
                    break;
                case 5:   // Brustring
                    yield return Box(0, 84, 140, 16);
                    break;
                case 6:   // Ärmel gestreift
                    foreach (float side in new[] { 0f, 104f })
                        for (float y = 64; y < 106; y += 12)
                            yield return Box(side, y, 36, 6);
                    break;
                case 7:   // Mittelstreifen
                    yield return Box(62, 40, 16, 110);
                    break;
                case 8:   // kariert
                    for (int row = 0; row < 6; row++)
                        for (int column = row % 2; column < 10; column += 2)
                            yield return Box(column * 14, 52 + row * 15, 14, 15);
                    break;
                case 9:   // schräg gestreift
                    for (float x = -100; x < 140; x += 20)
                        yield return new[] { new PointF(x, 150), new PointF(x + 10, 150), new PointF(x + 110, 40), new PointF(x + 100, 40) };
                    break;
            }
        }
    }
}
