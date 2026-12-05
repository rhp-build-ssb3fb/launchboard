using System;

namespace LaunchBoard.Core;

/// <summary>
/// Where the launcher window sits. Kept as plain numbers so the selftest can check that a window saved
/// on a monitor that is no longer there still comes back inside the visible work area.
/// </summary>
public static class WindowGeometry
{
    public readonly record struct Rect(double X, double Y, double W, double H);

    public static Rect Clamp(double x, double y, double w, double h,
        double workX, double workY, double workW, double workH)
    {
        var width = Math.Min(Math.Max(w, 320), Math.Max(320, workW));
        var height = Math.Min(Math.Max(h, 240), Math.Max(240, workH));
        var left = Math.Min(Math.Max(x, workX), Math.Max(workX, workX + workW - width));
        var top = Math.Min(Math.Max(y, workY), Math.Max(workY, workY + workH - height));
        return new Rect(left, top, width, height);
    }
}
