using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;

namespace LaunchBoard.Ui;

public sealed class Palette
{
    public Color Window { get; set; }
    public Color Surface { get; set; }
    public Color Tile { get; set; }
    public Color TileHover { get; set; }
    public Color Line { get; set; }
    public Color Text { get; set; }
    public Color Dim { get; set; }
    public Color Accent { get; set; }
    public Color AccentSoft { get; set; }
    public Color Shadow { get; set; }

    /// <summary>Text drawn on top of the accent colour; black on the yellow high-contrast accent.</summary>
    public Color AccentText { get; set; } = Colors.White;

    public static Palette Dark => new()
    {
        Window = Color.Parse("#0F1319"),
        Surface = Color.Parse("#151A21"),
        Tile = Color.Parse("#1B222B"),
        TileHover = Color.Parse("#232C37"),
        Line = Color.Parse("#2A3441"),
        Text = Color.Parse("#EAF0F7"),
        Dim = Color.Parse("#93A1B1"),
        Accent = Color.Parse("#3B82F6"),
        AccentSoft = Color.Parse("#1E3A8A"),
        Shadow = Color.Parse("#99000000"),
    };

    public static Palette Light => new()
    {
        Window = Color.Parse("#F4F6FA"),
        Surface = Color.Parse("#FFFFFF"),
        Tile = Color.Parse("#F1F4F9"),
        TileHover = Color.Parse("#E6ECF5"),
        Line = Color.Parse("#D3DBE6"),
        Text = Color.Parse("#101720"),
        Dim = Color.Parse("#5C6B7C"),
        Accent = Color.Parse("#2563EB"),
        AccentSoft = Color.Parse("#DBE6FD"),
        Shadow = Color.Parse("#33000000"),
    };

    public static Palette Midnight => new()
    {
        Window = Color.Parse("#080D1C"),
        Surface = Color.Parse("#0D1430"),
        Tile = Color.Parse("#141F3F"),
        TileHover = Color.Parse("#1B2A52"),
        Line = Color.Parse("#26334F"),
        Text = Color.Parse("#E9EDFF"),
        Dim = Color.Parse("#95A2C6"),
        Accent = Color.Parse("#6366F1"),
        AccentSoft = Color.Parse("#312E81"),
        AccentText = Color.Parse("#FFFFFF"),
        Shadow = Color.Parse("#99000000"),
    };

    public static Palette Sand => new()
    {
        Window = Color.Parse("#F5EDDF"),
        Surface = Color.Parse("#FFFBF4"),
        Tile = Color.Parse("#F2E7D5"),
        TileHover = Color.Parse("#EADCC3"),
        Line = Color.Parse("#DDCBAD"),
        Text = Color.Parse("#2B2118"),
        Dim = Color.Parse("#7A6A57"),
        Accent = Color.Parse("#B45309"),
        AccentSoft = Color.Parse("#FBE3C6"),
        AccentText = Color.Parse("#FFFFFF"),
        Shadow = Color.Parse("#33000000"),
    };

    public static Palette Contrast => new()
    {
        Window = Color.Parse("#000000"),
        Surface = Color.Parse("#0B0B0B"),
        Tile = Color.Parse("#121212"),
        TileHover = Color.Parse("#1F1F1F"),
        Line = Color.Parse("#4A4A4A"),
        Text = Color.Parse("#FFFFFF"),
        Dim = Color.Parse("#C6C6C6"),
        Accent = Color.Parse("#FFD400"),
        AccentSoft = Color.Parse("#4A3B00"),
        AccentText = Color.Parse("#000000"),
        Shadow = Color.Parse("#CC000000"),
    };

    /// <summary>The five themes, in the order the switcher shows them. Dark is first and is the default.</summary>
    public static readonly string[] Names = { "dark", "light", "midnight", "sand", "contrast" };

    public static Palette For(string theme) => theme switch
    {
        "light" => Light,
        "midnight" => Midnight,
        "sand" => Sand,
        "contrast" => Contrast,
        _ => Dark
    };

    public IBrush B(Color c) => new SolidColorBrush(c);
    public IBrush TextBrush => B(Text);
    public IBrush DimBrush => B(Dim);
}

public static class Glyphs
{
    public const string App = "M3,4 H21 V20 H3 Z M7,8 H17 V9.6 H7 Z M7,12 H17 V13.6 H7 Z";
    public const string Folder = "M2,6 H9 L11,8 H22 V20 H2 Z";
    public const string Url = "M12,2 A10,10 0 1 0 12,22 A10,10 0 1 0 12,2 M2,12 H22 M12,2 C7,7 7,17 12,22 M12,2 C17,7 17,17 12,22";
    public const string Doc = "M6,2 H14 L19,7 V22 H6 Z M14,2 V7 H19";
    public const string Menu = "M3,5 H21 M3,12 H21 M3,19 H21";
    public const string Search = "M11,4 A7,7 0 1 0 11,18 A7,7 0 1 0 11,4 M16,16 L21,21";
    public const string Gear = "M3,7 H21 M3,16 H21 M9,4.4 A2.6,2.6 0 1 0 9,9.6 A2.6,2.6 0 1 0 9,4.4 M15,13.4 A2.6,2.6 0 1 0 15,18.6 A2.6,2.6 0 1 0 15,13.4";
    public const string Close = "M5,5 L19,19 M19,5 L5,19";
    public const string Pin = "M12,3.6 L7.4,8.2 M12,3.6 L16.6,8.2 M12,3.6 V15.4 M5,19.4 H19";
    public const string Undo = "M8,5 L4,9 L8,13 M4,9 H14 A5,5 0 0 1 14,19 H9";
    public const string Redo = "M16,5 L20,9 L16,13 M20,9 H10 A5,5 0 0 0 10,19 H15";
    public const string Plus = "M12,5 V19 M5,12 H19";
    public const string Check = "M5,13 L10,18 L19,6";

    public static Avalonia.Controls.Shapes.Path Make(string data, IBrush brush, double size, double thickness = 1.8)
    {
        var p = new Avalonia.Controls.Shapes.Path
        {
            Data = Geometry.Parse(data),
            Stroke = brush,
            StrokeThickness = thickness,
            Stretch = Stretch.Uniform,
            StrokeLineCap = PenLineCap.Round,
            StrokeJoin = PenLineJoin.Round,
            Width = size,
            Height = size,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
        };
        return p;
    }

    public static string For(LaunchBoard.Core.ItemKind kind) => kind switch
    {
        LaunchBoard.Core.ItemKind.Folder => Folder,
        LaunchBoard.Core.ItemKind.Url => Url,
        LaunchBoard.Core.ItemKind.Doc => Doc,
        LaunchBoard.Core.ItemKind.Menu => Menu,
        LaunchBoard.Core.ItemKind.Special => Gear,
        LaunchBoard.Core.ItemKind.Empty => App,
        _ => App
    };

    public static Color ColorFor(LaunchBoard.Core.ItemKind kind) => kind switch
    {
        LaunchBoard.Core.ItemKind.Folder => Color.Parse("#F0A72B"),
        LaunchBoard.Core.ItemKind.Url => Color.Parse("#2DD4BF"),
        LaunchBoard.Core.ItemKind.Doc => Color.Parse("#A78BFA"),
        LaunchBoard.Core.ItemKind.Menu => Color.Parse("#4ADE80"),
        LaunchBoard.Core.ItemKind.Special => Color.Parse("#F472B6"),
        _ => Color.Parse("#60A5FA")
    };
}

public static class Ui
{
    public static readonly FontFamily Font = FontFamily.Parse("Segoe UI, Noto Sans Arabic, Inter, sans-serif");

    public static TextBlock Text(string text, double size, IBrush brush, FontWeight weight = FontWeight.Normal,
        bool rtl = false, TextAlignment? align = null)
    {
        return new TextBlock
        {
            Text = text,
            FontSize = size,
            Foreground = brush,
            FontWeight = weight,
            FontFamily = Font,
            TextWrapping = TextWrapping.NoWrap,
            TextTrimming = TextTrimming.CharacterEllipsis,
            FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
            TextAlignment = align ?? (rtl ? TextAlignment.Right : TextAlignment.Left),
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
        };
    }

    /// <summary>A path or URL must stay left-to-right even inside an Arabic layout.</summary>
    public static TextBlock PathText(string text, double size, IBrush brush)
    {
        return new TextBlock
        {
            Text = text,
            FontSize = size,
            Foreground = brush,
            FontFamily = Font,
            FlowDirection = FlowDirection.LeftToRight,
            TextAlignment = TextAlignment.Left,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
        };
    }

    /// <summary>Direction follows the text itself: Arabic content right-to-left, Latin paths left-to-right.</summary>
    public static TextBlock AutoText(string text, double size, IBrush brush)
    {
        var rtl = text.Any(c => c >= '\u0600' && c <= '\u06FF');
        return new TextBlock
        {
            Text = text,
            FontSize = size,
            Foreground = brush,
            FontFamily = Font,
            FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
            TextAlignment = rtl ? TextAlignment.Right : TextAlignment.Left,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
        };
    }

    /// <summary>
    /// A checkbox that keeps the box and its label together as one pair: the box sits at the row's right
    /// edge in Arabic with the label beside it, and the box takes the theme accent instead of the system blue.
    /// </summary>
    public static CheckBox Check(string label, Palette p, bool rtl, double size = 12)
    {
        var cb = new CheckBox
        {
            FontFamily = Font,
            FontSize = size,
            Foreground = p.DimBrush,
            Padding = new Thickness(0),
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
            FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
            Content = new TextBlock
            {
                Text = label,
                FontSize = size,
                FontFamily = Font,
                Foreground = p.DimBrush,
                TextWrapping = TextWrapping.Wrap,
                FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
                TextAlignment = rtl ? TextAlignment.Right : TextAlignment.Left,
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
            }
        };
        cb.Template = new Avalonia.Controls.Templates.FuncControlTemplate<CheckBox>((c, _) => CheckVisual(c, p));
        return cb;
    }

    private static Control CheckVisual(CheckBox c, Palette p)
    {
        var tick = new Path
        {
            Data = Geometry.Parse(Glyphs.Check),
            Stroke = Brushes.White,
            StrokeThickness = 2,
            StrokeLineCap = PenLineCap.Round,
            StrokeJoin = PenLineJoin.Round,
            Stretch = Stretch.Uniform,
            Margin = new Thickness(3),
            IsVisible = c.IsChecked == true
        };
        var box = new Border
        {
            Name = "PART_Box",
            Width = 17,
            Height = 17,
            CornerRadius = new CornerRadius(4.5),
            BorderThickness = new Thickness(1.4),
            BorderBrush = p.B(c.IsChecked == true ? p.Accent : p.Line),
            Background = c.IsChecked == true ? p.B(p.Accent) : Brushes.Transparent,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
            Child = tick
        };
        var label = new Avalonia.Controls.Presenters.ContentPresenter
        {
            Content = c.Content,
            Margin = new Thickness(7, 0, 7, 0),
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
        };
        var row = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*"),
            Background = Brushes.Transparent
        };
        Grid.SetColumn(box, 0);
        Grid.SetColumn(label, 1);
        row.Children.Add(box);
        row.Children.Add(label);

        void Sync()
        {
            var on = c.IsChecked == true;
            box.Background = on ? p.B(p.Accent) : Brushes.Transparent;
            box.BorderBrush = p.B(on ? p.Accent : p.Line);
            tick.IsVisible = on;
        }
        c.IsCheckedChanged += (_, _) => Sync();
        return row;
    }

    public static Border Card(IBrush background, IBrush border, double radius, double thickness = 1)
    {
        return new Border
        {
            Background = background,
            BorderBrush = border,
            BorderThickness = new Thickness(thickness),
            CornerRadius = new CornerRadius(radius)
        };
    }
}
