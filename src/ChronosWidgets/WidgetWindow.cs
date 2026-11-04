using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace ChronosWidgets;
public sealed class WidgetWindow : Window
{
    readonly App _app;
    public WidgetConfig Config { get; }

    readonly Border _frame = new();
    readonly Grid _root = new();
    readonly Grid _header = new();
    readonly TextBlock _title = new();
    readonly ContentControl _icon = new();
    readonly ContentControl _body = new();
    readonly TextBlock _source = new();
    readonly Border _grip = new();
    readonly Button _menuButton = new();
    DesktopAttachment? _desktop;
    Point _dragStart;
    double _x, _y, _width, _height;
    bool _moving, _resizing, _closing;
    public bool CanRestore => !_closing && (_desktop == null || _desktop.Alive);
    public string DesktopStatus => _desktop?.Status ?? "尚未显示";

    public WidgetWindow(App app, WidgetConfig config)
    {
        _app = app;
        Config = config;
        Title = "Chronos · " + WidgetConfig.Name(config.Kind);
        Width = config.Width;
        Height = config.Height;
        MinWidth = 240;
        MinHeight = 144;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ResizeMode = ResizeMode.NoResize;
        ShowActivated = false;
        UseLayoutRounding = true;
        SnapsToDevicePixels = true;
        Content = _frame;
        _frame.Child = _root;
        _frame.Margin = new(5);
        _frame.BorderThickness = new(1);
        _frame.Padding = new(12, 8, 12, 10);
        _root.RowDefinitions.Add(new() { Height = new GridLength(30) });
        _root.RowDefinitions.Add(new() { Height = new GridLength(1, GridUnitType.Star) });
        _root.RowDefinitions.Add(new() { Height = new GridLength(18) });
        _header.ColumnDefinitions.Add(new() { Width = new GridLength(25) });
        _header.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
        _header.ColumnDefinitions.Add(new() { Width = new GridLength(28) });
        _header.Children.Add(_icon);
        _icon.HorizontalAlignment = HorizontalAlignment.Left;
        _title.FontSize = 12;
        _title.FontWeight = FontWeights.SemiBold;
        _title.VerticalAlignment = VerticalAlignment.Center;
        _title.TextTrimming = TextTrimming.CharacterEllipsis;
        Grid.SetColumn(_title, 1);
        _header.Children.Add(_title);
        _menuButton.Content = "⋯";
        _menuButton.BorderThickness = new(0);
        _menuButton.Background = Brushes.Transparent;
        _menuButton.FontSize = 20;
        _menuButton.Cursor = Cursors.Hand;
        _menuButton.ToolTip = "组件操作";
        System.Windows.Automation.AutomationProperties.SetName(_menuButton, "组件操作");
        Grid.SetColumn(_menuButton, 2);
        _header.Children.Add(_menuButton);
        _menuButton.Click += (_, _) => ShowMenu();
        _root.Children.Add(_header);
        Grid.SetRow(_body, 1);
        _body.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        _body.VerticalContentAlignment = VerticalAlignment.Top;
        _body.ClipToBounds = true;
        _body.Margin = new(0, 4, 0, 4);
        _root.Children.Add(_body);
        Grid.SetRow(_source, 2);
        _source.FontSize = 10;
        _source.TextTrimming = TextTrimming.CharacterEllipsis;
        _source.VerticalAlignment = VerticalAlignment.Bottom;
        _root.Children.Add(_source);
        _grip.Width = 14;
        _grip.Height = 14;
        _grip.HorizontalAlignment = HorizontalAlignment.Right;
        _grip.VerticalAlignment = VerticalAlignment.Bottom;
        _grip.Background = Brushes.Transparent;
        _grip.Cursor = Cursors.SizeNWSE;
        _grip.Child = new TextBlock
        {
            Text = "⌟",
            FontSize = 18,
            Foreground = Brushes.Gray
        };
        Grid.SetRowSpan(_grip, 3);
        _root.Children.Add(_grip);
        _header.MouseLeftButtonDown += (_, e) =>
        {
            if (Config.Locked || ParentButton(e.OriginalSource as DependencyObject))
                return;
            if (e.ClickCount == 2)
            {
                _app.OpenDetails(Config);
                return;
            }

            BeginDrag(false);
            e.Handled = true;
        };
        _grip.MouseLeftButtonDown += (_, e) =>
        {
            if (!Config.Locked)
            {
                BeginDrag(true);
                e.Handled = true;
            }
        };
        MouseMove += Move;
        MouseLeftButtonUp += EndDrag;
        LostMouseCapture += (_, _) =>
        {
            _moving = false;
            _resizing = false;
        };
        MouseDoubleClick += (_, e) =>
        {
            if (!ParentButton(e.OriginalSource as DependencyObject))
            {
                _app.OpenDetails(Config);
                e.Handled = true;
            }
        };
        ContextMenuOpening += (_, e) =>
        {
            e.Handled = true;
            ShowMenu();
        };
        ContextMenu = new ContextMenu();
        SourceInitialized += (_, _) =>
        {
            _desktop = new(this);
            _desktop.Initialize();
        };
        Loaded += (_, _) =>
        {
            Apply(true);
            Opacity = 0;
            UI.Fade(this, 1, 260);
        };
        Closed += (_, _) =>
        {
            _closing = true;
            _app.Hub.Changed -= Changed;
            _app.Hub.Clock -= Clock;
        };
        _app.Hub.Changed += Changed;
        _app.Hub.Clock += Clock;
    }

    static bool ParentButton(DependencyObject? node)
    {
        while (node != null)
        {
            if (node is Button)
                return true;
            try
            {
                node = VisualTreeHelper.GetParent(node);
            }
            catch
            {
                return false;
            }
        }

        return false;
    }

    void Changed(string path)
    {
        if (_app.Hub.Relevant(Config, path) && IsVisible)
            Render();
    }

    void Clock()
    {
        WidgetRenderer.UpdateClock(_body.Content as FrameworkElement, Config, _app.Hub);
    }

    void BeginDrag(bool resize)
    {
        _dragStart = DesktopAttachment.Cursor();
        _x = Config.X;
        _y = Config.Y;
        _width = Config.Width;
        _height = Config.Height;
        _moving = !resize;
        _resizing = resize;
        CaptureMouse();
    }

    void Move(object sender, MouseEventArgs e)
    {
        if (!_moving && !_resizing)
            return;
        var display = Display.Resolve(Config.Monitor);
        var p = DesktopAttachment.Cursor();
        double dx = (p.X - _dragStart.X) / display.Scale, dy = (p.Y - _dragStart.Y) / display.Scale;
        if (_resizing)
        {
            Config.Width = Math.Clamp(_width + dx, 240, 1200);
            Config.Height = Math.Clamp(_height + dy, 144, 1000);
            Width = Config.Width;
            Height = Config.Height;
        }
        else
        {
            Config.X = _x + dx;
            Config.Y = _y + dy;
            if (_app.Settings.Snap && !Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
            {
                var snapped = LayoutEngine.Snap(Config, _app.Settings.Widgets, display.Work.Width / display.Scale, display.Work.Height / display.Scale, false);
                Config.X = snapped.Position.X;
                Config.Y = snapped.Position.Y;
                _frame.BorderBrush = snapped.Snapped ? Skin.Accent : Skin.Line;
            }
        }

        _desktop?.Place(Config);
    }

    void EndDrag(object sender, MouseButtonEventArgs e)
    {
        if (!_moving && !_resizing)
            return;
        bool moving = _moving;
        _moving = false;
        _resizing = false;
        ReleaseMouseCapture();
        if (moving)
        {
            var cursor = DesktopAttachment.Cursor();
            var target = Display.All().FirstOrDefault(s => s.Bounds.Contains(cursor));
            var prior = Display.Resolve(Config.Monitor);
            if (target != null && target.Id != prior.Id)
            {
                var screen = prior.ToScreen(Config.X, Config.Y);
                var point = target.ToLocal(screen);
                Config.Monitor = target.Id;
                Config.X = point.X;
                Config.Y = point.Y;
            }
        }

        if (_app.Settings.Snap && !Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
        {
            var display = Display.Resolve(Config.Monitor);
            var snapped = LayoutEngine.Snap(Config, _app.Settings.Widgets, display.Work.Width / display.Scale, display.Work.Height / display.Scale, true);
            Config.X = snapped.Position.X;
            Config.Y = snapped.Position.Y;
        }

        ApplySkin();
        _app.Save();
        _desktop?.Place(Config);
        Render();
    }

    public void Apply(bool reattach = false)
    {
        if (_closing)
            return;
        Width = Config.Width;
        Height = Config.Height;
        ApplySkin();
        if (_desktop != null)
        {
            if (reattach)
                _desktop.Apply(Config.Topmost, Config.ClickThrough);
            _desktop.Place(Config);
        }

        Render();
    }

    public void RestoreDesktop() => Apply(true);
    public void MaintainDesktopLayer() => _desktop?.MaintainDesktopLayer();
    public void SetVisible(bool visible)
    {
        if (_closing)
            return;
        if (visible && !IsVisible)
        {
            Show();
            Dispatcher.InvokeAsync(() => Apply(true), DispatcherPriority.Loaded);
        }
        else if (!visible && IsVisible)
            Hide();
    }

    public void Destroy()
    {
        _closing = true;
        _desktop?.Detach();
        Close();
    }

    public Skin Skin => new(Config.Theme ?? _app.Settings.Theme, Config.Dark ?? _app.Settings.Dark);

    void ApplySkin()
    {
        var s = Skin;
        _frame.Background = s.Card(Config.Transparency ?? _app.Settings.Transparency);
        _frame.BorderBrush = s.Dark ? UI.Brush("#537183A0") : UI.Brush("#DFFFFFFF");
        double transparency = Config.Transparency ?? _app.Settings.Transparency;
        _root.Effect = transparency >= 60 && !_app.Settings.PowerSaving ? new DropShadowEffect
        {
            Color = s.Dark ? Colors.Black : Colors.White,
            ShadowDepth = 0,
            BlurRadius = 3,
            Opacity = .9
        }

        : null;
        _frame.CornerRadius = new(s.Industrial ? 5 : 20);
        _frame.Effect = _app.Settings.PowerSaving || s.Industrial ? null : new DropShadowEffect
        {
            BlurRadius = 12,
            ShadowDepth = 2,
            Opacity = .12,
            Color = Colors.Black
        };
        _title.Foreground = s.Ink;
        _title.Text = Config.Title != "" ? Config.Title : WidgetConfig.Name(Config.Kind);
        _menuButton.Foreground = s.Muted;
        _source.Foreground = s.Muted;
        _icon.Content = UI.Icon(UI.IconFor(Config.Kind), s, 18);
        _grip.Visibility = Config.Locked ? Visibility.Collapsed : Visibility.Visible;
    }

    void Render()
    {
        var s = Skin;
        _title.Text = WidgetRenderer.Title(Config, _app.Hub);
        _body.Content = WidgetRenderer.Build(Config, _app.Hub, s, () => _app.OpenDetails(Config));
        _source.Text = Config.ClickThrough ? "鼠标穿透 · 从托盘恢复" : _app.Hub.Provenance(Config);
        _title.ToolTip = _title.Text;
    }

    void ShowMenu()
    {
        var s = Skin;
        var menu = new ContextMenu
        {
            Background = s.Surface,
            Foreground = s.Ink
        };
        void Item(string title, Action action, bool? check = null)
        {
            var i = new MenuItem
            {
                Header = title,
                Foreground = s.Ink,
                IsCheckable = check.HasValue,
                IsChecked = check ?? false
            };
            i.Click += (_, _) => action();
            menu.Items.Add(i);
        }

        Item("查看详情", () => _app.OpenDetails(Config));
        Item("设置组件", () => _app.Edit(Config));
        var appearance = new MenuItem
        {
            Header = "明暗外观",
            Foreground = s.Ink
        };
        foreach (var option in new[]
        {
            (Name: "跟随全局", Dark: (bool? )null),
            (Name: "浅色", Dark: (bool? )false),
            (Name: "深色", Dark: (bool? )true)
        }

        )
        {
            var choice = option;
            var item = new MenuItem
            {
                Header = choice.Name,
                Foreground = s.Ink,
                IsCheckable = true,
                IsChecked = Config.Dark == choice.Dark
            };
            item.Click += (_, _) =>
            {
                Config.Dark = choice.Dark;
                _app.Save();
                Apply();
            };
            appearance.Items.Add(item);
        }

        menu.Items.Add(appearance);
        menu.Items.Add(new Separator());
        Item("锁定位置", () =>
        {
            Config.Locked = !Config.Locked;
            _app.Save();
            Apply();
        }, Config.Locked);
        Item("始终置顶", () =>
        {
            Config.Topmost = !Config.Topmost;
            _app.Save();
            Apply(true);
        }, Config.Topmost);
        Item("鼠标穿透", () =>
        {
            Config.ClickThrough = !Config.ClickThrough;
            _app.Save();
            Apply(true);
        }, Config.ClickThrough);
        var alpha = new MenuItem
        {
            Header = "背景透明度",
            Foreground = s.Ink
        };
        foreach (var value in new[]
        {
            0,
            25,
            50,
            75,
            100
        }

        )
        {
            var i = new MenuItem
            {
                Header = value + "%",
                Foreground = s.Ink
            };
            i.Click += (_, _) =>
            {
                Config.Transparency = value;
                _app.Save();
                ApplySkin();
            };
            alpha.Items.Add(i);
        }

        var inherit = new MenuItem
        {
            Header = "跟随全局",
            Foreground = s.Ink
        };
        inherit.Click += (_, _) =>
        {
            Config.Transparency = null;
            _app.Save();
            ApplySkin();
        };
        alpha.Items.Add(inherit);
        menu.Items.Add(alpha);
        Item("删除组件", () => _app.Remove(Config));
        Item("打开管理器", _app.ShowManager);
        menu.IsOpen = true;
    }
}
