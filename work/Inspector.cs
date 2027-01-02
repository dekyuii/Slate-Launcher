using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Interop;
using System.Threading.Tasks;
using System.Collections.Generic;

partial class Slate {
 static readonly bool BlockTest=Environment.GetEnvironmentVariable("SLATE_BLOCK_TEST")=="yes";
 sealed partial class Studio {
  Inspection inspection;
  static string SpriteId(string k){
   if(k.StartsWith("ns/")&&k.IndexOf('/',3)>3){int slash=k.IndexOf('/',3);return k.Substring(3,slash-3)+":"+k.Substring(slash+1);}
   return "minecraft:"+k;
  }
  static string TexturePath(string k){return "assets/"+SpriteId(k).Replace(":","/textures/")+".png";}
  bool previewClosed;
  int failures;
  int savedSky=15,savedLamp,savedGamma,savedBiome;
  readonly Dictionary<string,float[]> viewpoints=new Dictionary<string,float[]>();
  readonly Dictionary<string,int> selections=new Dictionary<string,int>();
  static string Backend(string v){
   if(v=="1.21.6")return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"blocks");
   return v=="1.21.1"||v=="1.21.7"||v=="1.21.8"?Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"blocks",v):null;
  }
  static bool HasInspector(string v){return Backend(v)!=null&&File.Exists(Path.Combine(Backend(v),"runtime.txt"));}
  void BlockOpen(){
   if(live!=null){previewClosed=true;CloseScene();return;}
   if(!HasInspector(version)){host.NoticeDialog("No native preview backend for "+version+". Choose an installed backend (Java 1.21.1 inventory or 1.21.6 – 1.21.8) or keep painting in 2D.");return;}
   previewClosed=false;
   if(expanded)ExpandBrowser(false);
   if(BlockTest&&Environment.GetEnvironmentVariable("SLATE_VANILLA_TEST")!="yes"&&!File.Exists(Path.Combine(folder,"source.zip"))){
    string zipFile=Path.Combine(folder,"test.zip");
    using(var zip=System.IO.Compression.ZipFile.Open(zipFile,System.IO.Compression.ZipArchiveMode.Create)){
     var utf=System.Text.Encoding.UTF8;
     Write(zip,"assets/study/textures/block/test.png",Png(pic));
     Write(zip,"assets/study/models/block/child.json",utf.GetBytes("{'parent':'minecraft:block/cube_all','textures':{'all':'study:block/test'}}".Replace((char)39,'"')));
     Write(zip,"assets/study/blockstates/test.json",utf.GetBytes("{'variants':{'facing=east':{'model':'study:block/child','y':90}}}".Replace((char)39,'"')));
    }
    ReadPackZip(zipFile,folder);draft=Runner.Json().Deserialize<Draft>(File.ReadAllText(indexFile));
    using(var test=new System.IO.Compression.ZipArchive(new MemoryStream(PackBytes()))){
     if(test.GetEntry("assets/study/textures/block/test.png")==null)throw new Exception("Namespace export");
    }
   }
   live=new SceneData();splitScene=true;
   inspection=new Inspection(this);
   SizeStudio();inspection.Run();
  }
  void BlockStop(){
   var old=inspection;inspection=null;if(old!=null)old.Stop();
  }
  sealed class Inspection{
   [DllImport("interop.dll")] static extern int setup(ref IntPtr handle,out IntPtr surface);
   [DllImport("interop.dll")] static extern int consume();
   [DllImport("interop.dll")] static extern void cleanup();
   [DllImport("interop.dll")] static extern int sample([Out] uint[] pixels);
   static readonly System.Threading.SemaphoreSlim gate=new System.Threading.SemaphoreSlim(1,1);
   readonly Studio s;readonly Slate host;
   readonly D3DImage image=new D3DImage();
   readonly Grid view;readonly TextBlock status,message;
   readonly DockPanel toolbar;
   Process child;Stream pipe,response;
   volatile bool stopped,ready;bool inflight,dirty=true,paint=true,stand,spin;
   int index,sky,lamp,mode,action,biome,gamma,layer;
   float time;
   float speed=1;
   bool adjacent,moving,paused,gear,glint,paper,flat,focus,resetAtlas=true;
   int mip=4;
   public void Invalidate(){resetAtlas=true;Change();}
   public void Region(){if(focus)dirty=true;}
   string current="",kind="";
   string[] names=new string[0];
   readonly Border surfaceBox;
   readonly ImageBrush screen;
   readonly string[] modes={"Orbit","Inventory","Main hand","Off hand","Third person · right","Third person · left"};
   readonly string[] regions={"Plains","Forest","Taiga","Jungle","Desert"};
   Dictionary<string,string> files=new Dictionary<string,string>();
   float y=.65f,x=.48f,zoom=2.85f,px,py,ty=.65f,tx=.48f,tz=2.85f,tpx,tpy;
   Point last;bool pan;
   long previous,editAt;
   string failure="";
   readonly Stopwatch clock=Stopwatch.StartNew();
   readonly List<double> frames=new List<double>(),latencies=new List<double>(),render=new List<double>(),sharing=new List<double>();
   int testScene;
   int step;long lastFrame,startedAt;int[] restored;
   readonly TaskCompletionSource<bool> done=new TaskCompletionSource<bool>();
   static void Check(int h){if(h!=0)throw new Exception("Direct3D "+h.ToString("X"));}
   public Inspection(Studio owner){
    s=owner;host=s.host;
    fixture=BlockTest?0:host.opt.blockFixture;
    if(fixture<0||fixture>9||fixture==8)fixture=0;
    if(BlockTest||host.opt.entityFixture!=8)host.opt.entityFixture=0;
    room=Math.Max(0,Math.Min(4,host.opt.lightRoom));
    if(host.opt.previewCameras!=null)foreach(var entry in host.opt.previewCameras)if(entry.Value!=null&&entry.Value.Length==5)s.viewpoints[entry.Key]=entry.Value;
    var light=host.opt.previewLight;
    if(light!=null&&light.Length==4&&light.All(v=>v>=0)&&light[0]<=15&&light[1]<=15&&light[2]<=100&&light[3]<5){s.savedSky=light[0];s.savedLamp=light[1];s.savedGamma=light[2];s.savedBiome=light[3];}
    sky=s.savedSky;lamp=s.savedLamp;gamma=s.savedGamma;biome=s.savedBiome;
    var box=new DockPanel();s.sceneCard.Child=box;
    toolbar=Put(box,new DockPanel{Height=32,Margin=new Thickness(10,9,10,9)},Dock.Top);
    var footer=Put(box,new DockPanel{Margin=new Thickness(11,6,8,8),Height=32},Dock.Bottom);
    Put(footer,s.Tool("restore","Reset view",Reset),Dock.Right);
    Put(footer,s.Tool("plus","Zoom in",()=>Zoom(.88f)),Dock.Right);
    Put(footer,s.Tool("minus","Zoom out",()=>Zoom(1.14f)),Dock.Right);
    status=Put(footer,Word("Starting renderer…",Muted,12));
    view=Put(box,new Grid{Background=B("Canvas"),ClipToBounds=true,Margin=new Thickness(7,0,7,0),Cursor=Cursors.Hand,Focusable=true});
    RoundPicker(view,8);
    screen=new ImageBrush(image){Stretch=Stretch.UniformToFill};surfaceBox=Put(view,new Border{Background=screen});
    RenderOptions.SetBitmapScalingMode(surfaceBox,BitmapScalingMode.HighQuality);
    message=Put(view,Word("Preparing Minecraft "+s.version+"…",Muted,13));
    message.HorizontalAlignment=HorizontalAlignment.Center;
    message.VerticalAlignment=VerticalAlignment.Center;message.TextWrapping=TextWrapping.Wrap;message.Margin=new Thickness(16);
    view.MouseDown+=(o,e)=>{if(e.ChangedButton==MouseButton.Left||e.ChangedButton==MouseButton.Right||e.ChangedButton==MouseButton.Middle){
      last=e.GetPosition(view);view.Focus();view.CaptureMouse();pan=e.ChangedButton!=MouseButton.Left||Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
      if(spin){spin=false;Tools();}e.Handled=true;}};
    view.MouseMove+=(o,e)=>{
     if(!view.IsMouseCaptured||Hand)return;
     var next=e.GetPosition(view);var d=next-last;last=next;
     if(pan){var scale=.728*zoom/Math.Max(1,view.ActualHeight);tpx=Clamp(tpx+d.X*scale,-3,3);tpy=Clamp(tpy-d.Y*scale,-3,3);}
     else{ty+=(float)d.X*.009f;tx=Clamp(tx+d.Y*.009,-1.56,1.56);}
    };
    view.MouseUp+=(o,e)=>{view.ReleaseMouseCapture();e.Handled=true;};
    view.MouseWheel+=(o,e)=>{Zoom((float)Math.Pow(.88,e.Delta/120.0));e.Handled=true;};
    view.SizeChanged+=(o,e)=>dirty=true;
    view.IsVisibleChanged+=(o,e)=>dirty=true;
    image.IsFrontBufferAvailableChanged+=(o,e)=>dirty=true;
    Change();Tools();host.Closed+=OnClose;
   }
   static float Clamp(double v,double lo,double hi){return (float)Math.Max(lo,Math.Min(hi,v));}
   int outfit;
   bool Hand{get{return kind=="Item"&&(mode==2||mode==3);}}
   void Zoom(float k){if(!Hand)tz=Clamp(tz*k,.55,14);}
   void Remember(){
    if(kind=="")return;
    s.viewpoints[CameraKey]=new[]{ty,tx,tz,tpx,tpy};
   }
   void Defaults(bool read){
    float[] p;
    if(read&&s.viewpoints.TryGetValue(CameraKey,out p)){ty=p[0];tx=p[1];tz=p[2];tpx=p[3];tpy=p[4];}
    else{
     tx=kind=="Entity"?.11f:kind=="Item"||kind.StartsWith("Inventory")?0:.48f;
     ty=kind=="Entity"?.32f:kind=="Item"||kind.StartsWith("Inventory")?0:.65f;
     tpx=tpy=0;tz=kind=="Entity"?4.8f:kind=="Item"||kind.StartsWith("Inventory")?2.4f:stand||adjacent?5.4f:2.85f;
    }
    if(Scene!=0&&(!read||!s.viewpoints.ContainsKey(CameraKey))){tx=.33f;ty=.32f;tz=Scene==8?5.7f:9.1f;}
    if(!BlockTest){y=ty;x=tx;px=tpx;py=tpy;zoom=tz;}
    dirty=true;
   }
   void Reset(){Defaults(false);spin=false;Tools();}
   void Update(){dirty=true;Tools();}
   void Choose(int i){
    action=0;paused=false;index=i;s.selections[current]=i;paint=true;Update();
   }
   void Models(Button b,int page){
    var menu=names.Select((name,i)=>ActPair((index==i?"✓  ":"")+name.Replace("_"," "),()=>Choose(i))).Skip(page*12).Take(12).ToList();
    if(names.Length>24){
     var groups=names.Select((n,i)=>new {Title=n.Split('·')[0].Trim().Split('#')[0],Index=i}).GroupBy(g=>g.Title).Select(g=>g.First()).ToArray();
     if(groups.Length>1&&groups.Length<=24)menu.Insert(0,ActPair("Jump to model",()=>host.Popup(b,groups.Select(g=>ActPair(g.Title.Replace("_"," "),()=>Choose(g.Index))))));
    }
    if(page>0)menu.Insert(0,ActPair("Previous models",()=>Models(b,page-1)));
    if((page+1)*12<names.Length)menu.Add(ActPair("More models  ·  "+(page+1)+" / "+((names.Length+11)/12),()=>Models(b,page+1)));
    if(menu.Count>0)host.Popup(b,menu);
   }
   readonly string[] rooms={"Manual samples","Open sky","Torch room","Glowstone room","Sealed room"};
   int room;
   readonly string[] scenes={"Neutral studio","Material lab","Lighting chamber","Transparency lab","Overworld materials","Nether materials","End materials","Interior build","Equipment studio","Redstone lab"};
   int fixture;
   int Scene {get{return kind=="Entity"?host.opt.entityFixture:kind=="Block"?fixture:0;}}
   string CameraKey {get{return kind+mode+(Scene==0?"":"/"+Scene);}}
   void SceneMenu(Button b){
    var choices=Enumerable.Range(0,scenes.Length).Where(i=>i==0||(kind=="Entity"?i==8:i!=8));
    host.Popup(b,choices.Select(i=>ActPair((Scene==i?"✓  ":"")+scenes[i],()=>{
     Remember();
     if(kind=="Entity")host.opt.entityFixture=i;
     else{
      fixture=host.opt.blockFixture=i;stand=false;adjacent=i==1||i==3;
      room=host.opt.lightRoom=i==2?4:i==0?0:1;
     }
     Defaults(true);Tools();
    })));
   }
   void SetLight(int a,int b){room=host.opt.lightRoom=0;sky=s.savedSky=a;lamp=s.savedLamp=b;dirty=true;}
   void Lights(Button b){
    host.Popup(b,new[]{
     ActPair("Block scene · "+rooms[room],()=>host.Popup(b,rooms.Select((n,i)=>ActPair((i==room?"✓  ":"")+n,()=>{room=host.opt.lightRoom=i;dirty=true;})))),
     ActPair("Daylight",()=>SetLight(15,0)),ActPair("Sunset",()=>SetLight(10,0)),
     ActPair("Night",()=>SetLight(4,0)),ActPair("Underground",()=>SetLight(0,12)),
     ActPair("Sky light · "+sky,()=>host.Popup(b,Enumerable.Range(0,16).Reverse().Select(i=>ActPair((i==sky?"\u2713  ":"")+i,()=>SetLight(i,lamp))))),
     ActPair("Block light · "+lamp,()=>host.Popup(b,Enumerable.Range(0,16).Select(i=>ActPair((i==lamp?"\u2713  ":"")+i,()=>SetLight(sky,i))))),
     ActPair("Brightness · "+gamma+"%",()=>host.Popup(b,Enumerable.Range(0,11).Select(i=>ActPair((i*10==gamma?"\u2713  ":"")+i*10+"%",()=>{gamma=s.savedGamma=i*10;dirty=true;})))),
     ActPair("Mipmaps · "+mip,()=>host.Popup(b,Enumerable.Range(0,5).Select(i=>ActPair((i==mip?"\u2713  ":"")+i,()=>{mip=i;dirty=true;})))),
     ActPair("Biome · "+regions[biome],()=>host.Popup(b,regions.Select((n,i)=>ActPair((biome==i?"\u2713  ":"")+n,()=>{biome=s.savedBiome=i;dirty=true;})))),
     ActPair(paper?"Dark background":"Light background",()=>{paper=!paper;dirty=true;})});
   }
   void Options(Button b){
    var menu=new[]{ActPair((spin?"\u2713  ":"")+"Auto orbit",()=>{spin=!spin;Update();})}.ToList();
    if(Hand)menu.Clear();
    if(kind=="Block")menu.Add(ActPair(action==7?"Stop break stages":"Play break stages",()=>{action=action==7?0:7;time=0;paused=false;Update();}));
    if(kind=="Block"&&Scene==0)menu.Add(ActPair(stand?"Hide stone base":"Show stone base",()=>{stand=!stand;Reset();}));
    if(kind=="Block")menu.Add(ActPair(adjacent?"Hide neighbours":"Show neighbours",()=>{adjacent=!adjacent;Reset();}));
    if(kind=="Block")menu.Add(ActPair(flat?"Enable smooth lighting":"Disable smooth lighting",()=>{flat=!flat;Update();}));
    if(kind=="Item"){
     menu.AddRange(modes.Select((n,i)=>ActPair((mode==i?"✓  ":"")+n,()=>{Remember();mode=i;action=0;spin=false;Defaults(true);Update();})));
     if(layer==6||s.version=="1.21.6"&&mode==2&&(current=="item/apple"||current=="item/potion"))menu.Add(ActPair(action==3?"Stop use":layer==6?"Charge":"Use item",()=>{action=action==3?0:3;paused=false;time=0;Update();}));
     if(Hand){
      menu.Add(ActPair(action==1?"Idle":"Swing",()=>{action=action==1?0:1;paused=false;Update();}));
      menu.Add(ActPair(action==5?"Stop equip":"Equip",()=>{action=action==5?0:5;time=0;paused=false;Update();}));
     }
    }
    if(kind=="Entity"){
     if(index>=names.Length)return;
     string key=names[index];
     if(focus||!s.selection.IsEmpty)menu.Add(ActPair(focus?"Show full model":"Isolate selected faces",()=>{focus=!focus&&!s.selection.IsEmpty;dirty=true;}));
     if(key.StartsWith("player")||key.StartsWith("elytra")||key.Contains("armor"))menu.Add(ActPair(key.EndsWith("#main")&&key.StartsWith("player")?(gear?"Hide diamond armour":"Show diamond armour"):(gear?"Hide player":"Show player"),()=>{gear=!gear;Update();}));
     if(key=="shield#main"&&s.version=="1.21.6")menu.Add(ActPair(action==6?"Inspect shield":"Block in first person",()=>{action=action==6?0:6;Update();}));
     if(key=="player#main"||key=="player_slim#main"){
      menu.Add(ActPair("Equipment",()=>host.Popup(b,new[]{"Elytra","Main hand · Sword","Off hand · Torch","Cape"}.Take(s.draft.files.ContainsKey("entity/cape")?4:3).Select((label,i)=>ActPair(((outfit&(1<<i))!=0?"✓  ":"")+label,()=>{outfit^=1<<i;if(i==0)outfit&=~8;if(i==3)outfit&=~1;Update();})))));
     }
     if(layer==5&&key.Contains("chest"))menu.AddRange(new[]{"Closed","Open and close","Open"}.Select((n,i)=>ActPair((action==i?"✓  ":"")+n,()=>{action=i;paused=false;Update();})));
     if(layer==3)menu.AddRange(new[]{"Idle","Walk","Crouch","Sprint","Mine"}.Take(key.StartsWith("player")||key.StartsWith("zombie")?5:2).Select((n,i)=>ActPair((action==i?"✓  ":"")+n,()=>{action=i;paused=false;Update();})));
    }
    if(kind=="Item"||kind=="Entity")menu.Add(ActPair(glint?"Hide glint":"Show glint",()=>{glint=!glint;Update();}));
    if(moving||paused)menu.Add(ActPair("Playback · "+speed+"×",()=>{speed=speed==1f?.5f:speed==.5f?.25f:1f;Update();}));
    if(moving||paused)menu.Add(ActPair(paused?"Resume animation":"Pause animation",()=>{paused=!paused;Update();}));
    host.Popup(b,menu);
   }
   void Tools(){
    toolbar.Children.Clear();
    Put(toolbar,s.Tool("x","Close preview",s.BlockOpen),Dock.Right);
    Put(toolbar,s.Tool("panel-right",s.splitScene?"Browse textures":"Paint beside preview",()=>{s.SetSplit();Tools();}),Dock.Right);
    Button light=null,more=null,scenesButton=null;
    if(kind=="Block"||kind=="Entity")scenesButton=Put(toolbar,s.Tool("layers","Scenes · "+scenes[Scene],()=>SceneMenu(scenesButton)),Dock.Right);
    if(s.version!="1.21.1")light=Put(toolbar,s.Tool("sunlight","Lighting and biome",()=>Lights(light)),Dock.Right);
    more=Put(toolbar,s.Tool("settings","View and animation",()=>Options(more)),Dock.Right);
    screen.Stretch=Hand?Stretch.Uniform:Stretch.UniformToFill;
    string title=names.Length<=index?"Preview":names[index].Replace("_"," ").Replace("#main","");
    if(title.Length>0)title=char.ToUpperInvariant(title[0])+title.Substring(1);
    if(names.Length<2)Put(toolbar,Word(title,Ink,13));
    else{
     var button=Put(toolbar,host.PickButton(title,"box",double.NaN,b=>Models(b,index/12)));
     button.Height=30;button.Margin=new Thickness(0,0,6,0);button.MinWidth=0;((TextBlock)((DockPanel)button.Content).Children[2]).TextTrimming=TextTrimming.CharacterEllipsis;button.ToolTip=title+"  ·  "+names.Length+" models";
    }
   }
   public void Change(){
    if(stopped)return;
    if(current!=s.key){
     Remember();current=s.key;resetAtlas=true;focus=false;kind="";mode=action=0;gear=glint=paused=spin=moving=stand=adjacent=false;
     names=new string[0];s.selections.TryGetValue(current,out index);Tools();
     surfaceBox.Visibility=Visibility.Hidden;message.Visibility=Visibility.Visible;message.Text="Loading model…";
    }
    dirty=paint=true;editAt=clock.ElapsedTicks;
   }
   void OnClose(object o,EventArgs e){Stop();}
   void Fail(string msg){
    if(stopped)return;
    status.Text="Renderer unavailable";message.Visibility=Visibility.Visible;
    message.Text=msg;message.ToolTip=failure;
    if((!BlockTest||recovery)&&child!=null&&s.failures++<1){
     if(BlockTest)File.WriteAllText("recovery.txt","Restarting after "+msg);
     host.Dispatcher.BeginInvoke(new Action(()=>{if(!stopped&&s.inspection==this&&s.Visible){s.CloseScene();s.BlockOpen();}}));return;
    }
    if(BlockTest){ready=false;File.WriteAllText("block-failure.txt",msg+"\n"+failure);host.Close();}
   }
   public async void Run(){
    await gate.WaitAsync();
    bool allocated=false;
    try{
     if(stopped)return;
     var dir=Backend(s.version);
     var paths=File.ReadAllLines(Path.Combine(dir,"runtime.txt"));
     if(paths.Length<3||!File.Exists(paths[0])||!Directory.Exists(paths[1])||!File.Exists(paths[2]))
      throw new IOException("Native preview needs the configured Java 21 runtime and "+s.version+" resources.");
     var expected=s.version=="1.21.1"?"30C73B1C5DA787909B2F73340419FDF13B9DEF88":s.version=="1.21.6"?"740A125B83DD3447FEAA3C5E891EAD7FBB21AE28":s.version=="1.21.7"?"A2DB1EA98C37B2D00C83F6867FB8BB581A593E07":"A19D9BADBEA944A4369FD0059E53BF7286597576";
     bool verified=await Task.Run(()=>{using(var sha=System.Security.Cryptography.SHA1.Create())using(var jar=File.OpenRead(paths[2]))return BitConverter.ToString(sha.ComputeHash(jar)).Replace("-","")==expected;});
     if(stopped)return;
     if(!verified)throw new IOException("Minecraft client mismatch for "+s.version+". Preview stopped.");
     if((s.draft.prefix??"").IndexOfAny(new[]{'"','\\','\r','\n'})>=0)throw new IOException("Invalid resource pack prefix.");
     IntPtr handle=IntPtr.Zero,surface;allocated=true;Check(setup(ref handle,out surface));
     image.Lock();try{image.SetBackBuffer(D3DResourceType.IDirect3DSurface9,surface);}finally{image.Unlock();}
     string args="\"-Dslate.jar="+paths[2]+"\" \"-Dslate.folder="+s.folder+"\" \"-Dslate.prefix="+s.draft.prefix+"\" -Xms96m -Xmx640m -XX:+UseG1GC -cp \""+dir+";"+paths[1]+"/*;"+paths[2]+"\" lab.Probe "+handle.ToInt64()+" \""+Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"interop.dll")+"\"";
     if(BlockTest)args="-Dslate.validate=true \"-Dslate.result="+Environment.CurrentDirectory+"\" "+args;
     if(BlockTest)args+=" test \""+Environment.CurrentDirectory+"\"";var psi=new ProcessStartInfo(paths[0],args){UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardInput=true,RedirectStandardError=true,CreateNoWindow=true,WorkingDirectory=dir};
     child=new Process{StartInfo=psi};
     child.ErrorDataReceived+=(o,e)=>{if(e.Data!=null){var t=failure+e.Data+"\n";failure=t.Length>4096?t.Substring(t.Length-4096):t;}};
     child.Start();child.BeginErrorReadLine();pipe=child.StandardInput.BaseStream;response=child.StandardOutput.BaseStream;
     var init=Task.Run(()=>response.ReadByte());
     if(await Task.WhenAny(init,Task.Delay(60000))!=init||await init!=1)throw new IOException("Could not start the block renderer. Check the runtime paths and graphics driver.");
     if(stopped)return;
     ready=true;previous=clock.ElapsedTicks;if(BlockTest)CompositionTarget.Rendering+=Presented;
     new System.Threading.Thread(Pace){IsBackground=true,Name="Slate frame clock"}.Start();
     await done.Task;
    }catch(Exception ex){Fail(ex.Message);}
    finally{
     CompositionTarget.Rendering-=Presented;ready=false;
     if(child!=null){
      try{var p=child;if(inflight&&!p.HasExited)p.Kill();if(pipe!=null)pipe.Close();if(!p.WaitForExit(200))p.Kill();}catch{}
      child.Dispose();child=null;
     }
     if(allocated){
      image.Lock();try{image.SetBackBuffer(D3DResourceType.IDirect3DSurface9,IntPtr.Zero);}finally{image.Unlock();}
      cleanup();
     }
     gate.Release();
    }
   }
   public void Stop(){
    if(stopped)return;Remember();stopped=true;
    if(!BlockTest){host.opt.previewCameras=s.viewpoints;host.opt.previewLight=new[]{sky,lamp,gamma,biome};try{host.SaveLaunch();}catch(IOException){s.Note("Could not save preview preferences.");}}
    host.Closed-=OnClose;CompositionTarget.Rendering-=Presented;
    if(child!=null&&!ready)try{child.Kill();}catch{}
    done.TrySetResult(true);
   }
   static float Ease(ref float v,float target,float k){
    if(Math.Abs(v-target)<.00015f)v=target;else v+=(target-v)*k;
    return v;
   }
   double Ms(long ticks){return ticks*1000.0/Stopwatch.Frequency;}
   [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern IntPtr CreateWaitableTimerExW(IntPtr attr,string name,uint flags,uint access);
   [DllImport("kernel32.dll")]static extern bool SetWaitableTimer(IntPtr timer,ref long time,int period,IntPtr callback,IntPtr argument,bool resume);
   [DllImport("kernel32.dll")]static extern int WaitForSingleObject(IntPtr handle,uint millis);
   [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr handle);
   int queued;volatile bool idle;
   void Pace(){
    IntPtr timer=CreateWaitableTimerExW(IntPtr.Zero,null,2,0x1f0003);
    try{
     double deadline=Ms(clock.ElapsedTicks);
     while(!stopped&&ready){
      double ms=Ms(clock.ElapsedTicks);
      long due=-(long)((deadline-ms)*10000);
      if(due<0){
       if(timer!=IntPtr.Zero&&SetWaitableTimer(timer,ref due,0,IntPtr.Zero,IntPtr.Zero,false))WaitForSingleObject(timer,200);
       else System.Threading.Thread.Sleep((int)(-due/10000));
      }
      if(stopped||!ready||host.Dispatcher.HasShutdownStarted)return;
      deadline=(ms>deadline+18?ms:deadline)+(idle?100:1000.0/60);
      if(System.Threading.Interlocked.Exchange(ref queued,1)==0){
       host.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Render,new Action(()=>{
        System.Threading.Interlocked.Exchange(ref queued,0);Tick();
       }));
      }
     }
    }finally{if(timer!=IntPtr.Zero)CloseHandle(timer);}
   }
   void Presented(object sender,EventArgs e){
    if(nextEdit!=0){if(step>131)display.Add(Ms(clock.ElapsedTicks-nextEdit));nextEdit=0;}
   }
   void Tick(){
    if(stopped||!ready)return;
    if(inflight){
     if(Ms(clock.ElapsedTicks-startedAt)>15000){ready=false;Fail("Renderer timed out");done.TrySetResult(true);}
     return;
    }
    if(child!=null&&child.HasExited){ready=false;Fail("Renderer stopped");done.TrySetResult(true);return;}
    var win=Window.GetWindow(view);
    idle=!view.IsVisible||!image.IsFrontBufferAvailable||win==null||win.WindowState==WindowState.Minimized;
    if(idle)return;
    long now=clock.ElapsedTicks;
    double dt=Math.Min(.05,Ms(now-previous)*.001);
    previous=now;
    if(BlockTest){try{if(!Exercise())return;}catch(Exception ex){Fail(ex.ToString());return;}}
    if(spin)ty+=(float)dt*.52f;
    if(!paused)time+=(float)dt*speed;
    if(!dirty&&!moving&&y==ty&&x==tx&&zoom==tz&&px==tpx&&py==tpy)return;
    float k=host.Motion?(float)(1-Math.Exp(-23*dt)):1;
    Ease(ref y,ty,k);Ease(ref x,tx,k);Ease(ref zoom,tz,k);Ease(ref px,tpx,k);Ease(ref py,tpy,k);
    dirty=false;
    if(s.pic==null||s.composite==null)return;
    int dim=s.pic.w;
    var pixels=paint?s.composite:null;
    long changed=editAt;paint=false;
    float scale=(float)Math.Max(1,view.ActualHeight/Math.Max(1,view.ActualWidth));
    Frame(index,dim,pixels,y,x,Hand||BlockTest?zoom:zoom*scale,px,py,stand,sky,lamp,changed);
   }
   static void Number(Stream stream,float v){
    var bytes=BitConverter.GetBytes(v);Array.Reverse(bytes);stream.Write(bytes,0,4);
   }
   static void Short(Stream output,int n){output.WriteByte((byte)(n>>8));output.WriteByte((byte)n);}
   static void Integer(Stream output,int n){Short(output,n>>16);Short(output,n);}
   static void Text(Stream output,string val){
    var bytes=System.Text.Encoding.UTF8.GetBytes(val??"");Integer(output,bytes.Length);output.Write(bytes,0,bytes.Length);
   }
   static void Pixels(Stream output,int[] data){
    byte[] buf=new byte[data.Length*4];Buffer.BlockCopy(data,0,buf,0,buf.Length);
    for(int j=0;j<buf.Length;j+=4)Array.Reverse(buf,j,4);output.Write(buf,0,buf.Length);
   }
   byte[] Read(int n){
    if(n<0||n>4194304)throw new IOException("Invalid renderer response");
    var data=new byte[n];for(int p=0;p<n;){int got=response.Read(data,p,n-p);if(got==0)throw new EndOfStreamException("Minecraft renderer stopped.");p+=got;}return data;
   }
   void Companion(string id){
    string path;Picture pic=null;
    if(files.TryGetValue(id,out path))try{pic=ReadPaint(path);}catch(IOException){}
    using(var output=new MemoryStream()){
     Integer(output,pic==null?0:pic.w);
     if(pic!=null){Integer(output,pic.h);Text(output,pic.meta);Pixels(output,Composite(pic));}
     output.WriteTo(pipe);pipe.Flush();
    }
   }
   async void Frame(int i,int n,int[] data,float a,float b,float r,float dx,float dy,bool floor,int sun,int light,long changed){
    startedAt=clock.ElapsedTicks;inflight=true;
    try{
     string id=current,meta=s.pic.meta,reply="";
     var region=focus?s.selection:Int32Rect.Empty;
     if(region.IsEmpty)region=new Int32Rect(0,0,0,0);
     int h=s.pic.h,flags=(resetAtlas?128:0)|(data!=null?1:0)|(floor?2:0)|(gear?4:0)|(glint?8:0)|(paused?16:0)|(paper?32:0)|(BlockTest&&step<=82?64:0);
     byte[] options={(byte)(kind=="Entity"||current.StartsWith("entity/player/")?outfit:mode),(byte)action,(byte)sun,(byte)light,(byte)(biome+8*(BlockTest?testScene:Scene)),(byte)gamma,(byte)(mip*2+(flat?1:0)+(adjacent?16:0)+room*32)};
     float t=time;
     if(resetAtlas||names.Length==0){
      resetAtlas=false;files.Clear();
      foreach(var entry in s.draft.files)files[SpriteId(entry.Key)]=s.FileFor(entry.Value);
     }
     var timings=await Task.Run(()=>{
      using(var bytes=new MemoryStream()){
       bytes.WriteByte((byte)flags);Short(bytes,i);Short(bytes,n);Short(bytes,h);
       bytes.Write(options,0,options.Length);Short(bytes,region.X);Short(bytes,region.Y);Short(bytes,region.Width);Short(bytes,region.Height);
       foreach(float value in new[]{a,b,r,dx,dy,t})Number(bytes,value);
       Text(bytes,SpriteId(id));
       if(data!=null){Text(bytes,meta);Pixels(bytes,data);}
       bytes.WriteTo(pipe);pipe.Flush();
      }
      for(;;){
       var ack=Read(20);Array.Reverse(ack);
       reply=System.Text.Encoding.UTF8.GetString(Read(BitConverter.ToInt32(ack,0)));
       if(BitConverter.ToInt64(ack,12)!=-1)return new[]{BitConverter.ToInt64(ack,12),BitConverter.ToInt64(ack,4)};
       Companion(reply);
      }
     });
     if(stopped||!ready)return;
     var parts=reply.Split('\t');
     if(parts[0]=="Error"){
      if(id!=current||resetAtlas)return;
      moving=spin=false;paint=resetAtlas=true;names=new string[0];kind="";Tools();
      message.Text=parts[1];message.Visibility=Visibility.Visible;surfaceBox.Visibility=Visibility.Hidden;status.Text="Preview unavailable";
      if(BlockTest&&step!=44)throw new IOException(id+" "+reply+" "+failure);
      return;
     }
     image.Lock();
     try{Check(consume());image.AddDirtyRect(new Int32Rect(0,0,960,540));}
     finally{image.Unlock();}
     if(id!=current||resetAtlas)return;
     if(parts.Length>3){
      names=parts.Skip(3).ToArray();if(index>=names.Length)index=0;
      if(kind!=parts[0]){if(kind!=""){Remember();mode=action=0;gear=glint=stand=false;dirty=true;}kind=parts[0];if(!BlockTest){adjacent=Scene==1||Scene==3;Defaults(true);}}
     }
     moving=parts[1]=="1";layer=int.Parse(parts[2]);if(parts.Length>3)Tools();
     message.Visibility=Visibility.Collapsed;surfaceBox.Visibility=Visibility.Visible;
     status.Text=kind.StartsWith("Inventory")?kind:(Scene==0?"":scenes[Scene]+"   ·   ")+(kind=="Block"?new[]{"Opaque","Cutout","Translucent"}[layer]:kind=="Item"?modes[mode]:kind)+(room>0&&(kind=="Block"||kind=="Liquid")?"   ·   "+rooms[room]:"   ·   Sky "+sun+"   ·   Block "+light);
     status.ToolTip=Hand?"First-person projection · 70°":"Drag to orbit · Shift + drag to pan · Scroll to zoom";
     if(BlockTest)Measure(changed,timings);
    }catch(Exception ex){if(!stopped&&ready){ready=false;Fail(ex.Message);}done.TrySetResult(true);}
    finally{inflight=false;}
   }
   long nextEdit;
   readonly List<double> display=new List<double>();
   string memory="";
   uint[] reference;
   void Shot(string filename){
    var rgb=new uint[960*540];Check(sample(rgb));
    var raw=File.ReadAllBytes("direct-"+(step-1)+".raw");
    int different=0;
    for(int j=0;j<rgb.Length;j++)if((rgb[j]&0xffffff)!=(BitConverter.ToUInt32(raw,j*4)&0xffffff))different++;
    File.AppendAllText("accuracy.txt",filename+" mismatches "+different+" / "+rgb.Length+"\n");
    if(different>0)throw new InvalidDataException("Native frame mismatch");
    if(rgb.Distinct().Take(2).Count()<2)throw new Exception("Blank preview "+filename);
    if(filename=="baseline")reference=rgb;
    else if(reference!=null){
     int changed=0;
     for(int j=0;j<rgb.Length;j++)if(rgb[j]!=reference[j])changed++;
     File.AppendAllText("accuracy.txt",filename+" changed vs baseline "+changed+"\n");
     if((filename=="restored")!=(changed==0))throw new InvalidDataException("Unexpected difference "+filename);
    }
    var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();
    encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(System.Windows.Media.Imaging.BitmapSource.Create(960,540,96,96,PixelFormats.Bgr32,null,rgb,3840)));
    using(var f=File.Create(filename+".png"))encoder.Save(f);
   }
   readonly string subject=Environment.GetEnvironmentVariable("SLATE_TEST_SUBJECT")??"block";
   readonly bool recovery=Environment.GetEnvironmentVariable("SLATE_TEST_RECOVERY")=="yes";
   readonly int endStep=Environment.GetEnvironmentVariable("SLATE_TEST_LONG")=="yes"?7330:1330;
   long pauseUntil;
   bool Exercise(){
    if(step==30&&clock.ElapsedMilliseconds<pauseUntil)return false;
    string[] samples={"block/diamond_ore","block/stone","block/oak_planks","block/oak_trapdoor","block/glass","block/red_stained_glass","block/grass_block_top","block/oak_log","block/oak_leaves","block/sea_lantern","item/diamond_sword","item/apple","item/diamond_sword","item/diamond_sword","item/diamond_sword","entity/player/wide/steve","entity/player/slim/alex","entity/zombie/zombie","entity/creeper/creeper","entity/equipment/humanoid/diamond","entity/equipment/wings/elytra","ns/study/block/test","item/bow","block/oak_planks","block/stone","block/grass_block_top","block/grass_block_top","entity/cow/temperate_cow","entity/player/wide/steve","block/sea_lantern","block/sea_lantern","block/lava_still","block/stone","block/glass","block/oak_leaves","entity/chest/normal","entity/bed/red","entity/shield_base","entity/banner_base","block/water_still","block/lava_still","block/stone","item/bow","block/diamond_ore","block/diamond_ore","block/stone","block/stone","block/stone","block/glowstone","block/torch","item/diamond_sword","item/diamond_sword","item/apple","item/potion","item/bow","item/crossbow_standby","entity/shield_base","entity/player/wide/steve","block/stone","block/stone","item/diamond_sword","entity/player/wide/steve","block/diamond_ore"};
    bool legacy=s.version=="1.21.1";
    if(Environment.GetEnvironmentVariable("SLATE_VANILLA_TEST")=="yes")samples[21]="block/stone";
    if(!legacy&&Environment.GetEnvironmentVariable("SLATE_TEST_SCENES")=="yes")
     samples=samples.Take(62).Concat(new[]{"block/quartz_block_side","block/stone","block/glass","block/oak_planks","block/nether_bricks","block/purpur_block","block/bookshelf","entity/player/wide/steve","block/redstone_lamp","block/diamond_ore"}).ToArray();
    if(legacy)samples=new[]{"block/diamond_ore","block/stone","block/oak_planks","block/glass","item/diamond_sword","item/apple","block/diamond_ore"};
    if(step<samples.Length){
     if(step>0&&step!=44)Shot("asset"+(step-1));
     if(step==44&&status.Text!="Preview unavailable")throw new Exception("Expected invalid asset warning");
     if(step>32&&step!=44&&status.Text=="Preview unavailable")throw new Exception("Failed "+samples[step-1]);
     if(step==31&&File.ReadAllBytes("asset29.png").SequenceEqual(File.ReadAllBytes("asset30.png")))throw new Exception("No sprite change");
     if(step==29)pauseUntil=clock.ElapsedMilliseconds+120;
     if(step==1)host.LaunchShot(host,"inspector");
     if(step==16)host.LaunchShot(host,"player");
     if(!s.entries.ContainsKey(samples[step])&&!s.draft.files.ContainsKey(samples[step]))throw new Exception("Missing "+samples[step]);
     if(s.version!="1.21.1"&&step==10&&!moving)throw new Exception("No animation ticker");
     if(s.version!="1.21.1"&&step==23&&names.Length<4)throw new Exception("Missing bow states");
     s.Select(samples[step]);Change();
     if(step==23)index=1;
     if(step==27)index=1;
     adjacent=step==24;stand=step==24;biome=step==26?4:0;gamma=step==26?60:0;
     y=ty=legacy?0:step>=15&&step<=20?.32f:step>=10&&step<=14?0:.65f;
     x=tx=legacy?0:step>=15&&step<=20?.1f:step>=10&&step<=14?0:.48f;
     zoom=tz=step>=15&&step<=20?4.2f:2.85f;
     gear=step==19||step==20;mode=step==12?2:step==13?3:step==14?1:0;glint=step==14;
     if(step==24)zoom=tz=5.4f;
     if(step==27||step==28){zoom=tz=4.2f;y=ty=.38f;x=tx=.11f;action=1;}
     if(step==28){focus=true;s.selection=new Int32Rect(8,8,8,8);}
     if(step>=32&&step<=34){zoom=tz=4f;y=ty=x=tx=0;py=tpy=-.12f;}
     if(step==35)action=2;
     if(step>=35&&step<=38)zoom=tz=4.2f;
     if(step==41)py=tpy=0;
     if(step==42){action=3;time=.9f;}
     if(step>=45&&step<=49){room=step<=47?step-43:1;zoom=tz=4f;y=ty=x=tx=0;py=tpy=-.12f;}
     if(step==50||step==51){room=0;py=tpy=0;mode=2;glint=step==51;paused=true;time=0;}
     if(step>=52&&step<=56&&(step!=56||s.version=="1.21.6")){mode=step==56?0:2;action=step==56?6:3;paused=true;time=.65f;}
     if(step==57){gear=true;outfit=7;action=4;zoom=tz=5.2f;y=ty=.32f;x=tx=.1f;}
     if(step==58){outfit=0;action=7;time=.42f;paused=true;}
     if(step==59){index=0;action=0;paused=false;}
     if(step==60){action=5;mode=2;time=.04f;paused=true;}
     if(step==61){action=3;zoom=tz=4.5f;}
     if(step==62){mode=action=0;paused=false;}
     if(samples.Length>70&&step>=62){
      testScene=step==71?0:step-61;room=testScene==2?4:testScene==0?0:1;gear=testScene==8;
      adjacent=testScene==1||testScene==3;zoom=tz=testScene==0?2.85f:9.1f;y=ty=.32f;x=tx=.33f;
     }
     if(step==44){s.pic.meta="";Change();}
     if(step==43){s.pic.meta="{invalid";Change();}
     if(step==29){s.pic.meta="{\"animation\":{\"frametime\":1}}";Change();}
     if(step==30){paint=false;time+=.08f;}
     step++;return true;
    }
    if(step==samples.Length){Shot("baseline");restored=(int[])s.pic.Layer.px.Clone();s.Edit(()=>s.pic.Layer.px[136]=unchecked((int)0xffff0099));step++;return true;}
    if(step==samples.Length+1){Shot("painted");s.History(false);step++;return true;}
    if(step==samples.Length+2){Shot("restored");s.History(true);step++;return true;}
    if(step==samples.Length+3){Shot("redo");if(!File.ReadAllBytes("painted.png").SequenceEqual(File.ReadAllBytes("redo.png")))throw new Exception("Redo mismatch");s.History(false);sky=0;lamp=12;dirty=true;step++;return true;}
    if(step==samples.Length+4){if(!legacy)Shot("torch");sky=15;lamp=0;dirty=true;step++;return true;}
    if(step==samples.Length+5&&subject!="block"){
     if(subject=="player"){
      s.Select("entity/player/wide/steve");gear=true;action=1;zoom=tz=4.2f;
     }else if(subject=="item"){
      s.Select("item/diamond_sword");mode=2;action=1;
     }else throw new Exception("Unknown test subject");
     Change();restored=(int[])s.pic.Layer.px.Clone();
    }
    if(step==79&&Environment.GetEnvironmentVariable("SLATE_TEST_FIXTURE")=="yes"){testScene=1;room=1;adjacent=true;zoom=tz=9.1f;}
    if(step==85&&recovery&&s.failures==0){child.Kill();child.WaitForExit(1500);}
    if(step>endStep){
     var report=subject+" · Frame interval, native draw + edit, GPU handoff, edit to WPF submit, edit to next WPF rendering callback. Median / p95 / p99.\nSamples "+frames.Count+" · "+(frames.Count*1000/frames.Sum()).ToString("F2")+" FPS · "+frames.Count(dt=>dt>20)+" over 20ms\n";
     foreach(var row in new[]{frames,render,sharing,latencies,display}){
      row.Sort();report+=string.Format("{0:F3} / {1:F3} / {2:F3} ms\n",row[row.Count/2],row[row.Count*95/100],row[row.Count*99/100]);
     }
     ready=false;File.WriteAllText("block-results.txt",report+memory);
     s.pic.Layer.px=restored;s.Render();host.Close();return false;
    }
    if(step==130||step%600==130||step==endStep){
     child.Refresh();memory+="Step "+step+" JVM "+child.WorkingSet64+" WPF "+Process.GetCurrentProcess().WorkingSet64+"\n";
    }
    step++;ty+=.016f;long t=clock.ElapsedTicks;
    s.pic.Layer.px[subject=="player"?(8+step%8)+(8+step%7)*64:(step*11)%256]=unchecked((int)(0xff0099ff|((uint)(step%256)<<16)));s.Render();editAt=t;
    return true;
   }
   void Measure(long changed,long[] times){
    var now=clock.ElapsedTicks;
    if(step>131){frames.Add(Ms(now-lastFrame));render.Add(times[0]*.000001);sharing.Add(times[1]*.000001);latencies.Add(Ms(now-changed));nextEdit=changed;}
    lastFrame=now;
   }
  }
 }
}





