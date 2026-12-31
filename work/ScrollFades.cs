using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.Runtime.CompilerServices;
using ICSharpCode.AvalonEdit;
using System.Linq;
using System.Windows.Input;
using System.Diagnostics;
using System.Windows.Controls.Primitives;

// Mask only the viewport so headers and other controls stay crisp.
internal sealed class ScrollFades {
 static readonly ConditionalWeakTable<ScrollViewer,ScrollFades> attached=new ConditionalWeakTable<ScrollViewer,ScrollFades>();
 readonly ScrollViewer owner;
 readonly ScrollContentPresenter view;
 readonly TextEditor editor;
 readonly TextBox field;
 readonly RichTextBox console;
 bool pending,enabled;
 double lastWidth,lastHeight,lastInset;
 internal Thickness Edges;
 static Func<ModifierKeys> modifiers;
 internal static void Install(Func<bool> animate,Func<ModifierKeys> keys){
  modifiers=keys;
  motion=animate;
  EventManager.RegisterClassHandler(typeof(ScrollViewer),ScrollViewer.ScrollChangedEvent,new ScrollChangedEventHandler(Loaded),true);
 }
 internal static ScrollFades For(ScrollViewer viewer){
  ScrollFades f;return attached.TryGetValue(viewer,out f)?f:null;
 }
 static void Loaded(object sender,RoutedEventArgs e){
  var owner=(ScrollViewer)sender;if(e.OriginalSource!=owner)return;
  var old=For(owner);
  if(old!=null&&old.view.IsLoaded&&old.view.TemplatedParent==owner){old.Schedule();return;}
  if(owner.Template==null)return;
  var presenter=owner.Template.FindName("PART_ScrollContentPresenter",owner) as ScrollContentPresenter;
  if(presenter==null)presenter=First<ScrollContentPresenter>(owner);
  if(presenter==null)return;
  if(old!=null&&old.view==presenter){old.Schedule();return;}
  if(old!=null){old.Disconnect();attached.Remove(owner);}
  attached.Add(owner,new ScrollFades(owner,presenter));
 }
 internal static T First<T>(DependencyObject node) where T:DependencyObject {
  if(node is T)return (T)node;
  for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++){
   T match=First<T>(VisualTreeHelper.GetChild(node,i));if(match!=null)return match;
  }
  return null;
 }
 internal static T Parent<T>(DependencyObject obj) where T:DependencyObject {
  for(var node=obj;node!=null;node=VisualTreeHelper.GetParent(node))if(node is T)return (T)node;
  return null;
 }
 ScrollFades(ScrollViewer owner,ScrollContentPresenter view){
  this.owner=owner;this.view=view;owner.Resources[SystemColors.ControlBrushKey]=Brushes.Transparent;editor=Parent<TextEditor>(owner);field=Parent<TextBox>(owner);console=Parent<RichTextBox>(owner);
  owner.PreviewMouseWheel+=OnWheel;owner.PreviewMouseDown+=InputInterrupt;owner.PreviewKeyDown+=InputInterrupt;owner.Unloaded+=InputInterrupt;
  view.Loaded+=Ready;view.SizeChanged+=Resize;
  if(editor!=null){editor.TextArea.Caret.PositionChanged+=Input;editor.IsKeyboardFocusWithinChanged+=Focus;}
  if(field!=null){field.SelectionChanged+=Selection;field.IsKeyboardFocusWithinChanged+=Focus;}
  Schedule();
 }
 void Disconnect(){
  Stop();owner.PreviewMouseWheel-=OnWheel;owner.PreviewMouseDown-=InputInterrupt;owner.PreviewKeyDown-=InputInterrupt;owner.Unloaded-=InputInterrupt;
  view.Loaded-=Ready;view.SizeChanged-=Resize;
  if(editor!=null){editor.TextArea.Caret.PositionChanged-=Input;editor.IsKeyboardFocusWithinChanged-=Focus;}
  if(field!=null){field.SelectionChanged-=Selection;field.IsKeyboardFocusWithinChanged-=Focus;}
 }
 static Func<bool> motion;
 bool sideways,moving;
 double target,position,speed,rate,previous;
 long lastStep,lastInput;
 TimeSpan frameStamp;
 double Offset{get{
  // AvalonEdit can move one layout pass before ScrollViewer publishes its offset.
  if(editor!=null)return sideways?editor.TextArea.TextView.HorizontalOffset:editor.TextArea.TextView.VerticalOffset;
  return sideways?owner.HorizontalOffset:owner.VerticalOffset;
 }}
 double Limit{get{return sideways?owner.ScrollableWidth:owner.ScrollableHeight;}}
 void Stop(){
  if(!moving)return;
  CompositionTarget.Rendering-=Advance;
  moving=false;speed=0;
 }
 internal bool Moving{get{return moving;}}
 internal static void Cancel(ScrollViewer viewer){
  var f=viewer==null?null:For(viewer);if(f!=null)f.Stop();
 }
 void InputInterrupt(object sender,RoutedEventArgs e){Stop();}
 // Solve the damped motion in elapsed time. Multiple packets within a single
 // frame change the destination without losing velocity or forcing layout.
 void Step(long stamp){
  double dt=(stamp-lastStep)/(double)Stopwatch.Frequency;
  if(dt<=0)return;
  lastStep=stamp;
  double delta=position-target,k=speed+rate*delta;
  double decay=Math.Exp(-rate*dt);
  position=target+(delta+k*dt)*decay;
  speed=(speed-rate*k*dt)*decay;
 }
 void MoveTo(double value){
  // Set the real scroll provider directly during composition. The public
  // ScrollTo methods queue another layout pass for each pending command.
  IScrollInfo provider=editor!=null?(IScrollInfo)editor.TextArea.TextView:
   owner.CanContentScroll?view.Content as IScrollInfo:(IScrollInfo)view;
  if(provider!=null&&provider.ScrollOwner==owner){
   if(sideways)provider.SetHorizontalOffset(value);else provider.SetVerticalOffset(value);
   if(editor!=null)owner.InvalidateScrollInfo();
  }else if(sideways)owner.ScrollToHorizontalOffset(value);
  else owner.ScrollToVerticalOffset(value);
 }
 void OnWheel(object sender,MouseWheelEventArgs e){
  // Preserve trackpad deltas, zoom shortcuts and system wheel preferences.
  if(e.Handled||field!=null||e.Delta==0||
   (modifiers()&~ModifierKeys.Shift)!=0||SystemParameters.WheelScrollLines==0){
   Stop();return;
  }
  bool horizontal=owner.ScrollableWidth>0&&(owner.ScrollableHeight<=0||modifiers()==ModifierKeys.Shift);
  bool smooth=motion();
  if(!smooth&&!horizontal){Stop();return;}
  if(sideways!=horizontal){Stop();sideways=horizontal;}
  if(Limit<.5){Stop();return;}
  double here=Offset;
  long now=Stopwatch.GetTimestamp();
  bool continuing=moving&&Math.Abs(previous-here)<1.1&&(target-here)*e.Delta<0;
  double begin=continuing?target:here;
  double page=horizontal?owner.ViewportWidth:owner.ViewportHeight;
  double step=SystemParameters.WheelScrollLines<0?page:Math.Min(page,16.0*SystemParameters.WheelScrollLines);
  double goal=Math.Max(0,Math.Min(Limit,begin-(e.Delta/120.0)*step));
  if(goal==here){Stop();return;}
  // WPF routes wheel input vertically by default, even for a tabs-only strip.
  if(!smooth){Stop();owner.ScrollToHorizontalOffset(goal);e.Handled=true;return;}
  e.Handled=true;
  if(continuing)Step(now);
  else{position=previous=here;speed=0;lastStep=now;}
  target=goal;lastInput=now;
  rate=Math.Abs(e.Delta)<120?92:49;
  if(!moving){
   moving=true;
   frameStamp=TimeSpan.MinValue;
   CompositionTarget.Rendering+=Advance;
  }
 }
 void Advance(object sender,EventArgs e){
  if(!moving)return;
  var stamp=((RenderingEventArgs)e).RenderingTime;
  if(stamp==frameStamp)return;
  frameStamp=stamp;
  if(!owner.IsVisible||!motion()||Math.Abs(Offset-previous)>1.1){Stop();return;}
  long now=Stopwatch.GetTimestamp();target=Math.Min(Limit,target);Step(now);
  double age=(now-lastInput)/(double)Stopwatch.Frequency;
  bool finish=age*rate>=8||Math.Abs(target-position)<.16;
  double next=finish?target:Math.Max(0,Math.Min(Limit,position));
  if(finish||(target-previous)*(next-previous)>0){
   previous=next;MoveTo(next);
  }
  if(finish)Stop();
 }

 void Ready(object s,RoutedEventArgs e){Schedule();}
 void Input(object s,EventArgs e){Schedule();}
 void Selection(object s,RoutedEventArgs e){Schedule();}
 void Resize(object s,SizeChangedEventArgs e){Schedule();}
 void Focus(object s,DependencyPropertyChangedEventArgs e){Schedule();}
 void Schedule(){
  if(pending)return;
  pending=true;
  owner.Dispatcher.BeginInvoke(new Action(()=>{pending=false;if(view.IsLoaded)Update();}),DispatcherPriority.Loaded);
 }
 // A short smoothstep ramp has no visible join to the fully opaque text.
 internal static LinearGradientBrush Ramp(bool y,double start,double end,double lead,double tail){
  var grad=new LinearGradientBrush{MappingMode=BrushMappingMode.Absolute,StartPoint=y?new Point(0,start):new Point(start,0),EndPoint=y?new Point(0,end):new Point(end,0)};
  double span=end-start;
  for(int i=0;i<=8;i++){
   double p=i/8.0;
   byte alpha=(byte)Math.Round(255*p*p*(3-2*p));
   var color=Color.FromArgb(alpha,255,255,255);
   if(lead>0)grad.GradientStops.Add(new GradientStop(color,lead*p/span));
   if(tail>0)grad.GradientStops.Add(new GradientStop(color,1-tail*p/span));
  }
  grad.Freeze();return grad;
 }
 static double Length(double room,double size){
  return room<=.45?0:Math.Min(size,Math.Max(3,room*2));
 }
 void Update(){
  double w=view.ActualWidth,h=view.ActualHeight;
  if(w<1||h<1)return;
  double x=owner.HorizontalOffset,y=owner.VerticalOffset;
  double xr=owner.ScrollableWidth-x,yr=owner.ScrollableHeight-y;
  double v=Math.Min(h*.24,editor!=null?29:console!=null?25:22);
  double inset=0;
  if(editor!=null){
   var tv=editor.TextArea.TextView;
   if(tv.IsLoaded&&tv.IsDescendantOf(view))inset=Math.Max(0,tv.TranslatePoint(new Point(),view).X);
  }
  double u=Math.Min(Math.Max(0,w-inset)*.24,field!=null?13:editor!=null?32:26);
  double left=Length(x,u),right=Length(xr,u),top=Length(y,v),bottom=Length(yr,v);
  // Leave the cursor and the line being edited legible when typing at an edge.
  if(editor!=null&&editor.IsKeyboardFocusWithin&&editor.TextArea.TextView.VisualLinesValid&&(left+right+top+bottom)>0){
   var tv=editor.TextArea.TextView;
   int line=editor.TextArea.Caret.Line;
   if(tv.VisualLines.Any(l=>l.FirstDocumentLine.LineNumber<=line&&l.LastDocumentLine.LineNumber>=line)){
    Rect c=editor.TextArea.Caret.CalculateCaretRectangle();
    double cy=c.Y-tv.VerticalOffset,cx=c.X-tv.HorizontalOffset;
    if(cy>=-1&&cy+c.Height<=h+1&&cx>=0&&cx<=w-inset){
     top=Math.Min(top,Math.Max(0,cy));bottom=Math.Min(bottom,Math.Max(0,h-cy-c.Height));
     if(cx>=0&&cx<=w-inset){
      left=Math.Min(left,Math.Max(0,cx-5));right=Math.Min(right,Math.Max(0,w-inset-cx-5));
     }
    }
   }
  }
  if(field!=null&&field.IsKeyboardFocusWithin&&(left>0||right>0)){
   Rect c=field.GetRectFromCharacterIndex(field.CaretIndex);
   if(!c.IsEmpty){left=Math.Min(left,Math.Max(0,c.X-3));right=Math.Min(right,Math.Max(0,w-c.Right-3));}
  }
  var next=new Thickness(left,top,right,bottom);
  if(next==Edges&&lastWidth==w&&lastHeight==h&&lastInset==inset)return;
  Edges=next;lastWidth=w;lastHeight=h;lastInset=inset;
  if(left+right+top+bottom<=0){if(enabled)view.OpacityMask=null;enabled=false;return;}
  enabled=true;
  Brush vertical=(top>0||bottom>0)?Ramp(true,0,h,top,bottom):null;
  if(left+right==0){view.OpacityMask=vertical;return;}
  Brush horizontal=Ramp(false,inset,w,left,right);
  if(vertical==null&&inset==0){view.OpacityMask=horizontal;return;}
  var rect=new Rect(0,0,w,h);
  var group=new DrawingGroup{OpacityMask=vertical};
  using(var dc=group.Open()){
   if(inset>0)dc.DrawRectangle(Brushes.White,null,new Rect(0,0,inset,h));
   dc.DrawRectangle(horizontal,null,new Rect(inset,0,w-inset,h));
  }
  var combined=new DrawingBrush(group){ViewboxUnits=BrushMappingMode.Absolute,Viewbox=rect,ViewportUnits=BrushMappingMode.Absolute,Viewport=rect,Stretch=Stretch.None};
  combined.Freeze();view.OpacityMask=combined;
 }
}


internal sealed class FadeClip:Decorator {
 readonly string full;
 double lastWidth=-1,lastContent=-1;
 public FadeClip(UIElement child,string text){
  full=text;ClipToBounds=true;Child=child;VerticalAlignment=VerticalAlignment.Center;
 }
 protected override Size MeasureOverride(Size limit){
  Child.Measure(new Size(double.PositiveInfinity,limit.Height));
  return new Size(Math.Min(limit.Width,Child.DesiredSize.Width),Child.DesiredSize.Height);
 }
 protected override Size ArrangeOverride(Size size){
  double width=Child.DesiredSize.Width;
  Child.Arrange(new Rect(0,0,Math.Max(size.Width,width),size.Height));
  if(lastWidth==size.Width&&lastContent==width)return size;
  lastWidth=size.Width;lastContent=width;
  bool clipped=width>size.Width+.5&&size.Width>0;
  OpacityMask=clipped?ScrollFades.Ramp(false,0,size.Width,0,Math.Min(20,size.Width*.4)):null;
  ToolTip=clipped?full:null;
  return size;
 }
 internal static void Wrap(Button button,string full){
  var row=(StackPanel)button.Content;button.Content=null;
  button.Content=new FadeClip(row,full);
  button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
 }
}



