using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

partial class Slate {
 // Stops are anchored to the default layout. Both hard limits stay reachable,
 // including in narrow windows where there is room for just two positions.
 sealed class Stops {
  readonly List<double> sizes=new List<double>();
  public readonly double home,lower,upper;
  public Stops(double min,double normal,double max,double interval=36){
   max=Math.Max(min,max);lower=min;upper=max;home=Math.Max(min,Math.Min(max,normal));
   sizes.Add(home);
   for(double n=home-interval;n>min+interval*.35;n-=interval)sizes.Add(n);
   for(double n=home+interval;n<max-interval*.35;n+=interval)sizes.Add(n);
   sizes.Add(min);sizes.Add(max);
  }
  public double Pick(double raw,double held){
   double nearest=held;
   foreach(double n in sizes)if(Math.Abs(n-raw)<Math.Abs(nearest-raw))nearest=n;
   // Small reversals at a midpoint shouldn't flip back and forth.
   double margin=Math.Min(3,Math.Abs(nearest-held)*.15);
   return Math.Abs(raw-nearest)+2*margin<Math.Abs(raw-held)?nearest:held;
  }
 }
 Stops EditorStops(Dock edge){
  if(edge==Dock.Bottom)return new Stops(112,ClampSize(ActualHeight*.26,144,256),ActualHeight-292-Gap,32);
  if(edge==Dock.Left)return new Stops(182,216,PaneBudget()-Gap-(rightGrip.Visibility==Visibility.Visible?Gap+(sourceOpen?gitDock:right).Width:0));
  return new Stops(sourceOpen?310:282,sourceOpen?314:292,PaneBudget()-Gap-(side.Visibility==Visibility.Visible?Gap+side.Width:0));
 }

 // One active drag for the window. Input changes only the destination. The
 // rendering callback writes a single value per frame, independent of mouse Hz.
 sealed class SnapDrag {
  readonly Slate owner;
  readonly Action<double,bool> apply;
  readonly Action save;
  readonly Func<double> read;
  readonly Func<Stops> stops;
  readonly Stopwatch clock=new Stopwatch();
  Stops range;
  // The first peak is 100 ms after a snap. Each half-cycle dissipates
  // roughly 96% of the remaining travel, with extra damping on long throws.
  public const double frequency=Math.PI*10,duration=.265;
  public static double Damping(double travel){return Math.Max(31.5,10*Math.Log(travel/4));}
  double start,from,target,velocity,initialSpeed,decay;
  bool running,reset,dirty,held;
  TimeSpan lastFrame;
  public SnapDrag(Slate window,Func<double> get,Func<Stops> choices,Action<double,bool> set,Action commit){
   owner=window;read=get;stops=choices;apply=set;save=commit;
  }
  public void Begin(bool restore){
   if(owner.activeDrag==this&&running){
    range=stops();start=read();held=!restore;
    if(restore)Go(range.home,true);
    return;
   }
   owner.FinishResize();
   if(owner.pagePanels!=null)owner.pagePanels.StopMotion();
   if(owner.editorMenuPanels!=null)owner.editorMenuPanels.StopMotion();
   owner.activeDrag=this;
   range=stops();start=target=read();held=!restore;
   if(restore)Go(range.home,true);
  }
  public void Move(double offset){
   if(!held||(Math.Abs(offset)<2&&target==start))return;
   double next=range.Pick(start+offset,target);
   if(next!=target)Go(next,false);
  }
  void Go(double next,bool restore){
   dirty=true;reset=restore;target=next;from=read();
   double distance=target-from;
   if(!owner.Motion||Math.Abs(distance)<.5){Settle();return;}
   double travel=Math.Abs(distance);
   decay=Damping(travel);
   // Carry momentum into the next stop. Bound the carry on tiny corrections
   // so a fast sweep followed by a reversal stays under the pointer.
   double limit=Math.Min(1400,travel*18);
   initialSpeed=Math.Max(-limit,Math.Min(limit,velocity));
   clock.Restart();
   if(running)return;
   running=true;lastFrame=TimeSpan.MinValue;CompositionTarget.Rendering+=Advance;
  }
  void Advance(object sender,EventArgs e){
   var stamp=((RenderingEventArgs)e).RenderingTime;
   if(!running||stamp==lastFrame)return;
   lastFrame=stamp;
   Step(clock.Elapsed.TotalSeconds);
  }
  public void Step(double t){
   if(t>=duration||!owner.Motion){Settle();return;}
   // Closed-form damped spring, sampled by elapsed time even on a missed frame.
   double a=from-target,b=(initialSpeed+decay*a)/frequency;
   double c=Math.Cos(frequency*t),s=Math.Sin(frequency*t),envelope=Math.Exp(-decay*t);
   double error=envelope*(a*c+b*s);
   velocity=frequency*envelope*(b*c-a*s)-decay*error;
   double next=target+error;
   if(next<range.lower||next>range.upper){
    if((next<range.lower&&target==range.lower)||(next>range.upper&&target==range.upper)){Settle();return;}
    next=Math.Max(range.lower,Math.Min(range.upper,next));
    velocity=0;
   }
   // Match the window's pixel rounding. Fractional changes inside the same
   // screen pixel shouldn't force another editor layout.
   double scale=VisualTreeHelper.GetDpi(owner).DpiScaleX;
   double pixels=Math.Round(next*scale);
   if(pixels!=Math.Round(read()*scale))apply(pixels/scale,false);
  }
  void Settle(){
   if(running){CompositionTarget.Rendering-=Advance;running=false;}
   clock.Stop();velocity=0;
   apply(target,reset);
   if(!held)Commit();
  }
  public void Release(){held=false;if(!running)Commit();}
  public void Finish(){held=false;if(running)Settle();else Commit();}
  void Commit(){
   if(owner.activeDrag==this)owner.activeDrag=null;
   if(dirty){dirty=false;save();}
  }
 }
 SnapDrag activeDrag;
 void FinishResize(){if(activeDrag!=null)activeDrag.Finish();}
 void AttachSnap(Border grip,FrameworkElement parent,Dock edge,Func<double> read,Func<Stops> stops,Action<double,bool> apply,Action save){
  var drag=new SnapDrag(this,read,stops,apply,save);grip.Tag=drag;
  var line=(Border)grip.Child;var normal=line.Background;Point origin=new Point();
  grip.MouseLeftButtonDown+=(s,e)=>{
   e.Handled=true;origin=e.GetPosition(parent);
   bool reset=e.ClickCount==2;
   if(!reset&&!grip.CaptureMouse())return;
   if(!reset){line.Opacity=1;line.Background=B(Accent);}
   drag.Begin(reset);
  };
  grip.MouseMove+=(s,e)=>{
   if(!grip.IsMouseCaptured)return;
   Vector d=e.GetPosition(parent)-origin;
   drag.Move(edge==Dock.Top?d.Y:edge==Dock.Bottom?-d.Y:edge==Dock.Left?d.X:-d.X);
  };
  grip.MouseLeftButtonUp+=(s,e)=>{if(grip.IsMouseCaptured){grip.ReleaseMouseCapture();e.Handled=true;}};
  grip.LostMouseCapture+=(s,e)=>{line.Background=normal;line.Opacity=grip==seam||grip.IsMouseOver?1:0;drag.Release();};
  grip.IsVisibleChanged+=(s,e)=>{if(!grip.IsVisible&&activeDrag==drag)drag.Finish();};
 }

 // Use compositor transforms for navigation so text and pixel art never scale.
 static void Glide(Animatable item,DependencyProperty property,double start,double end,int delay,int length){
  item.BeginAnimation(property,Arrival(start,end,delay,length));
 }
 static DoubleAnimationUsingKeyFrames Arrival(double start,double end,int delay,int length){
  var a=new DoubleAnimationUsingKeyFrames{FillBehavior=FillBehavior.Stop};
  a.KeyFrames.Add(new DiscreteDoubleKeyFrame(start,KeyTime.FromTimeSpan(TimeSpan.Zero)));
  if(delay!=0)a.KeyFrames.Add(new DiscreteDoubleKeyFrame(start,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(delay))));
  a.KeyFrames.Add(new EasingDoubleKeyFrame(end,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(delay+length)),new CubicEase{EasingMode=EasingMode.EaseOut}));
  a.Freeze();return a;
 }
 void Arrive(FrameworkElement panel,int x,int y,int delay=0,int length=SlateTokens.Window,double alpha=.38){
  if(panel==null||panel.Visibility!=Visibility.Visible||!Motion||!IsLoaded)return;
  var movement=new TranslateTransform();panel.RenderTransform=movement;
  if(x!=0)Glide(movement,TranslateTransform.XProperty,x,0,delay,length);
  if(y!=0)Glide(movement,TranslateTransform.YProperty,y,0,delay,length);
  panel.Opacity=1;panel.BeginAnimation(OpacityProperty,Arrival(alpha,1,delay,length));
 }
 void EditorArrival(){
  Arrive(frame,0,-7);Arrive(railFrame,-8,0,12);Arrive(side,-12,0,20);
  Arrive(editor,0,10,12);Arrive(console,0,14,38);Arrive(sourceOpen?gitDock:right,12,0,25);
 }
}
