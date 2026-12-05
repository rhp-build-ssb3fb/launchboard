using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using LaunchBoard.Core;

namespace LaunchBoard.Ui;

public sealed record RenderState(
    double Scale = 1.0,
    string Lang = "ar",
    string Theme = "dark",
    int PageIndex = 0,
    string SearchQuery = "",
    int[]? Selected = null,
    int GhostCount = 0,
    string Caption = "");

public sealed class MainWindow : Window
{
    private readonly Store _store;
    private readonly string _dataPath;
    private readonly UndoStack _undo = new();
    private Palette _p;
    private double _scale;

    private readonly StackPanel _tabs = new() { Orientation = Orientation.Horizontal, Spacing = 6 };
    private readonly TextBox _search = new();
    private readonly Canvas _canvas = new();
    private readonly Canvas _overlay = new();
    private readonly StackPanel _results = new() { Spacing = 2 };
    private readonly ScrollViewer _resultsScroll;
    private readonly Grid _content = new();
    private readonly StackPanel _statusLeft = new() { Orientation = Orientation.Horizontal, Spacing = 6 };
    private Border _footerBar = new();
    private readonly TextBlock _statusRight = new();
    private readonly StackPanel _footerRight = new() { Orientation = Orientation.Horizontal, Spacing = 4 };
    private readonly Border _titleBar;
    private Grid _titleGrid = null!;
    private Grid _footerGrid = null!;
    private readonly TextBlock _caption = new();
    private readonly Border _searchShell;
    private readonly TextBlock _titleText = new();

    private readonly List<(Border Tile, LauncherItem Item, int Index)> _tiles = new();
    private readonly HashSet<string> _selected = new();
    private string _anchorId = "";
    private int _resultIndex = -1;
    private List<SearchHit> _hits = new();
    private bool _pinned;
    private bool _dragging;
    private string _dragAnchorId = "";
    private Point _dragStart;
    private Border? _ghost;
    private DateTime _lastClick = DateTime.MinValue;
    private string _lastClickId = "";
    private bool _ready;

    public Store Store => _store;
    public double CurrentScale => _scale;

    public MainWindow(Store store, string dataPath)
    {
        _store = store;
        _dataPath = dataPath;
        _scale = LayoutEngine.ClampScale(store.Settings.Scale <= 0 ? 1.0 : store.Settings.Scale);
        _p = Palette.For(store.Settings.Theme);

        Title = "LaunchBoard";
        SystemDecorations = SystemDecorations.None;
        CanResize = false;
        ShowInTaskbar = true;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = Brushes.Transparent;
        FontFamily = Ui.Font;

        _resultsScroll = new ScrollViewer
        {
            Content = _results,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled
        };
        _resultsScroll.IsVisible = false;

        _content.Children.Add(_canvas);
        _content.Children.Add(_overlay);
        _content.Children.Add(_resultsScroll);

        _titleBar = BuildTitleBar();
        _searchShell = BuildSearchRow();

        Content = BuildRoot();
        _ready = true;
        RefreshAll();
    }

    private bool Rtl => I18n.IsRtl(_store.Settings.Language);
    private string L(string key) => I18n.T(_store.Settings.Language, key);

    private Control BuildRoot()
    {
        var stack = new StackPanel { Orientation = Orientation.Vertical };
        stack.Children.Add(_titleBar);
        stack.Children.Add(new Border
        {
            Padding = new Thickness(10, 2, 10, 6),
            Child = new ScrollViewer
            {
                Content = _tabs,
                HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Hidden,
                VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled
            }
        });
        stack.Children.Add(_searchShell);
        stack.Children.Add(_content);
        stack.Children.Add(BuildFooter());

        return new Border
        {
            Background = _p.B(_p.Window),
            BorderBrush = _p.B(_p.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14),
            ClipToBounds = true,
            Child = stack
        };
    }

    private Border BuildTitleBar()
    {
        var bar = new Border
        {
            Height = 34 * _scale,
            Padding = new Thickness(12, 0, 8, 0),
            Background = _p.B(_p.Surface),
            BorderBrush = _p.B(_p.Line),
            BorderThickness = new Thickness(0, 0, 0, 1)
        };
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), FlowDirection = Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight };
        _titleGrid = grid;
        _titleText.Text = L("app.name");
        _titleText.Foreground = _p.TextBrush;
        _titleText.FontFamily = Ui.Font;
        _titleText.FontSize = 12.5 * _scale;
        _titleText.FontWeight = FontWeight.SemiBold;
        _titleText.VerticalAlignment = VerticalAlignment.Center;
        var title = _titleText;
        var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        left.Children.Add(title);

        _caption.FontSize = 11.5 * _scale;
        _caption.Foreground = _p.DimBrush;
        _caption.FontFamily = Ui.Font;
        _caption.VerticalAlignment = VerticalAlignment.Center;
        _caption.Margin = new Thickness(14, 0, 0, 0);
        _caption.TextTrimming = TextTrimming.CharacterEllipsis;

        var right = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        right.Children.Add(IconButton(Glyphs.Pin, L("pin"), () => { _pinned = !_pinned; RefreshStatus(); }));
        right.Children.Add(IconButton(Glyphs.Gear, L("settings"), OpenSettings));
        right.Children.Add(IconButton(Glyphs.Close, L("close"), Hide));

        Grid.SetColumn(left, 0);
        Grid.SetColumn(_caption, 1);
        Grid.SetColumn(right, 2);
        grid.Children.Add(left);
        grid.Children.Add(_caption);
        grid.Children.Add(right);
        bar.Child = grid;
        bar.PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) BeginMoveDrag(e);
        };
        return bar;
    }

    private Button IconButton(string glyph, string tip, Action onClick)
    {
        var b = new Button
        {
            Content = Glyphs.Make(glyph, _p.DimBrush, 15 * _scale, 1.5),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(6),
            CornerRadius = new CornerRadius(6),
            Width = 28 * _scale, Height = 26 * _scale
        };
        ToolTip.SetTip(b, tip);
        b.Click += (_, _) => onClick();
        return b;
    }

    private Border BuildSearchRow()
    {
        _search.Watermark = L("search.placeholder");
        _search.FontSize = 13 * _scale;
        _search.FontFamily = Ui.Font;
        _search.Foreground = _p.TextBrush;
        _search.Background = Brushes.Transparent;
        _search.BorderThickness = new Thickness(0);
        _search.Padding = new Thickness(4, 6, 4, 6);
        _search.FlowDirection = Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        _search.TextChanged += (_, _) => { if (_ready) RefreshResults(); };

        var icon = Glyphs.Make(Glyphs.Search, _p.DimBrush, 14 * _scale, 1.7);
        icon.Margin = new Thickness(8, 0, 4, 0);

        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        if (Rtl)
        {
            Grid.SetColumn(icon, 1);
            row.Children.Add(icon);
            Grid.SetColumn(_search, 0);
            row.Children.Add(_search);
        }
        else
        {
            row.Children.Add(icon);
            Grid.SetColumn(_search, 1);
            row.Children.Add(_search);
        }

        return new Border
        {
            Margin = new Thickness(10, 0, 10, 6),
            Height = 36 * _scale,
            Background = _p.B(_p.Tile),
            BorderBrush = _p.B(_p.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(9 * _scale),
            Child = row
        };
    }

    private Border BuildFooter()
    {
        _statusLeft.VerticalAlignment = VerticalAlignment.Center;
        _statusLeft.Margin = new Thickness(14, 0, 0, 0);

        _statusRight.FontSize = 11 * _scale;
        _statusRight.Foreground = _p.DimBrush;
        _statusRight.FontFamily = Ui.Font;
        _statusRight.VerticalAlignment = VerticalAlignment.Center;

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), FlowDirection = Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight };
        _footerGrid = grid;
        grid.Children.Add(_statusLeft);
        Grid.SetColumn(_footerRight, 1);
        _footerRight.Margin = new Thickness(0, 0, 10, 0);
        _footerRight.VerticalAlignment = VerticalAlignment.Center;
        grid.Children.Add(_footerRight);

        _footerBar = new Border
        {
            Height = 34 * _scale,
            Background = _p.B(_p.Surface),
            BorderBrush = _p.B(_p.Line),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Child = grid
        };
        return _footerBar;
    }

    /// <summary>One piece of footer text. Each piece keeps its own direction so mixed Arabic and English never share a run.</summary>
    private TextBlock StatusText(string text)
    {
        var arabic = text.Any(c => c >= '\u0600' && c <= '\u06FF');
        return new TextBlock
        {
            Text = text,
            FontSize = 11 * _scale,
            FontFamily = Ui.Font,
            Foreground = _p.DimBrush,
            VerticalAlignment = VerticalAlignment.Center,
            FlowDirection = arabic ? FlowDirection.RightToLeft : FlowDirection.LeftToRight
        };
    }

    private Button TextButton(string text, Action onClick, bool accent = false)
    {
        var b = new Button
        {
            Content = Ui.Text(text, 11 * _scale, accent ? Brushes.White : _p.DimBrush, FontWeight.Medium),
            Background = accent ? _p.B(_p.Accent) : Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(9, 4, 9, 4),
            CornerRadius = new CornerRadius(6),
            VerticalAlignment = VerticalAlignment.Center
        };
        b.Click += (_, _) => onClick();
        return b;
    }

    // ---------- refresh ----------

    public void RefreshAll()
    {
        _p = Palette.For(_store.Settings.Theme);
        _scale = LayoutEngine.ClampScale(_scale);
        _store.Settings.Scale = _scale;
        RefreshChromeText();
        RefreshTabs();
        RefreshGrid();
        RefreshResults();
        RefreshStatus();
        ApplySize();
    }

    private void RefreshChromeText()
    {
        if (Application.Current is not null)
            Application.Current.RequestedThemeVariant = _store.Settings.Theme == "light" ? ThemeVariant.Light : ThemeVariant.Dark;

        ApplyDirection();
        _titleText.Text = L("app.name");
        _titleText.Foreground = _p.TextBrush;
        _caption.Foreground = _p.DimBrush;
        _titleBar.Background = _p.B(_p.Surface);
        _titleBar.BorderBrush = _p.B(_p.Line);

        _search.Watermark = L("search.placeholder");
        _search.Foreground = _p.TextBrush;
        _search.FlowDirection = Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        _searchShell.Background = _p.B(_p.Tile);
        _searchShell.BorderBrush = _p.B(_p.Line);
        _footerBar.Background = _p.B(_p.Surface);
        _footerBar.BorderBrush = _p.B(_p.Line);

        if (Content is Border root)
        {
            root.Background = _p.B(_p.Window);
            root.BorderBrush = _p.B(_p.Line);
        }
    }

    /// <summary>
    /// Re-applies the layout direction to the chrome that is built once at startup, so switching the
    /// interface language mirrors the title bar and the footer straight away instead of after a restart.
    /// </summary>
    private void ApplyDirection()
    {
        var dir = Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        if (_titleGrid is not null) _titleGrid.FlowDirection = dir;
        if (_footerGrid is not null) _footerGrid.FlowDirection = dir;
        var lead = new Thickness(14, 0, 0, 0);
        var trail = new Thickness(0, 0, 14, 0);
        _caption.Margin = Rtl ? trail : lead;
        _statusLeft.Margin = Rtl ? trail : lead;
        _footerRight.Margin = Rtl ? new Thickness(10, 0, 0, 0) : new Thickness(0, 0, 10, 0);
    }

    private void RefreshTabs()
    {
        _tabs.Children.Clear();
        for (var i = 0; i < _store.Pages.Count; i++)
        {
            var index = i;
            var page = _store.Pages[i];
            var active = i == _store.ActivePage;
            var tab = new Border
            {
                Padding = new Thickness(11 * _scale, 4 * _scale, 11 * _scale, 4 * _scale),
                CornerRadius = new CornerRadius(7 * _scale),
                Background = active ? _p.B(_p.Accent) : _p.B(_p.Tile),
                BorderBrush = _p.B(active ? _p.Accent : _p.Line),
                BorderThickness = new Thickness(1),
                Cursor = new Cursor(StandardCursorType.Hand),
                Child = Ui.Text(page.Name, 11.5 * _scale, active ? Brushes.White : _p.DimBrush, active ? FontWeight.SemiBold : FontWeight.Normal, Rtl)
            };
            tab.PointerPressed += (_, e) =>
            {
                if (e.GetCurrentPoint(this).Properties.IsRightButtonPressed)
                {
                    ShowPageMenu(index);
                    e.Handled = true;
                    return;
                }
                if (_dragging && _selected.Count > 0)
                {
                    MoveSelectionToPage(_store.Pages[index].Id);
                    e.Handled = true;
                    return;
                }
                _store.ActivePage = index;
                _selected.Clear();
                RefreshTabs();
                RefreshGrid();
                RefreshStatus();
                Save();
            };
            _tabs.Children.Add(tab);
        }
        var add = new Border
        {
            Padding = new Thickness(8 * _scale, 4 * _scale, 8 * _scale, 4 * _scale),
            CornerRadius = new CornerRadius(7 * _scale),
            Background = Brushes.Transparent,
            BorderBrush = _p.B(_p.Line),
            BorderThickness = new Thickness(1),
            Cursor = new Cursor(StandardCursorType.Hand),
            Child = Glyphs.Make(Glyphs.Plus, _p.DimBrush, 11 * _scale, 1.6)
        };
        add.PointerPressed += (_, _) => AddPage();
        _tabs.Children.Add(add);
    }

    private void ShowPageMenu(int index)
    {
        var menu = new ContextMenu();
        var rename = new MenuItem { Header = L("page.rename") };
        rename.Click += (_, _) => RenamePage(index);
        var del = new MenuItem { Header = L("page.delete") };
        del.Click += (_, _) => DeletePage(index);
        menu.Items.Add(rename);
        menu.Items.Add(del);
        menu.Open(_tabs);
    }

    private void RefreshGrid()
    {
        _canvas.Children.Clear();
        _tiles.Clear();
        var page = _store.Active;
        var m = LayoutEngine.Metrics(_scale);
        var rows = Math.Max(1, _store.Settings.Rows);
        var cols = Math.Max(1, _store.Settings.Columns);

        for (var i = 0; i < page.Items.Count; i++)
        {
            var item = page.Items[i];
            var index = i;
            var tile = BuildTile(item, index, m);
            _tiles.Add((tile, item, index));
            _canvas.Children.Add(tile);
        }

        _canvas.Width = LayoutEngine.ContentWidth(cols, m);
        _canvas.Height = LayoutEngine.ContentHeight(rows, m);
    }

    private Border BuildTile(LauncherItem item, int index, Metrics m)
    {
        var (row, col) = LayoutEngine.Cell(index, _store.Settings.Columns);
        var selected = _selected.Contains(item.Id);
        var accent = Glyphs.ColorFor(item.Kind);

        var tile = new Border
        {
            Width = m.Button,
            Height = m.Button,
            CornerRadius = new CornerRadius(m.Radius),
            Background = _p.B(selected ? Blend(_p.TileHover, _p.Accent, 0.18) : _p.Tile),
            BorderBrush = _p.B(selected ? _p.Accent : _p.Line),
            BorderThickness = new Thickness(selected ? 2 : 1),
            Cursor = new Cursor(StandardCursorType.Hand),
            ClipToBounds = true
        };

        var iconBox = new Border
        {
            Width = m.Button * 0.44, Height = m.Button * 0.44,
            CornerRadius = new CornerRadius(m.Button * 0.16),
            Background = new SolidColorBrush(Color.FromArgb(38, accent.R, accent.G, accent.B)),
            HorizontalAlignment = HorizontalAlignment.Center,
            Child = Glyphs.Make(Glyphs.For(item.Kind), new SolidColorBrush(accent), m.Icon, Math.Max(1.4, 1.9 * _scale))
        };

        var realIcon = Platform.IconCache.Get(item.Target);
        if (realIcon is not null)
        {
            iconBox.Child = new Image
            {
                Source = realIcon,
                Width = m.Button * 0.40,
                Height = m.Button * 0.40,
                Stretch = Stretch.Uniform
            };
        }

        var name = new TextBlock
        {
            Text = item.Name,
            FontSize = Math.Round(m.Font * 0.94, 1),
            FontFamily = Ui.Font,
            Foreground = _p.TextBrush,
            TextWrapping = TextWrapping.Wrap,
            TextAlignment = TextAlignment.Center,
            MaxLines = 2,
            TextTrimming = TextTrimming.CharacterEllipsis,
            HorizontalAlignment = HorizontalAlignment.Center,
            FlowDirection = Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight
        };

        var stack = new StackPanel
        {
            Spacing = m.Button * 0.045,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(m.Button * 0.07, 0, m.Button * 0.07, 0)
        };
        stack.Children.Add(iconBox);
        stack.Children.Add(name);

        var host = new Grid();
        host.Children.Add(stack);

        if (!string.IsNullOrEmpty(item.ShortcutKey))
        {
            var badge = new Border
            {
                Background = _p.B(_p.Window),
                BorderBrush = _p.B(_p.Line),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(4, 1, 4, 1),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(5, 5, 0, 0),
                Child = Ui.PathText(item.ShortcutKey.ToUpperInvariant(), Math.Max(8.5, m.Font * 0.78), _p.DimBrush)
            };
            host.Children.Add(badge);
        }

        if (selected)
        {
            var check = new Border
            {
                Width = 16 * _scale, Height = 16 * _scale,
                CornerRadius = new CornerRadius(8 * _scale),
                Background = _p.B(_p.Accent),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 5, 5, 0),
                Child = Glyphs.Make(Glyphs.Check, Brushes.White, 9 * _scale, 2.0)
            };
            host.Children.Add(check);
        }

        tile.Child = host;

        Canvas.SetLeft(tile, m.Pad + col * m.Cell);
        Canvas.SetTop(tile, m.Pad + row * m.Cell);

        tile.PointerPressed += (_, e) => OnTilePressed(e, item, index);
        tile.PointerMoved += (_, e) => OnTileMoved(e, item);
        tile.PointerReleased += (_, e) => OnTileReleased(e, item, index);
        tile.DoubleTapped += (_, _) => Launch(item);
        return tile;
    }

    private static Color Blend(Color a, Color b, double t)
    {
        return Color.FromArgb(
            (byte)(a.A + (b.A - a.A) * t),
            (byte)(a.R + (b.R - a.R) * t),
            (byte)(a.G + (b.G - a.G) * t),
            (byte)(a.B + (b.B - a.B) * t));
    }

    private void OnTilePressed(PointerPressedEventArgs e, LauncherItem item, int index)
    {
        var point = e.GetCurrentPoint(this);
        if (point.Properties.IsRightButtonPressed)
        {
            if (!_selected.Contains(item.Id))
            {
                _selected.Clear();
                _selected.Add(item.Id);
                RefreshGrid();
                RefreshStatus();
            }
            ShowItemMenu(item);
            e.Handled = true;
            return;
        }

        _dragAnchorId = item.Id;
        _dragStart = e.GetPosition(_canvas);
        if (e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            if (!_selected.Remove(item.Id)) _selected.Add(item.Id);
            _anchorId = item.Id;
        }
        else if (e.KeyModifiers.HasFlag(KeyModifiers.Shift) && !string.IsNullOrEmpty(_anchorId))
        {
            var items = _store.Active.Items;
            var a = items.FindIndex(i => i.Id == _anchorId);
            var b = index;
            if (a >= 0)
            {
                _selected.Clear();
                for (var i = Math.Min(a, b); i <= Math.Max(a, b); i++) _selected.Add(items[i].Id);
            }
        }
        else if (!_selected.Contains(item.Id))
        {
            _selected.Clear();
            _selected.Add(item.Id);
            _anchorId = item.Id;
        }
        RefreshGrid();
        RefreshStatus();
    }

    private void OnTileMoved(PointerEventArgs e, LauncherItem item)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        var pos = e.GetPosition(_canvas);
        if (!_dragging)
        {
            if (Math.Abs(pos.X - _dragStart.X) < 6 && Math.Abs(pos.Y - _dragStart.Y) < 6) return;
            _dragging = true;
            ShowGhost(_selected.Count);
        }
        MoveGhost(pos);
    }

    private void OnTileReleased(PointerReleasedEventArgs e, LauncherItem item, int index)
    {
        if (_dragging)
        {
            _dragging = false;
            HideGhost();
            var pos = e.GetPosition(_canvas);
            var target = HitTestTile(pos);
            var page = _store.Active;
            var ids = page.Items.Where(i => _selected.Contains(i.Id)).Select(i => i.Id).ToList();
            if (ids.Count > 0)
            {
                var insert = target is null ? page.Items.Count : target.Value.Index;
                if (target is not null && ids.Contains(target.Value.Item.Id)) { RefreshGrid(); return; }
                _undo.Push("move", _store);
                ItemOps.MoveMany(_store, page.Id, ids, page.Id, insert);
                Save();
                RefreshGrid();
                RefreshStatus();
            }
            return;
        }

        var now = DateTime.UtcNow;
        if (_lastClickId == item.Id && (now - _lastClick).TotalMilliseconds < 420)
        {
            _lastClick = DateTime.MinValue;
            if (item.IsMenu)
            {
                var tile = _tiles.FirstOrDefault(t => t.Item.Id == item.Id).Tile;
                if (tile is not null) ShowSubmenu(item, tile);
                else Launch(item);
            }
            else
            {
                Launch(item);
            }
            return;
        }
        _lastClick = now;
        _lastClickId = item.Id;
    }

    private (Border Tile, LauncherItem Item, int Index)? HitTestTile(Point p)
    {
        foreach (var t in _tiles)
        {
            if (t.Tile.Bounds.Contains(p)) return t;
        }
        return null;
    }

    private void ShowGhost(int count)
    {
        var m = LayoutEngine.Metrics(_scale);
        _ghost = new Border
        {
            Width = m.Button * 0.82,
            Height = m.Button * 0.82,
            CornerRadius = new CornerRadius(m.Radius),
            Background = new SolidColorBrush(Color.FromArgb(220, _p.Accent.R, _p.Accent.G, _p.Accent.B)),
            BorderBrush = Brushes.White,
            BorderThickness = new Thickness(2),
            IsHitTestVisible = false,
            Child = new TextBlock
            {
                Text = count.ToString(),
                FontSize = m.Font * 1.5,
                FontWeight = FontWeight.Bold,
                Foreground = Brushes.White,
                FontFamily = Ui.Font,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            }
        };
        _overlay.Children.Add(_ghost);
    }

    private void MoveGhost(Point p)
    {
        if (_ghost is null) return;
        Canvas.SetLeft(_ghost, p.X - _ghost.Width / 2);
        Canvas.SetTop(_ghost, p.Y - _ghost.Height / 2);
    }

    private void HideGhost()
    {
        if (_ghost is not null) _overlay.Children.Remove(_ghost);
        _ghost = null;
    }

    private void ShowItemMenu(LauncherItem item)
    {
        var menu = new ContextMenu();
        var open = new MenuItem { Header = L("open") };
        open.Click += (_, _) => Launch(item);
        var props = new MenuItem { Header = L("properties") };
        props.Click += (_, _) => OpenItemDialog(item);
        var rename = new MenuItem { Header = L("rename") };
        rename.Click += (_, _) => RenameItem(item);
        var move = new MenuItem { Header = L("move.to.page") };
        foreach (var page in _store.Pages.Where(p => p.Id != _store.Active.Id))
        {
            var target = page;
            var mi = new MenuItem { Header = target.Name };
            mi.Click += (_, _) => MoveSelectionToPage(target.Id);
            move.Items.Add(mi);
        }
        var group = new MenuItem { Header = L("group.submenu") };
        group.Click += (_, _) => GroupIntoSubmenu();
        var del = new MenuItem { Header = L("delete") };
        del.Click += (_, _) => DeleteSelection();
        menu.Items.Add(open);
        menu.Items.Add(props);
        menu.Items.Add(rename);
        if (move.Items.Count > 0) menu.Items.Add(move);
        menu.Items.Add(group);
        menu.Items.Add(del);
        menu.Open(this);
    }

    private void MoveSelectionToPage(string pageId)
    {
        var ids = _store.Active.Items.Where(i => _selected.Contains(i.Id)).Select(i => i.Id).ToList();
        if (ids.Count == 0) return;
        _undo.Push("move-page", _store);
        ItemOps.MoveMany(_store, _store.Active.Id, ids, pageId, int.MaxValue);
        _selected.Clear();
        Save();
        RefreshTabs();
        RefreshGrid();
        RefreshStatus();
    }

    private void DeleteSelection()
    {
        var ids = _store.Active.Items.Where(i => _selected.Contains(i.Id)).Select(i => i.Id).ToList();
        if (ids.Count == 0) return;
        _undo.Push("delete", _store);
        ItemOps.DeleteMany(_store, _store.Active.Id, ids);
        _selected.Clear();
        Save();
        RefreshGrid();
        RefreshStatus();
    }

    private void ShowSubmenu(LauncherItem menuItem, Control anchor)
    {
        var menu = new ContextMenu();
        if (menuItem.Children.Count == 0)
        {
            menu.Items.Add(new MenuItem { Header = "\u2014", IsEnabled = false });
        }
        foreach (var child in menuItem.Children)
        {
            var c = child;
            var mi = new MenuItem { Header = c.Name };
            mi.Click += (_, _) => Launch(c);
            menu.Items.Add(mi);
        }
        menu.Open(anchor);
    }

    private void GroupIntoSubmenu()
    {
        var page = _store.Active;
        var picked = page.Items.Where(i => _selected.Contains(i.Id)).ToList();
        if (picked.Count == 0) return;
        var dialog = new TextPromptWindow(L("group.submenu"), L("kind.menu"), Rtl);
        dialog.ShowDialog<string?>(this).ContinueWith(t =>
        {
            var name = t.Result;
            Dispatcher.UIThread.Post(() =>
            {
                _undo.Push("group", _store);
                var firstIndex = page.Items.FindIndex(i => picked.Any(p => p.Id == i.Id));
                var menu = new LauncherItem { Name = string.IsNullOrWhiteSpace(name) ? L("kind.menu") : name!, Kind = ItemKind.Menu };
                menu.Children.AddRange(picked);
                foreach (var it in picked) page.Items.Remove(it);
                page.Items.Insert(Math.Clamp(firstIndex, 0, page.Items.Count), menu);
                _selected.Clear();
                _selected.Add(menu.Id);
                Save();
                RefreshGrid();
                RefreshStatus();
            });
        });
    }

    private void RefreshResults()
    {
        var q = _search.Text ?? "";
        var active = !string.IsNullOrWhiteSpace(q);
        _resultsScroll.IsVisible = active;
        _canvas.IsVisible = !active;
        _hits = active ? SearchEngine.Search(_store, q) : new List<SearchHit>();
        _resultIndex = _hits.Count > 0 ? 0 : -1;
        _results.Children.Clear();
        if (!active) return;

        if (_hits.Count == 0)
        {
            _results.Children.Add(new Border
            {
                Padding = new Thickness(16, 18, 16, 18),
                Child = Ui.Text(L("search.none"), 12.5 * _scale, _p.DimBrush, FontWeight.Normal, Rtl)
            });
            return;
        }

        for (var i = 0; i < _hits.Count; i++)
        {
            var hit = _hits[i];
            var index = i;
            var selected = i == _resultIndex;
            var accent = Glyphs.ColorFor(hit.Item.Kind);
            var row = new Border
            {
                Padding = new Thickness(10 * _scale, 6 * _scale, 10 * _scale, 6 * _scale),
                CornerRadius = new CornerRadius(8 * _scale),
                Background = _p.B(selected ? Blend(_p.Tile, _p.Accent, 0.22) : _p.Tile),
                BorderBrush = _p.B(selected ? _p.Accent : Brushes.Transparent.Color),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(6, 1, 6, 1),
                Cursor = new Cursor(StandardCursorType.Hand)
            };
            var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), FlowDirection = Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight };
            var icon = new Border
            {
                Width = 26 * _scale, Height = 26 * _scale,
                CornerRadius = new CornerRadius(7 * _scale),
                Background = new SolidColorBrush(Color.FromArgb(38, accent.R, accent.G, accent.B)),
                Margin = new Thickness(0, 0, 9 * _scale, 0),
                Child = Glyphs.Make(Glyphs.For(hit.Item.Kind), new SolidColorBrush(accent), 13 * _scale, 1.6)
            };
            var texts = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center };
            texts.Children.Add(new TextBlock
            {
                Text = hit.Item.Name,
                FontSize = 12.5 * _scale,
                FontWeight = FontWeight.SemiBold,
                Foreground = _p.TextBrush,
                FontFamily = Ui.Font,
                FlowDirection = Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight
            });
            texts.Children.Add(Ui.AutoText(hit.Path, 10.5 * _scale, _p.DimBrush));
            grid.Children.Add(icon);
            Grid.SetColumn(texts, 1);
            grid.Children.Add(texts);
            var score = Ui.PathText(hit.Item.UseCount > 0 ? hit.Item.UseCount + "\u00D7" : "", 10.5 * _scale, _p.DimBrush);
            Grid.SetColumn(score, 2);
            grid.Children.Add(score);
            row.Child = grid;
            row.PointerPressed += (_, _) => { _resultIndex = index; Launch(hit.Item); };
            row.PointerEntered += (_, _) => { _resultIndex = index; };
            _results.Children.Add(row);
        }
    }

    private void RefreshStatus()
    {
        var page = _store.Active;
        var sel = _selected.Count;
        var lang = _store.Settings.Language;
        _statusLeft.Children.Clear();
        _statusLeft.FlowDirection = Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        _statusLeft.Children.Add(StatusText(page.Name));
        _statusLeft.Children.Add(StatusText("\u2022"));
        _statusLeft.Children.Add(StatusText(I18n.Count(lang, "items.count", page.Items.Count)));
        if (sel > 0)
        {
            _statusLeft.Children.Add(StatusText("\u2022"));
            _statusLeft.Children.Add(StatusText(I18n.Count(lang, "selected", sel)));
        }

        _footerRight.Children.Clear();
        _footerRight.Children.Add(TextButton("\u2212", () => StepScale(-0.1)));
        _footerRight.Children.Add(TextButton($"{(int)Math.Round(_scale * 100)}%", () =>
        {
            _scale = 1.0;
            RefreshAll();
            Save();
        }));
        _footerRight.Children.Add(TextButton("+", () => StepScale(0.1)));
        var undoBtn = TextButton("\u21B6", () => { if (_undo.Undo(_store)) { Save(); RefreshAll(); } });
        undoBtn.IsEnabled = _undo.CanUndo;
        ToolTip.SetTip(undoBtn, _undo.CanUndo ? L("undo") + ": " + _undo.UndoLabel : L("undo"));
        _footerRight.Children.Add(undoBtn);
        var redoBtn = TextButton("\u21B7", () => { if (_undo.Redo(_store)) { Save(); RefreshAll(); } });
        redoBtn.IsEnabled = _undo.CanRedo;
        _footerRight.Children.Add(redoBtn);
        _footerRight.Children.Add(TextButton(L("add.item"), () => OpenItemDialog(null), true));

        var caption = _pinned ? L("app.name") : L("app.name");
        _caption.Text = _pinned ? "\u25C6 " + L("app.name") : "";
        _statusRight.Text = "";
    }

    private void StepScale(double delta)
    {
        _scale = LayoutEngine.ClampScale(_scale + delta);
        _store.Settings.Scale = _scale;
        RefreshGrid();
        RefreshStatus();
        ApplySize();
        Save();
    }

    private void ApplySize()
    {
        var m = LayoutEngine.Metrics(_scale);
        var cols = Math.Max(1, _store.Settings.Columns);
        var rows = Math.Max(1, _store.Settings.Rows);
        var width = LayoutEngine.ContentWidth(cols, m) + 2;
        var height = 34 * _scale + 44 * _scale + 42 * _scale + LayoutEngine.ContentHeight(rows, m) + 34 * _scale + 4;
        Width = Math.Max(320, width);
        Height = Math.Max(240, height);
        _content.Width = width;
        _content.Height = LayoutEngine.ContentHeight(rows, m);
    }

    // ---------- actions ----------

    private void Launch(LauncherItem item)
    {
        if (item.IsMenu)
        {
            if (item.Children.Count > 0) Launch(item.Children[0]);
            return;
        }
        try
        {
            item.Touch();
            Save();
            if (OperatingSystem.IsWindows())
            {
                var psi = new ProcessStartInfo
                {
                    FileName = item.Target,
                    Arguments = item.Arguments ?? "",
                    UseShellExecute = true
                };
                if (!string.IsNullOrWhiteSpace(item.WorkingDir)) psi.WorkingDirectory = item.WorkingDir;
                if (item.RunAsAdmin) psi.Verb = "runas";
                Process.Start(psi);
            }
            else
            {
                Console.WriteLine("launch: " + item.Target);
            }
            Hide();
        }
        catch (Exception ex)
        {
            _caption.Text = L("error.launch") + ": " + ex.Message;
        }
    }

    private void RenameItem(LauncherItem item)
    {
        var dialog = new TextPromptWindow(L("rename"), item.Name, Rtl);
        dialog.ShowDialog<string?>(this).ContinueWith(t =>
        {
            var name = t.Result;
            if (string.IsNullOrWhiteSpace(name)) return;
            Dispatcher.UIThread.Post(() =>
            {
                _undo.Push("rename", _store);
                ItemOps.Rename(_store, _store.Active.Id, item.Id, name!);
                Save();
                RefreshGrid();
            });
        });
    }

    private void OpenItemDialog(LauncherItem? item)
    {
        var dialog = new ItemDialogWindow(_store.Settings.Language, item);
        dialog.ShowDialog<LauncherItem?>(this).ContinueWith(t =>
        {
            var result = t.Result;
            if (result is null) return;
            Dispatcher.UIThread.Post(() =>
            {
                _undo.Push(item is null ? "add" : "edit", _store);
                var page = _store.Active;
                if (item is null)
                {
                    page.Items.Add(result);
                    _selected.Clear();
                    _selected.Add(result.Id);
                }
                else
                {
                    var idx = page.Items.FindIndex(i => i.Id == item.Id);
                    if (idx >= 0) page.Items[idx] = result;
                }
                Save();
                RefreshGrid();
                RefreshStatus();
            });
        });
    }

    private void OpenSettings()
    {
        var dialog = new SettingsWindow(_store, _dataPath, Rtl);
        dialog.ShowDialog<bool>(this).ContinueWith(t =>
        {
            if (!t.Result) return;
            Dispatcher.UIThread.Post(() =>
            {
                _scale = LayoutEngine.ClampScale(_store.Settings.Scale);
                Platform.Shell.ApplyStartup(_store.Settings.StartWithWindows);
                RefreshAll();
            });
        });
    }

    private void AddPage()
    {
        _undo.Push("add-page", _store);
        _store.Pages.Add(new Page { Name = L("page.new") + " " + (_store.Pages.Count + 1) });
        _store.ActivePage = _store.Pages.Count - 1;
        Save();
        RefreshTabs();
        RefreshGrid();
        RefreshStatus();
    }

    private void RenamePage(int index)
    {
        var page = _store.Pages[index];
        var dialog = new TextPromptWindow(L("page.rename"), page.Name, Rtl);
        dialog.ShowDialog<string?>(this).ContinueWith(t =>
        {
            var name = t.Result;
            if (string.IsNullOrWhiteSpace(name)) return;
            Dispatcher.UIThread.Post(() =>
            {
                _undo.Push("rename-page", _store);
                page.Name = name!;
                Save();
                RefreshTabs();
                RefreshStatus();
            });
        });
    }

    private void DeletePage(int index)
    {
        if (_store.Pages.Count <= 1) return;
        _undo.Push("delete-page", _store);
        _store.Pages.RemoveAt(index);
        _store.ActivePage = Math.Clamp(_store.ActivePage, 0, _store.Pages.Count - 1);
        _selected.Clear();
        Save();
        RefreshTabs();
        RefreshGrid();
        RefreshStatus();
    }

    public void Save()
    {
        try { StoreIO.Save(_store, _dataPath); }
        catch (Exception ex) { Console.WriteLine("save failed: " + ex.Message); }
    }

    // ---------- input ----------

    protected override void OnKeyDown(KeyEventArgs e)
    {
        var ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        var shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        var searching = !string.IsNullOrWhiteSpace(_search.Text);

        if (ctrl && e.Key == Key.F) { _search.Focus(); e.Handled = true; return; }
        if (ctrl && e.Key == Key.Z && !shift) { if (_undo.Undo(_store)) { Save(); RefreshAll(); } e.Handled = true; return; }
        if ((ctrl && e.Key == Key.Y) || (ctrl && shift && e.Key == Key.Z)) { if (_undo.Redo(_store)) { Save(); RefreshAll(); } e.Handled = true; return; }
        if (ctrl && e.Key == Key.A) { foreach (var i in _store.Active.Items) _selected.Add(i.Id); RefreshGrid(); RefreshStatus(); e.Handled = true; return; }

        if (e.Key == Key.Escape)
        {
            if (searching) { _search.Text = ""; RefreshResults(); }
            else Hide();
            e.Handled = true;
            return;
        }

        if (searching)
        {
            if (e.Key == Key.Down && _hits.Count > 0) { _resultIndex = Math.Min(_hits.Count - 1, _resultIndex + 1); HighlightResult(); e.Handled = true; return; }
            if (e.Key == Key.Up && _hits.Count > 0) { _resultIndex = Math.Max(0, _resultIndex - 1); HighlightResult(); e.Handled = true; return; }
            if (e.Key == Key.Enter && _resultIndex >= 0 && _resultIndex < _hits.Count) { Launch(_hits[_resultIndex].Item); e.Handled = true; return; }
            return;
        }

        if (e.Key is Key.Left or Key.Right or Key.Up or Key.Down)
        {
            var items = _store.Active.Items;
            if (items.Count > 0)
            {
                var cur = items.FindIndex(i => _selected.Contains(i.Id));
                if (cur < 0) cur = 0;
                var cols = Math.Max(1, _store.Settings.Columns);
                var next = e.Key switch
                {
                    Key.Left => cur - 1,
                    Key.Right => cur + 1,
                    Key.Up => cur - cols,
                    _ => cur + cols
                };
                next = Math.Clamp(next, 0, items.Count - 1);
                _selected.Clear();
                _selected.Add(items[next].Id);
                _anchorId = items[next].Id;
                RefreshGrid();
                RefreshStatus();
            }
            e.Handled = true;
            return;
        }
        if (e.Key == Key.Delete) { DeleteSelection(); e.Handled = true; return; }
        if (e.Key == Key.F2 && _selected.Count == 1)
        {
            var item = _store.Active.Items.FirstOrDefault(i => i.Id == _selected.First());
            if (item is not null) RenameItem(item);
            e.Handled = true;
            return;
        }
        if (e.Key == Key.Enter && _selected.Count == 1)
        {
            var item = _store.Active.Items.FirstOrDefault(i => i.Id == _selected.First());
            if (item is not null) Launch(item);
            e.Handled = true;
            return;
        }
        if (!ctrl && !shift && e.Key >= Key.A && e.Key <= Key.Z)
        {
            var letter = e.Key.ToString();
            var item = _store.Active.Items.FirstOrDefault(i => string.Equals(i.ShortcutKey, letter, StringComparison.OrdinalIgnoreCase));
            if (item is not null) { Launch(item); e.Handled = true; }
        }
        base.OnKeyDown(e);
    }

    private void HighlightResult()
    {
        var active = !string.IsNullOrWhiteSpace(_search.Text);
        if (!active) return;
        RefreshResults();
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        if (e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            StepScale(e.Delta.Y > 0 ? 0.1 : -0.1);
            e.Handled = true;
            return;
        }
        if (e.KeyModifiers.HasFlag(KeyModifiers.None) && _store.Pages.Count > 1)
        {
            var dir = e.Delta.Y > 0 ? -1 : 1;
            _store.ActivePage = (_store.ActivePage + dir + _store.Pages.Count) % _store.Pages.Count;
            _selected.Clear();
            RefreshTabs();
            RefreshGrid();
            RefreshStatus();
            e.Handled = true;
        }
        base.OnPointerWheelChanged(e);
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        if (_pinned) return;
        var ms = Math.Clamp(_store.Settings.AutoHideMs, 100, 5000);
        DispatcherTimer.RunOnce(() =>
        {
            if (!_pinned && !IsPointerOver && !_search.IsFocused) Hide();
        }, TimeSpan.FromMilliseconds(ms));
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        var dragDrop = DragDrop.GetAllowDrop(this);
        if (!dragDrop)
        {
            DragDrop.SetAllowDrop(this, true);
            AddHandler(DragDrop.DragOverEvent, (_, args) =>
            {
                args.DragEffects = DragDropEffects.Copy;
                _caption.Text = L("drop.hint");
            });
            AddHandler(DragDrop.DropEvent, (_, args) =>
            {
                var files = args.Data.GetFiles();
                if (files is null) return;
                var paths = files.Select(f => f.Path.LocalPath).ToList();
                _undo.Push("register", _store);
                var added = ItemOps.RegisterPaths(_store, _store.Active.Id, paths);
                if (added.Count > 0)
                {
                    _selected.Clear();
                    foreach (var a in added) _selected.Add(a.Id);
                    Save();
                    RefreshGrid();
                    RefreshStatus();
                }
                _caption.Text = "";
            });
        }
    }


    public void ShowLauncher()
    {
        Show();
        Activate();
        if (!string.IsNullOrWhiteSpace(_search.Text))
        {
            _search.Text = "";
            RefreshResults();
        }
    }

    public void OpenSettingsFromTray() => OpenSettings();

    public void ApplyRenderState(RenderState state)
    {
        _scale = LayoutEngine.ClampScale(state.Scale);
        _store.Settings.Scale = _scale;
        _store.Settings.Language = state.Lang;
        _store.Settings.Theme = state.Theme;
        _store.ActivePage = Math.Clamp(state.PageIndex, 0, _store.Pages.Count - 1);
        _selected.Clear();
        if (state.Selected is not null)
        {
            foreach (var i in state.Selected)
                if (i >= 0 && i < _store.Active.Items.Count) _selected.Add(_store.Active.Items[i].Id);
        }
        RefreshAll();
        if (!string.IsNullOrEmpty(state.SearchQuery))
        {
            _search.Text = state.SearchQuery;
            RefreshResults();
        }
        if (state.GhostCount > 0)
        {
            var m = LayoutEngine.Metrics(_scale);
            _dragging = true;
            ShowGhost(state.GhostCount);
            MoveGhost(new Point(m.Pad + m.Cell * 3.4, m.Pad + m.Cell * 1.9));
        }
        if (!string.IsNullOrEmpty(state.Caption)) _caption.Text = state.Caption;
    }
}
