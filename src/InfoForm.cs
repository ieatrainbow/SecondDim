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

            Label heading = new Label();
            heading.Text = Loc.T("info.title");
            heading.Font = Theme.Title;
            heading.ForeColor = Theme.Text;
            heading.BackColor = Color.Transparent;
            heading.AutoSize = true;
            heading.Location = new Point(Pad, Pad);

            Label body = new Label();
            body.Font = Theme.Body;
            body.ForeColor = Theme.Text;
            body.BackColor = Color.Transparent;
            string text = Loc.T("info.text");
            Size textSize = TextRenderer.MeasureText(text, Theme.Body, new Size(ContentWidth, 0),
                TextFormatFlags.WordBreak);
            body.AutoSize = false;
            body.Size = new Size(ContentWidth, textSize.Height + 2);
            body.Text = text;
            body.Location = new Point(Pad, heading.Bottom + 12);

            DarkButton ok = new DarkButton();
            ok.Text = Loc.T("info.ok");
            ok.SetBounds(0, 0, ButtonWidth, ButtonHeight);
            ok.Click += delegate { Close(); };

            int okTop = body.Bottom + 20;
            ok.Location = new Point(ContentWidth + Pad - ButtonWidth, okTop);
            ClientSize = new Size(ContentWidth + Pad * 2, okTop + ButtonHeight + Pad);

            Controls.Add(heading);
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
