using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using LaunchBoard.Core;
using LaunchBoard.Ui;
using Microsoft.Win32;

namespace LaunchBoard.Platform;

/// <summary>
/// Windows shell integration. Everything here is polling and ordinary Win32 calls, no low-level
/// mouse or keyboard hooks, because hooks are what makes launchers trip antivirus heuristics.
/// </summary>
public static class Shell
{
    private const int VkLeftButton = 0x01;
    private static MainWindow? _window;
    private static Store? _store;
    private static DispatcherTimer? _timer;
    private static TrayIcon? _tray;
    private static bool _hotkeyDown;
    private static bool _leftDown;
    private static DateTime _lastLeftDown = DateTime.MinValue;
    private static DateTime _cornerSince = DateTime.MinValue;

    public static bool TrayOk { get; private set; }
    public static string TrayNote { get; private set; } = "not attempted";

    public static void Attach(MainWindow window, Store store)
    {
        _window = window;
        _store = store;
        try
        {
            SetupTray(window);
            TrayOk = true;
            TrayNote = "tray icon created";
        }
        catch (Exception ex)
        {
            TrayOk = false;
            TrayNote = "tray unavailable: " + ex.Message;
            Console.WriteLine(TrayNote);
        }

        if (!OperatingSystem.IsWindows()) return;
        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(70), DispatcherPriority.Background, (_, _) => Tick());
        _timer.Start();
        ApplyStartup(store.Settings.StartWithWindows);
    }

    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);

    /// <summary>
    /// If the program is already running with a window, bring that window forward instead of starting
    /// a second copy. This is CLaunch's "activate the running program" without any process juggling:
    /// nothing is closed and nothing is killed.
    /// </summary>
    public static bool FocusExisting(string target)
    {
        if (!OperatingSystem.IsWindows() || string.IsNullOrWhiteSpace(target)) return false;
        try
        {
            if (!target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return false;
            var name = Path.GetFileNameWithoutExtension(target);
            if (string.IsNullOrEmpty(name) || name.Equals("explorer", StringComparison.OrdinalIgnoreCase)) return false;
            foreach (var p in Process.GetProcessesByName(name))
            {
                try
                {
                    var handle = p.MainWindowHandle;
                    if (handle == IntPtr.Zero) continue;
                    if (IsIconic(handle)) ShowWindow(handle, 9);
                    SetForegroundWindow(handle);
                    return true;
                }
                catch { }
                finally { p.Dispose(); }
            }
        }
        catch { }
        return false;
    }

    public static void ApplyStartup(bool enabled)
    {
        if (!OperatingSystem.IsWindows()) return;
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", writable: true);
            if (key is null) return;
            if (enabled)
            {
                var exe = Environment.ProcessPath ?? "";
                if (!string.IsNullOrEmpty(exe)) key.SetValue("LaunchBoard", "\"" + exe + "\"");
            }
            else if (key.GetValue("LaunchBoard") is not null)
            {
                key.DeleteValue("LaunchBoard");
            }
        }
        catch (Exception ex) { Console.WriteLine("startup: " + ex.Message); }
    }

    private static void SetupTray(MainWindow window)
    {
        var menu = new NativeMenu();
        var show = new NativeMenuItem("إظهار / Show");
        show.Click += (_, _) => ShowWindow();
        var settings = new NativeMenuItem("إعدادات / Options");
        settings.Click += (_, _) => { ShowWindow(); window.OpenSettingsFromTray(); };

        var theme = new NativeMenuItem("المظهر / Theme") { Menu = new NativeMenu() };
        foreach (var name in Palette.Names)
        {
            var label = name switch
            {
                "light" => "فاتح / Light",
                "midnight" => "أزرق ليلي / Midnight",
                "sand" => "رملي / Sand",
                "contrast" => "تباين عالٍ / High contrast",
                _ => "داكن / Dark"
            };
            var key = name;
            var mi = new NativeMenuItem(label);
            mi.Click += (_, _) => Dispatcher.UIThread.Post(() => window.SetTheme(key));
            theme.Menu.Items.Add(mi);
        }

        var maint = new NativeMenuItem("الصيانة / Maintenance") { Menu = new NativeMenu() };
        var rel = new NativeMenuItem("مسارات نسبية / Convert to relative");
        rel.Click += (_, _) => Dispatcher.UIThread.Post(() => window.ConvertPaths(true));
        var abs = new NativeMenuItem("مسارات مطلقة / Convert to absolute");
        abs.Click += (_, _) => Dispatcher.UIThread.Post(() => window.ConvertPaths(false));
        var icons = new NativeMenuItem("تحديث الأيقونات / Refresh icons");
        icons.Click += (_, _) => Dispatcher.UIThread.Post(window.RefreshIcons);
        var keys = new NativeMenuItem("قائمة الاختصارات / Hotkey list");
        keys.Click += (_, _) => Dispatcher.UIThread.Post(window.ShowHotkeyList);
        maint.Menu.Items.Add(rel);
        maint.Menu.Items.Add(abs);
        maint.Menu.Items.Add(icons);
        maint.Menu.Items.Add(keys);

        var exit = new NativeMenuItem("خروج / Exit");
        exit.Click += (_, _) => Environment.Exit(0);
        menu.Items.Add(settings);
        menu.Items.Add(show);
        menu.Items.Add(theme);
        menu.Items.Add(maint);
        menu.Items.Add(new NativeMenuItemSeparator());
        menu.Items.Add(exit);

        _tray = new TrayIcon
        {
            Icon = MakeIcon(),
            ToolTipText = "LaunchBoard",
            IsVisible = true,
            Menu = menu
        };
        _tray.Clicked += (_, _) => ShowWindow();
    }

    private static WindowIcon MakeIcon()
    {
        var bmp = new RenderTargetBitmap(new PixelSize(32, 32), new Vector(96, 96));
        using (var ctx = bmp.CreateDrawingContext())
        {
            ctx.DrawRectangle(new SolidColorBrush(Color.Parse("#3B82F6")), null,
                new RoundedRect(new Rect(0, 0, 32, 32), 8));
            var white = new SolidColorBrush(Colors.White);
            ctx.DrawRectangle(white, null, new RoundedRect(new Rect(8, 9, 16, 3), 1.5));
            ctx.DrawRectangle(white, null, new RoundedRect(new Rect(8, 15, 16, 3), 1.5));
            ctx.DrawRectangle(white, null, new RoundedRect(new Rect(8, 21, 10, 3), 1.5));
        }
        return new WindowIcon(bmp);
    }

    private static void ShowWindow()
    {
        if (_window is null) return;
        Dispatcher.UIThread.Post(() =>
        {
            _window.Show();
            _window.Activate();
            _window.ShowLauncher();
        });
    }

    private static void Tick()
    {
        if (_window is null || _store is null) return;
        var now = DateTime.UtcNow;

        var hotkeyDown = HotkeyDown(_store.Settings.Hotkey);
        if (hotkeyDown && !_hotkeyDown) ShowWindow();
        _hotkeyDown = hotkeyDown;

        if (!TryGetCursor(out var cursor)) return;

        if (_store.Settings.CornerTrigger)
        {
            var screen = _window.Screens.Primary;
            if (screen is not null)
            {
                var b = screen.Bounds;
                var inCorner = cursor.X >= b.Right - 4 && cursor.Y >= b.Bottom - 4;
                if (inCorner)
                {
                    if (_cornerSince == DateTime.MinValue) _cornerSince = now;
                    else if ((now - _cornerSince).TotalMilliseconds > 220)
                    {
                        ShowWindow();
                        _cornerSince = DateTime.MaxValue;
                    }
                }
                else if (_cornerSince != DateTime.MaxValue)
                {
                    _cornerSince = DateTime.MinValue;
                }
            }
        }

        if (_store.Settings.DesktopDoubleClick)
        {
            var left = (GetAsyncKeyState(VkLeftButton) & 0x8000) != 0;
            if (left && !_leftDown)
            {
                if ((now - _lastLeftDown).TotalMilliseconds < 420 && IsDesktopForeground()) ShowWindow();
                _lastLeftDown = now;
            }
            _leftDown = left;
        }
    }

    private static bool HotkeyDown(string spec)
    {
        if (string.IsNullOrWhiteSpace(spec)) return false;
        var parts = spec.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var wantCtrl = false;
        var wantAlt = false;
        var wantShift = false;
        var wantWin = false;
        var vk = 0;
        foreach (var raw in parts)
        {
            var p = raw.Trim().ToLowerInvariant();
            switch (p)
            {
                case "ctrl" or "control": wantCtrl = true; break;
                case "alt": wantAlt = true; break;
                case "shift": wantShift = true; break;
                case "win" or "windows": wantWin = true; break;
                case "space": vk = 0x20; break;
                default:
                    if (p.Length == 1 && char.IsLetterOrDigit(p[0])) vk = char.ToUpperInvariant(p[0]);
                    else if (p.StartsWith('f') && int.TryParse(p[1..], out var fn) && fn >= 1 && fn <= 24) vk = 0x70 + fn - 1;
                    break;
            }
        }
        if (vk == 0) return false;
        var ctrl = (GetAsyncKeyState(0x11) & 0x8000) != 0;
        var alt = (GetAsyncKeyState(0x12) & 0x8000) != 0;
        var shift = (GetAsyncKeyState(0x10) & 0x8000) != 0;
        var win = (GetAsyncKeyState(0x5B) & 0x8000) != 0 || (GetAsyncKeyState(0x5C) & 0x8000) != 0;
        var key = (GetAsyncKeyState(vk) & 0x8000) != 0;
        return key && ctrl == wantCtrl && alt == wantAlt && shift == wantShift && (!wantWin || win);
    }

    private static bool IsDesktopForeground()
    {
        var hwnd = GetForegroundWindow();
        if (hwnd == IntPtr.Zero) return false;
        var sb = new System.Text.StringBuilder(64);
        GetClassName(hwnd, sb, sb.Capacity);
        var cls = sb.ToString();
        return cls is "Progman" or "WorkerW";
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X; public int Y; }

    private static bool TryGetCursor(out Point point)
    {
        point = default;
        if (!OperatingSystem.IsWindows()) return false;
        if (!GetCursorPos(out var p)) return false;
        point = new Point(p.X, p.Y);
        return true;
    }

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT lpPoint);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hWnd, System.Text.StringBuilder lpClassName, int nMaxCount);
}
