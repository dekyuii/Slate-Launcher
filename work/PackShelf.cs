using System;
using System.Linq;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

partial class Slate {
 sealed partial class Studio {
  string Shelf {get{return Path.Combine(root,"packs",version);}}
  string ActiveFile {get{return Path.Combine(Shelf,"active.txt");}}
  string PackFolder(string id){return id==""?Shelf:Path.Combine(Shelf,Guid.ParseExact(id,"N").ToString("N"));}
  static void StoreText(string file,string value){var data=Encoding.UTF8.GetBytes(value);Atomic(file,s=>s.Write(data,0,data.Length));}
  void OpenPack(string id){
   try{
    if(!Flush())return;
    var next=new Studio(host,version,id);
    StoreText(ActiveFile,id);Detach();host.studio=next;host.LaunchView("Pack Studio");
   }catch(Exception ex){host.NoticeDialog(ex.Message,"Could not open pack");}
  }
  const string TextureRoot="assets/minecraft/textures/";
  static bool SafeEntry(string name){
   return name.Length>0&&name.Length<=512&&!name.StartsWith("/")&&name.IndexOfAny(new[]{'\\',':','\0'})<0&&!name.Split('/').Any(p=>p==".."||p==".");
  }
  static string ReadPackZip(string file,string dest,Action<int,int> report=null){
   if(new FileInfo(file).Length>268435456)throw new InvalidDataException("Choose a ZIP under 256 MB.");
   string source=Path.Combine(dest,"source.zip");
   File.Copy(file,source);
   var imported=new Draft{name=Path.GetFileNameWithoutExtension(file)};
   using(var z=ZipFile.OpenRead(source)){
    if(z.Entries.Count>24000||z.Entries.Sum(e=>e.Length)>536870912||z.Entries.Any(e=>!SafeEntry(e.FullName)))
     throw new InvalidDataException("Unsafe paths or pack exceeds 24,000 entries or 512 MB expanded.");
    var meta=z.Entries.Where(e=>e.FullName=="pack.mcmeta"||e.FullName.EndsWith("/pack.mcmeta")).OrderBy(e=>e.FullName.Length).FirstOrDefault();
    string prefix=meta==null?"":meta.FullName.Substring(0,meta.FullName.Length-11);
    imported.prefix=prefix;
    int count=0;
    int total=z.Entries.Count(e=>e.FullName.StartsWith(prefix,StringComparison.Ordinal)&&System.Text.RegularExpressions.Regex.IsMatch(e.FullName.Substring(prefix.Length),@"^assets/[a-z0-9_.-]+/textures/.+\.png$"));
    var elapsed=System.Diagnostics.Stopwatch.StartNew();
    foreach(var e in z.Entries){
     if(!e.FullName.StartsWith(prefix,StringComparison.Ordinal))continue;var match=System.Text.RegularExpressions.Regex.Match(e.FullName.Substring(prefix.Length),@"^assets/([a-z0-9_.-]+)/textures/(.+\.png)$");if(!match.Success)continue;
     string ns=match.Groups[1].Value;string k=(ns=="minecraft"?"":"ns/"+ns+"/")+match.Groups[2].Value;
     k=k.Substring(0,k.Length-4);
     if(!Valid(k)||imported.files.ContainsKey(k))throw new InvalidDataException("Invalid or duplicate texture "+k);
     if(e.Length>16777216)throw new InvalidDataException(k+" exceeds 16 MB.");
     Picture p;using(var stream=e.Open())p=Decode(stream,"Imported");
     var info=z.GetEntry(e.FullName+".mcmeta");
     if(info!=null){
      if(info.Length>1048576)throw new InvalidDataException("Metadata is too large.");
      using(var reader=new StreamReader(info.Open()))p.meta=reader.ReadToEnd();
     }
     string id=Guid.NewGuid().ToString("N");
     SavePicture(Path.Combine(dest,id+".paint"),p);imported.files[k]=id;
     count++;
     if(report!=null&&(count==1||elapsed.ElapsedMilliseconds>=100||count==total)){report(count,total);elapsed.Restart();}
    }
   }
   if(imported.files.Count==0)throw new InvalidDataException("No Java textures found in "+TextureRoot);
   imported.selected=imported.files.Keys.OrderBy(Rank).First();
   StoreText(Path.Combine(dest,"draft.json"),Runner.Json().Serialize(imported));
   return imported.name;
  }
  bool Extras(ZipArchive output){
   bool cover=false;
   var source=Path.Combine(folder,"source.zip");
   if(!File.Exists(source))return false;
   using(var z=ZipFile.OpenRead(source))foreach(var e in z.Entries){
    if(!e.FullName.StartsWith(draft.prefix,StringComparison.Ordinal))continue;
    var n=e.FullName.Substring(draft.prefix.Length);
    if(!SafeEntry(n)||n.EndsWith("/")||n=="pack.mcmeta"||System.Text.RegularExpressions.Regex.IsMatch(n,@"^assets/[^/]+/textures/")&&(n.EndsWith(".png")||n.EndsWith(".png.mcmeta")))continue;
    if(n=="pack.png")cover=true;
    using(var input=e.Open())using(var stream=output.CreateEntry(n).Open())input.CopyTo(stream);
   }
   return cover;
  }
  async void CreatePack(bool duplicate,string zip=null){
   if(host.busy){Note("Wait for the launcher task to finish.");return;}
   if(!File.Exists(indexFile))dirty=true;
   if(!Flush())return;
   string id=Guid.NewGuid().ToString("N"),dest=PackFolder(id);
   Bulletin task=null;
   try{
    Directory.CreateDirectory(dest);
    if(zip!=null){
     task=host.Announce("Pack Studio","Importing resource pack…",NoticeState.Working);
     IProgress<int[]> progress=new Progress<int[]>(p=>task.Progress("Importing textures  ·  "+p[0]+" of "+p[1],p[0],p[1]));
     await Task.Run(()=>ReadPackZip(zip,dest,(done,total)=>progress.Report(new[]{done,total})));
     task.Set("Imported pack available in Packs.",NoticeState.Success);if(!Visible)return;
    }else{
     var data=duplicate?Runner.Json().Deserialize<Draft>(Runner.Json().Serialize(draft)):new Draft();
     data.name=duplicate?draft.name+" copy":"Untitled pack";
     if(duplicate){
      foreach(var item in draft.files.Values)File.Copy(FileFor(item),Path.Combine(dest,item+".paint"));
      string source=Path.Combine(folder,"source.zip");
      if(File.Exists(source))File.Copy(source,Path.Combine(dest,"source.zip"));
     }
     StoreText(Path.Combine(dest,"draft.json"),Runner.Json().Serialize(data));
    }
    OpenPack(id);
   }catch(Exception ex){if(task!=null)task.Set(ex.Message,NoticeState.Error);else host.NoticeDialog(ex.Message,"Pack could not be created");}
  }
  void ImportZip(){
   var pick=new Microsoft.Win32.OpenFileDialog{Filter="Java resource pack|*.zip"};
   if(pick.ShowDialog(host)==true)CreatePack(false,pick.FileName);
  }
  Popup packPopup;
  Popup PanelFor(StackPanel panel,FrameworkElement anchor){
   var p=new Popup{PlacementTarget=anchor,Placement=PlacementMode.Center,AllowsTransparency=true,StaysOpen=false,Child=Card(panel,16,"Menu")};
   panel.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){p.IsOpen=false;e.Handled=true;}};
   host.PopupMotion(p);packPopup=p;p.Closed+=(s,e)=>{if(packPopup==p)packPopup=null;};
   return p;
  }
  void ShelfMenu(){
   if(!Flush())return;
   var pane=new StackPanel{Width=360};var pop=PanelFor(pane,studioBody);
   Put(pane,Txt("Resource packs   ·   "+version,17,true));
   var row=Space(Put(pane,Row()),12,12);
   Put(row,ButtonFor("plus","New",()=>{pop.IsOpen=false;CreatePack(false);},88,32,Raised),Dock.Left,6);
   Put(row,ButtonFor("copy","Duplicate",()=>{pop.IsOpen=false;CreatePack(true);},120,32,Raised),Dock.Left,6);
   Put(row,ButtonFor("download","Import ZIP",()=>{pop.IsOpen=false;ImportZip();},136,32,Accent));
   var list=new StackPanel();Put(pane,Scroll(list)).MaxHeight=244;
   foreach(var path in new[]{Shelf}.Concat(Directory.GetDirectories(Shelf))){
    string id=path==Shelf?"":Path.GetFileName(path);Guid g;
    if(id!=""&&!Guid.TryParseExact(id,"N",out g))continue;
    try{
     string file=Path.Combine(path,"draft.json");
     var d=path==folder?draft:File.Exists(file)?Runner.Json().Deserialize<Draft>(File.ReadAllText(file)):null;
     if(d==null)continue;
     var b=Put(list,ButtonFor(path==folder?"check":"box",d.name+"   ·   "+d.files.Count,()=>{pop.IsOpen=false;if(path!=folder)OpenPack(id);},double.NaN,36,path==folder?Active:Clear));
     b.HorizontalContentAlignment=HorizontalAlignment.Left;b.Padding=new Thickness(10,0,10,0);
    }catch(Exception ex){Put(list,Word(ex.Message,Red));}
   }
   pop.IsOpen=true;
  }
  StackPanel tabRow;
  sealed class ViewState{public double scale,x,y;public Int32Rect region;}
  readonly Dictionary<string,ViewState> views=new Dictionary<string,ViewState>();
  void KeepView(){views[key]=new ViewState{scale=zoom,x=panX,y=panY,region=selection};}
  readonly Dictionary<string,bool> animatedTabs=new Dictionary<string,bool>();
  Draft tabDraft;
  string currentTabMeta;
  static bool HasAnimation(string meta){
   if(string.IsNullOrEmpty(meta))return false;
   try{
    var data=Runner.Json().Deserialize<Dictionary<string,object>>(meta);
    object value;
    return data!=null&&data.TryGetValue("animation",out value)&&value is Dictionary<string,object>;
   }catch(ArgumentException){return false;}catch(InvalidOperationException){return false;}
  }
  bool AnimatedTab(string name){
   if(name==key)return animatedTabs[name]=HasAnimation(pic.meta);
   bool cached;if(animatedTabs.TryGetValue(name,out cached))return cached;
   // Restored tabs need only their metadata, never the layer pixel buffers.
   string id;
   try{
    if(draft.files.TryGetValue(name,out id)){
     using(var file=File.OpenRead(FileFor(id)))
     using(var input=new BinaryReader(new GZipStream(file,CompressionMode.Decompress))){
      for(int j=0;j<4;j++)input.ReadInt32();
      return animatedTabs[name]=HasAnimation(input.ReadString());
     }
    }
    using(var zip=ZipFile.OpenRead(library)){
     var entry=zip.GetEntry(name+".png.mcmeta");
     if(entry!=null&&entry.Length<1048576)using(var reader=new StreamReader(entry.Open()))return animatedTabs[name]=HasAnimation(reader.ReadToEnd());
    }
   }catch(IOException){}catch(InvalidDataException){}catch(UnauthorizedAccessException){}
   return animatedTabs[name]=false;
  }
  void Tabs(){
   if(tabRow==null)return;
   if(tabDraft!=draft){tabDraft=draft;animatedTabs.Clear();}
   currentTabMeta=pic.meta;
   tabRow.Children.Clear();
   draft.open.RemoveAll(n=>n!=key&&!draft.files.ContainsKey(n)&&!entries.ContainsKey(n));
   if(!draft.open.Contains(key))draft.open.Add(key);
   foreach(var n in draft.open.ToArray()){
    var item=Row();
    Put(tabRow,new Border{Child=item,Background=B(n==key?Active:Clear),CornerRadius=new CornerRadius(7)},Dock.Left,4);
    var b=Put(item,ButtonFor(AnimatedTab(n)?"animated-image":"file-image",Human(n),()=>Select(n),double.NaN,28,Clear,n));
    b.MouseRightButtonUp+=(s,e)=>{
     e.Handled=true;
     var choices=new List<KeyValuePair<string,Action>>();
     choices.Add(ActPair("Open texture",()=>Select(n)));
     if(draft.files.ContainsKey(n))choices.Add(ActPair("Remove from pack",()=>Remove(n)));
     var popup=host.MakeMenu(b,choices);popup.Placement=PlacementMode.MousePoint;popup.IsOpen=true;
    };
    b.Padding=new Thickness(8,0,draft.open.Count==1?8:4,0);
    if(draft.open.Count>1)Put(item,Tool("x","Close texture",()=>{
     if(!Flush())return;
     draft.open.Remove(n);views.Remove(n);
     if(n==key)Select(draft.open.Last());Tabs();Schedule(false);
    }));
    if(n==key){titleText=((StackPanel)b.Content).Children.OfType<TextBlock>().First();b.Loaded+=(s,e)=>b.BringIntoView();}
   }
  }
  void AddTabs(DockPanel board){
   tabRow=Row();
   var scroll=Space(Put(board,new ScrollViewer{Content=tabRow,HorizontalScrollBarVisibility=ScrollBarVisibility.Hidden,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled},Dock.Top),0,0,0,3);
   scroll.PreviewMouseWheel+=(s,e)=>{scroll.ScrollToHorizontalOffset(scroll.HorizontalOffset-e.Delta);e.Handled=true;};
   Tabs();
  }
  void Snapshot(string id){
   string file=FileFor(id);
   var dir=Directory.CreateDirectory(Path.Combine(folder,"history",id));
   File.Copy(file,Path.Combine(dir.FullName,DateTime.UtcNow.Ticks+".paint"));
   var files=dir.GetFiles("*.paint").OrderByDescending(f=>f.Name).ToArray();
   long total=0;
   for(int i=0;i<files.Length;i++)if((total+=files[i].Length)>67108864&&i>0||i>=20)files[i].Delete();
  }
  void Revisions(){
   if(!Flush())return;
   string id;var pane=new StackPanel{Width=310};var pop=PanelFor(pane,studioBody);
   Space(Put(pane,Txt("History   ·   "+Human(key),16,true)),0,10);
   var list=new StackPanel();Put(pane,Scroll(list)).MaxHeight=288;
   if(draft.files.TryGetValue(key,out id)){
    var dir=new DirectoryInfo(Path.Combine(folder,"history",id));
    if(dir.Exists)foreach(var f in dir.GetFiles("*.paint").OrderByDescending(x=>x.Name)){
     var file=f;
     Put(list,ButtonFor("restore",new DateTime(long.Parse(file.Name.Split('.')[0]),DateTimeKind.Utc).ToLocalTime().ToString("dd MMM yyyy    HH:mm:ss.fff"),()=>{
      try{var saved=ReadPaint(file.FullName);pop.IsOpen=false;selection=Int32Rect.Empty;Edit(()=>pic=saved);}
      catch(Exception ex){host.NoticeDialog(ex.Message);}
     },double.NaN,34));
    }
   }
   if(list.Children.Count==0)Put(list,Word("Previous autosaves will appear here.",Muted));
   pop.IsOpen=true;
  }
 }
}
