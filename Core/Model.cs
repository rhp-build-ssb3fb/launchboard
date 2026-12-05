using System;
using System.Collections.Generic;
using System.Linq;

namespace LaunchBoard.Core;

public enum ItemKind { App, Folder, Url, Doc, Menu }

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

    public bool IsMenu => Kind == ItemKind.Menu;

    public LauncherItem Clone() => new()
    {
        Id = Id, Name = Name, Target = Target, Arguments = Arguments, WorkingDir = WorkingDir,
        Alias = Alias, Tooltip = Tooltip, IconPath = IconPath, Kind = Kind, ShortcutKey = ShortcutKey,
        RunAsAdmin = RunAsAdmin, Locked = Locked, UseCount = UseCount, LastUsedUnix = LastUsedUnix,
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

    public Page Clone() => new()
    {
        Id = Id, Name = Name, Items = Items.Select(i => i.Clone()).ToList()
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

    public Settings Clone() => (Settings)MemberwiseClone();
}

public sealed class Store
{
    public int Version { get; set; } = 1;
    public List<Page> Pages { get; set; } = new();
    public int ActivePage { get; set; }
    public Settings Settings { get; set; } = new();

    public Page Active => Pages.Count == 0 ? throw new InvalidOperationException("no pages") : Pages[Math.Clamp(ActivePage, 0, Pages.Count - 1)];

    public Store Clone() => new()
    {
        Version = Version,
        Pages = Pages.Select(p => p.Clone()).ToList(),
        ActivePage = ActivePage,
        Settings = Settings.Clone()
    };

    public Page? PageById(string id) => Pages.FirstOrDefault(p => p.Id == id);

    public static Store CreateDefault()
    {
        var s = new Store { Settings = new Settings() };
        var apps = new Page { Name = "التطبيقات" };
        apps.Items.AddRange(new[]
        {
            new LauncherItem { Name = "Chrome", Kind = ItemKind.App, Target = @"C:\Program Files\Google\Chrome\Application\chrome.exe", Alias = "browser internet متصفح", ShortcutKey = "c", UseCount = 34 },
            new LauncherItem { Name = "Visual Studio Code", Kind = ItemKind.App, Target = @"C:\Users\ahmed\AppData\Local\Programs\Microsoft VS Code\Code.exe", Alias = "vscode editor كود", ShortcutKey = "v", UseCount = 21 },
            new LauncherItem { Name = "Terminal", Kind = ItemKind.App, Target = @"C:\Windows\System32\wt.exe", Alias = "cmd shell طرفية", ShortcutKey = "t", UseCount = 12 },
            new LauncherItem { Name = "Explorer", Kind = ItemKind.App, Target = @"C:\Windows\explorer.exe", Alias = "files مستكشف", ShortcutKey = "e", UseCount = 9 },
            new LauncherItem { Name = "Notepad", Kind = ItemKind.App, Target = @"C:\Windows\System32\notepad.exe", Alias = "text مفكرة", UseCount = 4 },
            new LauncherItem { Name = "Calculator", Kind = ItemKind.App, Target = @"C:\Windows\System32\calc.exe", Alias = "حاسبة حساب", UseCount = 2 },
            new LauncherItem { Name = "Settings", Kind = ItemKind.App, Target = "ms-settings:", Alias = "windows إعدادات" },
            new LauncherItem { Name = "Task Manager", Kind = ItemKind.App, Target = @"C:\Windows\System32\Taskmgr.exe", Alias = "processes مهام" },
        });
        var work = new Page { Name = "العمل" };
        work.Items.AddRange(new[]
        {
            new LauncherItem { Name = "مشاريع العمل", Kind = ItemKind.Folder, Target = @"C:\Users\ahmed\Projects", Alias = "code مشروع", UseCount = 18 },
            new LauncherItem { Name = "مكتبة الكتب", Kind = ItemKind.Folder, Target = @"C:\Users\ahmed\Documents\Books", Alias = "pdf كتب", UseCount = 11 },
            new LauncherItem { Name = "التنزيلات", Kind = ItemKind.Folder, Target = @"C:\Users\ahmed\Downloads", Alias = "تحميل", UseCount = 8 },
            new LauncherItem { Name = "مكتبة الصور", Kind = ItemKind.Folder, Target = @"C:\Users\ahmed\Pictures\Library", Alias = "photos صور", UseCount = 5 },
            new LauncherItem { Name = "المستندات", Kind = ItemKind.Folder, Target = @"C:\Users\ahmed\Documents", Alias = "مستندات" },
            new LauncherItem { Name = "GitHub", Kind = ItemKind.Url, Target = "https://github.com", Alias = "git repos", UseCount = 7 },
            new LauncherItem { Name = "Drive", Kind = ItemKind.Url, Target = "https://drive.google.com", Alias = "google files" },
            new LauncherItem { Name = "البريد", Kind = ItemKind.Url, Target = "https://mail.google.com", Alias = "gmail mail", UseCount = 15 },
        });
        var media = new Page { Name = "الوسائط" };
        media.Items.AddRange(new[]
        {
            new LauncherItem { Name = "الموسيقى", Kind = ItemKind.Folder, Target = @"C:\Users\ahmed\Music", Alias = "mp3 موسيقى" },
            new LauncherItem { Name = "YouTube", Kind = ItemKind.Url, Target = "https://youtube.com", Alias = "video فيديو", UseCount = 26 },
            new LauncherItem { Name = "VLC", Kind = ItemKind.App, Target = @"C:\Program Files\VideoLAN\VLC\vlc.exe", Alias = "player مشغل" },
            new LauncherItem { Name = "Netflix", Kind = ItemKind.Url, Target = "https://netflix.com", Alias = "films أفلام" },
            new LauncherItem { Name = "Spotify", Kind = ItemKind.Url, Target = "https://open.spotify.com", Alias = "music أغاني" },
            new LauncherItem { Name = "أرشيف الصور", Kind = ItemKind.Folder, Target = @"C:\Users\ahmed\Pictures\Archive", Alias = "archive أرشيف" },
        });
        s.Pages.AddRange(new[] { apps, work, media });
        return s;
    }
}
