using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Input;
using System.Windows.Markup;
using System.Linq;
partial class Slate {
 static Brush Surface(string color){return B(color);}
 static Ellipse Circle(Canvas c,double x,double y,double r,string fill,string stroke=null){
 var dot=Put(c,new Ellipse{Width=2*r,Height=2*r,Fill=fill==null?null:B(fill),Stroke=stroke==null?null:B(stroke),StrokeThickness=1});
 Canvas.SetLeft(dot,x-r);Canvas.SetTop(dot,y-r);return dot;
 }
 void OrbitLines(Grid panel){
 var art=Put(panel,new Canvas{Width=258,Height=80,IsHitTestVisible=false});
 double x=209,y=44;
 Circle(art,x,y,7,"Planet");
 int[] radii={19,33,47,61,75};
 string[] strokes={"Ring1","Ring2","Ring3","Ring4","Ring5"};
 for(int i=0;i<radii.Length;i++){
 double r=radii[i];Circle(art,x,y,r,null,strokes[i]);
 if(i==0||i==2||i==3){
 var group=Put(art,new Canvas());
 Circle(group,x+r,y,i==2?4:3,i==0?"Moon1":i==2?"Moon2":"Moon3");
 var rt=new RotateTransform(i==0?-42:i==2?157:212,x,y);
 group.RenderTransform=rt;
 if(Motion){var movement=new DoubleAnimation(rt.Angle,rt.Angle+360,TimeSpan.FromSeconds(27+12*i)){RepeatBehavior=RepeatBehavior.Forever};Timeline.SetDesiredFrameRate(movement,60);rt.BeginAnimation(RotateTransform.AngleProperty,movement);}
 }}
 }
 ControlTemplate template=(ControlTemplate)XamlReader.Parse(@"<ControlTemplate xmlns:ui='clr-namespace:UI;assembly=Slate' xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'>
 <Grid Background='Transparent'>
 <ui:SmoothBorder Background='{Binding Face,RelativeSource={RelativeSource TemplatedParent}}' BorderThickness='{TemplateBinding BorderThickness}' BorderBrush='{TemplateBinding BorderBrush}' CornerRadius='7'/>
 <Border Name='face' Padding='{TemplateBinding Padding}'><ContentPresenter VerticalAlignment='Center' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}'/></Border>
 <ui:Feedback/>
 </Grid>
 <ControlTemplate.Triggers>

 <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='.5'/></Trigger>
 </ControlTemplate.Triggers></ControlTemplate>");
 void Glide(DependencyObject o,DependencyProperty prop,double to,int duration){
 if((double)((IAnimatable)o).GetAnimationBaseValue(prop)==to)return;
 double from=(double)o.GetValue(prop);
 o.SetValue(prop,to);
 IAnimatable animated=(IAnimatable)o;
 if(!Motion||Math.Abs(from-to)<.00001){animated.BeginAnimation(prop,null);return;}
 animated.BeginAnimation(prop,new DoubleAnimation(from,to,TimeSpan.FromMilliseconds(duration)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
 }
 Button bin;TextBlock binCount;
 void TrashDock(DockPanel explorer){
 var foot=Put(explorer,new StackPanel(),Dock.Bottom);
 Put(foot,Rule()).Margin=new Thickness(0,10,0,8);
 bin=Put(foot,Btn("","",TrashView,double.NaN,36,Clear,"Open Trash"));
 bin.HorizontalContentAlignment=HorizontalAlignment.Stretch;bin.Padding=new Thickness(9,0,9,0);
 var row=new DockPanel();Put(row,Icon("trash-2",16,Muted),Dock.Left,10);binCount=Put(row,Word("",Muted,12),Dock.Right);
 Put(row,Word("Trash","TrashText",14));bin.Content=row;Bind(bin,()=>TrashActions());
 CountTrash();
 }
 void CountTrash(){
 int n=state.Bin.Count;binCount.Text=n==0?"Empty":n==1?"1 item":n+" items";
 binCount.Foreground=B(n==0?Muted:Sun);
 }
}


// Visual state is owned by the element. Never animate a shared palette brush.
namespace UI {
 public sealed class MotionButton:Button {
  public static readonly DependencyProperty FaceProperty=DependencyProperty.Register("Face",typeof(Brush),typeof(MotionButton));
  public Brush Face {get{return (Brush)GetValue(FaceProperty);}set{SetValue(FaceProperty,value);}}
  // Hit areas over artwork and bespoke controls already have their own visual state.
  public bool Quiet {get;set;}
  public bool VectorCorners {get;set;}
  protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e){
   base.OnPropertyChanged(e);
   if(e.Property!=BackgroundProperty||e.OldValue==e.NewValue)return;
   var before=Face as SolidColorBrush;var after=Background as SolidColorBrush;
   if(!IsLoaded||!Feedback.Enabled()||before==null||after==null||before.Color==after.Color){Face=Background;return;}
   ChangeFace(before,after);
  }
  void ChangeFace(SolidColorBrush before,SolidColorBrush after){
   if(after==null)return;
   var paint=new SolidColorBrush(after.Color);
   var transition=Feedback.Tint(before.Color,after.Color,SlateTokens.Selection);
   transition.Completed+=(s,a)=>{if(Face==paint)Face=Background;};
   Face=paint;paint.BeginAnimation(SolidColorBrush.ColorProperty,transition);
  }
 }
 public sealed class Feedback:Border {
  public static Func<bool> Enabled=()=>false;
  public static ColorAnimation Tint(Color from,Color to,int ms){
   // Transparent white must not flash through a dark surface.
   if(from.A==0)from=Color.FromArgb(0,to.R,to.G,to.B);
   if(to.A==0)to=Color.FromArgb(0,from.R,from.G,from.B);
   return new ColorAnimation(from,to,TimeSpan.FromMilliseconds(ms)){
    EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop};
  }
  FrameworkElement owner;
  bool hover,pressed,focus;
  public static readonly DependencyProperty HighlightProperty=DependencyProperty.Register("Highlight",typeof(bool),typeof(Feedback),
   new PropertyMetadata(false,(d,e)=>((Feedback)d).Update(SlateTokens.Selection)));
  public bool Highlight{get{return (bool)GetValue(HighlightProperty);}set{SetValue(HighlightProperty,value);}}
  readonly SolidColorBrush paint=new SolidColorBrush(Colors.Transparent);
  public Feedback(){
   IsHitTestVisible=false;Background=paint;CornerRadius=new CornerRadius(SlateTokens.ControlRadius);
   Loaded+=(s,e)=>Connect(TemplatedParent as FrameworkElement);
   Unloaded+=(s,e)=>Disconnect();
  }
  internal void Connect(FrameworkElement item){
   if(item==null||owner!=null||(item is MotionButton&&((MotionButton)item).Quiet))return;
   owner=item;hover=item.IsMouseOver;focus=item.IsKeyboardFocusWithin;
   item.MouseEnter+=Enter;item.MouseLeave+=Leave;
   item.AddHandler(Mouse.PreviewMouseDownEvent,new MouseButtonEventHandler(Down),true);
   item.AddHandler(Mouse.PreviewMouseUpEvent,new MouseButtonEventHandler(Up),true);
   item.LostMouseCapture+=Release;item.IsKeyboardFocusWithinChanged+=FocusChanged;
   item.IsEnabledChanged+=Refresh;item.PreviewKeyDown+=KeyDownState;item.PreviewKeyUp+=KeyUpState;
   Update(SlateTokens.Hover);
  }
  void Disconnect(){
   if(owner==null)return;
   owner.MouseEnter-=Enter;owner.MouseLeave-=Leave;
   owner.RemoveHandler(Mouse.PreviewMouseDownEvent,new MouseButtonEventHandler(Down));
   owner.RemoveHandler(Mouse.PreviewMouseUpEvent,new MouseButtonEventHandler(Up));
   owner.LostMouseCapture-=Release;owner.IsKeyboardFocusWithinChanged-=FocusChanged;
   owner.IsEnabledChanged-=Refresh;owner.PreviewKeyDown-=KeyDownState;owner.PreviewKeyUp-=KeyUpState;
   owner=null;pressed=hover=focus=false;paint.BeginAnimation(SolidColorBrush.ColorProperty,null);paint.Color=Colors.Transparent;
  }
  void Enter(object s,MouseEventArgs e){hover=true;Update(SlateTokens.Hover);}
  void Leave(object s,MouseEventArgs e){hover=pressed=false;Update(SlateTokens.Hover);}
  void Down(object s,MouseButtonEventArgs e){if(e.ChangedButton==MouseButton.Left)Press(true);}
  void Up(object s,MouseButtonEventArgs e){Press(false);}
  void Release(object s,MouseEventArgs e){Press(false);}
  void Refresh(object s,DependencyPropertyChangedEventArgs e){pressed=false;Update(SlateTokens.Hover);}
  void KeyDownState(object s,KeyEventArgs e){if(owner is Button&&(e.Key==Key.Space||e.Key==Key.Enter))Press(true);}
  void KeyUpState(object s,KeyEventArgs e){if(e.Key==Key.Space||e.Key==Key.Enter)Press(false);}
  void Press(bool value){if(pressed!=value){pressed=value;Update(SlateTokens.Press);}}
  void FocusChanged(object s,DependencyPropertyChangedEventArgs e){focus=(bool)e.NewValue;if(!focus)pressed=false;Update(SlateTokens.Selection);}
  void Update(int ms){
   if(owner==null)return;
   var menu=owner as MenuItem;
   var color=Slate.B("Accent") as SolidColorBrush;
   bool focused=focus&&(!(owner is Button)||InputManager.Current.MostRecentInputDevice is KeyboardDevice);
   Color next=focused||pressed||Highlight?color.Color:Colors.White;
   next.A=(byte)(!owner.IsEnabled?0:pressed?30:focused||Highlight?19:hover?(menu!=null?16:10):0);
   var old=paint.Color;
   if((Color)paint.GetAnimationBaseValue(SolidColorBrush.ColorProperty)==next)return;
   paint.Color=next;
   paint.BeginAnimation(SolidColorBrush.ColorProperty,Enabled()&&old!=next?Tint(old,next,ms):null);
  }
 }
}

partial class Slate {
 // Non-templated surfaces only allocate feedback when first interacted with.
 sealed class FieldFeedback:System.Windows.Documents.Adorner {
  readonly UI.Feedback layer=new UI.Feedback();
  readonly System.Windows.Documents.AdornerLayer parentLayer;
  public FieldFeedback(FrameworkElement target,System.Windows.Documents.AdornerLayer parent):base(target){
   parentLayer=parent;IsHitTestVisible=false;IsClipEnabled=true;
   // Keep colour ramps unobscured even while dragging a thumb.
   if(target is Grid&&(target.Cursor==Cursors.Cross||target.ActualHeight<=20)){
    layer.BorderBrush=layer.Background;layer.Background=null;layer.BorderThickness=new Thickness(1);
   }
   AddVisualChild(layer);layer.Connect(target);
   target.Unloaded+=Detach;
  }
  void Detach(object sender,RoutedEventArgs args){
   var target=(FrameworkElement)sender;
   target.Unloaded-=Detach;target.ClearValue(FeedbackProperty);parentLayer.Remove(this);
  }
  protected override int VisualChildrenCount{get{return 1;}}
  protected override Visual GetVisualChild(int i){return layer;}
  protected override Size ArrangeOverride(Size final){layer.Arrange(new Rect(final));return final;}
 }
 static readonly DependencyProperty TrackProperty=DependencyProperty.RegisterAttached("MotionTrack",typeof(bool),typeof(Slate),new PropertyMetadata(false));
 static readonly DependencyProperty FeedbackProperty=DependencyProperty.RegisterAttached("FieldMotion",typeof(FieldFeedback),typeof(Slate));
 static void EnsureFeedback(object sender,RoutedEventArgs e){
  var target=(FrameworkElement)sender;
  if(!target.IsLoaded||target is Button||target is MenuItem)return;
  bool field=target is TextBox||target is Slider||target is System.Windows.Controls.Primitives.ToggleButton;
  if(!field&&!(bool)target.GetValue(TrackProperty))return;
  if(target.GetValue(FeedbackProperty)!=null)return;
  var parent=System.Windows.Documents.AdornerLayer.GetAdornerLayer(target);
  if(parent==null)return;
  var feedback=new FieldFeedback(target,parent);
  target.SetValue(FeedbackProperty,feedback);parent.Add(feedback);
 }
 void DismissLayer(Border tile){
  if(!Motion||!tile.IsLoaded){surface.Children.Remove(tile);return;}
  tile.IsHitTestVisible=false;KeyboardNavigation.SetTabNavigation(tile,KeyboardNavigationMode.None);
  var fade=new DoubleAnimation(tile.Opacity,0,TimeSpan.FromMilliseconds(SlateTokens.Hover)){
   EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop};
  fade.Completed+=(s,e)=>surface.Children.Remove(tile);
  tile.BeginAnimation(OpacityProperty,fade);
 }
 // Evaluate at opening time so dynamic labels and ellipsised names stay accurate.
 static bool RepeatsLabel(DependencyObject element,string hint){
  var label=element as TextBlock;
  if(label!=null){
   if(!string.Equals(label.Text.Trim(),hint,StringComparison.OrdinalIgnoreCase))return false;
   if(label.TextTrimming==TextTrimming.None&&label.TextWrapping==TextWrapping.NoWrap&&label.ActualWidth<=0)return false;
   var text=new FormattedText(label.Text,System.Globalization.CultureInfo.CurrentUICulture,label.FlowDirection,
    new Typeface(label.FontFamily,label.FontStyle,label.FontWeight,label.FontStretch),label.FontSize,Brushes.White,VisualTreeHelper.GetDpi(label).PixelsPerDip);
   if(label.TextWrapping!=TextWrapping.NoWrap)text.MaxTextWidth=Math.Max(1,label.ActualWidth);
   return text.Width<=label.ActualWidth+1&&text.Height<=label.ActualHeight+2;
  }
  for(int i=0;i<VisualTreeHelper.GetChildrenCount(element);i++){
   var child=VisualTreeHelper.GetChild(element,i) as UIElement;
   if(child!=null&&child.IsVisible&&RepeatsLabel(child,hint))return true;
  }
  return false;
 }
 static void FilterHint(object sender,ToolTipEventArgs e){
  var item=(FrameworkElement)sender;
  var hint=item.ToolTip as string;
  if(hint!=null&&(string.IsNullOrWhiteSpace(hint)||RepeatsLabel(item,hint.Trim())))e.Handled=true;
 }
 static void InstallHintPolicy(){
  ToolTipService.InitialShowDelayProperty.OverrideMetadata(typeof(FrameworkElement),new FrameworkPropertyMetadata(SlateTokens.HintDelay));
  ToolTipService.BetweenShowDelayProperty.OverrideMetadata(typeof(FrameworkElement),new FrameworkPropertyMetadata(0));
  EventManager.RegisterClassHandler(typeof(FrameworkElement),ToolTipService.ToolTipOpeningEvent,new ToolTipEventHandler(FilterHint));
 }
 void InstallFeedback(){
  UI.Feedback.Enabled=()=>Motion;
  EventManager.RegisterClassHandler(typeof(FrameworkElement),Mouse.MouseEnterEvent,new MouseEventHandler(EnsureFeedback),true);
  EventManager.RegisterClassHandler(typeof(FrameworkElement),Keyboard.GotKeyboardFocusEvent,new KeyboardFocusChangedEventHandler(EnsureFeedback),true);
  EventManager.RegisterClassHandler(typeof(ToolTip),System.Windows.Controls.ToolTip.OpenedEvent,new RoutedEventHandler((s,e)=>{
   var tip=(ToolTip)s;
   if(Motion)Animate(tip,OpacityProperty,0,(double)tip.GetAnimationBaseValue(OpacityProperty),SlateTokens.Tooltip);
  }),true);
 }
}

