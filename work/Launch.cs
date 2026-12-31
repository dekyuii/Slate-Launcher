using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using System.Diagnostics;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Text;
using System.Text.RegularExpressions;

partial class Slate {
 static bool launcherTest;
 Window launcher;
 bool busy;
 Grid mainViews;
 Border launcherSurface;
 volatile System.Diagnostics.Process activeWorker;
 bool canceled;
 Button cancelAction;
 void CancelRequest(){
  canceled=true;
  try{var task=activeWorker;if(task!=null&&!task.HasExited)task.Kill();}catch(InvalidOperationException){}
 }
 string home,view="Home",feedback="",queryMods="";
 int offsetMods;
 DockPanel launchBody;
 TextBlock activity,loginNotice;
 string loginMessage="",loginTint=Muted;
 bool signingIn;
 void LoginNote(string message,string tint){
  loginMessage=message;loginTint=tint;
  if(loginNotice!=null){loginNotice.Text=message;loginNotice.Foreground=B(tint);}
 }
 Dictionary<string,int[]> releases;
 class Account {public string id="",title="";}
 class PointMark {public string Name,World,Dimension;public int X,Y,Z;}
 class LaunchOptions {
  public string version="1.21.1",client="",account="";
  public bool fabric=true,fullscreen=false,overlay=true;
  public int width=1280,height=720,ram=4096;
  public Dictionary<string,float[]> previewCameras=new Dictionary<string,float[]>();
  public int[] previewLight;
  public int lightRoom;
  public bool linearMods=false;
  public double nativePreviewWidth,textureWidth,inspectorWidth,colorHeight,heroHeight,workspaceWidth,folderWidth;
  public int thumbnailSize=1;
  public List<Account> accounts=new List<Account>();
  public List<PointMark> marks=new List<PointMark>();
 }
 class ModInfo:Account {public string cover="",link="";public string author="",icon="",description="";public long downloads=0;}
 class Answer:Account {public string[] compatible=null;public ModProjectInfo project=null;public ModBuild[] builds=new ModBuild[0];public string media="";public string diagnostic="",progress="",error="",digest="";public int pid=0,total=0;public ModInfo[] items=new ModInfo[0];}
 LaunchOptions opt;
 string RuntimeDir {get{return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"runtime");}}
 string GameDir {get{return Path.Combine(home,"instances",opt.version);}}
 string PrefFile {get{return Path.Combine(home,"launcher.json");}}
 string Player {get{var a=opt.accounts.Find(i=>i.id==opt.account);return a==null?"Guest":a.title;}}
 static bool SupportsFabric(string version){return !Regex.IsMatch(version,@"^1\.(7|8|9|10|11|12|13)(\.|$)");}
 bool FabricReady {get{return SupportsFabric(opt.version);}}
 void SaveLaunch(){
  string temp=PrefFile+"."+Guid.NewGuid().ToString("N");
  File.WriteAllText(temp,Runner.Json().Serialize(opt));
  if(File.Exists(PrefFile))File.Replace(temp,PrefFile,null);else File.Move(temp,PrefFile);
 }
 Window NewLauncher(){
  home=Path.Combine(Path.GetDirectoryName(data),launcherTest?"launch-test-"+Guid.NewGuid().ToString("N"):BlockTest?"BlockChecks-"+Guid.NewGuid().ToString("N"):"Minecraft");
  Directory.CreateDirectory(home);
  releases=Runner.Json().Deserialize<Dictionary<string,int[]>>(File.ReadAllText(Path.Combine(RuntimeDir,"releases.json")));
  opt=File.Exists(PrefFile)?Runner.Json().Deserialize<LaunchOptions>(File.ReadAllText(PrefFile)):new LaunchOptions();
  if(BlockTest){opt.version=Environment.GetEnvironmentVariable("SLATE_TEST_VERSION")??"1.21.6";var lib=Path.Combine(Path.GetDirectoryName(data),"Minecraft","textures",opt.version+".zip");var dst=Path.Combine(home,"textures",opt.version+".zip");if(File.Exists(lib)&&!File.Exists(dst)){Directory.CreateDirectory(Path.GetDirectoryName(dst));File.Copy(lib,dst);}}if(!releases.ContainsKey(opt.version))opt.version="1.21.1";
  if(!FabricReady)opt.fabric=false;
  var area=SystemParameters.WorkArea;
  launcher=this;Title="Slate Launcher";
  MinWidth=Math.Min(860,area.Width);MinHeight=Math.Min(580,area.Height);
  Width=Math.Min(BlockTest||Environment.GetCommandLineArgs().Contains("--studio")?1340:1072,area.Width);Height=Math.Min(BlockTest||Environment.GetCommandLineArgs().Contains("--studio")?800:708,area.Height);
  Content=null;mainViews=new Grid();surface.Visibility=Visibility.Collapsed;
  Put(mainViews,surface);launcherSurface=Put(mainViews,new UI.SmoothBorder{Background=B("Canvas")});
  Content=mainViews;
  StateChanged+=(s,e)=>launcherSurface.CornerRadius=backdrop.CornerRadius;
  launcher.Loaded+=(s,e)=>{runDiagnostics=Environment.GetCommandLineArgs().Contains("--diagnose-auth");LaunchView(runDiagnostics?"Accounts":BlockTest||Environment.GetCommandLineArgs().Contains("--studio")?"Pack Studio":"Home");if(launcherTest)TestLaunch();};
  return launcher;
 }
 void ShowLauncher(){if(launcher!=null){if(!busy)feedback="";LaunchView("Home");}}
 void OpenEditor(){LaunchView("Editor");}
 Border progressNotice;
 Border statusBubble;
 readonly DispatcherTimer bubbleTimer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(4)};
 void BubbleDone(object sender,EventArgs e){HideBubble();}
 void HideBubble(){
  bubbleTimer.Stop();
  if(statusBubble!=null)statusBubble.Visibility=Visibility.Collapsed;
 }
 void ShowBubble(string text){
  if(busy||statusBubble==null||string.IsNullOrWhiteSpace(text)||text.StartsWith("Paint with left click"))return;
  var label=Word(text,Ink,13);label.TextWrapping=TextWrapping.Wrap;
  statusBubble.Child=label;
  if(!statusBubble.IsVisible)PickerZoom(statusBubble,.965,165);
  statusBubble.Visibility=Visibility.Visible;
  bubbleTimer.Stop();bubbleTimer.Start();
 }
 void StatusNote(string s){feedback=s;if(progressNotice!=null)progressNotice.Visibility=busy?Visibility.Visible:Visibility.Collapsed;if(busy)HideBubble();else ShowBubble(s);if(activity!=null){activity.Text=s;activity.ToolTip=s;}if(signingIn)LoginNote(s,Ink);}
 static T Space<T>(T el,double top=0,double bottom=0,double left=0,double right=0) where T:FrameworkElement{el.Margin=new Thickness(left,top,right,bottom);return el;}
 static Border Card(UIElement body,int padding=18,string fill=Paper){
  var b=Box(body,padding,fill,Palette.Size("PanelRadius"));b.BorderThickness=new Thickness(Palette.Size("PanelWeight"));return b;
 }
 static ScrollViewer Scroll(UIElement body){return new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};}
 TextBox Input(Panel parent,string value,string label,int width=0){
  var t=new TextBox{Text=value,Foreground=B(Ink),Background=Brushes.Transparent,BorderThickness=new Thickness(),CaretBrush=B(Ink),FontSize=14,VerticalContentAlignment=VerticalAlignment.Center,ToolTip=label};
  TextMenu(t);System.Windows.Automation.AutomationProperties.SetName(t,label);
  var field=Put(parent,Box(t,8,"Field",7));field.Height=36;if(width>0)field.Width=width;return t;
 }
 Button PickButton(string caption,string glyph,double width,Action<Button> action){
  Button b=null;b=Btn("","",()=>action(b),width,36,Raised,caption);
  b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.Padding=new Thickness(11,0,10,0);
  var line=new DockPanel();b.Content=line;Put(line,Icon("chevron-down",14,Muted),Dock.Right);if(glyph!="")Put(line,Icon(glyph,16),Dock.Left,8);Put(line,Txt(caption,13,true));return b;
 }
 void LaunchView(string target){
  FinishResize();
  bool entering=target!=view||launcherSurface.Child==null;
  var floating=!entering&&pagePanels!=null?pagePanels.Positions():null;
  bool changeHeader=target=="Editor"||view=="Editor"||launcherSurface.Child==null;
  if(view=="Pack Studio"&&studio!=null){
   if(!studio.Flush())return;
   if(pagePanels!=null)pagePanels.DockAll(false);
   studio.Detach();
   if(target!=view&&!busy)feedback="";
  }
  if(view=="Editor"&&target=="Editor")return;
  if(view=="Editor"&&gitBusy){Sync("Wait for Git to finish.",false);return;}
  if(view=="Editor"&&overlay!=null)CloseLayer();
  DockWindows();
  view=target;loginNotice=null;if(view!="Mod detail")chosenMod=null;
  bool editing=target=="Editor";
  Title=editing?"Slate Editor":"Slate Launcher";
  surface.Visibility=editing?Visibility.Visible:Visibility.Collapsed;
  launcherSurface.Visibility=editing?Visibility.Collapsed:Visibility.Visible;
  if(editing){
   Layout();code.Focus();EditorArrival();return;
  }
  var shell=new DockPanel{Margin=new Thickness(9)};
  var shellRoot=new Grid();Put(shellRoot,shell);
  statusBubble=Put(shellRoot,Card(null,11,"Notice"));
  statusBubble.VerticalAlignment=VerticalAlignment.Bottom;statusBubble.HorizontalAlignment=HorizontalAlignment.Center;
  statusBubble.Margin=new Thickness(20,0,20,20);statusBubble.MaxWidth=520;statusBubble.IsHitTestVisible=false;
  HideBubble();bubbleTimer.Tick-=BubbleDone;bubbleTimer.Tick+=BubbleDone;
  launcherSurface.Child=shellRoot;launcherSurface.CornerRadius=backdrop.CornerRadius;
  int gap=Palette.Size("PanelGap");
  var bar=new DockPanel{Background=Brushes.Transparent,LastChildFill=false};
  bar.MouseLeftButtonDown+=(s,e)=>{if(e.ClickCount==2)MaxLaunch();else launcher.DragMove();};
  var header=Put(shell,Card(bar,0,"HeaderFill"),Dock.Top);header.Margin=new Thickness(0,0,0,gap);header.Height=55;header.Padding=new Thickness(16,0,7,0);
  pagePanels=new PanelMenu(this,header);
  HomeMark(bar,new TitleMark());
  Put(bar,Btn("x","",launcher.Close,34,32,Clear,"Close launcher"),Dock.Right);
  bool maximized=WindowState==WindowState.Maximized;
  launcherMax=Put(bar,Btn(maximized?"restoreWindow":"square","",MaxLaunch,32,32,Clear,maximized?"Restore window":"Maximize"),Dock.Right);
  Put(bar,Btn("minus","",()=>MinimizeFrame(launcher),32,32,Clear,"Minimize"),Dock.Right);
  Put(bar,Rule(true),Dock.Right);
  Put(bar,Btn("person",Player,()=>LaunchView("Accounts"),118,32,view=="Accounts"?Active:Raised,"Switch accounts"),Dock.Right,4);
  Put(bar,Btn("settings","",()=>LaunchView("Settings"),34,32,target=="Settings"?Active:Clear,"Game settings"),Dock.Right,6);
  PanelsButton(bar,()=>pagePanels);
  foreach(var n in new[]{"Home","Mods","Editor","Pack Studio"}){
   string glyph=n=="Home"?"home":n=="Mods"?"box":n=="Pack Studio"?"paint-brush":"square-terminal";
   Put(bar,Btn(glyph,n,()=>{if(n!=view)LaunchView(n);},n=="Pack Studio"?122:84,33,(n==target||target=="Mod detail"&&n=="Mods")?"NavPick":Clear,null,0,"ControlText"),Dock.Left,3);
  }
  var bottom=new DockPanel{Height=30};
  progressNotice=Put(shellRoot,Card(bottom,8,"Notice"));
  progressNotice.HorizontalAlignment=HorizontalAlignment.Center;progressNotice.VerticalAlignment=VerticalAlignment.Bottom;
  progressNotice.Margin=new Thickness(16);progressNotice.MaxWidth=620;progressNotice.Visibility=busy?Visibility.Visible:Visibility.Collapsed;
  cancelAction=Put(bottom,Btn("x","Cancel",CancelRequest,94,28,Raised),Dock.Right);
  cancelAction.Visibility=busy?Visibility.Visible:Visibility.Collapsed;
  Put(bottom,Icon("loader-circle",14,Sun),Dock.Left,7);
  activity=Put(bottom,Word(feedback==""?"Slate Launcher    /    Minecraft Java Edition":feedback,Muted,12));activity.ToolTip=activity.Text;
  launchBody=Put(shell,new DockPanel());
  if(view=="Home")LaunchHome(entering);else if(view=="Mods")ModsPage();else if(view=="Mod detail")ModDetailPage();else if(view=="Accounts")AccountsPage();else if(view=="Pack Studio")StudioPage(entering);else SettingsPage();
  if(floating!=null&&floating.Count>0){
   var current=pagePanels;
   Dispatcher.BeginInvoke(new Action(()=>{if(pagePanels==current&&view==target)current.Restore(floating);}),System.Windows.Threading.DispatcherPriority.Loaded);
  }
  if(entering){
   if(changeHeader)Arrive(header,0,-7);
   if(view!="Mod detail"&&view!="Home"&&view!="Pack Studio")Arrive(launchBody,0,11,10);
   Arrive(bottom,0,5,24,155);
  }
 }
 void MaxLaunch(){launcher.WindowState=launcher.WindowState==WindowState.Normal?WindowState.Maximized:WindowState.Normal;}
 // Split release families at game drops, including drops published as patches.
 static readonly Dictionary<string,string> updateNames=new Dictionary<string,string>{
  {"26.4","Deep Freeze"},{"26.3","Wilderness Bound"},{"26.2","Chaos Cubed"},{"26.1","Tiny Takeover"},
  {"1.21.11","Mounts of Mayhem"},{"1.21.9","The Copper Age"},{"1.21.6","Chase the Skies"},
  {"1.21.5","Spring to Life"},{"1.21.4","The Garden Awakens"},{"1.21.2","Bundles of Bravery"},{"1.21","Tricky Trials"},
  {"1.20.5","Armored Paws"},{"1.20.3","Bats and Pots"},{"1.20","Trails & Tales"},{"1.19","The Wild Update"},
  {"1.18","Caves & Cliffs II"},{"1.17","Caves & Cliffs I"},{"1.16","Nether Update"},{"1.15","Buzzy Bees"},
  {"1.14","Village & Pillage"},{"1.13","Update Aquatic"},{"1.12","World of Color"},{"1.11","Exploration Update"},
  {"1.10","Frostburn Update"},{"1.9","Combat Update"},{"1.8","Bountiful Update"},{"1.7","The Update that Changed the World"}
 };
 static string UpdateKey(string version){
  var v=new Version(version);var family=v.ToString(2);
  for(int n=v.Build;n>0;n--)if(updateNames.ContainsKey(family+"."+n))return family+"."+n;
  return family;
 }
 static string UpdateTitle(string key){string title;return updateNames.TryGetValue(key,out title)?title:"Java Edition";}
 readonly Dictionary<string,BitmapSource> coverCache=new Dictionary<string,BitmapSource>();
 BitmapSource Cover(string key){
  BitmapSource img;
  if(coverCache.TryGetValue(key,out img))return img;
  foreach(string name in new[]{"update-"+key+".jpg","update-"+key+".png",key+".jpg",key+".png"}){
   var path=Path.Combine(RuntimeDir,"covers",name);
   if(!File.Exists(path))continue;
   try{
    using(var file=File.OpenRead(path)){
     var frame=new BitmapImage();frame.BeginInit();frame.CacheOption=BitmapCacheOption.OnLoad;
     frame.StreamSource=file;frame.DecodePixelWidth=key=="fabric"?48:360;frame.EndInit();frame.Freeze();
     return coverCache[key]=frame;
    }
   }catch(IOException){}catch(FileFormatException){}catch(NotSupportedException){}
  }
  return coverCache[key]=null;
 }
 FrameworkElement ReleaseMark(string kind){
  if(kind=="Vanilla")return PlatformIcon(TargetPlatform.Java,19);
  bool fabric=kind=="Fabric";
  var image=Cover(fabric?"fabric":UpdateKey(opt.version));
  if(image==null)return Icon(fabric?"box":"layers",16);
  var mark=new Border{Width=fabric?19:24,Height=19,VerticalAlignment=VerticalAlignment.Center,CornerRadius=new CornerRadius(4),
   Background=new ImageBrush(image){Stretch=fabric?Stretch.Uniform:Stretch.UniformToFill}};
  RenderOptions.SetBitmapScalingMode(mark,BitmapScalingMode.HighQuality);return mark;
 }
 Button ReleaseButton(double width){
  var b=PickButton(opt.version,"",width,Versions);
  var line=(DockPanel)b.Content;
  var mark=ReleaseMark("version");mark.Margin=new Thickness(0,0,8,0);
  line.Children.Insert(1,mark);
  return b;
 }
 Button UpdateTile(string key,string label,string subtitle,bool selected,Action choose){
  var b=Btn("","",choose,164,140,Clear,subtitle+"  ·  "+label);
  b.Padding=new Thickness(0);b.Margin=new Thickness(4);
  var tile=new StackPanel{Width=160};
  var cover=new Border{Height=91,CornerRadius=new CornerRadius(8),Background=B(Raised)};
  var img=Cover(key)??Cover(UpdateKey(key));
  if(img!=null)cover.Background=new ImageBrush(img){Stretch=Stretch.UniformToFill};
  if(selected){
   cover.BorderBrush=B(Accent);cover.BorderThickness=new Thickness(2);
   cover.Child=new Border{Width=21,Height=21,CornerRadius=new CornerRadius(11),Margin=new Thickness(6),
    VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Right,Background=B(Accent),Child=Icon("check",14,"AccentInk")};
  }
  Put(tile,cover);
  var row=Space(Put(tile,new DockPanel()),5,0,2,2);
  Put(row,Icon("chevron-right",14,selected?Accent:Muted),Dock.Right);
  Put(row,Txt(label,14,true)).Foreground=B(selected?Accent:Ink);
  Space(Put(tile,Word(subtitle,Muted,12)),1,0,2,2);
  b.Tag=cover.Child;b.Content=tile;return b;
 }
 void PopupMotion(System.Windows.Controls.Primitives.Popup popup){
  popup.Opened+=(s,e)=>PickerZoom((FrameworkElement)popup.Child,.965,165);
 }
 void PickerZoom(FrameworkElement item,double start,int length){
  if(!Motion)return;
  var scale=new ScaleTransform();
  item.RenderTransformOrigin=new Point(.5,.5);item.RenderTransform=scale;
  Animate(scale,ScaleTransform.ScaleXProperty,start,1,length);
  Animate(scale,ScaleTransform.ScaleYProperty,start,1,length);
  Animate(item,OpacityProperty,.52,1,length-30);
 }
 void Versions(Button b){
  if(busy)return;
  if(game!=null&&!game.HasExited){StatusNote("Close Minecraft before switching the active instance.");return;}
  var pop=new Popup{PlacementTarget=launcherSurface,Placement=PlacementMode.Center,AllowsTransparency=true,StaysOpen=false};
  var panel=new StackPanel{Width=688,Focusable=true};
  var head=Space(Put(panel,new DockPanel()),0,8,4,4);
  Put(head,Btn("x","",()=>pop.IsOpen=false,30,32,Clear,"Close"),Dock.Right);
  var filter=Put(head,new Grid{Margin=new Thickness(0,0,9,0)},Dock.Right);
  var search=Input(filter,"","Search updates or versions",228);search.MaxLength=48;
  var searchBox=(Border)search.Parent;searchBox.Padding=new Thickness(27,0,3,0);

  var glass=Put(filter,Icon("search",16,Muted));glass.HorizontalAlignment=HorizontalAlignment.Left;glass.Margin=new Thickness(9,0,0,0);glass.IsHitTestVisible=false;
  var hint=Put(filter,Word("Search updates or versions",Muted));hint.IsHitTestVisible=false;hint.Margin=new Thickness(34,0,0,0);hint.Visibility=Visibility.Collapsed;
  search.IsKeyboardFocusWithinChanged+=(s,e)=>hint.Visibility=search.IsKeyboardFocused&&search.Text==""?Visibility.Visible:Visibility.Collapsed;
  var back=Put(head,Btn("left","",()=>{},32,32,Clear,"All updates"),Dock.Left,6);
  var heading=Put(head,Txt("Minecraft versions",19,true));
  HeaderSearch(head,searchBox,search,"Search updates or versions",filter);
  var tiles=new WrapPanel{Width=688};
  var scroll=Put(panel,Scroll(tiles));scroll.Height=Math.Min(444,Math.Max(296,launcher.ActualHeight-186));
  pop.Child=Card(panel,14,"Menu");
  string group=null,pending=opt.version;
  bool fabric=opt.fabric;
  var footer=Space(Put(panel,new DockPanel()),12,0,4,4);
  Action commit=()=>{
   if(busy||game!=null&&!game.HasExited)return;
   pop.IsOpen=false;if(studio!=null&&!studio.Flush())return;
   opt.version=pending;opt.fabric=FabricReady&&fabric;offsetMods=0;feedback="";SaveLaunch();LaunchView(view);Arrive(launchBody,0,7,0,180);
  };
  Put(footer,Btn("check","Apply",commit,104,36,Accent),Dock.Right);
  var modes=Put(footer,Row(),Dock.Right,12);
  var status=Put(footer,Txt("",14,true));
  Action refresh=null;
  var loaders=new List<Button>();
  foreach(string mode in new[]{"Vanilla","Fabric"}){
   bool useFabric=mode=="Fabric";
   var button=Put(modes,Btn("","",()=>{fabric=useFabric;refresh();},112,36,Clear,mode),Dock.Left,4);
   loaders.Add(button);
   var content=Row();button.Content=content;
   Put(content,ReleaseMark(mode),Dock.Left,7);Put(content,Txt(mode,13,true));
  }
  refresh=()=>{
   bool allowed=SupportsFabric(pending);
   status.Text="Java "+pending+(allowed?"":"    ·    Vanilla only");
   for(int i=0;i<2;i++){
    var button=loaders[i];bool current=(i==1)==(allowed&&fabric);
    button.IsEnabled=i==0||allowed;button.Opacity=button.IsEnabled?1:.42;
    button.Background=Surface(current?Active:Clear);
    var content=(StackPanel)button.Content;
    if(content.Children.Count>2)content.Children.RemoveAt(2);
    if(current)Space(Put(content,Icon("check",14,Accent)),0,0,6);
   }
  };
  refresh();
  Action fill=null;
  Action<int> navigate=direction=>{
   fill();
   Arrive(heading,12*direction,0,0,150);
   Arrive(scroll,22*direction,0,0,185);
  };
  Button selectedTile=null;
  Action<string> select=v=>{
   pending=v;refresh();var offset=scroll.VerticalOffset;
   fill();scroll.ScrollToVerticalOffset(offset);
   if(selectedTile!=null)PickerZoom((Border)selectedTile.Tag,.55,150);
  };
  fill=()=>{
   selectedTile=null;tiles.Children.Clear();scroll.ScrollToTop();
   var query=search.Text.Trim();
   hint.Visibility=search.IsKeyboardFocused&&query==""?Visibility.Visible:Visibility.Collapsed;
   heading.Text=group==null?"Minecraft versions":UpdateTitle(group);
   back.Visibility=group==null?Visibility.Collapsed:Visibility.Visible;
   var versions=releases.Keys.OrderByDescending(v=>v==query).ThenByDescending(v=>new Version(v));
   if(group!=null||query!=""){
    foreach(var v in versions.Where(v=>(group==null||UpdateKey(v)==group)&&(v.StartsWith(query,StringComparison.OrdinalIgnoreCase)||UpdateTitle(UpdateKey(v)).IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0))){
     var version=v;
     var tile=Put(tiles,UpdateTile(version,version,UpdateTitle(UpdateKey(version)),version==pending,()=>select(version)));
     if(version==pending)selectedTile=tile;
    }
   }else{
    foreach(var family in versions.GroupBy(UpdateKey)){
     var key=family.Key;var list=family.ToArray();
     if(list.Contains(pending))scroll.ScrollToVerticalOffset(Math.Max(0,tiles.Children.Count/4-(int)(scroll.Height/148)+1)*148);
     string label=list.Length==1?list[0]:list.Last()+" – "+list.First();
     var tile=Put(tiles,UpdateTile(key,label,UpdateTitle(key),list.Contains(pending),()=>{
      if(list.Length==1)select(list[0]);else{group=key;navigate(1);back.Focus();}
     }));
     if(list.Contains(pending))selectedTile=tile;
    }
   }
   if(tiles.Children.Count==0)Space(Put(tiles,Word("No matching releases",Muted)),18,0,6);
  };
  back.Click+=(s,e)=>{group=null;navigate(-1);panel.Focus();};
  search.TextChanged+=(s,e)=>{group=null;fill();};
  panel.PreviewKeyDown+=(s,e)=>{
   if(e.Key==Key.Escape&&search.IsKeyboardFocused)return;
   if(e.Key==Key.Escape){e.Handled=true;if(group==null)pop.IsOpen=false;else{group=null;navigate(-1);panel.Focus();}}
   if(e.Key==Key.Enter&&search.IsKeyboardFocused){
    e.Handled=true;var v=search.Text.Trim();
    if(releases.ContainsKey(v))select(v);
    else if(tiles.Children.Count==1&&tiles.Children[0] is Button)((Button)tiles.Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   }
  };
  fill();pop.Opened+=(s,e)=>{PickerZoom((FrameworkElement)pop.Child,.965,165);panel.Focus();};pop.IsOpen=true;
  if(launcherTest)galleryTest=pop;
 }
 Popup galleryTest;
 static bool SunsetRelease(string version){return version=="1.8.9"||version.StartsWith("1.7.");}
 string landscapeKey;
 BitmapSource landscape;
 BitmapSource HomeArtwork(string version){
  if(SunsetRelease(version))return (BitmapSource)Horizon().ImageSource;
  var key=UpdateKey(version);
  if(key==landscapeKey)return landscape;
  var file=Path.Combine(RuntimeDir,"backdrops",key+".jpg");
  if(File.Exists(file)){
   try{
    using(var stream=File.OpenRead(file)){
     var bmp=new BitmapImage();bmp.BeginInit();bmp.CacheOption=BitmapCacheOption.OnLoad;
     bmp.StreamSource=stream;bmp.EndInit();bmp.Freeze();
     landscape=bmp;landscapeKey=key;return bmp;
    }
   }catch(IOException){}catch(FileFormatException){}catch(NotSupportedException){}
  }
  return Cover(key)??(BitmapSource)Horizon().ImageSource;
 }
 // Relative zoom about the cursor keeps the image covering all four edges.
 void TrackArtwork(Border hero,ScaleTransform lens){
  double goal=1,x=.5,y=.5;
  TimeSpan last=TimeSpan.Zero;
  EventHandler step=null;
  bool moving=false;
  Action stop=()=>{
   if(moving)CompositionTarget.Rendering-=step;
   moving=false;last=TimeSpan.Zero;
  };
  step=(s,e)=>{
   var time=((RenderingEventArgs)e).RenderingTime;
   double dt=last==TimeSpan.Zero?1.0/60:Math.Min(.05,(time-last).TotalSeconds);
   last=time;
   double blend=1-Math.Exp(-dt*12);
   double zoom=lens.ScaleX+(goal-lens.ScaleX)*blend;
   lens.ScaleX=lens.ScaleY=zoom;
   lens.CenterX+=(x-lens.CenterX)*blend;lens.CenterY+=(y-lens.CenterY)*blend;
   if(Math.Abs(zoom-goal)<.00012&&Math.Abs(x-lens.CenterX)+Math.Abs(y-lens.CenterY)<.001){
    lens.ScaleX=lens.ScaleY=goal;lens.CenterX=x;lens.CenterY=y;stop();
   }
  };
  Action start=()=>{if(!moving&&hero.IsLoaded){moving=true;CompositionTarget.Rendering+=step;}};
  hero.MouseMove+=(s,e)=>{
   if(!Motion||!hero.IsVisible||hero.ActualWidth<1||hero.ActualHeight<1)return;
   var p=e.GetPosition(hero);
   x=.18+.64*Math.Max(0,Math.Min(1,p.X/hero.ActualWidth));
   y=Math.Max(0,Math.Min(1,p.Y/hero.ActualHeight));goal=1.075;start();
  };
  hero.MouseLeave+=(s,e)=>{goal=1;x=y=.5;if(lens.ScaleX!=1||moving)start();};
  hero.Unloaded+=(s,e)=>{stop();lens.ScaleX=lens.ScaleY=goal=1;lens.CenterX=lens.CenterY=x=y=.5;};
 }
 void PlayMotion(Button play){
  var scale=new ScaleTransform(1,1);play.RenderTransform=scale;
  Action<double> grow=value=>{
   if(!Motion)return;
   var tween=new System.Windows.Media.Animation.DoubleAnimation(value,TimeSpan.FromMilliseconds(165)){
    EasingFunction=new System.Windows.Media.Animation.QuadraticEase{EasingMode=System.Windows.Media.Animation.EasingMode.EaseInOut}};
   scale.BeginAnimation(ScaleTransform.ScaleXProperty,tween);
   scale.BeginAnimation(ScaleTransform.ScaleYProperty,tween);
  };
  play.MouseEnter+=(s,e)=>grow(1.045);play.MouseLeave+=(s,e)=>grow(1);
 }
 void GameBanner(Border hero){
  bool dusk=SunsetRelease(opt.version);
  var lens=new ScaleTransform(1,1,.5,.5);
  hero.Background=new ImageBrush(HomeArtwork(opt.version)){Stretch=Stretch.UniformToFill,RelativeTransform=lens};
  RenderOptions.SetBitmapScalingMode(hero,dusk?BitmapScalingMode.NearestNeighbor:BitmapScalingMode.Linear);
  TrackArtwork(hero,lens);
  var shade=new LinearGradientBrush{EndPoint=new Point(1,0)};
  shade.GradientStops.Add(new GradientStop(Color.FromArgb(dusk?(byte)60:(byte)221,10,10,21),0));
  shade.GradientStops.Add(new GradientStop(Color.FromArgb(dusk?(byte)28:(byte)151,10,10,21),.31));
  shade.GradientStops.Add(new GradientStop(Color.FromArgb(0,10,10,21),.78));
  var layer=new Grid();hero.Child=layer;
  Put(layer,new Border{Background=shade,CornerRadius=hero.CornerRadius,IsHitTestVisible=false});
  var change=Put(layer,Btn("","",()=>Versions(null),double.NaN,double.NaN,Clear,"Change version and mod loader"));
  change.ToolTip=null;change.Margin=new Thickness(0,36,0,0);
  change.HorizontalAlignment=HorizontalAlignment.Stretch;change.VerticalAlignment=VerticalAlignment.Stretch;
  // Leave the top strip available for dragging the Game panel.
  Point? down=null;
  hero.MouseLeftButtonDown+=(s,e)=>{down=e.GetPosition(hero);};
  hero.MouseLeave+=(s,e)=>down=null;
  hero.MouseLeftButtonUp+=(s,e)=>{
   var press=down;down=null;
   if(press.HasValue&&(press.Value-e.GetPosition(hero)).Length<6){e.Handled=true;Versions(null);}
  };
  var left=Put(layer,new StackPanel{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(32,0,16,0)});
  var tag=Put(left,Row());tag.IsHitTestVisible=false;
  Put(tag,PlatformIcon(TargetPlatform.Java,21),Dock.Left,9);
  Put(tag,Txt("MINECRAFT   /   JAVA EDITION",13,true)).Foreground=B("EFECFF");
  var title=Space(Put(left,Txt(dusk?"Minecraft":UpdateTitle(UpdateKey(opt.version)),42,true)),1,15);
  title.Foreground=Brushes.White;title.IsHitTestVisible=false;
  var loader=opt.fabric?"Fabric":"Vanilla";
  var caption=busy?"Working…":"Play "+opt.version;
  var play=Put(left,Btn("","",PlayGame,227,46,Accent,caption+" · "+loader));
  play.ToolTip=null;play.HorizontalAlignment=HorizontalAlignment.Left;play.IsEnabled=!busy;
  var body=Row();play.Content=body;
  Put(body,Icon(busy?"loader-circle":"play",18,"AccentInk"),Dock.Left,8);
  Put(body,Txt(caption,16,true)).Foreground=B("AccentInk");
  Put(body,new Border{Width=1,Height=19,Margin=new Thickness(13,0,10,0),Background=B("AccentInk"),Opacity=.26});
  Put(body,ReleaseMark(loader),Dock.Left,5);
  Put(body,Txt(loader,13,true)).Foreground=B("AccentInk");
  PlayMotion(play);
 }
 void LaunchHome(bool entering){
  var grid=Put(launchBody,new DockPanel());
  var hero=Put(grid,new UI.SmoothBorder{BorderBrush=B("PanelLine"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(Palette.Size("PanelRadius"))},Dock.Top);
  GameBanner(hero);
  Action fitHero=()=>hero.Height=ClampSize(opt.heroHeight>0?opt.heroHeight:grid.ActualHeight*.46,197,grid.ActualHeight-Gap-167);
  PaneGrip(grid,Dock.Top,"game panel",()=>hero.Height,(n,reset)=>{opt.heroHeight=reset?0:ClampSize(n,197,grid.ActualHeight-Gap-167);fitHero();},SaveLaunch,
   ()=>new Stops(197,grid.ActualHeight*.46,grid.ActualHeight-Gap-167,36));
  var cards=Put(grid,new DockPanel());
  var tools=new DockPanel();var workspace=Put(cards,Card(tools),Dock.Right);
  Action fitTools=()=>workspace.Width=ClampSize(opt.workspaceWidth>0?opt.workspaceWidth:314,256,grid.ActualWidth-Gap-365);
  PaneGrip(cards,Dock.Right,"workspace",()=>workspace.Width,(n,reset)=>{opt.workspaceWidth=reset?0:ClampSize(n,256,grid.ActualWidth-Gap-365);fitTools();},SaveLaunch,
   ()=>new Stops(256,314,grid.ActualWidth-Gap-365,40));
  fitHero();fitTools();
  var mods=new DockPanel();var modCard=Put(cards,Card(mods));
  HomePanels(grid,hero,cards,workspace,modCard,fitHero,fitTools);
  if(entering){Arrive(hero,0,10);Arrive(modCard,0,13,22);Arrive(workspace,9,9,35);}
  var head=Put(mods,new DockPanel(),Dock.Top);Put(head,Btn("chevron-right","Browse",()=>LaunchView("Mods"),91,30,Raised),Dock.Right);Put(head,Txt("Popular on Modrinth",18,true));
  var list=new StackPanel();Space(Put(mods,Scroll(list)),8);
  FetchMods(list,true);
  Put(tools,Txt("Workspace",18,true),Dock.Top).Height=30;
  var links=new StackPanel();Space(Put(tools,Scroll(links)),8);
  LaunchLink(links,"square-terminal","Code editor","Minecraft Java and Bedrock",OpenEditor,"Function");
  LaunchLink(links,"paint-brush","Pack Studio","Paint and install textures",OpenMaker,"Folder");
  LaunchLink(links,"settings","Game settings","Memory, display and controls",()=>LaunchView("Settings"),"Number");
  LaunchLink(links,"folder","Game folder",opt.version+"   ·   "+(opt.fabric?"Fabric":"Vanilla"),OpenInstance,Sun);
 }
 void LaunchLink(StackPanel list,string glyph,string title,string info,Action action,string color){
  var b=Put(list,Btn("","",action,double.NaN,54,Clear,title));b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
  var row=new DockPanel();b.Content=row;
  Put(row,Icon("chevron-right",15,Muted),Dock.Right);
  var tile=Put(row,Box(Icon(glyph,18,color),0,Raised,8),Dock.Left,12);tile.Height=tile.Width=36;tile.BorderThickness=new Thickness(0);
  var caption=Put(row,new StackPanel{VerticalAlignment=VerticalAlignment.Center});
  Put(caption,Txt(title,14,true));Put(caption,Word(info,Muted,12));
 }
 void OpenInstance(){Directory.CreateDirectory(GameDir);Process.Start("explorer.exe","\""+GameDir+"\"");}

 async Task<Answer> Work(string op,string id="",string digest="",bool front=false){
  var request=Runner.Json().Serialize(new{action=op,root=home,opt.client,opt.account,version=op=="native"?digest:opt.version,opt.fabric,opt.ram,opt.fullscreen,opt.width,opt.height,id,digest,query=front?"":queryMods,offset=front?0:offsetMods,category=front?"":modCategory,side=front?"":modSide,sort=front?"downloads":modSort,kind=front?"mod":CurrentKind,curse=!front&&curse});
  return await Task.Run(()=>{
   var psi=new ProcessStartInfo(Path.Combine(RuntimeDir,"python.exe"),"-B -I slate.py"){WorkingDirectory=RuntimeDir,CreateNoWindow=true,UseShellExecute=false,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8};
   using(var worker=Process.Start(psi)){
    if(op!="search"&&op!="textures"&&!op.StartsWith("mod")){
     activeWorker=worker;
     if(canceled){worker.Kill();throw new OperationCanceledException();}
    }
    var error=worker.StandardError.ReadToEndAsync();
    var bytes=Encoding.UTF8.GetBytes(request+"\n");worker.StandardInput.BaseStream.Write(bytes,0,bytes.Length);worker.StandardInput.Close();
    Answer answer=null;string s;
    while((s=worker.StandardOutput.ReadLine())!=null){
     if(!s.StartsWith("{"))continue;
     var result=Runner.Json().Deserialize<Answer>(s);
     if(!string.IsNullOrEmpty(result.diagnostic))Dispatcher.Invoke(new Action(()=>ShowAuthReport(result.diagnostic)));else if(!string.IsNullOrEmpty(result.progress))Dispatcher.BeginInvoke(new Action(()=>StatusNote(result.progress)));
     else answer=result;
    }
    worker.WaitForExit();
    if(answer==null||worker.ExitCode!=0)throw new Exception("Launcher service failed. Keep the runtime folder beside Slate.exe.");
    if(!string.IsNullOrEmpty(answer.error))throw new Exception(answer.error);
    return answer;
   }
  });
 }
 async void Operation(Func<Task<string>> action,string note){
  if(busy){StatusNote("A launcher task is in progress.");return;}
  busy=true;canceled=false;cancelAction.Visibility=Visibility.Visible;StatusNote(note);
  try{StatusNote(await action());if(signingIn)LoginNote(feedback,Green);}
  catch(Exception ex){StatusNote(canceled?"Action canceled.":ex.Message);if(signingIn)LoginNote(feedback,Sun);}
  finally{activeWorker=null;busy=false;signingIn=false;SaveLaunch();string result=feedback;LaunchView(view);ShowBubble(result);}
 }
 Process game;
 void PlayGame(){
  if(game!=null&&!game.HasExited){StatusNote("Minecraft is running.");return;}
  if(!opt.accounts.Any(a=>a.id==opt.account)){StatusNote("Sign in with Minecraft Java access to play. Guest tools are available without signing in.");LaunchView("Accounts");return;}
  Operation(async()=>{
   var result=await Work("launch");game=Process.GetProcessById(result.pid);WatchGame();
   return opt.overlay?"Minecraft started. Press Right Shift for the menu in windowed mode.":"Minecraft started.";
  },"Checking account and preparing Minecraft…");
 }
 bool installed;
 int section;
 bool curse;
 static readonly string[] kinds={"mod","resourcepack","shader","datapack","modpack"};
 static readonly string[] titles={"Mods","Textures","Shaders","Data packs","Modpacks"};
 static readonly string[] cfClasses={"mc-mods","texture-packs","shaders","data-packs","modpacks"};
 bool WebOnly {get{return curse&&string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("CURSEFORGE_API_KEY"));}}
 string BrowserFolder {get{return Path.Combine(GameDir,new[]{"mods","resourcepacks","shaderpacks",@"downloads\datapacks",@"downloads\modpacks"}[section]);}}
 string PackPath(ModInfo m){return Path.Combine(BrowserFolder,"slate-"+m.id+(section==4?".mrpack":".zip"));}
 string PackButton(ModInfo m){
  if(m.link!="")return "Open";
  if(section==0||view=="Home"||chosenMod!=null&&chosenMod.origin=="Home")return "Install";
  return File.Exists(PackPath(m))?"Folder":section>=3?"Download":"Install";
 }
 void ShowContentFolder(){Directory.CreateDirectory(BrowserFolder);Process.Start("explorer.exe","\""+BrowserFolder+"\"");}
 void SelectSection(int i,bool cf){
  if(!installed&&section==i&&curse==cf)return;
  if(section!=i)queryMods="";
  installed=false;section=i;curse=cf;modSide=modCategory="";
  if(cf&&modSort=="follows")modSort="relevance";
  RefineMods();
 }
 void LibraryTabs(DockPanel panel){
  var rail=Space(Put(panel,new DockPanel(),Dock.Top),0,12);
  var providers=Put(rail,Row(),Dock.Right);
  foreach(bool cf in new[]{false,true}){
   var name=cf?"CurseForge":"Modrinth";bool on=cf==curse&&!installed;
   var btn=Put(providers,Btn("",name,()=>SelectSection(section,cf),cf?115:105,32,on?Active:Clear,name),Dock.Left,2);
   var group=Row();Put(group,new Border{Background=new SolidColorBrush(cf?Color.FromRgb(255,116,55):Color.FromRgb(42,210,131)),CornerRadius=new CornerRadius(5),Height=9,Width=9},Dock.Left,8);
   Put(group,Word(name,on?Ink:Muted,13));btn.Content=group;
  }
  var strip=Put(rail,new WrapPanel());
  for(int i=0;i<titles.Length;i++){
   int k=i;bool on=section==k;
   var b=Put(strip,Btn("",titles[k],()=>SelectSection(k,curse),new[]{60,80,78,94,92}[i],32,Clear));
   var label=new StackPanel();
   Put(label,Word(titles[i],on?Ink:Muted,13)).FontWeight=on?FontWeights.SemiBold:FontWeights.Normal;
   Space(Put(label,new Border{Height=2,Background=B(on?Accent:Clear),CornerRadius=new CornerRadius(1)}),5);
   b.Content=label;
  }
 }
 string[] Categories(){
  if(curse)return new string[0];
  if(section==1)return "8x-|16x|32x|48x|64x|128x|256x|512x+|Audio|Blocks|Combat|Core shaders|Cursed|Decoration|Entities|Environment|Equipment|Fonts|GUI|Items|Locale|Modded|Models|Realistic|Simplistic|Themed|Tweaks|Utility|Vanilla like".Split('|');
  if(section==2)return "Iris|OptiFine|Atmosphere|Bloom|Cartoon|Colored lighting|Cursed|Fantasy|Foliage|High|Low|Medium|Path tracing|PBR|Potato|Realistic|Reflections|Screenshot|Semi realistic|Shadows|Vanilla like".Split('|');
  if(section==4)return "Adventure|Challenging|Combat|Kitchen sink|Lightweight|Magic|Multiplayer|Optimization|Quests|Technology".Split('|');
  return browsingCategories;
 }
 void WebsiteSearch(string text){
  ModLink("https://www.curseforge.com/minecraft/search?class="+cfClasses[section]+"&version="+Uri.EscapeDataString(opt.version)+"&search="+Uri.EscapeDataString(text.Trim()));
 }
 void BrowseWebsite(DockPanel panel){
  var wrapper=Put(panel,new StackPanel{MaxWidth=510,VerticalAlignment=VerticalAlignment.Center});
  Put(wrapper,Txt("Search CurseForge",21,true));
  Space(Put(wrapper,ModText("Open "+titles[section].ToLowerInvariant()+" for Minecraft "+opt.version+" on the CurseForge website.",Muted)),6,15);
  var line=Put(wrapper,new DockPanel());
  TextBox field=null;
  Put(line,Btn("external-link","Search website",()=>WebsiteSearch(field.Text),151,36,Accent),Dock.Right).Margin=new Thickness(8,0,0,0);
  field=Search(line,"Search "+titles[section].ToLowerInvariant(),()=>{},340,"search",true);field.MaxLength=100;field.Text=queryMods;
  field.TextChanged+=(s,e)=>queryMods=field.Text;
  field.KeyDown+=(s,e)=>{if(e.Key==Key.Enter){e.Handled=true;WebsiteSearch(field.Text);}};
  Space(Put(wrapper,ModText("For in-app results, set CURSEFORGE_API_KEY in your Windows environment and restart Slate.",Muted,12)),16,0);
 }
 void LocalPacks(StackPanel list){
  var folder=BrowserFolder;
  var files=Directory.Exists(folder)?Directory.GetFileSystemEntries(folder).Where(p=>Directory.Exists(p)||p.EndsWith(section==4?".mrpack":".zip",StringComparison.OrdinalIgnoreCase)).OrderBy(Path.GetFileName).ToArray():new string[0];
  Space(Put(list,ModText(new[]{"","Enable packs in Minecraft’s Resource Packs settings.","Select a shader in your shader loader.","Copy the ZIP into the datapacks folder of the world you want to use.","Import .mrpack files in a compatible launcher."}[section],Muted)),3,12);
  if(files.Length==0){Put(list,Word("No "+titles[section].ToLowerInvariant()+" here yet.",Muted));return;}
  Panel parent=opt.linearMods?(Panel)list:ModTiles(list);
  foreach(string file in files){
   var name=Path.GetFileName(file);
   var match=Regex.Match(name,@"^slate-([A-Za-z0-9_-]+)\.(zip|mrpack)$");
   var info=match.Success?cached.Where(p=>p.Key.Contains("|"+kinds[section]+"|mr|")).SelectMany(p=>p.Value.items).FirstOrDefault(m=>m.id==match.Groups[1].Value):null;
   var body=new DockPanel();
   var frame=Put(parent,Box(body,10,"Field",8));frame.Margin=new Thickness(opt.linearMods?0:5,0,opt.linearMods?0:5,9);
   if(info!=null)Put(body,ModImage(info),Dock.Left,10);
   else Put(body,Icon("folder",21,Muted),Dock.Left,10);
   Put(body,Btn("folder","",()=>Process.Start("explorer.exe","/select,\""+file+"\""),32,32,Clear,"Show in folder"),Dock.Right);
   var labels=Put(body,new StackPanel{VerticalAlignment=VerticalAlignment.Center});
   Put(labels,Txt(info==null?Path.GetFileNameWithoutExtension(file):info.title,14,true)).ToolTip=name;
   Put(labels,Word(name,Muted,12)).ToolTip=name;
  }
 }

 void DownloadContent(ModInfo mod){
  if(File.Exists(PackPath(mod))){ShowContentFolder();return;}
  int target=section;string folder=BrowserFolder,version=opt.version;
  Operation(async()=>{
   var plan=await Work("packplan",mod.id);
   if(section!=target||opt.version!=version||curse||view!="Mods"&&view!="Mod detail")return "Download canceled.";
   string note=new[]{"","Enable the pack under Minecraft’s Resource Packs settings.","Select the shader in a compatible shader loader such as Iris.","Copy this ZIP into your chosen world's datapacks folder.","Import this .mrpack file with a compatible launcher."}[target];
   if(!Prompt(target>=3?"Download from Modrinth":"Install from Modrinth",plan.title+"\n\n"+folder+"\n\n"+note,target>=3?"Download":"Install","download"))return "Download canceled.";
   await Work("packdownload",mod.id,plan.digest);
   return "Saved "+mod.title+". "+note;
  },"Checking compatible releases…");
 }

 string CurrentKind {get{return view=="Home"||installed||chosenMod!=null&&chosenMod.origin=="Home"?"mod":kinds[section];}}
 string modCategory="",modSort="relevance",modSide="";
 static readonly string[] browsingCategories={"Adventure","Cursed","Decoration","Economy","Equipment","Food","Game mechanics","Library","Magic","Management","Minigame","Mobs","Optimization","Social","Storage","Technology","Transportation","Utility","Worldgen"};
 static readonly string[] sortKeys={"relevance","downloads","follows","updated","newest"};
 static readonly string[] sortNames={"Relevance","Downloads","Followers","Updated","Newest"};
 readonly Dictionary<string,BitmapSource> browserArt=new Dictionary<string,BitmapSource>();
 readonly System.Threading.SemaphoreSlim artQueue=new System.Threading.SemaphoreSlim(4);
 async void LoadBanner(Border banner,string url){
  Uri uri;
  if(!Uri.TryCreate(url,UriKind.Absolute,out uri)||uri.Scheme!="https"||!uri.IsDefaultPort||uri.UserInfo!=""||
   (uri.Host!="cdn.modrinth.com"&&uri.Host!="cdn-raw.modrinth.com"&&uri.Host!="media.forgecdn.net"&&uri.Host!="mediafilez.forgecdn.net"&&uri.Host!="mediaedge.forgecdn.net"))return;
  BitmapSource source;
  if(!browserArt.TryGetValue(url,out source)){
   await artQueue.WaitAsync();
   try{
    if(!banner.IsLoaded)return;
    if(!browserArt.TryGetValue(url,out source)){
     source=await Task.Run(()=>{
      var req=(System.Net.HttpWebRequest)System.Net.WebRequest.Create(uri);
      req.UserAgent="SlateDesktop/1.0 (native Minecraft Java launcher)";req.AllowAutoRedirect=false;req.Timeout=req.ReadWriteTimeout=6500;
      using(var response=(System.Net.HttpWebResponse)req.GetResponse())
      using(var stream=response.GetResponseStream())
      using(var buffer=new MemoryStream()){
       if(response.StatusCode!=System.Net.HttpStatusCode.OK||!response.ContentType.StartsWith("image/")||response.ContentLength>3000000)return null;
       byte[] bytes=new byte[16384];int n;
       while((n=stream.Read(bytes,0,bytes.Length))>0){if(buffer.Length+n>3000000)return null;buffer.Write(bytes,0,n);}
       buffer.Position=0;
       var frame=BitmapFrame.Create(buffer,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
       if(frame.PixelWidth<1||frame.PixelHeight<1||frame.PixelHeight>frame.PixelWidth*2L||frame.PixelHeight*(long)frame.PixelWidth>24000000)return null;
       buffer.Position=0;var pic=new BitmapImage();pic.BeginInit();pic.StreamSource=buffer;pic.DecodePixelWidth=Math.Min(660,frame.PixelWidth);pic.CacheOption=BitmapCacheOption.OnLoad;pic.EndInit();pic.Freeze();return pic;
      }
     });
     if(source==null)return;
     if(browserArt.Count>=48)browserArt.Remove(browserArt.Keys.First());
     browserArt[url]=source;
    }
   }catch(Exception){return;}finally{artQueue.Release();}
  }
  if(!banner.IsLoaded)return;
  banner.Background=new ImageBrush(source){Stretch=Stretch.UniformToFill};banner.Opacity=1;
  if(Motion)Animate(banner,OpacityProperty,0,1,230);
 }
 Button LayoutChoice(bool list){
  string label=list?"List view":"Grid view";bool chosen=opt.linearMods==list;
  var b=Btn("","",()=>{if(!chosen){opt.linearMods=list;SaveLaunch();LaunchView("Mods");}},33,30,chosen?Active:Clear,label);
  var glyph=new Canvas{Width=16,Height=16};
  string color=chosen?Accent:Muted;
  for(int i=0;i<(list?3:4);i++){
   var dot=Put(glyph,new Border{CornerRadius=new CornerRadius(1),Background=B(color),Width=list?3:6,Height=list?3:6});
   Canvas.SetLeft(dot,list?0:1+8*(i%2));Canvas.SetTop(dot,list?1+i*5:1+i/2*8);
   if(list){var dash=Put(glyph,new Border{Background=B(color),Width=11,Height=1.6,CornerRadius=new CornerRadius(1)});Canvas.SetLeft(dash,5);Canvas.SetTop(dash,1.7+i*5);}
  }
  b.Content=glyph;System.Windows.Automation.AutomationProperties.SetName(b,label);return b;
 }
 void RefineMods(){offsetMods=0;LaunchView("Mods");}
 void ModsPage(){
  var panel=new DockPanel();SoloPanel(Put(launchBody,Card(panel,15)),"Mods");
  var hero=Space(Put(panel,new Grid{Height=66},Dock.Top),0,12);
  var art=Put(hero,new Border{Background=new ImageBrush(HomeArtwork(opt.version)){Stretch=Stretch.UniformToFill},CornerRadius=new CornerRadius(9),Opacity=.46});
  art.OpacityMask=new LinearGradientBrush(Colors.Transparent,Colors.White,0){StartPoint=new Point(.06,0),EndPoint=new Point(.94,0)};
  var header=Put(hero,new DockPanel{Margin=new Thickness(4,0,12,0)});
  Put(header,ReleaseButton(139),Dock.Right);
  Put(header,Btn("folder","Folder",()=>{if(section==0)OpenInstance();else ShowContentFolder();},94,36,Raised),Dock.Right,8);
  var heading=Put(header,new StackPanel{VerticalAlignment=VerticalAlignment.Center});
  Put(heading,Txt(installed?(section>=3?"Downloaded ":"Installed ")+titles[section].ToLowerInvariant():"Browse "+titles[section].ToLowerInvariant(),24,true));
  Put(heading,Word(installed?(section==0?"Fabric":"Java Edition")+"   /   "+opt.version:(curse?"CurseForge":"Modrinth")+(section==0?"   /   Fabric":"   /   Java Edition")+"   /   "+opt.version,Muted,12));
  LibraryTabs(panel);
  var top=Space(Put(panel,new DockPanel(),Dock.Top),0,10);
  var toggle=Put(top,Row(),Dock.Right);
  Put(toggle,LayoutChoice(false),Dock.Left,2);Put(toggle,LayoutChoice(true));
  if(WebOnly&&!installed)toggle.Visibility=Visibility.Collapsed;
  if(!installed&&!WebOnly){
   Button sort=null,side=null;
   sort=Put(top,Btn("chevron-down",sortNames[Array.IndexOf(sortKeys,modSort)],()=>Popup(sort,Enumerable.Range(0,sortKeys.Length).Where(i=>!curse||i!=2).Select(i=>ActPair((modSort==sortKeys[i]?"✓  ":"")+sortNames[i],()=>{modSort=sortKeys[i];RefineMods();}))),119,32,Raised),Dock.Right,10);
   var sides=new[]{"","unsupported","optional","required"};
   var labels=new[]{"Any server","Client only","Server optional","Server required"};
   if(!curse&&section==0)side=Put(top,Btn("filter",labels[Array.IndexOf(sides,modSide)],()=>Popup(side,labels.Select((label,i)=>ActPair((modSide==sides[i]?"✓  ":"")+label,()=>{modSide=sides[i];RefineMods();}))),139,32,Clear),Dock.Right,6);
  }
  var tabs=Put(top,new DockPanel{LastChildFill=false});
  Put(tabs,Btn("search","Discover",()=>{if(installed){installed=false;LaunchView("Mods");}},108,34,installed?Clear:Active),Dock.Left,4);
  Put(tabs,Btn("download",section>=3?"Downloads":"Installed",()=>{if(!installed){installed=true;LaunchView("Mods");}},118,34,installed?Active:Clear),Dock.Left,8);
  Space(Put(panel,Rule(false),Dock.Top),0,12);
  if(installed){
   var listing=new StackPanel();var scroll=Put(panel,Scroll(listing));Arrive(listing,0,5,0,155);
   if(section==0)LocalMods(listing,()=>LaunchView("Mods"),!opt.linearMods);else LocalPacks(listing);
   if(returnOffset.HasValue)scroll.ScrollToVerticalOffset(returnOffset.Value);return;
  }
  if(WebOnly){BrowseWebsite(panel);return;}
  var sideBar=Put(panel,new DockPanel{Width=160},Dock.Left,15);
  if(curse)sideBar.Visibility=Visibility.Collapsed;
  var sep=Put(sideBar,new Border{Width=1,Background=B(Edge)},Dock.Right);
  var cats=new StackPanel{Margin=new Thickness(0,0,12,0)};
  var categoryScroll=Put(sideBar,Scroll(cats));
  Space(Put(cats,Word("CATEGORIES",Muted,11)),7,10,10);
  foreach(var label in new[]{"All categories"}.Concat(Categories())){
   string value=label=="All categories"?"":label.ToLowerInvariant().Replace(" ","-");
   bool active=modCategory==value;
   var button=Space(Put(cats,Btn("",label,()=>{modCategory=value;RefineMods();},double.NaN,30,active?Active:Clear)),0,2);
   if(active)button.Loaded+=(sender,args)=>{
    double y=button.TranslatePoint(new Point(),cats).Y;
    if(y+button.ActualHeight+20>categoryScroll.ViewportHeight)categoryScroll.ScrollToVerticalOffset(Math.Max(0,y-categoryScroll.ViewportHeight*.5));
   };
   button.HorizontalContentAlignment=HorizontalAlignment.Left;
   button.Content=Space(Txt(label,13,active),0,0,10);((TextBlock)button.Content).Foreground=B(active?Ink:Muted);
  }
  var row=Space(Put(panel,new DockPanel(),Dock.Top),0,9);
  var count=Put(row,Word("Loading mods…",Muted,13));
  var input=Search(row,"Search "+titles[section].ToLowerInvariant(),()=>{},320,"search",true);input.MaxLength=100;input.Text=queryMods;
  Action search=()=>{queryMods=input.Text.Trim();RefineMods();};
  var field=(Border)row.Children[row.Children.Count-1];
  HeaderSearch(row,field,input,"Search "+titles[section].ToLowerInvariant(),null,280,()=>{if(queryMods!="")search();});
  field.MouseLeftButtonUp+=(s,e)=>{if(input.IsKeyboardFocused&&e.GetPosition(field).X<30&&input.Text.Trim()!=queryMods)search();};
  input.KeyDown+=(s,e)=>{if(e.Key==Key.Enter){e.Handled=true;search();}};
  var pages=Space(Put(panel,Row(),Dock.Bottom),9);pages.HorizontalAlignment=HorizontalAlignment.Center;
  var results=new StackPanel();Put(panel,Scroll(results));Arrive(results,0,5,0,155);FetchMods(results,false,count,pages);
 }
 void BrowserPages(StackPanel pages,int total){
  pages.Children.Clear();int page=offsetMods/12,last=(total+11)/12-1;
  if(last<=0)return;
  Action<int> go=i=>{if(i!=page){offsetMods=i*12;LaunchView("Mods");}};
  Put(pages,Btn("left","",()=>go(page-1),30,30,Clear,"Previous page"),Dock.Left,4).IsEnabled=page>0;
  int prior=-1;
  for(int i=0;i<=last;i++){
   if(i!=0&&i!=last&&Math.Abs(i-page)>1&&!(page==0&&i==2)&&!(page==last&&i==last-2))continue;
   if(i>prior+1)Space(Put(pages,Word("…",Muted)),0,0,5,8);
   int target=i;prior=i;
   Put(pages,Btn("",(i+1).ToString(),()=>go(target),i>=99?49:32,30,i==page?Active:Clear),Dock.Left,4);
  }
  Put(pages,Btn("chevron-right","",()=>go(page+1),30,30,Clear,"Next page")).IsEnabled=page<last;
 }
 UniformGrid ModTiles(StackPanel list){
  var grid=Put(list,new UniformGrid{Columns=3,Margin=new Thickness(-5,0,-5,0)});
  list.SizeChanged+=(s,e)=>{int cols=Math.Max(1,Math.Min(6,(int)((e.NewSize.Width+10)/250)));if(grid.Columns!=cols)grid.Columns=cols;};
  return grid;
 }
 string ModStats(ModInfo mod){
  return mod.author+"   ·   "+(mod.downloads>=1000000?(mod.downloads/1e6).ToString("0.#")+"M":mod.downloads>=1000?(mod.downloads/1000d).ToString("0.#")+"K":mod.downloads.ToString("N0"))+" downloads";
 }
 void ModTile(Panel tiles,ModInfo mod,string path,bool local){
  var body=new DockPanel();
  var card=Put(tiles,Box(body,0,"Field",10));
  card.Height=local?181:232;card.Margin=new Thickness(5,0,5,10);
  var foot=Space(Put(body,new DockPanel{LastChildFill=false,Height=30},Dock.Bottom),0,10,12,12);
  var content=new DockPanel{Height=card.Height-42};
  var photo=Put(content,new Grid{Height=86},Dock.Top);
  var art=Put(photo,new Grid{Height=66,VerticalAlignment=VerticalAlignment.Top,ClipToBounds=true});
  art.SizeChanged+=(s,e)=>{double w=art.ActualWidth;art.Clip=new RectangleGeometry(new Rect(0,0,w,84),9,9);};
  var mark=ModImage(mod);var img=mark as Image;
  if(img!=null)Put(art,new Border{Background=new ImageBrush(img.Source){Stretch=Stretch.UniformToFill},Effect=new System.Windows.Media.Effects.BlurEffect{Radius=24},Margin=new Thickness(-18),Opacity=.48});
  else Put(art,new Border{Background=new ImageBrush(HomeArtwork(opt.version)){Stretch=Stretch.UniformToFill},Opacity=.45});
  if(!string.IsNullOrEmpty(mod.cover)){
   var banner=Put(art,new Border());banner.Loaded+=(s,e)=>{if(banner.Background==null)LoadBanner(banner,mod.cover);};
  }
  var holder=Put(photo,Box(mark,3,"Field",10));
  holder.HorizontalAlignment=HorizontalAlignment.Left;holder.VerticalAlignment=VerticalAlignment.Bottom;holder.Margin=new Thickness(11,0,0,0);
  var labels=Space(Put(content,new StackPanel()),4,0,12,12);
  var name=Put(labels,Txt(mod.title,15,true));
  var meta=Space(Put(labels,Word(local?(mod.id==""?"Local JAR":ModFileName(path)):ModStats(mod),Muted,12)),3,0);
  meta.ToolTip=meta.Text;
  if(!local){
   var summary=Space(Put(labels,Word(mod.description,Muted,12)),6);
   summary.TextWrapping=TextWrapping.Wrap;summary.LineHeight=16;summary.MaxHeight=33;
   summary.TextTrimming=TextTrimming.CharacterEllipsis;
   var install=Put(foot,Btn(mod.link!=""?"external-link":PackButton(mod)=="Folder"?"folder":"download",path!=null?"Installed":PackButton(mod),()=>{if(path!=null)OpenMod(mod,path,mark,name);else InstallMod(mod);},path!=null?105:110,29,path!=null?Raised:Accent));
   install.IsEnabled=!busy;
  }else{
   var status=Word("",Muted,12);
   Action<bool> update=on=>{status.Text=on?"Enabled":"Disabled";status.Foreground=B(on?Green:Muted);};
   update(File.Exists(path));ModToggle(foot,path,()=>LaunchView("Mods"),update);Put(foot,status);
  }
  ModHit(body,content,name,mark,mod,path);
  var hit=(Button)body.Children[body.Children.Count-1];hit.VerticalContentAlignment=VerticalAlignment.Stretch;
  hit.ToolTip=local?"Preferences for "+mod.title:mod.description;
 }

 readonly Dictionary<string,Task<Answer>> loadingMods=new Dictionary<string,Task<Answer>>();
 readonly Dictionary<string,Answer> cached=new Dictionary<string,Answer>();
 async void FetchMods(StackPanel list,bool front,TextBlock count=null,StackPanel pages=null){
  var restoreOffset=returnOffset;
  string key=opt.version+"|"+(front?"mod":CurrentKind)+(front||!curse?"|mr|":"|cf|")+(front?"0|||downloads|":offsetMods+"|"+modCategory+"|"+modSide+"|"+(queryMods==""&&modSort=="relevance"?"downloads":modSort)+"|"+queryMods);
  if((front||section==0)&&!FabricReady){if(count!=null)count.Text="Fabric unavailable";Put(list,Word("Select 1.14 or later to browse Fabric mods.",Muted));return;}
  if(front)Put(list,Word("Loading Fabric mods for "+opt.version+"…",Muted));
  try{
   Answer answer;
   if(!cached.TryGetValue(key,out answer)){
    Task<Answer> pending;
    if(!loadingMods.TryGetValue(key,out pending))loadingMods[key]=pending=Work("search","","",front);
    try{answer=await pending;}finally{loadingMods.Remove(key);}
    if(cached.Count>12)cached.Remove(cached.Keys.First());cached[key]=answer;
    if(!list.IsLoaded&&list.Parent==null)return;
    if(!front&&(view!="Mods"||installed||!list.IsLoaded))return;
   }
   if(restoreOffset.HasValue)((ScrollViewer)list.Parent).ScrollToVerticalOffset(restoreOffset.Value);
   list.Children.Clear();
   UniformGrid tiles=null;
   if(!front){
    count.Text=answer.total.ToString("N0")+" results"+(answer.total>0?"   ·   Page "+(offsetMods/12+1)+" of "+((answer.total+11)/12):"");
    BrowserPages(pages,answer.total);
    if(!opt.linearMods&&answer.items.Length>0)tiles=ModTiles(list);
   }
   if(answer.items.Length==0)Put(list,Word("No matching results for Minecraft "+opt.version+".",Muted));
   foreach(var mod in answer.items.Take(front?4:12)){
    string path=Path.Combine(GameDir,"mods","slate-"+mod.id+".jar");
    bool has=(front||section==0&&!curse)&&(File.Exists(path)||File.Exists(path+".disabled"));
    if(tiles!=null){ModTile(tiles,mod,has?path:null,false);continue;}
    var row=Put(list,new DockPanel{Height=front?54:74});
    var button=Put(row,Btn(mod.link!=""?"external-link":PackButton(mod)=="Folder"?"folder":"download",has?"Installed":PackButton(mod),()=>{if(has)OpenMod(mod,path,null,null);else InstallMod(mod);},108,32,Raised),Dock.Right);
    button.IsEnabled=!busy;
    var line=new DockPanel();var mark=Put(line,ModImage(mod),Dock.Left,12);
    var desc=Put(line,new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,14,0)});
    var title=Put(desc,Txt(mod.title,14,true));
    ModHit(row,line,title,mark,mod,has?path:null);
    var detail=Put(desc,Word(mod.description,Muted,13));detail.ToolTip=mod.description;
    detail.TextTrimming=TextTrimming.CharacterEllipsis;
    if(front){
     detail.Visibility=Visibility.Collapsed;
     row.SizeChanged+=(s,e)=>{
      bool roomy=e.NewSize.Width>=560;
      detail.Visibility=roomy?Visibility.Visible:Visibility.Collapsed;
      row.Height=roomy?74:54;
     };
    }
    Put(desc,Word(mod.author+"    ·    "+(mod.downloads>1000000?(mod.downloads/1e6).ToString("0.#")+"M":mod.downloads.ToString("N0"))+" downloads",Muted,12));
   }
  }catch(Exception ex){
   if(count!=null)count.Text=curse?"CurseForge unavailable":"Modrinth unavailable";
   list.Children.Clear();Put(list,Word(ex.Message,Muted));if(curse&&!front)Space(Put(list,Btn("external-link","Search website",()=>WebsiteSearch(queryMods),150,32,Raised)),8);Space(Put(list,Btn("refresh-cw","Retry",()=>{list.Children.Clear();FetchMods(list,front,count,pages);},90,32,Raised)),8);
  }
 }
 FrameworkElement ModImage(ModInfo mod){
  try{
   using(var m=new MemoryStream(Convert.FromBase64String(mod.icon))){
    var b=new BitmapImage();b.BeginInit();b.CacheOption=BitmapCacheOption.OnLoad;b.DecodePixelWidth=80;b.StreamSource=m;b.EndInit();b.Freeze();
    return new Image{Width=36,Height=36,Source=b,Clip=new RectangleGeometry(new Rect(0,0,36,36),7,7)};
   }
  }catch{return Icon("box",36,Sun);}
 }
 void InstallMod(ModInfo mod){
  if(mod.link!=""){ModLink(mod.link);return;}
  if(CurrentKind!="mod"){DownloadContent(mod);return;}
  Operation(async()=>{
   var plan=await Work("plan",mod.id);
   var message="Install these Fabric files for "+opt.version+"?\n\n"+string.Join("\n",plan.items.Select(a=>a.title))+"\n\nMods run code on your computer. Install only files you trust. This updates matching Slate-managed mods and selects Fabric.";
   if(!Prompt("Install from Modrinth",message,"Install","download"))return "Install canceled.";
   await Work("install",mod.id,plan.digest);opt.fabric=true;installed=true;view="Mods";
   return "Installed "+plan.items.Length+" file(s). Changes take effect on the next launch.";
  },"Checking required dependencies…");
 }
 StackPanel LaunchPage(string caption){
  var stack=new StackPanel();SoloPanel(Put(launchBody,Card(Scroll(stack),24)),view);Space(Put(stack,Txt(caption,23,true)),0,13);return stack;
 }
 string authReport="";
 TextBlock authDetails;
 bool runDiagnostics;
 void ShowAuthReport(string report){
  authReport=report;
  if(authDetails!=null){
   authDetails.Text=report;
   authDetails.Visibility=Visibility.Visible;
  }
 }
 void AccountsPage(){
  var page=LaunchPage("Accounts");
  Put(page,Word("Guest access includes mods, resource packs and the editor. Play requires Minecraft Java Edition.",Muted));
  foreach(var a in new[]{new Account{title="Guest"}}.Concat(opt.accounts)){
   var row=Put(page,new DockPanel{Height=58});bool selected=opt.account==a.id;
   if(a.id!="")Put(row,Btn("trash-2","",()=>{
    if(busy||!Prompt("Remove account",a.title+" will be signed out of Slate on this device. Your Microsoft account will stay active.","Remove","trash-2"))return;
    if(Regex.IsMatch(a.id,"^[a-fA-F0-9]{32}$"))File.Delete(Path.Combine(home,a.id+".bin"));
    if(selected)opt.account="";opt.accounts.Remove(a);feedback=loginMessage="";SaveLaunch();LaunchView(view);
   },38,32,Clear,"Remove account"),Dock.Right);
   Put(row,Btn(selected?"check":"person",selected?"Active":"Switch",()=>{opt.account=a.id;feedback=loginMessage="";SaveLaunch();LaunchView(view);},108,32,selected?Active:Raised),Dock.Right).IsEnabled=!busy;
   Put(row,Icon("person",18,Sun),Dock.Left,10);Put(row,Txt(a.title,15,true));
  }
  Space(Put(page,Rule()),5,16);
  Put(page,Txt("Microsoft sign-in",16,true));
  const string missing="Setup required. Slate needs an approved application ID before it can open Microsoft sign-in.";
  const string ready="Sign in through your browser with the Microsoft account you use for Minecraft Java.";
  loginNotice=Space(Put(page,Word("",Ink,14)),6,14);
  loginNotice.TextWrapping=TextWrapping.Wrap;
  if(signingIn||loginMessage==feedback&&feedback!="")LoginNote(loginMessage,loginTint);
  else if(opt.client=="")LoginNote(missing,Sun);else LoginNote(ready,Ink);
  Space(Put(page,Txt("Application (client) ID",13,true)),0,6);
  var fields=Put(page,Row());var client=Input(fields,opt.client,"Microsoft application ID",330);
  client.IsEnabled=!busy;
  client.TextChanged+=(s,e)=>LoginNote(string.IsNullOrWhiteSpace(client.Text)?missing:"Use the public ID from Slate’s app registration. Keep your password and client secret private.",Muted);
  Func<bool> save=()=>{
   if(busy)return false;
   Guid g;
   if(!Guid.TryParse(client.Text.Trim(),out g)||g==Guid.Empty){
    LoginNote(string.IsNullOrWhiteSpace(client.Text)?"Enter Slate’s application ID first. Use the setup links below if you manage this launcher.":"Invalid application ID. Copy the Application (client) ID from the app’s Overview page in Microsoft Entra.",Sun);
    client.Focus();client.SelectAll();loginNotice.BringIntoView();return false;
   }
   opt.client=g.ToString();SaveLaunch();LoginNote("Application ID saved. "+ready,Green);return true;
  };
  Space(Put(fields,Btn("save","Save ID",()=>save(),102,36,Raised)),0,0,8).IsEnabled=!busy;
  Action<bool> authenticate=diagnose=>{
   if(!save())return;
   signingIn=true;client.IsEnabled=false;authReport="";if(authDetails!=null)authDetails.Visibility=Visibility.Collapsed;
   foreach(var b in fields.Children.OfType<Button>())b.IsEnabled=false;
   Operation(async()=>{var a=await Work(diagnose?"diagnose":"login");opt.accounts.RemoveAll(b=>b.id==a.id);opt.accounts.Add(new Account{id=a.id,title=a.title});opt.account=a.id;return "Signed in as "+a.title;},"Opening Microsoft sign-in…");
  };
  Action start=()=>authenticate(false);
  Space(Put(fields,Btn("person","Sign in with Microsoft",start,210,36,Accent)),0,0,8).IsEnabled=!busy;
  var diagnosticRow=Space(Put(page,Row()),9,2);
  Put(diagnosticRow,Btn("search","Diagnose sign-in",()=>authenticate(true),166,34,Raised),Dock.Left,8).IsEnabled=!busy;
  Put(diagnosticRow,Btn("copy","Copy report",()=>{if(authReport.Length>0)Clipboard.SetText(authReport);else StatusNote("Run sign-in diagnostics first.");},132,34,Raised));
  authDetails=Space(Put(page,Word(authReport,Ink,13)),8,4);
  authDetails.TextWrapping=TextWrapping.Wrap;
  authDetails.LineHeight=20;
  authDetails.Visibility=authReport==""?Visibility.Collapsed:Visibility.Visible;
  if(runDiagnostics){runDiagnostics=false;Dispatcher.BeginInvoke(new Action(()=>authenticate(true)));}
  client.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Enter){e.Handled=true;start();}};
  Space(Put(page,Word("Only enter your password on Microsoft’s website. Slate protects saved sign-ins with Windows.",Muted,12)),8);
  Space(Put(page,Rule()),16,14);
  Put(page,Txt("One-time launcher setup",14,true));
  Space(Put(page,Word("Register Slate as a desktop app for personal Microsoft accounts with the redirect URI http://localhost:36471/. Then request Minecraft API approval for that app. Players only need the approved public ID.",Muted)),5,10).TextWrapping=TextWrapping.Wrap;
  var links=Put(page,Row());
  Action<string> open=url=>{
   try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}
   catch(System.ComponentModel.Win32Exception){LoginNote("Couldn’t open your browser. Check your default browser and retry.",Sun);}
  };
  Put(links,Btn("external-link","Register an app",()=>open("https://learn.microsoft.com/en-us/entra/identity-platform/quickstart-register-app"),160,32,Raised),Dock.Left,8);
  Put(links,Btn("external-link","Request Minecraft access",()=>open("https://aka.ms/mce-reviewappid"),216,32,Raised));
  if(signingIn||loginMessage==feedback&&feedback!="")loginNotice.Loaded+=(s,e)=>((TextBlock)s).BringIntoView();
 }
 void SettingsPage(){
  var page=LaunchPage("Game settings");GameSettings(page,false);
  Space(Put(page,Txt("Slate",17,true)),18,6);
  LaunchLink(page,"settings","Appearance","Shared launcher and editor theme",()=>{Customize();LaunchView(view);},Sun);
  LaunchLink(page,"folder","Instance files","Worlds, packs and logs for "+opt.version,OpenInstance,"Folder");
 }
 void GameSettings(StackPanel page,bool compact){
  Func<string,DockPanel> field=label=>{var row=Put(page,new DockPanel{Height=compact?44:51,LastChildFill=false});if(!compact)Put(row,Icon(label=="Maximum memory"?"layers":label=="Window size"?"panel-top":label=="Fullscreen"?"expand":"keyboard",17,Muted),Dock.Left,10);Put(row,Txt(label,14));return row;};
  if(!compact){
   var key=UpdateKey(opt.version);
   var banner=Space(Put(page,new Border{CornerRadius=new CornerRadius(10),Height=106,Background=B(Raised)}),0,8);
   var grid=new Grid();banner.Child=grid;
   var cover=Cover(key);
   if(cover!=null){
    var art=Put(grid,new Border{CornerRadius=new CornerRadius(10),Width=394,HorizontalAlignment=HorizontalAlignment.Right,Background=new ImageBrush(cover){Stretch=Stretch.UniformToFill}});
    art.OpacityMask=new LinearGradientBrush(){EndPoint=new Point(1,0),GradientStops=new GradientStopCollection{new GradientStop(Colors.Transparent,0),new GradientStop(Colors.Black,.56)}};
   }
   var info=Put(grid,new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(16,0,0,0)});
   Space(Put(info,Txt(UpdateTitle(key),18,true)),0,9);
   var picks=Put(info,Row());Put(picks,ReleaseButton(144),Dock.Left,12);Put(picks,ReleaseMark(opt.fabric?"Fabric":"Vanilla"),Dock.Left,6);Put(picks,Txt(opt.fabric?"Fabric":"Vanilla",14,true));
  }
  var memory=field("Maximum memory");
  var control=Put(memory,Row(),Dock.Right);
  var val=Txt("",14,true);val.Width=85;val.TextAlignment=TextAlignment.Center;
  Action<int> set=n=>{opt.ram=Math.Min(32768,Math.Max(1024,n));val.Text=(opt.ram/1024.0).ToString("0.#")+" GB";SaveLaunch();};
  Put(control,Btn("minus","",()=>set(opt.ram-512),36,30,Raised,"Less memory"));Put(control,val);Put(control,Btn("plus","",()=>set(opt.ram+512),36,30,Raised,"More memory"));set(opt.ram);
  Put(field("Window size"),PickButton(opt.width+" × "+opt.height,"panel-top",170,b=>{
   Popup(b,new[]{"854 × 480","1280 × 720","1600 × 900","1920 × 1080","2560 × 1440","3840 × 2160"}.Select(s=>ActPair(s,()=>{
    string[] pair=s.Split('×');opt.width=int.Parse(pair[0]);opt.height=int.Parse(pair[1]);SaveLaunch();if(compact)QuickPage();else LaunchView(view);
   })));
  }),Dock.Right);
  SwitchControl(field("Fullscreen"),"Fullscreen",opt.fullscreen,v=>{opt.fullscreen=v;SaveLaunch();});
  if(!compact)SwitchControl(field("Right Shift in windowed Minecraft"),"Right Shift menu",opt.overlay,v=>{opt.overlay=v;SaveLaunch();});
  Space(Put(page,Word("Game settings take effect on your next launch.",Muted,12)),8);
 }

 class ModProjectInfo:Account {
  public string description="",icon="",body="",client="",server="",license="",updated="";
  public long downloads=0,followers=0;
  public string[] versions=new string[0],games=new string[0],loaders=new string[0];
  public ModPhoto[] gallery=new ModPhoto[0];
 }
 class ModPhoto {public string title="",description="",url="";}
 class ModBuild:Account {
  public string number="",channel="",date="",notes="";
  public long downloads=0;
  public string[] games=new string[0],loaders=new string[0];
 }
 class ModSelection {
  public ModInfo info;public string origin,jar,tab,localId="",localVersion="",localDescription="";
  public Point? iconStart,titleStart;
  public ModProjectInfo project;
  public int page,photo;
  public bool onlyCurrent;public string[] compatible;
  public Dictionary<int,ModBuild[]> builds=new Dictionary<int,ModBuild[]>();
  public Dictionary<string,BitmapSource> pictures=new Dictionary<string,BitmapSource>();
  public double offset;
 }
 ModSelection chosenMod;
 double? returnOffset;
 readonly Dictionary<string,ModProjectInfo> modCache=new Dictionary<string,ModProjectInfo>();
 static string JarBase(string p){return p.EndsWith(".disabled",StringComparison.OrdinalIgnoreCase)?p.Substring(0,p.Length-9):p;}
 static string JarPath(string basePath){return File.Exists(basePath)?basePath:basePath+".disabled";}
 static string NiceNumber(long count){return count>=1000000?(count/1e6).ToString("0.##")+"M":count>=1000?(count/1e3).ToString("0.#")+"k":count.ToString();}
 static TextBlock ModText(string text,string color,int size=13){
  var t=Word(text,color,size);t.TextWrapping=TextWrapping.Wrap;t.TextTrimming=TextTrimming.None;return t;
 }
 static string Friendly(string name){
  if(string.IsNullOrEmpty(name))return "Unknown";
  if(name=="neoforge")return "NeoForge";
  return char.ToUpperInvariant(name[0])+name.Substring(1).Replace('_',' ');
 }
 static string ModFileName(string path){
  var file=Path.GetFileName(path);
  try{
   string note=Path.ChangeExtension(path,"txt");
   if(file.StartsWith("slate-")&&File.Exists(note)&&new FileInfo(note).Length<2048)return File.ReadAllText(note);
  }catch(IOException){}catch(UnauthorizedAccessException){}
  return file;
 }
 ModInfo LocalInfo(string path){
  var match=Regex.Match(Path.GetFileName(path),@"^slate-([a-zA-Z0-9_-]{1,80})\.jar$");
  string id=match.Success?match.Groups[1].Value:"";
  var item=cached.Where(pair=>pair.Key.Contains("|mod|mr|")).SelectMany(pair=>pair.Value.items).FirstOrDefault(x=>x.id==id&&id!="");
  if(item!=null)return item;
  ModProjectInfo p;
  if(modCache.TryGetValue(id,out p))return new ModInfo{id=id,title=p.title,description=p.description,downloads=p.downloads,icon=p.icon};
  return new ModInfo{id=id,title=ModFileName(path)};
 }
 void ModToggle(DockPanel row,string path,Action redraw,Action<bool> changed){
  bool initial=File.Exists(path);
  SwitchControl(row,"Enable "+ModFileName(path),initial,on=>{
   try{
    if(busy)throw new IOException("Wait for the launcher task to finish.");
    string from=on?path+".disabled":path,to=on?path:path+".disabled";
    if(File.Exists(to))throw new IOException("Both enabled and disabled copies exist. Check the mods folder.");
    File.Move(from,to);
    changed(on);
   }catch(Exception ex){redraw();NoticeDialog("Could not change this mod. "+ex.Message);}
  });
  ((Button)row.Children[row.Children.Count-1]).IsEnabled=!busy;
 }
 void LocalMods(StackPanel list,Action refresh,bool grid=false){
  var folder=Path.Combine(GameDir,"mods");Directory.CreateDirectory(folder);
  if(quick!=null)Put(list,Txt("Mods   ·   "+opt.version,17,true));
  bool quickList=quick!=null;
  Space(Put(list,Word(quickList?"Changes apply on the next Fabric launch.":"Select a mod for preferences. Changes apply on the next Fabric launch.",Muted)),4,10);
  var paths=Directory.GetFiles(folder).Where(p=>Regex.IsMatch(p,@"\.jar(\.disabled)?$",RegexOptions.IgnoreCase)).Select(JarBase).OrderBy(ModFileName).ToList();
  if(paths.Count==0)Space(Put(list,Word("No mods installed for this version.",Muted)),12);
  var tiles=grid&&paths.Count>0?ModTiles(list):null;
  foreach(string file in paths){
   string path=file;
   var mod=LocalInfo(path);
   if(tiles!=null){ModTile(tiles,mod,path,true);continue;}
   var row=Put(list,new DockPanel{Height=quickList?47:64});
   var status=Word("",Muted,12);
   Action<bool> update=on=>{status.Text=on?"Enabled":"Disabled";status.Foreground=B(on?Green:Muted);};
   update(File.Exists(path));
   ModToggle(row,path,refresh,update);
   Space(Put(row,status,Dock.Right),0,0,6,10);
   var line=new DockPanel();
   var mark=Put(line,ModImage(mod),Dock.Left,12);
   var labels=Put(line,new StackPanel{VerticalAlignment=VerticalAlignment.Center});
   var name=Put(labels,Txt(mod.title,14,true));
   if(!quickList)Space(Put(labels,Word(mod.id==""?"Local JAR":ModFileName(path),Muted,12)),3);
   if(quickList)Put(row,line);
   else ModHit(row,line,name,mark,mod,path);
  }
 }
 void ModHit(DockPanel parent,DockPanel line,TextBlock name,FrameworkElement mark,ModInfo mod,string path){
  var hit=Put(parent,Btn("","",()=>OpenMod(mod,path,mark,name),double.NaN,double.NaN,Clear,
   (path==null?"View ":"Preferences for ")+mod.title));
  hit.Content=line;hit.Padding=new Thickness(0);hit.HorizontalContentAlignment=HorizontalAlignment.Stretch;
  hit.VerticalContentAlignment=VerticalAlignment.Center;hit.Tag=mod;
 }
 void OpenMod(ModInfo mod,string jar,FrameworkElement mark,FrameworkElement name){
  if(mod.link!=""){ModLink(mod.link);return;}
  var selection=new ModSelection{info=mod,origin=view,jar=jar,tab=jar==null?"Description":"Preferences"};
  if(mark!=null&&mark.IsLoaded){
   selection.iconStart=mark.PointToScreen(new Point());selection.titleStart=name.PointToScreen(new Point());
   for(DependencyObject p=mark;p!=null;p=VisualTreeHelper.GetParent(p)){
    var sc=p as ScrollViewer;if(sc!=null){selection.offset=sc.VerticalOffset;break;}
   }
  }
  chosenMod=selection;LaunchView("Mod detail");
 }
 void ModBack(){
  var state=chosenMod;if(state==null)return;
  returnOffset=state.offset;LaunchView(state.origin);returnOffset=null;
 }
 void LiftMod(FrameworkElement item,Point? source,double ratio){
  if(!Motion||!source.HasValue)return;
  item.Loaded+=(s,e)=>{
   if(!item.IsLoaded)return;
   var start=item.PointFromScreen(source.Value);
   var scale=new ScaleTransform();var move=new TranslateTransform();
   var transforms=new TransformGroup();transforms.Children.Add(scale);transforms.Children.Add(move);
   item.RenderTransform=transforms;
   Glide(scale,ScaleTransform.ScaleXProperty,ratio,1,0,285);Glide(scale,ScaleTransform.ScaleYProperty,ratio,1,0,285);
   Glide(move,TranslateTransform.XProperty,start.X,0,0,285);Glide(move,TranslateTransform.YProperty,start.Y,0,0,285);
  };
 }
 static void ReadJarDetails(ModSelection selected){
  try{
   using(var archive=System.IO.Compression.ZipFile.OpenRead(JarPath(selected.jar))){
    var entry=archive.GetEntry("fabric.mod.json");if(entry==null||entry.Length>524288)return;
    Dictionary<string,object> manifest;
    using(var r=new StreamReader(entry.Open()))manifest=Runner.Json().Deserialize<Dictionary<string,object>>(r.ReadToEnd());
    Func<string,string> field=k=>manifest.ContainsKey(k)?manifest[k] as string??"":"";
    selected.localId=field("id");selected.localVersion=field("version");selected.localDescription=field("description");
    if(selected.info.title.EndsWith(".jar")&&field("name")!="")selected.info.title=field("name");
    var image=archive.GetEntry(field("icon"));
    if(image!=null&&image.Length<=1000000&&selected.info.icon==""){
     using(var stream=image.Open())using(var mem=new MemoryStream()){stream.CopyTo(mem);selected.info.icon=Convert.ToBase64String(mem.ToArray());}
    }
   }
  }catch(Exception){ /* A non-Fabric JAR still supports file preferences. */ }
 }
 static void WriteModConfig(string file,byte[] original,string text){
  if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)throw new IOException("Open linked files in your own editor.");
  if(!File.ReadAllBytes(file).SequenceEqual(original))throw new IOException("File changed on disk. Reopen it before saving.");
  if(Path.GetExtension(file).Equals(".json",StringComparison.OrdinalIgnoreCase)){
   try{if(string.IsNullOrWhiteSpace(text))throw new FormatException();Runner.Json().DeserializeObject(text);}
   catch(Exception){throw new InvalidDataException("Check your JSON syntax before saving.");}
  }
  var blank=new UTF8Encoding(false,true);
  bool bom=original.Take(3).SequenceEqual(Encoding.UTF8.GetPreamble());
  string newline=blank.GetString(original).Contains("\r\n")?"\r\n":"\n";
  var temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   File.WriteAllText(temp,text.Replace("\r\n","\n").Replace("\n",newline),new UTF8Encoding(bom,true));
   File.Replace(temp,file,file+"."+DateTime.UtcNow.Ticks+".slate-backup");
  }finally{if(File.Exists(temp))File.Delete(temp);}
 }
 void EditModConfig(string file){
  try{
   if(new FileInfo(file).Length>1048576)throw new IOException("Use an external editor for files over 1 MB.");
   byte[] original=File.ReadAllBytes(file);
   string text=new UTF8Encoding(false,true).GetString(original).TrimStart('\uFEFF');
   var dialog=new Window{Owner=this,Title=Path.GetFileName(file),WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=Brushes.Transparent,
    WindowStartupLocation=WindowStartupLocation.CenterOwner,Width=Math.Min(720,ActualWidth-40),Height=Math.Min(530,ActualHeight-40),
    ShowInTaskbar=false,ResizeMode=ResizeMode.NoResize,FontFamily=Sans,UseLayoutRounding=true};
   var panel=new DockPanel();dialog.Content=Card(panel,18);
   var header=Space(Put(panel,new DockPanel(),Dock.Top),0,12);
   Put(header,Icon("settings",18,Accent),Dock.Left,9);
   Put(header,Btn("x","",dialog.Close,30,30,Clear,"Close"),Dock.Right);Put(header,Txt(dialog.Title,17,true));
   var footer=Space(Put(panel,new DockPanel(),Dock.Bottom),12);
   var editor=new TextBox{AcceptsTab=true,AcceptsReturn=true,Text=text,FontFamily=CodeFamily(CodeFace),FontSize=14,Background=Brushes.Transparent,
    BorderThickness=new Thickness(),Foreground=B(Ink),CaretBrush=B(Ink),VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,HorizontalScrollBarVisibility=ScrollBarVisibility.Hidden};
   var note=ModText("Save keeps a backup beside the original file.",Muted,12);
   Action save=()=>{
    try{
     if(game!=null&&!game.HasExited)throw new IOException("Close Minecraft before saving changes.");
     WriteModConfig(file,original,editor.Text);dialog.DialogResult=true;StatusNote("Saved "+Path.GetFileName(file));
    }catch(Exception ex){note.Text=ex.Message;note.Foreground=B(Sun);}
   };
   Put(footer,Btn("save","Save",save,96,34,Accent),Dock.Right);
   Put(footer,Btn("","Cancel",dialog.Close,80,34,Raised),Dock.Right,8);
   Put(footer,note);TextMenu(editor);Put(panel,Box(editor,12,"Field",8));
   dialog.PreviewKeyDown+=(s,e)=>{
    if(e.Key==Key.Escape){e.Handled=true;dialog.Close();}
    if(e.Key==Key.S&&Keyboard.Modifiers==ModifierKeys.Control){e.Handled=true;save();}
   };
   dialog.Loaded+=(s,e)=>{PickerZoom((FrameworkElement)dialog.Content,.965,165);editor.Focus();};
   dialog.ShowDialog();
  }catch(Exception ex){NoticeDialog(ex.Message);}
 }
 void ModPreferences(StackPanel list,ModSelection selected){
  string path=selected.jar;
  var row=Put(list,new DockPanel{Height=36});
  var state=Txt("",16,true);
  Action<bool> update=on=>state.Text=on?"Enabled":"Disabled";
  update(File.Exists(path));
  ModToggle(row,path,()=>{list.Children.Clear();ModPreferences(list,selected);},update);
  Put(row,state);
  Put(list,ModText("Changes apply on the next Fabric launch. Disabling a dependency can affect other mods.",Muted));
  Space(Put(list,Rule(false)),15,14);
  Put(list,Txt("Installed file",15,true));
  Space(Put(list,ModText(ModFileName(path),Ink)),7,4);
  var summary=new[]{selected.localId,selected.localVersion,"Minecraft "+opt.version}.Where(n=>n!="");
  Put(list,ModText(string.Join("   ·   ",summary),Muted));
  if(selected.localDescription!="")Space(Put(list,ModText(selected.localDescription,Muted)),10,0);
  var links=Space(Put(list,Row()),12,18);
  Put(links,Btn("folder","Mods folder",()=>Process.Start("explorer.exe","/select,\""+JarPath(path)+"\""),132,32,Raised));
  Put(list,Txt("Configuration",15,true));
  var config=Path.Combine(GameDir,"config");
  Func<string,string> normalize=s=>Regex.Replace(s.ToLowerInvariant(),"[^a-z0-9]","");
  string id=normalize(selected.localId);
  string[] configs=new string[0];
  try{
   if(id.Length>1&&Directory.Exists(config))configs=Directory.GetFiles(config).Where(f=>
    Regex.IsMatch(f,@"\.(json5?|toml|properties|cfg|ya?ml|conf|txt)$",RegexOptions.IgnoreCase)&&
    new[]{id,id+"config",id+"client",id+"common",id+"settings"}.Contains(normalize(Path.GetFileNameWithoutExtension(f)))).ToArray();
  }catch(IOException){}catch(UnauthorizedAccessException){}
  Space(Put(list,ModText(configs.Length==0?"No matching configuration file found. Some mods create one after the first launch or offer settings in game.":"Select a settings file to edit it in Slate.",Muted)),6,10);
  foreach(string file in configs){
   var local=file;
   LaunchLink(list,"file-text",Path.GetFileName(local),"Edit configuration",()=>EditModConfig(local),Accent);
  }
  Put(list,Btn("folder-open","Config folder",()=>{try{Directory.CreateDirectory(config);Process.Start("explorer.exe","\""+config+"\"");}catch(Exception ex){NoticeDialog(ex.Message);}},140,32,Raised)).HorizontalAlignment=HorizontalAlignment.Left;
 }

 static string SecureModLink(string value){
  Uri uri;return Uri.TryCreate(value,UriKind.Absolute,out uri)&&uri.Scheme=="https"&&uri.Host!=""&&uri.UserInfo==""?uri.AbsoluteUri:null;
 }
 void ModLink(string url){
  string target=SecureModLink(url);
  if(target!=null)try{Process.Start(target);}catch(Exception ex){StatusNote(ex.Message);}
 }
 void ModParagraph(StackPanel list,string text,int size,bool heading){
  var block=Space(Put(list,ModText("",heading?Ink:"ControlText",size)),heading?14:2,heading?7:5);
  if(heading)block.FontWeight=FontWeights.SemiBold;
  block.LineHeight=size*1.48;
  int offset=0;
  foreach(Match m in Regex.Matches(text,@"\[([^\]\n]{1,300})\]\((https://[^\s)]+)\)|\*\*(.+?)\*\*|`([^`]+)`|(https://[^\s<>]+)")){
   if(m.Index>offset)block.Inlines.Add(text.Substring(offset,m.Index-offset));
   if(m.Groups[3].Success)block.Inlines.Add(new System.Windows.Documents.Bold(new System.Windows.Documents.Run(m.Groups[3].Value)));
   else if(m.Groups[4].Success)block.Inlines.Add(new System.Windows.Documents.Run(m.Groups[4].Value){Foreground=B(Accent)});
   else{
    string link=m.Groups[2].Success?m.Groups[2].Value:m.Groups[5].Value;
    var anchor=new System.Windows.Documents.Hyperlink(new System.Windows.Documents.Run(m.Groups[1].Success?m.Groups[1].Value:link)){Foreground=B(Accent),ToolTip=link};
    anchor.Click+=(s,e)=>ModLink(link);block.Inlines.Add(anchor);
   }
   offset=m.Index+m.Length;
  }
  if(offset<text.Length)block.Inlines.Add(text.Substring(offset));
 }
 void ModDocument(StackPanel list,ModSelection selection,string source,bool banner){
  var text=Regex.Replace(source,@"!\[([^\]\n]*)\]\((https://[^\s)]+)\)",m=>{
   string alt=m.Groups[1].Value,url=m.Groups[2].Value;
   if(alt.Equals("Divider",StringComparison.OrdinalIgnoreCase))return "\n---\n";
   if(banner&&Regex.IsMatch(url,@"^https://(cdn(-raw)?\.modrinth\.com|tr7zw\.github\.io|raw\.githubusercontent\.com)/")){
    banner=false;ModPicture(list,selection,url,alt,185);return "\n";
   }
   if(url.Contains("/headlines/"))return "\n## "+alt+"\n";
   return "["+(alt==""?"View image":alt)+"]("+url+")";
  });
  WrapPanel social=null;
  foreach(var raw in text.Split('\n')){
   string line=raw.Trim();if(line.Length==0)continue;
   var link=Regex.Match(line,@"^\[([^\]]{1,28})\]\((https://[^\s)]+)\)$");
   if(link.Success){
    if(social==null){social=Space(Put(list,new WrapPanel()),2,4);social.HorizontalAlignment=HorizontalAlignment.Center;}
    var address=link.Groups[2].Value;
    var chip=Space(Put(social,Btn("external-link",link.Groups[1].Value,()=>ModLink(address),double.NaN,30,Raised,address,13)),0,4,3,3);chip.Padding=new Thickness(10,0,10,0);
    continue;
   }
   social=null;
   if(line=="---"||line=="***"){Space(Put(list,Rule(false)),10,6);continue;}
   bool heading=line.StartsWith("#");
   if(heading)line=line.TrimStart('#',' ');
   if(line.StartsWith("* ")||line.StartsWith("- "))line="•  "+line.Substring(2);
   ModParagraph(list,line,heading?18:14,heading);
  }
 }
 async void ModPicture(StackPanel list,ModSelection selection,string url,string title,int maxHeight){
  var frame=Space(Put(list,new Border{Height=76,Background=B(Raised),CornerRadius=new CornerRadius(9),Child=Word("   Loading image…",Muted)}),0,12);
  try{
   BitmapSource bmp;
   if(!selection.pictures.TryGetValue(url,out bmp)){
    var result=await Work("modmedia",selection.info.id,url);
    if(chosenMod!=selection)return;
    using(var stream=new MemoryStream(Convert.FromBase64String(result.media))){
     var image=new BitmapImage();image.BeginInit();image.StreamSource=stream;image.CacheOption=BitmapCacheOption.OnLoad;image.DecodePixelWidth=960;image.EndInit();image.Freeze();bmp=image;
    }
    if(selection.pictures.Count>=6)selection.pictures.Clear();
    selection.pictures[url]=bmp;
   }
   frame.Child=null;frame.Background=new ImageBrush(bmp){Stretch=Stretch.Uniform};
   Action resize=()=>frame.Height=Math.Min(maxHeight,Math.Max(50,frame.ActualWidth*bmp.PixelHeight/bmp.PixelWidth));
   frame.SizeChanged+=(s,e)=>{if(e.WidthChanged)resize();};resize();frame.ToolTip=title;
   frame.Cursor=Cursors.Hand;frame.MouseLeftButtonUp+=(s,e)=>ModLink(url);Arrive(frame,0,5,0,160);
  }catch{frame.Height=36;frame.Child=Btn("external-link","View image",()=>ModLink(url),146,32,Clear);}
 }
 void ModChips(StackPanel panel,IEnumerable<string> labels){
  var wrap=Space(Put(panel,new WrapPanel()),6,10);
  foreach(var label in labels){
   var chip=Space(Put(wrap,Box(Word(label,label==opt.version?Accent:Ink,12),0,label==opt.version?Active:Raised,6)),0,5,0,5);
   chip.Padding=new Thickness(8,4,8,4);chip.BorderThickness=new Thickness();
  }
 }
 void ModSidebar(StackPanel side,ModSelection selection){
  side.Children.Clear();var p=selection.project;
  Put(side,Txt("Compatibility",17,true));
  Space(Put(side,Word("Minecraft Java Edition",Muted)),9,0);
  if(p==null){ModChips(side,new[]{opt.version});return;}
  var versions=p.games.Where(v=>releases.ContainsKey(v)).ToList();
  if(versions.Remove(opt.version))versions.Insert(0,opt.version);
  ModChips(side,(versions.Count==0?p.games.AsEnumerable():versions).Take(10));
  if(p.games.Length>10)Space(Put(side,Word(p.games.Length+" versions  ·  See Versions",Muted,12)),0,13);
  Put(side,Txt("Platforms",14,true));ModChips(side,p.loaders.Select(Friendly));
  Space(Put(side,Txt("Environments",14,true)),3,7);
  foreach(string env in new[]{"Client","Server"}){
   string support=env=="Client"?p.client:p.server;
   var row=Space(Put(side,new DockPanel()),2,6);
   Put(row,Icon(support=="unsupported"?"circle-x":"circle-check",15,support=="unsupported"?Muted:Green),Dock.Left,7);
   Put(row,Word(Friendly(support),Muted),Dock.Right);
   Put(row,Txt(env,13));
  }
  Space(Put(side,Rule(false)),10,12);
  Put(side,Word("Updated   "+p.updated,Muted));
  Space(Put(side,ModText("License   "+p.license,Muted)),6,12);
  Put(side,Btn("external-link","Open on Modrinth",()=>ModLink("https://modrinth.com/"+CurrentKind+"/"+p.id),172,34,Raised));
 }
 async void ModHistory(StackPanel list,ModSelection selection,Action redraw){
  var p=selection.project;int page=selection.page;
  bool changes=selection.tab=="Changelog";
  if(!changes){
   Put(list,Txt("Minecraft versions",16,true));ModChips(list,p.games);
   Space(Put(list,Rule(false)),4,12);
  }
  bool filtered=selection.onlyCurrent;
  var filter=Space(Put(list,Row()),0,11);
  Put(filter,Btn("layers","All releases",()=>{selection.page=0;selection.onlyCurrent=false;redraw();},126,32,filtered?Clear:Active),Dock.Left,6);
  Put(filter,Btn("filter",(CurrentKind=="mod"?"Fabric ":"Minecraft ")+opt.version,()=>{selection.page=0;selection.onlyCurrent=true;redraw();},150,32,filtered?Active:Clear));
  if(filtered&&selection.compatible==null){
   var loading=Put(list,Word("Checking compatible releases…",Muted));
   try{
    var matches=await Work("modcompatible",p.id);
    if(chosenMod!=selection)return;
    selection.compatible=matches.compatible;list.Children.Remove(loading);
   }catch(Exception ex){loading.Text=ex.Message;Put(list,Btn("refresh-cw","Retry",redraw,90,32,Raised));return;}
  }
  var ids=filtered?selection.compatible:p.versions;
  int cacheKey=filtered?-page-1:page;
  int pages=(ids.Length+11)/12;
  if(pages==0){Put(list,Word(filtered?"No compatible releases for "+opt.version+".":"No published releases.",Muted));return;}
  var pager=Space(Put(list,new DockPanel()),0,10);
  Put(pager,Btn("chevron-right","",()=>{selection.page++;redraw();},32,32,Raised,"Older releases"),Dock.Right).IsEnabled=page+1<pages;
  Put(pager,Btn("left","",()=>{selection.page--;redraw();},32,32,Raised,"Newer releases"),Dock.Right,6).IsEnabled=page>0;
  Put(pager,Txt("Releases   ·   "+(page+1)+" / "+pages,15,true));
  var rows=Put(list,new StackPanel());
  try{
   ModBuild[] builds;
   if(!selection.builds.TryGetValue(cacheKey,out builds)){
    Put(rows,Word("Loading releases…",Muted));
    var result=await Work("modreleases",p.id,string.Join(",",ids.Skip(page*12).Take(12)));
    if(chosenMod!=selection)return;
    builds=result.builds;selection.builds[cacheKey]=builds;rows.Children.Clear();
   }
   foreach(var v in builds){
    var item=new StackPanel();
    Space(Put(rows,Card(item,13,Raised)),0,9);
    var head=Put(item,new DockPanel());
    Put(head,Word(v.date,Muted,12),Dock.Right);
    var title=Put(head,Txt(v.title,15,true));title.ToolTip=v.title;
    bool matches=v.games.Contains(opt.version)&&(CurrentKind=="mod"?v.loaders.Contains("fabric"):CurrentKind!="datapack"||v.loaders.Contains("datapack"));
    Space(Put(item,ModText(string.Join(", ",v.loaders.Select(Friendly))+"   ·   "+string.Join(", ",v.games)+"   ·   "+Friendly(v.channel),matches?Green:Muted)),5,4);
    if(changes){
     if(v.notes=="")Put(item,Word("No changelog published.",Muted));
     else ModDocument(item,selection,v.notes,false);
    }else{
     var line=Put(item,new DockPanel());
     Put(line,Btn("external-link","Release",()=>ModLink("https://modrinth.com/"+CurrentKind+"/"+p.id+"/version/"+v.id),100,28,Clear),Dock.Right);
     Put(line,Word(v.number+"   ·   "+NiceNumber(v.downloads)+" downloads",Muted,12));
    }
   }
   Arrive(rows,0,7);
  }catch(Exception ex){rows.Children.Clear();Put(rows,ModText(ex.Message,Muted));Put(rows,Btn("refresh-cw","Retry",redraw,90,32,Raised));}
 }

 async void ModDetailPage(){
  var selection=chosenMod;var mod=selection.info;
  bool managed=mod.id!="";
  if(selection.jar!=null)ReadJarDetails(selection);
  var shell=Put(launchBody,new DockPanel());
  var header=new DockPanel();
  Space(Put(shell,Card(header,16),Dock.Top),0,Gap);
  var nav=Space(Put(header,new DockPanel(),Dock.Top),0,9);
  Put(nav,Btn("left",selection.origin=="Home"?"Home":installed?"Installed":"Discover",ModBack,112,28,Clear),Dock.Left);
  Put(nav,Word("Minecraft "+opt.version+"   ·   "+(opt.fabric?"Fabric":"Vanilla"),Muted,12),Dock.Right).HorizontalAlignment=HorizontalAlignment.Right;
  var content=Put(header,new DockPanel());
  var mark=Put(content,new Border{Width=72,Height=72},Dock.Left,16);
  Action icon=()=>{var image=ModImage(mod);image.Width=image.Height=72;image.Clip=new RectangleGeometry(new Rect(0,0,72,72),13,13);mark.Child=image;};
  icon();
  if(selection.jar==null){
   Put(content,Btn(PackButton(mod)=="Folder"?"folder":"download",PackButton(mod),()=>InstallMod(mod),117,38,Accent),Dock.Right).IsEnabled=!busy;
  }else{
   var badge=Put(content,Row(),Dock.Right);
   badge.VerticalAlignment=VerticalAlignment.Center;
   Put(badge,Icon("download",17,Green),Dock.Left,7);Put(badge,Word("Installed",Green));
  }
  var labels=Space(Put(content,new StackPanel{VerticalAlignment=VerticalAlignment.Center}),0,0,0,14);
  var title=Put(labels,Txt(mod.title,25,true));title.HorizontalAlignment=HorizontalAlignment.Left;
  var description=Space(Put(labels,ModText(mod.description==""?selection.localDescription:mod.description,Muted)),3,7);
  var stats=Put(labels,Row());
  Action metrics=()=>{
   stats.Children.Clear();
   if(mod.author!="")Put(stats,Word(mod.author,Muted,12),Dock.Left,18);
   if(mod.downloads>0||selection.project!=null){
    Put(stats,Icon("download",14,Accent),Dock.Left,6);
    Put(stats,Word(NiceNumber(mod.downloads)+" downloads",Ink,12),Dock.Left,18).ToolTip=mod.downloads.ToString("N0");
   }
   if(selection.project!=null){
    Put(stats,Icon("person",14,Accent),Dock.Left,6);
    Put(stats,Word(NiceNumber(selection.project.followers)+" followers",Ink,12)).ToolTip=selection.project.followers.ToString("N0");
   }
  };
  metrics();LiftMod(mark,selection.iconStart,.5);LiftMod(title,selection.titleStart,.56);
  selection.iconStart=selection.titleStart=null;
  var side=new StackPanel();var sideBox=Space(Put(shell,Card(Scroll(side),16),Dock.Right),0,0,Gap);
  sideBox.Width=246;
  var center=new DockPanel();var centerBox=Put(shell,Card(center,15));
  var tabs=Space(Put(center,Row(),Dock.Top),0,10);
  Space(Put(center,Rule(false),Dock.Top),0,10);
  var viewport=Put(center,Scroll(new StackPanel()));
  ModSidebar(side,selection);
  Arrive(sideBox,12,0,45);Arrive(centerBox,0,13,50);
  Action display=null;
  string failure=null;
  display=()=>{
   tabs.Children.Clear();
   var list=new StackPanel{Margin=new Thickness(1,0,4,8)};
   viewport.Content=list;viewport.ScrollToTop();
   var p=selection.project;
   foreach(var tab in new[]{"Preferences","Description","Gallery","Changelog","Versions"}){
    if(tab=="Preferences"&&selection.jar==null||tab!="Preferences"&&!managed||tab=="Gallery"&&(p==null||p.gallery.Length==0))continue;
    string name=tab;
    var button=Put(tabs,Btn("",name,()=>{if(selection.tab!=name){selection.tab=name;display();}},double.NaN,32,name==selection.tab?Active:Clear),Dock.Left,3);
    button.Padding=new Thickness(10,0,10,0);
   }
   if(selection.tab=="Preferences")ModPreferences(list,selection);
   else if(p==null){
    Put(list,ModText(failure??"Loading project from Modrinth…",Muted));
    if(failure!=null)Space(Put(list,Btn("refresh-cw","Retry",()=>LaunchView("Mod detail"),90,32,Raised)),12);
   }else if(selection.tab=="Description"){
    ModDocument(list,selection,string.IsNullOrWhiteSpace(p.body)?p.description:p.body,true);
   }else if(selection.tab=="Gallery"){
    var photo=p.gallery[selection.photo];var controls=Put(list,new DockPanel());
    Put(controls,Btn("chevron-right","",()=>{selection.photo++;display();},32,32,Raised,"Next image"),Dock.Right).IsEnabled=selection.photo+1<p.gallery.Length;
    Put(controls,Btn("left","",()=>{selection.photo--;display();},32,32,Raised,"Previous image"),Dock.Right,6).IsEnabled=selection.photo>0;
    Put(controls,Txt((selection.photo+1)+" / "+p.gallery.Length+"   "+photo.title,15,true));
    ModPicture(list,selection,photo.url,photo.title,420);Put(list,ModText(photo.description,Muted));
   }else ModHistory(list,selection,display);
   if(Motion)Reveal(list,0,7,0,160);
  };
  display();
  if(!managed)return;
  try{
   ModProjectInfo project;
   if(!modCache.TryGetValue(mod.id,out project)){
    project=(await Work("modproject",mod.id,mod.icon==""?"":"cached")).project;
    if(modCache.Count>=20)modCache.Clear();modCache[mod.id]=project;
   }
   if(chosenMod!=selection||shell.Parent!=launchBody)return;
   selection.project=project;title.Text=project.title;description.Text=project.description;
   mod.downloads=project.downloads;if(mod.icon==""){mod.icon=project.icon;icon();}
   metrics();ModSidebar(side,selection);display();
  }catch(Exception ex){
   if(chosenMod!=selection||shell.Parent!=launchBody)return;
   failure=ex.Message;Space(Put(side,ModText("Modrinth details unavailable.",Muted)),8);display();
  }
 }
}

