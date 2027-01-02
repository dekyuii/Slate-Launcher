using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using System.Threading.Tasks;

partial class Slate {
 enum NoticeState { Info, Working, Success, Error }
 readonly StackPanel noticeList=new StackPanel();
 ScrollViewer noticeHost;
 Bulletin operationNotice,studioHint,editorUndo;
 void AttachNotices(){
  if(noticeHost!=null)return;
  var root=mainViews??surface;
  if(root==null)return;
  // Leave paint space inside the scroll clip for the card shadows.
  noticeList.Margin=new Thickness(12,8,12,4);
  noticeHost=Put(root,new ScrollViewer{
   Content=noticeList,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,
   Margin=new Thickness(0,64,4,12),VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
   HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Focusable=false,
   Background=null,BorderThickness=new Thickness(0),Visibility=Visibility.Collapsed
  });
  Panel.SetZIndex(noticeHost,10000);
  Action fit=()=>noticeList.Width=Math.Max(140,Math.Min(344,root.ActualWidth-52));
  root.SizeChanged+=(s,e)=>fit();fit();
 }
 sealed class Bulletin {
  readonly Slate host;
  readonly Border tile,mark,track;
  readonly TextBlock heading,body;
  readonly Button action,close;
  readonly ScaleTransform bar=new ScaleTransform(0,1);
  readonly RotateTransform spin=new RotateTransform();
  readonly DispatcherTimer expiry=new DispatcherTimer();
  readonly FrameworkElement loader;
  Action invoke;
  bool gone;
  public NoticeState state;
  public Bulletin(Slate app,string title){
   host=app;app.AttachNotices();
   var layers=new Grid();
   tile=new Border{Child=layers,Margin=new Thickness(0,0,0,8)};
   // Only the empty plate gets an effect. Text and input stay in the sharp foreground.
   Put(layers,new UI.SmoothBorder{
    CornerRadius=new CornerRadius(11),BorderThickness=new Thickness(1),
    Background=PromptTint("Notice",.84),BorderBrush=PromptTint("NoticeLine",.48),
    IsHitTestVisible=false,Effect=new System.Windows.Media.Effects.DropShadowEffect{
     Color=Colors.Black,BlurRadius=10,ShadowDepth=3,Direction=270,Opacity=.32
    }
   });
   var grid=Put(layers,new Grid{Margin=new Thickness(1),Background=Brushes.Transparent});
   var row=Put(grid,new DockPanel{Margin=new Thickness(12,10,8,11)});
   var badge=Put(row,Box(new Image{Source=Brand.Mark(),Width=20,Height=20},7,Paper,8),Dock.Left,10);
   badge.VerticalAlignment=VerticalAlignment.Center;badge.BorderThickness=new Thickness(0);
   var right=Put(row,Row(),Dock.Right);
   right.VerticalAlignment=VerticalAlignment.Center;
   action=Put(right,app.Btn("","",()=>{var run=invoke;if(run!=null)run();},28,28,Clear));
   action.Padding=new Thickness(0);
   close=Put(right,app.Btn("x","",Dismiss,26,28,Clear,"Dismiss notification"));
   var text=Put(row,new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,6,0)});
   var line=Put(text,new DockPanel());
   mark=Put(line,new Border{VerticalAlignment=VerticalAlignment.Center},Dock.Left,6);
   loader=app.Icon("loader-circle",14,Accent);loader.RenderTransformOrigin=new Point(.5,.5);loader.RenderTransform=spin;
   heading=Put(line,Txt(title,14,true));heading.ToolTipOpening+=(s,e)=>e.Handled=heading.ActualWidth>=new FormattedText(title,System.Globalization.CultureInfo.CurrentCulture,FlowDirection.LeftToRight,new Typeface(heading.FontFamily,heading.FontStyle,heading.FontWeight,heading.FontStretch),14,heading.Foreground,VisualTreeHelper.GetDpi(heading).PixelsPerDip).Width;
   heading.ToolTip=title;
   body=Put(text,Word("","DetailText",13));body.Margin=new Thickness(0,2,0,0);
   body.TextWrapping=TextWrapping.Wrap;body.TextTrimming=TextTrimming.None;body.LineHeight=18;
   track=Put(grid,new Border{Height=3,Margin=new Thickness(8,0,8,0),VerticalAlignment=VerticalAlignment.Bottom,Background=B(Accent),CornerRadius=new CornerRadius(2),RenderTransform=bar});
   expiry.Tick+=(s,e)=>Dismiss();
   tile.MouseEnter+=(s,e)=>expiry.Stop();tile.MouseLeave+=(s,e)=>Schedule();
   app.noticeList.Children.Insert(0,tile);
   if(app.noticeHost!=null){app.noticeHost.Visibility=Visibility.Visible;app.noticeHost.ScrollToTop();}
   if(app.Motion){tile.Opacity=0;app.Glide(tile,OpacityProperty,1,SlateTokens.Dropdown);}
  }
  void Schedule(){
   if(gone||tile.IsMouseOver||state==NoticeState.Working||state==NoticeState.Error)return;
   expiry.Interval=TimeSpan.FromSeconds(invoke==null?5:9);expiry.Start();
  }
  public void Set(string message,NoticeState kind,string label=null,Action run=null){
   if(gone)return;
   expiry.Stop();state=kind;body.Text=message;invoke=run;
   action.Visibility=run==null?Visibility.Collapsed:Visibility.Visible;
   string glyph=label=="Retry"?"refresh-cw":label=="Undo"?"undo":label=="Cancel"?"circle-x":"chevron-right";
   action.Content=run==null?null:host.Icon(glyph,16,Ink);
   action.ToolTip=label;
   System.Windows.Automation.AutomationProperties.SetName(action,label??"");
   close.Visibility=kind==NoticeState.Working?Visibility.Collapsed:Visibility.Visible;
   spin.BeginAnimation(RotateTransform.AngleProperty,null);
   track.Visibility=Visibility.Collapsed;
   mark.Visibility=kind==NoticeState.Info?Visibility.Collapsed:Visibility.Visible;
   mark.Child=kind==NoticeState.Working?loader:kind==NoticeState.Error?host.Icon("circle-x",14,Red):host.Icon("circle-check",14,Green);
   if(kind==NoticeState.Working&&host.Motion)
    spin.BeginAnimation(RotateTransform.AngleProperty,new DoubleAnimation(0,360,TimeSpan.FromMilliseconds(950)){RepeatBehavior=RepeatBehavior.Forever});
   Schedule();
  }
  public void Progress(string message,long done=0,long total=0){
   if(gone||state!=NoticeState.Working)return;
   body.Text=message;
   if(total<=0||done<0||done>total)return;
   spin.BeginAnimation(RotateTransform.AngleProperty,null);mark.Visibility=Visibility.Collapsed;
   track.Visibility=Visibility.Visible;host.Glide(bar,ScaleTransform.ScaleXProperty,(double)done/total,100);
  }
  public async void Dismiss(){
   if(gone)return;
   gone=true;expiry.Stop();invoke=null;
   if(host.editorUndo==this)host.editorUndo=null;
   if(host.studioHint==this)host.studioHint=null;
   spin.BeginAnimation(RotateTransform.AngleProperty,null);
   tile.IsHitTestVisible=false;
   if(host.Motion){host.Glide(tile,OpacityProperty,0,SlateTokens.Tooltip);await Task.Delay(SlateTokens.Tooltip);}
   host.noticeList.Children.Remove(tile);
   if(host.noticeList.Children.Count==0&&host.noticeHost!=null)host.noticeHost.Visibility=Visibility.Collapsed;
  }
 }
 Bulletin Announce(string title,string message,NoticeState kind=NoticeState.Info){
  var item=new Bulletin(this,title);item.Set(message,kind);return item;
 }
 void Notify(string message,Action undo=null){
  var n=new Bulletin(this,"Editor");
  if(undo==null)n.Set(message,NoticeState.Info);
  else {if(editorUndo!=null)editorUndo.Dismiss();editorUndo=n;n.Set(message,NoticeState.Info,"Undo",()=>{n.Dismiss();undo();});}
 }
 void StatusNote(string text,bool error=false){
  feedback=text;
  if(string.IsNullOrWhiteSpace(text)||text.StartsWith("Paint with left click"))return;
  Announce("Slate",text,error?NoticeState.Error:NoticeState.Info);
 }
 void StudioMessage(string text,bool error){
  if(text.StartsWith("Paint with left click"))return;
  feedback=text;
  if(error){Announce("Pack Studio",text,NoticeState.Error);return;}
  if(studioHint!=null)studioHint.Dismiss();
  studioHint=Announce("Pack Studio",text);
 }
}
