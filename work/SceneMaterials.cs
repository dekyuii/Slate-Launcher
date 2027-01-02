using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Controls;

partial class Slate {
 sealed partial class Studio {
  static readonly Dictionary<string,string> legacyTiles=new Dictionary<string,string>{
   {"grass_block_top","grass_top"},{"grass_block_side","grass_side"},{"oak_log","log_oak"},{"oak_log_top","log_oak_top"},
   {"spruce_log","log_spruce"},{"spruce_log_top","log_spruce_top"},{"oak_planks","planks_oak"},{"spruce_planks","planks_spruce"},
   {"oak_leaves","leaves_oak"},{"spruce_leaves","leaves_spruce"},{"dirt_path_top","grass_path_top"},{"stone_bricks","stonebrick"},
   {"polished_andesite","stone_andesite_smooth"},{"poppy","flower_rose"},{"dandelion","flower_dandelion"},
   {"purple_stained_glass","glass_purple"},{"bricks","brick"},{"coarse_dirt","dirt_coarse"}
  };
  string TilePath(string tile){
   string name=VersionPath("block/"+tile),old;
   if(tile=="short_grass"&&!entries.ContainsKey(name))return VersionPath("block/"+(host.releases[version][0]<4?"tallgrass":"grass"));
   if(!entries.ContainsKey(name)&&legacyTiles.TryGetValue(tile,out old))name=VersionPath("block/"+old);
   return name;
  }
  static Color Tone(string value){return (Color)ColorConverter.ConvertFromString(value);}
  static BitmapSource SamplePixels(int w,int h,int[] pixels,int tint,bool solid){
   // Scale tiny pixel art before WPF's 3D sampler filters the material.
   int factor=Math.Max(1,192/Math.Max(w,h));
   int[] data=new int[w*h*factor*factor];
   for(int y=0;y<h;y++)for(int x=0;x<w;x++){
    int c=pixels[y*w+x];
    if(tint!=0){
     int r=((c>>16)&255)*((tint>>16)&255)/255,g=((c>>8)&255)*((tint>>8)&255)/255,b=(c&255)*(tint&255)/255;
     c=(c&unchecked((int)0xff000000))|(r<<16)|(g<<8)|b;
    }
    if(solid)c=Over(unchecked((int)0xff234626),c,100);
    for(int j=0;j<factor;j++)for(int i=0;i<factor;i++)data[(y*factor+j)*w*factor+x*factor+i]=c;
   }
   return Art(w*factor,h*factor,data);
  }
  sealed class SceneData {
   public Blocks map;
   public Model3DGroup world=new Model3DGroup(),subject=new Model3DGroup();
   public Dictionary<string,GeometryModel3D> surfaces=new Dictionary<string,GeometryModel3D>();
   public bool original;
  }
  SceneData live,original;
  readonly Dictionary<string,BitmapSource> textures3=new Dictionary<string,BitmapSource>();
  ZipArchive previewArchive;
  string lastSubject;
  bool refreshingPreview;
  Picture Original(string path){
   if(!entries.ContainsKey(path))return null;
   if(previewArchive==null)previewArchive=ZipFile.OpenRead(library);
   return Vanilla(previewArchive,path);
  }
  static int FirstHeight(Picture p){return p.h>p.w&&p.h%p.w==0&&!string.IsNullOrEmpty(p.meta)?p.w:p.h;}
  Material Surface3(string tile,bool vanilla){
   if(tile=="contact"){
    var shade=new RadialGradientBrush(Color.FromArgb(130,14,9,24),Color.FromArgb(0,14,9,24));
    return new DiffuseMaterial(shade);
   }
   if(tile.StartsWith("#"))return new DiffuseMaterial(new SolidColorBrush(Tone(tile)));
   string path=ScenePath(tile);
   bool edited=!vanilla&&(path==key||draft.files.ContainsKey(path));
   string cacheKey=(edited?"paint:":"base:")+path;
   BitmapSource image;
   if(!textures3.TryGetValue(cacheKey,out image)){
    Picture p=edited?(path==key?pic:Saved(path)):Original(path);
    if(p==null&&tile=="short_grass")return new DiffuseMaterial(Brushes.Transparent);
    if(p==null)return new DiffuseMaterial(new SolidColorBrush(Tone(tile.Contains("path")?"#A98754":tile.Contains("leaves")?"#518634":"#898783")));
    int tint=tile=="grass_block_top"||tile=="short_grass"?0x99CE64:tile=="oak_leaves"?0x7BB447:tile=="spruce_leaves"?0x649875:tile=="water_still"?0x488DFF:0;
    image=SamplePixels(p.w,FirstHeight(p),edited&&path==key?composite:Composite(p),tint,tile.EndsWith("leaves"));
    textures3[cacheKey]=image;
   }
   var brush=new ImageBrush(image);
   var mat=new MaterialGroup();
   mat.Children.Add(new DiffuseMaterial(brush));
   if(tile=="glowstone"||tile=="magma")mat.Children.Add(new EmissiveMaterial(brush){Color=Color.FromRgb(224,186,129)});
   mat.Freeze();return mat;
  }
  SceneData Assemble(Blocks geometry,bool vanilla){
   var s=new SceneData{map=geometry,original=vanilla};
   // Draw leggings before the larger transparent boot shell writes to the depth buffer.
   string pants=GearPath(true),plate=GearPath(false);
   foreach(var pair in geometry.batches.OrderBy(p=>p.Key=="contact"?4:p.Key==plate?3:p.Key==pants?2:p.Key=="water_still"||p.Key=="short_grass"||p.Key=="poppy"||p.Key=="dandelion"?1:0)){
    var model=new GeometryModel3D(pair.Value,Surface3(pair.Key,vanilla));
    s.world.Children.Add(model);s.surfaces.Add(pair.Key,model);
   }
   return s;
  }
  void Subject(SceneData s){
   s.subject.Children.Clear();
   var p=s.original?Original(key):pic;
   if(p==null)return;
   var pixels=s.original?Composite(p):composite;
   int height=FirstHeight(p);
   bool block=(key.StartsWith("block/")||key.StartsWith("blocks/"))&&!key.EndsWith("/torch");
   var image=SamplePixels(p.w,height,pixels,0,false);
   var brush=new ImageBrush(image);
   var mat=new MaterialGroup();
   mat.Children.Add(new DiffuseMaterial(brush));
   mat.Children.Add(new EmissiveMaterial(brush){Color=Color.FromRgb(32,32,32)});
   mat.Freeze();
   var model=Blocks.Model(block,pixels,p.w,height);
   if(!s.original)SetHand(model,mat,image,block);
   if(biome!="PvP")foreach(var mesh in model.batches.Values){
    s.map.Shade(mesh,false);mesh.Freeze();
    s.subject.Children.Add(new GeometryModel3D(mesh,mat));
   }
  }
  void RefreshSubject(){if(inspection!=null)return;if(heartbeat!=null)return;
   if(live==null)return;
   bool swapped=lastSubject!=key;
   if(swapped&&biome=="PvP"&&!live.surfaces.ContainsKey(GearPath(false))){LoadScene();return;}
   lastSubject=key;
   textures3.Remove("paint:"+key);
   textures3.Remove("slot:"+key);
   foreach(var surface in live.surfaces)if(ScenePath(surface.Key)==key)surface.Value.Material=Surface3(surface.Key,false);
   Subject(live);
   if(swapped&&hud)Equip();
   if(swapped&&original!=null)Subject(original);
   if(swapped&&gearOpen)SetInventory(false);
   if(swapped)SceneControls();
  }
  void QueueScene(){if(inspection!=null){inspection.Change();return;}if(heartbeat!=null)return;
   if(live==null||refreshingPreview)return;
   refreshingPreview=true;
   host.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Render,new Action(()=>{
    refreshingPreview=false;
    if(live!=null)try{RefreshSubject();}catch(Exception e){PreviewFailure(e);}
   }));
  }
  void PreviewFailure(Exception ex){CloseScene();Note("Preview unavailable. "+ex.Message,true);}
  readonly Model3DGroup sunlight=new Model3DGroup();
  void AttachScene(Viewport3D viewport,SceneData data){
   viewport.Children.Clear();
   foreach(var part in new[]{sunlight,skyObjects,data.world,data.subject})viewport.Children.Add(new ModelVisual3D{Content=part});
  }
  void LoadScene(){if(inspection!=null){inspection.Change();return;}if(heartbeat!=null){QueueNative();return;}
   try{
    textures3.Clear();lastSubject=null;original=null;
    beforeView.Children.Clear();
    var map=Blocks.Landscape(biome);
    if(biome=="PvP")ArmorModel(map);
    map.Bake();
    live=Assemble(map,false);LightScene();AttachScene(sceneView,live);RefreshSubject();CompareScene(comparison);
   }catch(Exception ex){PreviewFailure(ex);}
  }
  void CompareScene(int mode){
   if(live==null)return;
   try{
    if(mode!=0&&original==null){
     original=Assemble(live.map,true);Subject(original);AttachScene(beforeView,original);
    }
    comparison=mode;
    beforeView.Visibility=mode==0?Visibility.Collapsed:Visibility.Visible;
    sceneView.Visibility=mode==1?Visibility.Collapsed:Visibility.Visible;
    divider.Visibility=mode==2?Visibility.Visible:Visibility.Collapsed;
    ClipCompare();SceneControls();
   }catch(Exception ex){PreviewFailure(ex);}
  }
  void ClipCompare(){
   double x=skyPanel.ActualWidth*dividerRatio;
   beforeView.Clip=comparison==2?new RectangleGeometry(new Rect(0,0,x,skyPanel.ActualHeight)):null;
   sceneView.Clip=comparison==2?new RectangleGeometry(new Rect(x,0,Math.Max(0,skyPanel.ActualWidth-x),skyPanel.ActualHeight)):null;
   divider.Margin=new Thickness(Math.Max(0,x-7),0,0,0);
  }
 }
}
