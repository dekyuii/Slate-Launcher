using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media.Animation;
partial class Slate {
 Button PanelsButton(DockPanel bar,Func<PanelMenu> find){
  Button b=null;
  b=Put(bar,Btn("panel-right","Panels",()=>find().Show(b,null),84,32,Clear,"Show, hide or detach panels",0,"ControlText"),Dock.Right,3);
  bar.SizeChanged+=(s,e)=>{
   bool compact=bar.ActualWidth<894;
   var row=(StackPanel)b.Content;
   row.Children[1].Visibility=compact?Visibility.Collapsed:Visibility.Visible;
   row.Children[0].SetValue(FrameworkElement.MarginProperty,new Thickness(0,0,compact?0:8,0));
   b.Width=compact?32:84;
  };
  return b;
 }
 sealed class PanelMenu {
  readonly Slate host;
  readonly Window owner;
  readonly Dictionary<string,Action> actions=new Dictionary<string,Action>();
  readonly Dictionary<string,FrameworkElement> panels=new Dictionary<string,FrameworkElement>();
  readonly Dictionary<string,Window> windows=new Dictionary<string,Window>();
  public Action Layout;
  public Action<string> BeforeFloat;
  public Action<string,bool> WindowChanged;
  public bool ToggleWindow(string name){
   Window w;if(!windows.TryGetValue(name,out w))return false;
   w.WindowState=w.WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;
   return true;
  }
  public PanelMenu(Slate app,FrameworkElement heading,Window parent=null){host=app;owner=parent??app;Bind(heading,null);}
  public bool Floating(string name){return windows.ContainsKey(name);}
  public void Add(string label,FrameworkElement panel,Action toggle){
   panels[label]=panel;actions[label]=toggle;Bind(panel,label);
  }
  public void Dock(string name){Window w;if(windows.TryGetValue(name,out w))w.Close();}
  // Capture the live panel edges before reparenting. Counteract the new layout
  // with transient insets so text and pixel art are laid out at their real size.
  sealed class SpringEase : IEasingFunction {
   readonly double decay;
   public SpringEase(double travel){decay=SnapDrag.Damping(travel);}
   public double Ease(double progress){
    if(progress>=1)return 1;
    double t=progress*SnapDrag.duration,w=SnapDrag.frequency;
    return 1-Math.Exp(-decay*t)*(Math.Cos(w*t)+decay*Math.Sin(w*t)/w);
   }
  }
  readonly List<Action> release=new List<Action>();
  bool batching;
  public void StopMotion(){
   foreach(var reset in release)reset();
   release.Clear();
  }
  Rect Bounds(FrameworkElement p){return new Rect(p.TranslatePoint(new Point(),owner),p.RenderSize);}
  bool InLayout(FrameworkElement p){return p.IsVisible&&Window.GetWindow(p)==owner&&p.ActualWidth>0&&p.ActualHeight>0;}
  Dictionary<FrameworkElement,Rect> Capture(){
   if(batching)return null;
   Dictionary<FrameworkElement,Rect> before=null;
   if(owner.IsLoaded&&owner.IsVisible&&host.Motion){
    owner.UpdateLayout();
    before=panels.Values.Where(InLayout).ToDictionary(p=>p,Bounds);
   }
   StopMotion();
   return before;
  }
  void Animate(FrameworkElement p,DependencyProperty property,AnimationTimeline animation){
   animation.FillBehavior=FillBehavior.Stop;
   p.BeginAnimation(property,animation);
   release.Add(()=>p.BeginAnimation(property,null));
  }
  void Reflow(Dictionary<FrameworkElement,Rect> before){
   if(before==null||!host.Motion||!owner.IsVisible)return;
   owner.UpdateLayout();
   var length=new Duration(TimeSpan.FromSeconds(SnapDrag.duration));
   var after=before.Keys.Where(InLayout).ToDictionary(p=>p,Bounds);
   foreach(var pair in after){
    var p=pair.Key;var a=before[p];var b=pair.Value;
    double dx=a.Left-b.Left,dy=a.Top-b.Top,dw=a.Width-b.Width,dh=a.Height-b.Height;
    double travel=Math.Max(Math.Max(Math.Abs(dx),Math.Abs(dy)),Math.Max(Math.Abs(dx+dw),Math.Abs(dy+dh)));
    if(travel<1)continue;
    var ease=new SpringEase(travel);
    // Fixed-size children get an equal and opposite margin change, keeping
    // their occupied slot constant so siblings never apply the motion twice.
    var m=p.Margin;
    var start=new Thickness(m.Left+dx,m.Top+dy,m.Right-dx-dw,m.Bottom-dy-dh);
    Animate(p,FrameworkElement.MarginProperty,new ThicknessAnimation(start,m,length){EasingFunction=ease});
    var parent=p.Parent as DockPanel;
    bool docked=parent!=null&&(!parent.LastChildFill||parent.Children.IndexOf(p)!=parent.Children.Count-1);
    var edge=DockPanel.GetDock(p);
    bool horizontal=edge==System.Windows.Controls.Dock.Left||edge==System.Windows.Controls.Dock.Right;
    if(Math.Abs(dw)>.5&&(!double.IsNaN(p.Width)||docked&&horizontal))
     Animate(p,FrameworkElement.WidthProperty,new DoubleAnimation(a.Width,b.Width,length){EasingFunction=ease});
    if(Math.Abs(dh)>.5&&(!double.IsNaN(p.Height)||docked&&!horizontal))
     Animate(p,FrameworkElement.HeightProperty,new DoubleAnimation(a.Height,b.Height,length){EasingFunction=ease});
   }
  }
  void Change(Action mutation,bool animate=true){
   var before=animate?Capture():null;
   if(!animate)StopMotion();
   batching=true;
   try{mutation();}finally{batching=false;}
   Reflow(before);
  }
  public void DockAll(bool animate=true){
   Change(()=>{foreach(var win in windows.Values.ToArray())win.Close();},animate);
  }
  public void Toggle(string key){
   Change(()=>{actions[key]();Refresh();});
  }
  public void Fit(){
   foreach(string key in windows.Keys){
    var p=panels[key];p.Visibility=Visibility.Visible;
    p.Width=p.Height=double.NaN;p.Margin=new Thickness(0);
   }
  }
  void Refresh(){if(Layout!=null)Layout();Fit();}
  public void Float(string name,bool drag=false){
   if(Floating(name)){windows[name].Activate();return;}
   host.FinishResize();
   var panel=panels[name];
   if(!panel.IsVisible)return;
   var parent=panel.Parent as Panel;
   if(parent==null)return;
   if(BeforeFloat!=null)BeforeFloat(name);
   int slot=parent.Children.IndexOf(panel);
   var gap=new Border{Visibility=Visibility.Collapsed};
   var before=Capture();
   var width=panel.Width;var height=panel.Height;var margin=panel.Margin;
   var pt=owner.PointFromScreen(panel.PointToScreen(drag?Mouse.GetPosition(panel):new Point(0,0)));
   var area=SystemParameters.WorkArea;
   var w=new Window{Owner=owner,Title=name+" — Slate",WindowStyle=WindowStyle.None,
    AllowsTransparency=true,Background=System.Windows.Media.Brushes.Transparent,UseLayoutRounding=true,FontFamily=Sans,ShowInTaskbar=true,ResizeMode=ResizeMode.CanResize,
    MinWidth=name=="Tools"||name=="Navigation"?142:name=="Status bar"?460:name=="Pack toolbar"?790:name=="Game"?500:name=="Mods"?548:name=="Modrinth"?355:name=="Source control"?334:name=="Project"?306:name=="Accounts"||name=="Settings"?680:name=="3D preview"?310:name=="Canvas"||name=="Editor"?376:242,
    MinHeight=name=="Status bar"?96:name=="Pack toolbar"?118:name=="Color"?298:name=="Game"?238:name=="Layers"?230:166,
    Width=Math.Min(area.Width,Math.Max(204,panel.ActualWidth+18)),Height=Math.Min(area.Height,Math.Max(148,panel.ActualHeight+56)),
    Left=owner.Left+pt.X-(drag?72:-14),Top=owner.Top+pt.Y-(drag?17:-14)};
   System.Windows.Shell.WindowChrome.SetWindowChrome(w,new System.Windows.Shell.WindowChrome{CaptionHeight=0,ResizeBorderThickness=new Thickness(6),CornerRadius=new CornerRadius(0),GlassFrameThickness=new Thickness(0),UseAeroCaptionButtons=false});
   w.SourceInitialized+=(s,e)=>{
    var h=new System.Windows.Interop.WindowInteropHelper(w).Handle;
    var screen=System.Windows.Forms.Screen.FromHandle(h).WorkingArea;
    var origin=System.Windows.PresentationSource.FromVisual(w).CompositionTarget.TransformFromDevice;
    var low=origin.Transform(new Point(screen.Left,screen.Top));
    var high=origin.Transform(new Point(screen.Right,screen.Bottom));
    w.Left=Math.Max(low.X,Math.Min(high.X-w.Width,w.Left));
    w.Top=Math.Max(low.Y,Math.Min(high.Y-w.Height,w.Top));
   };
   var root=new DockPanel{Margin=new Thickness(8,5,8,8),ClipToBounds=true};
   var bar=Put(root,new DockPanel{Height=36,Background=System.Windows.Media.Brushes.Transparent},System.Windows.Controls.Dock.Top);
   Action maximize=()=>w.WindowState=w.WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;
   Put(bar,host.Btn("panel-right","",w.Close,30,28,Clear,"Dock "+name),System.Windows.Controls.Dock.Right);
   var maxButton=Put(bar,host.Btn("square","",maximize,30,28,Clear,"Maximize or restore"),System.Windows.Controls.Dock.Right);
   Put(bar,host.Btn("minus","",()=>host.MinimizeFrame(w),30,28,Clear,"Minimize"),System.Windows.Controls.Dock.Right);
   Put(bar,Txt(name,13,true)).Margin=new Thickness(6,0,0,0);
   bar.MouseLeftButtonDown+=(s,e)=>{if(e.ClickCount==2)maximize();else w.DragMove();};
   bar.MouseRightButtonDown+=(s,e)=>{Show(bar,name);e.Handled=true;};
   var frame=new UI.SmoothBorder{Background=B("Canvas"),BorderBrush=B("PanelLine"),Child=root};
   Action updateFrame=()=>{
    bool full=w.WindowState==WindowState.Maximized;
    frame.CornerRadius=new CornerRadius(full?0:Palette.Size("WindowRadius"));
    frame.BorderThickness=new Thickness(full?0:Palette.Size("PanelWeight"));
    host.ChangeGlyph(maxButton,full?"restoreWindow":"square",14,full?"Restore window":"Maximize");
    if(WindowChanged!=null)WindowChanged(name,full);
   };
   w.Content=frame;host.WatchFrame(w);w.StateChanged+=(s,e)=>updateFrame();if(owner==host)w.PreviewKeyDown+=host.WorkspaceKey;
   parent.Children.RemoveAt(slot);parent.Children.Insert(slot,gap);
   windows.Add(name,w);root.Children.Add(panel);updateFrame();
   w.Closed+=(s,e)=>{
    var previous=Capture();
    windows.Remove(name);root.Children.Remove(panel);
    panel.Margin=margin;panel.Width=width;panel.Height=height;
    int i=parent.Children.IndexOf(gap);
    if(i>=0){parent.Children.RemoveAt(i);parent.Children.Insert(i,panel);}
    if(WindowChanged!=null)WindowChanged(name,false);
    Refresh();Reflow(previous);
   };
   try{Refresh();Reflow(before);w.Show();if(drag&&Mouse.LeftButton==MouseButtonState.Pressed)w.DragMove();}
   catch{w.Close();throw;}
  }
  public Dictionary<string,Rect> Positions(){
   return windows.ToDictionary(p=>p.Key,p=>p.Value.RestoreBounds);
  }
  public void Restore(Dictionary<string,Rect> positions){
   foreach(var pair in positions){
    if(!panels.ContainsKey(pair.Key)||!panels[pair.Key].IsVisible)continue;
    Float(pair.Key);Window w;
    if(windows.TryGetValue(pair.Key,out w)&&!pair.Value.IsEmpty){
     w.Width=pair.Value.Width;w.Height=pair.Value.Height;w.Left=pair.Value.Left;w.Top=pair.Value.Top;
    }
   }
  }
  public void Show(FrameworkElement anchor,string label){
   var items=new List<KeyValuePair<string,Action>>();
   Action<string,Action> add=(title,action)=>items.Add(new KeyValuePair<string,Action>(title,action));
   if(label!=null){
    string key=label;
    if(Floating(key))add("Dock "+key,()=>Dock(key));
    else add("Move to window",()=>Float(key));
    add("Remove panel",()=>Change(()=>{Dock(key);if(panels[key].IsVisible)actions[key]();Refresh();}));
   }
   if(windows.Count>0)add("Dock all panels",()=>DockAll());
   foreach(string name in panels.Keys.OrderBy(n=>Floating(n)?1:panels[n].IsVisible?2:0)){
    string key=name;if(key==label)continue;
    if(Floating(key))add("Dock "+key,()=>Dock(key));
    else {
     bool show=panels[key].IsVisible;
     add((show?"Hide ":"Show ")+key,()=>Toggle(key));
     
    }
   }
   if(label==null)foreach(string name in panels.Keys.Where(n=>!Floating(n)&&panels[n].IsVisible)){
    string key=name;add("Float "+key,()=>Float(key));
   }
   if(items.Count==0)return;
   var menu=host.MakeMenu(anchor,items);menu.MinWidth=198;
   menu.Placement=anchor is Button?System.Windows.Controls.Primitives.PlacementMode.Bottom:System.Windows.Controls.Primitives.PlacementMode.MousePoint;menu.IsOpen=true;
  }
  void Bind(FrameworkElement surface,string label){
   bool itemClaimed=false;
   surface.AddHandler(UIElement.MouseRightButtonDownEvent,new MouseButtonEventHandler((s,e)=>itemClaimed=e.Handled||Mouse.Captured!=null),true);
   surface.MouseRightButtonUp+=(s,e)=>{
    if(itemClaimed)return;
    if(e.Handled||Mouse.Captured!=null||surface.ContextMenu!=null||actions.Count==0)return;
    // Item handlers run first. Leave native context menus and controls alone.
    for(var node=e.OriginalSource as DependencyObject;node!=null&&node!=surface;){
     var element=node as FrameworkElement;
     if(element!=null&&(element.ContextMenu!=null||element is Button||element is TextBox||element is System.Windows.Controls.Primitives.TextBoxBase))return;
     node=node is System.Windows.Media.Visual?System.Windows.Media.VisualTreeHelper.GetParent(node):LogicalTreeHelper.GetParent(node);
    }
    e.Handled=true;Show(surface,label);
   };
   if(label==null)return;
   Point? start=null;
   surface.MouseLeftButtonDown+=(s,e)=>{
    var p=e.GetPosition(surface);
    if(!e.Handled&&p.Y<=36&&Mouse.Captured==null&&!Floating(label))start=p;
   };
   surface.PreviewMouseLeftButtonUp+=(s,e)=>start=null;
   surface.MouseMove+=(s,e)=>{
    if(!start.HasValue)return;
    if(e.LeftButton!=MouseButtonState.Pressed||Mouse.Captured!=null){start=null;return;}
    if((e.GetPosition(surface)-start.Value).Length<8)return;
    start=null;e.Handled=true;Float(label,true);
   };
  }
 }
}
