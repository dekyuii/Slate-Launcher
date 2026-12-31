using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;

partial class Slate {
 sealed partial class Studio {
  Viewport3D handView;
  PerspectiveCamera handCamera;
  Model3DGroup handGeometry,handLights;
  MatrixTransform3D pose;
  bool holdingBlock;
  double aspectHand,stepPhase,stride,swayX,swayY,land,equip,swing=1;
  Image sweep;
  readonly List<BitmapSource> sweepFrames=new List<BitmapSource>();
  void CreateHand(){
   handCamera=new PerspectiveCamera(new Point3D(0,0,3),new Vector3D(0,0,-1),new Vector3D(0,1,0),60);
   handView=Put(skyPanel,new Viewport3D{Camera=handCamera,IsHitTestVisible=false});
   handLights=new Model3DGroup();
   pose=new MatrixTransform3D();
   handGeometry=new Model3DGroup{Transform=pose};
   handView.Children.Add(new ModelVisual3D{Content=handLights});
   handView.Children.Add(new ModelVisual3D{Content=handGeometry});
   FitHand();
  }
  void FitHand(){
   aspectHand=Math.Max(.2,skyPanel.ActualWidth/Math.Max(1,skyPanel.ActualHeight));
   handCamera.FieldOfView=360/Math.PI*Math.Atan(aspectHand/3);
   PoseHand();
  }
  void LightHand(){
   handLights.Children.Clear();
   var light=handLight;
   light.ScR*=.64f;light.ScG*=.64f;light.ScB*=.64f;
   handLights.Children.Add(new AmbientLight(light));
   handLights.Children.Add(new DirectionalLight(light,new Vector3D(.44,-1,-.6)));
  }
  void SetHand(Blocks source,Material mat,BitmapSource image,bool block){
   heldItem=image;holdingBlock=block;
   handGeometry.Children.Clear();
   foreach(var mesh in source.batches.Values){
    // Keep the physical face normals here as the model rotates relative to the light.
    var copy=mesh.Clone();copy.Freeze();
    handGeometry.Children.Add(new GeometryModel3D(copy,mat));
   }
   if(hud){PoseHand();DrawHud();}
  }
  void ReleaseHand(){
   sweepFrames.Clear();sweep=null;handView=null;pose=null;handLights=handGeometry=null;handCamera=null;
   stepPhase=stride=swayX=swayY=land=equip=0;swing=1;
  }
  void RestHand(){
   swing=1;stride=swayX=swayY=land=equip=0;
   sparks.Children.Clear();sweep=null;PoseHand();
  }
  void Equip(){
   if(!host.Motion||gearOpen)return;
   swing=1;equip=1;sparks.Children.Clear();sweep=null;StartCamera();
  }
  void HitPreview(){
   if(!hud||gearOpen||comparison!=0||swing<.45)return;
   if(!host.Motion)return;
   swing=0;equip=0;
   sparks.Children.Clear();sweepFrames.Clear();sweep=null;
   try{
    if(key.StartsWith("particle/"))sweepFrames.Add(heldItem);
    else if(key.EndsWith("_sword")){
     for(int i=0;i<8;i++){
      var frame=Sprite("particle/sweep_"+i);
      if(frame!=null)sweepFrames.Add(frame);
     }
    }
   }catch(Exception ex){Note(ex.Message);}
   if(sweepFrames.Count!=0){
    sweep=Put(sparks,new Image{Height=skyPanel.ActualHeight*.19,Opacity=0});
    RenderOptions.SetBitmapScalingMode(sweep,BitmapScalingMode.NearestNeighbor);
   }
   StartCamera();
  }
  void PoseHand(){
   if(pose==null||!hud)return;
   double arc=Math.Sin(Math.PI*Math.Sqrt(swing)),strike=Math.Sin(Math.PI*swing);
   double wobble=Math.Sin(stepPhase)*stride,vertical=Math.Abs(Math.Cos(stepPhase))*stride;
   double size=(holdingBlock?.37:.745)*Math.Min(1,.49+.44*aspectHand);
   var m=Matrix3D.Identity;
   m.Translate(holdingBlock?new Vector3D(0,-.9,0):new Vector3D(.46,-.51,0));
   m.Scale(new Vector3D(size,size,holdingBlock?size:size*.72));
   m.Rotate(new Quaternion(new Vector3D(0,1,0),(holdingBlock?36:32)-arc*64));
   m.Rotate(new Quaternion(new Vector3D(1,0,0),(holdingBlock?23:2)-strike*54+swayY*20));
   m.Rotate(new Quaternion(new Vector3D(0,0,1),(holdingBlock?0:14)+arc*53+wobble*3-swayX*22));
   m.Translate(new Vector3D(aspectHand*(holdingBlock?.7:.625)-.4*arc+.052*wobble+swayX,
    (holdingBlock?-.59:-.87)+.23*arc-.1*strike-.054*vertical+swayY-land-equip*1.22,
    -.31*strike+.045*vertical));
   pose.Matrix=m;
  }
  bool HandFrame(double dt,double travelled){
   if(!host.Motion)return false;
   double target=travelled>.0001&&jump==0?1:0;
   stride+=(target-stride)*(1-Math.Exp(-dt*14));
   if(stride<.002)stride=0;
   if(jump==0)stepPhase=(stepPhase+travelled*2.54)%(2*Math.PI);
   swayX*=Math.Exp(-dt*10);swayY*=Math.Exp(-dt*10);land*=Math.Exp(-dt*13);
   if(Math.Abs(swayX)<.001)swayX=0;
   if(Math.Abs(swayY)<.001)swayY=0;
   if(land<.001)land=0;
   equip=Math.Max(0,equip-dt*4.6);
   swing=Math.Min(1,swing+dt/.31);
   if(sweep!=null&&sweepFrames.Count>0){
    double t=(swing-.19)/.8;
    if(t>=1){sparks.Children.Clear();sweep=null;}
    else if(t>=0){sweep.Source=sweepFrames[(int)(t*sweepFrames.Count)];sweep.Opacity=.88*(1-t*t);}
   }
   PoseHand();
   return stride>0||swayX!=0||swayY!=0||land>0||equip>0||swing<1;
  }
 }
}
