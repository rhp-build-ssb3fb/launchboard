using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace LaunchBoard.Core;

public static class StoreIO
{
    private static readonly JsonSerializerOptions Opts = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNameCaseInsensitive = true
    };

    public static string DefaultDir()
    {
        var root = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        if (string.IsNullOrEmpty(root)) root = Path.Combine(Path.GetTempPath(), "LaunchBoard");
        return Path.Combine(root, "LaunchBoard");
    }

    public static string DefaultPath() => Path.Combine(DefaultDir(), "launchboard.json");

    public static void Save(Store store, string path)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var json = JsonSerializer.Serialize(store, Opts);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, json);
        if (File.Exists(path)) File.Replace(tmp, path, null);
        else File.Move(tmp, path);
    }

    public static Store Load(string path)
    {
        if (!File.Exists(path)) return Store.CreateDefault();
        var json = File.ReadAllText(path);
        var store = JsonSerializer.Deserialize<Store>(json, Opts);
        if (store is null || store.Pages.Count == 0) return Store.CreateDefault();
        return store;
    }

    /// <summary>One file holding only the settings, so they can be carried to another machine.</summary>
    public static void ExportSettings(Store store, string path) =>
        WriteFile(path, JsonSerializer.Serialize(store.Settings, Opts));

    public static bool ImportSettings(Store store, string path)
    {
        try
        {
            var settings = JsonSerializer.Deserialize<Settings>(File.ReadAllText(path), Opts);
            if (settings is null) return false;
            store.Settings = settings;
            return true;
        }
        catch { return false; }
    }

    /// <summary>One file holding every page and shortcut, without the settings.</summary>
    public static void ExportShortcuts(Store store, string path) =>
        WriteFile(path, JsonSerializer.Serialize(store.Pages, Opts));

    public static bool ImportShortcuts(Store store, string path)
    {
        try
        {
            var pages = JsonSerializer.Deserialize<List<Page>>(File.ReadAllText(path), Opts);
            if (pages is null || pages.Count == 0) return false;
            store.Pages = pages;
            store.ActivePage = Math.Clamp(store.ActivePage, 0, pages.Count - 1);
            return true;
        }
        catch { return false; }
    }

    private static void WriteFile(string path, string json)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(path, json);
    }

    /// <summary>Writes a timestamped copy next to the main file; keeps the newest 20.</summary>
    public static string Backup(Store store, string path)
    {
        var dir = Path.GetDirectoryName(path) ?? ".";
        var backups = Path.Combine(dir, "backups");
        Directory.CreateDirectory(backups);
        var name = $"launchboard-{DateTime.Now:yyyyMMdd-HHmmss}.json";
        var full = Path.Combine(backups, name);
        File.WriteAllText(full, JsonSerializer.Serialize(store, Opts));
        foreach (var old in Directory.GetFiles(backups, "launchboard-*.json").OrderByDescending(f => f).Skip(20))
            File.Delete(old);
        return full;
    }

    public static List<string> ListBackups(string path)
    {
        var dir = Path.GetDirectoryName(path) ?? ".";
        var backups = Path.Combine(dir, "backups");
        if (!Directory.Exists(backups)) return new List<string>();
        return Directory.GetFiles(backups, "launchboard-*.json").OrderByDescending(f => f).ToList();
    }

    public static Store Restore(string backupFile) => Load(backupFile);
}
