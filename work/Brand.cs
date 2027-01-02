using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.IO;
#if !BRAND
using System.Windows.Controls;
using System.Windows.Threading;
#endif

static class Brand {
 static readonly Geometry center=Geometry.Parse("M16 28L35 23L84 55V73L65 78L16 46Z");
 static readonly Geometry upper=Geometry.Parse("M16 28L53 7L85 25L69 34L53 25L16 46Z");
 static readonly Geometry lower=Geometry.Parse("M84 73L47 94L15 76L31 67L47 76L84 55Z");

 // One vector drawing for the two title bars, the Windows icon and ICO export.
 internal static DrawingImage Draw(Brush top,Brush mid,Brush low,Brush tile){
  var art=new DrawingGroup();
  using(var d=art.Open()){
   if(tile!=null){
    d.DrawRoundedRectangle(tile,null,new Rect(0,0,128,128),28,28);
    d.PushTransform(new TranslateTransform(14,14));
   }
   d.DrawGeometry(mid,null,center);
   d.DrawGeometry(top,null,upper);
   d.DrawGeometry(low,null,lower);
   if(tile!=null)d.Pop();
  }
  return new DrawingImage(art);
 }
 public static void SaveIcon(Stream output,ImageSource image){
  int[] sizes={16,20,24,32,40,48,64,128,256};
  using(var writer=new BinaryWriter(output,System.Text.Encoding.UTF8,true)){
   writer.Write((short)0);writer.Write((short)1);writer.Write((short)sizes.Length);
   int offset=6+16*sizes.Length;
   using(var payload=new MemoryStream()){
    foreach(int size in sizes){
     var visual=new DrawingVisual();
     using(var ctx=visual.RenderOpen())ctx.DrawImage(image,new Rect(0,0,size,size));
     var bitmap=new RenderTargetBitmap(size,size,96,96,PixelFormats.Pbgra32);bitmap.Render(visual);
     var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
     int count;
     using(var frame=new MemoryStream()){png.Save(frame);count=(int)frame.Length;frame.WriteTo(payload);}
     writer.Write((byte)size);writer.Write((byte)size);writer.Write((short)0);writer.Write((short)1);
     writer.Write((short)32);writer.Write(count);writer.Write(offset);offset+=count;
    }
    payload.WriteTo(output);
   }
  }
 }
#if BRAND
 // Windows needs a file icon before a user's preferences are available.
 static Brush Fallback(string s){return (Brush)new BrushConverter().ConvertFromString("#"+s);}
 [STAThread] static void Main(){
  using(var f=File.Create("slate.ico"))SaveIcon(f,Draw(Fallback("C7BFFF"),Fallback("8071F0"),Fallback("A799FF"),Fallback("191922")));
 }
#else
 public static DrawingImage Mark(bool tile=false){
  return Draw(Slate.B("LogoTop"),Slate.B("LogoMid"),Slate.B("LogoLow"),tile?Slate.B("LogoTile"):null);
 }
 public static DrawingImage WindowImage(Color top,Color mid,Color low,Color tile){
  var icon=Draw(new SolidColorBrush(top),new SolidColorBrush(mid),new SolidColorBrush(low),new SolidColorBrush(tile));
  icon.Freeze();return icon;
 }
#endif
}
#if !BRAND
struct TitleOptions {
 public bool HideLogo,HideName;
}
partial class State {
 public TitleOptions TitleBar;
}
partial class Slate {
 // Collapsing the entire group also removes its divider and both margins.
 sealed class TitleMark:StackPanel {
  readonly Image logo;
  readonly TextBlock name;
  public TitleMark(bool small=false,bool divider=true){
   Orientation=Orientation.Horizontal;
   logo=Put(this,new Image{Source=Brand.Mark(),Width=small?15:20,Height=small?19:26},Dock.Left,small?7:10);
   name=Put(this,Word("Slate","LogoText",small?14:19));
   name.FontWeight=FontWeights.SemiBold;
   name.Margin=new Thickness(0,0,small?4:12,0);
   if(divider)Put(this,Rule(true));
  }
  // Local brushes keep hover out of the window icon and appearance preview.
  SolidColorBrush[] tint;
  public void Highlight(bool over,bool animate){
   string[] keys={"LogoTop","LogoMid","LogoLow","LogoText"};
   if(tint==null){
    tint=Array.ConvertAll(keys,k=>new SolidColorBrush(Palette.Get(k).Color));
    logo.Source=Brand.Draw(tint[0],tint[1],tint[2],null);
    name.Foreground=tint[3];
   }
   for(int i=0;i<tint.Length;i++){
    var brush=tint[i];var from=brush.Color;var to=Palette.Get(keys[i]).Color;
    if(over){
     var mix=i==3?Palette.Get("Accent").Color:Colors.White;
     to=Color.FromArgb(to.A,(byte)((to.R*3+mix.R)/4),(byte)((to.G*3+mix.G)/4),(byte)((to.B*3+mix.B)/4));
    }
    brush.Color=to;
    var fade=UI.Feedback.Tint(from,to,SlateTokens.Hover);
    if(!over&&i==3)fade.Completed+=(s,e)=>{if(!IsMouseOver&&tint!=null&&tint[3]==brush)RestoreInk();};
    brush.BeginAnimation(SolidColorBrush.ColorProperty,animate?fade:null);
   }
   if(!animate&&!over)RestoreInk();
  }
  public void RestoreInk(){logo.Source=Brand.Mark();name.Foreground=B("LogoText");tint=null;}
  public void Display(TitleOptions options){
   logo.Visibility=options.HideLogo?Visibility.Collapsed:Visibility.Visible;
   name.Visibility=options.HideName?Visibility.Collapsed:Visibility.Visible;
   Visibility=options.HideLogo&&options.HideName?Visibility.Collapsed:Visibility.Visible;
  }
 }
 TitleMark titleMark;
 Button editorHome;
 Button HomeMark(DockPanel header,TitleMark mark){
  var link=Put(header,Btn("","",ShowLauncher,double.NaN,34,Clear,"Back to launcher home"));
  ((UI.MotionButton)link).Quiet=true;
  link.ToolTip=null;link.Padding=new Thickness(0);link.Content=mark;
  OnIntent(link,()=>WarmPage("Home"),85);
  link.MouseEnter+=(s,e)=>mark.Highlight(true,Motion);
  link.MouseLeave+=(s,e)=>mark.Highlight(false,Motion);
  link.Unloaded+=(s,e)=>mark.RestoreInk();
  link.SetBinding(VisibilityProperty,new System.Windows.Data.Binding("Visibility"){Source=mark});
  mark.Display(state.TitleBar);return link;
 }
 readonly DispatcherTimer iconTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(60)};
 Color iconTop,iconMid,iconLow,iconTile;
 void SetupBrand(DockPanel header){
  titleMark=new TitleMark();editorHome=HomeMark(header,titleMark);
  iconTimer.Tick+=(s,e)=>RefreshWindowIcon();
  RefreshWindowIcon();
 }
 // Use the target palette, even during a theme transition. Freeze only a copy
 // for Windows so the real title-bar brushes can keep animating.
 void RefreshWindowIcon(bool defer=false){
  if(defer){if(!iconTimer.IsEnabled)iconTimer.Start();return;}
  iconTimer.Stop();
  bool dark=state.DarkMode;
  Color top=Palette.Sample("LogoTop",dark),mid=Palette.Sample("LogoMid",dark),
        low=Palette.Sample("LogoLow",dark),tile=Palette.Sample("LogoTile",dark);
  if(base.Icon!=null&&iconTop==top&&iconMid==mid&&iconLow==low&&iconTile==tile)return;
  base.Icon=Brand.WindowImage(top,mid,low,tile);
  iconTop=top;iconMid=mid;iconLow=low;iconTile=tile;
 }
}
#endif
