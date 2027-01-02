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
 // Intent only. Never navigate, select, save, or start a renderer from hover.
 void OnIntent(FrameworkElement target,Action prepare,int delay=110){
  int ticket=0;
  target.MouseLeave+=(s,e)=>ticket++;
  target.Unloaded+=(s,e)=>ticket++;
  target.MouseEnter+=async(s,e)=>{
   int current=++ticket;
   await Task.Delay(delay);
   if(current!=ticket||!target.IsVisible||!target.IsMouseOver||Mouse.LeftButton!=MouseButtonState.Released)return;
   try{prepare();}catch(Exception error){Debug.WriteLine(error.Message);}
  };
 }
 void WarmPage(string page){
  if(page==view)return;
  if(page=="Editor"){
   // Hidden participates in layout, but cannot take input or draw over the launcher.
   surface.Visibility=Visibility.Hidden;
  }else if(page=="Pack Studio"){
   if(studio==null||studio.version!=opt.version)Studio.PrepareIndex(this);
  }else if((page=="Home"||page=="Mods")&&landing==null){
   if(!installed)WarmResults(new BrowseRequest(this));
  }
 }
 sealed class BrowseRequest {
  public readonly string kind,category,side,query,sort,key;
  public readonly int offset,provider;
  public BrowseRequest(Slate owner,int next=-1,bool cf=false,string filter=null){
   bool switching=next>=0;
   int index=switching?next:owner.section;
   kind=kinds[index];
   provider=(switching?cf:owner.curse)?1:0;
   query=switching&&next!=owner.section?"":owner.queryMods;
   offset=switching||filter!=null?0:owner.offsetMods;
   category=switching?"":filter??owner.modCategory;
   side=switching?"":owner.modSide;
   sort=provider==1&&owner.modSort=="follows"?"relevance":owner.modSort;
   key=owner.opt.version+"|"+kind+(provider==1?"|cf|":"|mr|")+offset+"|"+category+"|"+side+"|"+(query==""&&sort=="relevance"?"downloads":sort)+"|"+query;
  }
 }
 DateTime nextSpeculation;
 bool AllowPrefetch(){
  if(busy||pendingProjects.Count+loadingMods.Count>=2||DateTime.UtcNow<nextSpeculation)return false;
  nextSpeculation=DateTime.UtcNow.AddMilliseconds(650);return true;
 }
 async void WarmResults(BrowseRequest request){
  if(request.kind=="mod"&&!FabricReady||request.provider==1&&string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("CURSEFORGE_API_KEY")))return;
  if(cached.ContainsKey(request.key)||loadingMods.ContainsKey(request.key)||DateTime.UtcNow<searchAllowed[request.provider]||!AllowPrefetch())return;
  try{await Results(request);}catch(Exception ex){Debug.WriteLine(ex.Message);}
 }
 Task<Answer> Results(BrowseRequest request){
  Task<Answer> job;
  if(!loadingMods.TryGetValue(request.key,out job)){
   job=SearchRemote(request);
   if(!job.IsCompleted)loadingMods[request.key]=job;
  }
  return job;
 }
 readonly Dictionary<string,Task<ModProjectInfo>> pendingProjects=new Dictionary<string,Task<ModProjectInfo>>();
 async void WarmProject(ModInfo mod){
  if(string.IsNullOrEmpty(mod.id)||mod.link!=""||modCache.ContainsKey(mod.id)||pendingProjects.ContainsKey(mod.id)||!AllowPrefetch())return;
  try{await ProjectInfoAsync(mod);}catch(Exception ex){Debug.WriteLine(ex.Message);}
 }
 async Task<ModProjectInfo> ProjectInfoAsync(ModInfo mod){
  Task<ModProjectInfo> job;
  if(pendingProjects.TryGetValue(mod.id,out job))return await job;
  job=ReadProjectAsync(mod);
  pendingProjects.Add(mod.id,job);
  try{return await job;}finally{pendingProjects.Remove(mod.id);}
 }
 async Task<ModProjectInfo> ReadProjectAsync(ModInfo mod){
  var p=(await Work("modproject",mod.id,mod.icon==""?"":"cached")).project;
  if(p==null)throw new InvalidDataException("This project is unavailable.");
  if(modCache.Count>=20)modCache.Remove(modCache.Keys.First());
  modCache[mod.id]=p;return p;
 }
 bool busy;
 Grid mainViews;
 Border launcherSurface;
 volatile System.Diagnostics.Process activeWorker;
 volatile bool canceled;
 bool cooperative,committing;
 void CancelRequest(){
  canceled=true;
  try{var task=activeWorker;if(task!=null&&!task.HasExited)task.Kill();}
  catch(InvalidOperationException){}
  catch(System.ComponentModel.Win32Exception){canceled=false;StatusNote("Could not cancel the current task.",true);}
 }
 string home,view="Home",feedback="",queryMods="";
 int offsetMods;
 DockPanel launchBody;
 TextBlock loginNotice;
 string loginMessage="",loginTint=Muted;
 bool signingIn;
 void LoginNote(string message,string tint){
  loginMessage=message;loginTint=tint;
  if(loginNotice!=null){loginNotice.Text=message;loginNotice.Foreground=B(tint);}
 }
 Dictionary<string,int[]> releases;
 class Account {public string id="",title="";}

 class LaunchOptions {
  public string version="1.21.1",client="",account="";
  public bool fabric=true,fullscreen=false;
  public int width=1280,height=720,ram=4096;
  public Dictionary<string,float[]> previewCameras=new Dictionary<string,float[]>();
  public int[] previewLight;
  public int canvasStyle;public bool clientHud=true;public int clientMenuRevision;public int lightRoom,blockFixture,entityFixture;
  public bool linearMods=false;
  public double nativePreviewWidth,textureWidth,inspectorWidth,colorHeight,folderWidth;
  public int thumbnailSize=1;
  public List<Account> accounts=new List<Account>();
  public List<object> marks=new List<object>();
 }
 class ModInfo:Account {public string number="";internal BitmapSource decoded;internal string decodedIcon;public string cover="",link="";public string author="",icon="",description="";public long downloads=0;}
 class Answer:Account {public long completed=0,totalBytes=0;public bool checkpoint=false,commit=false;public Dictionary<string,int> classIds=null;public int retrySeconds=0;public string[] compatible=null;public ModProjectInfo project=null;public ModBuild[] builds=new ModBuild[0];public string media="";public string diagnostic="",progress="",error="",digest="";public int pid=0,total=0;public ModInfo[] items=new ModInfo[0];}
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
  // Previous builds persisted a disabled default even when no choice was made.
  if(opt.clientMenuRevision<1){opt.clientHud=true;opt.clientMenuRevision=1;SaveLaunch();}
  if(BlockTest){opt.version=Environment.GetEnvironmentVariable("SLATE_TEST_VERSION")??"1.21.6";var lib=Path.Combine(Path.GetDirectoryName(data),"Minecraft","textures",opt.version+".zip");var dst=Path.Combine(home,"textures",opt.version+".zip");if(File.Exists(lib)&&!File.Exists(dst)){Directory.CreateDirectory(Path.GetDirectoryName(dst));File.Copy(lib,dst);}}if(!releases.ContainsKey(opt.version))opt.version="1.21.1";
  if(!FabricReady)opt.fabric=false;
  var area=SystemParameters.WorkArea;
  launcher=this;Title="Slate Launcher";
  MinWidth=Math.Min(860,area.Width);MinHeight=Math.Min(580,area.Height);
  Width=Math.Min(BlockTest||Environment.GetCommandLineArgs().Contains("--studio")?1340:1072,area.Width);Height=Math.Min(BlockTest||Environment.GetCommandLineArgs().Contains("--studio")?800:708,area.Height);
  Content=null;mainViews=new Grid();surface.Visibility=Visibility.Collapsed;
  Put(mainViews,surface);launcherSurface=Put(mainViews,new UI.SmoothBorder{Background=B("Canvas")});
  Content=mainViews;AttachNotices();
  StateChanged+=(s,e)=>launcherSurface.CornerRadius=backdrop.CornerRadius;
  launcher.Loaded+=(s,e)=>{runDiagnostics=Environment.GetCommandLineArgs().Contains("--diagnose-auth");LaunchView(runDiagnostics?"Accounts":BlockTest||Environment.GetCommandLineArgs().Contains("--studio")?"Pack Studio":"Home");if(launcherTest)TestLaunch();};
  return launcher;
 }
 void ShowLauncher(){if(launcher!=null){if(!busy)feedback="";Navigate("Home");}}
 void OpenEditor(){LaunchView("Editor");}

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
 // Launcher navigation shares the existing button template and motion timings.
 // The two screens share one viewport. Positions are fractions of the actual
 // viewport so resizing, including a DPI change, keeps the same reading point.
 sealed class Landing : Grid {
  public readonly DockPanel home=new DockPanel(),mods=new DockPanel();
  readonly TranslateTransform upper=new TranslateTransform(),lower=new TranslateTransform();
  readonly Slate owner;
  bool hasHome=true;
  public void SetHome(bool visible){
   hasHome=visible;
   if(!visible&&goal<1)Go(1);
   ArrangeSections();
  }
  public Action<double> Shade;
  public static readonly DependencyProperty ProgressProperty=DependencyProperty.Register("Progress",typeof(double),typeof(Landing),
   new PropertyMetadata(0.0,(d,e)=>((Landing)d).ArrangeSections()));
  public double Position{get{return (double)GetValue(ProgressProperty);}}
  readonly LinearGradientBrush feather=new LinearGradientBrush{MappingMode=BrushMappingMode.Absolute,StartPoint=new Point()};
  double goal;
  long last;
  public Landing(Slate host,bool atMods){
   feather.GradientStops.Add(new GradientStop(Colors.Transparent,0));
   feather.GradientStops.Add(new GradientStop(Colors.Black,.03));
   feather.GradientStops.Add(new GradientStop(Colors.Black,.97));
   feather.GradientStops.Add(new GradientStop(Colors.Transparent,1));
   owner=host;ClipToBounds=true;Background=Brushes.Transparent;
   Children.Add(home);Children.Add(mods);
   home.RenderTransform=upper;mods.RenderTransform=lower;
   SizeChanged+=(s,e)=>ArrangeSections();
   PreviewMouseWheel+=Wheel;
   PreviewMouseDown+=(s,e)=>{if(goal!=Position)Hold();};
   PreviewGotKeyboardFocus+=(s,e)=>{
    var node=e.NewFocus as DependencyObject;
    if(node==null||!(node is Visual))return;
    if(mods.IsAncestorOf(node)&&Position<.5)Go(1);
    else if(home.IsAncestorOf(node)&&Position>.5)Go(0);
   };
   SetValue(ProgressProperty,goal=atMods?1:0);
  }
  void ArrangeSections(){
   double t=Position,span=ActualHeight+16;
   upper.Y=-t*span;lower.Y=(1-t)*span;
   if(t<=0||t==1)OpacityMask=null;
   else{
    feather.EndPoint=new Point(0,ActualHeight);
    double fade=Math.Min(18,Math.Min(t,1-t)*span)/Math.Max(1,ActualHeight);
    feather.GradientStops[1].Offset=fade;feather.GradientStops[2].Offset=1-fade;
    OpacityMask=feather;
   }
   if(owner.landing!=this)return;
   if(Shade!=null)Shade(t);
   bool below=t>=.5;string section=below?"Mods":"Home";
   owner.launchBody=below?mods:home;
   if(owner.view==section)return;
   owner.view=section;
   var mark=below?owner.modsMark:owner.homeMark;
   if(owner.navHighlight!=null)owner.Glide(owner.navHighlight,OpacityProperty,0,SlateTokens.Navigation);
   owner.navHighlight=mark;
   if(mark!=null)owner.Glide(mark,OpacityProperty,.18,SlateTokens.Navigation);
  }
  void Hold(){
   goal=Position;SetValue(ProgressProperty,goal);BeginAnimation(ProgressProperty,null);
  }
  public void Go(double n){
   n=hasHome?Math.Max(0,Math.Min(1,n)):1;
   last=0;goal=n;owner.Glide(this,ProgressProperty,n,SlateTokens.Window);
  }
  void Wheel(object sender,MouseWheelEventArgs e){
   if(e.Handled||e.Delta==0||Keyboard.Modifiers!=ModifierKeys.None||SystemParameters.WheelScrollLines==0)return;
   bool down=e.Delta<0;
   // Preview precedes ScrollViewer's unconditional bubbling handler. Never
   // take a tick that its inner list can consume, even during a page glide.
   for(var p=e.OriginalSource as DependencyObject;p!=null&&p!=this&&p is Visual;p=VisualTreeHelper.GetParent(p)){
    var inner=p as ScrollViewer;
    if(inner!=null&&inner.ScrollableHeight>.5&&
      (down?inner.VerticalOffset<inner.ScrollableHeight-.5:inner.VerticalOffset>.5)){
     if(goal!=Position)Hold();
     return;
    }
   }
   e.Handled=true;
   Scroll(e.Delta,Stopwatch.GetTimestamp());
  }
  public void Scroll(int delta,long now){
   bool fine=Math.Abs(delta)<120||delta%120!=0;
   double here=Position;
   bool burst=last!=0&&(now-last)<Stopwatch.Frequency*.18;
   if(!burst||(goal-here)*delta>0)Hold();
   last=now;
   double page=Math.Max(1,ActualHeight+16);
   double from=goal*page;
   double step=fine?120:Math.Min(.20*page,Math.Max(.105*page,96));
   double travel=-delta/120.0*step;
   if(owner.Motion){
    if(fine){
     double edge=Math.Min(from,page-from);
     travel*=1+.22*Math.Max(0,1-edge/(page*.16));
    }else if(!burst&&(goal==0||goal==1&&delta>0))travel-=Math.Sign(delta)*page*.085;
   }
   double dest=Math.Max(hasHome?0:page,Math.Min(page,from+travel));
   if(owner.Motion&&!fine){
    if(from<page&&travel>0&&Math.Abs(dest-page)<page*.13)dest=page;
    if(travel<0&&dest<page*.13)dest=0;
   }
   double next=dest/page;
   goal=next;
   if(fine||!owner.Motion){SetValue(ProgressProperty,next);BeginAnimation(ProgressProperty,null);}
   else owner.Glide(this,ProgressProperty,next,burst?135:220);
  }
 }
 Landing landing;
 Border homeMark,modsMark;
 void Navigate(string target){
  if(landing!=null&&(target=="Home"||target=="Mods"))landing.Go(target=="Home"?0:1);
  else if(target!=view)LaunchView(target);
 }
 void LandingPage(bool entering,Grid shellRoot){
  var host=launchBody;
  var page=landing=Put(host,new Landing(this,view=="Mods"));
  launchBody=page.home;LaunchHome(entering&&view=="Home",shellRoot);
  launchBody=page.mods;ModsPage();
  launchBody=view=="Home"?page.home:page.mods;
 }

 Border navHighlight;
 Button accountTrigger;
 Popup accountPopup;
 Button NavButton(DockPanel bar,string glyph,string label,Action click,string hint,double width,bool right,bool selected,double gap){
  var b=Put(bar,Btn(glyph,label,click,width,SlateTokens.RowHeight,Clear,hint,16,"ControlText"),right?Dock.Right:Dock.Left,gap);
  ((UI.MotionButton)b).Quiet=selected&&label!="Home"&&label!="Mods";
  b.Padding=new Thickness(0);
  var body=(StackPanel)b.Content;b.Content=null;
  var grid=new Grid{Width=width,Height=SlateTokens.RowHeight};
  if(label!="")OnIntent(b,()=>WarmPage(label),65);
  bool sectionTab=label=="Home"||label=="Mods";
  if(selected||sectionTab){
   var mark=Put(grid,new Border{Background=B(Accent),Opacity=selected?.18:0,CornerRadius=new CornerRadius(8),IsHitTestVisible=false});
   if(selected)navHighlight=mark;
   if(label=="Home")homeMark=mark;else if(label=="Mods")modsMark=mark;
  }
  body.VerticalAlignment=VerticalAlignment.Center;body.HorizontalAlignment=HorizontalAlignment.Center;
  Put(grid,body);b.Content=grid;

  return b;
 }
 void LauncherNav(DockPanel bar,string target,Rect previous){
  HomeMark(bar,new TitleMark(false,false));
  NavButton(bar,"x","",launcher.Close,"Close launcher",32,true,false,0);
  bool maximized=WindowState==WindowState.Maximized;
  launcherMax=NavButton(bar,maximized?"restoreWindow":"square","",MaxLaunch,maximized?"Restore window":"Maximize",32,true,false,4);
  NavButton(bar,"minus","",()=>MinimizeFrame(launcher),"Minimize",32,true,false,4);
  accountTrigger=NavButton(bar,"","",AccountMenu,"Accounts",32,true,target=="Accounts",12);
  accountTrigger.PreviewMouseLeftButtonDown+=(s,e)=>{if(accountPopup!=null&&accountPopup.IsOpen){accountPopup.IsOpen=false;e.Handled=true;}};
  var face=Head(opt.accounts.Find(a=>a.id==opt.account),24);
  Put((Grid)accountTrigger.Content,face);
  var settingsTab=NavButton(bar,"settings","",()=>LaunchView("Settings"),"Game settings",32,true,target=="Settings",4);
  if(target!="Settings")OnIntent(settingsTab,WarmCovers,140);
  Button panels=null;
  panels=NavButton(bar,"panel-right","",()=>pagePanels.Show(panels,null),"Panels",32,true,false,4);
  foreach(var n in new[]{"Home","Mods","Pack Studio","Editor"}){
   string glyph=n=="Home"?"home":n=="Mods"?"box":n=="Pack Studio"?"paint-brush":"square-terminal";
   NavButton(bar,glyph,n,()=>Navigate(n),null,n=="Pack Studio"?116:80,false,n==target||target=="Mod detail"&&n=="Mods",4);
  }
  var mark=navHighlight;
  if(mark!=null&&Motion){
   mark.Loaded+=(s,e)=>{
    if(mark!=navHighlight)return;
    if(previous.IsEmpty){Animate(mark,OpacityProperty,0,.18,SlateTokens.Navigation);return;}
    var now=mark.TranslatePoint(new Point(mark.ActualWidth*.5,0),launcherSurface);
    double delta=previous.X+previous.Width*.5-now.X;
    if(Math.Abs(delta)<.5)return;
    var move=new TranslateTransform();var scale=new ScaleTransform();
    mark.RenderTransformOrigin=new Point(.5,.5);
    var group=new TransformGroup();group.Children.Add(scale);group.Children.Add(move);mark.RenderTransform=group;
    Animate(move,TranslateTransform.XProperty,delta,0,SlateTokens.Navigation);
    Animate(scale,ScaleTransform.ScaleXProperty,previous.Width/mark.ActualWidth,1,SlateTokens.Navigation);
   };
  }
 }
 readonly Dictionary<string,Task<BitmapSource>> skinJobs=new Dictionary<string,Task<BitmapSource>>();
 readonly Dictionary<string,DateTime> skinExpiry=new Dictionary<string,DateTime>();
 static byte[] SkinBytes(string url,int limit){
  var req=(System.Net.HttpWebRequest)System.Net.WebRequest.Create(url);
  req.Timeout=req.ReadWriteTimeout=6000;req.AllowAutoRedirect=false;req.UserAgent="Slate-Launcher/1.0";
  using(var res=(System.Net.HttpWebResponse)req.GetResponse()){
   if(res.StatusCode!=System.Net.HttpStatusCode.OK||res.ContentLength>limit)throw new InvalidDataException();
   using(var stream=res.GetResponseStream())using(var output=new MemoryStream()){
    var buf=new byte[4096];int n;
    while((n=stream.Read(buf,0,buf.Length))>0){if(output.Length+n>limit)throw new InvalidDataException();output.Write(buf,0,n);}
    return output.ToArray();
   }
  }
 }
 static BitmapSource SkinFace(byte[] png){
  using(var stream=new MemoryStream(png)){
   var frame=BitmapFrame.Create(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
   if(frame.PixelWidth!=64||(frame.PixelHeight!=64&&frame.PixelHeight!=32))throw new InvalidDataException();
   var skin=new FormatConvertedBitmap(frame,PixelFormats.Bgra32,null,0);
   var face=new byte[256];var hat=new byte[256];
   skin.CopyPixels(new Int32Rect(8,8,8,8),face,32,0);
   skin.CopyPixels(new Int32Rect(40,8,8,8),hat,32,0);
   // Old 64x32 skins sometimes have a fully opaque, unused overlay.
   bool legacy=frame.PixelHeight==32&&Enumerable.Range(0,64).All(i=>hat[i*4+3]==255);
   for(int i=0;i<256;i+=4){
    int a=legacy?0:hat[i+3];
    for(int j=i;j<i+3;j++)face[j]=(byte)((face[j]*(255-a)+hat[j]*a+127)/255);
    face[i+3]=255;
   }
   var bmp=BitmapSource.Create(8,8,96,96,PixelFormats.Bgra32,null,face,32);bmp.Freeze();return bmp;
  }
 }
 BitmapSource ResolveFace(string id){
  string cache=Path.Combine(home,"heads",id+".png");
  BitmapSource old=null;
  try{
   if(File.Exists(cache)&&new FileInfo(cache).Length<=262144){
    old=SkinFace(File.ReadAllBytes(cache));
    if(File.GetLastWriteTimeUtc(cache)>DateTime.UtcNow.AddMinutes(-30))return old;
   }
  }catch(Exception){}
  try{
   var json=Runner.Json();
   var data=json.Deserialize<Dictionary<string,object>>(Encoding.UTF8.GetString(SkinBytes("https://sessionserver.mojang.com/session/minecraft/profile/"+id,65536)));
   if(!String.Equals((string)data["id"],id,StringComparison.OrdinalIgnoreCase))return old;
   foreach(Dictionary<string,object> prop in (System.Collections.IEnumerable)data["properties"]){
    if((string)prop["name"]!="textures")continue;
    string value=Encoding.UTF8.GetString(Convert.FromBase64String((string)prop["value"]));
    var doc=json.Deserialize<Dictionary<string,object>>(value);
    var set=(Dictionary<string,object>)doc["textures"];
    if(!set.ContainsKey("SKIN"))return null;
    string link=(string)((Dictionary<string,object>)set["SKIN"])["url"];
    if(!Regex.IsMatch(link,@"^https?://textures\.minecraft\.net/texture/[a-fA-F0-9]{32,64}$"))return old;
    var bytes=SkinBytes("https://textures.minecraft.net/texture/"+link.Substring(link.LastIndexOf('/')+1),262144);
    var result=SkinFace(bytes);
    try{Directory.CreateDirectory(Path.GetDirectoryName(cache));File.WriteAllBytes(cache,bytes);}catch(IOException){}catch(UnauthorizedAccessException){}
    return result;
   }
  }catch(Exception){}
  return old;
 }
 async void LoadFace(Border frame,Image image,string id){
  if(id==null||!Regex.IsMatch(id,"^[A-Fa-f0-9]{32}$"))return;
  Task<BitmapSource> job;
  if(!skinJobs.TryGetValue(id,out job)||job.IsCompleted&&DateTime.UtcNow>=skinExpiry[id]){
   skinExpiry[id]=DateTime.UtcNow.AddMinutes(30);
   skinJobs[id]=job=Task.Run(()=>ResolveFace(id));
  }
  if(!job.IsCompleted)frame.Child=Ghost(Placeholder.Image);
  BitmapSource result=null;
  try{result=await job;}catch(Exception){skinJobs.Remove(id);}
  frame.Child=image;
  if(result!=null)image.Source=result;else skinExpiry[id]=DateTime.UtcNow.AddMinutes(1);
 }
 Border Head(Account account,int size){
  // An original neutral pixel avatar for Guest and unavailable profiles.
  var colors=new uint[]{0xff413858,0xff695a90,0xffb8a4ff,0xffebe6ff,0xff211e32};
  var pixels="0000000001111110011111101221222122222222234224322221122222111122".Select(c=>colors[c-'0']).ToArray();
  var image=new Image{Width=size,Height=size,SnapsToDevicePixels=true,IsHitTestVisible=false,Source=BitmapSource.Create(8,8,96,96,PixelFormats.Bgra32,null,pixels,32)};
  RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.NearestNeighbor);
  image.Clip=new RectangleGeometry(new Rect(0,0,size,size),4,4);
  var face=new Border{Child=image,Width=size,Height=size};
  if(account!=null)LoadFace(face,image,account.id);
  return face;
 }
 void SwitchPlayer(Account account){
  if(busy)return;
  opt.account=account.id;feedback=loginMessage="";SaveLaunch();LaunchView(view);
 }
 async void PendingAccount(DockPanel row,Border avatar,StackPanel name){
  Task<BitmapSource> job;
  if(!skinJobs.TryGetValue(opt.account,out job)||job.IsCompleted)return;
  var info=Put(row,Ghost(Placeholder.Account,34));name.Visibility=avatar.Visibility=Visibility.Collapsed;
  try{await job;}catch(Exception){}finally{row.Children.Remove(info);name.Visibility=avatar.Visibility=Visibility.Visible;}
 }
 void AccountMenu(){
  if(accountPopup!=null&&accountPopup.IsOpen){accountPopup.IsOpen=false;return;}
  var active=opt.accounts.Find(a=>a.id==opt.account);
  var list=new StackPanel{Width=212};
  var frame=Card(list,6,"Menu");frame.BorderBrush=B("MenuLine");
  var pop=accountPopup=new Popup{PlacementTarget=accountTrigger,Placement=PlacementMode.Bottom,
   VerticalOffset=7,HorizontalOffset=-189,AllowsTransparency=true,StaysOpen=false,Child=frame};
  var who=Put(list,new DockPanel{Margin=new Thickness(9,8,9,10)});
  var avatar=Put(who,Head(active,30),Dock.Left,10);
  var name=Put(who,new StackPanel());
  if(avatar.Child is Skeleton)PendingAccount(who,avatar,name);
  Put(name,Txt(Player,14,true));Put(name,Word(active==null?"Guest session":"Minecraft Java Edition",Muted,12));
  var choices=new StackPanel();
  foreach(var a in new[]{new Account{title="Guest"}}.Concat(opt.accounts)){
   if(a.id==opt.account)continue;
   var b=Put(choices,Btn("","",()=>{pop.IsOpen=false;SwitchPlayer(a);},212,34,Clear,"Switch to "+a.title));
   b.IsEnabled=!busy;b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
   var row=new DockPanel{Margin=new Thickness(10,0,10,0)};
   Put(row,Head(a,18),Dock.Left,10);Put(row,Txt(a.title,13));b.Content=row;
   System.Windows.Automation.AutomationProperties.SetName(b,"Switch to "+a.title);
  }
  if(choices.Children.Count>0)Put(list,Scroll(choices)).MaxHeight=170;
  var manage=Put(list,Btn(active==null?"plus":"settings",active==null?"Sign in with Microsoft":"Manage accounts",()=>{pop.IsOpen=false;LaunchView("Accounts");},212,34,Clear));
  manage.HorizontalContentAlignment=HorizontalAlignment.Left;manage.Padding=new Thickness(10,0,0,0);
  frame.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){pop.IsOpen=false;accountTrigger.Focus();e.Handled=true;}};
  PopupMotion(pop);pop.Opened+=(s,e)=>manage.Focus();pop.IsOpen=true;
 }
 void LaunchView(string target){
  if(target!="Mods"&&target!="Home")libraryEntries.Clear();
  stopArmed=false;
  browserGeneration++;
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
  browserWorkspace=null;landing=null;homeMark=modsMark=null;refreshPlay=null;
  DockWindows();
  if(accountPopup!=null){accountPopup.IsOpen=false;accountPopup=null;}
  Rect previous=Rect.Empty;
  if(navHighlight!=null&&navHighlight.IsVisible)
   previous=navHighlight.TransformToAncestor(launcherSurface).TransformBounds(new Rect(navHighlight.RenderSize));
  navHighlight=null;
  bool immersive=target=="Home"||target=="Mods"||target=="Mod detail";
  if(!immersive){homeArt=null;homeArtKey=null;sceneMask=null;projectArt=null;}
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
  launcherSurface.Child=shellRoot;launcherSurface.CornerRadius=backdrop.CornerRadius;
  int gap=Palette.Size("PanelGap");
  var bar=new DockPanel{Background=Brushes.Transparent,LastChildFill=false};
  bar.MouseLeftButtonDown+=(s,e)=>{if(e.ClickCount==2)MaxLaunch();else launcher.DragMove();};
  var header=Put(shell,Card(bar,0,"HeaderFill"),Dock.Top);header.Margin=new Thickness(0,0,0,gap);header.Height=55;header.Padding=new Thickness(16,0,7,0);
  if(immersive){
   header.Background=Brushes.Transparent;
   header.BorderThickness=new Thickness(0);
  }
  pagePanels=new PanelMenu(this,header);
  LauncherNav(bar,target,previous);
  launchBody=Put(shell,new DockPanel());
  if(view=="Mod detail"){
   var lens=new ScaleTransform(1,1,.5,.5);
   LauncherScene(shellRoot,null,lens,new ImageBrush(HomeArtwork(opt.version)){Stretch=Stretch.UniformToFill,RelativeTransform=lens});
  }
  if(view=="Home"||view=="Mods")LandingPage(entering,shellRoot);else if(view=="Mod detail")ModDetailPage();else if(view=="Accounts")AccountsPage();else if(view=="Pack Studio")StudioPage(entering);else SettingsPage();
  if(floating!=null&&floating.Count>0){
   var current=pagePanels;
   Dispatcher.BeginInvoke(new Action(()=>{if(pagePanels==current&&view==target)current.Restore(floating);}),System.Windows.Threading.DispatcherPriority.Loaded);
  }
  if(entering){
   if(changeHeader)Arrive(header,0,-7);
   if(landing==null&&view!="Mod detail"&&view!="Pack Studio")Arrive(launchBody,0,11,10);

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
  return coverCache[key]=ReadCover(key);
 }
 bool coversLoading;
 async void WarmCovers(){
  if(coversLoading)return;
  var keys=releases.Keys.Select(UpdateKey).Distinct().Where(k=>!coverCache.ContainsKey(k)).ToArray();
  if(keys.Length==0)return;
  coversLoading=true;
  try{
   var images=await Task.Run(()=>keys.ToDictionary(k=>k,k=>ReadCover(k)));
   foreach(var item in images)if(!coverCache.ContainsKey(item.Key))coverCache.Add(item.Key,item.Value);
  }catch(Exception error){Debug.WriteLine(error.Message);}
  finally{coversLoading=false;}
 }
 BitmapSource ReadCover(string key){
  foreach(string name in new[]{"update-"+key+".jpg","update-"+key+".png",key+".jpg",key+".png"}){
   var path=Path.Combine(RuntimeDir,"covers",name);
   if(!File.Exists(path))continue;
   try{
    using(var file=File.OpenRead(path)){
     var frame=new BitmapImage();frame.BeginInit();frame.CacheOption=BitmapCacheOption.OnLoad;
     frame.StreamSource=file;frame.DecodePixelWidth=key=="fabric"?48:360;frame.EndInit();frame.Freeze();
     return frame;
    }
   }catch(IOException){}catch(FileFormatException){}catch(NotSupportedException){}
  }
  return null;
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
  OnIntent(b,WarmCovers);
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
  popup.Opened+=(s,e)=>PickerZoom((FrameworkElement)popup.Child,.965,SlateTokens.Dropdown);
 }
 void PickerZoom(FrameworkElement item,double start,int length){
  if(!Motion)return;
  var scale=new ScaleTransform();
  item.RenderTransformOrigin=new Point(.5,.5);item.RenderTransform=scale;
  Animate(scale,ScaleTransform.ScaleXProperty,start,1,length);
  Animate(scale,ScaleTransform.ScaleYProperty,start,1,length);
  Animate(item,OpacityProperty,.52,1,length);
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
   opt.version=pending;opt.fabric=FabricReady&&fabric;offsetMods=0;feedback="";SaveLaunch();LaunchView(view);Arrive(launchBody,0,7,0,SlateTokens.Selection);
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
   Arrive(heading,12*direction,0,0,SlateTokens.Selection);
   Arrive(scroll,22*direction,0,0,SlateTokens.Selection);
  };
  Button selectedTile=null;
  Action<string> select=v=>{
   pending=v;refresh();var offset=scroll.VerticalOffset;
   fill();scroll.ScrollToVerticalOffset(offset);
   if(selectedTile!=null)PickerZoom((Border)selectedTile.Tag,.55,SlateTokens.Selection);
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
  fill();pop.Opened+=(s,e)=>{PickerZoom((FrameworkElement)pop.Child,.965,SlateTokens.Dropdown);panel.Focus();};pop.IsOpen=true;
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
 // Home and the library share the same photo. Only the mask and project overlay change.
 LinearGradientBrush sceneMask;
 Border projectArt;
 void FadeScene(LinearGradientBrush mask,Point start,Point end,bool animate){
  var previousStart=mask.StartPoint;var previousEnd=mask.EndPoint;
  mask.BeginAnimation(LinearGradientBrush.StartPointProperty,null);
  mask.BeginAnimation(LinearGradientBrush.EndPointProperty,null);
  mask.StartPoint=start;mask.EndPoint=end;
  if(!animate||!Motion)return;
  var ease=new System.Windows.Media.Animation.CubicEase{EasingMode=System.Windows.Media.Animation.EasingMode.EaseInOut};
  Action<DependencyProperty,Point,Point> move=(property,from,to)=>{
   if(from!=to)mask.BeginAnimation(property,new System.Windows.Media.Animation.PointAnimation(from,to,TimeSpan.FromMilliseconds(SlateTokens.Backdrop)){
    EasingFunction=ease,FillBehavior=System.Windows.Media.Animation.FillBehavior.Stop});
  };
  move(LinearGradientBrush.StartPointProperty,previousStart,start);
  move(LinearGradientBrush.EndPointProperty,previousEnd,end);
 }
 void ProjectLayer(Grid scene){
  if(projectArt!=null){
   var parent=projectArt.Parent as Panel;if(parent!=null)parent.Children.Remove(projectArt);
   Put(scene,projectArt);
   if(view!="Mod detail")Glide(projectArt,OpacityProperty,0,SlateTokens.Backdrop);
  }
  if(view=="Mod detail"){
   if(projectArt==null){
    projectArt=HomeLayer(scene,null);projectArt.Opacity=0;
    // Centre the image in the exposed portion and feather it even on a quick return to Home.
    projectArt.VerticalAlignment=VerticalAlignment.Top;projectArt.Height=282;
    projectArt.OpacityMask=new LinearGradientBrush(Colors.Black,Colors.Transparent,90){
     StartPoint=new Point(0,.75),EndPoint=new Point(0,1)};
   }
   var layer=projectArt;
   var selection=chosenMod;
   scene.Loaded+=(s,e)=>ProjectBackdrop(selection,layer);
  }
 }
 async void ProjectBackdrop(ModSelection selection,Border layer){
  if(layer==null||layer!=projectArt||selection!=chosenMod||!layer.IsLoaded)return;
  var gallery=selection.project==null?new ModPhoto[0]:selection.project.gallery;
  var candidates=new[]{selection.info.cover}.Concat(gallery.Select(p=>p.url)).Where(u=>!String.IsNullOrWhiteSpace(u)).Distinct().Take(3);
  foreach(string url in candidates){
   if(selection.artReady||!selection.requested.Add(url))continue;
   var image=await BannerSource(layer,url,true);
   if(layer!=projectArt||chosenMod!=selection||!layer.IsLoaded||selection.artReady)return;
   if(image==null)continue;
   selection.artReady=true;
   layer.Background=new ImageBrush(image){Stretch=Stretch.UniformToFill,AlignmentY=AlignmentY.Center};
   Glide(layer,OpacityProperty,1,SlateTokens.Backdrop);
   return;
  }
 }

 Grid homeArt;
 string homeArtKey;
 Border HomeLayer(Panel scene,Brush brush){
  var layer=Put(scene,new Border{Background=brush,IsHitTestVisible=false});
  layer.SetBinding(Border.CornerRadiusProperty,new System.Windows.Data.Binding("CornerRadius"){Source=launcherSurface});
  return layer;
 }
 void LauncherScene(Grid root,Border hero,ScaleTransform lens,ImageBrush image){
  var scene=Put(root,new Grid{IsHitTestVisible=false,ClipToBounds=true});
  Panel.SetZIndex(scene,-1);
  // Keep an in-flight dissolve intact when Home refreshes or another version is chosen.
  if(homeArt==null)homeArt=new Grid();
  var parent=homeArt.Parent as Panel;
  if(parent!=null)parent.Children.Remove(homeArt);
  Put(scene,homeArt);
  string key=SunsetRelease(opt.version)?"sunset":UpdateKey(opt.version);
  bool reuse=homeArt.Children.Count>0&&homeArtKey==key;
  bool transition=Motion&&homeArt.Children.Count>0&&!reuse;
  homeArtKey=key;
  var art=homeArt;
  if(reuse){
   var current=(ImageBrush)((Border)art.Children[art.Children.Count-1]).Background;
   current.RelativeTransform=lens;
  }else{
  if(!transition)art.Children.Clear();
  var photo=HomeLayer(art,image);
  RenderOptions.SetBitmapScalingMode(photo,key=="sunset"?BitmapScalingMode.NearestNeighbor:BitmapScalingMode.Linear);
  if(key=="sunset"){
   // Keep the sun in the right third even when a tall window crops the panorama.
   image.ViewboxUnits=BrushMappingMode.RelativeToBoundingBox;
   photo.SizeChanged+=(s,e)=>{
    if(photo.ActualWidth<=0||photo.ActualHeight<=0)return;
    double span=Math.Min(1,photo.ActualWidth*image.ImageSource.Height/(photo.ActualHeight*image.ImageSource.Width));
    image.Viewbox=new Rect(.68*(1-span),0,span,1);
   };
  }
  if(transition){
   var fade=new System.Windows.Media.Animation.DoubleAnimation(0,1,TimeSpan.FromMilliseconds(SlateTokens.Backdrop)){
    EasingFunction=new System.Windows.Media.Animation.CubicEase{EasingMode=System.Windows.Media.Animation.EasingMode.EaseInOut},
    FillBehavior=System.Windows.Media.Animation.FillBehavior.Stop};
   fade.Completed+=(s,e)=>{
    int index=art.Children.IndexOf(photo);
    if(index>0)art.Children.RemoveRange(0,index);
   };
   photo.BeginAnimation(UIElement.OpacityProperty,fade);
  }
  }
  ProjectLayer(scene);

  var side=new LinearGradientBrush{EndPoint=new Point(1,0)};
  side.GradientStops.Add(new GradientStop(Color.FromArgb(201,9,9,18),0));
  side.GradientStops.Add(new GradientStop(Color.FromArgb(136,9,9,18),.30));
  side.GradientStops.Add(new GradientStop(Color.FromArgb(0,9,9,18),.77));
  HomeLayer(scene,side);
  var top=new LinearGradientBrush{MappingMode=BrushMappingMode.Absolute,EndPoint=new Point(0,149)};
  top.GradientStops.Add(new GradientStop(Color.FromArgb(213,7,7,14),0));
  top.GradientStops.Add(new GradientStop(Color.FromArgb(155,7,7,14),.34));
  top.GradientStops.Add(new GradientStop(Color.FromArgb(0,7,7,14),1));
  HomeLayer(scene,top);
  var ground=HomeLayer(scene,B("Canvas"));
  bool continuing=sceneMask!=null;
  if(!continuing){
   sceneMask=new LinearGradientBrush{MappingMode=BrushMappingMode.Absolute};
   sceneMask.GradientStops.Add(new GradientStop(Colors.Transparent,0));
   sceneMask.GradientStops.Add(new GradientStop(Color.FromArgb(55,0,0,0),.38));
   sceneMask.GradientStops.Add(new GradientStop(Color.FromArgb(224,0,0,0),.74));
   sceneMask.GradientStops.Add(new GradientStop(Colors.Black,1));
  }
  var mask=sceneMask;
  ground.OpacityMask=mask;
  if(hero==null){
   bool detail=view=="Mod detail";
   FadeScene(mask,new Point(0,detail?4:-19),new Point(0,detail?255:229),continuing);
   return;
  }
  bool firstFit=true;
  var body=launchBody;var page=landing;
  Action fit=()=>{
   double edge=scene.ActualHeight-body.ActualHeight-9+(hero.Visibility==Visibility.Visible&&hero.Parent==body.Children[0]?hero.ActualHeight:0);
   double depth=Math.Max(125,Math.Min(300,edge*.58));
   if(page!=landing||!scene.IsLoaded||scene.ActualHeight<1)return;
   var start=new Point(0,Math.Max(0,edge-depth));var end=new Point(0,Math.Max(122,edge+depth*.33));
   page.Shade=t=>{
    double mix=t*t*(3-2*t);
    FadeScene(mask,new Point(0,start.Y+(-19-start.Y)*mix),new Point(0,end.Y+(229-end.Y)*mix),firstFit&&continuing);
   };
   page.Shade(page.Position);
   firstFit=false;
  };
  scene.SizeChanged+=(s,e)=>fit();body.SizeChanged+=(s,e)=>fit();
  hero.SizeChanged+=(s,e)=>fit();hero.IsVisibleChanged+=(s,e)=>fit();
  scene.Loaded+=(s,e)=>fit();hero.Loaded+=(s,e)=>fit();
 }
 void GameBanner(Border hero,Grid root){
  bool dusk=SunsetRelease(opt.version);
  var lens=new ScaleTransform(1,1,.5,.5);
  var image=new ImageBrush(HomeArtwork(opt.version)){Stretch=Stretch.UniformToFill,RelativeTransform=lens};
  LauncherScene(root,hero,lens,image);
  hero.Background=Brushes.Transparent;
  var shade=new LinearGradientBrush{EndPoint=new Point(1,0)};
  shade.GradientStops.Add(new GradientStop(Color.FromArgb(dusk?(byte)60:(byte)221,10,10,21),0));
  shade.GradientStops.Add(new GradientStop(Color.FromArgb(dusk?(byte)28:(byte)151,10,10,21),.31));
  shade.GradientStops.Add(new GradientStop(Color.FromArgb(0,10,10,21),.78));
  var layer=new Grid();hero.Child=layer;
  var detachedShade=Put(layer,new Border{Background=shade,CornerRadius=hero.CornerRadius,IsHitTestVisible=false,Visibility=Visibility.Collapsed});
  hero.Loaded+=(s,e)=>{
   bool detached=Window.GetWindow(hero)!=launcher;
   if(detached){
    var local=image.CloneCurrentValue();local.Viewbox=new Rect(0,0,1,1);local.RelativeTransform=lens;hero.Background=local;
   }else hero.Background=Brushes.Transparent;
   detachedShade.Visibility=detached?Visibility.Visible:Visibility.Collapsed;
  };
  var change=Put(layer,Btn("","",()=>Versions(null),double.NaN,double.NaN,Clear,"Change version and mod loader"));
  OnIntent(change,WarmCovers,160);
  ((UI.MotionButton)change).Quiet=true;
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
  Put(tag,PlatformIcon(TargetPlatform.Java,20),Dock.Left,8);
  Put(tag,Txt("MINECRAFT   /   JAVA EDITION",13,true)).Foreground=B("EFECFF");
  var title=Space(Put(left,Txt(dusk?"Minecraft":UpdateTitle(UpdateKey(opt.version)),42,true)),1,15);
  title.Foreground=Brushes.White;title.IsHitTestVisible=false;
  PlayControl(left);
 }
 // The glyph only subscribes to the frame clock while moving and visible.
 enum PlayPhase { Ready, Loading, Running, Stop, Closing }
 sealed class PlayGlyph:FrameworkElement {
  readonly Pen pen;
  readonly bool animate;
  readonly Stopwatch clock=Stopwatch.StartNew();
  readonly Point[] points=new Point[50],start=new Point[50];
  PlayPhase phase;
  double since;
  bool hooked;
  public PlayGlyph(Brush ink,bool motion){
   Width=Height=24;animate=motion;
   pen=new Pen(ink,2){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
   IsVisibleChanged+=(s,e)=>Listen(IsVisible);
   Unloaded+=(s,e)=>Listen(false);
   since=-1;Sample(0);
  }
  void Listen(bool on){
   if(on==hooked)return;
   hooked=on;
   if(on)CompositionTarget.Rendering+=Frame;else CompositionTarget.Rendering-=Frame;
  }
  public void Set(PlayPhase next){
   if(phase==next)return;
   Array.Copy(points,start,points.Length);
   phase=next;since=clock.Elapsed.TotalSeconds;
   Listen(IsVisible);InvalidateVisual();
  }
  void Frame(object sender,EventArgs e){InvalidateVisual();}
  static Point Mix(Point a,Point b,double t){return a+(b-a)*t;}
  void Sample(double elapsed){
   double t=animate?Math.Min(1,elapsed/.22):1;
   t=1-Math.Pow(1-t,3);
   double time=animate?elapsed:0;
   for(int i=0;i<50;i++){
    int half=i/25;
    double u=(i%25)/24.0, f=(half+u)*.5;
    Point target;
    if(phase==PlayPhase.Running){
     double wave=Math.Sin(f*5*Math.PI-time*9)*Math.Pow(Math.Sin(Math.PI*f),2);
     target=new Point(1+22*f,12+wave*8);
    }else if(phase==PlayPhase.Stop){
     target=new Point(5+14*u,half==0?5+14*u:19-14*u);
    }else if(phase==PlayPhase.Loading||phase==PlayPhase.Closing){
     double angle=f*5.26+time*6.5;
     target=new Point(12+9*Math.Cos(angle),12+9*Math.Sin(angle));
    }else{
     var a=new Point(21,12);var b=new Point(6,21);var c=new Point(6,3);
     target=f<1.0/3?Mix(a,b,f*3):f<2.0/3?Mix(b,c,f*3-1):Mix(c,a,f*3-2);
    }
    points[i]=Mix(start[i],target,t);
   }
   if(t>=1&&(!animate||phase==PlayPhase.Ready||phase==PlayPhase.Stop))Listen(false);
  }
  protected override void OnRender(DrawingContext dc){
   Sample(clock.Elapsed.TotalSeconds-since);
   bool solid=phase==PlayPhase.Ready&&Palette.Size("FilledIcons")==1;
   var shape=new StreamGeometry();
   using(var path=shape.Open()){
    if(solid)path.BeginFigure(points[0],true,true);
    for(int i=solid?1:0;i<points.Length;i++){
     if(!solid&&i%25==0)path.BeginFigure(points[i],false,false);else path.LineTo(points[i],true,true);
    }
   }
   shape.Freeze();dc.DrawGeometry(solid?pen.Brush:null,pen,shape);
  }
 }
 bool preparingGame,stopArmed,closingGame;
 Action refreshPlay;
 void UpdatePlay(){if(refreshPlay!=null)refreshPlay();}
 void PlayControl(StackPanel left){
  var play=Put(Put(left,Row()),Btn("","",PlayGame,272,56,Accent));
  ((UI.MotionButton)play).VectorCorners=true;
  play.HorizontalAlignment=HorizontalAlignment.Left;
  var zoom=new ScaleTransform();play.RenderTransform=zoom;
  Action<double> resize=n=>{
   Glide(zoom,ScaleTransform.ScaleXProperty,n,SlateTokens.Hover);
   Glide(zoom,ScaleTransform.ScaleYProperty,n,SlateTokens.Hover);
  };
  play.MouseEnter+=(s,e)=>resize(1.06);
  play.MouseLeave+=(s,e)=>{resize(1);if(stopArmed){stopArmed=false;UpdatePlay();}};
  play.LostKeyboardFocus+=(s,e)=>{if(stopArmed){stopArmed=false;UpdatePlay();}};
  var body=Row();play.Content=body;
  var glyph=Put(body,new PlayGlyph(B("AccentInk"),Motion),Dock.Left,12);
  var label=Put(body,Txt("",18,true));label.Foreground=B("AccentInk");
  var meta=Put(body,Row());
  Put(meta,new Border{Width=1,Height=20,Margin=new Thickness(16,0,12,0),Background=B("AccentInk"),Opacity=.26});
  string loader=opt.fabric?"Fabric":"Vanilla";
  Put(meta,ReleaseMark(loader),Dock.Left,8);
  Put(meta,Txt(loader,14,true)).Foreground=B("AccentInk");
  Action update=()=>{
   var phase=preparingGame?(canceled?PlayPhase.Closing:stopArmed?PlayPhase.Stop:PlayPhase.Loading):game==null?PlayPhase.Ready:
    closingGame?PlayPhase.Closing:stopArmed?PlayPhase.Stop:PlayPhase.Running;
   glyph.Set(phase);glyph.InvalidateVisual();
   label.Text=phase==PlayPhase.Ready?"Play "+opt.version:phase==PlayPhase.Loading?"Launching…":
    phase==PlayPhase.Closing?(preparingGame?"Canceling…":"Stopping…"):
    phase==PlayPhase.Stop?(preparingGame?"Cancel":"Stop"):"Running";
   meta.Visibility=phase==PlayPhase.Ready?Visibility.Visible:Visibility.Collapsed;
   play.Background=B(phase==PlayPhase.Stop?Red:Accent);
   play.ToolTip=phase==PlayPhase.Loading?"Show cancel control":phase==PlayPhase.Running?"Show stop control":null;
   System.Windows.Automation.AutomationProperties.SetName(play,label.Text+(phase==PlayPhase.Ready?" "+loader:play.ToolTip==null?"":" "+play.ToolTip));
  };
  refreshPlay=update;
  play.Unloaded+=(s,e)=>{if(refreshPlay==update)refreshPlay=null;};
  play.Loaded+=(s,e)=>{refreshPlay=update;update();};
  update();
 }
 void LaunchHome(bool entering,Grid root){
  var grid=Put(launchBody,new DockPanel());
  var hero=Put(grid,new Border{CornerRadius=new CornerRadius(Palette.Size("PanelRadius"))},Dock.Top);
  GameBanner(hero,root);
  HomePanels(grid,hero);
  if(entering)Arrive(hero,0,10);
 }
 Grid InteractiveSurface(double radius=8){
  var row=new Grid{Background=Brushes.Transparent};
  var fill=Put(row,new Border{CornerRadius=new CornerRadius(radius),Background=B(Ink),Opacity=0,IsHitTestVisible=false});
  Panel.SetZIndex(fill,1);
  row.MouseEnter+=(s,e)=>Glide(fill,OpacityProperty,.052,SlateTokens.Hover);
  row.MouseLeave+=(s,e)=>Glide(fill,OpacityProperty,0,SlateTokens.Hover);
  return row;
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

 async Task<Answer> Work(string op,string id="",string digest="",BrowseRequest browse=null,string[] projects=null){
  bool transfer=op=="install"||op=="packdownload";
  bool tracked=op!="search"&&op!="textures"&&!op.StartsWith("mod")&&op!="launch";
  var ticket=tracked?operationNotice:null;
  if(ticket!=null)cooperative=transfer;
  bool needsProviderKey=op=="search"&&browse!=null&&browse.provider==1;
  var request=Runner.Json().Serialize(new{
   action=op,interactiveTransfer=transfer,root=home,opt.client,opt.account,version=op=="native"?digest:opt.version,
   opt.fabric,opt.clientHud,opt.ram,opt.fullscreen,opt.width,opt.height,id,digest,projects,
   query=browse==null?queryMods:browse.query,offset=browse==null?offsetMods:browse.offset,
   category=browse==null?modCategory:browse.category,side=browse==null?modSide:browse.side,
   sort=browse==null?modSort:browse.sort,kind=browse==null?CurrentKind:browse.kind,
   curse=browse==null?curse:browse.provider==1,
   classIds=needsProviderKey&&DateTime.UtcNow<classExpiry?classIds:null});
  return await Task.Run(()=>{
   var psi=new ProcessStartInfo(Path.Combine(RuntimeDir,"python.exe"),"-B -I slate.py"){WorkingDirectory=RuntimeDir,CreateNoWindow=true,UseShellExecute=false,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8};
   if(!needsProviderKey)psi.EnvironmentVariables.Remove("CURSEFORGE_API_KEY");
   bool bounded=op=="search"||op=="textures"||op.StartsWith("mod");
   bool expired=false;
   using(var worker=Process.Start(psi))
   using(var limit=bounded?new System.Threading.Timer(_=>{
    try{if(!worker.HasExited){expired=true;worker.Kill();}}
    catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
   },null,op=="textures"?180000:45000,System.Threading.Timeout.Infinite):null){
    if(op!="search"&&op!="textures"&&!op.StartsWith("mod")){
     activeWorker=worker;
     if(canceled){worker.Kill();throw new OperationCanceledException();}
    }
    var error=worker.StandardError.ReadToEndAsync();
    var bytes=Encoding.UTF8.GetBytes(request+"\n");worker.StandardInput.BaseStream.Write(bytes,0,bytes.Length);worker.StandardInput.BaseStream.Flush();if(!transfer)worker.StandardInput.Close();
    Answer answer=null;string s;
    while((s=worker.StandardOutput.ReadLine())!=null){
     if(!s.StartsWith("{"))continue;
     var result=Runner.Json().Deserialize<Answer>(s);
     if(!string.IsNullOrEmpty(result.diagnostic))Dispatcher.Invoke(new Action(()=>ShowAuthReport(result.diagnostic)));
     else if(!string.IsNullOrEmpty(result.progress)){
      if(result.checkpoint&&transfer){
       bool proceed=Dispatcher.Invoke(new Func<bool>(()=>{
        if(canceled||ticket==null||ticket!=operationNotice)return false;
        if(result.commit){committing=true;ticket.Set(result.progress,NoticeState.Working);}
        else ticket.Progress(result.progress,result.completed,result.totalBytes);
        return true;
       }));
       byte[] reply=Encoding.ASCII.GetBytes(proceed?"yes\n":"no\n");
       worker.StandardInput.BaseStream.Write(reply,0,reply.Length);worker.StandardInput.BaseStream.Flush();
      }else if(ticket!=null)Dispatcher.BeginInvoke(new Action(()=>{
       if(ticket!=operationNotice||canceled)return;
       ticket.Progress(result.progress,result.completed,result.totalBytes);
       if(signingIn)LoginNote(result.progress,Ink);
      }));
     }
     else answer=result;
    }
    worker.WaitForExit();
    if(expired)throw new TimeoutException("Request timed out. Check your connection and retry.");
    if(answer==null||worker.ExitCode!=0)throw new Exception("Launcher service failed. Keep the runtime folder beside Slate.exe.");
    if(answer.retrySeconds>0&&op=="search")return answer;
    if(!string.IsNullOrEmpty(answer.error))throw new Exception(answer.error);
    return answer;
   }
  });
 }
 void OperationStep(string text,bool cancel=true){
  var n=operationNotice;
  if(n==null)return;
  if(!cancel){n.Set(text,NoticeState.Working);return;}
  n.Set(text,NoticeState.Working,"Cancel",()=>{
   if(n!=operationNotice||committing||canceled)return;
   n.Set("Canceling…",NoticeState.Working);
   if(cooperative)canceled=true;else CancelRequest();
  });
 }
 async void Operation(Func<Task<string>> action,string note,string title="Minecraft",Action retry=null){
  if(busy){StatusNote("A launcher task is in progress.");return;}
  busy=true;canceled=cooperative=committing=false;
  var n=operationNotice=new Bulletin(this,title);
  OperationStep(note);
  if(signingIn)LoginNote(note,Ink);
  try{
   string result=await action();
   feedback=result;
   if(result.EndsWith(" canceled."))n.Set(result,NoticeState.Info);
   else n.Set(result,NoticeState.Success);
   if(signingIn)LoginNote(result,Green);
  }catch(Exception ex){
   feedback=canceled?"Action canceled.":ex.Message;
   if(canceled)n.Set(feedback,NoticeState.Info);
   else if(retry==null)n.Set(feedback,NoticeState.Error);
   else n.Set(feedback,NoticeState.Error,"Retry",()=>{
    if(busy){StatusNote("Wait for the current task to finish.");return;}
    n.Dismiss();retry();
   });
   if(signingIn)LoginNote(feedback,Sun);
  }finally{
   operationNotice=null;activeWorker=null;busy=signingIn=cooperative=committing=false;SaveLaunch();
   if(view!="Editor"&&view!="Pack Studio")LaunchView(view);
  }
 }
 Process game;
 static bool ClientSupported(LaunchOptions settings){return settings.fabric&&settings.version=="1.21.6";}
 void WatchGame(){
  var started=game;
  // Python owns the child process. Retain a handle before Java exits so
  // the exit code survives removal of the PID from the process table.
  try{var handle=started.Handle;}
  catch(InvalidOperationException){}
  catch(System.ComponentModel.Win32Exception){}
  var monitor=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
  monitor.Tick+=(sender,args)=>{
   if(!started.HasExited)return;
   monitor.Stop();
   if(game==started){
    game=null;stopArmed=closingGame=false;UpdatePlay();
    int? code=null;
    try{code=started.ExitCode;}
    catch(InvalidOperationException){}
    catch(System.ComponentModel.Win32Exception){}
    StatusNote(!code.HasValue||code==0?"Minecraft closed.":"Minecraft stopped with exit code "+code+". Check logs/latest.log in the game folder.",code.HasValue&&code!=0);
   }
   started.Dispose();
  };
  monitor.Start();
 }
 async void PlayGame(){
  if(preparingGame){
   if(canceled)return;
   if(!stopArmed){stopArmed=true;UpdatePlay();return;}
   stopArmed=false;
   CancelRequest();UpdatePlay();return;
  }
  if(game!=null){
   if(game.HasExited||closingGame)return;
   if(!stopArmed){stopArmed=true;UpdatePlay();return;}
   stopArmed=false;
   var running=game;
   try{
    running.Refresh();
    if(!running.CloseMainWindow()){StatusNote("Minecraft has no available window yet. Try again shortly.");return;}
    closingGame=true;UpdatePlay();
    await Task.Delay(10000);
    if(game==running&&!running.HasExited){
     closingGame=false;StatusNote("Minecraft is still running. Check its window before trying again.");
    }
   }catch(InvalidOperationException){StatusNote("Minecraft is closing or its window is unavailable.");}
   catch(System.ComponentModel.Win32Exception){StatusNote("Could not close Minecraft. Use Quit Game in its window.");}
   finally{UpdatePlay();}
   return;
  }
  if(busy){StatusNote("A launcher task is in progress.");return;}
  if(!opt.accounts.Any(a=>a.id==opt.account)){StatusNote("Sign in with Minecraft Java access to play. Guest tools are available without signing in.");LaunchView("Accounts");return;}
  stopArmed=false;busy=preparingGame=true;canceled=false;feedback="";UpdatePlay();
  string problem=null;
  try{
   var result=await Work("launch");
   game=Process.GetProcessById(result.pid);WatchGame();
  }catch(Exception ex){problem=canceled?"Launch canceled.":ex.Message;}
  finally{
   activeWorker=null;stopArmed=false;busy=preparingGame=false;UpdatePlay();
   SaveLaunch();
   if(view!="Home")LaunchView(view);
   if(problem!=null)StatusNote(problem,!canceled);
  }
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
  if(section==0||chosenMod!=null&&chosenMod.origin=="Home")return "Install";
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
 void LibraryHighlight(Button button,bool on){
  ((UI.MotionButton)button).VectorCorners=true;
  if(!on)return;
  ((UI.MotionButton)button).Quiet=true;
  var color=Palette.Get(Accent).Color;color.A=46;
  button.Background=new SolidColorBrush(color);
 }
 Button LibraryTab(string glyph,string label,bool selected,Action activate){
  var button=Btn(glyph,label,activate,double.NaN,SlateTokens.RowHeight,Clear);
  button.Padding=new Thickness(SlateTokens.Inset,0,SlateTokens.Inset,0);
  LibraryHighlight(button,selected);
  return button;
 }
 void LibraryTabs(DockPanel panel){
  var rail=Space(Put(panel,new DockPanel(),Dock.Top),0,12);
  var providers=Put(rail,Row(),Dock.Right);
  foreach(bool cf in new[]{false,true}){
   var name=cf?"CurseForge":"Modrinth";bool on=cf==curse&&!installed;
   var btn=Put(providers,Btn("",name,()=>SelectSection(section,cf),double.NaN,SlateTokens.RowHeight,Clear),Dock.Left,cf?0:SlateTokens.Unit);
   btn.Padding=new Thickness(SlateTokens.Inset,0,SlateTokens.Inset,0);
   if(!on)OnIntent(btn,()=>WarmResults(new BrowseRequest(this,section,cf)),185);
   LibraryHighlight(btn,on);
   var group=Row();Put(group,new Border{Background=new SolidColorBrush(cf?Color.FromRgb(255,116,55):Color.FromRgb(42,210,131)),CornerRadius=new CornerRadius(5),Height=9,Width=9},Dock.Left,8);
   Put(group,Word(name,on?Ink:Muted,13));btn.Content=group;
  }
  var strip=Put(rail,new WrapPanel());
  for(int i=0;i<titles.Length;i++){
   int k=i;bool on=section==k;
   var tab=Put(strip,LibraryTab("",titles[k],on,()=>SelectSection(k,curse)),Dock.Left,SlateTokens.Unit);
   if(!on||installed)OnIntent(tab,()=>WarmResults(new BrowseRequest(this,k,curse)),185);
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
 Grid BrowserRow(Panel parent,double height=64,bool interactive=true){
  var row=Put(parent,interactive?InteractiveSurface(10):new Grid());
  row.Height=height;
  row.Margin=new Thickness(0,0,0,8);
  Put(row,new Border{CornerRadius=new CornerRadius(10),Background=B(Paper),IsHitTestVisible=false});
  return row;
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
   if(opt.linearMods){
    body.Margin=new Thickness(14,0,16,0);
    var surface=BrowserRow(parent,64);Put(surface,body);BindLibraryEntry(surface,info,file);
   }else{
    var tile=new DockPanel();
    var foot=Space(Put(tile,new DockPanel{LastChildFill=false},Dock.Bottom),8);
    LibraryActions(foot,file,true);
    Put(tile,body);
    var surface=InteractiveSurface(10);Put(surface,tile);tile.Margin=new Thickness(12);BindLibraryEntry(surface,info,file);
    var card=Put(parent,Box(surface,0,Paper,10));
    card.BorderThickness=new Thickness(0);card.Margin=new Thickness(4,0,4,8);
   }
   if(info!=null)Put(body,ModImage(info),Dock.Left,10);
   else Put(body,Icon("folder",21,GlyphInk),Dock.Left,10);
   if(opt.linearMods)LibraryActions(body,file,false);
   var labels=Put(body,new StackPanel{VerticalAlignment=VerticalAlignment.Center});
   Put(labels,Txt(info==null?Path.GetFileNameWithoutExtension(file):info.title,14,true)).ToolTip=name;
   Put(labels,Word(name,Muted,12)).ToolTip=name;
  }
 }

 void DownloadContent(ModInfo mod){
  if(File.Exists(PackPath(mod))){ShowContentFolder();return;}
  int target=section;string version=opt.version;
  Operation(()=>DownloadOne(mod,target,version),"Checking compatible releases…",mod.title);
 }
 async Task<string> DownloadOne(ModInfo mod,int target,string version){
   string folder=BrowserFolder;
   var plan=await Work("packplan",mod.id);
   if(canceled||section!=target||opt.version!=version||curse||installed||landing==null&&view!="Mod detail")return "Download canceled.";
   string note=new[]{"","Enable the pack under Minecraft’s Resource Packs settings.","Select the shader in a compatible shader loader such as Iris.","Copy this ZIP into your chosen world's datapacks folder.","Import this .mrpack file with a compatible launcher."}[target];
   OperationStep("Waiting for approval",false);
   if(!Prompt(target>=3?"Download from Modrinth":"Install from Modrinth",plan.title+"\n"+folder+"\n"+note,target>=3?"Download":"Install","download"))return "Download canceled.";
   OperationStep("Downloading…");
   await Work("packdownload",mod.id,plan.digest);
   return "Saved "+mod.title+". "+note;

 }

 string CurrentKind {get{return installed||chosenMod!=null&&chosenMod.origin=="Home"?"mod":kinds[section];}}
 string modCategory="",modSort="relevance",modSide="";
 static readonly string[] browsingCategories={"Adventure","Cursed","Decoration","Economy","Equipment","Food","Game mechanics","Library","Magic","Management","Minigame","Mobs","Optimization","Social","Storage","Technology","Transportation","Utility","Worldgen"};
 static readonly string[] sortKeys={"relevance","downloads","follows","updated","newest"};
 static readonly string[] sortNames={"Relevance","Downloads","Followers","Updated","Newest"};
 readonly Dictionary<string,BitmapSource> browserArt=new Dictionary<string,BitmapSource>();
 readonly System.Threading.SemaphoreSlim artQueue=new System.Threading.SemaphoreSlim(4);
 readonly Dictionary<string,BitmapSource> detailArt=new Dictionary<string,BitmapSource>();
 async Task<BitmapSource> BannerSource(Border banner,string url,bool large){
  Uri uri;
  if(!Uri.TryCreate(url,UriKind.Absolute,out uri)||uri.Scheme!="https"||!uri.IsDefaultPort||uri.UserInfo!=""||
   (uri.Host!="cdn.modrinth.com"&&uri.Host!="cdn-raw.modrinth.com"&&uri.Host!="media.forgecdn.net"&&uri.Host!="mediafilez.forgecdn.net"&&uri.Host!="mediaedge.forgecdn.net"))return null;
  // Keep large images out of the thumbnail cache.
  var cache=large?detailArt:browserArt;
  BitmapSource source;
  if(!cache.TryGetValue(url,out source)){
   await artQueue.WaitAsync();
   try{
    if(!banner.IsLoaded)return null;
    if(!cache.TryGetValue(url,out source)){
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
       buffer.Position=0;var pic=new BitmapImage();pic.BeginInit();pic.StreamSource=buffer;pic.DecodePixelWidth=Math.Min(large?1800:660,frame.PixelWidth);pic.CacheOption=BitmapCacheOption.OnLoad;pic.EndInit();pic.Freeze();return pic;
      }
     });
     if(source==null)return null;
     if(cache.Count>=(large?4:48))cache.Remove(cache.Keys.First());
     cache[url]=source;
    }
   }catch(Exception){return null;}finally{artQueue.Release();}
  }
  if(!banner.IsLoaded)return null;
  return source;
 }
 async void LoadBanner(Border banner,string url){
  banner.Child=Ghost(Placeholder.Image);
  var source=await BannerSource(banner,url,false);
  banner.Child=null;
  if(source==null||!banner.IsLoaded)return;
  banner.Background=new ImageBrush(source){Stretch=Stretch.UniformToFill};banner.Opacity=1;
  if(Motion)Animate(banner,OpacityProperty,0,1,230);
 }
 Button LayoutChoice(bool list){
  string label=list?"List view":"Grid view";bool chosen=opt.linearMods==list;
  var b=Btn("","",()=>{if(!chosen){opt.linearMods=list;SaveLaunch();RefreshBrowser();}},SlateTokens.LayoutWidth,SlateTokens.LayoutHeight,Clear,label);
  b.Padding=new Thickness(0);LibraryHighlight(b,chosen);
  var glyph=new Canvas{Width=SlateTokens.IconSize,Height=SlateTokens.IconSize};
  string color=chosen?Accent:Muted;
  for(int i=0;i<(list?3:4);i++){
   var dot=Put(glyph,new Border{CornerRadius=new CornerRadius(1),Background=B(color),Width=list?3:6,Height=list?3:6});
   Canvas.SetLeft(dot,list?0:1+8*(i%2));Canvas.SetTop(dot,list?1+i*5:1+i/2*8);
   if(list){var dash=Put(glyph,new Border{Background=B(color),Width=11,Height=1.6,CornerRadius=new CornerRadius(1)});Canvas.SetLeft(dash,5);Canvas.SetTop(dash,1.7+i*5);}
  }
  b.Content=glyph;System.Windows.Automation.AutomationProperties.SetName(b,label);return b;
 }
 Border browserWorkspace;
 void RefreshBrowser(){
  if(landing==null||browserWorkspace==null){LaunchView("Mods");return;}
  browserGeneration++;
  var panel=new DockPanel();
  browserWorkspace.Child=panel;
  BrowserContents(panel);
 }
 void RefineMods(){offsetMods=0;RefreshBrowser();}
 void ModsPage(){
  var panel=new DockPanel();
  var workspace=Put(launchBody,new Border{Child=panel,Padding=new Thickness(18,9,18,14),Background=Brushes.Transparent});
  browserWorkspace=workspace;SoloPanel(workspace,"Mods");
  BrowserContents(panel);
 }
 void BrowserContents(DockPanel panel){
  libraryEntries.Clear();
  panel.PreviewMouseLeftButtonDown+=(s,e)=>{
   if((Keyboard.Modifiers&ModifierKeys.Control)==0)ClearLibrarySelection();
  };
  var header=Space(Put(panel,new DockPanel{Height=66},Dock.Top),0,12,6,0);
  Put(header,ReleaseButton(139),Dock.Right);
  Put(header,Btn("folder","Folder",ShowContentFolder,94,36,Clear),Dock.Right,8);
  var heading=Put(header,new StackPanel{VerticalAlignment=VerticalAlignment.Center});
  Put(heading,Txt(installed?(section>=3?"Downloaded ":"Installed ")+titles[section].ToLowerInvariant():"Browse "+titles[section].ToLowerInvariant(),25,true));
  Space(Put(heading,Word(installed?(section==0?"Fabric":"Java Edition")+"   /   "+opt.version:(curse?"CurseForge":"Modrinth")+(section==0?"   /   Fabric":"   /   Java Edition")+"   /   "+opt.version,"ControlText",12)),3);
  LibraryTabs(panel);
  var top=Put(panel,new DockPanel(),Dock.Top);
  var toggle=Put(top,Row(),Dock.Right);
  Put(toggle,LayoutChoice(false),Dock.Left,SlateTokens.Unit);Put(toggle,LayoutChoice(true));
  if(WebOnly&&!installed)toggle.Visibility=Visibility.Collapsed;
  if(!installed&&!WebOnly){
   Button sort=null,side=null;
   sort=Put(top,Btn("chevron-down",sortNames[Array.IndexOf(sortKeys,modSort)],()=>Popup(sort,Enumerable.Range(0,sortKeys.Length).Where(i=>!curse||i!=2).Select(i=>ActPair((modSort==sortKeys[i]?"✓  ":"")+sortNames[i],()=>{modSort=sortKeys[i];RefineMods();}))),double.NaN,SlateTokens.RowHeight,Clear),Dock.Right,SlateTokens.Gap);
   sort.Padding=new Thickness(SlateTokens.Inset,0,SlateTokens.Inset,0);
   var sides=new[]{"","unsupported","optional","required"};
   var labels=new[]{"Any server","Client only","Server optional","Server required"};
   if(!curse&&section==0)side=Put(top,Btn("filter",labels[Array.IndexOf(sides,modSide)],()=>Popup(side,labels.Select((label,i)=>ActPair((modSide==sides[i]?"✓  ":"")+label,()=>{modSide=sides[i];RefineMods();}))),double.NaN,SlateTokens.RowHeight,Clear),Dock.Right,SlateTokens.Unit);
   if(side!=null)side.Padding=sort.Padding;
  }
  var tabs=Put(top,new DockPanel{LastChildFill=false});
  var discover=Put(tabs,LibraryTab("search","Discover",!installed,()=>{if(installed){installed=false;RefreshBrowser();}}),Dock.Left,SlateTokens.Unit);
  if(installed)OnIntent(discover,()=>WarmResults(new BrowseRequest(this)),185);
  Put(tabs,LibraryTab("download",section>=3?"Downloads":"Installed",installed,()=>{if(!installed){installed=true;RefreshBrowser();}}),Dock.Left,SlateTokens.Gap);
  top.Margin=new Thickness(0,0,0,16);
  if(installed){
   var listing=new StackPanel();var scroll=Put(panel,Scroll(listing));Arrive(listing,0,5,0,SlateTokens.Selection);
   if(section==0)LocalMods(listing,!opt.linearMods);else LocalPacks(listing);
   if(view=="Mods"&&returnOffset.HasValue)scroll.ScrollToVerticalOffset(returnOffset.Value);return;
  }
  if(WebOnly){BrowseWebsite(panel);return;}
  var sideBar=Put(panel,new DockPanel{Width=160},Dock.Left,16);
  if(curse)sideBar.Visibility=Visibility.Collapsed;

  var cats=new StackPanel{Margin=new Thickness(2,0,12,0),UseLayoutRounding=true};
  var categoryScroll=Put(sideBar,Scroll(cats));
  Space(Put(cats,Word("CATEGORIES",Muted,11)),8,8,12);
  foreach(var label in new[]{"All categories"}.Concat(Categories())){
   string value=label=="All categories"?"":label.ToLowerInvariant().Replace(" ","-");
   bool active=modCategory==value;
   var button=Space(Put(cats,Btn("",label,()=>{modCategory=value;RefineMods();},double.NaN,SlateTokens.RowHeight,active?Active:Clear)),0,4);
   if(active)button.Loaded+=(sender,args)=>{
    double y=button.TranslatePoint(new Point(),cats).Y;
    if(y+button.ActualHeight+20>categoryScroll.ViewportHeight)categoryScroll.ScrollToVerticalOffset(Math.Max(0,y-categoryScroll.ViewportHeight*.5));
   };
   if(!active)OnIntent(button,()=>WarmResults(new BrowseRequest(this,-1,false,value)),230);
   LibraryHighlight(button,active);

   button.HorizontalContentAlignment=HorizontalAlignment.Left;
   button.Content=Space(Txt(label,13,active),0,0,12);((TextBlock)button.Content).Foreground=B(active?Ink:Muted);
  }
  var row=Space(Put(panel,new DockPanel(),Dock.Top),0,8);
  var count=Put(Put(row,new Grid()),Word("",Muted,13));
  var input=Search(row,"Search "+titles[section].ToLowerInvariant(),()=>{},320,"search",true);input.MaxLength=100;input.Text=queryMods;
  var pages=Space(Put(panel,Row(),Dock.Bottom),8);pages.HorizontalAlignment=HorizontalAlignment.Center;
  var results=new StackPanel();var viewport=Put(panel,Scroll(results));
  var debounce=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(420)};
  Action search=()=>{
   debounce.Stop();
   if(!input.IsLoaded)return;
   var next=input.Text.Trim();
   if(next==queryMods)return;
   queryMods=next;offsetMods=0;viewport.ScrollToTop();
   FetchMods(results,count,pages);
  };
  debounce.Tick+=(sender,args)=>search();
  input.Unloaded+=(sender,args)=>debounce.Stop();
  input.TextChanged+=(sender,args)=>{debounce.Stop();debounce.Start();};
  var field=(Border)row.Children[row.Children.Count-1];
  field.Background=Brushes.Transparent;field.BorderThickness=new Thickness(0);
  HeaderSearch(row,field,input,"Search "+titles[section].ToLowerInvariant(),null,SlateTokens.Window,()=>{if(queryMods!="")search();});
  field.MouseLeftButtonUp+=(s,e)=>{if(input.IsKeyboardFocused&&e.GetPosition(field).X<30&&input.Text.Trim()!=queryMods)search();};
  input.KeyDown+=(s,e)=>{if(e.Key==Key.Enter){e.Handled=true;search();}};
  Arrive(results,0,5,0,SlateTokens.Selection);FetchMods(results,count,pages);
 }
 void BrowserPages(StackPanel pages,int total){
  pages.Children.Clear();int page=offsetMods/12,last=(total+11)/12-1;
  if(last<=0)return;
  Action<int> go=i=>{if(i!=page){offsetMods=i*12;RefreshBrowser();}};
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
  var grid=Put(list,new UniformGrid{Columns=3,Margin=new Thickness(-4,0,-4,0)});
  grid.SizeChanged+=(s,e)=>{int cols=Math.Max(1,Math.Min(6,(int)(e.NewSize.Width/248)));if(grid.Columns!=cols)grid.Columns=cols;};
  return grid;
 }
 string ModStats(ModInfo mod){
  return mod.author+"   ·   "+(mod.downloads>=1000000?(mod.downloads/1e6).ToString("0.#")+"M":mod.downloads>=1000?(mod.downloads/1000d).ToString("0.#")+"K":mod.downloads.ToString("N0"))+" downloads";
 }
  // If another full row nearly fits, shorten only the artwork to clear the scroll fade.
 void FitTile(FrameworkElement card,Panel tiles,Action<int> resize){
   ScrollViewer viewport=null;
   Action fit=()=>{
    double available=viewport==null?0:viewport.ActualHeight-8;
    int rows=Math.Max(1,(int)Math.Floor(available/212));
    int trim=available<=0?0:Math.Min(32,Math.Max(0,(int)Math.Ceiling((244-available/rows)/4)*4));
    card.Height=236-trim;if(resize!=null)resize(trim);
   };
   SizeChangedEventHandler resized=(sender,args)=>{if(args.HeightChanged)fit();};
   card.Loaded+=(sender,args)=>{
    DependencyObject node=tiles;
    while(node!=null&&!(node is ScrollViewer))node=VisualTreeHelper.GetParent(node);
    viewport=node as ScrollViewer;
    if(viewport!=null)viewport.SizeChanged+=resized;
    fit();
   };
   card.Unloaded+=(sender,args)=>{if(viewport!=null)viewport.SizeChanged-=resized;viewport=null;};
  }
 void ModTile(Panel tiles,ModInfo mod,string path,bool local){
  var surface=InteractiveSurface(10);
  var body=Put(surface,new DockPanel());
  var card=Put(tiles,new Border{Child=surface,Background=B(Paper),CornerRadius=new CornerRadius(10)});
  card.Height=local?184:236;card.Margin=new Thickness(4,0,4,8);
  var foot=Space(Put(body,new DockPanel{LastChildFill=false,Height=SlateTokens.RowHeight},Dock.Bottom),0,12,12,12);
  var content=new DockPanel{Height=card.Height-44};
  var photo=Put(content,new Grid{Height=86},Dock.Top);
  var art=Put(photo,new Grid{Height=66,VerticalAlignment=VerticalAlignment.Top,ClipToBounds=true});
  art.SizeChanged+=(s,e)=>{double w=art.ActualWidth;art.Clip=new RectangleGeometry(new Rect(0,0,w,84),9,9);};
  if(!local)FitTile(card,tiles,trim=>{
   content.Height=card.Height-44;photo.Height=86-trim;art.Height=66-trim;
  });
  var mark=ModImage(mod,local);var img=mark as Image;
  if(img!=null)Put(art,new Border{Background=new ImageBrush(img.Source){Stretch=Stretch.UniformToFill},Effect=new System.Windows.Media.Effects.BlurEffect{Radius=24},Margin=new Thickness(-18),Opacity=.48});
  else Put(art,new Border{Background=new ImageBrush(HomeArtwork(opt.version)){Stretch=Stretch.UniformToFill},Opacity=.45});
  if(!string.IsNullOrEmpty(mod.cover)){
   var banner=Put(art,new Border());banner.Loaded+=(s,e)=>{if(banner.Background==null)LoadBanner(banner,mod.cover);};
  }
  var holder=Put(photo,new Border{Child=mark,Background=B(Paper),Padding=new Thickness(3),CornerRadius=new CornerRadius(10)});
  holder.HorizontalAlignment=HorizontalAlignment.Left;holder.VerticalAlignment=VerticalAlignment.Bottom;holder.Margin=new Thickness(12,0,0,0);
  var labels=Space(Put(content,new StackPanel()),4,0,12,12);
  var name=Put(labels,Txt(mod.title,15,true));
  var meta=Space(Put(labels,Word(local?LocalCaption(mod,path):ModStats(mod),Muted,12)),3,0);
  meta.ToolTip=meta.Text;
  if(!local){
   var summary=Space(Put(labels,Word(mod.description,Muted,12)),6);
   summary.ToolTip=mod.description;summary.TextWrapping=TextWrapping.Wrap;summary.LineHeight=16;summary.MaxHeight=33;
   summary.TextTrimming=TextTrimming.CharacterEllipsis;
   string action=path!=null?"Installed":PackButton(mod);
   if(action=="Folder")LibraryActions(foot,PackPath(mod),true);
   else{
    if(path!=null)Put(foot,RemoveButton(path),Dock.Left);
    var install=Put(foot,Btn(mod.link!=""?"external-link":"download",action,()=>{if(path!=null)OpenMod(mod,path,mark,name);else InstallMod(mod);},112,SlateTokens.RowHeight,path!=null?Raised:Accent),path!=null?Dock.Right:Dock.Left);
    install.IsEnabled=!busy;
   }
  }else{
   LibraryActions(foot,path,true);
  }
  BindLibraryEntry(surface,mod,path);
  ModHit(body,content,name,mark,mod,path);
  var hit=(Button)body.Children[body.Children.Count-1];hit.VerticalContentAlignment=VerticalAlignment.Stretch;
  hit.ToolTip=local?"Preferences for "+mod.title:null;
 }

 enum Placeholder { Image, Card, Result, Content, Sidebar, Release, Textures, Account, Count }
 // One paint pass per placeholder, with no child controls or input targets.
 // The shared clock runs only during active requests and skips clipped content.
 sealed class Skeleton : FrameworkElement {
  readonly Placeholder shape;
  readonly Brush panel;
  readonly LinearGradientBrush tint;
  static readonly HashSet<Skeleton> mounted=new HashSet<Skeleton>();
  static readonly DispatcherTimer pulse=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(33)};
  static Skeleton(){
   pulse.Tick+=(s,e)=>{
    double phase=(Stopwatch.GetTimestamp()/(double)Stopwatch.Frequency%1.65)/1.65;
    foreach(var item in mounted){
     if(!item.OnScreen())continue;
     double x=phase*2-.5;
     item.tint.StartPoint=new Point(x-.48,.44);item.tint.EndPoint=new Point(x+.48,.56);
    }
   };
  }
  bool OnScreen(){
   if(!IsVisible||ActualHeight<1||ActualWidth<1)return false;
   Rect bounds=new Rect(RenderSize);
   for(Visual node=this;node!=null;){
    var parent=VisualTreeHelper.GetParent(node) as Visual;
    if(parent==null)break;
    bounds=node.TransformToAncestor(parent).TransformBounds(bounds);
    var el=parent as UIElement;
    if(el!=null&&(el.ClipToBounds||el is ScrollContentPresenter||el is Landing)){
     bounds.Intersect(new Rect(el.RenderSize));
     if(bounds.IsEmpty)return false;
    }
    node=parent;
   }
   return true;
  }
  public Skeleton(Placeholder kind,double height,bool motion){
   shape=kind;Height=height;ClipToBounds=true;IsHitTestVisible=false;
   panel=B(Paper);
   var c=Palette.Get(Ink).Color;
   Color low=Color.FromArgb(21,c.R,c.G,c.B);
   tint=new LinearGradientBrush(low,low,0);
   tint.GradientStops.Add(new GradientStop(Color.FromArgb(41,c.R,c.G,c.B),.5));
   if(motion){
    Loaded+=(s,e)=>{if(mounted.Add(this)&&mounted.Count==1)pulse.Start();};
    Unloaded+=(s,e)=>{mounted.Remove(this);if(mounted.Count==0)pulse.Stop();};
   }
  }
  protected override void OnRender(DrawingContext dc){
   double w=ActualWidth,h=ActualHeight;
   Action<double,double,double,double,double> bar=(x,y,width,height,r)=>{
    if(width>0&&height>0)dc.DrawRoundedRectangle(tint,null,new Rect(x,y,width,height),r,r);
   };
   if(shape==Placeholder.Card){
    dc.DrawRoundedRectangle(panel,null,new Rect(RenderSize),10,10);
    double top=h-150;
    bar(0,0,w,top-20,8);bar(12,top-42,42,42,9);
    bar(12,top+6,w*.54,14,5);bar(12,top+28,w*.66,10,4);
    bar(12,top+51,w-24,10,4);bar(12,top+68,w*.78,10,4);bar(12,h-44,112,32,7);
   }else if(shape==Placeholder.Result||shape==Placeholder.Account){
    bool account=shape==Placeholder.Account;
    double pad=account?0:18,sz=account?30:36,left=pad+sz+12;
    double available=w-left-(account?0:144);
    bar(pad,(h-sz)/2,sz,sz,7);
    bar(left,h/2-(h>60?21:13),Math.Min(141,available*.58),12,4);
    if(h>60)bar(left,h/2-4,available,10,4);
    bar(left,h/2+(h>60?12:5),Math.Min(185,available*.78),9,4);
    if(!account)bar(w-112-20,h/2-16,112,32,7);
   }else if(shape==Placeholder.Content){
    bar(0,0,w,Math.Min(185,h*.43),9);
    bar(0,202,w*.49,20,5);
    for(int i=0;i<5;i++)bar(0,244+i*21,w*(i==4?.57:.96),11,4);
    bar(0,366,128,32,7);bar(140,366,100,32,7);
   }else if(shape==Placeholder.Sidebar){
    for(int j=0;j<3;j++){
     bar(0,j*90,w*.56,14,4);
     for(int i=0;i<3;i++)bar(i*w/3,28+j*90,w/3-8,26,6);
    }
   }else if(shape==Placeholder.Release){
    dc.DrawRoundedRectangle(panel,null,new Rect(RenderSize),10,10);
    bar(16,16,w*.55,15,5);bar(w-96,17,80,10,4);bar(16,42,w*.45,10,4);bar(16,68,w*.72,10,4);
   }else if(shape==Placeholder.Textures){
    int cols=Math.Max(1,(int)(w/82));double cell=w/cols;
    for(int i=0;i<cols*3;i++){
     double x=(i%cols+.5)*cell,y=(i/cols)*88;
     bar(x-26,y,52,52,6);bar(x-cell*.35,y+61,cell*.7,9,4);
    }
   }else if(shape==Placeholder.Count)bar(0,(h-10)/2,Math.Min(166,w),10,4);
   else bar(0,0,w,h,6);
  }
 }
 Skeleton Ghost(Placeholder shape,double height=double.NaN){
  return new Skeleton(shape,height,Motion);
 }
 void PendingResults(StackPanel list){
  if(!opt.linearMods){
   var grid=ModTiles(list);
   for(int i=0;i<12;i++){
    var card=Put(grid,Ghost(Placeholder.Card,236));
    card.Margin=new Thickness(4,0,4,8);
    FitTile(card,grid,null);
   }
  }else{
   for(int i=0;i<12;i++)Put(BrowserRow(list,72,false),Ghost(Placeholder.Result,72));
  }
 }

 int browserGeneration;
 Dictionary<string,int> classIds;
 DateTime classExpiry;
 readonly DateTime[] searchAllowed=new DateTime[2];
 async Task<Answer> SearchRemote(BrowseRequest request){
  string key=request.key;int provider=request.provider;
  try{
   var answer=await Work("search",browse:request);
   if(answer.retrySeconds>0){
    var until=DateTime.UtcNow.AddSeconds(answer.retrySeconds);
    if(until>searchAllowed[provider])searchAllowed[provider]=until;
    throw new Exception(answer.error);
   }
   if(provider==1&&answer.classIds!=null){
    classIds=answer.classIds;classExpiry=DateTime.UtcNow.AddHours(1);
   }
   if(answer.items==null)throw new InvalidDataException("Missing search results. Try the request again.");
   await Task.Run(()=>{foreach(var item in answer.items)if(item!=null)DecodeModIcon(item);});
   if(cached.Count>=12)cached.Remove(cached.Keys.First());
   cached[key]=answer;
   return answer;
  }finally{loadingMods.Remove(key);}
 }
 readonly Dictionary<string,Task<Answer>> loadingMods=new Dictionary<string,Task<Answer>>();
 readonly Dictionary<string,Answer> cached=new Dictionary<string,Answer>();
 async void FetchMods(StackPanel list,TextBlock count,StackPanel pages){
  libraryEntries.Clear();
  int generation=++browserGeneration;
  int provider=curse?1:0;
  string service=provider==1?"CurseForge":"Modrinth";
  var restoreOffset=view=="Mods"?returnOffset:null;
  if(pages!=null)pages.Children.Clear();
  list.Children.Clear();
  if(count!=null)count.Text="";
  var request=new BrowseRequest(this);string key=request.key;
  if(section==0&&!FabricReady){if(count!=null)count.Text="Fabric unavailable";Put(list,Word("Select 1.14 or later to browse Fabric mods.",Muted));return;}

  try{
   Answer answer;
   if(!cached.TryGetValue(key,out answer)){
    Task<Answer> pending;
    if(DateTime.UtcNow<searchAllowed[provider])throw new Exception(service+" rate limit reached.");
    PendingResults(list);
    pending=Results(request);
    var countHost=count==null?null:count.Parent as Grid;
    var hint=countHost==null?null:Put(countHost,Ghost(Placeholder.Count,24));
    try{answer=await pending;}finally{if(hint!=null)countHost.Children.Remove(hint);}
    if(generation!=browserGeneration)return;
   }
   if(restoreOffset.HasValue)((ScrollViewer)list.Parent).ScrollToVerticalOffset(restoreOffset.Value);
   list.Children.Clear();
   UniformGrid tiles=null;
    count.Text=answer.total.ToString("N0")+" results"+(answer.total>0?"   ·   Page "+(offsetMods/12+1)+" of "+((answer.total+11)/12):"");
    BrowserPages(pages,answer.total);
    if(!opt.linearMods&&answer.items.Length>0)tiles=ModTiles(list);
   if(answer.items.Length==0)Put(list,Word("No matching results for Minecraft "+opt.version+".",Muted));
   foreach(var mod in answer.items.Take(12)){
    string path=Path.Combine(GameDir,"mods","slate-"+mod.id+".jar");
    bool has=section==0&&!curse&&(File.Exists(path)||File.Exists(path+".disabled"));
    if(has)path=JarPath(path);
    if(tiles!=null){ModTile(tiles,mod,has?path:null,false);continue;}
    var resultRow=BrowserRow(list,72);
    var row=Put(resultRow,new DockPanel{Margin=new Thickness(18,0,20,0)});
    string action=has?"Installed":PackButton(mod);
    var button=Put(row,Btn(mod.link!=""?"external-link":action=="Folder"?"folder":"download",action,()=>{if(has)OpenMod(mod,path,null,null);else InstallMod(mod);},112,SlateTokens.RowHeight,action=="Install"?Accent:Raised),Dock.Right);
    button.IsEnabled=!busy;
    if(has||action=="Folder")Put(row,RemoveButton(has?path:PackPath(mod)),Dock.Right,8);
    var line=new DockPanel();var mark=Put(line,ModImage(mod,has),Dock.Left,12);
    var desc=Put(line,new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,8,0)});
    var title=Put(desc,Txt(mod.title,14,true));
    BindLibraryEntry(resultRow,mod,has?path:null);
    ModHit(row,line,title,mark,mod,has?path:null);
    var detail=Put(desc,Word(mod.description,Muted,13));detail.ToolTip=mod.description;
    detail.TextTrimming=TextTrimming.CharacterEllipsis;
    Put(desc,Word(mod.author+"    ·    "+(mod.downloads>1000000?(mod.downloads/1e6).ToString("0.#")+"M":mod.downloads.ToString("N0"))+" downloads",Muted,12));
   }
  }catch(Exception ex){
   if(generation!=browserGeneration)return;
   if(count!=null)count.Text=service+" unavailable";
   list.Children.Clear();Put(list,Word(ex.Message,Muted));if(curse)Space(Put(list,Btn("external-link","Search website",()=>WebsiteSearch(queryMods),150,32,Raised)),8);var retry=Space(Put(list,Btn("refresh-cw","Retry",()=>FetchMods(list,count,pages),90,32,Raised)),8);
   RetryCountdown(retry,generation,provider);
  }
 }
 async void RetryCountdown(Button retry,int generation,int provider){
   while(generation==browserGeneration&&DateTime.UtcNow<searchAllowed[provider]){
    retry.IsEnabled=false;
    int seconds=Math.Max(1,(int)Math.Ceiling((searchAllowed[provider]-DateTime.UtcNow).TotalSeconds));
    retry.Content=Txt(seconds+"s",13);
    await Task.Delay(1000);
   }
   if(!retry.IsEnabled&&generation==browserGeneration){retry.Content=Txt("Retry",13);retry.IsEnabled=true;}
 }
 static BitmapSource DecodeModIcon(ModInfo mod){
  if(string.IsNullOrEmpty(mod.icon))return null;
  if(mod.decodedIcon==mod.icon)return mod.decoded;
  try{
   using(var m=new MemoryStream(Convert.FromBase64String(mod.icon))){
    var b=new BitmapImage();b.BeginInit();b.CacheOption=BitmapCacheOption.OnLoad;b.DecodePixelWidth=80;b.StreamSource=m;b.EndInit();b.Freeze();
    mod.decodedIcon=mod.icon;return mod.decoded=b;
   }
  }catch{return null;}
 }
 FrameworkElement ModImage(ModInfo mod,bool jar=false){
  var image=DecodeModIcon(mod);
  if(image==null)return jar?Icon("file-jar",36):Icon("box",36,Sun);
  return new Image{Width=36,Height=36,Source=image,Clip=new RectangleGeometry(new Rect(0,0,36,36),7,7)};
 }
 void InstallMod(ModInfo mod){
  if(mod.link!=""){ModLink(mod.link);return;}
  if(CurrentKind!="mod"){DownloadContent(mod);return;}
  string version=opt.version;
  Operation(async()=>{
   var result=await InstallOne(mod,version);
   if(!result.EndsWith(" canceled.")&&section==0&&(view=="Mods"||view=="Mod detail")){installed=true;view="Mods";}
   return result;
  },"Checking dependencies…",mod.title,()=>{
   if(version!=opt.version||CurrentKind!="mod"){StatusNote("Return to Mods for Minecraft "+version+" to retry.");return;}
   InstallMod(mod);
  });
 }
 async Task<string> InstallOne(ModInfo mod,string version){
   var plan=await Work("plan",mod.id);
   if(canceled||version!=opt.version||section!=0||curse)return "Install canceled.";
   if(plan.items.Length==0)throw new InvalidDataException("No compatible files found.");
   OperationStep("Waiting for approval",false);
   if(!ConfirmMod(mod,plan.items))return "Install canceled.";
   OperationStep("Installing…");
   await Work("install",mod.id,plan.digest);
   opt.fabric=true;
   return "Installed  ·  "+plan.items.Length+(plan.items.Length==1?" file":" files")+"  ·  Available next launch";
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
   Put(row,Btn(selected?"check":"person",selected?"Active":"Switch",()=>SwitchPlayer(a),108,32,selected?Active:Raised),Dock.Right).IsEnabled=!busy;
   Put(row,Head(a,22),Dock.Left,10);Put(row,Txt(a.title,15,true));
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
   Operation(async()=>{var a=await Work(diagnose?"diagnose":"login");opt.accounts.RemoveAll(b=>b.id==a.id);opt.accounts.Add(new Account{id=a.id,title=a.title});opt.account=a.id;return "Signed in as "+a.title;},"Opening Microsoft sign-in…","Microsoft account");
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
  var page=LaunchPage("Game settings");GameSettings(page);
  Space(Put(page,Txt("Slate",17,true)),18,6);
  LaunchLink(page,"settings","Appearance","Shared launcher and editor theme",()=>{Customize();LaunchView(view);},Sun);
  LaunchLink(page,"folder","Instance files","Worlds, packs and logs for "+opt.version,OpenInstance,GlyphInk);
 }
 void GameSettings(StackPanel page){
  Func<string,DockPanel> field=label=>{var row=Put(page,new DockPanel{Height=51,LastChildFill=false});Put(row,Icon(label=="Maximum memory"?"layers":label=="Window size"?"panel-top":label=="Fullscreen"?"expand":"keyboard",17,Muted),Dock.Left,10);Put(row,Txt(label,14));return row;};
  {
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
    string[] pair=s.Split('×');opt.width=int.Parse(pair[0]);opt.height=int.Parse(pair[1]);SaveLaunch();LaunchView(view);
   })));
  }),Dock.Right);
  SwitchControl(field("Fullscreen"),"Fullscreen",opt.fullscreen,v=>{opt.fullscreen=v;SaveLaunch();});
  if(ClientSupported(opt))SwitchControl(field("Slate Client   ·   Right Shift"),"Slate Client",opt.clientHud,v=>{opt.clientHud=v;SaveLaunch();LaunchView(view);});
  else Space(Put(page,Word("Slate Client requires Fabric 1.21.6.",Muted,12)),8);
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
  public bool onlyCurrent,artReady;public string[] compatible;
  public readonly HashSet<string> requested=new HashSet<string>();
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
  path=JarBase(path);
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
 static string LocalCaption(ModInfo mod,string path){
  string file=ModFileName(path);
  string caption=mod.id==""?"Local JAR":mod.title==file?"Modrinth":file;
  return (path!=JarBase(path)?"Disabled  ·  ":"")+caption;
 }
 sealed class LibraryEntry {
  public Grid surface;
  public Border highlight;
  public ModInfo project;
  public string path,title;
  public bool directory,selected;
 }
 readonly List<LibraryEntry> libraryEntries=new List<LibraryEntry>();
 void SelectEntry(LibraryEntry item,bool selected){
  if(item.selected==selected)return;
  item.selected=selected;
  Glide(item.highlight,OpacityProperty,selected?1:0,SlateTokens.Hover);
 }
 void ClearLibrarySelection(){
  foreach(var item in libraryEntries)SelectEntry(item,false);
 }
 void BindLibraryEntry(Grid surface,ModInfo mod,string path){
  if(path==null&&mod!=null&&section!=0&&PackButton(mod)=="Folder")path=PackPath(mod);
  var item=new LibraryEntry{surface=surface,project=mod,path=path,directory=path!=null&&Directory.Exists(path),
   title=mod==null?Path.GetFileName(path):mod.title};
  libraryEntries.Add(item);
  var highlight=item.highlight=Put(surface,new Border{IsHitTestVisible=false,CornerRadius=new CornerRadius(10),
   Background=PromptTint(Accent,.12),BorderBrush=PromptTint(Accent,.72),BorderThickness=new Thickness(1),Opacity=0});
  Panel.SetZIndex(highlight,2);
  surface.Focusable=true;KeyboardNavigation.SetIsTabStop(surface,false);
  surface.PreviewMouseLeftButtonDown+=(s,e)=>{
   if((Keyboard.Modifiers&ModifierKeys.Control)==0)return;
   e.Handled=true;surface.Focus();SelectEntry(item,!item.selected);
  };
  surface.PreviewMouseRightButtonUp+=(s,e)=>{
   e.Handled=true;surface.Focus();LibraryMenu(item).IsOpen=true;
  };
  surface.PreviewKeyDown+=(s,e)=>{
   if(e.Key==Key.Escape){ClearLibrarySelection();e.Handled=true;}
   else if(e.Key==Key.A&&Keyboard.Modifiers==ModifierKeys.Control){
    foreach(var entry in libraryEntries)SelectEntry(entry,true);
    e.Handled=true;
   }
  };
 }
 ContextMenu LibraryMenu(LibraryEntry item){
  if(!item.selected)ClearLibrarySelection();
  var group=item.selected?libraryEntries.Where(x=>x.selected).ToArray():new[]{item};
  var menu=new Dictionary<string,Action>();
  int count=group.Length;
  string suffix=count==1?"":"    "+count;
  if(count==1&&item.project!=null&&(!installed||section==0)){
   menu[item.project.link!=""?"Open project":section==0&&item.path!=null?"Preferences":"View details"]=
    ()=>OpenMod(item.project,section==0?item.path:null,null,null);
  }
  if(group.All(x=>x.path==null&&x.project!=null&&x.project.link=="")){
   menu[(section>=3?"Download":"Install")+suffix]=()=>{
    if(count==1)InstallMod(item.project);else InstallSelection(group);
   };
  }
  var local=group.Where(x=>x.path!=null).ToArray();
  if(local.Length==count){
   if(count==1)menu["Show in folder"]=()=>RevealLibraryFile(item.path);
   else menu["Open folder"]=ShowContentFolder;
   menu[(count==1?"Copy path":"Copy paths")+suffix]=()=>CopyLibrary(group.Select(x=>x.path));
  }
  menu[(count==1?"Copy name":"Copy names")+suffix]=()=>CopyLibrary(group.Select(x=>x.title));
  if(group.All(x=>x.project!=null&&x.project.id!=""))
   menu[(count==1?"Copy link":"Copy links")+suffix]=()=>CopyLibrary(group.Select(x=>x.project.link!=""?x.project.link:"https://modrinth.com/"+kinds[section]+"/"+x.project.id));
  if(count<libraryEntries.Count)menu["Select all"]=()=>{foreach(var x in libraryEntries)SelectEntry(x,true);};
  if(item.selected)menu["Clear selection"]=ClearLibrarySelection;
  int category=section;
  if(local.Length==count)menu[(count==1?"Remove "+LibraryKind(category):"Remove selected")+suffix]=()=>RemoveLibrary(group,category);
  var popup=MakeMenu(item.surface,menu);
  popup.MinWidth=202;popup.Placement=PlacementMode.MousePoint;popup.VerticalOffset=0;
  return popup;
 }
 void CopyLibrary(IEnumerable<string> lines){
  try{Clipboard.SetText(string.Join(Environment.NewLine,lines));}
  catch(Exception e){Announce("Could not copy",e.Message,NoticeState.Error);}
 }
 void InstallSelection(LibraryEntry[] group){
  int target=section;string version=opt.version;
  var selected=group.Select(x=>x.project).ToArray();
  var ids=selected.Select(x=>x.id).ToArray();
  string verb=target>=3?"Download":"Install";
  Func<bool> active=()=>!canceled&&section==target&&opt.version==version&&!curse&&!installed&&landing!=null;
  Operation(async()=>{
   if(target==0){
    var plan=await Work("plan",ids[0],projects:ids);
    if(!active())return "Install canceled.";
    OperationStep("Waiting for approval",false);
    if(!ConfirmSelection(selected,plan.items,target)||!active())return "Install canceled.";
    OperationStep("Installing…");
    await Work("install",ids[0],plan.digest,projects:ids);
    opt.fabric=true;
    if(view=="Mods"&&section==target)installed=true;
    return "Installed "+ids.Length+" mods  ·  "+plan.items.Length+" files";
   }
   var plans=new List<Answer>();
   foreach(string id in ids){
    if(!active())return verb+" canceled.";
    OperationStep("Checking releases…  "+(plans.Count+1)+" of "+ids.Length);
    plans.Add(await Work("packplan",id));
   }
   if(!active())return verb+" canceled.";
   var files=plans.Select((p,i)=>new ModInfo{id=ids[i],title=p.title}).ToArray();
   OperationStep("Waiting for approval",false);
   if(!ConfirmSelection(selected,files,target))return verb+" canceled.";
   int done=0;
   foreach(var plan in plans){
    if(!active())return done+" of "+ids.Length+" saved. Remaining downloads canceled.";
    committing=false;
    OperationStep("Downloading…  "+(done+1)+" of "+ids.Length);
    try{await Work("packdownload",ids[done],plan.digest);}
    catch(Exception ex){throw new IOException(done+" of "+ids.Length+" saved. "+selected[done].title+" · "+ex.Message,ex);}
    done++;
   }
   return "Saved "+done+" "+titles[target].ToLowerInvariant();
  },target==0?"Checking dependencies…":"Checking compatible releases…",verb+" "+titles[target].ToLowerInvariant());
 }
 static string LibraryKind(int category){return new[]{"mod","resource pack","shader","data pack","modpack"}[category];}
 void RevealLibraryFile(string path){
  try{
   if(!File.Exists(path)&&!Directory.Exists(path))throw new IOException("This item is no longer in this folder.");
   Process.Start("explorer.exe","/select,\""+path+"\"");
  }catch(Exception e){Announce("Show in folder",e.Message,NoticeState.Error);}
 }
 void LibraryActions(DockPanel row,string path,bool split){
  Put(row,Btn("folder","",()=>RevealLibraryFile(path),32,32,Clear,"Show in folder",16),Dock.Right);
  Put(row,RemoveButton(path),split?Dock.Left:Dock.Right,4);
 }
 Button RemoveButton(string path){
  int category=section;
  var item=new LibraryEntry{path=path,directory=Directory.Exists(path)};
  return Btn("trash-2","",()=>RemoveLibrary(new[]{item},category),32,32,Clear,"Remove "+LibraryKind(category),16);
 }
 sealed class LibraryMove {
  public string source,saved;
  public bool directory;
  public void Move(bool restore){
   string from=restore?saved:source,to=restore?source:saved;
   if(directory)Directory.Move(from,to);else File.Move(from,to);
  }
 }
 static void MoveLibrary(List<LibraryMove> moves,bool restore){
  foreach(var move in moves){
   var destination=restore?move.source:move.saved;
   if(File.Exists(destination)||Directory.Exists(destination))throw new IOException("Already exists: "+Path.GetFileName(destination));
  }
  int done=0;
  try{foreach(var move in moves){move.Move(restore);done++;}}
  catch{
   var failures=new List<string>();
   while(done>0){
    var moved=moves[--done];
    try{moved.Move(!restore);}catch(Exception e){failures.Add(e.Message);}
   }
   if(failures.Count>0)throw new IOException("Rollback incomplete. "+string.Join(" ",failures));
   throw;
  }
 }
 void RemoveLibrary(LibraryEntry[] group,int category){
  if(busy){Announce("Mods","Wait for the current task to finish.",NoticeState.Info);return;}
  if(category!=section||group.Length==0)return;
  string folder=BrowserFolder,kind=LibraryKind(category);
  bool mod=category==0,many=group.Length>1;
  var trash=Path.Combine(GameDir,".slate-trash",Guid.NewGuid().ToString("N"));
  var moves=new List<LibraryMove>();
  var paths=new HashSet<string>(group.Select(x=>x.path),StringComparer.OrdinalIgnoreCase);
  var projects=new List<ModInfo>();
  var files=new List<ModInfo>();
  try{
   foreach(var item in group){
    string path=item.path,name=Path.GetFileName(path);
    if(!string.Equals(Path.GetDirectoryName(Path.GetFullPath(path)),Path.GetFullPath(folder),StringComparison.OrdinalIgnoreCase)||
       (mod?(item.directory||!Regex.IsMatch(name,@"\.jar(\.disabled)?$",RegexOptions.IgnoreCase)):
       !item.directory&&!name.EndsWith(category==4?".mrpack":".zip",StringComparison.OrdinalIgnoreCase)))throw new IOException("Refresh the library and try again.");
    string title=mod?ModFileName(path):name;
    var info=item.project??(mod?LocalInfo(JarBase(path)):null)??cached.Where(pair=>pair.Key.Contains("|"+kinds[category]+"|mr|")).SelectMany(pair=>pair.Value.items)
     .FirstOrDefault(m=>string.Equals("slate-"+m.id+(mod?".jar":category==4?".mrpack":".zip"),mod?JarBase(name):name,StringComparison.OrdinalIgnoreCase));
    var project=new ModInfo{id=name,title=info==null||string.IsNullOrWhiteSpace(info.title)?title:info.title,icon=info==null?"":info.icon};
    var file=new ModInfo{id=name,title=title};
    if(projects.Count<8&&!item.directory){
     if(mod&&(group.Length==1||string.IsNullOrEmpty(project.icon))){
      var local=new ModSelection{info=project,jar=path};
      ReadJarDetails(local);file.number=local.localVersion;
     }else if(!mod&&string.IsNullOrEmpty(project.icon)){
      try{
       using(var archive=System.IO.Compression.ZipFile.OpenRead(path)){
        var entry=archive.GetEntry("pack.png");
        if(entry!=null&&entry.Length>0&&entry.Length<=1000000){
         using(var stream=entry.Open())using(var bytes=new MemoryStream()){stream.CopyTo(bytes);project.icon=Convert.ToBase64String(bytes.ToArray());}
        }
       }
      }catch(InvalidDataException){}catch(IOException){}catch(UnauthorizedAccessException){}
     }
    }
    projects.Add(project);files.Add(file);
    moves.Add(new LibraryMove{source=path,saved=Path.Combine(trash,name),directory=item.directory});
    if(mod&&Regex.IsMatch(name,@"^slate-[a-zA-Z0-9_-]{1,80}\.jar(\.disabled)?$")){
     string note=Path.ChangeExtension(JarBase(path),"txt"),other=path==JarBase(path)?path+".disabled":JarBase(path);
     if(File.Exists(note)&&(!File.Exists(other)||paths.Contains(other))&&paths.Add(note))
      moves.Add(new LibraryMove{source=note,saved=Path.Combine(trash,Path.GetFileName(note))});
    }
   }
   string subject=many?group.Length+" items":projects[0].title;
   if(!ConfirmSelection(projects.ToArray(),files.ToArray(),category,group))return;
   Directory.CreateDirectory(trash);
   MoveLibrary(moves,false);
   if(view=="Mod detail")ModBack();else RefreshBrowser();
   var notice=new Bulletin(this,many?"Items removed":Friendly(kind)+" removed");
   notice.Set(subject,NoticeState.Success,"Undo",()=>{
    if(busy){Announce("Mods","Wait for the current task to finish.",NoticeState.Info);return;}
    try{
     MoveLibrary(moves,true);notice.Dismiss();
     if(folder==BrowserFolder&&(view=="Mods"||view=="Home"))RefreshBrowser();
    }catch(Exception ex){Announce("Could not restore selection",ex.Message,NoticeState.Error);}
   });
  }catch(Exception ex){Announce("Could not remove selection",ex.Message,NoticeState.Error);}
 }
 void LocalMods(StackPanel list,bool grid=false){
  var folder=Path.Combine(GameDir,"mods");Directory.CreateDirectory(folder);
  Space(Put(list,Word("Select a mod for preferences. Changes apply on the next Fabric launch.",Muted)),4,10);
  var paths=Directory.GetFiles(folder).Where(p=>Regex.IsMatch(p,@"\.jar(\.disabled)?$",RegexOptions.IgnoreCase)).OrderBy(ModFileName).ToList();
  if(paths.Count==0)Space(Put(list,Word("No mods installed for this version.",Muted)),12);
  var tiles=grid&&paths.Count>0?ModTiles(list):null;
  foreach(string file in paths){
   string path=file;
   var mod=LocalInfo(JarBase(path));
   if(tiles!=null){ModTile(tiles,mod,path,true);continue;}
   var item=BrowserRow(list);
   var row=Put(item,new DockPanel{Margin=new Thickness(14,0,16,0)});
   LibraryActions(row,path,false);
   var line=new DockPanel();
   var mark=Put(line,ModImage(mod,true),Dock.Left,12);
   var labels=Put(line,new StackPanel{VerticalAlignment=VerticalAlignment.Center});
   var name=Put(labels,Txt(mod.title,14,true));
   Space(Put(labels,Word(LocalCaption(mod,path),Muted,12)),3);
   BindLibraryEntry(item,mod,path);
   ModHit(row,line,name,mark,mod,path);
  }
 }
 void ModHit(DockPanel parent,DockPanel line,TextBlock name,FrameworkElement mark,ModInfo mod,string path){
  var hit=Put(parent,Btn("","",()=>OpenMod(mod,path,mark,name),double.NaN,double.NaN,Clear,
   (path==null?"View ":"Preferences for ")+mod.title));
  ((UI.MotionButton)hit).Quiet=true;
  OnIntent(hit,()=>WarmProject(mod),260);
  hit.Content=line;hit.Padding=new Thickness(0);hit.ToolTip=null;hit.HorizontalContentAlignment=HorizontalAlignment.Stretch;
  hit.VerticalContentAlignment=VerticalAlignment.Center;hit.Tag=mod;
 }
 void OpenMod(ModInfo mod,string jar,FrameworkElement mark,FrameworkElement name){
  if(mod.link!=""){ModLink(mod.link);return;}
  var selection=new ModSelection{info=mod,origin="Mods",jar=jar,tab=jar==null?"Description":"Preferences"};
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
   Glide(scale,ScaleTransform.ScaleXProperty,ratio,1,0,SlateTokens.Window);Glide(scale,ScaleTransform.ScaleYProperty,ratio,1,0,SlateTokens.Window);
   Glide(move,TranslateTransform.XProperty,start.X,0,0,SlateTokens.Window);Glide(move,TranslateTransform.YProperty,start.Y,0,0,SlateTokens.Window);
  };
 }
 static void ReadJarDetails(ModSelection selected){
  try{
   using(var archive=System.IO.Compression.ZipFile.OpenRead(selected.jar)){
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
   dialog.Loaded+=(s,e)=>{PickerZoom((FrameworkElement)dialog.Content,.965,SlateTokens.Window);editor.Focus();};
   dialog.ShowDialog();
  }catch(Exception ex){NoticeDialog(ex.Message);}
 }
 void ModPreferences(StackPanel list,ModSelection selected){
  string path=selected.jar;
  var row=Put(list,new DockPanel{Height=36});
  LibraryActions(row,path,false);
  Put(row,Txt("Installed file",15,true));
  Space(Put(list,ModText(ModFileName(path),Ink)),7,4);
  var summary=new[]{selected.localId,selected.localVersion,"Minecraft "+opt.version}.Where(n=>n!="");
  Put(list,ModText(string.Join("   ·   ",summary),Muted));
  if(selected.localDescription!="")Space(Put(list,ModText(selected.localDescription,Muted)),10,0);
  Space(Put(list,Rule(false)),16,16);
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
  if(target!=null)try{Process.Start(target);}catch(Exception ex){StatusNote(ex.Message,true);}
 }
 void ModParagraph(StackPanel list,string text,int size,bool heading){
  var block=Space(Put(list,ModText("",heading?Ink:"ControlText",size)),heading?14:2,heading?7:5);
  if(heading)block.FontWeight=FontWeights.SemiBold;
  block.LineHeight=size*1.48;
  // Parse links inside an emphasized paragraph before handing the text to the inline renderer.
  text=Regex.Replace(text,@"\*\*([^*\n]*\[[^\]\n]+\]\(https://[^\s)]+\)[^*\n]*)\*\*","$1");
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
  source=Regex.Replace(source,@"\[!\[([^\]\n]*)\]\(https://[^\s)]+\)\]\((https://[^\s)]+)\)",m=>
   "["+(m.Groups[1].Length>0?m.Groups[1].Value:"View link")+"]("+m.Groups[2].Value+")");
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
  var frame=Space(Put(list,new Border{Height=maxHeight,Background=B(Raised),CornerRadius=new CornerRadius(9),Child=Ghost(Placeholder.Image)}),0,12);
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
   // Use a wide description image when the project does not supply gallery photos.
   if(maxHeight==185&&!selection.artReady&&selection.project!=null&&selection.project.gallery.Length==0&&
      string.IsNullOrEmpty(selection.info.cover)&&bmp.PixelWidth>=480&&bmp.PixelHeight>=150&&projectArt!=null&&chosenMod==selection){
    projectArt.Background=new ImageBrush(bmp){Stretch=Stretch.UniformToFill};
    selection.artReady=true;Glide(projectArt,OpacityProperty,1,SlateTokens.Backdrop);
   }
   frame.Child=null;frame.Background=new ImageBrush(bmp){Stretch=Stretch.Uniform};
   Action resize=()=>frame.Height=Math.Min(maxHeight,Math.Max(50,frame.ActualWidth*bmp.PixelHeight/bmp.PixelWidth));
   frame.SizeChanged+=(s,e)=>{if(e.WidthChanged)resize();};resize();frame.ToolTip=title;
   frame.Cursor=Cursors.Hand;frame.MouseLeftButtonUp+=(s,e)=>ModLink(url);Arrive(frame,0,5,0,SlateTokens.Selection);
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
  Put(side,new Border{Height=18});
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
   var loading=Put(list,Ghost(Placeholder.Release,100));
   try{
    var matches=await Work("modcompatible",p.id);
    if(chosenMod!=selection)return;
    selection.compatible=matches.compatible??new string[0];list.Children.Remove(loading);
   }catch(Exception ex){list.Children.Remove(loading);Put(list,ModText(ex.Message,Muted));Put(list,Btn("refresh-cw","Retry",redraw,90,32,Raised));return;}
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
    for(int i=0;i<4;i++)Space(Put(rows,Ghost(Placeholder.Release,100)),0,8);
    var result=await Work("modreleases",p.id,string.Join(",",ids.Skip(page*12).Take(12)));
    if(chosenMod!=selection)return;
    builds=result.builds??new ModBuild[0];selection.builds[cacheKey]=builds;rows.Children.Clear();
   }
   if(builds.Length==0)Put(rows,Word("No releases found on this page.",Muted));
   foreach(var v in builds){
    var item=new StackPanel();
    Space(Put(rows,new Border{Child=item,Padding=new Thickness(16,12,16,12),Background=B(Raised),CornerRadius=new CornerRadius(Palette.Size("PanelRadius"))}),0,8);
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
  Space(Put(shell,header,Dock.Top),8,22,20,20);
  Arrive(header,0,5,0,SlateTokens.Selection);
  var nav=Space(Put(header,new DockPanel(),Dock.Top),0,8);
  Put(nav,Btn("left",selection.origin=="Home"?"Home":installed?"Installed":"Discover",ModBack,112,28,Clear),Dock.Left);
  Put(nav,Word("Minecraft "+opt.version+"   ·   "+(opt.fabric?"Fabric":"Vanilla"),Muted,12),Dock.Right).HorizontalAlignment=HorizontalAlignment.Right;
  var content=Put(header,new DockPanel());
  var mark=Put(content,new Border{Width=72,Height=72},Dock.Left,16);
  Action icon=()=>{var image=ModImage(mod,selection.jar!=null);image.Width=image.Height=72;image.Clip=new RectangleGeometry(new Rect(0,0,72,72),13,13);mark.Child=image;};
  icon();
  if(selection.jar==null){
   if(PackButton(mod)=="Folder")LibraryActions(content,PackPath(mod),false);
   else Put(content,Btn("download",PackButton(mod),()=>InstallMod(mod),117,38,Accent),Dock.Right).IsEnabled=!busy;
  }else{
   var badge=Put(content,Row(),Dock.Right);
   badge.VerticalAlignment=VerticalAlignment.Center;
   Put(badge,Icon("download",17,Green),Dock.Left,7);Put(badge,Word("Installed",Green));
  }
  var labels=Space(Put(content,new StackPanel{VerticalAlignment=VerticalAlignment.Center}),0,0,0,14);
  var title=Put(labels,Txt(mod.title,25,true));title.HorizontalAlignment=HorizontalAlignment.Left;
  var description=Space(Put(labels,ModText(mod.description==""?selection.localDescription:mod.description,"ControlText")),3,7);
  var stats=Put(labels,Row());
  Action metrics=()=>{
   stats.Children.Clear();
   if(mod.author!="")Put(stats,Word(mod.author,"ControlText",12),Dock.Left,18);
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
  var side=new StackPanel();var sideBox=Space(Put(shell,Scroll(side),Dock.Right),6,16,24,18);
  sideBox.Width=246;
  var center=new DockPanel();var centerBox=Space(Put(shell,center),0,16,18,0);
  var tabs=Space(Put(center,Row(),Dock.Top),0,10);
  tabs.Margin=new Thickness(0,0,0,16);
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
    Put(tabs,LibraryTab("",name,name==selection.tab,()=>{if(selection.tab!=name){selection.tab=name;display();}}),Dock.Left,SlateTokens.Unit);
   }
   if(selection.tab=="Preferences")ModPreferences(list,selection);
   else if(p==null){
    if(failure==null)Put(list,Ghost(Placeholder.Content,408));else Put(list,ModText(failure,Muted));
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
   if(Motion)Reveal(list,0,7,0,SlateTokens.Selection);
  };
  if(!managed){display();return;}
  try{
   ModProjectInfo project;
   if(!modCache.TryGetValue(mod.id,out project)){
    display();
    side.Children.Clear();Put(side,Ghost(Placeholder.Sidebar,270));
    if(mod.icon=="")mark.Child=Ghost(Placeholder.Image);
    project=await ProjectInfoAsync(mod);
   }
   if(chosenMod!=selection||shell.Parent!=launchBody)return;
   selection.project=project;ProjectBackdrop(selection,projectArt);title.Text=project.title;description.Text=project.description;
   mod.downloads=project.downloads;if(mod.icon==""){mod.icon=project.icon;icon();}
   metrics();ModSidebar(side,selection);display();
  }catch(Exception ex){
   if(chosenMod!=selection||shell.Parent!=launchBody)return;
   failure=ex.Message;side.Children.Clear();icon();Space(Put(side,ModText("Modrinth details unavailable.",Muted)),8);display();
  }
 }
}
