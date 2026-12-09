using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace QingRunEyeCare
{
    internal static class UiPalette
    {
        internal static readonly Color Background = Color.FromArgb(244, 246, 241);
        internal static readonly Color Surface = Color.FromArgb(255, 255, 253);
        internal static readonly Color SurfaceHover = Color.FromArgb(248, 251, 246);
        internal static readonly Color SurfaceSelected = Color.FromArgb(235, 244, 232);
        internal static readonly Color Border = Color.FromArgb(218, 226, 215);
        internal static readonly Color BorderStrong = Color.FromArgb(188, 204, 185);
        internal static readonly Color Primary = Color.FromArgb(47, 93, 70);
        internal static readonly Color PrimaryHover = Color.FromArgb(38, 79, 59);
        internal static readonly Color PrimarySoft = Color.FromArgb(225, 237, 222);
        internal static readonly Color Text = Color.FromArgb(31, 42, 36);
        internal static readonly Color Muted = Color.FromArgb(100, 114, 105);
        internal static readonly Color Warning = Color.FromArgb(154, 92, 45);

        internal static GraphicsPath RoundedRect(Rectangle bounds, int radius)
        {
            int diameter = radius * 2;
            GraphicsPath path = new GraphicsPath();
            if (bounds.Width <= diameter || bounds.Height <= diameter)
            {
                path.AddRectangle(bounds);
                return path;
            }

            Rectangle arc = new Rectangle(bounds.Location, new Size(diameter, diameter));
            path.AddArc(arc, 180, 90);
            arc.X = bounds.Right - diameter;
            path.AddArc(arc, 270, 90);
            arc.Y = bounds.Bottom - diameter;
            path.AddArc(arc, 0, 90);
            arc.X = bounds.Left;
            path.AddArc(arc, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    internal sealed class BrandMark : Control
    {
        internal BrandMark()
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer,
                true);
            Size = new Size(48, 48);
            TabStop = false;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Rectangle outer = new Rectangle(1, 1, Width - 3, Height - 3);
            using (GraphicsPath path = UiPalette.RoundedRect(outer, 13))
            using (SolidBrush fill = new SolidBrush(UiPalette.Primary))
            {
                g.FillPath(fill, path);
            }

            using (Pen screenPen = new Pen(Color.FromArgb(240, 248, 239), 2.3f))
            {
                Rectangle screen = new Rectangle(13, 15, 22, 15);
                using (GraphicsPath screenPath = UiPalette.RoundedRect(screen, 3))
                {
                    g.DrawPath(screenPen, screenPath);
                }
                g.DrawLine(screenPen, 20, 35, 28, 35);
                g.DrawLine(screenPen, 24, 30, 24, 35);
            }

            using (GraphicsPath leaf = new GraphicsPath())
            using (SolidBrush fill = new SolidBrush(Color.FromArgb(173, 213, 158)))
            {
                leaf.AddBezier(24, 25, 27, 19, 32, 19, 34, 20);
                leaf.AddBezier(34, 20, 34, 25, 29, 27, 24, 25);
                leaf.CloseFigure();
                g.FillPath(fill, leaf);
            }
        }
    }

    internal sealed class StatusBadge : Control
    {
        private string _stateText = "未启用";
        private bool _active;

        internal StatusBadge()
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            Height = 30;
            Width = 112;
            TabStop = false;
        }

        internal void SetState(string text, bool active)
        {
            _stateText = text;
            _active = active;
            using (Graphics g = CreateGraphics())
            {
                SizeF measured = g.MeasureString(text, Font);
                Width = Math.Max(88, (int)Math.Ceiling(measured.Width) + 34);
            }
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Rectangle bounds = new Rectangle(0, 0, Width - 1, Height - 1);
            Color fill = _active ? UiPalette.PrimarySoft : Color.FromArgb(238, 241, 236);
            Color border = _active ? Color.FromArgb(190, 211, 184) : UiPalette.Border;
            Color text = _active ? UiPalette.Primary : UiPalette.Muted;

            using (GraphicsPath path = UiPalette.RoundedRect(bounds, 14))
            using (SolidBrush brush = new SolidBrush(fill))
            using (Pen pen = new Pen(border))
            {
                g.FillPath(brush, path);
                g.DrawPath(pen, path);
            }

            int dotX = 11;
            int dotY = Height / 2 - 3;
            using (SolidBrush dot = new SolidBrush(_active ? UiPalette.Primary : Color.FromArgb(155, 165, 158)))
            {
                g.FillEllipse(dot, dotX, dotY, 7, 7);
            }

            TextRenderer.DrawText(
                g,
                _stateText,
                Font,
                new Rectangle(24, 0, Width - 29, Height),
                text,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        }
    }

    internal sealed class ThemeCard : Control
    {
        private bool _hover;
        private bool _selected;
        private ThemePreset _preset;

        internal event EventHandler ThemeSelected;

        internal ThemePreset Preset
        {
            get { return _preset; }
        }

        internal bool Selected
        {
            get { return _selected; }
            set
            {
                if (_selected != value)
                {
                    _selected = value;
                    AccessibleDescription = value ? "已选择" : "未选择";
                    Invalidate();
                }
            }
        }

        internal ThemeCard(ThemePreset preset)
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            _preset = preset;
            Cursor = Cursors.Hand;
            TabStop = true;
            AccessibleRole = AccessibleRole.PushButton;
            MinimumSize = new Size(130, 54);
            Margin = new Padding(5);
            UpdateAccessibleName();
        }

        internal void SetPreset(ThemePreset preset)
        {
            _preset = preset;
            UpdateAccessibleName();
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            Rectangle bounds = new Rectangle(0, 0, Width - 1, Height - 1);
            Color fill = _selected
                ? UiPalette.SurfaceSelected
                : (_hover ? UiPalette.SurfaceHover : UiPalette.Surface);
            Color border = _selected ? UiPalette.Primary : UiPalette.Border;

            using (GraphicsPath path = UiPalette.RoundedRect(bounds, 9))
            using (SolidBrush brush = new SolidBrush(fill))
            using (Pen pen = new Pen(border, _selected ? 2f : 1f))
            {
                g.FillPath(brush, path);
                g.DrawPath(pen, path);
            }

            int swatchSize = 34;
            int swatchX = 13;
            int swatchY = (Height - swatchSize) / 2;
            using (SolidBrush swatch = new SolidBrush(_preset.Tint))
            using (Pen swatchBorder = new Pen(Color.FromArgb(160, 177, 157)))
            {
                g.FillEllipse(swatch, swatchX, swatchY, swatchSize, swatchSize);
                g.DrawEllipse(swatchBorder, swatchX, swatchY, swatchSize, swatchSize);
            }

            using (SolidBrush shine = new SolidBrush(Color.FromArgb(120, Color.White)))
            {
                g.FillEllipse(shine, swatchX + 7, swatchY + 5, 9, 7);
            }

            int textLeft = swatchX + swatchSize + 11;
            int textWidth = Math.Max(20, Width - textLeft - 12);
            using (Font titleFont = new Font("Microsoft YaHei UI", 9.3f, FontStyle.Bold))
            using (Font detailFont = new Font("Microsoft YaHei UI", 7.8f, FontStyle.Regular))
            {
                TextRenderer.DrawText(
                    g,
                    _preset.Name,
                    titleFont,
                    new Rectangle(textLeft, 9, textWidth, 21),
                    UiPalette.Text,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

                string detail = _preset.Hex + "  " + _preset.Detail;
                TextRenderer.DrawText(
                    g,
                    detail,
                    detailFont,
                    new Rectangle(textLeft, 31, textWidth, 18),
                    UiPalette.Muted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }

            if (_selected)
            {
                Rectangle check = new Rectangle(Width - 24, 9, 15, 15);
                using (SolidBrush checkBrush = new SolidBrush(UiPalette.Primary))
                {
                    g.FillEllipse(checkBrush, check);
                }
                using (Pen checkPen = new Pen(Color.White, 1.7f))
                {
                    checkPen.StartCap = LineCap.Round;
                    checkPen.EndCap = LineCap.Round;
                    g.DrawLines(
                        checkPen,
                        new Point[]
                        {
                            new Point(check.Left + 4, check.Top + 7),
                            new Point(check.Left + 7, check.Top + 10),
                            new Point(check.Left + 12, check.Top + 4)
                        });
                }
            }

            if (Focused)
            {
                Rectangle focus = new Rectangle(3, 3, Width - 7, Height - 7);
                using (GraphicsPath path = UiPalette.RoundedRect(focus, 7))
                using (Pen pen = new Pen(Color.FromArgb(130, UiPalette.Primary), 1f))
                {
                    pen.DashStyle = DashStyle.Dot;
                    g.DrawPath(pen, path);
                }
            }
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hover = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                Focus();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left && ClientRectangle.Contains(e.Location))
            {
                OnThemeSelected(EventArgs.Empty);
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
            {
                OnThemeSelected(EventArgs.Empty);
                e.Handled = true;
            }
        }

        protected override void OnGotFocus(EventArgs e)
        {
            Invalidate();
            base.OnGotFocus(e);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            Invalidate();
            base.OnLostFocus(e);
        }

        private void OnThemeSelected(EventArgs e)
        {
            EventHandler handler = ThemeSelected;
            if (handler != null)
            {
                handler(this, e);
            }
        }

        private void UpdateAccessibleName()
        {
            AccessibleName = _preset == null ? "配色" : "配色 " + _preset.Name;
        }
    }

    internal sealed class ActionButton : Control
    {
        private bool _hover;
        private bool _pressed;
        private bool _primary;
        private string _iconKind;

        internal ActionButton(bool primary, string text, string iconKind)
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            _primary = primary;
            _iconKind = iconKind;
            Text = text;
            Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold);
            Cursor = Cursors.Hand;
            TabStop = true;
            AccessibleRole = AccessibleRole.PushButton;
            AccessibleName = text;
            Height = 46;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Rectangle bounds = new Rectangle(0, 0, Width - 1, Height - 1);
            Color fill;
            Color border;
            Color foreground;
            if (!Enabled)
            {
                fill = Color.FromArgb(238, 241, 236);
                border = UiPalette.Border;
                foreground = Color.FromArgb(151, 160, 153);
            }
            else if (_primary)
            {
                fill = _pressed
                    ? Color.FromArgb(31, 69, 51)
                    : (_hover ? UiPalette.PrimaryHover : UiPalette.Primary);
                border = fill;
                foreground = Color.White;
            }
            else
            {
                fill = _pressed
                    ? Color.FromArgb(232, 237, 230)
                    : (_hover ? Color.FromArgb(246, 249, 244) : UiPalette.Surface);
                border = _hover ? UiPalette.BorderStrong : UiPalette.Border;
                foreground = UiPalette.Text;
            }

            using (GraphicsPath path = UiPalette.RoundedRect(bounds, 9))
            using (SolidBrush brush = new SolidBrush(fill))
            using (Pen pen = new Pen(border))
            {
                g.FillPath(brush, path);
                g.DrawPath(pen, path);
            }

            int iconWidth = string.IsNullOrEmpty(_iconKind) ? 0 : 22;
            Size textSize = TextRenderer.MeasureText(Text, Font);
            int contentWidth = textSize.Width + iconWidth;
            int start = Math.Max(12, (Width - contentWidth) / 2);
            int middle = Height / 2;

            if (_iconKind == "restore")
            {
                DrawRestoreIcon(g, start, middle - 8, foreground);
            }
            else if (_iconKind == "apply")
            {
                DrawApplyIcon(g, start, middle - 8, foreground);
            }

            TextRenderer.DrawText(
                g,
                Text,
                Font,
                new Rectangle(start + iconWidth, 0, Width - start - iconWidth - 8, Height),
                foreground,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            if (Focused)
            {
                Rectangle focus = new Rectangle(3, 3, Width - 7, Height - 7);
                using (GraphicsPath path = UiPalette.RoundedRect(focus, 7))
                using (Pen pen = new Pen(_primary ? Color.FromArgb(180, Color.White) : UiPalette.Primary, 1f))
                {
                    pen.DashStyle = DashStyle.Dot;
                    g.DrawPath(pen, path);
                }
            }
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hover = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = false;
            _pressed = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                _pressed = true;
                Focus();
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_pressed && e.Button == MouseButtons.Left && ClientRectangle.Contains(e.Location))
            {
                _pressed = false;
                Invalidate();
                OnClick(EventArgs.Empty);
            }
            else
            {
                _pressed = false;
                Invalidate();
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
            {
                OnClick(EventArgs.Empty);
                e.Handled = true;
            }
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            Invalidate();
            base.OnEnabledChanged(e);
        }

        private static void DrawRestoreIcon(Graphics g, int x, int y, Color color)
        {
            using (Pen pen = new Pen(color, 1.8f))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                g.DrawArc(pen, x + 1, y + 1, 14, 14, 35, 280);
                g.DrawLine(pen, x + 2, y + 2, x + 2, y + 7);
                g.DrawLine(pen, x + 2, y + 2, x + 7, y + 2);
            }
        }

        private static void DrawApplyIcon(Graphics g, int x, int y, Color color)
        {
            using (Pen pen = new Pen(color, 1.9f))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                g.DrawLines(
                    pen,
                    new Point[]
                    {
                        new Point(x + 2, y + 8),
                        new Point(x + 7, y + 13),
                        new Point(x + 16, y + 3)
                    });
            }
        }
    }
}
