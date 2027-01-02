using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.IO;
using UI;

[assembly:System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]

namespace UI {
 // The arc is rasterized once per radius, DPI and color pair. The four quadrants
 // share the same coverage, including both sides of a 1-pixel outline.
 public sealed class SmoothBorder:Border {
  static readonly Dictionary<Tuple<int,int,Color,Color>,BitmapSource[]> cache=new Dictionary<Tuple<int,int,Color,Color>,BitmapSource[]>();
  static byte Round(double x){return (byte)Math.Min(255,Math.Max(0,Math.Round(x)));}
  static double Area(int x,int y,int r){
   if(r<=0)return 0;
   double near=x*x+y*y,far=(x+1)*(x+1)+(y+1)*(y+1);
   if(near>=(r+.25)*(r+.25))return 0;
   if(far<=(r-.25)*(r-.25))return 1;
   double coverage=0;
   const int n=16;
   for(int j=0;j<n;j++){
    double py=y+(j+.5)/n;
    for(int i=0;i<n;i++){
     double px=x+(i+.5)/n;
     double d=r-Math.Sqrt(px*px+py*py);
     coverage+=Math.Max(0,Math.Min(1,.5+d*2));
    }
   }
   return coverage/(n*n);
  }
  // A theme tween only changes the colors, never the coverage of the arc.
  static readonly Dictionary<int,double[]> coverageByRadius=new Dictionary<int,double[]>();
  static double[] Coverage(int r){
   double[] values;if(coverageByRadius.TryGetValue(r,out values))return values;
   values=new double[r*r];
   for(int y=0;y<r;y++)for(int x=0;x<r;x++)values[y*r+x]=Area(x,y,r);
   return coverageByRadius[r]=values;
  }
  static BitmapSource[] Corners(int r,int line,Color bg,Color stroke){
   var key=Tuple.Create(r,line,bg,stroke);BitmapSource[] images;
   if(cache.TryGetValue(key,out images))return images;
   var outerMask=Coverage(r);int inside=r-line;var innerMask=Coverage(inside);
   var bits=new byte[4][];for(int i=0;i<4;i++)bits[i]=new byte[r*r*4];
   for(int y=0;y<r;y++)for(int x=0;x<r;x++){
    double outer=outerMask[y*r+x],inner=x<inside&&y<inside?innerMask[y*inside+x]:0;
    double sa=(outer-inner)*stroke.A/255.0,fa=inner*bg.A/255.0;
    byte b=Round(fa*bg.B+sa*stroke.B),g=Round(fa*bg.G+sa*stroke.G),red=Round(fa*bg.R+sa*stroke.R),a=Round((sa+fa)*255);
    for(int q=0;q<4;q++){
     int pos=4*((q%2==0?r-1-x:x)+r*(q<2?r-1-y:y));
     bits[q][pos]=b;bits[q][pos+1]=g;bits[q][pos+2]=red;bits[q][pos+3]=a;
    }
   }
   images=new BitmapSource[4];
   for(int q=0;q<4;q++){
    images[q]=BitmapSource.Create(r,r,96,96,PixelFormats.Pbgra32,null,bits[q],4*r);images[q].Freeze();
   }
   if(cache.Count>=160)cache.Clear();
   cache[key]=images;return images;
  }
  protected override void OnDpiChanged(DpiScale oldDpi,DpiScale newDpi){
    base.OnDpiChanged(oldDpi,newDpi);InvalidateVisual();
  }
  // TemplateBinding can forward a brush without forwarding subproperty changes.
  // Listen while mounted so our cached corners follow the color of the flat fill.
  Brush liveFill,liveLine;
  public SmoothBorder(){
   Loaded+=(s,e)=>{Watch(ref liveFill,Background);Watch(ref liveLine,BorderBrush);InvalidateVisual();};
   Unloaded+=(s,e)=>{Watch(ref liveFill,null);Watch(ref liveLine,null);};
  }
  void ColorChanged(object sender,EventArgs args){InvalidateVisual();}
  void Watch(ref Brush current,Brush next){
   if(next!=null&&next.IsFrozen)next=null;
   if(current==next)return;
   if(current!=null&&!current.IsFrozen)current.Changed-=ColorChanged;
   current=next;
   if(current!=null)current.Changed+=ColorChanged;
  }
  protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e){
   base.OnPropertyChanged(e);
   if(!IsLoaded||e.OldValue==e.NewValue)return;
   if(e.Property==BackgroundProperty)Watch(ref liveFill,Background);
   if(e.Property==BorderBrushProperty)Watch(ref liveLine,BorderBrush);
  }
  protected override void OnRender(DrawingContext dc){
   var fill=Background as SolidColorBrush;var stroke=BorderBrush as SolidColorBrush;
   double w=RenderSize.Width,h=RenderSize.Height,scale=VisualTreeHelper.GetDpi(this).DpiScaleX;
   bool button=TemplatedParent is Button&&CornerRadius.TopLeft==7;
   int r=(int)Math.Min(Math.Round((button?Palette.Size("ControlRadius"):CornerRadius.TopLeft)*scale),Math.Floor(Math.Min(w,h)*scale*.5+.00001));
   int line=stroke==null?0:(int)Math.Round((button&&BorderThickness.Left>0?Palette.Size("ButtonWeight"):BorderThickness.Left)*scale);
   var owner=TemplatedParent as MotionButton;
   if(owner!=null&&owner.VectorCorners&&line==0){
    dc.DrawRoundedRectangle(Background,null,new Rect(RenderSize),r/scale,r/scale);return;
   }
   if(button&&r<=line){
    double inset=.5*line/scale;
    dc.DrawRoundedRectangle(fill,line==0?null:new Pen(stroke,line/scale),new Rect(inset,inset,Math.Max(0,w-2*inset),Math.Max(0,h-2*inset)),r/scale,r/scale);return;
   }
   if(r<1||r>100||r<=line||(Background!=null&&fill==null)||(BorderBrush!=null&&stroke==null)){base.OnRender(dc);return;}
   Color bg=fill==null?Colors.Transparent:fill.Color,edge=line==0?Colors.Transparent:stroke.Color;
   if(bg.A==0&&edge.A==0)return;
   var corners=Corners(r,line,bg,edge);
   double t=line/scale,s=r/scale,mw=w-2*s,mh=h-2*s;
   if(bg.A>0){
    if(mw>.0001)dc.DrawRectangle(fill,null,new Rect(s,t,mw,h-2*t));
    if(mh>.0001){dc.DrawRectangle(fill,null,new Rect(t,s,s-t,mh));dc.DrawRectangle(fill,null,new Rect(w-s,s,s-t,mh));}
   }
   if(edge.A>0){
    if(mw>.0001){dc.DrawRectangle(stroke,null,new Rect(s,0,mw,t));dc.DrawRectangle(stroke,null,new Rect(s,h-t,mw,t));}
    if(mh>.0001){dc.DrawRectangle(stroke,null,new Rect(0,s,t,mh));dc.DrawRectangle(stroke,null,new Rect(w-t,s,t,mh));}
   }
   for(int q=0;q<4;q++)dc.DrawImage(corners[q],new Rect(q%2==0?0:w-s,q<2?0:h-s,s,s));
  }
 }
}
partial class Slate {
 SmoothBorder backdrop;
 void FrameSetup(){
  AllowsTransparency=true;Background=Brushes.Transparent;
  Content=surface;backdrop=Put(surface,new SmoothBorder{Background=B("Canvas"),CornerRadius=new CornerRadius(20),IsHitTestVisible=false});
  Put(surface,root);root.Margin=new Thickness(8);root.ClipToBounds=true;
  StateChanged+=(s,e)=>{backdrop.CornerRadius=new CornerRadius(WindowState==WindowState.Maximized?0:Palette.Size("WindowRadius"));
   if(overlay!=null)overlay.CornerRadius=backdrop.CornerRadius;};
 }
}
partial class Slate {
 [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr h,int msg,IntPtr wp,IntPtr lp);
 async Task TestFrame(){
 var hwnd=new WindowInteropHelper(this).Handle;
 Func<int,int,int> hit=(x,y)=>{var pt=PointToScreen(new Point(x,y));return SendMessage(hwnd,132,IntPtr.Zero,(IntPtr)(((int)pt.X&65535)|((int)pt.Y<<16))).ToInt32();};
 File.WriteAllText("corners.txt", "layered="+AllowsTransparency+" dpi="+VisualTreeHelper.GetDpi(this).PixelsPerInchX+" left="+hit(2,60)+" right="+hit((int)ActualWidth-2,60)+" top="+hit(200,2)+" bottom="+hit(200,(int)ActualHeight-2));
 await Task.Delay(60);
 }
}
