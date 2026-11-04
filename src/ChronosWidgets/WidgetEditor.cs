using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace ChronosWidgets;
public sealed record Choice(string Id, string Label)
{
    public override string ToString() => Label;
}

public sealed class WidgetEditor : Window
{
    public WidgetEditor(App app, WidgetConfig original)
    {
        var config = original.Copy();
        var skin = app.Skin;
        Title = "设置 · " + WidgetConfig.Name(config.Kind);
        UI.StyleWindow(this);
        Width = 610;
        Height = 710;
        MinWidth = 500;
        MinHeight = 450;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = skin.Canvas;
        var p = new StackPanel
        {
            Margin = new(24)
        };
        Content = new ScrollViewer
        {
            Content = p,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        p.Children.Add(UI.Text("设置组件", skin, 26, true));
        p.Children.Add(UI.Caption("只改变本机显示，不修改服务器数据。", skin));
        TextBox Field(string label, string value)
        {
            p.Children.Add(UI.Text(label, skin, 12, false, true));
            var t = new TextBox
            {
                Text = value,
                Padding = new(9),
                FontSize = 14,
                MinHeight = 36,
                Margin = new(0, 4, 0, 12),
                Background = skin.Surface,
                Foreground = skin.Ink,
                BorderBrush = skin.Line
            };
            p.Children.Add(t);
            return t;
        }

        ComboBox Select(string label, Choice[] choices, string selected)
        {
            p.Children.Add(UI.Text(label, skin, 12, false, true));
            var box = new ComboBox
            {
                ItemsSource = choices,
                SelectedItem = choices.FirstOrDefault(c => c.Id == selected),
                MinHeight = 36,
                Margin = new(0, 4, 0, 12)
            };
            p.Children.Add(box);
            return box;
        }

        var title = Field("名称（留空使用来源名称）", config.Title);
        ComboBox? binding = null;
        var nodes = app.Hub.Overview.Rows("nodes");
        var services = app.Hub.Overview.Obj("services").Rows("items");
        switch (config.Kind)
        {
            case WidgetKind.Device:
                binding = Select("选择设备", new[] { new Choice("", "请选择设备") }.Concat(nodes.Select(n => new Choice(n.S("id"), n.S("name") + " · " + n.S("kind")))).ToArray(), config.Binding);
                break;
            case WidgetKind.Website:
                binding = Select("网站", new[] { new Choice("", "全部网站") }.Concat(services.Select(n => new Choice(n.S("id"), n.S("name")))).ToArray(), config.Binding);
                break;
            case WidgetKind.Projects:
                binding = Select("仓库", new[] { new Choice("", "全部项目") }.Concat(app.Hub.Overview.Obj("github").Obj("data").Rows("repos").Select(n => new Choice(n.S("full_name"), n.S("full_name")))).ToArray(), config.Binding);
                break;
            case WidgetKind.News:
                binding = Select("资讯分类", new[] { new Choice("", "全部分类") }.Concat(app.Hub.Overview.Obj("news").Obj("data").Rows("items").Select(n => n.S("category")).Distinct().Select(x => new Choice(x, x))).ToArray(), config.Binding);
                break;
            case WidgetKind.Entries:
                binding = Select("入口分类", new[] { new Choice("", "收藏优先"), new Choice("pinned", "仅收藏") }.Concat(app.Hub.Overview.Rows("entries").Select(n => n.S("group")).Distinct().Select(x => new Choice(x, x))).ToArray(), config.Binding);
                break;
        }

        ComboBox? filter = config.Kind == WidgetKind.Projects ? Select("项目筛选", new[] { new Choice("", "全部进展"), new Choice("open", "进行中"), new Choice("attention", "待关注") }, config.Filter) : null;
        var display = Select("显示器", Display.All().Select(d => new Choice(d.Id, d.Name)).ToArray(), config.Monitor);
        var size = Select("尺寸预设", new[] { new Choice("S", "小 · 240 × 144"), new Choice("M", "中 · 320 × 224"), new Choice("L", "大 · 400 × 320") }, "");
        var width = Field("宽度（DIP）", config.Width.ToString("0"));
        var height = Field("高度（DIP）", config.Height.ToString("0"));
        size.SelectionChanged += (_, _) =>
        {
            if (size.SelectedItem is Choice c)
            {
                var pair = c.Id == "S" ? (240, 144) : c.Id == "L" ? (400, 320) : (320, 224);
                width.Text = pair.Item1.ToString();
                height.Text = pair.Item2.ToString();
            }
        };
        var x = Field("水平位置（相对所选屏幕工作区）", config.X.ToString("0"));
        var y = Field("垂直位置", config.Y.ToString("0"));
        var theme = Select("配色", new[] { new Choice("", "跟随全局") }.Concat(Themes.All.Select(t => new Choice(t.Id, t.Name))).ToArray(), config.Theme ?? "");
        var appearance = Select("明暗外观", new[] { new Choice("", "跟随全局"), new Choice("light", "浅色"), new Choice("dark", "深色") }, config.Dark.HasValue ? config.Dark.Value ? "dark" : "light" : "");
        bool ownAlpha = config.Transparency.HasValue;
        var slider = new Slider
        {
            Minimum = 0,
            Maximum = 100,
            Value = config.Transparency ?? app.Settings.Transparency,
            IsEnabled = ownAlpha,
            Margin = new(0, 10, 0, 18)
        };
        var alpha = UI.Text("背景透明度 " + (int)slider.Value + "%", skin, 13);
        p.Children.Add(UI.Check("单独设置透明度", ownAlpha, skin, v =>
        {
            ownAlpha = v;
            slider.IsEnabled = v;
        }));
        slider.ValueChanged += (_, _) => alpha.Text = "背景透明度 " + (int)slider.Value + "%";
        p.Children.Add(alpha);
        p.Children.Add(slider);
        p.Children.Add(UI.Check("锁定位置与大小", config.Locked, skin, v => config.Locked = v));
        p.Children.Add(UI.Check("始终置顶", config.Topmost, skin, v => config.Topmost = v));
        p.Children.Add(UI.Check("鼠标穿透（从托盘可恢复）", config.ClickThrough, skin, v => config.ClickThrough = v));
        var status = UI.Text("", skin, 12);
        p.Children.Add(status);
        var actions = new WrapPanel();
        actions.Children.Add(UI.Button("保存组件", skin, () =>
        {
            if (!double.TryParse(width.Text, out var w) || !double.TryParse(height.Text, out var h) || !double.TryParse(x.Text, out var left) || !double.TryParse(y.Text, out var top) || new[]
            {
                w,
                h,
                left,
                top
            }.Any(v => !double.IsFinite(v)))
            {
                status.Text = "请填写有效数值";
                return;
            }

            config.Width = Math.Clamp(w, 240, 1200);
            config.Height = Math.Clamp(h, 144, 1000);
            config.X = left;
            config.Y = top;
            config.Title = title.Text.Trim()[..Math.Min(80, title.Text.Trim().Length)];
            if (binding?.SelectedItem is Choice b)
                config.Binding = b.Id;
            if (filter?.SelectedItem is Choice f)
                config.Filter = f.Id;
            if (display.SelectedItem is Choice d)
                config.Monitor = d.Id;
            config.Theme = (theme.SelectedItem as Choice)?.Id is string t && t != "" ? t : null;
            config.Transparency = ownAlpha ? slider.Value : null;
            config.Dark = (appearance.SelectedItem as Choice)?.Id switch
            {
                "light" => false,
                "dark" => true,
                _ => null
            };
            app.UpdateWidget(original, config);
            Close();
        }, true));
        actions.Children.Add(UI.Button("取消", skin, Close));
        p.Children.Add(actions);
    }
}
