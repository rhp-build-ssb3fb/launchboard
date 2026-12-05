using System;

namespace LaunchBoard.Core;

/// <summary>
/// Pure layout maths. Scaling changes the size of every cell, never the cell an item lives in,
/// which is the promise CLaunch breaks ("the resize move the icon in a strange way").
/// </summary>
public readonly record struct Metrics(double Button, double Gap, double Pad, double Icon, double Font, double Tab, double Title, double Radius)
{
    public double Cell => Button + Gap;
}

public static class LayoutEngine
{
    public const double MinScale = 0.70;
    public const double MaxScale = 2.00;

    public static double ClampScale(double scale) => Math.Round(Math.Clamp(scale, MinScale, MaxScale), 2);

    /// <summary>The three item sizes. Medium is the look the app shipped with.</summary>
    public static double SizeFactor(ItemSize size) => size switch
    {
        ItemSize.Small => 0.80,
        ItemSize.Large => 1.28,
        _ => 1.00
    };

    public static Metrics Metrics(double scale) => Metrics(scale, ItemSize.Medium);

    public static Metrics Metrics(double scale, ItemSize size) => Metrics(scale, 104 * SizeFactor(size), 10 * SizeFactor(size), 16 * SizeFactor(size));

    public static Metrics Metrics(double scale, double baseButton, double baseGap = 10, double basePad = 16)
    {
        var s = ClampScale(scale);
        var button = baseButton * s;
        return new Metrics(
            Button: button,
            Gap: baseGap * s,
            Pad: basePad * s,
            Icon: Math.Round(button * 0.36, 1),
            Font: Math.Round(Math.Clamp(12.5 * s * (baseButton / 104.0), 9.0, 30.0), 1),
            Tab: 34 * s,
            Title: 30 * s,
            Radius: 12 * s);
    }

    public static (int Row, int Col) Cell(int index, int columns)
    {
        if (columns < 1) columns = 1;
        var i = Math.Max(0, index);
        return (i / columns, i % columns);
    }

    public static (double X, double Y) Position(int index, int columns, Metrics m)
    {
        var (row, col) = Cell(index, columns);
        return (m.Pad + col * m.Cell, m.Pad + row * m.Cell);
    }

    public static double ContentWidth(int columns, Metrics m) => m.Pad * 2 + columns * m.Button + (columns - 1) * m.Gap;

    public static double ContentHeight(int rows, Metrics m) => m.Pad * 2 + rows * m.Button + (rows - 1) * m.Gap;

    public static int ColumnsFor(double availableWidth, Metrics m)
    {
        if (m.Cell <= 0) return 1;
        var n = (int)Math.Floor((availableWidth - m.Pad * 2 + m.Gap) / m.Cell);
        return Math.Clamp(n, 1, 40);
    }

    /// <summary>
    /// Rows a page needs for its item count, never fewer than the grid's own rows. A page has no cap,
    /// so a page with more items than the grid holds simply gets more rows.
    /// </summary>
    public static int RowsFor(int count, int columns, int minRows)
    {
        var cols = Math.Max(1, columns);
        var needed = (int)Math.Ceiling(Math.Max(0, count) / (double)cols);
        return Math.Max(Math.Max(1, minRows), Math.Max(1, needed));
    }
}
