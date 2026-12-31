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
 <ui:SmoothBorder Background='{TemplateBinding Background}' BorderThickness='{TemplateBinding BorderThickness}' BorderBrush='{TemplateBinding BorderBrush}' CornerRadius='7'/>
 <Border Name='face' Padding='{TemplateBinding Padding}'><ContentPresenter VerticalAlignment='Center' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}'/></Border>
 </Grid>
 <ControlTemplate.Triggers>
 <Trigger Property='IsPressed' Value='True'><Setter TargetName='face' Property='Opacity' Value='.76'/></Trigger>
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

