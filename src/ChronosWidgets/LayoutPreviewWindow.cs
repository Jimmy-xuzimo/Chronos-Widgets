using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace ChronosWidgets;
public sealed class LayoutPreviewWindow : Window
{
    readonly App _app;
    readonly StackPanel _body = new();
    Point? _start;
    public LayoutPreviewWindow(App app)
    {
        _app=app; Title="Chronos · 屏幕布局";Width=760;Height=650;MinWidth=320;MinHeight=300;
        Content=new ScrollViewer {Content=_body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        _body.Margin=new(24);Background=app.Skin.Canvas;FontFamily=DesktopDesign.Font;
        UI.StyleWindow(this);Loaded+=(_,_)=>Draw();
    }
    void Draw()
    {
        var skin=_app.Skin;_body.Children.Clear();
        _body.Children.Add(UI.Text("屏幕布局与避让",skin,23,true));
        _body.Children.Add(UI.Text("绿色：安全预算 · 蓝色：本页组件 · 灰色：桌面图标 · 橙色：自定义避让。拖动预览添加禁放区域。",skin,12,false,true));
        var actions=new WrapPanel();actions.Children.Add(UI.Button("重新检测",skin,async()=>{if(_app.Workspace!=null){await _app.Workspace.Detect();_app.Workspace.Reflow();}Draw();}));
        actions.Children.Add(UI.Button("恢复推荐排布",skin,()=>{_app.ArrangeWidgets();Draw();}));
        actions.Children.Add(UI.Button("撤销排布",skin,()=>{_app.UndoArrangement();Draw();}));_body.Children.Add(actions);
        foreach(var screen in _app.Workspace?.Screens ?? Array.Empty<AdaptiveScreen>())
        {
            var display=screen.Display;var setting=_app.Workspace!.Setting(display.Id);
            int page=0;
            _body.Children.Add(UI.Text($"{display.Name} · {display.Work.Width:0} × {display.Work.Height:0} · {display.Scale*100:0}%",skin,14,true));
            _body.Children.Add(UI.Text(screen.Status,skin,12));
            double width=Math.Max(200,Math.Min(620,ActualWidth-70));double ratio=width/display.Work.Width;
            var canvas=new Canvas {Width=width,Height=display.Work.Height*ratio,Background=skin.Surface,ClipToBounds=true,Margin=new(0,12,0,12)};
            void Rect(Rect r, Brush fill, double opacity=.55)
            {
                var intersection=System.Windows.Rect.Intersect(r,display.Work);if(intersection.IsEmpty)return;
                var shape=new Rectangle {Width=intersection.Width*ratio,Height=intersection.Height*ratio,Fill=fill,Opacity=opacity,IsHitTestVisible=false};
                Canvas.SetLeft(shape,(intersection.X-display.Work.X)*ratio);Canvas.SetTop(shape,(intersection.Y-display.Work.Y)*ratio);canvas.Children.Add(shape);
            }
            Rect(screen.Budget,UI.Brush("#6AAE92"),.22);
            foreach(var obstacle in screen.Obstacles) Rect(obstacle,skin.Muted,.28);
            foreach(var zone in setting.Exclusions) Rect(new(display.Work.X+zone.X*display.Work.Width,display.Work.Y+zone.Y*display.Work.Height,zone.Width*display.Work.Width,zone.Height*display.Work.Height),UI.Brush("#CF8658"));
            foreach(var item in screen.Items.Where(p=>p.Page==page)) Rect(item.Pixels,skin.Accent);
            if(!screen.Pager.IsEmpty) Rect(screen.Pager,skin.Accent,.9);
            Rectangle? drawing=null;
            canvas.MouseLeftButtonDown+=(_,e)=>{_start=e.GetPosition(canvas);canvas.CaptureMouse();drawing=new Rectangle{Stroke=skin.Accent,StrokeThickness=2,IsHitTestVisible=false};canvas.Children.Add(drawing);};
            canvas.MouseMove+=(_,e)=>{if(_start is not Point start||drawing==null)return;var p=e.GetPosition(canvas);Canvas.SetLeft(drawing,Math.Clamp(Math.Min(start.X,p.X),0,width));Canvas.SetTop(drawing,Math.Clamp(Math.Min(start.Y,p.Y),0,canvas.Height));drawing.Width=Math.Min(Math.Abs(p.X-start.X),width-Canvas.GetLeft(drawing));drawing.Height=Math.Min(Math.Abs(p.Y-start.Y),canvas.Height-Canvas.GetTop(drawing));};
            canvas.MouseLeftButtonUp+=(_,_)=>{
                canvas.ReleaseMouseCapture();_start=null;if(drawing==null)return;
                if(drawing.Width>=8&&drawing.Height>=8)
                {
                    var persisted=_app.Settings.Screens.FirstOrDefault(s=>s.Monitor==display.Id);
                    if(persisted==null){persisted=new(){Monitor=display.Id};_app.Settings.Screens.Add(persisted);}
                    if(persisted.Exclusions.Count<100)persisted.Exclusions.Add(new(){X=Canvas.GetLeft(drawing)/width,Y=Canvas.GetTop(drawing)/canvas.Height,Width=drawing.Width/width,Height=drawing.Height/canvas.Height});
                    _app.Save();_app.Workspace.Reflow();
                }
                Draw();
            };
            _body.Children.Add(canvas);
            var buttons=new WrapPanel();
            var zoom=new Slider{Minimum=.65,Maximum=1.25,Value=setting.ContentScale,Width=140,VerticalAlignment=VerticalAlignment.Center,Margin=new(8)};
            buttons.Children.Add(UI.Text("组件缩放",skin,12));buttons.Children.Add(zoom);
            buttons.Children.Add(UI.Button("应用缩放",skin,()=>{var persisted=_app.Settings.Screens.FirstOrDefault(s=>s.Monitor==display.Id);if(persisted==null){persisted=new(){Monitor=display.Id};_app.Settings.Screens.Add(persisted);}persisted.ContentScale=zoom.Value;_app.Save();_app.Workspace.Reflow();Draw();}));
            for(int i=0;i<setting.Exclusions.Count;i++){int index=i;buttons.Children.Add(UI.Button($"删除避让 {i+1}",skin,()=>{setting.Exclusions.RemoveAt(index);_app.Save();_app.Workspace.Reflow();Draw();}));}
            _body.Children.Add(buttons);
            double area=screen.Items.Where(i=>i.Page==page).Sum(i=>i.Pixels.Width*i.Pixels.Height)+(screen.Pages>1?screen.Pager.Width*screen.Pager.Height:0);
            _body.Children.Add(UI.Text($"当前可见面积 {area/(display.Work.Width*display.Work.Height):P1} · 边界宽度上限 30% · 用户尺寸偏好保持独立",skin,12,false,true));
        }
    }
}
