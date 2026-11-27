using System;
using System.Drawing;
using System.Windows.Forms;

namespace SystemBarIndicator
{
    /// <summary>
    /// A small "are you sure?" window in the app's own look (2.0.0), in place of a Windows
    /// message box: a question, a line of detail, and two buttons. <see cref="Ask"/> returns
    /// true when the user chose to go ahead.
    /// </summary>
    internal sealed class ConfirmForm : Form
    {
        private readonly string _question;
        private readonly string _detail;

        private ConfirmForm(string title, string question, string detail, string go)
        {
            _question = question;
            _detail = detail;
            UiPalette p = UiPalette.Current;
            Text = title;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = p.Window;
            ForeColor = p.Text;
            Font = new Font("Segoe UI", 9.5f);
            DoubleBuffered = true;

            float s = DeviceDpi / 96f;
            int R(float v) => (int)Math.Round(v * s);
            ClientSize = new Size(R(380), R(150));

            var ok = new ModernButton { Text = go, Primary = true, Bounds = new Rectangle(R(264), R(104), R(104), R(32)) };
            ok.Click += (sender, e) => { DialogResult = DialogResult.OK; Close(); };
            var cancel = new ModernButton { Text = "Cancel", Bounds = new Rectangle(R(156), R(104), R(96), R(32)) };
            cancel.Click += (sender, e) => { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(ok);
            Controls.Add(cancel);
            // Enter must not reset by accident: Cancel is the default, Escape cancels too.
            AcceptButton = cancel;
            CancelButton = cancel;
        }

        public static bool Ask(IWin32Window owner, string title, string question, string detail, string go)
        {
            using var form = new ConfirmForm(title, question, detail, go);
            return form.ShowDialog(owner) == DialogResult.OK;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            UiPalette p = UiPalette.Current;
            Graphics g = e.Graphics;
            float s = DeviceDpi / 96f;
            g.Clear(p.Window);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            var box = new RectangleF(12 * s, 12 * s, ClientSize.Width - 24 * s, 80 * s);
            UiPalette.FillRound(g, p.Card, box, 12 * s);
            UiPalette.StrokeRound(g, p.CardBorder, box, 12 * s);
            using var ink = new SolidBrush(p.Text);
            using var dim = new SolidBrush(p.TextDim);
            using var bold = new Font("Segoe UI Semibold", 10.5f);
            g.DrawString(_question, bold, ink, new RectangleF(box.X + 14 * s, box.Y + 12 * s, box.Width - 28 * s, 24 * s));
            g.DrawString(_detail, Font, dim, new RectangleF(box.X + 14 * s, box.Y + 38 * s, box.Width - 28 * s, 38 * s));
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                Font?.Dispose();
            base.Dispose(disposing);
        }
    }
}
