using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

partial class Slate {
 sealed partial class Studio {
  string SurfaceAt(Point point){
   bool before=comparison==1||comparison==2&&point.X<skyPanel.ActualWidth*dividerRatio;
   var scene=before?original:live;
   string found=null;
   VisualTreeHelper.HitTest(before?beforeView:sceneView,null,hit=>{
    var ray=hit as RayMeshGeometry3DHitTestResult;
    if(ray==null)return HitTestResultBehavior.Continue;
    if(scene.subject.Children.Contains(ray.ModelHit))found=key;
    else foreach(var pair in scene.surfaces)if(pair.Value==ray.ModelHit){
     var path=ScenePath(pair.Key);
     if(entries.ContainsKey(path)||draft.files.ContainsKey(path))found=path;
     break;
    }
    return found==null?HitTestResultBehavior.Continue:HitTestResultBehavior.Stop;
   },new PointHitTestParameters(point));
   return found;
  }
  void PickSurface(Point point){
   string name=SurfaceAt(point);
   if(name==null){Note("Click a textured block or item.");return;}
   Select(name);if(name!=key)return;
   if(comparison!=0)CompareScene(0);
   if(!splitScene)SetSplit();stage.Focus();
  }
  static int AdjustChannel(int n,double gain,int light){
   return Limit((int)Math.Round((n-127.5)*gain+127.5+light*2.55),256);
  }
  static int Adjust(int c,int hueShift,int saturation,int light,int contrast){
   if((c>>24)==0)return c;
   double r=(c>>16&255)/255d,g=(c>>8&255)/255d,b=(c&255)/255d;
   double v=Math.Max(r,Math.Max(g,b)),d=v-Math.Min(r,Math.Min(g,b));
   double hue=d==0?0:(v==r?(g-b)/d:v==g?2+(b-r)/d:4+(r-g)/d)/6;
   var a=Hsv((hue+2+hueShift/360d)%1,v==0?0:Math.Min(1,d/v*(1+saturation*.01)),v,1);
   double gain=1+contrast*.01;
   return (c&unchecked((int)0xff000000))|AdjustChannel(a.R,gain,light)<<16|AdjustChannel(a.G,gain,light)<<8|AdjustChannel(a.B,gain,light);
  }
  void AdjustColors(){
   var pane=new StackPanel{Width=280};var pop=PanelFor(pane,studioBody);
   pop.Placement=System.Windows.Controls.Primitives.PlacementMode.Relative;
   pop.HorizontalOffset=studioBody.ActualWidth-320;pop.VerticalOffset=20;
   Put(pane,Txt("Adjust colors",17,true));
   Space(Put(pane,Word(pic.Layer.name+"   ·   "+(selection.IsEmpty?"Entire layer":"Selection"),Muted)),4,10);
   if(live!=null&&!splitScene)SetSplit();
   var original=pic.Clone();var r=Region;
   var values=new int[4];bool accepted=false;
   Action preview=()=>{
    for(int y=r.Y;y<r.Y+r.Height;y++)for(int x=r.X;x<r.X+r.Width;x++){
     int i=y*pic.w+x;
     pic.Layer.px[i]=Adjust(original.Layer.px[i],values[0],values[1],values[2],values[3]);
    }
    Render();
   };
   if(!Flush())return;
   string[] names={"Hue","Saturation","Brightness","Contrast"};
   var reset=new List<Action>();
   for(int i=0;i<4;i++){
    int k=i,limit=k==0?180:100;
    var row=Put(pane,new DockPanel());var label=Put(row,Word("0",Muted),Dock.Right);Put(row,Txt(names[k],13));
    var track=Space(Put(pane,new Grid{Height=20,Background=Brushes.Transparent,Cursor=Cursors.Hand}),0,8);
    Put(track,new Border{Height=4,CornerRadius=new CornerRadius(2),Background=B(Active)});
    var dot=Dot(track,13);dot.Background=B(Accent);
    Action<double> set=x=>{values[k]=(int)Math.Round(limit*(2*x-1));label.Text=values[k].ToString();Place(track,dot,x,.5);};
    track.Loaded+=(s,e)=>set(.5);reset.Add(()=>set(.5));
    Drag(track,(x,y)=>{set(x);preview();});
   }
   var buttons=Put(pane,new DockPanel{LastChildFill=false});
   Put(buttons,ButtonFor("check","Apply",()=>{accepted=true;pop.IsOpen=false;Record(original);},90,33,Accent),Dock.Right);
   Put(buttons,ButtonFor("","Cancel",()=>pop.IsOpen=false,80,33,Raised),Dock.Right,8);
   Put(buttons,ButtonFor("restore","Reset",()=>{foreach(var f in reset)f();preview();},84,33));
   pop.Closed+=(s,e)=>{if(!accepted){pic=original;Render();}};
   pop.IsOpen=true;
  }
  class Sequence {
   public List<int> frames=new List<int>(),times=new List<int>();
   public Dictionary<string,object> metadata=new Dictionary<string,object>();
   public Dictionary<string,object> animation=new Dictionary<string,object>();
   public Sequence(Picture p){
    if(p.h%p.w!=0)throw new Exception("Use a square image or a vertical strip of square frames.");
    if(!string.IsNullOrEmpty(p.meta))metadata=Runner.Json().Deserialize<Dictionary<string,object>>(p.meta);
    if(metadata.ContainsKey("animation"))animation=(Dictionary<string,object>)metadata["animation"];
    foreach(string k in new[]{"width","height"})if(animation.ContainsKey(k)&&Convert.ToInt32(animation[k])!=p.w)throw new Exception("This timeline supports square frames only.");
    int time=animation.ContainsKey("frametime")?Convert.ToInt32(animation["frametime"]):1;
    if(animation.ContainsKey("frames"))foreach(object f in (System.Collections.IEnumerable)animation["frames"]){
     var entry=f as Dictionary<string,object>;
     frames.Add(Convert.ToInt32(entry==null?f:entry["index"]));times.Add(entry!=null&&entry.ContainsKey("time")?Convert.ToInt32(entry["time"]):time);
    }
    if(frames.Count==0)for(int i=0;i<p.h/p.w;i++){frames.Add(i);times.Add(time);}
    if(frames.Any(n=>n<0||n>=p.h/p.w)||times.Any(n=>n<1||n>1000000))throw new Exception("Invalid frame index or duration.");
   }
   public bool Fits(Picture p,int count){return (long)p.w*count<=4096&&(long)p.w*p.w*count<=1048576&&(long)p.w*p.w*count*p.layers.Count<=16777216;}
   public void Apply(Picture p){
    if(!Fits(p,frames.Count))throw new Exception("Frame sequence is too large.");
    int area=p.w*p.w;
    foreach(var layer in p.layers){
     var a=new int[frames.Count*area];
     for(int j=0;j<frames.Count;j++)if(frames[j]>=0)Array.Copy(layer.px,frames[j]*area,a,j*area,area);
     layer.px=a;
    }
    p.h=p.w*frames.Count;
    if(frames.Count==1)metadata.Remove("animation");
    else{
     animation["frametime"]=times[0];
     animation["frames"]=times.Select((v,i)=>new{index=i,time=v}).ToArray();
     metadata["animation"]=animation;
    }
    p.meta=metadata.Count==0?null:Runner.Json().Serialize(metadata);
   }
  }
  void Timeline(){
   Sequence seq;
   try{seq=new Sequence(pic);}catch(Exception e){host.NoticeDialog(e.Message,"Animation timeline");return;}
   if(live!=null&&!splitScene)SetSplit();
   var pane=new StackPanel{Width=408};var pop=PanelFor(pane,studioBody);
   var header=Put(pane,new DockPanel());var count=Put(header,Word("",Muted),Dock.Right);
   Put(header,Txt("Animation timeline",17,true));
   var preview=Space(Put(pane,new Grid{Background=Checks(),Width=160,Height=160}),10,10);
   RoundPicker(preview,7);
   var image=Put(preview,new Image());RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.NearestNeighbor);
   var strip=Row();var scroll=Put(pane,new ScrollViewer{Content=strip,Height=54,HorizontalScrollBarVisibility=ScrollBarVisibility.Hidden,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled});
   scroll.PreviewMouseWheel+=(s,e)=>{scroll.ScrollToHorizontalOffset(scroll.HorizontalOffset-e.Delta);e.Handled=true;};
   var line=Space(Put(pane,Row()),8,10);
   var player=new DispatcherTimer();int index=0;
   var atlas=Art(pic.w,pic.h,Composite(pic));var tiles=new List<Button>();
   Action display=()=>{
    count.Text=(index+1)+" / "+seq.frames.Count+"   ·   "+seq.times[index]+(seq.times[index]==1?" tick":" ticks");
    image.Source=((Image)tiles[index].Content).Source;
    for(int i=0;i<tiles.Count;i++)tiles[i].Background=B(i==index?Active:Clear);
    tiles[index].BringIntoView();player.Interval=TimeSpan.FromMilliseconds(50d*seq.times[index]);
   };
   Button play=null;
   Action stop=()=>{player.Stop();host.ChangeGlyph(play,"play",16,"Play animation");};
   Action rebuild=()=>{
    strip.Children.Clear();tiles.Clear();
    for(int i=0;i<seq.frames.Count;i++){
     int n=i,f=seq.frames[n];var b=Put(strip,ButtonFor("","",()=>{stop();index=n;display();},48,48),Dock.Left,3);
     var tile=new Image{Width=36,Height=36};
     if(f>=0)tile.Source=new CroppedBitmap(atlas,new Int32Rect(0,f*pic.w,pic.w,pic.w));
     RenderOptions.SetBitmapScalingMode(tile,BitmapScalingMode.NearestNeighbor);b.Content=tile;b.ToolTip="Frame "+(n+1);tiles.Add(b);
    }
    display();
   };
   play=Put(line,Tool("play","Play animation",()=>{if(player.IsEnabled)stop();else{player.Start();host.ChangeGlyph(play,"square",16,"Stop playback");}}),Dock.Left,10);
   player.Tick+=(s,e)=>{index=(index+1)%tiles.Count;display();};
   pop.Closed+=(s,e)=>player.Stop();
   Action<int> add=f=>{
    stop();if(!seq.Fits(pic,tiles.Count+1)){count.Text="Frame limit reached";return;}
    int t=seq.times[index];seq.frames.Insert(++index,f);seq.times.Insert(index,t);rebuild();
   };
   Put(line,Tool("plus","Add blank frame",()=>add(-1)));
   Put(line,Tool("copy","Duplicate frame",()=>add(seq.frames[index])));
   Put(line,Tool("trash-2","Remove frame",()=>{stop();if(tiles.Count<2)return;seq.times.RemoveAt(index);seq.frames.RemoveAt(index);index=Math.Min(index,seq.frames.Count-1);rebuild();}),Dock.Left,12);
   Action<int> move=step=>{
    stop();int n=index+step;if(n<0||n>=tiles.Count)return;
    foreach(var a in new[]{seq.frames,seq.times}){int tmp=a[n];a[n]=a[index];a[index]=tmp;}
    index=n;rebuild();
   };
   Put(line,Tool("left","Move frame left",()=>move(-1)));
   Put(line,Tool("chevron-right","Move frame right",()=>move(1)),Dock.Left,15);
   Put(line,Word("Duration",Muted),Dock.Left,5);
   Put(line,Tool("minus","One tick shorter",()=>{stop();seq.times[index]=Math.Max(1,seq.times[index]-1);display();}));
   Put(line,Tool("plus","One tick longer",()=>{stop();seq.times[index]=Math.Min(1000000,seq.times[index]+1);display();}));
   var bottom=Put(pane,new DockPanel());
   Put(bottom,ButtonFor("check","Apply",()=>{
    if(!seq.Fits(pic,seq.frames.Count)){count.Text="Sequence too large";return;}
    pop.IsOpen=false;selection=Int32Rect.Empty;zoom=panX=panY=0;
    Edit(()=>seq.Apply(pic));
   },92,34,Accent),Dock.Right);
   Put(bottom,ButtonFor("","Cancel",()=>pop.IsOpen=false,72,34),Dock.Right,6);
   Put(bottom,Word("Paint frames on the strip after Apply.",Muted,12));
   rebuild();pop.IsOpen=true;
  }
 }
}
