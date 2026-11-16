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
    WidgetConfig? _layout;
    int _density;
    WidgetConfig Layout => _layout ?? Config;
    readonly Viewbox _viewport = new() { Stretch = Stretch.Fill, ClipToBounds = true };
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
        MinWidth = 0;
        MinHeight = 0;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ResizeMode = ResizeMode.NoResize;
        ShowActivated = false;
        UseLayoutRounding = true;
        SnapsToDevicePixels = true;
        Content = _viewport;
        _viewport.Child = _frame;
        Opacity = 0;
        _frame.Child = _root;
        _frame.Margin = new(5);
        _frame.BorderThickness = new(1);
        _frame.Padding = new(12, 8, 12, 10);
        _root.RowDefinitions.Add(new() { Height = new GridLength(32) });
        _root.RowDefinitions.Add(new() { Height = new GridLength(1, GridUnitType.Star) });
        _root.RowDefinitions.Add(new() { Height = new GridLength(18) });
        _header.ColumnDefinitions.Add(new() { Width = new GridLength(25) });
        _header.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
        _header.ColumnDefinitions.Add(new() { Width = new GridLength(32) });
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
        _source.FontSize = 12;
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
            if (_layout == null || Config.Locked || ParentButton(e.OriginalSource as DependencyObject))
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
            if (_layout == null) Hide();
            else Opacity = 1;
        };
        DpiChanged += (_, _) => { Display.Invalidate(); _app.Workspace?.ScreenChanged(); };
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
        if (IsVisible) WidgetRenderer.UpdateClock(_body.Content as FrameworkElement, Layout, _app.Hub);
    }

    void BeginDrag(bool resize)
    {
        _dragStart = DesktopAttachment.Cursor();
        _x = Layout.X;
        _y = Layout.Y;
        _width = Config.Width;
        _height = Config.Height;
        _moving = !resize;
        _resizing = resize;
        CaptureMouse();
    }

    void Move(object sender, MouseEventArgs e)
    {
        if (!_moving && !_resizing) return;
        if (_moving && _layout != null)
        {
            var screen=_app.Workspace?.Screens.FirstOrDefault(s=>s.Display.Id==Layout.Monitor);
            if(screen==null)return;
            var cursor=DesktopAttachment.Cursor();
            var origin=screen.Display.ToScreen(_x,_y);
            var target=new Rect(Math.Clamp(origin.X+cursor.X-_dragStart.X,screen.Budget.Left,screen.Budget.Right-Layout.Width*screen.Display.Scale),Math.Clamp(origin.Y+cursor.Y-_dragStart.Y,screen.Budget.Top,screen.Budget.Bottom-Layout.Height*screen.Display.Scale),Layout.Width*screen.Display.Scale,Layout.Height*screen.Display.Scale);
            var clearance=target;clearance.Inflate(4*screen.Display.Scale,4*screen.Display.Scale);
            if(screen.Obstacles.Any(o=>clearance.IntersectsWith(o))||(!screen.Pager.IsEmpty&&clearance.IntersectsWith(screen.Pager))||screen.Items.Any(p=>p.Id!=Config.Id&&_app.Workspace!.IsOnPage(p.Id)&&clearance.IntersectsWith(p.Pixels)))return;
            var drag=Layout.Copy();drag.X=(target.X-screen.Display.Work.X)/screen.Display.Scale;drag.Y=(target.Y-screen.Display.Work.Y)/screen.Display.Scale;
            _desktop?.Place(drag);
        }
        if (_resizing && _layout != null)
        {
            double delta = (DesktopAttachment.Cursor().Y-_dragStart.Y)/Display.Resolve(Layout.Monitor).Scale;
            Config.Height = Math.Clamp(_height + delta,144,1000);
        }
    }
    void EndDrag(object sender, MouseButtonEventArgs e)
    {
        if (!_moving && !_resizing) return;
        bool moving = _moving; _moving = _resizing = false; ReleaseMouseCapture();
        if (moving)
        {
            var cursor = DesktopAttachment.Cursor();
            var target = _app.Workspace?.Screens.FirstOrDefault(s=>s.Budget.Contains(cursor));
            if (target != null)
            {
                Config.Monitor = target.Display.Id;
                var before = target.Items.Where(p=>p.Page==Math.Clamp(_app.Workspace!.Setting(target.Display.Id).Page,0,Math.Max(0,target.Pages-1)) && p.Id!=Config.Id).OrderBy(p=>p.Pixels.Y).FirstOrDefault(p=>p.Pixels.Y>cursor.Y);
                if (before != null)
                {
                    _app.Settings.Widgets.Remove(Config);
                    int index = _app.Settings.Widgets.FindIndex(w=>w.Id==before.Id);
                    _app.Settings.Widgets.Insert(Math.Max(0,index),Config);
                }
            }
        }
        _app.Save(); _app.Workspace?.Reflow();
    }

    public void SetPlacement(AdaptivePlacement placement, Display display)
    {
        var view = Config.Copy();
        _density=placement.Density;
        view.Monitor=display.Id; view.X=(placement.Pixels.X-display.Work.X)/display.Scale; view.Y=(placement.Pixels.Y-display.Work.Y)/display.Scale;
        view.Width=placement.Pixels.Width/display.Scale; view.Height=placement.Pixels.Height/display.Scale;
        _layout=view;
        double desired=Math.Min(display.Work.Width/1920,display.Work.Height/1080)/display.Scale;
        double scale=_density>=2?1:Math.Max(1,Math.Min(desired,Math.Min(view.Width/160,view.Height/144)));
        _header.Visibility=_density>=3?Visibility.Collapsed:Visibility.Visible;
        _root.RowDefinitions[0].Height=new GridLength(_density>=3?0:_density>=2?20:_density==1?26:32);
        _root.RowDefinitions[2].Height=new GridLength(_density>0?0:18);
        _source.Visibility=_density>0?Visibility.Collapsed:Visibility.Visible;
        _frame.Padding=_density>=2?new Thickness(3):_density==1?new Thickness(6,4,6,4):new Thickness(12,8,12,10);
        _body.Margin=_density>=2?new Thickness(0):new Thickness(0,4,0,4);
        _title.FontSize=_density>=2?10:12;
        _header.ColumnDefinitions[0].Width=new GridLength(_density>=2?18:25);
        _header.ColumnDefinitions[2].Width=new GridLength(_density>=2?18:32);
        _frame.Width=Math.Max(1,view.Width/scale-10); _frame.Height=Math.Max(1,view.Height/scale-10);
        Width=view.Width; Height=view.Height;
        _desktop?.Place(view); ApplySkin(); Render(); Opacity=1;
    }

    public void Apply(bool reattach = false)
    {
        if (_closing)
            return;
        if (_layout == null) return;
        Width = Layout.Width;
        Height = Layout.Height;
        ApplySkin();
        if (_desktop != null)
        {
            if (reattach)
                _desktop.Apply(Config.Topmost, Config.ClickThrough);
            _desktop.Place(Layout);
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
            BlurRadius = 5,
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
        var render = Config.Copy(); render.Width = _frame.Width; render.Height = _frame.Height;
        _body.Content = _density>=2 ? WidgetRenderer.BuildMicro(render,_app.Hub,s,()=>_app.OpenDetails(Config),_density>=3) : WidgetRenderer.Build(render, _app.Hub, s, () => _app.OpenDetails(Config));
        _source.Text = Config.ClickThrough ? "鼠标穿透 · 从托盘恢复" : _app.Hub.Provenance(Config);
        _title.ToolTip = _title.Text;
    }

    void ShowMenu()
    {
        var s = Skin;
        var menu = Menus.Create(s);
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
