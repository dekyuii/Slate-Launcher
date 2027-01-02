using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;

partial class Slate {
 sealed partial class Studio {
  readonly string[] kit={"diamond_sword","bow","ender_pearl","golden_apple","diamond_pickaxe","water_bucket","arrow","apple","iron_sword"};
  readonly string[] armor={"helmet","chestplate","leggings","boots"};
  Border gearPanel;
  Viewbox hotbar;
  Grid sparks;
  bool gearOpen;
  string GearPath(bool leggings){
   string metal="diamond";
   foreach(var kind in new[]{"diamond","gold","iron","netherite","chainmail","leather"})
    if(key.Contains("/"+kind+"_layer_")||key.EndsWith("/"+kind))metal=kind;
   var modern="entity/equipment/"+(leggings?"humanoid_leggings/":"humanoid/")+metal;
   return entries.ContainsKey(modern)?modern:"models/armor/"+metal+(leggings?"_layer_2":"_layer_1");
  }
  // Coordinates are on the 64 x 32 biped equipment sheet. Each face uses its own region.
  static void ArmorPart(Blocks m,string path,double x,double y,double z,double w,double h,double d,int u,int v,int a,int b,int c){
   var X=new Vector3D(w,0,0);var Y=new Vector3D(0,h,0);var Z=new Vector3D(0,0,d);
   var o=new Point3D(x-w/2,y,z-d/2);
   m.Quad(path,o+Z,X,Y,(u+c)/64d,(v+c)/32d,(u+c+a)/64d,(v+c+b)/32d);
   m.Quad(path,o+X,-X,Y,(u+c+a+c)/64d,(v+c)/32d,(u+c+a+c+a)/64d,(v+c+b)/32d);
   m.Quad(path,o,Z,Y,u/64d,(v+c)/32d,(u+c)/64d,(v+c+b)/32d);
   m.Quad(path,o+X+Z,-Z,Y,(u+c+a)/64d,(v+c)/32d,(u+c+a+c)/64d,(v+c+b)/32d);
   m.Quad(path,o+Y+Z,X,-Z,(u+c)/64d,v/32d,(u+c+a)/64d,(v+c)/32d);
   m.Quad(path,o,X,Z,(u+c+a)/64d,v/32d,(u+c+a+a)/64d,(v+c)/32d);
  }
  void ArmorModel(Blocks map){
   string plate=GearPath(false),pants=GearPath(true);
   map.Box3("#484656",0,1.55,0,.42,.4,.42);
   map.Box3("#343342",0,.86,0,.43,.65,.21);
   ArmorPart(map,plate,0,1.52,0,.56,.55,.56,0,0,8,8,8);
   ArmorPart(map,plate,0,.86,0,.51,.66,.31,16,16,8,12,4);
   for(int sign=-1;sign<=1;sign+=2){
    map.Box3("#343342",sign*.14,.23,0,.23,.64,.22);
    map.Box3("#484656",sign*.42,.86,0,.21,.63,.22);
    ArmorPart(map,plate,sign*.42,.86,0,.29,.66,.31,40,16,4,12,4);
    ArmorPart(map,pants,sign*.14,.23,0,.269,.64,.265,0,16,4,12,4);
    ArmorPart(map,plate,sign*.14,.23,0,.28,.64,.29,0,16,4,12,4);
   }
  }
  string ScenePath(string tile){return tile.Contains("/")?tile:TilePath(tile);}
  BitmapSource Sprite(string path){
   if(path==key&&comparison!=1)return Art(pic.w,FirstHeight(pic),composite);
   if(comparison!=1&&draft.files.ContainsKey(path)){
    BitmapSource cached;if(textures3.TryGetValue("slot:"+path,out cached))return cached;
    var p=Saved(path);return textures3["slot:"+path]=Art(p.w,FirstHeight(p),Composite(p));
   }
   PreviewData sample;if(thumbs.TryGetValue(path,out sample))return sample.image;
   Picture vanilla=Original(path);
   if(vanilla==null)return null;
   var bitmap=Art(vanilla.w,FirstHeight(vanilla),vanilla.Layer.px);
   if(thumbs.Count<300)thumbs[path]=new PreviewData{image=bitmap,tip=path+".png"};
   return bitmap;
  }
  static Image SpriteAt(Canvas panel,BitmapSource img,int x,int y,int w,int h){
   var mark=Put(panel,new Image{Source=img,Width=w,Height=h,Stretch=Stretch.Fill});
   Canvas.SetLeft(mark,x);Canvas.SetTop(mark,y);
   RenderOptions.SetBitmapScalingMode(mark,BitmapScalingMode.NearestNeighbor);return mark;
  }
  void Slot(Canvas panel,string path,int x,int y){
   var img=Sprite(path);if(img==null)return;
   var icon=SpriteAt(panel,img,x,y,16,16);
   icon.Cursor=Cursors.Hand;icon.ToolTip=Human(path);icon.MouseLeftButtonDown+=(s,e)=>{
    e.Handled=true;SetInventory(false);Select(path);skyPanel.Focus();
   };
  }
  void SetInventory(bool show){
   try{ShowGear(show);}catch(Exception ex){gearOpen=false;gearPanel.Visibility=Visibility.Collapsed;Note("Could not show inventory. "+ex.Message,true);}
  }
  void ShowGear(bool show){
   gearOpen=show;
   gearPanel.Visibility=show?Visibility.Visible:Visibility.Collapsed;
   if(show){
    spinning=false;ReleaseCamera();RestHand();
    var panel=new Canvas{Width=176,Height=166,Background=B(Raised)};
    var sheet=Sprite("gui/container/inventory");
    if(sheet!=null){
     int width=Math.Max(1,sheet.PixelWidth*176/256),height=Math.Max(1,sheet.PixelHeight*166/256);
     SpriteAt(panel,new CroppedBitmap(sheet,new Int32Rect(0,0,width,height)),0,0,176,166);
    }
    for(int i=0;i<armor.Length;i++)Slot(panel,VersionPath("item/diamond_"+armor[i]),8,8+i*18);
    var items=new[]{key}.Concat(draft.files.Keys).Concat(featured.Select(n=>VersionPath("item/"+n))).Concat(entries.Keys.Where(p=>p.StartsWith(VersionPath("item/"))).OrderBy(p=>p)).Where(p=>entries.ContainsKey(p)||draft.files.ContainsKey(p)).Distinct().Take(27).ToArray();
    for(int i=0;i<items.Length;i++)Slot(panel,items[i],8+(i%9)*18,84+(i/9)*18);
    for(int i=0;i<9;i++)Slot(panel,VersionPath("item/"+kit[i]),8+18*i,142);
    Slot(panel,key,44,30);
    var view=new Viewbox{Child=panel,Margin=new Thickness(12),MaxHeight=450};
    gearPanel.Child=view;
   }else gearPanel.Child=null;
   SceneControls();skyPanel.Focus();
  }
  void DrawHud(){
   hotbar.Visibility=hud&&comparison==0?Visibility.Visible:Visibility.Collapsed;
   if(hotbar.Visibility==Visibility.Collapsed){hotbar.Child=null;return;}
   var panel=new Canvas{Width=182,Height=46};
   var bar=Sprite("gui/sprites/hud/hotbar");
   if(bar!=null)SpriteAt(panel,bar,0,24,182,22);
   else{
    var bg=Put(panel,new Border{Width=182,Height=22,Background=B("C61B1C21")});Canvas.SetTop(bg,24);
   }
   var focus=Sprite("gui/sprites/hud/hotbar_selection");if(focus!=null)SpriteAt(panel,focus,-1,23,24,23);
   for(int i=0;i<9;i++){
    var item=i==0?heldItem:Sprite(VersionPath("item/"+kit[i]));
    if(item!=null)SpriteAt(panel,item,3+i*20,27,16,16);
   }
   foreach(string name in new[]{"armor_full","heart/full","food_full"}){
    var img=Sprite("gui/sprites/hud/"+name);
    if(img==null)continue;
    for(int i=0;i<10;i++)SpriteAt(panel,img,(name=="food_full"?101:0)+i*8,name=="armor_full"?0:10,9,9);
   }
   hotbar.Child=panel;
  }

 }
}
