using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace SecondDim
{
    internal static class Dpi
    {
        static readonly float system;

        static Dpi()
        {
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
            {
                system = g.DpiX / 96f;
            }
        }

        // Масштаб системного DPI. Нужен для размеров, заданных до создания окна.
        public static int System(int value)
        {
            return (int)Math.Round(value * system);
        }

        // Масштаб DPI конкретного элемента. Нужен для рисования внутри контрола.
        public static int Scale(Control control, int value)
        {
            return (int)Math.Round(value * control.DeviceDpi / 96.0);
        }

        public static float Scale(Control control, float value)
        {
            return (float)(value * control.DeviceDpi / 96.0);
        }
    }

    internal static class Theme
    {
        public static readonly Color Background = ColorTranslator.FromHtml("#16171B");
        public static readonly Color Surface = ColorTranslator.FromHtml("#1F2127");
        public static readonly Color SurfaceHover = ColorTranslator.FromHtml("#262931");
        public static readonly Color Border = ColorTranslator.FromHtml("#2F323A");
        public static readonly Color BorderHover = ColorTranslator.FromHtml("#3E424C");
        public static readonly Color Text = ColorTranslator.FromHtml("#E8E9EC");
        public static readonly Color Muted = ColorTranslator.FromHtml("#8B8F98");
        public static readonly Color Accent = ColorTranslator.FromHtml("#F2B84B");
        public static readonly Color AccentPressed = ColorTranslator.FromHtml("#D7A03D");
        public static readonly Color AccentText = ColorTranslator.FromHtml("#1B1608");
        public static readonly Color Error = ColorTranslator.FromHtml("#E06C75");

        static Font body;
        static Font small;
        static Font title;

        static readonly string Family = FindFamily();

        // Cascadia Mono есть в Windows 11. На Windows 10 её может не быть,
        // поэтому запасной вариант — Consolas, он входит в Windows 7 и новее.
        static string FindFamily()
        {
            using (InstalledFontCollection fonts = new InstalledFontCollection())
            {
                foreach (FontFamily family in fonts.Families)
                {
                    if (string.Equals(family.Name, "Cascadia Mono", StringComparison.OrdinalIgnoreCase))
                        return family.Name;
                }
            }
            return "Consolas";
        }

        public static Font Body
        {
            get
            {
                if (body == null) body = new Font(Family, 9.75f, FontStyle.Regular, GraphicsUnit.Point);
                return body;
            }
        }

        public static Font Small
        {
            get
            {
                if (small == null) small = new Font(Family, 8.25f, FontStyle.Regular, GraphicsUnit.Point);
                return small;
            }
        }

        public static Font Title
        {
            get
            {
                if (title == null) title = new Font(Family, 10.5f, FontStyle.Regular, GraphicsUnit.Point);
                return title;
            }
        }

        public static GraphicsPath RoundRect(RectangleF rect, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float d = radius * 2f;
            if (d <= 0 || d > rect.Width || d > rect.Height)
            {
                path.AddRectangle(rect);
                return path;
            }
            path.AddArc(rect.X, rect.Y, d, d, 180f, 90f);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270f, 90f);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0f, 90f);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90f, 90f);
            path.CloseFigure();
            return path;
        }

        public static void FillRoundRect(Graphics g, RectangleF rect, float radius, Color fill)
        {
            using (GraphicsPath path = RoundRect(rect, radius))
            using (SolidBrush brush = new SolidBrush(fill))
            {
                g.FillPath(brush, path);
            }
        }

        public static void StrokeRoundRect(Graphics g, RectangleF rect, float radius, Color color)
        {
            using (GraphicsPath path = RoundRect(rect, radius))
            using (Pen pen = new Pen(color, 1f))
            {
                g.DrawPath(pen, path);
            }
        }

        // Полная отрисовка поля ввода: заливка, рамка, текст.
        public static void DrawField(Graphics g, RectangleF rect, Color fill, Color border)
        {
            FillRoundRect(g, rect, 6f, fill);
            StrokeRoundRect(g, rect, 5.5f, border);
        }
    }
}
