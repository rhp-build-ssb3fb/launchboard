using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Platform.Storage;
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
    string Caption = "",
    ItemSize Size = ItemSize.Medium,
    bool Pinned = false,
    bool ShowGrips = false,
    double WindowWidth = 0,
    double WindowHeight = 0);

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
    private double _renderFixedWidth;
    private double _renderFixedHeight;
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
    private readonly LauncherItem? _folderOwner;
    private readonly Action? _folderChanged;
    private bool _userSized;
    private FontFamily _font = Ui.Font;
    private Button? _pinButton;
    private ScrollViewer? _tabScroll;
    private Border? _tabWrap;
    private Panel? _tabStrip;
    private ScrollViewer? _contentScroll;
    private readonly List<Border> _grips = new();
    private bool _showGrips;
    private Color? _lookAccent;
    private Color? _lookText;
    private Border? _addTabButton;

    public Store Store => _store;
    public double CurrentScale => _scale;

    public MainWindow(Store store, string dataPath) : this(store, dataPath, null, null) { }

    /// <summary>
    /// A window over one folder item: same grid, same zoom, same drag and drop as the main window, with
    /// the folder's own name, colour, font, text colour and background. Null owner is the launcher itself.
    /// </summary>
    public MainWindow(Store store, string dataPath, LauncherItem? folder, Action? folderChanged)
    {
        _folderOwner = folder;
        _folderChanged = folderChanged;
        if (folder is not null)
        {
            var one = new Store { Settings = store.Settings };
            one.Pages.Add(new Page { Name = folder.Name, Items = folder.Children, Size = store.Active.Size });
            store = one;
        }
        _store = store;
        _dataPath = dataPath;
        _scale = LayoutEngine.ClampScale(store.Settings.Scale <= 0 ? 1.0 : store.Settings.Scale);
        _p = Palette.For(store.Settings.Theme);
        if (folder is not null)
        {
            if (!string.IsNullOrWhiteSpace(folder.FolderColor) && Color.TryParse(folder.FolderColor, out var fc)) { _p.Accent = fc; _lookAccent = fc; }
            if (!string.IsNullOrWhiteSpace(folder.FolderTextColor) && Color.TryParse(folder.FolderTextColor, out var tc)) { _p.Text = tc; _lookText = tc; }
            if (!string.IsNullOrWhiteSpace(folder.FolderFont))
            {
                try { _font = FontFamily.Parse(folder.FolderFont); } catch { _font = Ui.Font; }
            }
        }
        _pinned = store.Settings.Pinned;

        Title = folder?.Name ?? "LaunchBoard";
        SystemDecorations = SystemDecorations.None;
        CanResize = true;
        Topmost = _pinned;
        ShowInTaskbar = true;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = Brushes.Transparent;
        FontFamily = _font;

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
        _canvas.PointerPressed += OnCanvasPressed;

        Content = BuildRoot();
        _ready = true;
        RefreshAll();
        if (folder is not null && !string.IsNullOrWhiteSpace(folder.FolderBackground) && System.IO.File.Exists(folder.FolderBackground))
        {
            try
            {
                var bmp = new Avalonia.Media.Imaging.Bitmap(folder.FolderBackground);
                _backdrop = new ImageBrush(bmp) { Stretch = Stretch.UniformToFill, Opacity = 0.55 };
                _root.Background = _backdrop;
            }
            catch { }
        }
        PositionChanged += (_, _) => RememberGeometry();
        SizeChanged += (_, _) => RememberGeometry();
    }

    private bool Rtl => I18n.IsRtl(_store.Settings.Language);

    /// <summary>Cell metrics for the active page: its own item size times the zoom.</summary>
    private Metrics M => LayoutEngine.Metrics(_scale, _store.Active.Size);

    /// <summary>
    /// Column 0 sits at the right edge in Arabic so the tiles flow the same way as the tabs, the search
    /// row and the footer. Rows stay top to bottom.
    /// </summary>
    private double CellLeft(int col, Metrics m)
    {
        var cols = Math.Max(1, _store.Settings.Columns);
        var placed = Rtl ? cols - 1 - col : col;
        return m.Pad + placed * m.Cell;
    }
    private string L(string key) => I18n.T(_store.Settings.Language, key);

    private Control BuildRoot()
    {
        var stack = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,Auto,*,Auto") };
        stack.Children.Add(_titleBar);
        _tabScroll = new ScrollViewer
        {
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto
        };
        _addTabButton = new Border
        {
            Padding = new Thickness(8 * _scale, 4 * _scale, 8 * _scale, 4 * _scale),
            CornerRadius = new CornerRadius(7 * _scale),
            Background = Brushes.Transparent,
            BorderBrush = _p.B(_p.Line),
            BorderThickness = new Thickness(1),
            Cursor = new Cursor(StandardCursorType.Hand),
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(6, 0, 0, 0),
            Child = Glyphs.Make(Glyphs.Plus, _p.DimBrush, 11 * _scale, 1.6)
        };
        _addTabButton.PointerPressed += (_, _) => AddPage();
        ToolTip.SetTip(_addTabButton, L("page.add"));
        _tabWrap = new Border { IsVisible = false, MaxHeight = 80 * _scale };
        _tabHost = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            FlowDirection = Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight
        };
        _tabHost.Children.Add(_tabWrap);
        _tabHost.Children.Add(_tabScroll);
        Grid.SetColumn(_addTabButton, 1);
        _tabHost.Children.Add(_addTabButton);
        var tabShell = new Border
        {
            Padding = new Thickness(10, 2, 10, 6),
            Child = _tabHost,
            IsVisible = _folderOwner is null
        };
        Grid.SetRow(tabShell, 1);
        stack.Children.Add(tabShell);
        Grid.SetRow(_searchShell, 2);
        stack.Children.Add(_searchShell);
        _contentScroll = new ScrollViewer
        {
            Content = _content,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled
        };
        Grid.SetRow(_contentScroll, 3);
        stack.Children.Add(_contentScroll);
        var footer = BuildFooter();
        Grid.SetRow(footer, 4);
        stack.Children.Add(footer);

        _root = new Border
        {
            Background = _p.B(_p.Window),
            BorderBrush = _p.B(_p.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14),
            ClipToBounds = true,
            Child = stack
        };
        var root = new Grid();
        root.Children.Add(_root);
        AddResizeGrips(root);
        return root;
    }

    /// <summary>Every edge and corner resizes the window, the way a normal window does.</summary>
    private void AddResizeGrips(Grid root)
    {
        void Grip(WindowEdge edge, HorizontalAlignment h, VerticalAlignment v, double w, double ht, StandardCursorType cursor)
        {
            var grip = new Border
            {
                HorizontalAlignment = h,
                VerticalAlignment = v,
                Background = Brushes.Transparent,
                Cursor = new Cursor(cursor),
                IsHitTestVisible = true
            };
            if (!double.IsNaN(w)) grip.Width = w;
            if (!double.IsNaN(ht)) grip.Height = ht;
            grip.PointerPressed += (_, e) =>
            {
                _userSized = true;
                BeginResizeDrag(edge, e);
                e.Handled = true;
            };
            _grips.Add(grip);
            root.Children.Add(grip);
        }
        const double edge = 5;
        const double corner = 16;
        Grip(WindowEdge.North, HorizontalAlignment.Stretch, VerticalAlignment.Top, double.NaN, edge, StandardCursorType.TopSide);
        Grip(WindowEdge.South, HorizontalAlignment.Stretch, VerticalAlignment.Bottom, double.NaN, edge, StandardCursorType.BottomSide);
        Grip(WindowEdge.West, HorizontalAlignment.Left, VerticalAlignment.Stretch, edge, double.NaN, StandardCursorType.LeftSide);
        Grip(WindowEdge.East, HorizontalAlignment.Right, VerticalAlignment.Stretch, edge, double.NaN, StandardCursorType.RightSide);
        Grip(WindowEdge.NorthWest, HorizontalAlignment.Left, VerticalAlignment.Top, corner, corner, StandardCursorType.TopLeftCorner);
        Grip(WindowEdge.NorthEast, HorizontalAlignment.Right, VerticalAlignment.Top, corner, corner, StandardCursorType.TopRightCorner);
        Grip(WindowEdge.SouthWest, HorizontalAlignment.Left, VerticalAlignment.Bottom, corner, corner, StandardCursorType.BottomLeftCorner);
        Grip(WindowEdge.SouthEast, HorizontalAlignment.Right, VerticalAlignment.Bottom, corner, corner, StandardCursorType.BottomRightCorner);
    }

    /// <summary>Keeps the window where the user put it, so the next run opens in the same place.</summary>
    private void RememberGeometry()
    {
        if (_folderOwner is not null || !_ready || Width <= 0 || Height <= 0) return;
        var scaling = 1.0;
        try
        {
            var screen = Screens.ScreenFromWindow(this) ?? Screens.Primary;
            if (screen is not null && screen.Scaling > 0) scaling = screen.Scaling;
        }
        catch { }
        _store.Settings.WindowLeft = Position.X / scaling;
        _store.Settings.WindowTop = Position.Y / scaling;
        _store.Settings.WindowWidth = Width;
        _store.Settings.WindowHeight = Height;
    }

    private Border? _root;
    private Border? _captionChip;
    private Grid? _tabHost;
    private ImageBrush? _backdrop;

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
        _caption.FlowDirection = Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        _caption.FontFamily = Ui.Font;
        _caption.VerticalAlignment = VerticalAlignment.Center;
        _caption.Margin = new Thickness(0);
        _caption.TextTrimming = TextTrimming.CharacterEllipsis;
        _captionChip = new Border
        {
            Padding = new Thickness(7 * _scale, 2 * _scale, 7 * _scale, 2 * _scale),
            CornerRadius = new CornerRadius(6 * _scale),
            BorderThickness = new Thickness(1),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = Rtl ? HorizontalAlignment.Right : HorizontalAlignment.Left,
            Margin = Rtl ? new Thickness(0, 0, 10, 0) : new Thickness(10, 0, 0, 0),
            Child = _caption
        };

        var right = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        _pinButton = IconButton(Glyphs.Pin, L("pin"), TogglePin);
        right.Children.Add(_pinButton);
        right.Children.Add(IconButton(Glyphs.Gear, L("settings"), OpenSettings));
        right.Children.Add(IconButton(Glyphs.Close, L("close"), Hide));

        Grid.SetColumn(left, 0);
        Grid.SetColumn(_captionChip, 1);
        Grid.SetColumn(right, 2);
        grid.Children.Add(left);
        grid.Children.Add(_captionChip);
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
        _search.KeyDown += OnSearchKeyDown;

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
        if (_lookAccent is { } lookAccent) _p.Accent = lookAccent;
        if (_lookText is { } lookText) _p.Text = lookText;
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
            Application.Current.RequestedThemeVariant = _store.Settings.Theme is "light" or "sand" ? ThemeVariant.Light : ThemeVariant.Dark;

        ApplyDirection();
        _titleText.Text = L("app.name");
        _titleText.Foreground = _p.TextBrush;
        _caption.Foreground = _p.DimBrush;
        _caption.FlowDirection = Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        if (_captionChip is not null)
        {
            _captionChip.Background = _p.B(_p.Tile);
            _captionChip.BorderBrush = _p.B(_p.Line);
            _captionChip.IsVisible = !string.IsNullOrWhiteSpace(_caption.Text);
        }
        _titleBar.Background = _p.B(_p.Surface);
        _titleBar.BorderBrush = _p.B(_p.Line);

        _search.Watermark = L("search.placeholder");
        _search.Foreground = _p.TextBrush;
        _search.FlowDirection = Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        _searchShell.Background = _p.B(_p.Tile);
        _searchShell.BorderBrush = _p.B(_p.Line);
        _footerBar.Background = _p.B(_p.Surface);
        _footerBar.BorderBrush = _p.B(_p.Line);

        if (_root is not null)
        {
            _root.Background = _backdrop ?? _p.B(_p.Window);
            _root.BorderBrush = _p.B(_p.Line);
        }
        if (_pinButton is not null)
        {
            _pinButton.Content = Glyphs.Make(Glyphs.Pin, _pinned ? _p.B(_p.Accent) : _p.DimBrush, 15 * _scale, 1.5);
            _pinButton.Background = _pinned ? _p.B(_p.AccentSoft) : Brushes.Transparent;
        }
        foreach (var grip in _grips)
            grip.Background = _showGrips
                ? new SolidColorBrush(Color.FromArgb(130, _p.Accent.R, _p.Accent.G, _p.Accent.B))
                : Brushes.Transparent;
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
        if (_tabHost is not null) _tabHost.FlowDirection = dir;
        var lead = new Thickness(14, 0, 0, 0);
        var trail = new Thickness(0, 0, 14, 0);
        _caption.Margin = Rtl ? trail : lead;
        _statusLeft.Margin = Rtl ? trail : lead;
        _footerRight.Margin = Rtl ? new Thickness(10, 0, 0, 0) : new Thickness(0, 0, 10, 0);
    }

    private void RefreshTabs()
    {
        var single = _store.Settings.TabMode == "single";
        Panel strip = single
            ? new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 }
            : new TabStrip { Rtl = Rtl, FlowDirection = FlowDirection.LeftToRight };
        _tabStrip = strip;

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
                Margin = new Thickness(0),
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
            strip.Children.Add(tab);
        }

        if (_tabScroll is not null && _tabWrap is not null)
        {
            _tabScroll.IsVisible = single;
            _tabWrap.IsVisible = !single;
            _tabScroll.MaxHeight = 40 * _scale;
            _tabWrap.MaxHeight = 80 * _scale;
            if (single)
            {
                _tabScroll.Content = strip;
                _tabScroll.HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto;
                _tabScroll.VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled;
            }
            else
            {
                // the strip is measured against the real width here, so it wraps instead of running off
                strip.HorizontalAlignment = Rtl ? HorizontalAlignment.Right : HorizontalAlignment.Left;
                _tabWrap.Child = strip;
            }
        }
    }

    private void ShowPageMenu(int index)
    {
        var menu = new ContextMenu();
        var rename = new MenuItem { Header = L("page.rename") };
        rename.Click += (_, _) => RenamePage(index);
        var del = new MenuItem { Header = L("page.delete") };
        del.Click += (_, _) => DeletePage(index);
        var newFolder = new MenuItem { Header = L("folder.new") };
        newFolder.Click += (_, _) => NewFolder();
        menu.Items.Add(newFolder);
        var sort = new MenuItem { Header = L("menu.sort") };
        sort.Click += (_, _) => SortItems();
        var launchAll = new MenuItem { Header = L("menu.launch.all") };
        launchAll.Click += (_, _) => LaunchAllInPage();
        menu.Items.Add(rename);
        menu.Items.Add(sort);
        menu.Items.Add(launchAll);
        menu.Items.Add(del);
        menu.Open(_tabStrip ?? (Control)_tabs);
    }

    private void RefreshGrid()
    {
        _canvas.Children.Clear();
        _tiles.Clear();
        var page = _store.Active;
        var m = M;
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

        // The canvas spans every row the page needs, not just the base row count, so the surface the grid
        // draws on, hit-tests and takes a drop on covers items past the first screen.
        var usedRows = LayoutEngine.RowsFor(page.Items.Count, cols, rows);
        _canvas.Width = LayoutEngine.ContentWidth(cols, m);
        _canvas.Height = LayoutEngine.ContentHeight(usedRows, m);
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

        if (item.IsEmpty)
        {
            var blank = new Border
            {
                Width = m.Button,
                Height = m.Button,
                CornerRadius = new CornerRadius(m.Radius),
                Background = _p.B(_p.Window),
                BorderBrush = _p.B(_p.Line),
                BorderThickness = new Thickness(1),
                Cursor = new Cursor(StandardCursorType.Hand)
            };
            Canvas.SetLeft(blank, CellLeft(col, m));
            Canvas.SetTop(blank, m.Pad + row * m.Cell);
            blank.PointerPressed += (_, e) => OnTilePressed(e, item, index);
            return blank;
        }

        var iconBox = new Border
        {
            Width = m.Button * 0.40, Height = m.Button * 0.40,
            CornerRadius = new CornerRadius(m.Button * 0.14),
            Background = Brushes.Transparent,
            HorizontalAlignment = HorizontalAlignment.Center,
            Child = Glyphs.Make(Glyphs.For(item.Kind), new SolidColorBrush(accent), m.Icon, Math.Max(1.4, 1.9 * _scale))
        };

        var iconPath = string.IsNullOrWhiteSpace(item.IconPath) ? item.Target : item.IconPath;
        var iconPx = (int)Math.Round(m.Button * 0.40);
        Avalonia.Media.Imaging.Bitmap? realIcon = null;
        if (!item.IsEmpty)
        {
            var resolved = PathTools.Resolve(iconPath);
            if (item.Kind == ItemKind.Folder)
            {
                realIcon = Platform.IconCache.GetFolder(resolved, iconPx);
            }
            else if (item.IsSpecial)
            {
                if (System.IO.Directory.Exists(resolved)) realIcon = Platform.IconCache.GetFolder(resolved, iconPx);
            }
            else
            {
                realIcon = Platform.IconCache.Get(resolved);
            }
        }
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

        Canvas.SetLeft(tile, CellLeft(col, m));
        Canvas.SetTop(tile, m.Pad + row * m.Cell);

        if (item.Kind == ItemKind.Folder)
        {
            DragDrop.SetAllowDrop(tile, true);
            void Restore()
            {
                var on = _selected.Contains(item.Id);
                tile.Background = _p.B(on ? Blend(_p.TileHover, _p.Accent, 0.18) : _p.Tile);
                tile.BorderBrush = _p.B(on ? _p.Accent : _p.Line);
                tile.BorderThickness = new Thickness(on ? 2 : 1);
            }
            tile.AddHandler(DragDrop.DragOverEvent, (_, e) =>
            {
                if (DropPaths(e).Count == 0) return;
                e.DragEffects = e.KeyModifiers.HasFlag(KeyModifiers.Control) ? DragDropEffects.Copy : DragDropEffects.Move;
                tile.BorderBrush = _p.B(_p.Accent);
                tile.BorderThickness = new Thickness(2.5);
                _caption.Text = L("drop.into.folder");
                e.Handled = true;
            });
            tile.AddHandler(DragDrop.DragLeaveEvent, (_, _) => { Restore(); _caption.Text = ""; });
            tile.AddHandler(DragDrop.DropEvent, (_, e) => OnTileDrop(e, item));
        }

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
            if (target is not null && target.Value.Item.Kind == ItemKind.Folder && !ids.Contains(target.Value.Item.Id))
            {
                _undo.Push("into-folder", _store);
                var into = ItemOps.MoveIntoFolder(_store, page.Id, ids, target.Value.Item.Id);
                if (into > 0)
                {
                    _selected.Clear();
                    Save();
                    RefreshGrid();
                    RefreshStatus();
                    _caption.Text = I18n.Count(_store.Settings.Language, "drop.moved", into);
                }
                return;
            }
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
        var m = M;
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
        var dup = new MenuItem { Header = L("menu.duplicate") };
        dup.Click += (_, _) => DuplicateSelection();
        var newFolder = new MenuItem { Header = L("folder.new") };
        newFolder.Click += (_, _) => NewFolder();
        menu.Items.Add(newFolder);
        var sort = new MenuItem { Header = L("menu.sort") };
        sort.Click += (_, _) => SortItems();
        var emptyBtn = new MenuItem { Header = L("menu.insert.empty") };
        emptyBtn.Click += (_, _) => InsertEmpty(1);
        var emptyRow = new MenuItem { Header = L("menu.insert.row") };
        emptyRow.Click += (_, _) => InsertEmpty(Math.Max(1, _store.Settings.Columns));
        if (item.Kind == ItemKind.Folder)
        {
            var asMenu = new MenuItem { Header = L("menu.open.menu") };
            asMenu.Click += (_, _) => ShowFolderMenu(item);
            menu.Items.Add(asMenu);
        }
        menu.Items.Add(open);
        menu.Items.Add(props);
        menu.Items.Add(rename);
        if (move.Items.Count > 0) menu.Items.Add(move);
        menu.Items.Add(group);
        menu.Items.Add(dup);
        menu.Items.Add(sort);
        menu.Items.Add(emptyBtn);
        menu.Items.Add(emptyRow);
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
        var dialog = new TextPromptWindow(L("group.submenu"), L("kind.menu"), Rtl, _p);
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
        var sizeBtn = TextButton(SizeLabel(), CycleSize);
        ToolTip.SetTip(sizeBtn, L("size.tip"));
        _footerRight.Children.Add(sizeBtn);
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
        var m = M;
        var cols = Math.Max(1, _store.Settings.Columns);
        var rows = LayoutEngine.RowsFor(_store.Active.Items.Count, cols, _store.Settings.Rows);
        var width = LayoutEngine.ContentWidth(cols, m) + 2;
        var height = 34 * _scale + 44 * _scale + 42 * _scale + LayoutEngine.ContentHeight(rows, m) + 34 * _scale + 4;
        MinWidth = 560;
        MinHeight = 380;
        _content.Width = width;
        _content.Height = LayoutEngine.ContentHeight(rows, m);

        if (_renderFixedHeight > 0)
        {
            // render only: keep the window at the size the picture needs and let the grid scroll inside it
            var chrome = (34 + 44 + 42 + 34 + 4) * _scale;
            if (_contentScroll is not null) _contentScroll.MaxHeight = Math.Max(160, _renderFixedHeight - chrome);
            Width = _renderFixedWidth;
            Height = _renderFixedHeight;
            return;
        }

        var cap = 940.0;
        try
        {
            var screen = Screens.ScreenFromWindow(this) ?? Screens.Primary;
            if (screen is not null && screen.Scaling > 0) cap = Math.Max(420, screen.WorkingArea.Height / screen.Scaling - 40);
        }
        catch { }
        if (_contentScroll is not null)
            _contentScroll.MaxHeight = Math.Max(160, Math.Min(height, cap));

        var w = Math.Max(560, width);
        var h = Math.Min(Math.Max(240, height), cap);
        if (_store.Settings.WindowWidth > 0 && _folderOwner is null)
        {
            w = Math.Max(w, _store.Settings.WindowWidth);
            h = Math.Max(h, Math.Min(_store.Settings.WindowHeight, cap));
        }
        if (_userSized)
        {
            if (Width < w) Width = w;
            if (Height < h) Height = h;
            return;
        }
        Width = w;
        Height = h;
    }

    // ---------- actions ----------

    private async void Launch(LauncherItem item)
    {
        if (item.IsEmpty) return;
        if (item.IsMenu)
        {
            if (item.Children.Count > 0) Launch(item.Children[0]);
            return;
        }
        if (item.IsSpecial) { RunSpecial(item); return; }
        if (item.Kind == ItemKind.Folder && item.FolderMode == FolderOpen.Window) { OpenFolderWindow(item); return; }
        if (item.Kind == ItemKind.Folder && item.FolderMode == FolderOpen.Menu) { ShowFolderMenu(item); return; }
        try
        {
            item.Touch();
            _store.NoteLaunch(item.Id);
            Save();
            var args = item.Arguments ?? "";
            if (args.Contains("<clipboard>")) args = args.Replace("<clipboard>", await ClipboardText());
            if (OperatingSystem.IsWindows()) StartItem(item, args);
            else Console.WriteLine("launch: " + item.Target);
            if (item.Chain.Count > 0) RunChain(item);
            if (!string.IsNullOrWhiteSpace(_search.Text) && _store.Settings.CloseSearchAfterLaunch)
            {
                _search.Text = "";
                RefreshResults();
            }
            Hide();
        }
        catch (Exception ex)
        {
            _caption.Text = L("error.launch") + ": " + ex.Message;
        }
    }

    private static async Task<string> ClipboardText()
    {
        try
        {
            var lifetime = Application.Current?.ApplicationLifetime as Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime;
            var clip = lifetime?.MainWindow?.Clipboard;
            if (clip is null) return "";
            return await clip.GetTextAsync() ?? "";
        }
        catch { return ""; }
    }

    private void StartItem(LauncherItem item, string args)
    {
        var target = PathTools.Resolve(item.Target);
        if (item.Kind == ItemKind.Folder && item.FolderMode == FolderOpen.Explorer)
        {
            Process.Start(new ProcessStartInfo { FileName = "explorer.exe", Arguments = "\"" + target + "\"", UseShellExecute = true });
            return;
        }
        if (item.FocusIfRunning && !item.RunAsAdmin && (item.Kind == ItemKind.App || item.Kind == ItemKind.Doc)
            && Platform.Shell.FocusExisting(target)) return;
        var psi = new ProcessStartInfo
        {
            FileName = target,
            Arguments = args,
            UseShellExecute = true,
            WindowStyle = item.WindowState switch
            {
                "maximized" => ProcessWindowStyle.Maximized,
                "minimized" => ProcessWindowStyle.Minimized,
                _ => ProcessWindowStyle.Normal
            }
        };
        if (!string.IsNullOrWhiteSpace(item.WorkingDir)) psi.WorkingDirectory = PathTools.Resolve(item.WorkingDir);
        if (item.RunAsAdmin) psi.Verb = "runas";
        Process.Start(psi);
    }

    /// <summary>Chain launch: the extra targets start after the item itself, each with its own wait.</summary>
    private async void RunChain(LauncherItem item)
    {
        foreach (var step in item.Chain)
        {
            var s = step;
            if (s.DelayMs > 0) await Task.Delay(Math.Clamp(s.DelayMs, 0, 60000));
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = PathTools.Resolve(s.Target),
                    Arguments = s.Arguments ?? "",
                    UseShellExecute = true
                });
            }
            catch (Exception ex) { Console.WriteLine("chain: " + ex.Message); }
        }
    }

    // ---------- special items ----------

    private void RunSpecial(LauncherItem item)
    {
        var action = item.SpecialAction ?? "";
        try
        {
            switch (action)
            {
                case "pin": TogglePin(); return;
                case "options": Show(); OpenSettings(); return;
                case "exit": Save(); Environment.Exit(0); return;
                case "recent": ShowRecentMenu(); return;
                case "power": ShowPowerMenu(); return;
            }
            if (action.StartsWith("folder."))
            {
                var path = KnownFolder(action.Substring(7));
                if (!string.IsNullOrEmpty(path))
                    Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true });
                Hide();
            }
        }
        catch (Exception ex) { _caption.Text = L("error.launch") + ": " + ex.Message; }
    }

    private static string? KnownFolder(string key) => key switch
    {
        "desktop" => Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
        "documents" => Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        "downloads" => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"),
        "pictures" => Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
        "controlpanel" => "shell:ControlPanelFolder",
        "recyclebin" => "shell:RecycleBinFolder",
        _ => null
    };

    private void ShowRecentMenu()
    {
        var menu = new ContextMenu();
        var ids = _store.Recent.Where(id => _store.FindItem(id) is not null)
            .Take(Math.Clamp(_store.Settings.RecentMax, 1, 60)).ToList();
        if (ids.Count == 0) menu.Items.Add(new MenuItem { Header = L("recent.none"), IsEnabled = false });
        foreach (var id in ids)
        {
            var target = _store.FindItem(id)!;
            var mi = new MenuItem { Header = target.Name };
            mi.Click += (_, _) => Launch(target);
            menu.Items.Add(mi);
        }
        menu.Open(this);
    }

    private void ShowPowerMenu()
    {
        var menu = new ContextMenu();
        PowerItem(menu, L("power.shutdown"), "shutdown", "/s /t 0");
        PowerItem(menu, L("power.restart"), "shutdown", "/r /t 0");
        PowerItem(menu, L("power.signout"), "shutdown", "/l");
        PowerItem(menu, L("power.sleep"), "rundll32.exe", "powrprof.dll,SetSuspendState 0,1,0");
        menu.Open(this);
    }

    private void PowerItem(ContextMenu menu, string header, string file, string args)
    {
        var mi = new MenuItem { Header = header };
        mi.Click += (_, _) =>
        {
            try { Process.Start(new ProcessStartInfo { FileName = file, Arguments = args, UseShellExecute = true }); }
            catch (Exception ex) { _caption.Text = L("error.launch") + ": " + ex.Message; }
            Hide();
        };
        menu.Items.Add(mi);
    }

    /// <summary>A folder item set to open as a menu lists what is inside it, the way CLaunch's folder menus do.</summary>
    private void ShowFolderMenu(LauncherItem item)
    {
        var path = PathTools.Resolve(item.Target);
        var menu = new ContextMenu();
        var open = new MenuItem { Header = L("menu.open.folder") };
        open.Click += (_, _) =>
        {
            try { Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true }); }
            catch (Exception ex) { _caption.Text = L("error.launch") + ": " + ex.Message; }
            Hide();
        };
        menu.Items.Add(open);
        menu.Items.Add(new Separator());
        try
        {
            var entries = Directory.EnumerateFileSystemEntries(path)
                .OrderByDescending(e => Directory.Exists(e))
                .ThenBy(e => Path.GetFileName(e), StringComparer.CurrentCultureIgnoreCase)
                .Take(40).ToList();
            if (entries.Count == 0) menu.Items.Add(new MenuItem { Header = "—", IsEnabled = false });
            foreach (var entry in entries)
            {
                var e2 = entry;
                var isDir = Directory.Exists(e2);
                var mi = new MenuItem { Header = (isDir ? "\u25B8 " : "") + Path.GetFileName(e2) };
                mi.Click += (_, _) =>
                {
                    try { Process.Start(new ProcessStartInfo { FileName = e2, UseShellExecute = true }); }
                    catch (Exception ex) { _caption.Text = L("error.launch") + ": " + ex.Message; }
                    Hide();
                };
                menu.Items.Add(mi);
            }
        }
        catch (Exception ex) { menu.Items.Add(new MenuItem { Header = ex.Message, IsEnabled = false }); }
        menu.Open(this);
    }

    /// <summary>
    /// A folder item opens in a window of its own that is the same grid as the launcher: same tiles, same
    /// zoom, same drag and drop, carrying the folder's name, colour, font, text colour and background.
    /// </summary>
    private void OpenFolderWindow(LauncherItem item)
    {
        var win = new MainWindow(_store, _dataPath, item, () =>
        {
            Save();
            RefreshGrid();
            RefreshStatus();
        });
        win.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        win.Show(this);
    }

    /// <summary>A new folder on this page: empty, opening as a grid, ready to have items dropped inside.</summary>
    private void NewFolder()
    {
        _undo.Push("new-folder", _store);
        var page = _store.Active;
        var item = new LauncherItem
        {
            Name = DropOps.UniqueName(page, L("folder.new")),
            Kind = ItemKind.Folder,
            FolderMode = FolderOpen.Window
        };
        page.Items.Add(item);
        _selected.Clear();
        _selected.Add(item.Id);
        Save();
        RefreshGrid();
        RefreshStatus();
    }

    private void TogglePin()
    {
        _pinned = !_pinned;
        _store.Settings.Pinned = _pinned;
        Topmost = _pinned;
        RefreshChromeText();
        RefreshStatus();
        Save();
    }

    private string SizeLabel() => _store.Active.Size switch
    {
        ItemSize.Small => L("size.small"),
        ItemSize.Large => L("size.large"),
        _ => L("size.medium")
    };

    private void CycleSize()
    {
        var page = _store.Active;
        page.Size = page.Size switch
        {
            ItemSize.Small => ItemSize.Medium,
            ItemSize.Medium => ItemSize.Large,
            _ => ItemSize.Small
        };
        Save();
        RefreshGrid();
        RefreshStatus();
        ApplySize();
    }

    public void SetPageSize(ItemSize size)
    {
        _store.Active.Size = size;
        Save();
        RefreshAll();
    }

    public void CycleTheme()
    {
        var names = Palette.Names;
        var i = Array.IndexOf(names, _store.Settings.Theme);
        _store.Settings.Theme = names[(i + 1 + names.Length) % names.Length];
        Save();
        RefreshAll();
    }

    public void SetTheme(string theme)
    {
        _store.Settings.Theme = theme;
        Save();
        RefreshAll();
    }

    public void ConvertPaths(bool toRelative)
    {
        var n = 0;
        foreach (var page in _store.Pages) n += ConvertIn(page.Items, toRelative);
        Save();
        RefreshGrid();
        RefreshStatus();
        _caption.Text = L("done") + ": " + n;
    }

    private static int ConvertIn(List<LauncherItem> items, bool toRelative)
    {
        var n = 0;
        foreach (var item in items)
        {
            if (!string.IsNullOrWhiteSpace(item.Target) && !item.Target.Contains("://")
                && (item.Kind == ItemKind.App || item.Kind == ItemKind.Folder || item.Kind == ItemKind.Doc))
            {
                var next = toRelative ? PathTools.ToRelative(item.Target) : PathTools.ToAbsolute(item.Target);
                if (next != item.Target) { item.Target = next; n++; }
            }
            n += ConvertIn(item.Children, toRelative);
        }
        return n;
    }

    public void RefreshIcons()
    {
        Platform.IconCache.Clear();
        RefreshGrid();
        _caption.Text = L("maint.icons");
    }

    public void ShowHotkeyList()
    {
        var rows = new List<string>();
        foreach (var page in _store.Pages) CollectShortcuts(page.Items, rows);
        var win = new HotkeyListWindow(_store.Settings.Language, Rtl, _p, rows);
        win.Show(this);
    }

    private static void CollectShortcuts(List<LauncherItem> items, List<string> rows)
    {
        foreach (var item in items)
        {
            if (!string.IsNullOrEmpty(item.ShortcutKey)) rows.Add(item.ShortcutKey.ToUpperInvariant() + "  —  " + item.Name);
            CollectShortcuts(item.Children, rows);
        }
    }

    private void OnCanvasPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsRightButtonPressed) return;
        if (HitTestTile(e.GetPosition(_canvas)) is not null) return;
        var menu = new ContextMenu();
        var add = new MenuItem { Header = L("add.item") };
        add.Click += (_, _) => OpenItemDialog(null);
        var empty = new MenuItem { Header = L("menu.insert.empty") };
        empty.Click += (_, _) => InsertEmpty(1);
        var row = new MenuItem { Header = L("menu.insert.row") };
        row.Click += (_, _) => InsertEmpty(Math.Max(1, _store.Settings.Columns));
        var clean = new MenuItem { Header = L("menu.remove.empty") };
        clean.Click += (_, _) =>
        {
            _undo.Push("clean", _store);
            _store.Active.Items.RemoveAll(i => i.IsEmpty);
            Save();
            RefreshGrid();
            RefreshStatus();
        };
        menu.Items.Add(add);
        menu.Items.Add(empty);
        menu.Items.Add(row);
        menu.Items.Add(clean);
        menu.Open(_canvas);
        e.Handled = true;
    }

    /// <summary>
    /// Files dropped on a folder tile go inside that folder. Moving is the plain drop, Ctrl copies, and
    /// the folder menu lists the same directory so the two always show the same contents.
    /// </summary>
    private void OnTileDrop(DragEventArgs e, LauncherItem item)
    {
        var paths = DropPaths(e);
        if (paths.Count == 0) return;
        var target = PathTools.Resolve(item.Target);
        var copy = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        var (done, error) = DropOps.IntoFolder(paths, target, copy);
        _caption.Text = error.Length > 0
            ? L("error.launch") + ": " + error
            : I18n.Count(_store.Settings.Language, copy ? "drop.copied" : "drop.moved", done);
        e.Handled = true;
        RefreshGrid();
    }

    // ---------- drop from Explorer ----------

    private Border? _dropMark;
    private int _dropIndex = -1;

    /// <summary>Every local path in a drop, in the order the shell handed them over.</summary>
    private static List<string> DropPaths(DragEventArgs e)
    {
        var list = new List<string>();
        try
        {
            var files = e.Data.GetFiles();
            if (files is null) return list;
            foreach (var f in files)
            {
                var p = f.TryGetLocalPath();
                if (!string.IsNullOrWhiteSpace(p)) list.Add(p);
            }
        }
        catch
        {
            // a drop we cannot read is a drop we do not act on
        }
        return list;
    }

    /// <summary>
    /// The page slot a point lands on. Past the last row it is the end of the page, so the empty area of
    /// a nearly empty page still takes a drop instead of refusing it.
    /// </summary>
    private int SlotAt(Point p)
    {
        var m = M;
        var cols = Math.Max(1, _store.Settings.Columns);
        var row = (int)Math.Floor((p.Y - m.Pad) / m.Cell);
        var col = (int)Math.Floor((p.X - m.Pad) / m.Cell);
        if (row < 0) row = 0;
        col = Math.Clamp(col, 0, cols - 1);
        var logical = Rtl ? cols - 1 - col : col;
        return Math.Clamp(row * cols + logical, 0, _store.Active.Items.Count);
    }

    /// <summary>
    /// Marks the cell a drop will land in and shows the same ghost and count the grid uses when dragging
    /// out, so a drag in and a drag out read as one gesture.
    /// </summary>
    public void ShowDropPreview(int slot, int count)
    {
        var m = M;
        var cols = Math.Max(1, _store.Settings.Columns);
        var at = Math.Clamp(slot, 0, _store.Active.Items.Count);
        var row = at / cols;
        var logical = at % cols;
        var col = Rtl ? cols - 1 - logical : logical;

        HideDropPreview();
        _dropIndex = at;
        _dropMark = new Border
        {
            Width = m.Button,
            Height = m.Button,
            CornerRadius = new CornerRadius(m.Radius),
            BorderBrush = _p.B(_p.Accent),
            BorderThickness = new Thickness(2.5),
            Background = new SolidColorBrush(Color.FromArgb(40, _p.Accent.R, _p.Accent.G, _p.Accent.B)),
            IsHitTestVisible = false
        };
        Canvas.SetLeft(_dropMark, m.Pad + col * m.Cell);
        Canvas.SetTop(_dropMark, m.Pad + row * m.Cell);
        _overlay.Children.Add(_dropMark);

        if (count > 0)
        {
            if (_ghost is null) ShowGhost(count);
            MoveGhost(new Point(m.Pad + col * m.Cell + m.Button * 0.62, m.Pad + row * m.Cell + m.Button * 0.58 + m.Cell * 0.75));
        }
        _caption.Text = L("drop.hint");
    }

    public void HideDropPreview()
    {
        _dropIndex = -1;
        if (_dropMark is not null)
        {
            _overlay.Children.Remove(_dropMark);
            _dropMark = null;
        }
        HideGhost();
        if (_caption.Text == L("drop.hint")) _caption.Text = "";
    }

    /// <summary>
    /// The one place a drop of outside files lands on the grid: each path becomes an item at the slot
    /// under the pointer, and a name already on the page keeps both by renaming the newcomer.
    /// </summary>
    public List<LauncherItem> DropPathsAt(int slot, IReadOnlyList<string> paths)
    {
        HideDropPreview();
        if (paths.Count == 0) return new List<LauncherItem>();
        _undo.Push("drop", _store);
        var added = DropOps.AddPaths(_store, _store.Active.Id, paths, slot);
        if (added.Count > 0)
        {
            _selected.Clear();
            foreach (var a in added) _selected.Add(a.Id);
            Save();
            RefreshGrid();
            RefreshStatus();
            _caption.Text = I18n.Count(_store.Settings.Language, "drop.added", added.Count);
        }
        return added;
    }

    private void DuplicateSelection()
    {
        var page = _store.Active;
        var picked = page.Items.Where(i => _selected.Contains(i.Id)).ToList();
        if (picked.Count == 0) return;
        _undo.Push("duplicate", _store);
        var newIds = new List<string>();
        foreach (var it in picked)
        {
            var copy = it.Clone();
            copy.Id = Guid.NewGuid().ToString("N");
            copy.Name = it.Name + " " + L("copy");
            var idx = page.Items.FindIndex(x => x.Id == it.Id);
            page.Items.Insert(Math.Clamp(idx + 1, 0, page.Items.Count), copy);
            newIds.Add(copy.Id);
        }
        _selected.Clear();
        foreach (var id in newIds) _selected.Add(id);
        Save();
        RefreshGrid();
        RefreshStatus();
    }

    private void SortItems()
    {
        var page = _store.Active;
        if (page.Items.Count < 2) return;
        _undo.Push("sort", _store);
        var sorted = page.Items.OrderBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        page.Items.Clear();
        page.Items.AddRange(sorted);
        _selected.Clear();
        Save();
        RefreshGrid();
        RefreshStatus();
    }

    private void LaunchAllInPage()
    {
        foreach (var it in _store.Active.Items.Where(i => !i.IsEmpty && !i.IsSpecial).ToList()) Launch(it);
    }

    private void InsertEmpty(int count)
    {
        var page = _store.Active;
        var at = page.Items.Count;
        var sel = page.Items.FindIndex(i => _selected.Contains(i.Id));
        if (sel >= 0) at = sel + 1;
        _undo.Push("insert", _store);
        for (var i = 0; i < count; i++)
            page.Items.Insert(Math.Min(at + i, page.Items.Count), new LauncherItem { Name = "", Kind = ItemKind.Empty });
        Save();
        RefreshGrid();
        RefreshStatus();
    }

    private void RenameItem(LauncherItem item)
    {
        var dialog = new TextPromptWindow(L("rename"), item.Name, Rtl, _p);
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
        var dialog = new ItemDialogWindow(_store.Settings.Language, item, _p);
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
        var dialog = new SettingsWindow(_store, _dataPath, Rtl, _p);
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
        var dialog = new TextPromptWindow(L("page.rename"), page.Name, Rtl, _p);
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
        if (_folderOwner is not null)
        {
            _folderOwner.Name = _store.Active.Name;
            _folderChanged?.Invoke();
            return;
        }
        StoreIO.Save(_store, _dataPath);
    }

    // ---------- input ----------

    protected override void OnKeyDown(KeyEventArgs e)
    {
        var ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        var shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        var searching = !string.IsNullOrWhiteSpace(_search.Text);

        if ((ctrl && e.Key == Key.F) || e.Key == Key.F3) { _search.Focus(); _search.SelectAll(); e.Handled = true; return; }
        if (ctrl && e.Key == Key.Z && !shift) { if (_undo.Undo(_store)) { Save(); RefreshAll(); } e.Handled = true; return; }
        if ((ctrl && e.Key == Key.Y) || (ctrl && shift && e.Key == Key.Z)) { if (_undo.Redo(_store)) { Save(); RefreshAll(); } e.Handled = true; return; }
        if (ctrl && e.Key == Key.A) { foreach (var i in _store.Active.Items) _selected.Add(i.Id); RefreshGrid(); RefreshStatus(); e.Handled = true; return; }

        if (e.Key == Key.Escape)
        {
            if (searching) { _search.Text = ""; RefreshResults(); Focus(); }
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
        // A bare letter launches too (see OnTextInput); Alt+letter is the second way in.
        if (e.KeyModifiers.HasFlag(KeyModifiers.Alt) && !ctrl && e.Key >= Key.A && e.Key <= Key.Z)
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
            StepScale(Math.Clamp(e.Delta.Y, -3, 3) * 0.02);
            e.Handled = true;
            return;
        }
        if (e.KeyModifiers.HasFlag(KeyModifiers.None) && _store.Pages.Count > 1)
        {
            var dir = e.Delta.Y > 0 ? -1 : 1;
            var next = _store.ActivePage + dir;
            if (next < 0 || next >= _store.Pages.Count)
            {
                if (!_store.Settings.LoopPages) { e.Handled = true; return; }
                next = (next + _store.Pages.Count) % _store.Pages.Count;
            }
            _store.ActivePage = next;
            _selected.Clear();
            RefreshTabs();
            RefreshGrid();
            RefreshStatus();
            e.Handled = true;
        }
        base.OnPointerWheelChanged(e);
    }

    protected override void OnTextInput(TextInputEventArgs e)
    {
        base.OnTextInput(e);
        if (e.Handled || string.IsNullOrEmpty(e.Text) || _search.IsFocused) return;
        if (char.IsControl(e.Text[0])) return;
        // A letter on the grid launches the item that carries it, the way CLaunch does.
        var typed = e.Text.Trim();
        if (typed.Length == 1 && char.IsLetter(typed[0]))
        {
            var hit = _store.Active.Items.FirstOrDefault(i =>
                !string.IsNullOrEmpty(i.ShortcutKey) &&
                string.Equals(i.ShortcutKey, typed, StringComparison.OrdinalIgnoreCase));
            if (hit is not null) { Launch(hit); e.Handled = true; return; }
        }
        // nothing carries that letter: start a search with it instead of doing nothing
        _search.Focus();
        _search.Text = (_search.Text ?? "") + e.Text;
        _search.CaretIndex = _search.Text.Length;
        RefreshResults();
        e.Handled = true;
    }

    // keys while the search box has focus: Enter launches, Esc clears and hands the grid back
    private void OnSearchKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            if (_hits.Count > 0)
            {
                var idx = Math.Clamp(_resultIndex < 0 ? 0 : _resultIndex, 0, _hits.Count - 1);
                Launch(_hits[idx].Item);
            }
            e.Handled = true;
            return;
        }
        if (e.Key == Key.Escape)
        {
            _search.Text = "";
            RefreshResults();
            Focus();
            e.Handled = true;
            return;
        }
        if (e.Key == Key.Down && _hits.Count > 0) { _resultIndex = Math.Min(_hits.Count - 1, _resultIndex + 1); HighlightResult(); e.Handled = true; return; }
        if (e.Key == Key.Up && _hits.Count > 0) { _resultIndex = Math.Max(0, _resultIndex - 1); HighlightResult(); e.Handled = true; return; }
    }

    private void MoveSelection(int dx, int dy)
    {
        var page = _store.Active;
        if (page.Items.Count == 0) return;
        var cols = Math.Max(1, _store.Settings.Columns);
        var current = page.Items.FindIndex(i => _selected.Contains(i.Id));
        if (current < 0) current = 0;
        var next = Math.Clamp(current + dx + dy * cols, 0, page.Items.Count - 1);
        _selected.Clear();
        _selected.Add(page.Items[next].Id);
        _anchorId = page.Items[next].Id;
        RefreshGrid();
        RefreshStatus();
    }

    private void LaunchSelected()
    {
        var page = _store.Active;
        var item = page.Items.FirstOrDefault(i => _selected.Contains(i.Id)) ?? page.Items.FirstOrDefault();
        if (item is not null && !item.IsEmpty) Launch(item);
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        if (_pinned) return;
        var ms = Math.Clamp(_store.Settings.AutoHideMs, 100, 5000);
        DispatcherTimer.RunOnce(() =>
        {
            // never hide while the pointer is still inside the window, pinned or not
            if (_pinned || IsPointerOver || _search.IsFocused) return;
            Hide();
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
                if (args.Handled) return;
                var paths = DropPaths(args);
                if (paths.Count == 0) return;
                var slot = SlotAt(args.GetPosition(_canvas));
                if (slot != _dropIndex) ShowDropPreview(slot, paths.Count);
                else MoveGhost(args.GetPosition(_canvas));
                args.DragEffects = DragDropEffects.Copy;
                args.Handled = true;
            });
            AddHandler(DragDrop.DragLeaveEvent, (_, _) => HideDropPreview());
            AddHandler(DragDrop.DropEvent, (_, args) =>
            {
                if (args.Handled) return;
                var paths = DropPaths(args);
                if (paths.Count == 0) return;
                DropPathsAt(SlotAt(args.GetPosition(_canvas)), paths);
                args.Handled = true;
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
        _store.Active.Size = state.Size;
        if (state.WindowWidth > 0 && state.WindowHeight > 0)
        {
            _renderFixedWidth = state.WindowWidth;
            _renderFixedHeight = state.WindowHeight;
        }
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
            var m = M;
            _dragging = true;
            ShowGhost(state.GhostCount);
            MoveGhost(new Point(m.Pad + m.Cell * 3.4, m.Pad + m.Cell * 1.9));
        }
        if (!string.IsNullOrEmpty(state.Caption))
        {
            _caption.Text = state.Caption;
            if (_captionChip is not null) _captionChip.IsVisible = true;
        }
        if (state.Pinned)
        {
            _pinned = true;
            _store.Settings.Pinned = true;
            Topmost = true;
            RefreshChromeText();
        }
        if (state.ShowGrips)
        {
            _showGrips = true;
            RefreshChromeText();
        }
    }
}
