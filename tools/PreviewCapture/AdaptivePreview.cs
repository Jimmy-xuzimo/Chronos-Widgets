using System.Reflection;
using System.IO;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ChronosWidgets;

// Offscreen actual layout and WPF controls, fictional data; no desktop access.
internal static class AdaptivePreview
{
 [STAThread] static void Main(string[] args)
 {
  if(args.Length!=1)throw new ArgumentException("Explicit output directory required");
  string output=Path.GetFullPath(args[0]);Directory.CreateDirectory(output);
  LogoGeneration.Run(output);
  var app=new App{ShutdownMode=ShutdownMode.OnExplicitShutdown};
  app.Startup+=async(_,_)=>{
   using var hub=new DataHub(()=>app.Settings);typeof(App).GetProperty(nameof(App.Hub))!.SetValue(app,hub);
   app.Settings.PowerSaving=true;
   app.Settings.Widgets=[new(){Kind=WidgetKind.ClockWeather},new(){Kind=WidgetKind.NextClass},new(){Kind=WidgetKind.Device,Binding="server"},new(){Kind=WidgetKind.Device,Binding="nas-demo"},new(){Kind=WidgetKind.Device,Binding="pc-demo"},new(){Kind=WidgetKind.Website},new(){Kind=WidgetKind.News},new(){Kind=WidgetKind.Entries}];
   await hub.StartAsync(null,true);
   foreach(var node in new[]{"server","nas-demo"})await hub.FetchAsync(DataHub.History(node,"24h"));
   foreach(var (theme,dark,name) in new[]{("macaron",false,"widgets-light.png"),("macaron",true,"widgets-dark.png"),("industrial",true,"widgets-industrial.png"),("arknights",true,"widgets-arknights.png"),("arknights",false,"widgets-arknights-light.png")})
   {
    app.Settings.Theme=theme;app.Settings.Dark=dark;
    var screen=new Display("demo","演示屏幕",new(0,0,1920,1080),new(0,0,1920,1032),1);
    var plan=AdaptiveLayout.Plan(screen,app.Settings.Widgets,new(),[new Rect(24,100,160,700)],true);
    var skin=app.Skin;var scene=new DrawingVisual();
    using(var dc=scene.RenderOpen())
    {
     dc.DrawRectangle(new LinearGradientBrush(UI.Color(dark?"#172630":"#DDECE5"),UI.Color(dark?"#292039":"#EBE0F0"),30),null,new(0,0,1920,1080));
     void Text(string text,double x,double y,int size,Brush brush)=>dc.DrawText(new FormattedText(text,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface(DesktopDesign.Font,FontStyles.Normal,FontWeights.Normal,FontStretches.Normal),size,brush,1),new(x,y));
     Text("CHRONOS WIDGETS",260,210,42,skin.Ink);Text("桌面有余地，信息有秩序。",260,278,26,skin.Muted);
     Text("每屏右侧 30% · 图标避让 · 分格单页 · 自由缩放",260,334,20,skin.Muted);
     Text("当前 WPF 控件与排布算法 · 全部为虚构演示",260,382,16,skin.Muted);
     for(int i=0;i<6;i++){dc.DrawRoundedRectangle(skin.Card(10),null,new(28,100+i*100,52,52),12,12);Text("演示入口",24,156+i*100,14,skin.Muted);}
     dc.DrawLine(new Pen(skin.Line,1),new(plan.Budget.X,20),new(plan.Budget.X,1010));
     foreach(var p in plan.Items.Where(p=>p.Page==0))
     {
      var config=app.Settings.Widgets.First(w=>w.Id==p.Id);var widget=new WidgetWindow(app,config);widget.SetPlacement(p,screen);
      var visual=(FrameworkElement)widget.Content;visual.Measure(p.Pixels.Size);visual.Arrange(new Rect(new Point(),p.Pixels.Size));visual.UpdateLayout();
      var tile=new RenderTargetBitmap((int)p.Pixels.Width,(int)p.Pixels.Height,96,96,PixelFormats.Pbgra32);tile.Render(visual);dc.DrawImage(tile,p.Pixels);
     }
     if(!plan.Pager.IsEmpty){dc.DrawRoundedRectangle(skin.Card(10),null,plan.Pager,16,16);Text($"‹             1 / {plan.Pages}             ›",plan.Pager.X+16,plan.Pager.Y+7,14,skin.Ink);}
    }
    var bitmap=new RenderTargetBitmap(1920,1080,96,96,PixelFormats.Pbgra32);bitmap.Render(scene);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using var file=File.Create(Path.Combine(output,name));encoder.Save(file);
   }
   app.Shutdown();
  };app.Run();
 }
}
