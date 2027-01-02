using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
partial class Slate {
 sealed partial class Studio {
  static readonly string[] blendNames={"Normal","Multiply","Screen","Overlay","Darken","Lighten","Add","Difference"};
  static int BlendPixel(int dest,int src,int mode){
   int a=(int)((uint)dest>>24);
   if(mode==0||a==0||((uint)src>>24)==0)return src;
   int result=src&unchecked((int)0xff000000);
   for(int i=0;i<=16;i+=8){
    int d=(dest>>i)&255,s=(src>>i)&255,b;
    switch(mode){
     case 1:b=(d*s+127)/255;break;
     case 2:b=255-((255-d)*(255-s)+127)/255;break;
     case 3:b=d<128?(2*d*s+127)/255:255-(2*(255-d)*(255-s)+127)/255;break;
     case 4:b=Math.Min(d,s);break;
     case 5:b=Math.Max(d,s);break;
     case 6:b=Math.Min(d+s,255);break;
     default:b=Math.Abs(d-s);break;
    }
    result|=((b*a+s*(255-a)+127)/255)<<i;
   }
   return result;
  }
  static int Over(int under,int over,int opacity){
   int alpha=(int)((uint)over>>24)*opacity/100;
   if(alpha==0)return under;
   if(alpha==255)return over;
   int baseAlpha=((int)((uint)under>>24)*(255-alpha)+127)/255;
   int a=alpha+baseAlpha;
   int val=a<<24;
   for(int i=0;i<=16;i+=8)val|=((((over>>i)&255)*alpha+((under>>i)&255)*baseAlpha+a/2)/a)<<i;
   return val;
  }
  static int[] Composite(Picture p){
   var pixels=new int[p.w*p.h];
   foreach(var l in p.layers){
    if(!l.visible)continue;
    for(int i=0;i<pixels.Length;i++)pixels[i]=Over(pixels[i],l.blend==0?l.px[i]:BlendPixel(pixels[i],l.px[i],l.blend),l.opacity);
   }
   return pixels;
  }
  static int Limit(int x,int n){return Math.Max(0,Math.Min(n-1,x));}
  static void Remember(List<Picture> list,Picture p){
   list.Add(p);
   int max=Math.Max(2,Math.Min(100,12000000/(p.w*p.h*p.layers.Count)));
   if(list.Count>max)list.RemoveRange(0,list.Count-max);
  }
  void Record(Picture previous){
   Remember(undo,previous);redo.Clear();Schedule(true);RefreshPicture();
  }
  void Edit(Action fn){
   var prev=pic.Clone();fn();Record(prev);
  }
  void History(bool forward){
   var src=forward?redo:undo;
   if(src.Count==0||stroke!=null)return;
   Remember(forward?undo:redo,pic);
   selection=Int32Rect.Empty;pic=src.Last();src.RemoveAt(src.Count-1);Schedule(true);RefreshPicture();
  }
  string tool="pencil",dragTool="";
  int gradientEnd=-1;
  bool seamless,radial;
  int diameter=1,ink=unchecked((int)0xffad9aff);
  int secondary=-1;
  bool secondaryStroke,editSecondary;
  int paintInk{get{return secondaryStroke?secondary:ink;}}
  int startX,startY,lastX,lastY;
  bool erase,showGrid=true,mirror,filled;
  double zoom,panX,panY,factor;
  Picture stroke;
  Point panStart;
  Canvas stage;
  Grid paper;
  Image art;
  Border pixelGrid,cursor;
  Int32Rect selection=Int32Rect.Empty;
  System.Windows.Shapes.Rectangle marquee;
  Picture clip;
  Int32Rect Region{get{return selection.IsEmpty?new Int32Rect(0,0,pic.w,pic.h):selection;}}
  bool Within(int x,int y){
   return selection.IsEmpty||(x>=selection.X&&y>=selection.Y&&x<selection.X+selection.Width&&y<selection.Y+selection.Height);
  }
  void SetSelection(Int32Rect rect){
   selection=rect;if(inspection!=null)inspection.Region();
   if(marquee==null)return;
   marquee.Visibility=rect.IsEmpty?Visibility.Collapsed:Visibility.Visible;
   if(rect.IsEmpty)return;
   marquee.Width=rect.Width*factor;marquee.Height=rect.Height*factor;
   Canvas.SetLeft(marquee,Canvas.GetLeft(paper)+rect.X*factor);Canvas.SetTop(marquee,Canvas.GetTop(paper)+rect.Y*factor);
  }
  void ClearSelection(){
   var r=Region;
   Edit(()=>{for(int y=r.Y;y<r.Y+r.Height;y++)Array.Clear(pic.Layer.px,y*pic.w+r.X,r.Width);});
  }
  void CopySelection(bool cut){
   var r=Region;clip=Flat(r.Width,r.Height,new int[r.Width*r.Height],"Selection");
   for(int y=0;y<r.Height;y++)Array.Copy(pic.Layer.px,(y+r.Y)*pic.w+r.X,clip.Layer.px,y*r.Width,r.Width);
   if(cut)ClearSelection();
   Note((cut?"Cut ":"Copied ")+r.Width+" × "+r.Height+" px   ·   Ctrl V to paste into a new layer");
  }
  void Paste(){
   if(clip==null){Note("Select pixels and press Ctrl C to copy them first.");return;}
   var r=Region;var layer=new Sheet{name="Pasted",px=new int[pic.w*pic.h]};
   for(int y=0;y<Math.Min(clip.h,pic.h-r.Y);y++)
    Array.Copy(clip.Layer.px,y*clip.w,layer.px,(y+r.Y)*pic.w+r.X,Math.Min(clip.w,pic.w-r.X));
   SetSelection(Int32Rect.Empty);AddLayer(layer);Choose("paint-move");
  }
  TextBlock zoomText,coords;
  int[] composite;
  Brush CanvasBrush(){return host.opt.canvasStyle==1?Brushes.White:Checks(host.opt.canvasStyle==2);}
  static Brush Checks(bool white=false){
   var group=new DrawingGroup();
   using(var d=group.Open()){
    d.DrawRectangle(B(white?"FFFFFF":"26262D"),null,new Rect(0,0,16,16));
    d.DrawRectangle(B(white?"D4D4D4":"303038"),null,new Rect(0,0,8,8));d.DrawRectangle(B(white?"D4D4D4":"303038"),null,new Rect(8,8,8,8));
   }
   return new DrawingBrush(group){ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,16,16),TileMode=TileMode.Tile};
  }
  static Brush Lattice(double step,bool dots){
   var group=new DrawingGroup();
   using(var d=group.Open()){
    d.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,step,step));
    if(dots)d.DrawEllipse(B("22AAAAAA"),null,new Point(1,1),.85,.85);
    else {
     var b=B("28000000");
     d.DrawRectangle(b,null,new Rect(0,0,1,step));d.DrawRectangle(b,null,new Rect(0,0,step,1));
     d.DrawRectangle(B("18FFFFFF"),null,new Rect(1,1,step-1,.7));
     d.DrawRectangle(B("18FFFFFF"),null,new Rect(1,1,.7,step-1));
    }
   }
   return new DrawingBrush(group){ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,step,step),TileMode=TileMode.Tile};
  }
  void Stage(Panel panel){
   stage=Put(panel,new Canvas{Background=Lattice(14,true),ClipToBounds=true,Focusable=true,Cursor=Cursors.Cross});
   showGrid=host.opt.canvasStyle!=1;paper=Put(stage,new Grid{Background=CanvasBrush(),IsHitTestVisible=false});
   art=Put(paper,new Image{Stretch=Stretch.Fill});
   RenderOptions.SetBitmapScalingMode(art,BitmapScalingMode.NearestNeighbor);
   pixelGrid=Put(paper,new Border());
   marquee=Put(stage,new System.Windows.Shapes.Rectangle{Stroke=Brushes.White,StrokeThickness=1.5,StrokeDashArray=new DoubleCollection{3,2},IsHitTestVisible=false});
   cursor=Put(stage,new Border{BorderBrush=Brushes.White,BorderThickness=new Thickness(1),Background=B("22FFFFFF"),Visibility=Visibility.Collapsed,IsHitTestVisible=false});
   stage.SizeChanged+=(s,e)=>Layout();
   stage.MouseWheel+=(s,e)=>{Zoom(e.Delta>0?1:-1,e.GetPosition(stage));e.Handled=true;};
   stage.MouseDown+=Begin;stage.MouseMove+=Move;
   stage.MouseUp+=(s,e)=>stage.ReleaseMouseCapture();
   stage.LostMouseCapture+=(s,e)=>Finish();
   stage.MouseLeave+=(s,e)=>{cursor.Visibility=Visibility.Collapsed;coords.Text="";};
  }
  void Layout(){
   if(stage==null||stage.ActualWidth<1||stage.ActualHeight<1)return;
   double w=stage.ActualWidth,h=stage.ActualHeight;
   double fit=Math.Min(Math.Max(1,w-38)/pic.w,Math.Max(1,h-38)/pic.h);
   factor=zoom>0?zoom:fit>=1?Math.Floor(fit):fit;
   paper.Width=pic.w*factor;paper.Height=pic.h*factor;
   double mx=Math.Max(0,(w+paper.Width)/2-24),my=Math.Max(0,(h+paper.Height)/2-24);
   panX=Math.Max(-mx,Math.Min(mx,panX));panY=Math.Max(-my,Math.Min(my,panY));
   Canvas.SetLeft(paper,Math.Round((w-paper.Width)/2+panX));Canvas.SetTop(paper,Math.Round((h-paper.Height)/2+panY));
   SetSelection(selection);
   if(!showGrid||factor<7)pixelGrid.Background=null;
   else if(pixelGrid.Background==null||((DrawingBrush)pixelGrid.Background).Viewport.Width!=factor)pixelGrid.Background=Lattice(factor,false);
   zoomText.Text=Math.Round(factor*100)+"%";cursor.Visibility=Visibility.Collapsed;
  }
  void Zoom(int dir,Point at){
   if(dir==0){zoom=panX=panY=0;Layout();return;}
   double next=Math.Max(.0625,Math.Min(160,factor*(dir>0?1.25:.8)));
   if(next>=4)next=Math.Round(next);
   double x=at.X-stage.ActualWidth/2,y=at.Y-stage.ActualHeight/2;
   panX=x-(x-panX)*next/factor;panY=y-(y-panY)*next/factor;
   zoom=next;Layout();
  }
  void Render(){
   composite=Composite(pic);
   art.Source=Art(pic.w,pic.h,composite);
   QueueScene();
  }
  void Flood(int x,int y,int c){
   int seed=y*pic.w+x;
   int[] a=pic.Layer.px;int target=a[seed];
   if(c==target)return;
   var stack=new Stack<int>();stack.Push(seed);
   while(stack.Count>0){
    int i=stack.Pop();if(a[i]!=target||!Within(i%pic.w,i/pic.w))continue;
    a[i]=c;
    if(i%pic.w>0)stack.Push(i-1);if(i%pic.w<pic.w-1)stack.Push(i+1);
    if(i>=pic.w)stack.Push(i-pic.w);if(i<a.Length-pic.w)stack.Push(i+pic.w);
   }
  }
  void Stamp(int x,int y){
   double mid=(diameter-1)/2.0;
   for(int j=0;j<diameter;j++)for(int i=0;i<diameter;i++){
    int u=x+i-diameter/2,v=y+j-diameter/2;
    if(seamless){u=(u%pic.w+pic.w)%pic.w;v=(v%pic.h+pic.h)%pic.h;}
    if(u<0||u>=pic.w||v<0||v>=pic.h)continue;
    if(dragTool=="paint-brush"&&((i-mid)*(i-mid)+(j-mid)*(j-mid)>diameter*diameter*.25))continue;
    Pixel(u,v);if(mirror)Pixel(pic.w-1-u,v);
   }
  }
  void Pixel(int x,int y){
   if(!Within(x,y))return;
   int i=y*pic.w+x;
   pic.Layer.px[i]=erase?0:dragTool=="paint-brush"?Over(stroke.Layer.px[i],paintInk,100):paintInk;
  }
  void Line(int x1,int y1,int x2,int y2){
   int n=Math.Max(Math.Abs(x2-x1),Math.Abs(y2-y1));
   if(n==0){Stamp(x1,y1);return;}
   for(int i=0;i<=n;i++)Stamp(x1+(int)Math.Round((x2-x1)*(double)i/n),y1+(int)Math.Round((y2-y1)*(double)i/n));
  }
  void DrawTo(int x,int y){
   int l=Math.Min(startX,x),t=Math.Min(startY,y),r=Math.Max(startX,x),b=Math.Max(startY,y);
   if(dragTool=="marquee"){
    SetSelection(new Int32Rect(l,t,r-l+1,b-t+1));lastX=x;lastY=y;return;
   }else if(dragTool=="color-fan"){
    var region=Region;double dx=x-startX,dy=y-startY,len=Math.Max(1,dx*dx+dy*dy);
    for(int j=region.Y;j<region.Y+region.Height;j++)for(int i=region.X;i<region.X+region.Width;i++){
     double u=i-startX,v=j-startY;
     double f=host.ClampSize(radial?Math.Sqrt((u*u+v*v)/len):(u*dx+v*dy)/len,0,1);
     int c=0;
     for(int shift=0;shift<32;shift+=8)c|=(int)Math.Round(((paintInk>>shift)&255)*(1-f)+((gradientEnd>>shift)&255)*f)<<shift;
     pic.Layer.px[j*pic.w+i]=c;
    }
   }else if(dragTool=="paint-fill"&&Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)){
    int target=pic.Layer.px[y*pic.w+x];
    for(int i=0;i<pic.Layer.px.Length;i++)if(pic.Layer.px[i]==target&&Within(i%pic.w,i/pic.w))pic.Layer.px[i]=erase?0:paintInk;
   }else if(dragTool=="paint-fill"){
    Flood(x,y,erase?0:paintInk);if(mirror)Flood(pic.w-1-x,y,erase?0:paintInk);
   }else if(dragTool=="pencil"||dragTool=="paint-brush"||dragTool=="eraser"){
    Line(lastX,lastY,x,y);
   }else{
    Array.Copy(stroke.Layer.px,pic.Layer.px,pic.w*pic.h);
    if(dragTool=="paint-move"){
     Array.Clear(pic.Layer.px,0,pic.w*pic.h);
     int dx=x-startX,dy=y-startY;
     for(int j=Math.Max(0,-dy);j<Math.Min(pic.h,pic.h-dy);j++)
      Array.Copy(stroke.Layer.px,j*pic.w+Math.Max(0,-dx),pic.Layer.px,(j+dy)*pic.w+Math.Max(0,dx),pic.w-Math.Abs(dx));
    }else if(dragTool=="paint-line"||l==r||t==b)Line(startX,startY,x,y);
    else if(dragTool=="square"){
     if(filled)for(int v=t;v<=b;v++)Line(l,v,r,v);
     else {Line(l,t,r,t);Line(l,b,r,b);Line(l,t,l,b);Line(r,t,r,b);}
    }else{
     double cx=(l+r)*.5,cy=(t+b)*.5,rx=(r-l)*.5,ry=(b-t)*.5;
     int steps=(int)Math.Ceiling(8*Math.Max(rx,ry));
     for(int k=0;k<=steps;k++){
      double a=k*Math.PI*2/steps;
      int px=(int)Math.Round(cx+rx*Math.Cos(a)),py=(int)Math.Round(cy+ry*Math.Sin(a));
      if(filled)Line(px,py,l+r-px,py);else Stamp(px,py);
     }
    }
   }
   lastX=x;lastY=y;Render();
  }
  bool Cell(MouseEventArgs e,out int x,out int y){
   var pos=e.GetPosition(paper);x=(int)Math.Floor(pos.X/factor);y=(int)Math.Floor(pos.Y/factor);
   return x>=0&&y>=0&&x<pic.w&&y<pic.h;
  }
  void Begin(object sender,MouseButtonEventArgs e){
   if(stage.IsMouseCaptured)return;
   stage.Focus();e.Handled=true;
   if(e.ChangedButton==MouseButton.Middle||Keyboard.IsKeyDown(Key.Space)||tool=="paint-pan"){
    dragTool="paint-pan";panStart=e.GetPosition(stage);stage.CaptureMouse();return;
   }
   int x,y;if(!Cell(e,out x,out y))return;
   if(tool=="pipette"||Keyboard.Modifiers.HasFlag(ModifierKeys.Alt)){editSecondary=e.ChangedButton==MouseButton.Right;SetInk(composite[y*pic.w+x]);return;}
   if(!pic.Layer.visible&&tool!="marquee"){Note("Show the selected layer to paint.");return;}
   if(tool=="paint-move")SetSelection(Int32Rect.Empty);
   erase=tool=="eraser";secondaryStroke=e.ChangedButton==MouseButton.Right;
   dragTool=tool;lastX=startX=x;lastY=startY=y;stroke=pic.Clone();stage.CaptureMouse();DrawTo(x,y);
   if(tool=="paint-fill")stage.ReleaseMouseCapture();
  }
  void Move(object sender,MouseEventArgs e){
   if(stage.IsMouseCaptured&&dragTool=="paint-pan"){
    Point at=e.GetPosition(stage);panX+=at.X-panStart.X;panY+=at.Y-panStart.Y;panStart=at;Layout();return;
   }
   int x,y;bool inside=Cell(e,out x,out y);
   cursor.Visibility=inside&&factor>=3&&tool!="paint-pan"?Visibility.Visible:Visibility.Collapsed;
   coords.Text=inside?x+" , "+y:"";
   int n=tool=="pipette"||tool=="paint-fill"||tool=="paint-move"||tool=="marquee"?1:diameter;
   cursor.Width=cursor.Height=factor*n;Canvas.SetLeft(cursor,Canvas.GetLeft(paper)+(x-n/2)*factor);Canvas.SetTop(cursor,Canvas.GetTop(paper)+(y-n/2)*factor);
   x=Limit(x,pic.w);y=Limit(y,pic.h);
   if(stage.IsMouseCaptured&&stroke!=null&&(lastX!=x||lastY!=y))DrawTo(x,y);
  }
  void Finish(){
   if(stroke==null)return;
   var before=stroke;stroke=null;
   if(before.Layer.px.SequenceEqual(pic.Layer.px))return;
   if(!erase&&dragTool!="paint-move"){
    draft.recent.Remove(paintInk);draft.recent.Insert(0,paintInk);draft.recent=draft.recent.Take(8).ToList();Swatches();
   }
   Record(before);
  }
  void Transform(string op){
   Edit(()=>{
    int w=pic.w,h=pic.h;
    var src=pic.Layer.px;var undoSource=(int[])src.Clone();
    for(int j=0;j<h;j++)for(int i=0;i<w;i++){
     int k=j*w+i;
     if(op=="Flip horizontally")src[k]=undoSource[j*w+w-1-i];
     else if(op=="Flip vertically")src[k]=undoSource[(h-1-j)*w+i];
     else if(op=="Rotate 90°")src[k]=undoSource[(h-1-i)*w+j];
     else src[k]=0;
    }
   });
  }
  public void Shortcut(KeyEventArgs e){
   if(e.OriginalSource is TextBox||stage==null||!Visible)return;
   if(!stage.IsMouseCaptured&&!expanded&&e.Key==Key.Tab&&Keyboard.Modifiers.HasFlag(ModifierKeys.Control)&&draft.open.Count>1){
    int direction=Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)?-1:1;
    Select(draft.open[(draft.open.IndexOf(key)+direction+draft.open.Count)%draft.open.Count]);e.Handled=true;return;
   }
   if(SceneKey(e)){e.Handled=true;return;}
   if(expanded){
    if(e.Key==Key.Escape){ExpandBrowser(false);e.Handled=true;}
    else if(e.Key==Key.F&&Keyboard.Modifiers==ModifierKeys.Control){search.Focus();search.SelectAll();e.Handled=true;}
    return;
   }
   if(stage.IsMouseCaptured){
    if(e.Key==Key.Escape){if(stroke!=null){pic=stroke;stroke=null;Render();}stage.ReleaseMouseCapture();e.Handled=true;}
    return;
   }
   bool ctrl=Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
   if(ctrl&&e.Key==Key.Z)History(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
   else if(ctrl&&e.Key==Key.Y)History(true);
   else if(ctrl&&e.Key==Key.S){if(Flush())Note("Draft saved for "+version);}
   else if(ctrl&&e.Key==Key.E)Export(false);
   else if(ctrl&&e.Key==Key.C)CopySelection(false);
   else if(ctrl&&e.Key==Key.X)CopySelection(true);
   else if(ctrl&&e.Key==Key.V)Paste();
   else if(ctrl&&e.Key==Key.A)SetSelection(new Int32Rect(0,0,pic.w,pic.h));
   else if((ctrl&&e.Key==Key.D)||e.Key==Key.Escape)SetSelection(Int32Rect.Empty);
   else if(e.Key==Key.Delete&&!selection.IsEmpty)ClearSelection();
   else if(ctrl&&e.Key==Key.D0)Zoom(0,new Point());
   else if(ctrl)return;
   else if(e.Key==Key.OemOpenBrackets||e.Key==Key.OemCloseBrackets){diameter=Math.Max(1,Math.Min(64,diameter+(e.Key==Key.OemOpenBrackets?-1:1)));Tools();}
   else if(e.Key==Key.X)SwapColors();
   else if(e.Key==Key.G){showGrid=!showGrid;Layout();Tools();}
   else if(e.Key==Key.M){mirror=!mirror;Tools();}
   else if(bindings.ContainsKey(e.Key))Choose(bindings[e.Key]);
   else return;
   e.Handled=true;
  }
 }
}

