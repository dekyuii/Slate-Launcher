using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;

partial class Slate {
 sealed class Tile {
  public string key="item/diamond";
  public int size=16;
  public int[] colors=new int[256];
 }
 sealed class PackDraft {
  public string title="Amethyst";
  public List<Tile> tiles=new List<Tile>();
 }
 static Tile Crystal(){
  var t=new Tile();
  var hues=new[]{"00000000","FF432C78","FF8756D1","FFC5A0FF","FFF6EFFF","FF7048AF","FFAC79FA"};
  string[] sprite={"0000000000000000","0000000110000000","0000011341100000","0000133346210000","0001333346221000","0013444436622100","0013633626655100","0013666625555100","0001366625551000","0001366625551000","0000136625510000","0000136625510000","0000013625100000","0000001321000000","0000000110000000","0000000000000000"};
  for(int i=0;i<256;i++)t.colors[i]=Convert.ToInt32(hues[sprite[i/16][i%16]-'0'],16);
  return t;
 }

 Studio studio;
 void OpenMaker(){
  if(launcher==null)return;
  LaunchView("Pack Studio");
 }
 void StudioPage(bool entering){
  try{
   if(studio==null||studio.version!=opt.version){
    var next=new Studio(this,opt.version);studio=next;
   }
   studio.Show(entering);
  }catch(Exception ex){Put(launchBody,Card(Word("Could not open this draft. "+ex.Message,Sun)));}
 }
 sealed partial class Studio {
  readonly Slate host;
  public readonly string version;
  readonly string root,library,folder,indexFile;
  class Sheet {
   public string name="Paint";
   public bool visible=true;
   public int opacity=100;
   public int blend;
   public int[] px;
   public Sheet Clone(){var copy=(Sheet)MemberwiseClone();copy.px=(int[])px.Clone();return copy;}
  }
  class Picture {
   public int w,h,active;
   public string meta;
   public List<Sheet> layers=new List<Sheet>();
   public Sheet Layer{get{return layers[active];}}
   public Picture Clone(){var p=(Picture)MemberwiseClone();p.layers=layers.Select(l=>l.Clone()).ToList();return p;}
  }
  class Draft {
   public string name="My pack",selected="",prefix="";
   public List<string> open=new List<string>();
   public Dictionary<string,string> files=new Dictionary<string,string>();
   public List<int> recent=new List<int>();
  }
  Draft draft;
  Picture pic;
  string key="";
  bool changed,dirty;
  readonly System.Windows.Threading.DispatcherTimer timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(490)};
  readonly List<Picture> undo=new List<Picture>(),redo=new List<Picture>();
  Dictionary<string,string> entries=new Dictionary<string,string>();
  string libraryError="";
  bool loading;
  static bool Valid(string path){
   return path!=null&&path.Length<=240&&Regex.IsMatch(path,@"^[a-zA-Z0-9_-][\w.-]*(/[a-zA-Z0-9_-][\w.-]*)+$")&&!path.Contains("..");
  }
  static Picture Flat(int w,int h,int[] pixels,string name){
   var p=new Picture{w=w,h=h};p.layers.Add(new Sheet{px=pixels,name=name});return p;
  }
  static Picture Sample(){var t=Crystal();return Flat(t.size,t.size,t.colors,"Amethyst");}
  public Studio(Slate app,string release,string id=null){
   host=app;version=release;root=host.home;
   folder=PackFolder(id??(File.Exists(ActiveFile)?File.ReadAllText(ActiveFile):""));indexFile=Path.Combine(folder,"draft.json");
   library=Path.Combine(root,"textures",version+".zip");Directory.CreateDirectory(folder);
   timer.Tick+=(s,e)=>Flush();
   draft=File.Exists(indexFile)?Runner.Json().Deserialize<Draft>(File.ReadAllText(indexFile)):new Draft();
   if(File.Exists(library))try{ReadIndex();}catch(InvalidDataException){entries.Clear();}
   var old=Path.Combine(root,"resource-draft.json");
   if(folder==Shelf&&!File.Exists(indexFile)&&File.Exists(old)&&!File.Exists(Path.Combine(root,"packs","migrated"))){
    var data=Runner.Json().Deserialize<PackDraft>(File.ReadAllText(old));draft.name=data.title;
    foreach(var t in data.tiles){
     if(!Valid(t.key)||t.colors.Length!=t.size*t.size)continue;
     key=VersionPath(t.key);pic=Flat(t.size,t.size,t.colors,"Imported");changed=dirty=true;
     if(!Flush())throw new IOException("Original draft retained.");
    }
    File.WriteAllText(Path.Combine(root,"packs","migrated"),version);
   }
   string first=(entries.ContainsKey(draft.selected)||draft.files.ContainsKey(draft.selected))?draft.selected:draft.files.Keys.FirstOrDefault();
   if(first!=null)Load(first);
   else if(entries.ContainsKey(VersionPath("item/diamond_sword")))Load(VersionPath("item/diamond_sword"));
   else {pic=Sample();key=VersionPath("item/diamond");}
  }
  string VersionPath(string name){
   return host.releases[version][0]<4?Regex.Replace(name,@"^(block|item)/","$1s/"):name;
  }
  sealed class TextureIndex {
   public string file;
   public DateTime stamp;
   public long length;
   public Dictionary<string,string> files;
   public string[] ordered;
   public bool Matches(FileInfo f){return f.FullName==file&&f.Exists&&f.Length==length&&f.LastWriteTimeUtc==stamp;}
  }
  static TextureIndex prepared;
  static bool indexing;
  static TextureIndex BuildIndex(FileInfo file){
   var index=new TextureIndex{file=file.FullName,stamp=file.LastWriteTimeUtc,length=file.Length};
   using(var zip=ZipFile.OpenRead(file.FullName)){
    var map=new Dictionary<string,string>();
    foreach(var e in zip.Entries){
     if(!e.FullName.EndsWith(".png",StringComparison.Ordinal))continue;
     string k=e.FullName.Substring(0,e.FullName.Length-4);
     if(Valid(k))map[k]=e.FullName;
    }
    if(map.Count==0)throw new InvalidDataException("No usable textures.");
    index.files=map;
    index.ordered=map.Keys.OrderBy(Rank).ThenBy(k=>k,StringComparer.Ordinal).ToArray();
    return index;
   }
  }
  public static async void PrepareIndex(Slate app){
   if(indexing)return;
   indexing=true;
   try{
    string path=Path.Combine(app.home,"textures",app.opt.version+".zip");
    var existing=prepared;
    var result=await System.Threading.Tasks.Task.Run(()=>{
     var file=new FileInfo(path);
     return !file.Exists?null:existing!=null&&existing.Matches(file)?existing:BuildIndex(file);
    });
    if(result!=null)prepared=result;
   }catch(Exception e){System.Diagnostics.Debug.WriteLine(e.Message);}
   finally{indexing=false;}
  }
  string[] orderedTextures=new string[0];
  void ReadIndex(){
   var file=new FileInfo(library);
   if(prepared==null||!prepared.Matches(file))prepared=BuildIndex(file);
   entries=prepared.files;
   orderedTextures=prepared.ordered;
  }
  public async System.Threading.Tasks.Task Library(){
   if(loading||entries.Count>0)return;
   loading=true;libraryError="";RefreshLibrary();
   try{
    await host.Work("textures",File.Exists(library)?"refresh":"");
    ReadIndex();
    if(Visible&&live!=null)LoadScene();
    if(key==VersionPath("item/diamond")&&draft.files.Count==0&&!changed&&entries.ContainsKey(VersionPath("item/diamond_sword"))&&undo.Count==0&&stroke==null&&selection.IsEmpty){
     draft.open.Remove(key);Load(VersionPath("item/diamond_sword"));
     if(Visible){Tabs();RefreshPicture();}
    }
   }catch(Exception ex){libraryError=ex.Message;}
   finally{loading=false;if(Visible)RefreshLibrary();}
  }
  bool Visible{get{return host.studio==this&&host.view=="Pack Studio";}}
  void Note(string msg,bool error=false){if(Visible)host.StudioMessage(msg,error);}
  static BitmapSource Art(int w,int h,int[] pixels){
   var image=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,pixels,w*4);image.Freeze();return image;
  }
  static Picture Decode(Stream input,string name){
   using(var ms=new MemoryStream()){
    input.CopyTo(ms);ms.Position=0;
    var bmp=new PngBitmapDecoder(ms,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnDemand).Frames[0];
    int w=bmp.PixelWidth,h=bmp.PixelHeight;
    if(w<1||h<1||w>4096||h>4096||w*h>1048576)throw new InvalidDataException("Use a PNG up to 1,048,576 pixels, with sides up to 4096 px.");
    var px=new int[w*h];new FormatConvertedBitmap(bmp,PixelFormats.Bgra32,null,0).CopyPixels(px,w*4,0);
    return Flat(w,h,px,name);
   }
  }
  static Picture Vanilla(ZipArchive zip,string name){
   var entry=zip.GetEntry(name+".png");if(entry==null||entry.Length>16777216)throw new InvalidDataException("Missing texture.");
   Picture p;using(var stream=entry.Open())p=Decode(stream,"Original");
   var meta=zip.GetEntry(name+".png.mcmeta");
   if(meta!=null&&meta.Length<1048576)using(var r=new StreamReader(meta.Open()))p.meta=r.ReadToEnd();
   return p;
  }
  static byte[] Png(Picture p){
   var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(Art(p.w,p.h,Composite(p))));
   using(var ms=new MemoryStream()){encoder.Save(ms);return ms.ToArray();}
  }
  static void Write(ZipArchive zip,string path,byte[] data){
   using(var file=zip.CreateEntry(path).Open())file.Write(data,0,data.Length);
  }
  static void Atomic(string path,Action<Stream> write){
   var temp=path+"."+Guid.NewGuid().ToString("N");
   try{
    using(var output=File.Create(temp))write(output);
    if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
   }finally{if(File.Exists(temp))File.Delete(temp);}
  }
  // Store only the edited picture on a stroke, preserving hidden layers and transparent RGB.
  string FileFor(string id){return Path.Combine(folder,Guid.ParseExact(id,"N").ToString("N")+".paint");}
  static void SavePicture(string path,Picture pic){
   Atomic(path,output=>{
    using(var z=new System.IO.Compression.GZipStream(output,CompressionMode.Compress,true))
    using(var b=new BinaryWriter(z)){
     b.Write(2);b.Write(pic.w);b.Write(pic.h);b.Write(pic.active);b.Write(pic.meta??"");b.Write(pic.layers.Count);
     var bytes=new byte[pic.w*pic.h*4];
     foreach(var l in pic.layers){
      b.Write(l.name);b.Write(l.visible);b.Write(l.opacity);b.Write(l.blend);Buffer.BlockCopy(l.px,0,bytes,0,bytes.Length);b.Write(bytes);
     }
    }
   });
  }
  Picture Saved(string name){
   return ReadPaint(FileFor(draft.files[name]));}
  static Picture ReadPaint(string path){
   using(var f=File.OpenRead(path))
   using(var b=new BinaryReader(new GZipStream(f,CompressionMode.Decompress))){
    int format=b.ReadInt32();if(format!=1&&format!=2)throw new InvalidDataException();
    var p=new Picture{w=b.ReadInt32(),h=b.ReadInt32(),active=b.ReadInt32(),meta=b.ReadString()};
    int count=b.ReadInt32();
    if(p.w<1||p.h<1||p.w>4096||p.h>4096||p.w*p.h>1048576||count<1||count>128||count*p.w*p.h>16777216||p.active<0||p.active>=count)throw new InvalidDataException();
    for(int j=0;j<count;j++){
     var layer=new Sheet{name=b.ReadString(),visible=b.ReadBoolean(),opacity=b.ReadInt32(),px=new int[p.w*p.h]};
     if(format==2){layer.blend=b.ReadInt32();if(layer.blend<0||layer.blend>=blendNames.Length)throw new InvalidDataException();}
     var bytes=b.ReadBytes(layer.px.Length*4);Buffer.BlockCopy(bytes,0,layer.px,0,layer.px.Length*4);p.layers.Add(layer);
    }
    return p;
   }
  }
  void Load(string name){
   Picture next;
   if(draft.files.ContainsKey(name))next=Saved(name);
   else using(var z=ZipFile.OpenRead(library))next=Vanilla(z,name);
   selection=Int32Rect.Empty;key=name;pic=next;undo.Clear();redo.Clear();zoom=panX=panY=0;draft.selected=key;
  }
  void Schedule(bool pixels){
   dirty=true;changed|=pixels;timer.Stop();timer.Start();
   SaveState("Saving…");
  }
  public bool Flush(){
   timer.Stop();
   if(!dirty)return true;
   try{
    bool update=changed;
    if(changed){
     string id;if(!draft.files.TryGetValue(key,out id))id=Guid.NewGuid().ToString("N");
     if(File.Exists(FileFor(id)))Snapshot(id);
     SavePicture(FileFor(id),pic);draft.files[key]=id;draft.selected=key;
    }
    var json=Encoding.UTF8.GetBytes(Runner.Json().Serialize(draft));Atomic(indexFile,s=>s.Write(json,0,json.Length));
    dirty=changed=false;QueueNative();
    SaveState("Saved");
    if(Visible&&countLabel!=null){UpdateCount();if(update&&mine)RefreshLibrary();}
    return true;
   }catch(Exception ex){Note("Could not save this draft. "+ex.Message,true);SaveState("Save failed");return false;}
  }
  public byte[] PackBytes(){
   if(!Flush())throw new IOException("Could not save your changes.");
   if(draft.files.Count==0)throw new InvalidOperationException("Paint a texture or add a PNG before exporting.");
   return BuildPack();
  }
  // Preserve custom sections, filters, overlays and formatted descriptions.
  // Only the format range belongs to the active export target.
  static object PackMetadata(string source,string prefix,string title,int[] format){
   var root=new Dictionary<string,object>();
   if(File.Exists(source))using(var zip=ZipFile.OpenRead(source)){
    var entry=zip.GetEntry((prefix??"")+"pack.mcmeta");
    if(entry!=null){
     if(entry.Length>1048576)throw new InvalidDataException("pack.mcmeta exceeds 1 MB.");
     try{
      using(var reader=new StreamReader(entry.Open()))
       root=Runner.Json().Deserialize<Dictionary<string,object>>(reader.ReadToEnd());
     }catch(Exception ex){throw new InvalidDataException("Cannot read the original pack.mcmeta. "+ex.Message);}
     if(root==null)throw new InvalidDataException("Expected an object in pack.mcmeta.");
    }
   }
   object data;
   var pack=root.TryGetValue("pack",out data)?data as Dictionary<string,object>:new Dictionary<string,object>();
   if(pack==null)throw new InvalidDataException("Invalid pack section in pack.mcmeta.");
   root["pack"]=pack;
   if(!pack.ContainsKey("description"))pack["description"]=title;
   foreach(var key in new[]{"pack_format","supported_formats","min_format","max_format"})pack.Remove(key);
   if(format[0]>=65)pack["min_format"]=pack["max_format"]=format;
   else pack["pack_format"]=format[0];
   return root;
  }
  byte[] BuildPack(){
   var format=host.releases[version];
   var meta=PackMetadata(Path.Combine(folder,"source.zip"),draft.prefix,draft.name,format);
   using(var ms=new MemoryStream()){
    using(var zip=new ZipArchive(ms,ZipArchiveMode.Create,true)){
     Write(zip,"pack.mcmeta",Encoding.UTF8.GetBytes(Runner.Json().Serialize(meta)));
     bool cover=Extras(zip);
     foreach(var name in draft.files.Keys){
      if(!Valid(name))throw new InvalidDataException("Invalid texture path.");
      var image=Saved(name);var png=Png(image);string path=TexturePath(name);
      Write(zip,path,png);
      if(!string.IsNullOrEmpty(image.meta))Write(zip,path+".mcmeta",Encoding.UTF8.GetBytes(image.meta));
      if(!cover&&image.w==image.h){Write(zip,"pack.png",png);cover=true;}
     }
    }
    return ms.ToArray();
   }
  }
  bool Ask(string message){return host.Confirm(message);}
  void Export(bool install){
   try{
    if(!Flush())return;
    string title=Regex.Replace(draft.name,@"[^\w -]","").Trim();
    if(title==""){Note("Give the pack a name.");return;}
    if(draft.files.Count==0){Note("Paint a texture or add a PNG before exporting.");return;}
    string path;
    if(install){
     string dest=Path.Combine(root,"instances",version,"resourcepacks");Directory.CreateDirectory(dest);path=Path.Combine(dest,"Slate - "+title+".zip");
     if(File.Exists(path)&&!Ask("Replace your installed copy of this pack?"))return;
    }else{
     var d=new Microsoft.Win32.SaveFileDialog{FileName=title+".zip",Filter="Resource pack|*.zip"};
     if(d.ShowDialog(host.launcher)!=true)return;path=d.FileName;
    }
    byte[] data=PackBytes();Atomic(path,s=>s.Write(data,0,data.Length));
    Note(install?"Installed for "+version+". Enable it in Resource Packs.":"Exported "+draft.files.Count+" textures to "+Path.GetFileName(path));
   }catch(Exception ex){Note(ex.Message,true);}
  }
 }
}
