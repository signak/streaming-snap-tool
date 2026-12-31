using System.Drawing.Drawing2D;

internal static class SnapUi
{
    internal static Icon AppIcon { get; } = LoadIcon();
    private static bool Contrast => SystemInformation.HighContrast;
    private static Color PageColor => Contrast ? SystemColors.Window : Color.FromArgb(245, 246, 250);
    private static Color CardColor => Contrast ? SystemColors.Window : Color.White;
    private static Color FooterColor => Contrast ? SystemColors.Window : Color.FromArgb(238, 241, 247);
    private static Color InfoColor => Contrast ? SystemColors.Window : Color.FromArgb(238, 245, 252);
    private static Color Line => Contrast ? SystemColors.WindowText : Color.FromArgb(220, 224, 232);
    private static Color TextColor => Contrast ? SystemColors.WindowText : Color.FromArgb(27, 27, 31);
    private static Color Secondary => Contrast ? SystemColors.WindowText : Color.FromArgb(76, 83, 96);
    private static Color Accent => Contrast ? SystemColors.Highlight : Color.FromArgb(0, 95, 184);
    private static readonly Font Body = new("Segoe UI Variable Text", 9);
    private static readonly Font Caption = new("Segoe UI Variable Text", 8.5f);
    private static readonly Font Heading = new("Segoe UI Variable Display", 17, FontStyle.Bold);
    private static readonly Font Section = new("Segoe UI Variable Text", 10.5f, FontStyle.Bold);
    private static readonly Font GlyphFont = new("Segoe Fluent Icons", 11.5f);
    private static readonly Font CodeFont = new("Consolas", 9);

    private static Icon LoadIcon()
    {
        using var stream = typeof(SnapUi).Assembly.GetManifestResourceStream("StreamSnap.ico")!;
        using var icon = new Icon(stream);
        return (Icon)icon.Clone();
    }

    internal static void Window(Form form, string title, Size size)
    {
        form.Text = title;
        form.Icon = AppIcon;
        form.AutoScaleDimensions = new SizeF(96, 96);
        form.AutoScaleMode = AutoScaleMode.Dpi;
        form.StartPosition = FormStartPosition.CenterScreen;
        form.ClientSize = size;
        form.MinimumSize = new Size(620, 330);
        form.BackColor = PageColor;
        form.ForeColor = TextColor;
        form.Font = Body;
    }

    internal static TableLayoutPanel Page(Form form, Control footer)
    {
        var frame = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = Padding.Empty };
        frame.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        frame.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        frame.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var viewport = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Margin = Padding.Empty };
        var page = Stack();
        page.Padding = new Padding(24, 20, 24, 16);
        viewport.Controls.Add(page);
        frame.Controls.Add(viewport, 0, 0);
        frame.Controls.Add(footer, 0, 1);
        form.Controls.Add(frame);
        return page;
    }

    internal static Label Label(string text, bool heading = false, bool section = false, bool secondary = false) => new()
    {
        Text = text, AutoSize = true, Dock = DockStyle.Top,
        Margin = new Padding(0, 0, 0, heading ? 5 : 3),
        ForeColor = secondary ? Secondary : TextColor,
        Font = heading ? Heading : section ? Section : secondary ? Caption : Body
    };

    internal static void Status(Label label, string text, bool critical)
    {
        var color = critical && !Contrast ? Color.FromArgb(179, 26, 34) : TextColor;
        if (label.ForeColor != color) label.ForeColor = color;
        if (label.Text != text) label.Text = text;
    }

    internal static Label KeyBadge() => new()
    {
        AutoSize = true, Anchor = AnchorStyles.None, Padding = new Padding(8, 3, 8, 3),
        Margin = new Padding(0, 3, 6, 3), BorderStyle = BorderStyle.FixedSingle,
        BackColor = PageColor, ForeColor = TextColor, Font = Body, AccessibleName = "現在の撮影キー"
    };

    internal static void Field(TextBox input, bool code = false)
    {
        input.Font = code ? CodeFont : Body;
        input.BorderStyle = BorderStyle.FixedSingle;
        input.BackColor = PageColor;
        input.ForeColor = TextColor;
        input.Dock = DockStyle.Top;
        input.Margin = new Padding(0, 6, 8, 3);
    }

    internal static Button Button(string text, bool primary = false)
    {
        var button = new Button
        {
            Text = text, AutoSize = true, MinimumSize = new Size(80, 33),
            Padding = new Padding(8, 2, 8, 2), Margin = new Padding(6, 3, 0, 3)
        };
        if (!Contrast)
        {
            button.BackColor = primary ? Accent : CardColor;
            button.ForeColor = primary ? Color.White : TextColor;
            button.UseVisualStyleBackColor = false;
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderColor = primary ? Color.FromArgb(0, 77, 148) : Color.FromArgb(180, 188, 202);
            button.FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(0, 80, 155) : Color.FromArgb(235, 240, 248);
            button.FlatAppearance.MouseDownBackColor = primary ? Color.FromArgb(0, 66, 130) : Color.FromArgb(224, 232, 245);
            if (primary)
                button.EnabledChanged += (_, _) =>
                {
                    button.BackColor = button.Enabled ? Accent : FooterColor;
                    button.FlatAppearance.BorderColor = button.Enabled ? Color.FromArgb(0, 77, 148) : Line;
                };
        }
        return button;
    }

    internal static TableLayoutPanel Card(string icon, string title, string detail, Control? right = null, params Control[] body)
    {
        var card = new Surface(CardColor, Line)
        {
            Padding = new Padding(14, 12, 14, 12), Margin = new Padding(0, 9, 0, 0),
            Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 3
        };
        card.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        card.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        card.Controls.Add(Glyph(icon, Secondary), 0, 0);
        var labels = Stack(Label(title, section: true), Label(detail, secondary: true));
        card.Controls.Add(labels, 1, 0);
        if (right is not null) card.Controls.Add(right, 2, 0);
        for (int i = 0; i < body.Length; i++)
        {
            card.Controls.Add(body[i], 1, i + 1);
            card.SetColumnSpan(body[i], 2);
        }
        return card;
    }

    internal static TableLayoutPanel Info(Label status)
    {
        var bar = new Surface(InfoColor, Line)
        {
            Padding = new Padding(12, 8, 12, 6), Margin = new Padding(0, 9, 0, 0),
            Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 2
        };
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bar.Controls.Add(Glyph("\uE946", Contrast ? TextColor : Accent), 0, 0);
        bar.Controls.Add(status, 1, 0);
        return bar;
    }

    internal static TableLayoutPanel Footer(Button? left, params Button[] right)
    {
        var footer = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2, BackColor = FooterColor, Padding = new Padding(24, 8, 24, 8), Margin = Padding.Empty
        };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        if (left is not null)
        {
            left.Margin = new Padding(0, 3, 0, 3);
            footer.Controls.Add(left, 0, 0);
        }
        footer.Controls.Add(Row(right), 1, 0);
        footer.Paint += (_, e) => { using var pen = new Pen(Line); e.Graphics.DrawLine(pen, 0, 0, footer.Width, 0); };
        return footer;
    }

    internal static FlowLayoutPanel Row(params Control[] controls)
    {
        var row = new FlowLayoutPanel
        {
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false,
            Anchor = AnchorStyles.Right, Margin = Padding.Empty
        };
        row.Controls.AddRange(controls);
        return row;
    }

    internal static TableLayoutPanel InputRow(TextBox input, params Button[] buttons)
    {
        var row = new TableLayoutPanel
        {
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Top,
            ColumnCount = 2, Margin = new Padding(0, 4, 0, 0)
        };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        row.Controls.Add(input, 0, 0);
        row.Controls.Add(Row(buttons), 1, 0);
        return row;
    }

    private static TableLayoutPanel Stack(params Control[] controls)
    {
        var stack = new TableLayoutPanel
        {
            Dock = DockStyle.Top, ColumnCount = 1, AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = Padding.Empty
        };
        stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        stack.Controls.AddRange(controls);
        return stack;
    }

    private static Label Glyph(string value, Color foreground) => new()
    {
        Text = value, Font = GlyphFont, ForeColor = foreground, AutoSize = true,
        Margin = new Padding(0, 1, 11, 0), UseMnemonic = false, AccessibleRole = AccessibleRole.None
    };

    internal static bool CheckCompactFooter(Form form, string? outputDir, string screenshot, int minButtons = 2)
    {
        form.ClientSize = new Size(610, 272);
        form.PerformLayout();
        var frame = (TableLayoutPanel)form.Controls[0];
        var footer = frame.GetControlFromPosition(0, 1)!;
        if (outputDir is not null)
        {
            using var image = new Bitmap(form.ClientSize.Width, form.ClientSize.Height);
            frame.DrawToBitmap(image, form.ClientRectangle);
            image.Save(Path.Combine(outputDir, screenshot));
        }
        var client = form.RectangleToScreen(form.ClientRectangle);
        var buttons = footer.Controls.OfType<Button>()
            .Concat(footer.Controls.OfType<FlowLayoutPanel>().SelectMany(row => row.Controls.OfType<Button>())).ToArray();
        return buttons.Length >= minButtons && buttons.All(button => client.Contains(button.RectangleToScreen(button.ClientRectangle)));
    }

    private sealed class Surface : TableLayoutPanel
    {
        private readonly Color border;

        internal Surface(Color fill, Color border)
        {
            BackColor = fill;
            this.border = border;
        }
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(PageColor);
            float r = Math.Min(8f * DeviceDpi / 96, Math.Min(ClientSize.Width, ClientSize.Height) / 2f - 1);
            if (r <= 0) return;
            float right = ClientSize.Width - 1, bottom = ClientSize.Height - 1;
            using var shape = new GraphicsPath();
            shape.AddArc(0, 0, 2*r, 2*r, 180, 90);
            shape.AddArc(right - 2*r, 0, 2*r, 2*r, 270, 90);
            shape.AddArc(right - 2*r, bottom - 2*r, 2*r, 2*r, 0, 90);
            shape.AddArc(0, bottom - 2*r, 2*r, 2*r, 90, 90);
            shape.CloseFigure();
            var mode = e.Graphics.SmoothingMode;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var brush = new SolidBrush(BackColor);
            using var pen = new Pen(border);
            e.Graphics.FillPath(brush, shape);
            e.Graphics.DrawPath(pen, shape);
            e.Graphics.SmoothingMode = mode;
        }
    }
}
