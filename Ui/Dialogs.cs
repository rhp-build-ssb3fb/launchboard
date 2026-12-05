using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using LaunchBoard.Core;

namespace LaunchBoard.Ui;

public sealed class TextPromptWindow : Window
{
    private readonly TextBox _box = new();

    public TextPromptWindow(string title, string value, bool rtl, Palette? palette = null)
    {
        var p = palette ?? Palette.Dark;
        Width = 420;
        Height = 170;
        CanResize = false;
        SystemDecorations = SystemDecorations.None;
        Background = Brushes.Transparent;
        FontFamily = Ui.Font;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _box.Text = value;
        _box.FontSize = 13;
        _box.Padding = new Thickness(8, 6, 8, 6);
        _box.Background = p.B(p.Tile);
        _box.Foreground = p.TextBrush;
        _box.BorderBrush = p.B(p.Line);
        _box.FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

        var save = new Button
        {
            Content = rtl ? "حفظ" : "Save",
            Background = p.B(p.Accent),
            Foreground = Brushes.White,
            Padding = new Thickness(14, 6, 14, 6),
            CornerRadius = new CornerRadius(7),
            BorderThickness = new Thickness(0)
        };
        save.Click += (_, _) => Close(_box.Text);
        var cancel = new Button
        {
            Content = rtl ? "إلغاء" : "Cancel",
            Background = p.B(p.Tile),
            Foreground = p.DimBrush,
            Padding = new Thickness(14, 6, 14, 6),
            CornerRadius = new CornerRadius(7),
            BorderThickness = new Thickness(0)
        };
        cancel.Click += (_, _) => Close(null);

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        buttons.Children.Add(cancel);
        buttons.Children.Add(save);

        var stack = new StackPanel { Margin = new Thickness(18), Spacing = 12 };
        stack.Children.Add(Ui.Text(title, 13.5, p.TextBrush, FontWeight.SemiBold, rtl));
        stack.Children.Add(_box);
        stack.Children.Add(buttons);

        Content = new Border
        {
            Background = p.B(p.Window),
            BorderBrush = p.B(p.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Child = stack
        };

        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) Close(_box.Text);
            if (e.Key == Key.Escape) Close(null);
        };
    }
}

public sealed class ItemDialogWindow : Window
{
    private readonly TextBox _name = new();
    private readonly TextBox _target = new();
    private readonly TextBox _args = new();
    private readonly TextBox _workdir = new();
    private readonly TextBox _alias = new();
    private readonly TextBox _tooltip = new();
    private readonly TextBox _shortcut = new();
    private readonly ComboBox _kind = new();
    private readonly ComboBox _folderMode = new();
    private readonly ComboBox _window = new();
    private readonly ComboBox _special = new();
    private readonly TextBox _chain = new();
    private readonly StackPanel _folderRow = new();
    private readonly StackPanel _specialRow = new();
    private readonly CheckBox _admin = new();
    private readonly CheckBox _focus = new();
    private readonly bool _rtl;
    private readonly Palette _p;
    private readonly LauncherItem? _original;
    private static readonly string[] SpecialKeys =
    {
        "pin", "options", "exit", "recent", "power",
        "folder.desktop", "folder.documents", "folder.downloads",
        "folder.pictures", "folder.controlpanel", "folder.recyclebin"
    };

    public ItemDialogWindow(string lang, LauncherItem? item, Palette? palette = null)
    {
        _rtl = I18n.IsRtl(lang);
        _original = item;
        _p = palette ?? Palette.Dark;
        Width = 520;
        SizeToContent = SizeToContent.Height;
        MaxHeight = 900;
        CanResize = false;
        SystemDecorations = SystemDecorations.None;
        Background = Brushes.Transparent;
        FontFamily = Ui.Font;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var source = item ?? new LauncherItem();
        _name.Text = source.Name;
        _target.Text = source.Target;
        _args.Text = source.Arguments;
        _workdir.Text = source.WorkingDir;
        _alias.Text = source.Alias;
        _tooltip.Text = source.Tooltip;
        _shortcut.Text = source.ShortcutKey;
        _admin.IsChecked = source.RunAsAdmin;

        foreach (var box in new[] { _name, _target, _args, _workdir, _alias, _tooltip, _shortcut })
        {
            box.FontSize = 12.5;
            box.Padding = new Thickness(8, 6, 8, 6);
            box.Background = _p.B(_p.Tile);
            box.Foreground = _p.TextBrush;
            box.BorderBrush = _p.B(_p.Line);
        }
        _target.FlowDirection = FlowDirection.LeftToRight;
        _workdir.FlowDirection = FlowDirection.LeftToRight;
        _shortcut.MaxLength = 1;
        _shortcut.Width = 60;

        _kind.Items.Add(new ComboBoxItem { Content = I18n.T(lang, "kind.app") });
        _kind.Items.Add(new ComboBoxItem { Content = I18n.T(lang, "kind.folder") });
        _kind.Items.Add(new ComboBoxItem { Content = I18n.T(lang, "kind.url") });
        _kind.Items.Add(new ComboBoxItem { Content = I18n.T(lang, "kind.doc") });
        _kind.Items.Add(new ComboBoxItem { Content = I18n.T(lang, "kind.menu") });
        _kind.Items.Add(new ComboBoxItem { Content = I18n.T(lang, "kind.special") });
        _kind.SelectedIndex = source.Kind == ItemKind.Empty ? 0 : Math.Min((int)source.Kind, 5);
        _kind.Background = _p.B(_p.Tile);
        _kind.SelectionChanged += (_, _) => SyncKind();

        foreach (var combo in new[] { _folderMode, _window, _special })
        {
            combo.Background = _p.B(_p.Tile);
            combo.HorizontalAlignment = HorizontalAlignment.Stretch;
        }
        _folderMode.Items.Add(new ComboBoxItem { Content = I18n.T(lang, "folder.open") });
        _folderMode.Items.Add(new ComboBoxItem { Content = I18n.T(lang, "folder.explorer") });
        _folderMode.Items.Add(new ComboBoxItem { Content = I18n.T(lang, "folder.menu") });
        _folderMode.SelectedIndex = (int)source.FolderMode;

        _window.Items.Add(new ComboBoxItem { Content = I18n.T(lang, "win.normal") });
        _window.Items.Add(new ComboBoxItem { Content = I18n.T(lang, "win.maximized") });
        _window.Items.Add(new ComboBoxItem { Content = I18n.T(lang, "win.minimized") });
        _window.SelectedIndex = source.WindowState switch { "maximized" => 1, "minimized" => 2, _ => 0 };

        foreach (var key in SpecialKeys) _special.Items.Add(new ComboBoxItem { Content = I18n.T(lang, "special." + key.Split('.')[key.StartsWith("folder.") ? 1 : 0]) });
        var specialIndex = Array.IndexOf(SpecialKeys, source.SpecialAction);
        _special.SelectedIndex = specialIndex < 0 ? 0 : specialIndex;

        _chain.FontSize = 12;
        _chain.Padding = new Thickness(8, 6, 8, 6);
        _chain.Background = _p.B(_p.Tile);
        _chain.Foreground = _p.TextBrush;
        _chain.BorderBrush = _p.B(_p.Line);
        _chain.AcceptsReturn = true;
        _chain.Height = 38;
        _chain.Text = string.Join("\n", source.Chain.Select(c => c.Target + "|" + c.DelayMs));
        _chain.FlowDirection = FlowDirection.LeftToRight;

        _admin.Content = I18n.T(lang, "field.admin");
        _admin.Foreground = _p.DimBrush;
        _admin.FontSize = 12;
        _admin.FlowDirection = _rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

        _focus.Content = I18n.T(lang, "field.focus");
        _focus.Foreground = _p.DimBrush;
        _focus.FontSize = 12;
        _focus.FlowDirection = _rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        _focus.IsChecked = source.FocusIfRunning;

        var save = new Button
        {
            Content = I18n.T(lang, "save"),
            Background = _p.B(_p.Accent),
            Foreground = Brushes.White,
            Padding = new Thickness(16, 6, 16, 6),
            CornerRadius = new CornerRadius(7),
            BorderThickness = new Thickness(0)
        };
        save.Click += (_, _) => Close(Build());

        var cancel = new Button
        {
            Content = I18n.T(lang, "cancel"),
            Background = _p.B(_p.Tile),
            Foreground = _p.DimBrush,
            Padding = new Thickness(16, 6, 16, 6),
            CornerRadius = new CornerRadius(7),
            BorderThickness = new Thickness(0)
        };
        cancel.Click += (_, _) => Close(null);

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(20, 4, 20, 18)
        };
        buttons.Children.Add(cancel);
        buttons.Children.Add(save);

        var stack = new StackPanel { Margin = new Thickness(20, 12, 20, 2), Spacing = 4 };
        stack.Children.Add(Ui.Text(item is null ? I18n.T(lang, "add.item") : I18n.T(lang, "properties"), 14, _p.TextBrush, FontWeight.SemiBold, _rtl));
        stack.Children.Add(Field(lang, "field.name", _name));
        stack.Children.Add(Field(lang, "field.target", _target));
        var kindRow = new StackPanel { Spacing = 4 };
        kindRow.Children.Add(Ui.Text(I18n.T(lang, "field.kind"), 12, _p.DimBrush, FontWeight.Normal, _rtl));
        kindRow.Children.Add(_kind);
        stack.Children.Add(kindRow);
        _folderRow = new StackPanel { Spacing = 4 };
        _folderRow.Children.Add(Ui.Text(I18n.T(lang, "field.folder.mode"), 12, _p.DimBrush, FontWeight.Normal, _rtl));
        _folderRow.Children.Add(_folderMode);
        stack.Children.Add(_folderRow);
        _specialRow = new StackPanel { Spacing = 4 };
        _specialRow.Children.Add(Ui.Text(I18n.T(lang, "field.special"), 12, _p.DimBrush, FontWeight.Normal, _rtl));
        _specialRow.Children.Add(_special);
        stack.Children.Add(_specialRow);
        stack.Children.Add(Field(lang, "field.args", _args));
        stack.Children.Add(Field(lang, "field.workdir", _workdir));
        stack.Children.Add(Field(lang, "field.alias", _alias));
        var tipCell = Field(lang, "field.tooltip", _tooltip);
        var scCell = Field(lang, "field.shortcut", _shortcut);
        var pair = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*") };
        if (_rtl)
        {
            Grid.SetColumn(tipCell, 1); Grid.SetColumn(scCell, 0);
            tipCell.Margin = new Thickness(0, 0, 0, 0); scCell.Margin = new Thickness(0, 0, 6, 0);
        }
        else
        {
            Grid.SetColumn(tipCell, 0); Grid.SetColumn(scCell, 1);
            tipCell.Margin = new Thickness(0, 0, 6, 0); scCell.Margin = new Thickness(0, 0, 0, 0);
        }
        pair.Children.Add(tipCell);
        pair.Children.Add(scCell);
        stack.Children.Add(pair);
        var windowRow = new StackPanel { Spacing = 4 };
        windowRow.Children.Add(Ui.Text(I18n.T(lang, "field.window"), 12, _p.DimBrush, FontWeight.Normal, _rtl));
        windowRow.Children.Add(_window);
        stack.Children.Add(windowRow);
        stack.Children.Add(Field(lang, "field.chain", _chain));
        foreach (var cb in new[] { _focus, _admin })
        {
            if (cb.Content is string text)
            {
                cb.Content = new TextBlock
                {
                    Text = text,
                    FontSize = 12,
                    TextWrapping = TextWrapping.Wrap,
                    FlowDirection = _rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight
                };
            }
        }
        var flags = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 18,
            Margin = new Thickness(0, 4, 0, 0),
            HorizontalAlignment = _rtl ? HorizontalAlignment.Right : HorizontalAlignment.Left
        };
        flags.Children.Add(_focus);
        flags.Children.Add(_admin);
        stack.Children.Add(flags);

        var root = new DockPanel();
        DockPanel.SetDock(buttons, Dock.Bottom);
        root.Children.Add(buttons);
        root.Children.Add(new ScrollViewer { Content = stack, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled });

        Content = new Border
        {
            Background = _p.B(_p.Window),
            BorderBrush = _p.B(_p.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Child = root
        };

        SyncKind();

        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) Close(null);
        };
    }

    /// <summary>Only show the fields that the chosen kind actually uses.</summary>
    private void SyncKind()
    {
        var kind = (ItemKind)Math.Clamp(_kind.SelectedIndex, 0, 5);
        _folderRow.IsVisible = kind == ItemKind.Folder;
        _specialRow.IsVisible = kind == ItemKind.Special;
    }

    private Control Field(string lang, string key, Control input)
    {
        var panel = new StackPanel { Spacing = 4 };
        panel.Children.Add(Ui.Text(I18n.T(lang, key), 12, _p.DimBrush, FontWeight.Normal, _rtl));
        panel.Children.Add(input);
        return panel;
    }

    private LauncherItem Build()
    {
        var item = _original?.Clone() ?? new LauncherItem();
        item.Name = string.IsNullOrWhiteSpace(_name.Text) ? "Item" : _name.Text!;
        item.Target = _target.Text ?? "";
        item.Arguments = _args.Text ?? "";
        item.WorkingDir = _workdir.Text ?? "";
        item.Alias = _alias.Text ?? "";
        item.Tooltip = _tooltip.Text ?? "";
        item.ShortcutKey = (_shortcut.Text ?? "").Trim();
        item.Kind = (ItemKind)Math.Clamp(_kind.SelectedIndex, 0, 5);
        item.RunAsAdmin = _admin.IsChecked == true;
        item.FocusIfRunning = _focus.IsChecked == true;
        item.FolderMode = (FolderOpen)Math.Clamp(_folderMode.SelectedIndex, 0, 2);
        item.WindowState = _window.SelectedIndex switch { 1 => "maximized", 2 => "minimized", _ => "normal" };
        item.SpecialAction = _kind.SelectedIndex == 5
            ? SpecialKeys[Math.Clamp(_special.SelectedIndex, 0, SpecialKeys.Length - 1)]
            : "";
        item.Chain = (_chain.Text ?? "")
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line =>
            {
                var parts = line.Split('|');
                var delay = 0;
                if (parts.Length > 1) int.TryParse(parts[1].Trim(), out delay);
                return new ChainStep { Target = parts[0].Trim(), DelayMs = Math.Clamp(delay, 0, 60000) };
            })
            .Where(step => !string.IsNullOrWhiteSpace(step.Target))
            .ToList();
        return item;
    }
}

public sealed class SettingsWindow : Window
{
    private readonly Store _store;
    private readonly string _dataPath;
    private readonly Palette _p;
    private readonly bool _rtl;
    private readonly ComboBox _lang = new();
    private readonly ComboBox _theme = new();
    private readonly TextBox _hotkey = new();
    private readonly TextBox _autohide = new();
    private readonly CheckBox _corner = new();
    private readonly CheckBox _desktop = new();
    private readonly CheckBox _startup = new();
    private readonly CheckBox _loop = new();
    private readonly CheckBox _savepin = new();
    private readonly CheckBox _searchtip = new();
    private readonly CheckBox _closesearch = new();
    private readonly TextBlock _note = new();
    private bool _changed;

    public SettingsWindow(Store store, string dataPath, bool rtl, Palette? palette = null)
    {
        _store = store;
        _dataPath = dataPath;
        _rtl = rtl;
        _p = palette ?? Palette.Dark;
        Width = 480;
        SizeToContent = SizeToContent.Height;
        MaxHeight = 820;
        CanResize = false;
        SystemDecorations = SystemDecorations.None;
        Background = Brushes.Transparent;
        FontFamily = Ui.Font;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var lang = store.Settings.Language;
        _lang.Items.Add(new ComboBoxItem { Content = "العربية" });
        _lang.Items.Add(new ComboBoxItem { Content = "English" });
        _lang.SelectedIndex = lang == "ar" ? 0 : 1;
        _lang.Background = _p.B(_p.Tile);
        _lang.HorizontalAlignment = HorizontalAlignment.Stretch;

        foreach (var name in Palette.Names) _theme.Items.Add(new ComboBoxItem { Content = I18n.T(lang, "theme." + name) });
        var themeIndex = Array.IndexOf(Palette.Names, store.Settings.Theme);
        _theme.SelectedIndex = themeIndex < 0 ? 0 : themeIndex;
        _theme.Background = _p.B(_p.Tile);
        _theme.HorizontalAlignment = HorizontalAlignment.Stretch;

        foreach (var box in new[] { _hotkey, _autohide })
        {
            box.FontSize = 12.5;
            box.Padding = new Thickness(8, 6, 8, 6);
            box.Background = _p.B(_p.Tile);
            box.Foreground = _p.TextBrush;
            box.BorderBrush = _p.B(_p.Line);
        }
        _hotkey.Text = store.Settings.Hotkey;
        _autohide.Text = store.Settings.AutoHideMs.ToString();

        _corner.Content = I18n.T(lang, "settings.corner");
        _desktop.Content = I18n.T(lang, "settings.desktop");
        _startup.Content = I18n.T(lang, "settings.startup");
        foreach (var cb in new[] { _corner, _desktop, _startup })
        {
            cb.Foreground = _p.DimBrush;
            cb.FontSize = 12;
            cb.FlowDirection = _rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        }
        _loop.Content = I18n.T(lang, "settings.loop");
        _savepin.Content = I18n.T(lang, "settings.savepin");
        _searchtip.Content = I18n.T(lang, "settings.searchtooltip");
        _closesearch.Content = I18n.T(lang, "settings.closesearch");
        foreach (var cb in new[] { _loop, _savepin, _searchtip, _closesearch })
        {
            cb.Foreground = _p.DimBrush;
            cb.FontSize = 12;
            cb.FlowDirection = _rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        }
        _loop.IsChecked = store.Settings.LoopPages;
        _savepin.IsChecked = store.Settings.Pinned;
        _searchtip.IsChecked = store.Settings.SearchTooltips;
        _closesearch.IsChecked = store.Settings.CloseSearchAfterLaunch;
        _corner.IsChecked = store.Settings.CornerTrigger;
        _desktop.IsChecked = store.Settings.DesktopDoubleClick;
        _startup.IsChecked = store.Settings.StartWithWindows;

        _note.FontSize = 11;
        _note.Foreground = _p.DimBrush;
        _note.FontFamily = Ui.Font;

        var backup = new Button
        {
            Content = I18n.T(lang, "settings.backup"),
            Background = _p.B(_p.Tile),
            Foreground = _p.TextBrush,
            Padding = new Thickness(12, 5, 12, 5),
            CornerRadius = new CornerRadius(7),
            BorderThickness = new Thickness(0)
        };
        backup.Click += (_, _) =>
        {
            var file = StoreIO.Backup(_store, _dataPath);
            _note.Text = I18n.T(lang, "settings.backup.done") + ": " + System.IO.Path.GetFileName(file);
        };
        var restore = new Button
        {
            Content = I18n.T(lang, "settings.restore"),
            Background = _p.B(_p.Tile),
            Foreground = _p.TextBrush,
            Padding = new Thickness(12, 5, 12, 5),
            CornerRadius = new CornerRadius(7),
            BorderThickness = new Thickness(0)
        };
        restore.Click += (_, _) =>
        {
            var list = StoreIO.ListBackups(_dataPath);
            if (list.Count == 0) return;
            var restored = StoreIO.Restore(list[0]);
            ItemOps.CopyInto(restored, _store);
            _changed = true;
            _note.Text = I18n.T(lang, "settings.restore.done") + ": " + System.IO.Path.GetFileName(list[0]);
        };

        var save = new Button
        {
            Content = I18n.T(lang, "save"),
            Background = _p.B(_p.Accent),
            Foreground = Brushes.White,
            Padding = new Thickness(16, 6, 16, 6),
            CornerRadius = new CornerRadius(7),
            BorderThickness = new Thickness(0)
        };
        save.Click += (_, _) =>
        {
            _store.Settings.Language = _lang.SelectedIndex == 0 ? "ar" : "en";
            _store.Settings.Theme = Palette.Names[Math.Clamp(_theme.SelectedIndex, 0, Palette.Names.Length - 1)];
            _store.Settings.Hotkey = _hotkey.Text ?? "Ctrl+Alt+Space";
            if (int.TryParse(_autohide.Text, out var ms)) _store.Settings.AutoHideMs = Math.Clamp(ms, 100, 5000);
            _store.Settings.CornerTrigger = _corner.IsChecked == true;
            _store.Settings.DesktopDoubleClick = _desktop.IsChecked == true;
            _store.Settings.StartWithWindows = _startup.IsChecked == true;
            _store.Settings.LoopPages = _loop.IsChecked == true;
            _store.Settings.Pinned = _savepin.IsChecked == true;
            _store.Settings.SearchTooltips = _searchtip.IsChecked == true;
            _store.Settings.CloseSearchAfterLaunch = _closesearch.IsChecked == true;
            _changed = true;
            Close(true);
        };

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(20, 4, 20, 18)
        };
        buttons.Children.Add(backup);
        buttons.Children.Add(restore);
        buttons.Children.Add(save);

        var stack = new StackPanel { Margin = new Thickness(20, 16, 20, 8), Spacing = 6 };
        stack.Children.Add(Ui.Text(I18n.T(lang, "settings"), 14, _p.TextBrush, FontWeight.SemiBold, _rtl));
        stack.Children.Add(Row(I18n.T(lang, "settings.language"), _lang, lang));
        stack.Children.Add(Row(I18n.T(lang, "settings.theme"), _theme, lang));
        stack.Children.Add(Row(I18n.T(lang, "settings.hotkey"), _hotkey, lang));
        stack.Children.Add(Row(I18n.T(lang, "settings.autohide"), _autohide, lang));
        foreach (var cb in new[] { _corner, _desktop, _startup, _loop, _savepin, _searchtip, _closesearch })
        {
            if (cb.Content is string text)
            {
                cb.Content = new TextBlock
                {
                    Text = text,
                    FontSize = 12,
                    TextWrapping = TextWrapping.Wrap,
                    FlowDirection = _rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight
                };
            }
        }
        stack.Children.Add(_corner);
        stack.Children.Add(_desktop);
        stack.Children.Add(_startup);
        stack.Children.Add(_loop);
        stack.Children.Add(_savepin);
        stack.Children.Add(_searchtip);
        stack.Children.Add(_closesearch);
        stack.Children.Add(_note);

        var root = new DockPanel();
        DockPanel.SetDock(buttons, Dock.Bottom);
        root.Children.Add(buttons);
        root.Children.Add(new ScrollViewer { Content = stack, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled });

        Content = new Border
        {
            Background = _p.B(_p.Window),
            BorderBrush = _p.B(_p.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Child = root
        };

        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(_changed); };
    }

    private Control Row(string label, Control input, string lang)
    {
        var panel = new StackPanel { Spacing = 4 };
        panel.Children.Add(Ui.Text(label, 12, _p.DimBrush, FontWeight.Normal, _rtl));
        panel.Children.Add(input);
        return panel;
    }
}

/// <summary>The maintenance list of every shortcut letter in use, copyable the way CLaunch's hotkey list is.</summary>
public sealed class HotkeyListWindow : Window
{
    public HotkeyListWindow(string lang, bool rtl, Palette palette, List<string> rows)
    {
        var p = palette;
        Width = 400;
        Height = 420;
        CanResize = false;
        SystemDecorations = SystemDecorations.None;
        Background = Brushes.Transparent;
        FontFamily = Ui.Font;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var body = new TextBox
        {
            Text = rows.Count == 0 ? I18n.T(lang, "recent.none") : string.Join("\n", rows),
            IsReadOnly = true,
            AcceptsReturn = true,
            FontSize = 12.5,
            FontFamily = Ui.Font,
            Padding = new Thickness(10),
            Background = p.B(p.Tile),
            Foreground = p.TextBrush,
            BorderBrush = p.B(p.Line),
            FlowDirection = FlowDirection.LeftToRight,
            Height = 290
        };

        var close = new Button
        {
            Content = I18n.T(lang, "close"),
            Background = p.B(p.Accent),
            Foreground = p.B(p.AccentText),
            Padding = new Thickness(16, 6, 16, 6),
            CornerRadius = new CornerRadius(7),
            BorderThickness = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Right
        };
        close.Click += (_, _) => Close();

        var stack = new StackPanel { Margin = new Thickness(18), Spacing = 10 };
        stack.Children.Add(Ui.Text(I18n.T(lang, "hotkey.list"), 14, p.TextBrush, FontWeight.SemiBold, rtl));
        stack.Children.Add(body);
        stack.Children.Add(close);

        Content = new Border
        {
            Background = p.B(p.Window),
            BorderBrush = p.B(p.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Child = stack
        };

        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
    }
}
