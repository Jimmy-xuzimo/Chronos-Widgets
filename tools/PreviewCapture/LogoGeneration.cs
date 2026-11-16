using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

static class LogoGeneration
{
 public static void Run(string directory)
 {
  var root=Path.GetFullPath(Path.Combine(directory,"../.."));
  var assets=Path.Combine(root,"src/ChronosWidgets/Assets");
  var scene=new DrawingVisual();using(var dc=scene.RenderOpen()){
   dc.DrawRoundedRectangle(new LinearGradientBrush(Color.FromRgb(80,119,179),Color.FromRgb(124,107,179),40),null,new Rect(0,0,256,256),52,52);
   foreach(var r in new[]{new Rect(52,52,62,82),new Rect(142,52,62,44),new Rect(52,162,62,42),new Rect(142,124,62,80)}) dc.DrawRoundedRectangle(Brushes.Transparent,new Pen(Brushes.White,8),r,10,10);
  }
  var bitmap=new RenderTargetBitmap(256,256,96,96,PixelFormats.Pbgra32);bitmap.Render(scene);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using var memory=new MemoryStream();encoder.Save(memory);var png=memory.ToArray();
  File.WriteAllBytes(Path.Combine(assets,"logo.png"),png);
  using(var file=File.Create(Path.Combine(assets,"app.ico")))using(var b=new BinaryWriter(file)){b.Write((ushort)0);b.Write((ushort)1);b.Write((ushort)1);b.Write((byte)0);b.Write((byte)0);b.Write((byte)0);b.Write((byte)0);b.Write((ushort)1);b.Write((ushort)32);b.Write(png.Length);b.Write(22);b.Write(png);}
  string svg="<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 64 64\"><defs><linearGradient id=\"a\" x2=\"1\" y2=\"1\"><stop stop-color=\"#5077b3\"/><stop offset=\"1\" stop-color=\"#7c6bb3\"/></linearGradient></defs><rect width=\"64\" height=\"64\" rx=\"13\" fill=\"url(#a)\"/><path d=\"M15 13H26Q28 13 28 15V31Q28 33 26 33H15Q13 33 13 31V15Q13 13 15 13Z M38 13H49Q51 13 51 15V22Q51 24 49 24H38Q36 24 36 22V15Q36 13 38 13Z M15 41H26Q28 41 28 43V49Q28 51 26 51H15Q13 51 13 49V43Q13 41 15 41Z M38 31H49Q51 31 51 33V49Q51 51 49 51H38Q36 51 36 49V33Q36 31 38 31Z\" fill=\"none\" stroke=\"white\" stroke-width=\"2\"/></svg>";
  File.WriteAllText(Path.Combine(assets,"logo.svg"),svg);File.WriteAllText(Path.Combine(assets,"widgets.svg"),svg);File.WriteAllText(Path.Combine(root,"website/assets/logo.svg"),svg);
 }
}
