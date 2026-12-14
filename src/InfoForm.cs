using System;
using System.Drawing;
using System.Windows.Forms;

namespace SecondDim
{
    internal sealed class InfoForm : Form
    {
        const int Pad = 20;
        const int ContentWidth = 380;
        const int ButtonWidth = 96;
        const int ButtonHeight = 30;

        public InfoForm()
        {
            Font = Theme.Body;
            BackColor = Theme.Background;
            ForeColor = Theme.Text;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.None;
            Text = "SecondDim";
            Icon = AppIcon.Get();
            KeyPreview = true;

            int pad = Dpi.System(Pad);
            int contentWidth = Dpi.System(ContentWidth);
            int buttonWidth = Dpi.System(ButtonWidth);
            int buttonHeight = Dpi.System(ButtonHeight);

            Label heading = new Label();
            heading.Text = Loc.T("info.title");
            heading.Font = Theme.Title;
            heading.ForeColor = Theme.Text;
            heading.BackColor = Color.Transparent;
            heading.AutoSize = false;
            heading.Size = heading.GetPreferredSize(Size.Empty);
            heading.Location = new Point(pad, pad);

            Label meta = new Label();
            meta.Text = string.Format(Loc.T("info.version"), Application.ProductVersion) +
                "\n" + Loc.T("info.license");
            meta.Font = Theme.Body;
            meta.ForeColor = Theme.Muted;
            meta.BackColor = Color.Transparent;
            meta.AutoSize = false;
            meta.Size = meta.GetPreferredSize(Size.Empty);
            meta.Location = new Point(pad, heading.Bottom + Dpi.System(7));

            Label body = new Label();
            body.Font = Theme.Body;
            body.ForeColor = Theme.Text;
            body.BackColor = Color.Transparent;
            string text = Loc.T("info.text");
            Size textSize = TextRenderer.MeasureText(text, Theme.Body, new Size(contentWidth, 0),
                TextFormatFlags.WordBreak);
            body.AutoSize = false;
            body.Size = new Size(contentWidth, textSize.Height + 2);
            body.Text = text;
            body.Location = new Point(pad, meta.Bottom + Dpi.System(14));

            DarkButton ok = new DarkButton();
            ok.Text = Loc.T("info.ok");
            ok.AccessibleName = Loc.T("info.ok");
            ok.SetBounds(0, 0, buttonWidth, buttonHeight);
            ok.Click += delegate { Close(); };

            int okTop = body.Bottom + Dpi.System(20);
            ok.Location = new Point(contentWidth + pad - buttonWidth, okTop);
            ClientSize = new Size(contentWidth + pad * 2, okTop + buttonHeight + pad);

            Controls.Add(heading);
            Controls.Add(meta);
            Controls.Add(body);
            Controls.Add(ok);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            DarkTitleBar.Enable(this);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape || e.KeyCode == Keys.Enter)
            {
                Close();
                e.Handled = true;
                return;
            }
            base.OnKeyDown(e);
        }
    }
}
