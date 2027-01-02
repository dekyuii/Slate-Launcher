using System.Windows.Input;using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Threading.Tasks;
using System.IO.Compression;
using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;

partial class Slate {
 sealed partial class Studio {
  string WriteTestPack(){
   byte[] data=PackBytes();
   string destination=Path.Combine(root,"preview",version);
   string packs=Path.Combine(destination,"resourcepacks");
   Directory.CreateDirectory(packs);
   Atomic(Path.Combine(packs,"Slate-Preview.zip"),s=>s.Write(data,0,data.Length));
   string optionsFile=Path.Combine(destination,"options.txt");
   var settings=File.Exists(optionsFile)?File.ReadAllLines(optionsFile).Where(l=>!l.StartsWith("resourcePacks:")).ToList():new List<string>();
   string prefix=host.releases[version][0]<4?"":"file/";
   settings.Add("resourcePacks:[\""+prefix+"Slate-Preview.zip\"]");
   byte[] config=Encoding.UTF8.GetBytes(string.Join("\n",settings)+"\n");
   Atomic(optionsFile,s=>s.Write(config,0,config.Length));
   return destination;
  }
  void GamePreview(){
   if(host.busy){Note("Wait for the launcher task to finish.");return;}
   if(host.game!=null&&!host.game.HasExited){Note("Close Minecraft before starting a pack test.");return;}
   if(!Flush())return;
   if(draft.files.Count==0){host.NoticeDialog("Paint or import a texture first. You can preview untouched textures here in 3D.","Test in game");return;}
   if(!host.opt.accounts.Any(a=>a.id==host.opt.account&&a.id!="")){
    if(host.Prompt("Sign in to play","Testing in Minecraft Java needs a signed-in account with game access. Your draft is saved. You can keep using the 3D preview as a guest.","Accounts","person"))host.LaunchView("Accounts");
    return;
   }
   if(!host.Prompt("Test in Minecraft","Launch vanilla Java "+version+" in a separate test folder with a snapshot of this pack? Open or create a test world in Minecraft. Your normal worlds and mods stay separate.","Launch","play"))return;
   host.Operation(async()=>{
    WriteTestPack();
    var result=await host.Work("preview");
    host.game=Process.GetProcessById(result.pid);host.WatchGame();
    return "Preview started. If needed, select Slate-Preview under Resource Packs.";
   },"Preparing a test copy of your pack…","Pack Studio");
  }
 }

 string previewSession,previewVersion;
 Process previewProcess;

 sealed partial class Studio {
  string NativeFolder{get{return Path.Combine(root,"studio-live",version);}}
  bool HasBridge{get{return new[]{"1.21","1.21.1","1.21.2","1.21.3","1.21.4","1.21.5","1.21.6","1.21.7","1.21.8","1.21.9","1.21.10"}.Contains(version);}}
  bool Connected{get{return host.previewProcess!=null&&!host.previewProcess.HasExited&&host.previewVersion==version;}}
  string session,revision="",nativeError="",nativeMode="Materials",nativeBiome="plains";
  int day=6000,lamp,fov=70,shot,lastSerial;
  bool roof,ao=true,packQueued,sending;
  double az=180,elevation=14,radius=6,slideX,slideY;
  DateTime signal,updateAt;
  System.Windows.Threading.DispatcherTimer heartbeat;
  System.IO.MemoryMappedFiles.MemoryMappedFile mapping;
  System.IO.MemoryMappedFiles.MemoryMappedViewAccessor frames;
  WriteableBitmap bitmap;
  byte[] pixels;
  TextBlock nativeStatus;
  Image monitor;
  Button modeButton;
  string Channel(string ext){return Path.Combine(NativeFolder,session+"."+ext);}

  // Use the export pipeline, including imported models, blockstates and animation metadata.
  // The writer reads only the immutable index and saved layers, never the paint surface.
  Studio SnapshotPack(){
   var copy=(Studio)MemberwiseClone();
   copy.draft=new Draft{name=draft.name,prefix=draft.prefix,files=new Dictionary<string,string>(draft.files)};
   return copy;
  }
  string StageNative(){
   var zip=BuildPack();
   string hash;
   using(var sha=System.Security.Cryptography.SHA256.Create()){
    // Ignore ZIP timestamps. File paths and contents are the revision.
    using(var input=new ZipArchive(new MemoryStream(zip),ZipArchiveMode.Read))
    using(var stream=new System.Security.Cryptography.CryptoStream(Stream.Null,sha,System.Security.Cryptography.CryptoStreamMode.Write))
    using(var writer=new BinaryWriter(stream)){
     foreach(var entry in input.Entries){
      writer.Write(entry.FullName);writer.Write(entry.Length);
      using(var file=entry.Open())file.CopyTo(stream);
     }
     writer.Flush();stream.FlushFinalBlock();hash=BitConverter.ToString(sha.Hash);
    }
   }
   if(hash==revision&&File.Exists(Path.Combine(NativeFolder,"resourcepacks","Slate","pack.mcmeta")))return hash;
   string parent=Path.Combine(NativeFolder,"resourcepacks");
   Directory.CreateDirectory(parent);
   string target=Path.Combine(parent,"Slate"),temp=Path.Combine(NativeFolder,"pack-"+Guid.NewGuid().ToString("N"));
   string backup=Path.Combine(NativeFolder,"last-pack");
   Directory.CreateDirectory(temp);
   try{
    using(var archive=new ZipArchive(new MemoryStream(zip),ZipArchiveMode.Read)){
     foreach(var e in archive.Entries){
      if(!SafeEntry(e.FullName))throw new InvalidDataException("Unsafe pack entry");
      var dest=Path.GetFullPath(Path.Combine(temp,e.FullName));
      if(!dest.StartsWith(temp+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Invalid path");
      Directory.CreateDirectory(Path.GetDirectoryName(dest));
      e.ExtractToFile(dest);
      if(e.FullName.EndsWith(".mcmeta")||e.FullName.EndsWith(".json")){
       try{if(Runner.Json().DeserializeObject(File.ReadAllText(dest))==null)throw new InvalidDataException();}
       catch{throw new InvalidDataException("Invalid "+e.FullName);}
      }
     }
    }
    if(Directory.Exists(backup))Directory.Delete(backup,true);
    if(Directory.Exists(target))Directory.Move(target,backup);
    try{Directory.Move(temp,target);}catch{if(Directory.Exists(backup))Directory.Move(backup,target);throw;}
    return hash;
   }finally{if(Directory.Exists(temp))Directory.Delete(temp,true);}
  }
  void QueueNative(){
   if(heartbeat==null)return;
   packQueued=true;updateAt=DateTime.UtcNow.AddMilliseconds(650);
  }
  async void PublishPack(){
   sending=true;packQueued=false;
   string owner=session;
   try{
    var copy=SnapshotPack();
    var result=await Task.Run(()=>copy.StageNative());
    if(owner==session){revision=result;signal=DateTime.MinValue;nativeError="";}
   }catch(Exception e){nativeError="Pack unchanged · "+e.Message;}
   finally{sending=false;}
  }
  void NativeLaunch(){
   if(!HasBridge){GamePreview();return;}
   if(host.busy||!Flush())return;if(heartbeat!=null){CloseScene();return;}
   if(Connected){StartMonitor();return;}
   if(host.previewProcess!=null&&host.previewProcess.HasExited){host.previewProcess.Dispose();host.previewProcess=host.game=null;}
   if(host.game!=null&&!host.game.HasExited){host.NoticeDialog("Close the running game before starting the preview.");return;}
   if(!host.opt.accounts.Any(a=>a.id==host.opt.account&&a.id!="")){
    if(host.Prompt("Minecraft preview","Sign in with Minecraft Java access to render in Fabric. The local draft view is still available.","Accounts","person"))host.LaunchView("Accounts");
    return;
   }
   if(!host.Prompt("Minecraft "+version+" · Fabric","Create or open a disposable single-player world named Slate in the preview window. Scene controls rebuild a test area and change player gear, game mode, time and biomes there. Your regular saves are separate. Keep the game window restored.","Launch","play"))return;
   host.Operation(async()=>{
    var copy=SnapshotPack();
    revision=await Task.Run(()=>copy.StageNative());
    string token=Guid.NewGuid().ToString("N");
    var result=await host.Work("native",token,version);
    host.previewSession=token;host.previewVersion=version;
    host.game=host.previewProcess=Process.GetProcessById(result.pid);
    var open=host.Dispatcher.BeginInvoke(new Action(()=>{if(Visible&&Connected)StartMonitor();}));
    return "Open the world Slate in Minecraft.";
   },"Starting Fabric preview…","Pack Studio");
  }
  void StopMonitor(){
   if(heartbeat!=null){heartbeat.Stop();heartbeat.Tick-=Pump;heartbeat=null;}
   if(frames!=null){frames.Dispose();frames=null;}
   if(mapping!=null){mapping.Dispose();mapping=null;}
   monitor=null;bitmap=null;pixels=null;session=null;nativeStatus=null;lastSerial=0;
  }
  void NativeReset(){
   radius=nativeMode=="Item"||nativeMode=="Block"?2.3:nativeMode=="Armour"?4:6;
   az=180;elevation=14;slideX=slideY=0;signal=DateTime.MinValue;
  }
  void StartMonitor(){
   if(heartbeat!=null)return;
   if(live!=null)CloseScene();
   live=new SceneData();splitScene=true;spinning=false;
   session=host.previewSession;
   var body=new DockPanel();sceneCard.Child=body;
   var top=Put(body,new DockPanel{Margin=new Thickness(7),Height=32},Dock.Top);
   Put(top,Tool("x","Close viewport",CloseScene),Dock.Right);
   Put(top,Tool("panel-right","Paint beside preview",()=>{splitScene=!splitScene;SizeStudio();}),Dock.Right);
   Button menu=null;
   menu=Put(top,Tool("more","Minecraft settings",()=>NativeMenu(menu)),Dock.Right);
   modeButton=Put(top,host.PickButton(nativeMode,"box",134,b=>host.Popup(b,
    new[]{"Materials","Block","Item","Hand","Inventory","Armour","Terrain","Cave","Free"}.Select(n=>ActPair(n,()=>{
     nativeMode=n;NativeReset();bool keep=splitScene;StopMonitor();StartMonitor();splitScene=keep;SizeStudio();
    })))),Dock.Left);
   var bottom=Put(body,new DockPanel{Margin=new Thickness(10,5,7,5),Height=32},Dock.Bottom);
   Put(bottom,Tool("restore","Reset orbit",NativeReset),Dock.Right);
   nativeStatus=Put(bottom,Word("Connecting to Minecraft…",Muted,12));
   monitor=Put(body,new Image{Stretch=Stretch.Uniform,Margin=new Thickness(6,0,6,0),Focusable=true,Cursor=Cursors.Hand});
   RenderOptions.SetBitmapScalingMode(monitor,BitmapScalingMode.NearestNeighbor);
   Point last=new Point();
   monitor.MouseDown+=(s,e)=>{last=e.GetPosition(monitor);monitor.Focus();monitor.CaptureMouse();};
   monitor.MouseUp+=(s,e)=>monitor.ReleaseMouseCapture();
   monitor.MouseMove+=(s,e)=>{
    if(!monitor.IsMouseCaptured)return;
    Point here=e.GetPosition(monitor);var delta=here-last;last=here;
    if(e.RightButton==MouseButtonState.Pressed){slideX=Math.Max(-5,Math.Min(5,slideX+delta.X*.012));slideY=Math.Max(-3,Math.Min(4,slideY+delta.Y*.012));}
    else{az+=delta.X*.4;elevation=Math.Max(-75,Math.Min(80,elevation+delta.Y*.4));}
    signal=DateTime.MinValue;
   };
   monitor.MouseWheel+=(s,e)=>{radius=Math.Max(.7,Math.Min(8,radius*Math.Pow(.88,e.Delta/120.0)));signal=DateTime.MinValue;};
   heartbeat=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(33)};
   heartbeat.Tick+=Pump;heartbeat.Start();signal=DateTime.MinValue;QueueNative();
   SizeStudio();
  }
  void NativeMenu(Button b){
   host.Popup(b,new[]{
    ActPair("Time · "+day,()=>host.Popup(b,new[]{0,6000,12000,18000}.Select(n=>ActPair(n+" ticks",()=>{day=n;signal=DateTime.MinValue;})))),
    ActPair("Block light · "+lamp,()=>host.Popup(b,Enumerable.Range(0,16).Select(n=>ActPair(n.ToString(),()=>{lamp=n;signal=DateTime.MinValue;})))),
    ActPair(roof?"Remove skylight cover":"Cover skylight",()=>{roof=!roof;signal=DateTime.MinValue;}),
    ActPair("Biome · "+nativeBiome,()=>host.Popup(b,new[]{"plains","forest","desert","swamp","snowy_plains"}.Select(n=>ActPair(n,()=>{nativeBiome=n;signal=DateTime.MinValue;})))),
    ActPair("FOV · "+fov,()=>host.Popup(b,new[]{30,45,60,70,80,90,100,110}.Select(n=>ActPair(n+"°",()=>{fov=n;signal=DateTime.MinValue;})))),
    ActPair(ao?"Smooth lighting · On":"Smooth lighting · Off",()=>{ao=!ao;signal=DateTime.MinValue;}),
    ActPair("Compare frame",()=>{shot=(int)(DateTime.UtcNow.Ticks/10000%99999999)+1;signal=DateTime.MinValue;}),
    ActPair("Preview folder",()=>Process.Start("explorer.exe","\""+NativeFolder+"\"")),
    ActPair("Sync pack",QueueNative),
    ActPair("Local draft view",()=>{CloseScene();OpenScene();})
   });
  }
  string NativeAsset(){
   string file=key.Split('/').Last();
   bool block=nativeMode=="Block"||nativeMode=="Materials"||nativeMode=="Cave";
   if(block&&!key.StartsWith("block/"))return "stone";
   if(!block&&!key.StartsWith("item/"))return "diamond_sword";
   return System.Text.RegularExpressions.Regex.Replace(file,"_(side|top|bottom|front|back|end)$","");
  }
  void Pump(object sender,EventArgs e){
   var window=Window.GetWindow(monitor);
   if(!monitor.IsVisible||window==null||window.WindowState==WindowState.Minimized)return;
   if(!Connected){nativeStatus.Text="Minecraft closed";heartbeat.Stop();return;}
   try{
    var now=DateTime.UtcNow;
    if(packQueued&&!sending&&now>=updateAt)PublishPack();
    if(now>=signal){
     var lines=new[]{"mode="+nativeMode,"asset="+NativeAsset(),"pack="+revision,"fov="+fov,"ao="+ao,"biome="+nativeBiome,"day="+day,"lamp="+lamp,"roof="+roof,"shot="+shot,
      "camera="+string.Join(",",new[]{az,elevation,radius,slideX,slideY}.Select(v=>v.ToString("F4",System.Globalization.CultureInfo.InvariantCulture)))};
     var bytes=Encoding.ASCII.GetBytes(string.Join("\n",lines));
     Atomic(Channel("properties"),s=>s.Write(bytes,0,bytes.Length));signal=now.AddMilliseconds(700);
     string info=File.Exists(Channel("status"))?File.ReadAllText(Channel("status")):"Waiting for Fabric…";
     nativeStatus.ToolTip=nativeStatus.Text=nativeError!=""?nativeError:sending?"Preparing resources…":info;
    }
    if(frames==null){
     if(!File.Exists(Channel("frames")))return;
     var file=new FileStream(Channel("frames"),FileMode.Open,FileAccess.Read,FileShare.ReadWrite);
     if(file.Length!=64+1920*1080*4){file.Dispose();return;}
     mapping=System.IO.MemoryMappedFiles.MemoryMappedFile.CreateFromFile(file,null,0,System.IO.MemoryMappedFiles.MemoryMappedFileAccess.Read,HandleInheritability.None,false);
     frames=mapping.CreateViewAccessor(0,0,System.IO.MemoryMappedFiles.MemoryMappedFileAccess.Read);
    }
    int serial=frames.ReadInt32(0);
    if(serial==lastSerial||serial==0||(serial&1)!=0)return;
    System.Threading.Thread.MemoryBarrier();
    int w=frames.ReadInt32(4),h=frames.ReadInt32(8),saved=frames.ReadInt32(12);
    if(w<1||h<1||w>1920||h>1080)return;
    if(pixels==null||pixels.Length!=w*h*4)pixels=new byte[w*h*4];
    frames.ReadArray(64,pixels,0,pixels.Length);
    System.Threading.Thread.MemoryBarrier();
    if(serial!=frames.ReadInt32(0))return;
    if(bitmap==null||bitmap.PixelWidth!=w||bitmap.PixelHeight!=h){
     bitmap=new WriteableBitmap(w,h,96,96,PixelFormats.Bgr32,null);monitor.Source=bitmap;
    }
    bitmap.WritePixels(new Int32Rect(0,0,w,h),pixels,w*4,0);
    lastSerial=serial;
    if(saved!=0&&saved==shot){
     shot=0;nativeError=CompareCapture(NativeFolder,saved,bitmap);signal=DateTime.MinValue;
    }
   }catch(IOException){signal=DateTime.UtcNow.AddMilliseconds(200);}
   catch(Exception ex){nativeStatus.Text=ex.Message;}
  }
  static string CompareCapture(string folder,int id,BitmapSource view){
   var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(view));
   using(var f=File.Create(Path.Combine(folder,"slate-"+id+".png")))enc.Save(f);
   BitmapSource original;
   using(var f=File.OpenRead(Path.Combine(folder,"minecraft-"+id+".png")))original=new PngBitmapDecoder(f,BitmapCreateOptions.IgnoreColorProfile,BitmapCacheOption.OnLoad).Frames[0];
   if(original.PixelWidth!=view.PixelWidth||original.PixelHeight!=view.PixelHeight)return "Dimensions differ";
   Func<BitmapSource,byte[]> rgb=image=>{
    var converted=new FormatConvertedBitmap(image,PixelFormats.Bgr24,null,0);
    byte[] arr=new byte[view.PixelWidth*view.PixelHeight*3];
    converted.CopyPixels(arr,view.PixelWidth*3,0);return arr;
   };
   var a=rgb(view);var b=rgb(original);int different=0;
   for(int i=0;i<a.Length;i+=3)if(a[i]!=b[i]||a[i+1]!=b[i+1]||a[i+2]!=b[i+2])different++;
   return different+" different pixels · "+id;
  }
 }


}