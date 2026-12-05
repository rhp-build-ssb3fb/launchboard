using System;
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

    public TextPromptWindow(string title, string value, bool rtl)
    {
        var p = Palette.Dark;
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
    private readonly CheckBox _admin = new();
    private readonly bool _rtl;
    private readonly Palette _p = Palette.Dark;
    private readonly LauncherItem? _original;

    public ItemDialogWindow(string lang, LauncherItem? item)
    {
        _rtl = I18n.IsRtl(lang);
        _original = item;
        Width = 520;
        Height = 650;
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
        _kind.SelectedIndex = (int)source.Kind;
        _kind.Background = _p.B(_p.Tile);

        _admin.Content = I18n.T(lang, "field.admin");
        _admin.Foreground = _p.DimBrush;
        _admin.FontSize = 12;
        _admin.FlowDirection = _rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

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

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(cancel);
        buttons.Children.Add(save);

        var stack = new StackPanel { Margin = new Thickness(20), Spacing = 8 };
        stack.Children.Add(Ui.Text(item is null ? I18n.T(lang, "add.item") : I18n.T(lang, "properties"), 14, _p.TextBrush, FontWeight.SemiBold, _rtl));
        stack.Children.Add(Field(lang, "field.name", _name));
        stack.Children.Add(Field(lang, "field.target", _target));
        var kindRow = new StackPanel { Spacing = 4 };
        kindRow.Children.Add(Ui.Text(I18n.T(lang, "field.kind"), 11, _p.DimBrush, FontWeight.Normal, _rtl));
        kindRow.Children.Add(_kind);
        stack.Children.Add(kindRow);
        stack.Children.Add(Field(lang, "field.args", _args));
        stack.Children.Add(Field(lang, "field.workdir", _workdir));
        stack.Children.Add(Field(lang, "field.alias", _alias));
        stack.Children.Add(Field(lang, "field.tooltip", _tooltip));
        stack.Children.Add(Field(lang, "field.shortcut", _shortcut));
        stack.Children.Add(_admin);
        stack.Children.Add(buttons);

        Content = new Border
        {
            Background = _p.B(_p.Window),
            BorderBrush = _p.B(_p.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Child = new ScrollViewer { Content = stack }
        };

        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) Close(null);
        };
    }

    private Control Field(string lang, string key, Control input)
    {
        var panel = new StackPanel { Spacing = 4 };
        panel.Children.Add(Ui.Text(I18n.T(lang, key), 11, _p.DimBrush, FontWeight.Normal, _rtl));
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
        item.Kind = (ItemKind)Math.Clamp(_kind.SelectedIndex, 0, 4);
        item.RunAsAdmin = _admin.IsChecked == true;
        return item;
    }
}

public sealed class SettingsWindow : Window
{
    private readonly Store _store;
    private readonly string _dataPath;
    private readonly Palette _p = Palette.Dark;
    private readonly bool _rtl;
    private readonly ComboBox _lang = new();
    private readonly ComboBox _theme = new();
    private readonly TextBox _hotkey = new();
    private readonly TextBox _autohide = new();
    private readonly CheckBox _corner = new();
    private readonly CheckBox _desktop = new();
    private readonly CheckBox _startup = new();
    private readonly TextBlock _note = new();
    private bool _changed;

    public SettingsWindow(Store store, string dataPath, bool rtl)
    {
        _store = store;
        _dataPath = dataPath;
        _rtl = rtl;
        Width = 480;
        Height = 560;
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

        _theme.Items.Add(new ComboBoxItem { Content = I18n.T(lang, "theme.dark") });
        _theme.Items.Add(new ComboBoxItem { Content = I18n.T(lang, "theme.light") });
        _theme.SelectedIndex = store.Settings.Theme == "light" ? 1 : 0;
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
            _store.Settings.Theme = _theme.SelectedIndex == 1 ? "light" : "dark";
            _store.Settings.Hotkey = _hotkey.Text ?? "Ctrl+Alt+Space";
            if (int.TryParse(_autohide.Text, out var ms)) _store.Settings.AutoHideMs = Math.Clamp(ms, 100, 5000);
            _store.Settings.CornerTrigger = _corner.IsChecked == true;
            _store.Settings.DesktopDoubleClick = _desktop.IsChecked == true;
            _store.Settings.StartWithWindows = _startup.IsChecked == true;
            _changed = true;
            Close(true);
        };

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        buttons.Children.Add(backup);
        buttons.Children.Add(restore);
        buttons.Children.Add(save);

        var stack = new StackPanel { Margin = new Thickness(20), Spacing = 8 };
        stack.Children.Add(Ui.Text(I18n.T(lang, "settings"), 14, _p.TextBrush, FontWeight.SemiBold, _rtl));
        stack.Children.Add(Row(I18n.T(lang, "settings.language"), _lang, lang));
        stack.Children.Add(Row(I18n.T(lang, "settings.theme"), _theme, lang));
        stack.Children.Add(Row(I18n.T(lang, "settings.hotkey"), _hotkey, lang));
        stack.Children.Add(Row(I18n.T(lang, "settings.autohide"), _autohide, lang));
        stack.Children.Add(_corner);
        stack.Children.Add(_desktop);
        stack.Children.Add(_startup);
        stack.Children.Add(_note);
        stack.Children.Add(buttons);

        Content = new Border
        {
            Background = _p.B(_p.Window),
            BorderBrush = _p.B(_p.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Child = new ScrollViewer { Content = stack }
        };

        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(_changed); };
    }

    private Control Row(string label, Control input, string lang)
    {
        var panel = new StackPanel { Spacing = 4 };
        panel.Children.Add(Ui.Text(label, 11, _p.DimBrush, FontWeight.Normal, _rtl));
        panel.Children.Add(input);
        return panel;
    }
}
