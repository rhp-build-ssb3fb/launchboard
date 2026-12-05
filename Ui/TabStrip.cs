using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;

namespace LaunchBoard.Ui;

/// <summary>
/// A wrapping strip that also wraps right to left: rows fill from the right in Arabic and from the left
/// in English, and a wider window pulls the tabs back onto one row. The stock panel only fills from the
/// left, which put the second row on the wrong side in Arabic.
/// </summary>
public sealed class TabStrip : Panel
{
    public bool Rtl { get; set; }
    public double RowGap { get; set; } = 6;
    public double ColGap { get; set; } = 6;

    protected override Size MeasureOverride(Size availableSize)
    {
        var limit = double.IsInfinity(availableSize.Width) ? double.PositiveInfinity : availableSize.Width;
        double x = 0, y = 0, rowHeight = 0, widest = 0;
        foreach (var child in Children)
        {
            child.Measure(new Size(limit, double.PositiveInfinity));
            var size = child.DesiredSize;
            if (x > 0 && x + size.Width > limit)
            {
                x = 0;
                y += rowHeight + RowGap;
                rowHeight = 0;
            }
            x += size.Width + ColGap;
            widest = System.Math.Max(widest, x - ColGap);
            rowHeight = System.Math.Max(rowHeight, size.Height);
        }
        return new Size(double.IsInfinity(limit) ? widest : limit, y + rowHeight);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var line = new List<Control>();
        double y = 0, rowHeight = 0;

        void Flush()
        {
            if (line.Count == 0) return;
            var width = line.Sum(c => c.DesiredSize.Width) + ColGap * (line.Count - 1);
            var cursor = Rtl ? finalSize.Width : 0;
            if (!Rtl) cursor = System.Math.Max(0, 0);
            foreach (var child in line)
            {
                var w = child.DesiredSize.Width;
                if (Rtl)
                {
                    cursor -= w;
                    child.Arrange(new Rect(cursor, y, w, rowHeight));
                    cursor -= ColGap;
                }
                else
                {
                    child.Arrange(new Rect(cursor, y, w, rowHeight));
                    cursor += w + ColGap;
                }
            }
            _ = width;
            line.Clear();
        }

        foreach (var child in Children)
        {
            var size = child.DesiredSize;
            var needed = line.Sum(c => c.DesiredSize.Width) + ColGap * line.Count + size.Width;
            if (line.Count > 0 && needed > finalSize.Width)
            {
                Flush();
                y += rowHeight + RowGap;
                rowHeight = 0;
            }
            line.Add(child);
            rowHeight = System.Math.Max(rowHeight, size.Height);
        }
        Flush();
        return finalSize;
    }
}
