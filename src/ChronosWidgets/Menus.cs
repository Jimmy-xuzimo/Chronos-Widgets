using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;

namespace ChronosWidgets;
// Own the complete popup surface, including the icon gutter and nested menus.
// Mixing dark text colors with the stock light MenuItem popup template is unsafe.
public static class Menus
{
    public static ContextMenu Create(Skin skin)
    {
        var menu = new ContextMenu
        {
            Background = skin.Surface,
            Foreground = skin.Ink,
            FontSize = 13,
            FontFamily = new("Segoe UI Variable Text, Microsoft YaHei UI"),
            Opacity = 1,
            BorderBrush = skin.Line,
            Padding = new(4),
            MinWidth = 190
        };
        var highlighted = new SolidColorBrush(Skin.Mix(skin.Surface.Color, skin.Accent.Color, skin.Dark ? .20 : .12));
        var itemStyle = new Style(typeof(MenuItem));
        itemStyle.Setters.Add(new Setter(Control.ForegroundProperty, skin.Ink));
        itemStyle.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
        itemStyle.Setters.Add(new Setter(Control.FontSizeProperty, 13d));
        itemStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(8, 6, 8, 6)));
        itemStyle.Setters.Add(new Setter(FrameworkElement.MinHeightProperty, 36d));
        itemStyle.Setters.Add(new Setter(Control.BorderBrushProperty, Brushes.Transparent));
        var frame = Surface(skin, "ItemFrame");
        frame.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
        frame.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
        frame.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
        var grid = new FrameworkElementFactory(typeof(Grid));
        var row = new FrameworkElementFactory(typeof(DockPanel));
        var checkHost = new FrameworkElementFactory(typeof(Border));
        checkHost.SetValue(FrameworkElement.WidthProperty, 22d);
        checkHost.SetValue(DockPanel.DockProperty, Dock.Left);
        var arrowHost = new FrameworkElementFactory(typeof(Border));
        arrowHost.SetValue(FrameworkElement.WidthProperty, 18d);
        arrowHost.SetValue(DockPanel.DockProperty, Dock.Right);
        var check = new FrameworkElementFactory(typeof(TextBlock), "CheckMark");
        check.SetValue(TextBlock.TextProperty, "✓");
        check.SetValue(TextBlock.ForegroundProperty, skin.Accent);
        check.SetValue(UIElement.VisibilityProperty, Visibility.Collapsed);
        check.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        checkHost.AppendChild(check);
        row.AppendChild(checkHost);
        var header = new FrameworkElementFactory(typeof(ContentPresenter));
        header.SetValue(ContentPresenter.ContentSourceProperty, "Header");
        header.SetValue(ContentPresenter.RecognizesAccessKeyProperty, true);
        header.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        header.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 10, 0));
        var arrow = new FrameworkElementFactory(typeof(TextBlock), "SubmenuArrow");
        arrow.SetValue(TextBlock.TextProperty, "›");
        arrow.SetValue(TextBlock.ForegroundProperty, skin.Muted);
        arrow.SetValue(TextBlock.FontSizeProperty, 18d);
        arrow.SetValue(UIElement.VisibilityProperty, Visibility.Collapsed);
        arrow.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        arrowHost.AppendChild(arrow);
        row.AppendChild(arrowHost);
        row.AppendChild(header);
        grid.AppendChild(row);
        var popup = new FrameworkElementFactory(typeof(Popup), "PART_Popup");
        popup.SetValue(Popup.AllowsTransparencyProperty, true);
        popup.SetValue(Popup.PlacementProperty, PlacementMode.Right);
        popup.SetValue(Popup.PopupAnimationProperty, SystemParameters.ClientAreaAnimation ? PopupAnimation.Fade : PopupAnimation.None);
        popup.SetValue(Popup.IsOpenProperty, new TemplateBindingExtension(MenuItem.IsSubmenuOpenProperty));
        popup.SetBinding(Popup.PlacementTargetProperty, new Binding { RelativeSource = RelativeSource.TemplatedParent });
        var nestedSurface = Surface(skin, "SubmenuSurface");
        nestedSurface.SetValue(Border.PaddingProperty, new Thickness(4));
        nestedSurface.SetValue(FrameworkElement.MinWidthProperty, 180d);
        nestedSurface.SetValue(TextElement.ForegroundProperty, skin.Ink);
        nestedSurface.AppendChild(new FrameworkElementFactory(typeof(ItemsPresenter)));
        popup.AppendChild(nestedSurface);
        grid.AppendChild(popup);
        frame.AppendChild(grid);
        var itemTemplate = new ControlTemplate(typeof(MenuItem))
        {
            VisualTree = frame
        };
        var hasItems = new Trigger
        {
            Property = ItemsControl.HasItemsProperty,
            Value = true
        };
        hasItems.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible, "SubmenuArrow"));
        itemTemplate.Triggers.Add(hasItems);
        var isChecked = new Trigger
        {
            Property = MenuItem.IsCheckedProperty,
            Value = true
        };
        isChecked.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible, "CheckMark"));
        itemTemplate.Triggers.Add(isChecked);
        foreach (var property in new[]
        {
            MenuItem.IsHighlightedProperty,
            MenuItem.IsSubmenuOpenProperty
        }

        )
        {
            var active = new Trigger
            {
                Property = property,
                Value = true
            };
            active.Setters.Add(new Setter(Control.BackgroundProperty, highlighted));
            active.Setters.Add(new Setter(Control.BorderBrushProperty, skin.Accent));
            itemTemplate.Triggers.Add(active);
        }

        var disabled = new Trigger
        {
            Property = UIElement.IsEnabledProperty,
            Value = false
        };
        disabled.Setters.Add(new Setter(UIElement.OpacityProperty, .5));
        itemTemplate.Triggers.Add(disabled);
        itemStyle.Setters.Add(new Setter(Control.TemplateProperty, itemTemplate));
        menu.Resources[typeof(MenuItem)] = itemStyle;
        var outer = Surface(skin, "MenuSurface");
        outer.SetValue(Border.PaddingProperty, new Thickness(4));
        outer.AppendChild(new FrameworkElementFactory(typeof(ItemsPresenter)));
        menu.Template = new ControlTemplate(typeof(ContextMenu))
        {
            VisualTree = outer
        };
        var line = new FrameworkElementFactory(typeof(Border));
        line.SetValue(FrameworkElement.HeightProperty, 1d);
        line.SetValue(Border.BackgroundProperty, skin.Line);
        line.SetValue(FrameworkElement.MarginProperty, new Thickness(8, 4, 8, 4));
        var separator = new Style(typeof(Separator));
        separator.Setters.Add(new Setter(Control.TemplateProperty, new ControlTemplate(typeof(Separator)) { VisualTree = line }));
        menu.Resources[typeof(Separator)] = separator;
        return menu;
    }

    static FrameworkElementFactory Surface(Skin skin, string name)
    {
        var frame = new FrameworkElementFactory(typeof(Border), name);
        frame.SetValue(Border.BackgroundProperty, skin.Surface);
        frame.SetValue(Border.BorderBrushProperty, skin.Line);
        frame.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        frame.SetValue(Border.CornerRadiusProperty, new CornerRadius(skin.Industrial ? 4 : 9));
        return frame;
    }
}
