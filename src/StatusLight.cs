using System;
using System.Drawing;
using System.Windows.Forms;

namespace SecondDim
{
    // Точка состояния слева от текста. Подсветка показывает, что затемнение применено.
    internal sealed class StatusLight : Control
    {
        Color lampColor = Theme.Muted;
        bool lampOn;

        public StatusLight()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            AccessibleRole = AccessibleRole.Alert;
            TabStop = false;
        }

        public Color LampColor
        {
            get { return lampColor; }
            set
            {
                if (lampColor == value) return;
                lampColor = value;
                Invalidate();
            }
        }

        public bool LampOn
        {
            get { return lampOn; }
            set
            {
                if (lampOn == value) return;
                lampOn = value;
                Invalidate();
            }
        }

        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            Invalidate();
        }

        protected override void OnForeColorChanged(EventArgs e)
        {
            base.OnForeColorChanged(e);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

            float cx = Dpi.Scale(this, 16) / 2f;
            float cy = Height / 2f;
            float dot = Dpi.Scale(this, 8);
            if (lampOn)
            {
                // Мягкое свечение вокруг точки при применённом затемнении.
                float glow = Dpi.Scale(this, 15);
                using (SolidBrush brush = new SolidBrush(Color.FromArgb(48, lampColor)))
                {
                    g.FillEllipse(brush, cx - glow / 2f, cy - glow / 2f, glow, glow);
                }
            }
            using (SolidBrush brush = new SolidBrush(lampColor))
            {
                g.FillEllipse(brush, cx - dot / 2f, cy - dot / 2f, dot, dot);
            }

            int textLeft = Dpi.Scale(this, 18);
            Rectangle textRect = new Rectangle(textLeft, 0, Math.Max(0, Width - textLeft), Height);
            TextRenderer.DrawText(g, Text, Font, textRect, ForeColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        }
    }
}
