using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using SystemBarIndicator.Configuration;

namespace SystemBarIndicator
{
    /// <summary>
    /// The appearance settings window. Changes apply immediately (live preview) and reach
    /// disk on a delay — the write is managed by <see cref="MainForm"/>.
    /// The bar's position is not configured here: it comes from dragging and "Reset Position".
    /// </summary>
    internal sealed class SettingsForm : Form
    {
        private readonly MainForm _owner;
        private AppSettings _working;
        // While values are being loaded into the controls, their events must not push
        // half-assembled settings back to the bar.
        private bool _loading;

        private readonly ModernSlider _opacity = new();
        private readonly Label _opacityValue = new();
        private readonly ModernSlider _backgroundOpacity = new();
        private readonly Label _backgroundOpacityValue = new();
        private readonly ChoiceGroup _theme = new(ThemeItems);
        private readonly ModernButton _color = new();
        private readonly ModernSlider _fontScale = new();
        private readonly Label _fontScaleValue = new();
        private readonly Label _rowSpacingLabel = new();
        private readonly ModernSlider _rowSpacing = new();
        private readonly Label _rowSpacingValue = new();
        // Disk and network together, per bar: bars or numbers.
        private readonly ChoiceGroup _barOneStyle = new("Bars", "Numbers");
        private readonly ChoiceGroup _barTwoStyle = new("Bars", "Numbers");
        private readonly ModernSlider _horizontalSpacing = new();
        private readonly Label _horizontalSpacingValue = new();
        private readonly ModernSlider _secondHorizontalSpacing = new();
        private readonly Label _secondHorizontalSpacingValue = new();

        private readonly ChoiceGroup _interval = new(Array.ConvertAll(AppSettings.AllowedIntervalsMs, FormatInterval));
        private readonly ModernNumberBox _psuWatts = new();
        private readonly ModernCheckBox _fahrenheit = new();
        private readonly ModernCheckBox _ramAsGigabytes = new();
        private readonly ModernCheckBox _vramAsGigabytes = new();
        private readonly ModernCheckBox _circleGraphs = new();
        private readonly ModernCheckBox _longDiskNetLabels = new();
        private readonly ModernCheckBox _decimalComma = new();
        private readonly ModernCheckBox _fpsIdleRefreshRate = new();
        private readonly ThemeToggle _modeToggle = new();
        private readonly ThemePicker _themePicker = new();
        // The captions of the two "Bar 2" rows, greyed out with them (UpdateSecondBarState).
        private readonly List<Label> _barTwoCaptions = new();
        private readonly ModernCheckBox _lockPosition = new();
        private readonly ModernCheckBox _secondBar = new();
        private readonly ModernCheckBox _clickThrough = new();
        private readonly ModernCheckBox _readGpuSensors = new();
        private readonly ToolTip _toolTip = new();

        // Mirrors the registry, not AppSettings (see StartupRegistration), so it has its own
        // guard: _loading is raised by "Defaults" too, which must leave autostart alone.
        private readonly ModernCheckBox _startWithWindows = new();
        private bool _syncingStartup;

        private static readonly string[] ThemeItems = { ThemeNames.Dark, ThemeNames.Light, ThemeNames.Custom };

        public SettingsForm(MainForm owner)
        {
            _owner = owner;
            _working = owner.CurrentSettings;

            Text = AppIdentity.DisplayName + " — Settings";
            Icon = owner.Icon;
            // An ordinary resizable window (1.1.0): made smaller than its contents - or on a
            // screen too low for them - it scrolls.
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = true;
            MinimumSize = new Size(420, 320);
            // On the taskbar while open, so it cannot get lost behind other windows; minimizing
            // closes it instead of parking it there (see OnResize).
            MinimizeBox = true;
            ShowInTaskbar = true;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(788, 576);

            // The palette first: every control of this window paints itself from it.
            UiPalette.Current = UiPalette.For(_working.AppTheme, _working.LightMode);
            BackColor = UiPalette.Current.Window;
            ForeColor = UiPalette.Current.Text;

            BuildAppearanceGroup();
            BuildLayoutGroup();
            BuildColoursGroup();
            BuildIconColoursGroup();
            BuildOtherGroup();
            BuildGraphs();
            BuildButtons();
            ApplyPalette(this);

            LoadFromSettings(_working);
            SetStartupCheck(StartupRegistration.IsEnabled());
            SetUpFolding();
        }

        // --- The stage: folding boxes, centring, scrolling (1.1.0) ---
        // The window is laid out in fixed coordinates, so everything it shows sits on one
        // panel, the stage, which is as large as that layout. The window around it can be any
        // size: larger, and the stage is centred in it; smaller, and it scrolls, with the app's
        // own scroll bars. Every card folds down to its title with a click on it; the places
        // the cards were built at are remembered once (three columns, then the full-width
        // "Live" card, then the row of buttons) and Reflow() stacks them again from those,
        // closing the room a folded card leaves.

        private sealed class StagePanel : Panel
        {
            public StagePanel() => DoubleBuffered = true;
        }

        private sealed record Placed(Control Control, int Top, int Bottom);
        private readonly StagePanel _stage = new();
        private readonly ModernScrollBar _vertical = new() { Vertical = true, Visible = false };
        private readonly ModernScrollBar _horizontal = new() { Vertical = false, Visible = false };
        private readonly List<List<Placed>> _columns = new();
        private readonly List<Placed> _wide = new();      // full-width cards under the columns
        private readonly List<Placed> _footer = new();    // the buttons under everything
        private int _builtHeight;
        private int _builtWidth;
        private bool _folding;
        private bool _placing;
        // Once the user has sized the window themselves, folding a box no longer resizes it.
        private bool _userSized;
        private Size _sizeAtDragStart;

        protected override void OnResizeBegin(EventArgs e)
        {
            base.OnResizeBegin(e);
            _sizeAtDragStart = Size;
        }

        // Also raised after the window was only moved: that is not a size of the user's own.
        protected override void OnResizeEnd(EventArgs e)
        {
            base.OnResizeEnd(e);
            if (Size != _sizeAtDragStart)
                _userSized = true;
        }

        // The wheel scrolls the window (none of its own controls takes the wheel, on purpose).
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (_vertical.Visible)
                _vertical.Value -= (int)Math.Round(e.Delta / 120.0 * 72 * DeviceDpi / 96.0);
        }

        private void SetUpFolding()
        {
            _builtHeight = ClientSize.Height;
            _builtWidth = ClientSize.Width;

            // Everything built so far moves onto the stage, in the same order (z-order).
            var built = new Control[Controls.Count];
            Controls.CopyTo(built, 0);
            SuspendLayout();
            _stage.BackColor = UiPalette.Current.Window;
            _stage.Bounds = new Rectangle(0, 0, _builtWidth, _builtHeight);
            foreach (Control c in built)
            {
                Controls.Remove(c);
                _stage.Controls.Add(c);
            }
            Controls.Add(_stage);
            Controls.Add(_vertical);
            Controls.Add(_horizontal);
            _vertical.ValueChanged += (s, e) => PlaceStage();
            _horizontal.ValueChanged += (s, e) => PlaceStage();
            ResumeLayout();

            var cards = new List<Card>();
            foreach (Control c in built)
            {
                if (c is Card card)
                    cards.Add(card);
                else
                    _footer.Add(new Placed(c, c.Top, c.Bottom));
            }
            cards.Sort((a, b) => a.Left != b.Left ? a.Left.CompareTo(b.Left) : a.Top.CompareTo(b.Top));

            foreach (Card card in cards)
            {
                var placed = new Placed(card, card.Top, card.Bottom);
                if (card.Width > _builtWidth / 2)
                {
                    _wide.Add(placed);
                }
                else
                {
                    List<Placed>? column = _columns.Find(col => col[0].Control.Left == card.Left);
                    if (column == null)
                        _columns.Add(column = new List<Placed>());
                    column.Add(placed);
                }
                // Every box but the live graphs can put its own settings back.
                if (ResetsOf(card.Text))
                {
                    card.Resettable = true;
                    card.ResetRequested += (s, e) => ResetCategory(card.Text);
                }
                card.Collapsible = true;
                card.CollapsedChanged += (s, e) =>
                {
                    if (_folding)
                        return;
                    Reflow();
                    Apply();
                };
            }
            _wide.Sort((a, b) => a.Top.CompareTo(b.Top));

            _folding = true;
            try
            {
                foreach (Card card in cards)
                    card.Collapsed = _working.CollapsedCards.Contains(card.Text);
            }
            finally
            {
                _folding = false;
            }
            Reflow();
        }

        private void Reflow()
        {
            _stage.SuspendLayout();
            int columnsBottom = 0;
            foreach (List<Placed> column in _columns)
            {
                int y = column[0].Top;
                for (int i = 0; i < column.Count; i++)
                {
                    if (i > 0)
                        y += column[i].Top - column[i - 1].Bottom;   // the gap it was built with
                    column[i].Control.Top = y;
                    y += column[i].Control.Height;
                }
                columnsBottom = Math.Max(columnsBottom, y);
            }

            // The full-width cards start a fixed gap under the lowest column.
            int bottom = columnsBottom, builtBottom = _wide.Count > 0 ? _wide[0].Top - 8 : columnsBottom;
            foreach (Placed wide in _wide)
            {
                wide.Control.Top = bottom + (wide.Top - builtBottom);
                bottom = wide.Control.Bottom;
                builtBottom = wide.Bottom;
            }

            foreach (Placed item in _footer)
                item.Control.Top = bottom + (item.Top - builtBottom);
            int wanted = bottom + (_builtHeight - builtBottom);
            _stage.Size = new Size(_builtWidth, wanted);
            _stage.ResumeLayout();

            // The window follows its contents - as far as the screen allows; what does not fit
            // scrolls - unless the user has given it a size of their own.
            if (!_userSized && WindowState == FormWindowState.Normal)
            {
                Rectangle area = Screen.FromControl(this).WorkingArea;
                int room = area.Height - (Height - ClientSize.Height);
                int bar = wanted > room ? (int)Math.Round(ModernScrollBar.Thickness * DeviceDpi / 96f) : 0;
                ClientSize = new Size(_builtWidth + bar, Math.Min(wanted, room));
                if (IsHandleCreated && Bottom > area.Bottom)
                    Top = Math.Max(area.Top, area.Bottom - Height);
            }
            PlaceStage();
        }

        // Centres the stage in a window larger than it, scrolls it in a smaller one, and shows
        // the scroll bars that are needed.
        private void PlaceStage()
        {
            if (_placing || _stage.Parent == null)
                return;
            _placing = true;
            try
            {
                int bar = (int)Math.Round(ModernScrollBar.Thickness * DeviceDpi / 96f);
                int width = ClientSize.Width, height = ClientSize.Height;
                bool down = _stage.Height > height;
                bool across = _stage.Width > width - (down ? bar : 0);
                if (across && !down)
                    down = _stage.Height > height - bar;
                int viewWidth = width - (down ? bar : 0), viewHeight = height - (across ? bar : 0);

                _vertical.Visible = down;
                _vertical.Bounds = new Rectangle(width - bar, 0, bar, Math.Max(1, viewHeight));
                _vertical.SetRange(down ? _stage.Height : 1, down ? viewHeight : 1);
                _horizontal.Visible = across;
                _horizontal.Bounds = new Rectangle(0, height - bar, Math.Max(1, viewWidth), bar);
                _horizontal.SetRange(across ? _stage.Width : 1, across ? viewWidth : 1);

                _stage.Location = new Point(
                    across ? -_horizontal.Value : (viewWidth - _stage.Width) / 2,
                    down ? -_vertical.Value : (viewHeight - _stage.Height) / 2);
                _vertical.BringToFront();
                _horizontal.BringToFront();
            }
            finally
            {
                _placing = false;
            }
        }

        private static bool ResetsOf(string title) => title is "Appearance" or "Values" or "Layout" or "Behaviour" or "Colours"
            || title == AppSettings.IconColoursCard;

        // The reset mark of a box: that box's settings back to their defaults, the rest
        // untouched. "Start with Windows" is not a setting of the file (it is the registry's)
        // and stays as it is, as it does with the Defaults button.
        private void ResetCategory(string title)
        {
            if (!ConfirmForm.Ask(this, "Reset " + title, "Reset \"" + title + "\" to its defaults?",
                    "Only the settings in this box change. This cannot be undone.", "Reset"))
            {
                return;
            }

            AppSettings d = new AppSettings().Normalized();
            AppSettings s = _working.Clone();
            switch (title)
            {
                case "Appearance":
                    s.Opacity = d.Opacity;
                    s.BackgroundOpacity = d.BackgroundOpacity;
                    s.Theme = d.Theme;
                    s.BackgroundColor = d.BackgroundColor;
                    s.FontScale = d.FontScale;
                    s.RowSpacing = d.RowSpacing;
                    s.HorizontalSpacing = d.HorizontalSpacing;
                    s.SecondBarHorizontalSpacing = null;
                    s.DiskAsNumbers = d.DiskAsNumbers;
                    s.NetworkAsNumbers = d.NetworkAsNumbers;
                    s.SecondBarDiskAsNumbers = null;
                    s.SecondBarNetworkAsNumbers = null;
                    break;
                case "Values":
                    s.UseFahrenheit = d.UseFahrenheit;
                    s.DecimalComma = d.DecimalComma;
                    s.LongDiskNetworkLabels = d.LongDiskNetworkLabels;
                    s.RamAsGigabytes = d.RamAsGigabytes;
                    s.VramAsGigabytes = d.VramAsGigabytes;
                    s.LiveGraphsAsCircles = d.LiveGraphsAsCircles;
                    break;
                case "Layout":
                    s.Layout = d.Layout;
                    s.SecondBarLayout = null;
                    s.BarLook = d.BarLook;
                    break;
                case "Behaviour":
                    s.UpdateIntervalMs = d.UpdateIntervalMs;
                    s.LockPosition = d.LockPosition;
                    s.ShowSecondBar = d.ShowSecondBar;
                    s.ClickThrough = d.ClickThrough;
                    s.ReadGpuSensors = d.ReadGpuSensors;
                    s.FpsIdleRefreshRate = d.FpsIdleRefreshRate;
                    s.PsuWatts = d.PsuWatts;
                    break;
                case "Colours":
                    s.ValueColors = d.ValueColors;
                    s.LowColor = d.LowColor;
                    s.MediumColor = d.MediumColor;
                    s.HighColor = d.HighColor;
                    s.HighAlert = d.HighAlert;
                    s.HighAlertColor = d.HighAlertColor;
                    s.FlowColors = d.FlowColors;
                    foreach (FlowKind kind in Enum.GetValues<FlowKind>())
                        s.SetFlowColor(kind, d.FlowColor(kind));
                    break;
                default: // Icons
                    s.CustomIconColors = d.CustomIconColors;
                    s.IconColors = d.IconColors;
                    break;
            }
            LoadFromSettings(s, apply: true);
        }

        private List<string> CollapsedCardTitles()
        {
            var titles = new List<string>();
            foreach (Control c in _stage.Controls)
            {
                if (c is Card { Collapsed: true } card)
                    titles.Add(card.Text);
            }
            return titles;
        }

        // The title bar in the window's own colour, so it reads as one surface (Windows 11;
        // older versions refuse the attributes and keep their standard title bar).
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            UiPalette p = UiPalette.Current;
            SetDwmColor(DWMWA_CAPTION_COLOR, p.Window);
            SetDwmColor(DWMWA_TEXT_COLOR, p.Text);
            SetDwmColor(DWMWA_BORDER_COLOR, p.CardBorder);
        }

        private void SetDwmColor(int attribute, Color color)
        {
            try
            {
                int colorRef = ColorTranslator.ToWin32(color);
                _ = DwmSetWindowAttribute(Handle, attribute, ref colorRef, sizeof(int));
            }
            catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
            {
                // No DWM colour attributes on this system: the standard title bar stays.
            }
        }

        private const int DWMWA_BORDER_COLOR = 34;
        private const int DWMWA_CAPTION_COLOR = 35;
        private const int DWMWA_TEXT_COLOR = 36;

        [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        // The few stock controls left — plain labels and the number box — get their colours
        // here; the custom ones (ModernControls.cs) read the palette themselves.
        private static void ApplyPalette(Control parent)
        {
            UiPalette p = UiPalette.Current;
            foreach (Control child in parent.Controls)
            {
                if (child is Label label)
                {
                    label.ForeColor = p.Text;
                    label.BackColor = UiPalette.Behind(parent);
                }
                else if (child is NumericUpDown number)
                {
                    number.ForeColor = p.Text;
                    number.BackColor = p.Control;
                    number.BorderStyle = BorderStyle.FixedSingle;
                }
                ApplyPalette(child);
            }
        }

        // Every change is applied live and saved by the bar, so closing loses nothing; the tray
        // menu brings the window back. Deferred: destroying the window from inside its own
        // WM_SIZE, while the minimize is still being processed, is asking for trouble.
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (WindowState == FormWindowState.Minimized && IsHandleCreated && !IsDisposed)
                BeginInvoke(new Action(Close));
            else
                PlaceStage();
        }

        // A ToolTip created without a container is not disposed with the form on its own.
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _graphTimer.Stop();
                _graphTimer.Dispose();
                _toolTip.Dispose();
            }
            base.Dispose(disposing);
        }

        private void BuildAppearanceGroup()
        {
            var box = new Card { Text = "Appearance", Bounds = new Rectangle(12, 10, 376, 406) };

            box.Controls.Add(new Label { Text = "Text opacity:", Bounds = new Rectangle(12, 28, 90, 20) });
            _opacity.Bounds = new Rectangle(102, 22, 210, 45);
            _opacity.Minimum = (int)Math.Round(AppSettings.MinOpacity * 100);
            _opacity.Maximum = (int)Math.Round(AppSettings.MaxOpacity * 100);
            _opacity.TickFrequency = 10;
            _opacity.SmallChange = 1;
            _opacity.LargeChange = 10;
            _opacity.ValueChanged += (s, e) => { _opacityValue.Text = _opacity.Value + "%"; Apply(); };
            box.Controls.Add(_opacity);
            _opacityValue.Bounds = new Rectangle(318, 28, 50, 20);
            box.Controls.Add(_opacityValue);

            box.Controls.Add(new Label { Text = "Background:", Bounds = new Rectangle(12, 74, 90, 20) });
            _backgroundOpacity.Bounds = new Rectangle(102, 68, 210, 45);
            _backgroundOpacity.Minimum = (int)Math.Round(AppSettings.MinBackgroundOpacity * 100);
            _backgroundOpacity.Maximum = (int)Math.Round(AppSettings.MaxBackgroundOpacity * 100);
            _backgroundOpacity.TickFrequency = 10;
            _backgroundOpacity.SmallChange = 1;
            _backgroundOpacity.LargeChange = 10;
            _backgroundOpacity.ValueChanged += (s, e) => { _backgroundOpacityValue.Text = _backgroundOpacity.Value + "%"; Apply(); };
            box.Controls.Add(_backgroundOpacity);
            _backgroundOpacityValue.Bounds = new Rectangle(318, 74, 50, 20);
            box.Controls.Add(_backgroundOpacityValue);

            // The bar's theme: the three choices laid open as tick boxes (one of them is ticked).
            box.Controls.Add(new Label { Text = "Bar background:", AutoSize = true, Location = new Point(12, 120) });
            _theme.Bounds = new Rectangle(106, 114, 228, 28);
            _theme.SelectedIndexChanged += (s, e) => { UpdateColorButtonState(); Apply(); };
            _toolTip.SetToolTip(_theme, "The colours of the bar and the graphs. Custom uses the background colour you pick.");
            box.Controls.Add(_theme);

            _color.Bounds = new Rectangle(338, 114, 30, 28);
            // A swatch of the Custom background colour: click it to pick another. No caption —
            // it shows the colour itself (UpdateColorSwatch), and the tooltip says the rest.
            _color.Text = "";
            _color.Click += PickBackgroundColor;
            _toolTip.SetToolTip(_color, "The Custom background colour. Click to choose another (with Custom ticked).");
            box.Controls.Add(_color);

            box.Controls.Add(new Label { Text = "Font size:", Bounds = new Rectangle(12, 164, 90, 20) });
            _fontScale.Bounds = new Rectangle(102, 158, 210, 45);
            _fontScale.Minimum = (int)Math.Round(AppSettings.MinFontScale * 100);
            _fontScale.Maximum = (int)Math.Round(AppSettings.MaxFontScale * 100);
            _fontScale.TickFrequency = 25;
            _fontScale.SmallChange = 5;
            _fontScale.LargeChange = 25;
            _fontScale.ValueChanged += (s, e) => { _fontScaleValue.Text = _fontScale.Value + "%"; Apply(); };
            box.Controls.Add(_fontScale);
            _fontScaleValue.Bounds = new Rectangle(318, 164, 50, 20);
            box.Controls.Add(_fontScaleValue);

            _rowSpacingLabel.Text = "Row spacing:";
            _rowSpacingLabel.Bounds = new Rectangle(12, 210, 90, 20);
            box.Controls.Add(_rowSpacingLabel);
            _rowSpacing.Bounds = new Rectangle(102, 204, 210, 45);
            _rowSpacing.Minimum = (int)Math.Round(AppSettings.MinRowSpacing * 100);
            _rowSpacing.Maximum = (int)Math.Round(AppSettings.MaxRowSpacing * 100);
            _rowSpacing.TickFrequency = 10;
            _rowSpacing.SmallChange = 1;
            _rowSpacing.LargeChange = 10;
            _rowSpacing.ValueChanged += (s, e) => { _rowSpacingValue.Text = _rowSpacing.Value + "%"; Apply(); };
            _toolTip.SetToolTip(_rowSpacing, "How far apart the two rows are. Both always stay inside the bar.");
            box.Controls.Add(_rowSpacing);
            _rowSpacingValue.Bounds = new Rectangle(318, 210, 50, 20);
            box.Controls.Add(_rowSpacingValue);

            // Horizontal spacing, one slider per bar: the gaps between labels, values and
            // dividers, in percent of the standard look.
            AddSpacingSlider(box, "Spacing - Bar 1:", _horizontalSpacing, _horizontalSpacingValue, 250,
                "Bar 1 (the main bar): space between labels, values and dividers.\nLower is more compact, higher is more spread out.");
            _barTwoCaptions.Add(AddSpacingSlider(box, "Spacing - Bar 2:", _secondHorizontalSpacing, _secondHorizontalSpacingValue, 296,
                "Bar 2 (the second bar): space between labels, values and dividers.\nLower is more compact, higher is more spread out."));

            // One line per bar: disk and network together, as bars or as numbers.
            AddStyleChoice(box, "Disk && Network - Bar 1:", _barOneStyle, 346,
                "Bar 1 (the main bar): show disk and network activity as bars, or as speeds in numbers.");
            _barTwoCaptions.Add(AddStyleChoice(box, "Disk && Network - Bar 2:", _barTwoStyle, 372,
                "Bar 2 (the second bar): show disk and network activity as bars, or as speeds in numbers."));

            Controls.Add(box);
        }

        // One "Disk & network" row: the label and a Bars / Numbers choice (index 1 = numbers).
        // The settings file still has a flag each for disk and network, per bar; this window
        // always writes the two alike.
        private Label AddStyleChoice(Card box, string text, ChoiceGroup choice, int y, string toolTip)
        {
            var caption = new Label { Text = text, AutoSize = true, Location = new Point(12, y + 2) };
            box.Controls.Add(caption);
            choice.Bounds = new Rectangle(160, y - 3, 208, 26);
            choice.SelectedIndexChanged += (s, e) => Apply();
            _toolTip.SetToolTip(choice, toolTip);
            box.Controls.Add(choice);
            return caption;
        }

        // The spacing sliders move in steps of 5 %: one slider position is SpacingStep percent,
        // so dragging, the arrow keys and clicks on the track can only land on a multiple of it.
        private const int SpacingStep = 5;

        // One "Spacing" row: label, slider (0–300 % in steps of 5) and the value next to it,
        // laid out like the other sliders of the group.
        private Label AddSpacingSlider(Card box, string text, ModernSlider slider, Label value, int y, string toolTip)
        {
            var caption = new Label { Text = text, AutoSize = true, Location = new Point(12, y + 6) };
            box.Controls.Add(caption);
            slider.Bounds = new Rectangle(102, y, 210, 45);
            slider.Minimum = (int)Math.Round(AppSettings.MinHorizontalSpacing * 100) / SpacingStep;
            slider.Maximum = (int)Math.Round(AppSettings.MaxHorizontalSpacing * 100) / SpacingStep;
            slider.TickFrequency = 25 / SpacingStep;
            slider.SmallChange = 1;
            slider.LargeChange = 25 / SpacingStep;
            slider.ValueChanged += (s, e) => { value.Text = SpacingPercent(slider) + "%"; Apply(); };
            _toolTip.SetToolTip(slider, toolTip);
            box.Controls.Add(slider);
            value.Bounds = new Rectangle(318, y + 6, 50, 20);
            box.Controls.Add(value);
            return caption;
        }

        private static int SpacingPercent(ModernSlider slider) => slider.Value * SpacingStep;

        // A stored value between two steps (a hand-edited file) shows as the nearest step.
        private static void SetSpacingSlider(ModernSlider slider, Label value, double spacing)
        {
            slider.Value = Math.Clamp((int)Math.Round(spacing * 100 / SpacingStep), slider.Minimum, slider.Maximum);
            value.Text = SpacingPercent(slider) + "%";
        }

        // The layout editor (1.1.0), where the "Top row" / "Bottom row" tick lists were: the
        // tiles of one bar, dragged between its two rows and the "Not shown" shelf, and widened
        // by their right edge. "Bar 1 / Bar 2" picks which bar is being arranged; the second
        // bar follows the first until it is given an arrangement of its own.
        private void BuildLayoutGroup()
        {
            var card = new Card { Text = "Layout", Bounds = new Rectangle(400, 10, 376, 348) };

            _layoutBar.Bounds = new Rectangle(14, 28, 150, 26);
            _layoutBar.SelectedIndex = 0;
            _layoutBar.SelectedIndexChanged += (s, e) => { if (!_loading) ShowLayoutOf(_layoutBar.SelectedIndex); };
            _toolTip.SetToolTip(_layoutBar, "Which bar to arrange. Bar 2 is the second monitor's bar;\nit follows bar 1 until you arrange it yourself.");
            card.Controls.Add(_layoutBar);

            // Only while bar 2 is being arranged: start it off as a copy of bar 1.
            _importBarOne.Text = "Import bar 1";
            _importBarOne.Bounds = new Rectangle(164, 26, 110, 26);
            _importBarOne.Visible = false;
            _importBarOne.Click += (s, e) =>
            {
                _secondLayout = _mainLayout.Clone();
                _secondOwnLayout = true;
                ShowLayoutOf(1);
                UpdateRowSpacingState();
                Apply();
            };
            _toolTip.SetToolTip(_importBarOne, "Copy bar 1's arrangement to bar 2, to change from there.");
            card.Controls.Add(_importBarOne);

            var reset = new ModernButton { Text = "Reset", Bounds = new Rectangle(282, 26, 80, 26) };
            reset.Click += (s, e) => ResetLayout();
            _toolTip.SetToolTip(reset, "Bar 1: back to the default arrangement.\nBar 2: follow bar 1 again.");
            card.Controls.Add(reset);

            _layoutEditor.Bounds = new Rectangle(14, 62, 348, 156);
            _layoutEditor.IsAvailable = TileAvailable;
            _layoutEditor.LayoutChanged += (s, e) =>
            {
                if (_layoutBar.SelectedIndex == 1)
                    _secondOwnLayout = true;
                else if (!_secondOwnLayout)
                    _secondLayout = _mainLayout.Clone();
                UpdateRowSpacingState();
                Apply();
            };
            _layoutEditor.SelectionChanged += (s, e) => UpdatePartBoxes();
            card.Controls.Add(_layoutEditor);

            // The parts of the selected tile: CPU, GPU and VRAM are a load with its temperature.
            _partsLabel.AutoSize = true;
            _partsLabel.Location = new Point(14, 228);
            card.Controls.Add(_partsLabel);
            _partLoad.AutoSize = true;
            _partLoad.Location = new Point(70, 228);
            _partLoad.CheckedChanged += (s, e) => OnPartChanged(_partLoad, _partTemp);
            card.Controls.Add(_partLoad);
            _partTemp.Text = "Temperature";
            _partTemp.AutoSize = true;
            _partTemp.Location = new Point(170, 228);
            _partTemp.CheckedChanged += (s, e) => OnPartChanged(_partTemp, _partLoad);
            card.Controls.Add(_partTemp);

            card.Controls.Add(new Label
            {
                Text = "Drag a tile to move or hide it; drag its right edge to widen it.\nCtrl+click selects several: they then resize together.",
                AutoSize = true,
                Location = new Point(14, 254)
            });

            // The look of the whole bar (both bars): how labels, values and dividers are drawn.
            card.Controls.Add(new Label { Text = "Look:", AutoSize = true, Location = new Point(14, 298) });
            _barLook.Bounds = new Rectangle(58, 292, 270, 26);
            _barLook.SelectedIndexChanged += (s, e) => { UpdateStackedNote(); Apply(); };
            // Shown only while Stacked is the chosen look.
            _stackedNote.Text = "* Stacked doesn't allow two rows";
            _stackedNote.AutoSize = true;
            _stackedNote.Location = new Point(14, 322);
            _stackedNote.Visible = false;
            card.Controls.Add(_stackedNote);
            _toolTip.SetToolTip(_barLook,
                "Classic: label beside its value, thin dividers.\n" +
                "Icons: small pictures instead of the text labels.\n" +
                "Stacked: label above its value; narrower tiles, in one row only.");
            card.Controls.Add(_barLook);

            Controls.Add(card);
        }

        private readonly ChoiceGroup _barLook = new("Classic", "Icons", "Stacked *");
        private readonly ChoiceGroup _layoutBar = new("Bar 1", "Bar 2");
        private readonly Label _stackedNote = new();

        private void UpdateStackedNote() =>
            _stackedNote.Visible = _barLook.SelectedIndex >= 0 && BarLooks.All[_barLook.SelectedIndex] == BarLooks.Stacked;
        private readonly LayoutEditor _layoutEditor = new();
        private readonly ModernButton _importBarOne = new();
        private readonly Label _partsLabel = new();
        private readonly ModernCheckBox _partLoad = new();
        private readonly ModernCheckBox _partTemp = new();
        // The two layouts as this window holds them. The second bar's is only stored once it
        // was arranged on its own (_secondOwnLayout); until then it is a copy of the main one.
        private BarLayout _mainLayout = new();
        private BarLayout _secondLayout = new();
        private bool _secondOwnLayout;
        private bool _syncingParts;

        private void ShowLayoutOf(int bar)
        {
            bool wasLoading = _loading;
            _loading = true;
            try
            {
                _layoutBar.SelectedIndex = bar;
            }
            finally
            {
                _loading = wasLoading;
            }
            _importBarOne.Visible = bar == 1;
            _layoutEditor.Rows = bar == 1 ? _secondLayout : _mainLayout;
            UpdatePartBoxes();
        }

        private void ResetLayout()
        {
            if (_layoutBar.SelectedIndex == 1)
            {
                _secondOwnLayout = false;
                _secondLayout = _mainLayout.Clone();
            }
            else
            {
                _mainLayout = BarLayout.FromFlags(new AppSettings());
                if (!_secondOwnLayout)
                    _secondLayout = _mainLayout.Clone();
            }
            ShowLayoutOf(_layoutBar.SelectedIndex);
            UpdateRowSpacingState();
            Apply();
        }

        // A sensor this PC does not have (or the card's, switched off): the tile is dimmed but
        // stays where it is - the sensor may show up later (after installing PawnIO, say).
        private bool TileAvailable(string id) => id switch
        {
            BarItems.Gpu => _readGpuSensors.Checked && (_owner.HasGpuSensor || _owner.HasGpuTempSensor),
            BarItems.Vram => _readGpuSensors.Checked && _owner.HasGpuVramUsageSensor,
            BarItems.VramTemp => _readGpuSensors.Checked && _owner.HasGpuVramTempSensor,
            BarItems.Power => _owner.HasPowerSensor,
            BarItems.Fps => _owner.HasFpsSensor,
            BarItems.Disk => _owner.HasDiskSensor,
            _ => true,
        };

        private void UpdatePartBoxes()
        {
            string? id = _layoutEditor.Selected;
            BarSlot? slot = id == null ? null : _layoutEditor.Rows.Find(id);
            bool twoParts = slot != null && BarItems.HasTemperature(slot.Id);
            _syncingParts = true;
            try
            {
                _partsLabel.Text = twoParts ? LayoutEditor.LabelOf(slot!.Id) + ":" : "Click CPU or GPU to choose what it shows.";
                _partLoad.Visible = _partTemp.Visible = twoParts;
                if (twoParts)
                {
                    _partLoad.Text = "Load";
                    _partLoad.Checked = slot!.Load;
                    _partTemp.Checked = slot.Temp;
                }
            }
            finally
            {
                _syncingParts = false;
            }
        }

        // One of the two parts always stays: unticking the last one ticks the other instead.
        private void OnPartChanged(ModernCheckBox box, ModernCheckBox other)
        {
            if (_syncingParts || _loading)
                return;
            string? id = _layoutEditor.Selected;
            BarSlot? slot = id == null ? null : _layoutEditor.Rows.Find(id);
            if (slot == null)
                return;

            if (!box.Checked && !other.Checked)
            {
                _syncingParts = true;
                try
                {
                    other.Checked = true;
                }
                finally
                {
                    _syncingParts = false;
                }
            }
            slot.Load = _partLoad.Checked;
            slot.Temp = _partTemp.Checked;
            if (_layoutBar.SelectedIndex == 1)
                _secondOwnLayout = true;
            else if (!_secondOwnLayout)
                _secondLayout = _mainLayout.Clone();
            Apply();
        }

        private void BuildOtherGroup()
        {
            var box = new Card { Text = "Behaviour", Bounds = new Rectangle(400, 366, 376, 186) };
            // Units and labels of the values: under Appearance, which balances the two columns.
            // The three columns end on one line (y = 552, Behaviour's bottom): Values and Icons are
            // as tall as that takes, their rows spread to fill them.
            var display = new Card { Text = "Values", Bounds = new Rectangle(12, 424, 376, 128) };

            // Every allowed interval laid out side by side, one click each — no drop-down to
            // open and aim at.
            box.Controls.Add(new Label { Text = "Update every:", AutoSize = true, Location = new Point(12, 30) });
            _interval.Bounds = new Rectangle(104, 24, 264, 26);
            _interval.SelectedIndexChanged += (s, e) => Apply();
            _toolTip.SetToolTip(_interval, "How often the values in the bar are refreshed.");
            box.Controls.Add(_interval);

            // Only colours the power value: yellow from half this rating, red from 80 %.
            box.Controls.Add(new Label { Text = "Power supply (W):", AutoSize = true, Location = new Point(14, 150) });
            _psuWatts.Bounds = new Rectangle(130, 144, 108, 28);
            _psuWatts.Minimum = AppSettings.MinPsuWatts;
            _psuWatts.Maximum = AppSettings.MaxPsuWatts;
            _psuWatts.Increment = 50;
            _psuWatts.ValueChanged += (s, e) => Apply();
            _toolTip.SetToolTip(_psuWatts,
                "Rating of your power supply in watts. Sets when the power value turns yellow\n" +
                "(half the rating) and red (80 %), allowing 75 W for parts that cannot be measured.");
            box.Controls.Add(_psuWatts);

            _fahrenheit.Text = "Show temperature in °F";
            _fahrenheit.AutoSize = true;
            _fahrenheit.Location = new Point(14, 32);
            _fahrenheit.CheckedChanged += (s, e) => Apply();
            display.Controls.Add(_fahrenheit);

            _ramAsGigabytes.Text = "RAM in GB";
            _ramAsGigabytes.AutoSize = true;
            _ramAsGigabytes.Location = new Point(200, 32);
            _ramAsGigabytes.CheckedChanged += (s, e) => Apply();
            _toolTip.SetToolTip(_ramAsGigabytes, "Show the memory in use in gigabytes (15.3GB) instead of a percentage.");
            display.Controls.Add(_ramAsGigabytes);

            _vramAsGigabytes.Text = "VRAM in GB";
            _vramAsGigabytes.AutoSize = true;
            _vramAsGigabytes.Location = new Point(200, 62);
            _vramAsGigabytes.CheckedChanged += (s, e) => Apply();
            _toolTip.SetToolTip(_vramAsGigabytes, "Show the video memory in use on the graphics card in gigabytes (2.8GB) instead of a percentage.");
            display.Controls.Add(_vramAsGigabytes);

            _circleGraphs.Text = "Circle graphs";
            _circleGraphs.AutoSize = true;
            _circleGraphs.Location = new Point(200, 92);
            _circleGraphs.CheckedChanged += (s, e) => { Apply(); _graphs?.Invalidate(); };
            _toolTip.SetToolTip(_circleGraphs, "Show the live graphs below and the pop-up graphs as round dials instead of history charts.");
            display.Controls.Add(_circleGraphs);

            _longDiskNetLabels.Text = "DSK / NET labels";
            _longDiskNetLabels.AutoSize = true;
            _longDiskNetLabels.Location = new Point(14, 92);
            _longDiskNetLabels.CheckedChanged += (s, e) => Apply();
            _toolTip.SetToolTip(_longDiskNetLabels, "Label disk and network \"DSK\" and \"NET\" instead of \"D\" and \"N\".");
            display.Controls.Add(_longDiskNetLabels);

            _startWithWindows.Text = "Start with Windows";
            _startWithWindows.AutoSize = true;
            _startWithWindows.Location = new Point(14, 60);
            _startWithWindows.CheckedChanged += ToggleStartWithWindows;
            box.Controls.Add(_startWithWindows);

            _lockPosition.Text = "Lock bars";
            _lockPosition.AutoSize = true;
            _lockPosition.Location = new Point(14, 88);
            _lockPosition.CheckedChanged += (s, e) => Apply();
            box.Controls.Add(_lockPosition);

            _secondBar.Text = "Second Monitor";
            _secondBar.AutoSize = true;
            _secondBar.Location = new Point(200, 60);
            _secondBar.CheckedChanged += (s, e) => { UpdateSecondBarState(); Apply(); };
            _toolTip.SetToolTip(_secondBar,
                "A copy of the bar that you can drag anywhere, with its own remembered position.\n" +
                "To drag a bar, untick Lock bars and Click-through first.");
            box.Controls.Add(_secondBar);

            _clickThrough.Text = "Click-through";
            _clickThrough.AutoSize = true;
            _clickThrough.Location = new Point(200, 88);
            _clickThrough.CheckedChanged += (s, e) => { UpdateLockPositionState(); Apply(); };
            _toolTip.SetToolTip(_clickThrough,
                "The bars ignore the mouse: clicks go to whatever is underneath.\n" +
                "Use the tray icon for the menu and settings.");
            box.Controls.Add(_clickThrough);

            _readGpuSensors.Text = "Read GPU sensors";
            _readGpuSensors.AutoSize = true;
            _readGpuSensors.Location = new Point(14, 116);
            _readGpuSensors.CheckedChanged += (s, e) => { UpdateGpuSectionState(); Apply(); };
            _toolTip.SetToolTip(_readGpuSensors,
                "Turn off if AMD Adrenalin or another GPU tool ever shows stutter or driver timeouts\n" +
                "while this app runs. The GPU and VRAM values are then hidden; FPS keeps working.");
            box.Controls.Add(_readGpuSensors);

            _fpsIdleRefreshRate.Text = "Refresh rate if no FPS";
            _fpsIdleRefreshRate.AutoSize = true;
            _fpsIdleRefreshRate.Location = new Point(200, 116);
            _fpsIdleRefreshRate.CheckedChanged += (s, e) => Apply();
            _toolTip.SetToolTip(_fpsIdleRefreshRate,
                "While no game or app in front is drawing frames, show the refresh rate of the\n" +
                "monitor the bar is on in the FPS cell, in plain text. Off: show \"--\".");
            box.Controls.Add(_fpsIdleRefreshRate);

            _decimalComma.Text = "Decimal comma (15,3)";
            _decimalComma.AutoSize = true;
            _decimalComma.Location = new Point(14, 62);
            _decimalComma.CheckedChanged += (s, e) => Apply();
            _toolTip.SetToolTip(_decimalComma,
                "Write decimals in the bar with a comma: RAM and VRAM in GB and the disk and network numbers.");
            display.Controls.Add(_decimalComma);

            Controls.Add(box);
            Controls.Add(display);
        }

        // The history charts, across the full width under the settings: the same values as the
        // pop-up graphs, in this window's colours. Repainted twice a second by a timer that
        // lives and dies with the window.
        private void BuildGraphs()
        {
            // Five rows of pairs on an ordinary setup; a sixth (VRAM) makes them a little lower,
            // so that the window still fits a 1080p screen.
            int rows = LiveGraphs.RowCount(_working);
            int cellHeight = rows >= 6 ? 48 : 56;
            int gridHeight = LiveGraphs.HeightFor(rows, cellHeight);
            var card = new Card { Text = "Live", Bounds = new Rectangle(12, GraphsTop, 1022, 32 + gridHeight + 12) };
            _graphs = new LiveGraphs(_owner.HistoryPoints, () => _owner.CurrentData, () => _working, _owner.DetectedHardware)
            {
                Bounds = new Rectangle(12, 32, 998, gridHeight),
                ColourOf = _owner.ChartColour
            };
            card.Controls.Add(_graphs);
            Controls.Add(card);

            _graphTimer.Interval = 500;
            _graphTimer.Tick += (s, e) => _graphs.Invalidate();
            _graphTimer.Start();
            ButtonsTop = card.Bottom + 10;
        }

        // Under everything: Defaults, the light / dark switch next to it, and Close.
        private void BuildButtons()
        {
            var defaults = new ModernButton { Text = "Defaults", Bounds = new Rectangle(12, ButtonsTop, 100, 30) };
            defaults.Click += (s, e) => LoadFromSettings(new AppSettings(), apply: true);
            Controls.Add(defaults);

            _modeToggle.Bounds = new Rectangle(122, ButtonsTop, 64, 30);
            _modeToggle.Toggled += (s, e) => Apply();
            _toolTip.SetToolTip(_modeToggle,
                "Light or dark colours for this window and the right-click menu.\n" +
                "This window reopens to switch. The bar itself has its own colours, under Appearance.");
            Controls.Add(_modeToggle);

            // The colour themes, right of the light / dark switch: a swatch each. The tooltip names
            // the one under the mouse.
            _themePicker.Bounds = new Rectangle(200, ButtonsTop, ThemePicker.NeededWidth, 30);
            _themePicker.ThemeChosen += (s, e) => Apply();
            string? named = null;
            _themePicker.MouseMove += (s, e) =>
            {
                string? name = _themePicker.NameAt(e.Location);
                if (name == named)
                    return;
                named = name;
                _toolTip.SetToolTip(_themePicker, name == null ? "" : name == UiPalette.Themes[0].Name ? name + " theme (default)" : name + " theme");
            };
            Controls.Add(_themePicker);

            // At the end of the theme list: a theme of the user's own, six colours picked in a
            // window of its own. The button wears the accent gradient while that theme is on.
            var custom = new ModernButton
            {
                Text = "Custom theme",
                Bounds = new Rectangle(200 + ThemePicker.NeededWidth + 8, ButtonsTop, 118, 30),
                Primary = _working.AppTheme == AppThemes.Custom,
                Ringed = _working.AppTheme == AppThemes.Custom
            };
            custom.Click += (s, e) => EditCustomTheme();
            _toolTip.SetToolTip(custom, "Make a theme of your own: pick its six colours.");
            Controls.Add(custom);

            var close = new ModernButton { Text = "Close", Bounds = new Rectangle(934, ButtonsTop, 100, 30), Primary = true };
            close.Click += (s, e) => Close();
            Controls.Add(close);
            AcceptButton = close;
            CancelButton = close;

            ClientSize = new Size(1046, ButtonsTop + 30 + 12);
        }

        // Where the charts start (under the taller of the two columns) and, set by
        // BuildGraphs, where the row of buttons goes.
        private const int GraphsTop = 560;
        private int ButtonsTop = 534;
        private LiveGraphs _graphs = null!;
        private readonly Timer _graphTimer = new();

        // Opens the "Custom theme" window, starting from the user's own theme if there is one
        // and from the theme in use otherwise. "Use theme" stores it and switches to it - which
        // reopens this window in the new colours, like any change of theme.
        private void EditCustomTheme()
        {
            static string Hex(Color c) => ColorCodec.ToHex(Color.FromArgb(255, c).ToArgb());
            UiPalette.Theme now = UiPalette.ThemeNamed(_working.AppTheme);
            CustomThemeColors start = _working.CustomTheme ?? new CustomThemeColors
            {
                Window = Hex(now.Window), Card = Hex(now.Card), Border = Hex(now.Border),
                Start = Hex(now.Start), End = Hex(now.End), OnAccent = Hex(now.OnAccent)
            };

            using var editor = new CustomThemeForm(start, _working.RecentColors);
            if (editor.ShowDialog(this) != DialogResult.OK)
                return;

            _working.CustomTheme = editor.Colours;
            for (int i = editor.Picked.Count - 1; i >= 0; i--)
            {
                string picked = editor.Picked[i];
                _working.RecentColors.RemoveAll(c => string.Equals(c, picked, StringComparison.OrdinalIgnoreCase));
                _working.RecentColors.Insert(0, picked);
            }
            if (_working.RecentColors.Count > AppSettings.MaxRecentColors)
                _working.RecentColors.RemoveRange(AppSettings.MaxRecentColors, _working.RecentColors.Count - AppSettings.MaxRecentColors);
            _themePicker.Selected = AppThemes.Custom;
            Apply();
        }

        private static string FormatInterval(int ms) => ms % 1000 == 0
            ? string.Format(CultureInfo.InvariantCulture, "{0} s", ms / 1000)
            : string.Format(CultureInfo.InvariantCulture, "{0:0.0} s", ms / 1000.0);

        private void LoadFromSettings(AppSettings settings, bool apply = false)
        {
            _loading = true;
            try
            {
                var s = settings.Normalized();
                _working = s;

                _opacity.Value = Math.Clamp((int)Math.Round(s.Opacity * 100), _opacity.Minimum, _opacity.Maximum);
                _opacityValue.Text = _opacity.Value + "%";

                _backgroundOpacity.Value = Math.Clamp((int)Math.Round(s.BackgroundOpacity * 100), _backgroundOpacity.Minimum, _backgroundOpacity.Maximum);
                _backgroundOpacityValue.Text = _backgroundOpacity.Value + "%";

                _theme.SelectedIndex = Math.Max(0, Array.IndexOf(ThemeItems, s.Theme));

                _fontScale.Value = Math.Clamp((int)Math.Round(s.FontScale * 100), _fontScale.Minimum, _fontScale.Maximum);
                _fontScaleValue.Text = _fontScale.Value + "%";

                _rowSpacing.Value = Math.Clamp((int)Math.Round(s.RowSpacing * 100), _rowSpacing.Minimum, _rowSpacing.Maximum);
                _rowSpacingValue.Text = _rowSpacing.Value + "%";

                // A file from before the two were joined may have them differ: numbers wins.
                _barOneStyle.SelectedIndex = (s.DiskAsNumbers || s.NetworkAsNumbers) ? 1 : 0;
                _barTwoStyle.SelectedIndex = (s.DiskShownAsNumbers(secondBar: true) || s.NetworkShownAsNumbers(secondBar: true)) ? 1 : 0;
                SetSpacingSlider(_horizontalSpacing, _horizontalSpacingValue, s.HorizontalSpacingFor(secondBar: false));
                SetSpacingSlider(_secondHorizontalSpacing, _secondHorizontalSpacingValue, s.HorizontalSpacingFor(secondBar: true));

                _mainLayout = s.LayoutFor(secondBar: false).Clone();
                _secondLayout = s.LayoutFor(secondBar: true).Clone();
                _secondOwnLayout = s.SecondBarLayout != null;
                ShowLayoutOf(_layoutBar.SelectedIndex == 1 && s.ShowSecondBar ? 1 : 0);

                _interval.SelectedIndex = Math.Max(0, Array.IndexOf(AppSettings.AllowedIntervalsMs, s.UpdateIntervalMs));
                _psuWatts.Value = Math.Clamp(s.PsuWatts, AppSettings.MinPsuWatts, AppSettings.MaxPsuWatts);
                _fahrenheit.Checked = s.UseFahrenheit;
                _ramAsGigabytes.Checked = s.RamAsGigabytes;
                _vramAsGigabytes.Checked = s.VramAsGigabytes;
                _circleGraphs.Checked = s.LiveGraphsAsCircles;
                _barLook.SelectedIndex = Math.Max(0, Array.IndexOf(BarLooks.All, s.BarLook));
                UpdateStackedNote();
                _longDiskNetLabels.Checked = s.LongDiskNetworkLabels;
                _decimalComma.Checked = s.DecimalComma;
                _fpsIdleRefreshRate.Checked = s.FpsIdleRefreshRate;
                _valueColors.SelectedIndex = Math.Max(0, Array.IndexOf(ColorModeItems, s.ValueColors));
                _flowColors.SelectedIndex = Math.Max(0, Array.IndexOf(FlowModeItems, s.FlowColors));
                _highAlert.Checked = s.HighAlert;
                _customIconColors.Checked = s.CustomIconColors;
                UpdateColourSwatches();
                UpdateColourState();
                _modeToggle.Light = s.LightMode;
                _themePicker.Selected = s.AppTheme;
                _lockPosition.Checked = s.LockPosition;
                _secondBar.Checked = s.ShowSecondBar;
                _clickThrough.Checked = s.ClickThrough;
                _readGpuSensors.Checked = s.ReadGpuSensors;

                UpdateColorButtonState();
                UpdateColorSwatch();
                UpdateLockPositionState();
                UpdateSecondBarState();
                UpdateGpuSectionState();
                UpdateRowSpacingState();
            }
            finally
            {
                _loading = false;
            }

            if (apply)
                Apply();
        }

        private void SetStartupCheck(bool enabled)
        {
            _syncingStartup = true;
            try
            {
                _startWithWindows.Checked = enabled;
            }
            finally
            {
                _syncingStartup = false;
            }
        }

        // Written straight to the registry rather than through Apply(): it is not part of
        // AppSettings, so there is nothing to preview and nothing for the bar to save.
        private void ToggleStartWithWindows(object? sender, EventArgs e)
        {
            if (_syncingStartup)
                return;

            if (StartupRegistration.TrySetEnabled(_startWithWindows.Checked))
                return;

            // Re-read rather than flip back: if the change went half-way, the box should show
            // what Windows will actually do at the next sign-in.
            SetStartupCheck(StartupRegistration.IsEnabled());
            MessageBox.Show(this, "Could not change the Windows startup setting — see app.log for details.",
                AppIdentity.DisplayName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private void UpdateColorButtonState()
        {
            _color.Enabled = _theme.SelectedIndex >= 0 &&
                string.Equals(ThemeItems[_theme.SelectedIndex], ThemeNames.Custom, StringComparison.Ordinal);
        }

        // The swatch button shows the Custom background colour as it is stored.
        private void UpdateColorSwatch()
        {
            _color.Swatch = Color.FromArgb(255,
                Color.FromArgb(ColorCodec.ParseOrDefault(_working.BackgroundColor, unchecked((int)0xFF191919))));
        }

        // A bar that ignores the mouse cannot be dragged anyway, so the lock is greyed out —
        // but keeps its value, which is back in effect once click-through is turned off.
        private void UpdateLockPositionState() => _lockPosition.Enabled = !_clickThrough.Checked;

        // Without the second bar its two settings (spacing, bars or numbers) have nothing to act
        // on: greyed out and not changeable, but they keep their values for when it is back.
        private void UpdateSecondBarState()
        {
            bool on = _secondBar.Checked;
            _secondHorizontalSpacing.Enabled = on;
            _secondHorizontalSpacingValue.Enabled = on;
            _barTwoStyle.Enabled = on;
            foreach (Label caption in _barTwoCaptions)
                caption.Enabled = on;
        }

        // Without the card's sensors the GPU and VRAM tiles have nothing to show: the editor
        // draws them dimmed (TileAvailable), where they stay for when the sensors are back.
        private void UpdateGpuSectionState() => _layoutEditor.Invalidate();

        // The spacing only means something once a tile is on a bottom row; until then the
        // slider is greyed out, keeping its value.
        private void UpdateRowSpacingState()
        {
            bool any = _mainLayout.Bottom.Count > 0 || (_secondBar.Checked && _secondLayout.Bottom.Count > 0);
            _rowSpacingLabel.Enabled = any;
            _rowSpacing.Enabled = any;
            _rowSpacingValue.Enabled = any;
        }

        // --- The Colours column: how the values on the bar are coloured ---

        // The four modes, in the order of the choices on screen.
        private static readonly string[] ColorModeItems =
        {
            ValueColorModes.Dynamic, ValueColorModes.Theme, ValueColorModes.DynamicCustom
        };

        private readonly ChoiceGroup _valueColors = new(
            "Dynamic (default)", "Dynamic with app's theme", "Dynamic with my colours")
        { Vertical = true };

        // Disk and network have a choice of their own, in the order on screen.
        private static readonly string[] FlowModeItems =
        {
            FlowColorModes.Theme, FlowColorModes.Classic, FlowColorModes.Custom
        };

        private readonly ChoiceGroup _flowColors = new("App's theme (default)", "Classic", "My colours")
        { Vertical = true };
        private readonly List<(ModernButton Swatch, Label Caption, FlowKind Kind)> _flowSwatches = new();
        // "High always in [colour]": the exception on top of whichever mode is chosen.
        private readonly ModernCheckBox _highAlert = new();
        private readonly ModernButton _highAlertSwatch = new();
        // The swatches of "my colours" (low, medium, high) and of "per value", each with the
        // caption next to it - greyed out together unless their mode is the chosen one.
        private readonly List<(ModernButton Swatch, Label Caption)> _loadSwatches = new();

        private void BuildColoursGroup()
        {
            var card = new Card { Text = "Colours", Bounds = new Rectangle(784, 10, 250, 362) };

            // The three modes, each with its colours directly under it (the owner's layout,
            // 1.0.3; no headings - the choice above them says what they are). The group goes to
            // the back, so the swatches in its gaps stay on top. "Fixed colour per value" was a
            // fourth mode until 1.1.0, when the owner dropped it to make room.
            _valueColors.RowTops = new[] { 0, 52, 104 };
            _valueColors.Bounds = new Rectangle(14, 28, 226, 130);
            _valueColors.SelectedIndexChanged += (s, e) => { UpdateColourState(); Apply(); };
            _toolTip.SetToolTip(_valueColors,
                "How the numbers on the bar are coloured.\n" +
                "Dynamic: by load - green, yellow, red.\n" +
                "Dynamic with app's theme: by load - teal, blue, violet.\n" +
                "Dynamic with my colours: by load, in the three colours below.");
            card.Controls.Add(_valueColors);

            // The two modes whose colours are given show them too - samples, not buttons:
            // green / yellow / red under "Dynamic", the theme's three under "Dynamic with app's
            // theme" (this window is opened afresh when the theme changes, so they are current).
            Color[] dynamicColours = { SampleColour(BarTheme.Green), SampleColour(BarTheme.Yellow), SampleColour(BarTheme.Red) };
            Color[] themeColours = { BarTheme.FlowIn.Color, BarTheme.FlowMid.Color, BarTheme.FlowOut.Color };
            string[] levelNames = { "Low", "Medium", "High" };
            for (int i = 0; i < levelNames.Length; i++)
            {
                int x = i == 0 ? 14 : i == 1 ? 84 : 172;
                AddColourSample(card, levelNames[i], dynamicColours[i], x, 56);
                AddColourSample(card, levelNames[i], themeColours[i], x, 108);
            }

            // "My colours": one for each load level, under "Dynamic with my colours".
            string[] levels = { "Low", "Medium", "High" };
            for (int i = 0; i < levels.Length; i++)
            {
                int level = i;
                var (swatch, caption) = AddColourRow(card, levels[i], i == 0 ? 14 : i == 1 ? 84 : 172, 160);
                swatch.Click += (s, e) => PickColour(levels[level] + " load", GetLoadColour(level), level == 0 ? AppSettings.DefaultLowColor : level == 1 ? AppSettings.DefaultMediumColor : AppSettings.DefaultHighColor, picked => SetLoadColour(level, picked));
                _loadSwatches.Add((swatch, caption));
            }


            // The exception: whatever the mode, a value in its high state takes this colour.
            _highAlert.Text = "High always in";
            _highAlert.AutoSize = true;
            _highAlert.Location = new Point(14, 190);
            _highAlert.CheckedChanged += (s, e) => { UpdateColourState(); Apply(); };
            _toolTip.SetToolTip(_highAlert,
                "Whatever is chosen above, show a value in its HIGH state in this colour:\n" +
                "80 °C and up, 80 % load and up (RAM 90 %), power near the supply's limit,\n" +
                "60 FPS or less. Click the colour to change it.");
            card.Controls.Add(_highAlert);
            _highAlertSwatch.Bounds = new Rectangle(130, 190, 30, 20);
            _highAlertSwatch.Swatch = Color.Red;
            _highAlertSwatch.Click += (s, e) => PickColour("high values", _working.HighAlertColor, AppSettings.DefaultHighAlertColor, picked => _working.HighAlertColor = picked);
            card.Controls.Add(_highAlertSwatch);

            // Disk and network: the app theme's two colours, the classic pairs, or four of your own.
            AddColourHeading(card, "Disk & Network", 216);
            _flowColors.Bounds = new Rectangle(14, 234, 226, 72);
            _flowColors.SelectedIndexChanged += (s, e) => { UpdateColourState(); Apply(); };
            _toolTip.SetToolTip(_flowColors,
                "How disk and network are coloured on the bar.\n" +
                "App's theme: the theme's two colours - one for read / download, one for write / upload.\n" +
                "Classic: disk purple and pink, network orange and cyan.\n" +
                "My colours: the four colours below.");
            card.Controls.Add(_flowColors);
            (string Text, FlowKind Kind)[] flows =
            {
                ("Disk read", FlowKind.DiskRead), ("Disk write", FlowKind.DiskWrite),
                ("Net down", FlowKind.NetDown), ("Net up", FlowKind.NetUp)
            };
            for (int i = 0; i < flows.Length; i++)
            {
                FlowKind kind = flows[i].Kind;
                var (swatch, caption) = AddColourRow(card, flows[i].Text, i % 2 == 0 ? 14 : 130, 310 + 22 * (i / 2));
                swatch.Click += (s, e) => PickColour(flows[Array.FindIndex(flows, f => f.Kind == kind)].Text, _working.FlowColor(kind), AppSettings.ClassicFlowColor(kind), picked => _working.SetFlowColor(kind, picked));
                _flowSwatches.Add((swatch, caption, kind));
            }
            // Behind the swatches that sit in its gaps.
            _valueColors.SendToBack();
            Controls.Add(card);
        }

        // The icons of the "Icons" look: the label colour, or one colour each. A box of its own
        // under Colours, where "Fixed colour per value" used to take the room.
        private readonly ModernCheckBox _customIconColors = new();
        private readonly List<(ModernButton Swatch, Label Caption, string Id)> _iconSwatches = new();

        private void BuildIconColoursGroup()
        {
            var card = new Card { Text = AppSettings.IconColoursCard, Bounds = new Rectangle(784, 380, 250, 172) };

            _customIconColors.Text = "My icon colours";
            _customIconColors.AutoSize = true;
            _customIconColors.Location = new Point(14, 32);
            _customIconColors.CheckedChanged += (s, e) => { UpdateColourState(); Apply(); };
            _toolTip.SetToolTip(_customIconColors,
                "For the Icons look (Layout, Look): give every icon a colour of its own.\n" +
                "Off: the icons take the colour of the labels.");
            card.Controls.Add(_customIconColors);

            for (int i = 0; i < AppSettings.IconColorItems.Length; i++)
            {
                string id = AppSettings.IconColorItems[i];
                var (swatch, caption) = AddColourRow(card, LayoutEditor.LabelOf(id), i % 2 == 0 ? 14 : 130, 62 + 27 * (i / 2));
                swatch.Click += (s, e) => PickColour(LayoutEditor.LabelOf(id) + " icon", _working.IconColor(id), AppSettings.DefaultIconColor(id), picked => _working.IconColors[id] = picked);
                _iconSwatches.Add((swatch, caption, id));
            }
            Controls.Add(card);
        }

        private static Label AddColourHeading(Card card, string text, int y)
        {
            var heading = new Label { Text = text, AutoSize = true, Location = new Point(12, y), Font = UiPalette.ButtonFont, UseMnemonic = false };
            card.Controls.Add(heading);
            return heading;
        }

        private static Color SampleColour(Brush brush) => (brush as SolidBrush)?.Color ?? Color.Gray;

        // A colour that is shown, not picked: a flat sample and its caption.
        private static void AddColourSample(Card card, string text, Color colour, int x, int y)
        {
            card.Controls.Add(new ColourChip { Bounds = new Rectangle(x, y, 30, 20), Colour = colour });
            card.Controls.Add(new Label
            {
                Text = text, AutoSize = true, Location = new Point(x + 36, y + 2), ForeColor = UiPalette.Current.TextDim
            });
        }

        private static (ModernButton Swatch, Label Caption) AddColourRow(Card card, string text, int x, int y)
        {
            var swatch = new ModernButton { Bounds = new Rectangle(x, y, 30, 20), Swatch = Color.Gray };
            var caption = new Label { Text = text, AutoSize = true, Location = new Point(x + 36, y + 2) };
            card.Controls.Add(swatch);
            card.Controls.Add(caption);
            return (swatch, caption);
        }

        private string GetLoadColour(int level) =>
            level == 0 ? _working.LowColor : level == 1 ? _working.MediumColor : _working.HighColor;

        private void SetLoadColour(int level, string color)
        {
            if (level == 0) _working.LowColor = color;
            else if (level == 1) _working.MediumColor = color;
            else _working.HighColor = color;
        }

        // The app's own colour picker for one swatch; on OK the colour is stored (with its
        // transparency), remembered among the recent ones, shown and applied. 'what' names
        // the thing being coloured in the picker's title; 'fallback' is what its Default
        // button puts back.
        private void PickColour(string what, string current, string? fallback, Action<string> store, bool allowAlpha = true)
        {
            using var picker = new ColourPicker(what, current, fallback, allowAlpha, _working.RecentColors);
            if (picker.ShowDialog(this) != DialogResult.OK)
                return;

            string picked = picker.Picked;
            store(picked);
            _working.RecentColors.RemoveAll(c => string.Equals(c, picked, StringComparison.OrdinalIgnoreCase));
            _working.RecentColors.Insert(0, picked);
            if (_working.RecentColors.Count > AppSettings.MaxRecentColors)
                _working.RecentColors.RemoveRange(AppSettings.MaxRecentColors, _working.RecentColors.Count - AppSettings.MaxRecentColors);
            UpdateColourSwatches();
            UpdateColorSwatch();
            Apply();
        }

        private static Color SwatchColour(string hex) =>
            Color.FromArgb(255, Color.FromArgb(ColorCodec.ParseOrDefault(hex, unchecked((int)0xFFE6E6E6))));

        private void UpdateColourSwatches()
        {
            for (int i = 0; i < _loadSwatches.Count; i++)
                _loadSwatches[i].Swatch.Swatch = SwatchColour(GetLoadColour(i));
            foreach (var (swatch, _, kind) in _flowSwatches)
                swatch.Swatch = SwatchColour(_working.FlowColor(kind));
            _highAlertSwatch.Swatch = SwatchColour(_working.HighAlertColor);
            foreach (var (swatch, _, id) in _iconSwatches)
                swatch.Swatch = SwatchColour(_working.IconColor(id));
        }

        // Only the colours of the chosen mode can be changed; the others are greyed out but keep
        // their values.
        private void UpdateColourState()
        {
            string mode = _valueColors.SelectedIndex >= 0 ? ColorModeItems[_valueColors.SelectedIndex] : ValueColorModes.Dynamic;
            bool byLoad = mode == ValueColorModes.DynamicCustom;
            foreach (var (swatch, caption) in _loadSwatches) { swatch.Enabled = byLoad; caption.Enabled = byLoad; }
            _highAlertSwatch.Enabled = _highAlert.Checked;
            bool ownFlow = _flowColors.SelectedIndex >= 0 && FlowModeItems[_flowColors.SelectedIndex] == FlowColorModes.Custom;
            foreach (var (swatch, caption, _) in _flowSwatches) { swatch.Enabled = ownFlow; caption.Enabled = ownFlow; }
            foreach (var (swatch, caption, _) in _iconSwatches) { swatch.Enabled = _customIconColors.Checked; caption.Enabled = _customIconColors.Checked; }
        }

        private void PickBackgroundColor(object? sender, EventArgs e)
        {
            // The bar background is opaque — transparency is controlled by its own slider.
            PickColour("bar background", _working.BackgroundColor, "#FF191919",
                picked => _working.BackgroundColor = picked, allowAlpha: false);
        }

        /// <summary>Collects settings from the controls and hands them to the bar to apply at once.</summary>
        private void Apply()
        {
            if (_loading)
                return;

            var s = _working.Clone();
            s.Opacity = _opacity.Value / 100.0;
            s.BackgroundOpacity = _backgroundOpacity.Value / 100.0;
            s.Theme = _theme.SelectedIndex >= 0 ? ThemeItems[_theme.SelectedIndex] : ThemeNames.Dark;
            s.FontScale = _fontScale.Value / 100.0;
            // The layouts as dragged; the Show* / *OnSecondRow flags follow the main bar's.
            s.Layout = _mainLayout.Clone();
            s.SecondBarLayout = _secondOwnLayout ? _secondLayout.Clone() : null;
            s.Layout.WriteFlags(s);
            if (_columns.Count > 0)
                s.CollapsedCards = CollapsedCardTitles();
            s.RowSpacing = _rowSpacing.Value / 100.0;
            s.DiskAsNumbers = s.NetworkAsNumbers = _barOneStyle.SelectedIndex == 1;
            s.SecondBarDiskAsNumbers = s.SecondBarNetworkAsNumbers = _barTwoStyle.SelectedIndex == 1;
            s.HorizontalSpacing = SpacingPercent(_horizontalSpacing) / 100.0;
            s.SecondBarHorizontalSpacing = SpacingPercent(_secondHorizontalSpacing) / 100.0;
            int chosenInterval = _interval.SelectedIndex;
            s.UpdateIntervalMs = chosenInterval >= 0
                ? AppSettings.AllowedIntervalsMs[chosenInterval]
                : AppSettings.DefaultIntervalMs;
            s.PsuWatts = (int)_psuWatts.Value;
            s.UseFahrenheit = _fahrenheit.Checked;
            s.RamAsGigabytes = _ramAsGigabytes.Checked;
            s.VramAsGigabytes = _vramAsGigabytes.Checked;
            s.LiveGraphsAsCircles = _circleGraphs.Checked;
            s.BarLook = _barLook.SelectedIndex >= 0 ? BarLooks.All[_barLook.SelectedIndex] : BarLooks.Classic;
            s.LongDiskNetworkLabels = _longDiskNetLabels.Checked;
            s.DecimalComma = _decimalComma.Checked;
            s.FpsIdleRefreshRate = _fpsIdleRefreshRate.Checked;
            s.ValueColors = _valueColors.SelectedIndex >= 0 ? ColorModeItems[_valueColors.SelectedIndex] : ValueColorModes.Dynamic;
            s.HighAlert = _highAlert.Checked;
            s.CustomIconColors = _customIconColors.Checked;
            s.FlowColors = _flowColors.SelectedIndex >= 0 ? FlowModeItems[_flowColors.SelectedIndex] : FlowColorModes.Theme;
            s.LightMode = _modeToggle.Light;
            s.AppTheme = _themePicker.Selected;
            s.LockPosition = _lockPosition.Checked;
            s.ShowSecondBar = _secondBar.Checked;
            s.ClickThrough = _clickThrough.Checked;
            s.ReadGpuSensors = _readGpuSensors.Checked;

            _working = s;
            _owner.ApplySettings(s);
        }
    }
}
