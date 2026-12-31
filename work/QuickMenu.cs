using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Input;
using System.Runtime.InteropServices;

partial class Slate {
 [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
 [DllImport("user32.dll")]static extern short GetAsyncKeyState(int key);
 Window quick;
 DockPanel quickPanel;
 int quickTab;
 readonly DispatcherTimer gameKeys=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(24)};
 void WatchGame(){
  bool down=false;
  EventHandler tick=null;tick=(s,e)=>{
   if(game==null||game.HasExited){
    if(quick!=null)quick.Close();gameKeys.Stop();gameKeys.Tick-=tick;StatusNote("Minecraft closed. Logs are in the game folder.");return;
   }
   if(quick!=null||!opt.overlay)return;
   uint id;GetWindowThreadProcessId(GetForegroundWindow(),out id);
   if(id!=game.Id){down=false;return;}
   bool held=GetAsyncKeyState(0xA1)<0;
   if(!down&&held)OpenGameMenu();down=held;
  };
  gameKeys.Tick+=tick;gameKeys.Start();
 }
 void OpenGameMenu(){
  bool inGame=!launcherTest;
  if(inGame){
   uint foreground;GetWindowThreadProcessId(GetForegroundWindow(),out foreground);
   if(!opt.overlay||game==null||game.HasExited||foreground!=game.Id)return;
  }
  if(quick!=null){quick.Close();return;}
  var w=quick=new Window{Title="Slate quick menu",Width=550,Height=399,WindowStyle=WindowStyle.None,Background=Brushes.Transparent,AllowsTransparency=true,ShowInTaskbar=false,ResizeMode=ResizeMode.NoResize,FontFamily=Sans,UseLayoutRounding=true,Topmost=inGame};
  if(!inGame){w.Owner=launcher;w.WindowStartupLocation=WindowStartupLocation.CenterOwner;}
  else{
   var bounds=System.Windows.Forms.Screen.FromHandle(GetForegroundWindow()).WorkingArea;
   var transform=PresentationSource.FromVisual(launcher).CompositionTarget.TransformFromDevice;
   var center=transform.Transform(new Point(bounds.Left+bounds.Width/2,bounds.Top+bounds.Height/2));w.Left=center.X-w.Width/2;w.Top=center.Y-w.Height/2;
  }
  var panel=quickPanel=new DockPanel{Margin=new Thickness(5)};w.Content=new Border{Child=panel};
  QuickPage();
  w.Closed+=(s,e)=>{quick=null;quickPanel=null;if(!inGame&&view=="Home")LaunchView(view);};
  w.PreviewKeyDown+=(s,e)=>{if(!e.IsRepeat&&(e.Key==Key.RightShift||e.Key==Key.Escape)){e.Handled=true;w.Close();}};
  w.Deactivated+=(s,e)=>{if(inGame&&w.IsVisible)w.Dispatcher.BeginInvoke(new Action(()=>{if(!w.IsActive&&w.IsVisible)w.Close();}));};
  w.Show();w.Activate();
  if(Motion){
   var body=(FrameworkElement)panel.Children[1];body.RenderTransformOrigin=new Point(.5,.5);
   var scale=new ScaleTransform();body.RenderTransform=scale;
   Animate(scale,ScaleTransform.ScaleXProperty,.32,1,180);
   Animate(scale,ScaleTransform.ScaleYProperty,.32,1,180);
   Animate(body,OpacityProperty,.12,1,150);
   int n=0;foreach(FrameworkElement tab in ((Panel)panel.Children[0]).Children)Reveal(tab,0,42,18+34*n++,160,0);
  }
 }
 void QuickPage(){
  if(quickPanel==null)return;
  quickPanel.Children.Clear();string[] names={"Mods","Settings","Waypoints"},icons={"box","settings","marker"};
  var bar=Put(quickPanel,new UniformGrid{Columns=3,Height=54,Margin=new Thickness(0,8,0,0)},Dock.Bottom);
  for(int i=0;i<3;i++){
   int index=i;var b=Put(bar,Btn(icons[i],names[i],()=>{quickTab=index;QuickPage();},double.NaN,54,quickTab==i?Accent:Paper));
   b.Margin=new Thickness(i==0?0:4,0,i==2?0:4,0);
  }
  var card=new DockPanel();
  Put(quickPanel,Card(card,16));
  var head=Space(Put(card,new DockPanel(),Dock.Top),0,12);
  Put(head,Btn("x","",()=>quick.Close(),32,30,Clear,"Close menu"),Dock.Right);
  Put(head,new Image{Width=16,Height=21,Source=Brand.Mark()},Dock.Left,10);
  Put(head,Txt(names[quickTab],18,true));
  var list=new StackPanel();Put(card,Scroll(list));
  if(quickTab==0)LocalMods(list,QuickPage);
  if(quickTab==1)GameSettings(list,true);
  if(quickTab==2){
   var inputs=Put(list,Row());
   var name=Input(inputs,"","Waypoint name",172);name.MaxLength=32;
   var x=Input(inputs,"","X",79);var y=Input(inputs,"","Y",72);var z=Input(inputs,"","Z",79);
   var fields=new[]{name,x,y,z};int j=0;
   foreach(var t in fields){((Border)t.Parent).Margin=new Thickness(0,0,6,0);t.Text=new[]{"Home","0","64","0"}[j++];}
   string dimension="Overworld";
   var row=Space(Put(list,Row()),8,10);
   var world=Input(row,"My world","World or server",172);world.MaxLength=40;
   Space(Put(row,PickButton(dimension,"layers",160,b=>{
    Popup(b,new[]{"Overworld","Nether","End"}.Select(d=>ActPair(d,()=>{dimension=d;((TextBlock)((DockPanel)b.Content).Children[2]).Text=d;})));
   })),0,0,6,6);
   var note=Word("Enter a name, X, Y, Z and a world to save a location.",Muted,12);
   Put(row,Btn("plus","Save",()=>{
    int a,b,c;
    if(name.Text.Trim()==""||world.Text.Trim()==""||!int.TryParse(x.Text,out a)||!int.TryParse(y.Text,out b)||!int.TryParse(z.Text,out c)){note.Text="Use a name, a world and three whole numbers.";return;}
    opt.marks.Insert(0,new PointMark{Name=name.Text.Trim(),World=world.Text.Trim(),X=a,Y=b,Z=c,Dimension=dimension});SaveLaunch();QuickPage();
   },86,36,Accent));
   Put(list,note);
   foreach(var p in opt.marks){
    var line=Space(Put(list,new DockPanel{Height=46}),5);
    string pos=p.X+" "+p.Y+" "+p.Z;
    Put(line,Btn("trash-2","",()=>{opt.marks.Remove(p);SaveLaunch();QuickPage();},32,32,Clear,"Remove waypoint"),Dock.Right);
    Put(line,Btn("copy","",()=>{Clipboard.SetText(pos);note.Text="Copied "+pos;},32,32,Clear,"Copy coordinates"),Dock.Right);
    Put(line,Word(pos,Sun),Dock.Right,10);
    var desc=Put(line,new StackPanel{VerticalAlignment=VerticalAlignment.Center});Put(desc,Txt(p.Name,14,true));Put(desc,Word(p.World+"  /  "+p.Dimension,Muted,12));
   }
  }
 }
}

