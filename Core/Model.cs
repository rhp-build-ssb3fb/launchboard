using System;
using System.Collections.Generic;
using System.Linq;

namespace LaunchBoard.Core;

public enum ItemKind { App, Folder, Url, Doc, Menu, Special, Empty }

public enum ItemSize { Small, Medium, Large }

public enum FolderOpen { Open, Explorer, Menu, Window }

/// <summary>One extra target a button launches after the first, with an optional wait.</summary>
public sealed class ChainStep
{
    public string Target { get; set; } = "";
    public string Arguments { get; set; } = "";
    public int DelayMs { get; set; }

    public ChainStep Clone() => new() { Target = Target, Arguments = Arguments, DelayMs = DelayMs };
}

public sealed class LauncherItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public string Target { get; set; } = "";
    public string Arguments { get; set; } = "";
    public string WorkingDir { get; set; } = "";
    public string Alias { get; set; } = "";
    public string Tooltip { get; set; } = "";
    public string IconPath { get; set; } = "";
    public ItemKind Kind { get; set; } = ItemKind.App;
    public string ShortcutKey { get; set; } = "";
    public bool RunAsAdmin { get; set; }
    public bool Locked { get; set; }
    public int UseCount { get; set; }
    public long LastUsedUnix { get; set; }
    public List<LauncherItem> Children { get; set; } = new();

    /// <summary>Focus the window of a program that is already running instead of starting a second copy.</summary>
    public bool FocusIfRunning { get; set; } = true;

    /// <summary>normal, maximized or minimized.</summary>
    public string WindowState { get; set; } = "normal";

    /// <summary>How a folder item opens: the shell, Explorer, or a menu of the folder's contents.</summary>
    public FolderOpen FolderMode { get; set; } = FolderOpen.Open;

    /// <summary>For special items: pin, options, exit, recent, power.shutdown, folder.desktop and friends.</summary>
    public string SpecialAction { get; set; } = "";

    public List<ChainStep> Chain { get; set; } = new();

    /// <summary>Folder look: accent colour, background image, font and text colour, used by the folder window.</summary>
    public string FolderColor { get; set; } = "";
    public string FolderBackground { get; set; } = "";
    public string FolderFont { get; set; } = "";
    public string FolderTextColor { get; set; } = "";

    /// <summary>Keeps the item where it is: a pinned item is never moved by a drag.</summary>
    public bool PinnedPosition { get; set; }

    public bool IsMenu => Kind == ItemKind.Menu;
    public bool IsSpecial => Kind == ItemKind.Special;
    public bool IsEmpty => Kind == ItemKind.Empty;

    public LauncherItem Clone() => new()
    {
        Id = Id, Name = Name, Target = Target, Arguments = Arguments, WorkingDir = WorkingDir,
        Alias = Alias, Tooltip = Tooltip, IconPath = IconPath, Kind = Kind, ShortcutKey = ShortcutKey,
        RunAsAdmin = RunAsAdmin, Locked = Locked, UseCount = UseCount, LastUsedUnix = LastUsedUnix,
        FocusIfRunning = FocusIfRunning, WindowState = WindowState, FolderMode = FolderMode,
        SpecialAction = SpecialAction,
        FolderColor = FolderColor, FolderBackground = FolderBackground, FolderFont = FolderFont,
        FolderTextColor = FolderTextColor, PinnedPosition = PinnedPosition,
        Chain = Chain.Select(c => c.Clone()).ToList(),
        Children = Children.Select(c => c.Clone()).ToList()
    };

    public void Touch()
    {
        UseCount++;
        LastUsedUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    }
}

public sealed class Page
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "Page";
    public List<LauncherItem> Items { get; set; } = new();

    /// <summary>Item size for this page only, remembered with the page.</summary>
    public ItemSize Size { get; set; } = ItemSize.Medium;

    public Page Clone() => new()
    {
        Id = Id, Name = Name, Size = Size, Items = Items.Select(i => i.Clone()).ToList()
    };
}

public sealed class Settings
{
    public string Language { get; set; } = "ar";
    public string Theme { get; set; } = "dark";
    public double Scale { get; set; } = 1.0;
    public int Columns { get; set; } = 7;
    public int Rows { get; set; } = 4;
    public int AutoHideMs { get; set; } = 650;
    public string Hotkey { get; set; } = "Ctrl+Alt+Space";
    public bool CornerTrigger { get; set; } = true;
    public bool DesktopDoubleClick { get; set; } = true;
    public bool StartWithWindows { get; set; }
    public bool Pinned { get; set; }
    public bool LoopPages { get; set; } = true;
    public bool SearchTooltips { get; set; } = true;
    public bool CloseSearchAfterLaunch { get; set; } = true;
    public int RecentMax { get; set; } = 12;

    /// <summary>How the tab strip lays out: "wrap" onto a second row, or "single" row.</summary>
    public string TabMode { get; set; } = "wrap";

    /// <summary>Where the window was last time, so it comes back to the same place on the same monitor.</summary>
    public double WindowLeft { get; set; }
    public double WindowTop { get; set; }
    public double WindowWidth { get; set; }
    public double WindowHeight { get; set; }

    public Settings Clone() => (Settings)MemberwiseClone();
}

public sealed class Store
{
    public int Version { get; set; } = 2;
    public List<Page> Pages { get; set; } = new();
    public int ActivePage { get; set; }
    public Settings Settings { get; set; } = new();

    /// <summary>Item ids in the order they were last launched, newest first.</summary>
    public List<string> Recent { get; set; } = new();

    public Page Active => Pages.Count == 0 ? throw new InvalidOperationException("no pages") : Pages[Math.Clamp(ActivePage, 0, Pages.Count - 1)];

    public Store Clone() => new()
    {
        Version = Version,
        Pages = Pages.Select(p => p.Clone()).ToList(),
        ActivePage = ActivePage,
        Settings = Settings.Clone(),
        Recent = Recent.ToList()
    };

    public Page? PageById(string id) => Pages.FirstOrDefault(p => p.Id == id);

    public LauncherItem? FindItem(string id)
    {
        foreach (var page in Pages)
        {
            var hit = FindIn(page.Items, id);
            if (hit is not null) return hit;
        }
        return null;
    }

    private static LauncherItem? FindIn(IEnumerable<LauncherItem> items, string id)
    {
        foreach (var item in items)
        {
            if (item.Id == id) return item;
            var hit = FindIn(item.Children, id);
            if (hit is not null) return hit;
        }
        return null;
    }

    /// <summary>Records a launch for the Recent items menu, newest first, capped by the setting.</summary>
    public void NoteLaunch(string id)
    {
        Recent.Remove(id);
        Recent.Insert(0, id);
        var max = Math.Clamp(Settings.RecentMax, 1, 60);
        while (Recent.Count > max) Recent.RemoveAt(Recent.Count - 1);
    }

    public static Store CreateDefault()
    {
        var s = new Store { Settings = new Settings() };
        var apps = new Page { Name = "التطبيقات" };
        apps.Items.AddRange(new[]
        {
            new LauncherItem { Name = "Chrome", Kind = ItemKind.App, Target = @"C:\Program Files\Google\Chrome\Application\chrome.exe", Alias = "browser internet متصفح", ShortcutKey = "c" },
            new LauncherItem { Name = "Visual Studio Code", Kind = ItemKind.App, Target = @"C:\Users\ahmed\AppData\Local\Programs\Microsoft VS Code\Code.exe", Alias = "vscode editor كود", ShortcutKey = "v" },
            new LauncherItem { Name = "Terminal", Kind = ItemKind.App, Target = @"C:\Windows\System32\wt.exe", Alias = "cmd shell طرفية", ShortcutKey = "t" },
            new LauncherItem { Name = "Explorer", Kind = ItemKind.App, Target = @"C:\Windows\explorer.exe", Alias = "files مستكشف", ShortcutKey = "e" },
            new LauncherItem { Name = "Notepad", Kind = ItemKind.App, Target = @"C:\Windows\System32\notepad.exe", Alias = "text مفكرة" },
            new LauncherItem { Name = "Calculator", Kind = ItemKind.App, Target = @"C:\Windows\System32\calc.exe", Alias = "حاسبة حساب" },
            new LauncherItem { Name = "Settings", Kind = ItemKind.App, Target = "ms-settings:", Alias = "windows إعدادات" },
            new LauncherItem { Name = "Task Manager", Kind = ItemKind.App, Target = @"C:\Windows\System32\Taskmgr.exe", Alias = "processes مهام" },
        });
        var work = new Page { Name = "العمل" };
        work.Items.AddRange(new[]
        {
            new LauncherItem { Name = "مشاريع العمل", Kind = ItemKind.Folder, Target = @"C:\Users\ahmed\Projects", Alias = "code مشروع", FolderMode = FolderOpen.Menu },
            new LauncherItem { Name = "مكتبة الكتب", Kind = ItemKind.Folder, Target = @"C:\Users\ahmed\Documents\Books", Alias = "pdf كتب" },
            new LauncherItem { Name = "التنزيلات", Kind = ItemKind.Folder, Target = @"C:\Users\ahmed\Downloads", Alias = "تحميل" },
            new LauncherItem { Name = "مكتبة الصور", Kind = ItemKind.Folder, Target = @"C:\Users\ahmed\Pictures\Library", Alias = "photos صور" },
            new LauncherItem { Name = "المستندات", Kind = ItemKind.Folder, Target = @"C:\Users\ahmed\Documents", Alias = "مستندات" },
            new LauncherItem { Name = "GitHub", Kind = ItemKind.Url, Target = "https://github.com", Alias = "git repos" },
            new LauncherItem { Name = "Drive", Kind = ItemKind.Url, Target = "https://drive.google.com", Alias = "google files" },
            new LauncherItem { Name = "البريد", Kind = ItemKind.Url, Target = "https://mail.google.com", Alias = "gmail mail" },
        });
        var media = new Page { Name = "الوسائط" };
        media.Items.AddRange(new[]
        {
            new LauncherItem { Name = "مشغل الوسائط", Kind = ItemKind.App, Target = @"C:\Program Files\Windows Media Player\wmplayer.exe", Alias = "media فيديو" },
            new LauncherItem { Name = "مكتبة الموسيقى", Kind = ItemKind.Folder, Target = @"C:\Users\ahmed\Music", Alias = "music أغاني" },
            new LauncherItem { Name = "يوتيوب", Kind = ItemKind.Url, Target = "https://youtube.com", Alias = "video فيديو" },
            new LauncherItem { Name = "قائمة الطاقة", Kind = ItemKind.Special, SpecialAction = "power", Alias = "power shutdown إيقاف" },
        });
        s.Pages.Add(apps);
        s.Pages.Add(work);
        s.Pages.Add(media);
        return s;
    }
}
