using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;

partial class Slate {
 sealed partial class Studio {
  double walkFov=82;
  double yaw,pitch,distance,walkX,walkZ,eyeY,jump,speedY;
  Point lastDrag,pressPoint;
  bool moved;
  TimeSpan frameTime;
  bool frameActive;
  void ResetCamera(){
   yaw=.32;pitch=.125;distance=3.55;walking=spinning=false;
   jump=speedY=0;hud=false;RestHand();CameraPose();
  }
  void CameraPose(){
   var front=new Vector3D(-Math.Sin(yaw)*Math.Cos(pitch),-Math.Sin(pitch),-Math.Cos(yaw)*Math.Cos(pitch));
   double side=.026*Math.Sin(stepPhase)*stride;
   lens.Position=walking?new Point3D(walkX+side*Math.Cos(yaw),eyeY+jump-.036*stride*Math.Abs(Math.Cos(stepPhase))-land*.32,walkZ-side*Math.Sin(yaw)):new Point3D(0,.94,0)-front*distance;
   lens.LookDirection=front;
   TrackSky();
   double aspect=skyPanel.ActualWidth/Math.Max(1,skyPanel.ActualHeight);
   lens.FieldOfView=walking?walkFov:Math.Min(110,360/Math.PI*Math.Atan(.44*Math.Max(1,aspect)));
  }
  void Walk(){
   if(walking)return;
   walking=true;spinning=false;hud=true;Equip();
   walkFov=82;
   walkX=lens.Position.X;walkZ=lens.Position.Z;eyeY=1.62;
   if(!CanStep(walkX,walkZ)){walkX=0;walkZ=3.6;yaw=0;}
   eyeY+=live.map.Height((int)Math.Round(walkX),(int)Math.Round(walkZ));
   pitch=host.ClampSize(pitch,-.4,.32);
   CameraPose();SceneControls();
  }
  void Spin(){
   if(walking)ResetCamera();
   spinning=!spinning;SceneControls();skyPanel.Focus();StartCamera();
  }
  void StartCamera(){
   if(frameActive)return;
   frameActive=true;frameTime=TimeSpan.MinValue;CompositionTarget.Rendering+=FrameCamera;
  }
  void StopFrames(){
   if(frameActive)CompositionTarget.Rendering-=FrameCamera;
   frameActive=false;
  }
  void ReleaseCamera(){
   StopFrames();dragging=false;
   if(skyPanel!=null&&skyPanel.IsMouseCaptured)skyPanel.ReleaseMouseCapture();
  }
  void HookCamera(){
   skyPanel.MouseLeftButtonDown+=(s,e)=>{
    if(gearOpen)return;
    skyPanel.Focus();moved=false;pressPoint=lastDrag=e.GetPosition(skyPanel);dragging=skyPanel.CaptureMouse();
    if(spinning){spinning=false;SceneControls();}e.Handled=true;
   };
   skyPanel.MouseMove+=(s,e)=>{
    if(!dragging)return;
    var p=e.GetPosition(skyPanel);
    if(!moved&&(p-pressPoint).Length<3)return;
    moved=true;
    if(walking&&host.Motion){
     swayX=host.ClampSize(swayX-(p.X-lastDrag.X)*.0016,-.14,.14);
     swayY=host.ClampSize(swayY+(p.Y-lastDrag.Y)*.0014,-.11,.11);StartCamera();
    }
    yaw+=(p.X-lastDrag.X)*(walking?-.006:-.009);
    pitch=host.ClampSize(pitch+(p.Y-lastDrag.Y)*(walking?.006:.008),walking?-1.4:-.13,1.44);
    lastDrag=p;CameraPose();
   };
   skyPanel.MouseLeftButtonUp+=(s,e)=>{
    bool click=dragging&&!moved&&(e.GetPosition(skyPanel)-pressPoint).Length<3;
    skyPanel.ReleaseMouseCapture();
    if(click){if(!walking||Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))PickSurface(e.GetPosition(skyPanel));else HitPreview();}
   };
   skyPanel.LostMouseCapture+=(s,e)=>dragging=false;
   skyPanel.MouseWheel+=(s,e)=>{
    if(walking)lens.FieldOfView=walkFov=host.ClampSize(lens.FieldOfView-e.Delta/24.0,42,100);
    else{distance=host.ClampSize(distance*Math.Pow(.865,e.Delta/120.0),1.35,14);CameraPose();}
    e.Handled=true;
   };
   skyPanel.IsVisibleChanged+=(s,e)=>{if(s!=skyPanel)return;if(!skyPanel.IsVisible)ReleaseCamera();else if(spinning)StartCamera();};
  }
  bool SceneKey(KeyEventArgs e){
   if(live==null||expanded||inspection!=null)return false;if(heartbeat!=null){if(e.Key==Key.Escape){CloseScene();return true;}return false;}
   if(gearOpen){
    if(e.Key==Key.Escape||e.Key==Key.E)SetInventory(false);
    return true;
   }
   if(e.Key==Key.Escape&&!stage.IsMouseCaptured){CloseScene();return true;}
   if(Keyboard.Modifiers.HasFlag(ModifierKeys.Control))return false;
   if((splitScene||StudioFloat("3D preview"))&&!skyPanel.IsKeyboardFocusWithin)return false;
   if(e.Key==Key.E){if(!e.IsRepeat)SetInventory(true);return true;}
   if(e.Key==Key.R){ResetCamera();SceneControls();return true;}
   if(e.Key==Key.W||e.Key==Key.A||e.Key==Key.S||e.Key==Key.D||e.Key==Key.Space){
    skyPanel.Focus();Walk();
    if(e.Key==Key.Space&&!e.IsRepeat&&jump==0)speedY=5.6;
    StartCamera();return true;
   }
   return !splitScene&&bindings.ContainsKey(e.Key);
  }
  bool CanStep(double x,double z){
   if(Math.Abs(x)>17.8||Math.Abs(z)>17.8)return false;
   for(int i=-1;i<=1;i+=2)for(int j=-1;j<=1;j+=2){
    int a=(int)Math.Round(x+i*.2),b=(int)Math.Round(z+j*.2);
    if(live.map.blocked.Contains(Blocks.Cell(a,b))||live.map.Height(a,b)>eyeY-1.62+jump+1.05)return false;
   }
   return true;
  }
  void MoveCamera(double right,double forward,double dt){
   double scale=dt*4.25/Math.Max(1,Math.Sqrt(right*right+forward*forward));
   double x=walkX+(right*Math.Cos(yaw)-forward*Math.Sin(yaw))*scale;
   double z=walkZ-(right*Math.Sin(yaw)+forward*Math.Cos(yaw))*scale;
   if(CanStep(x,walkZ))walkX=x;
   if(CanStep(walkX,z))walkZ=z;
   double target=live.map.Height((int)Math.Round(walkX),(int)Math.Round(walkZ))+1.62;
   eyeY+=(target-eyeY)*Math.Min(1,dt*14);
   double above=jump;
   speedY-=15*dt;jump=Math.Max(0,jump+speedY*dt);
   if(above>0&&jump==0&&host.Motion)land=.12;
   if(jump<=0)speedY=0;
   CameraPose();
  }
  void FrameCamera(object sender,EventArgs e){
   if(live==null||!skyPanel.IsVisible||!Visible){ReleaseCamera();return;}
   TimeSpan now=((RenderingEventArgs)e).RenderingTime;
   double dt=frameTime==TimeSpan.MinValue?0:Math.Min(.05,(now-frameTime).TotalSeconds);
   frameTime=now;
   if(spinning){yaw+=dt*.78;CameraPose();return;}
   if(!walking){if(!HandFrame(dt,0))StopFrames();return;}
   bool focused=skyPanel.IsKeyboardFocusWithin&&Window.GetWindow(skyPanel)!=null&&Window.GetWindow(skyPanel).IsActive;
   int right=focused? (Keyboard.IsKeyDown(Key.D)?1:0)-(Keyboard.IsKeyDown(Key.A)?1:0):0;
   int forward=focused? (Keyboard.IsKeyDown(Key.W)?1:0)-(Keyboard.IsKeyDown(Key.S)?1:0):0;
   double oldX=walkX,oldZ=walkZ;
   MoveCamera(right,forward,dt);
   bool moving=HandFrame(dt,Math.Sqrt((walkX-oldX)*(walkX-oldX)+(walkZ-oldZ)*(walkZ-oldZ)));
   if(!moving&&right==0&&forward==0&&speedY==0&&jump==0&&Math.Abs(eyeY-1.62-Math.Round(eyeY-1.62))<.001)StopFrames();
  }
 }
}
