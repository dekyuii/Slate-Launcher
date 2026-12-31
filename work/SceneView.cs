using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Media.Animation;

partial class Slate {
 sealed partial class Studio {
  Border sceneCard,sceneGrip;
  DockPanel sceneHead,sceneFoot;
  Grid skyPanel,divider,weatherPane;
  Viewport3D sceneView,beforeView;
  System.Windows.Media.Imaging.BitmapSource heldItem;
  TextBlock sceneTag,sceneHint,crosshair;
  PerspectiveCamera lens;
  bool splitScene,walking,spinning,dragging,hud;
  int comparison,layoutBand;
  double dividerRatio=.5,previewWidth;
  string biome="Plains",lightMode="Day",weather="Clear";
  static readonly string[] environments={"Plains","Forest","Desert","Snow","Caves","Nether","End","Showcase","PvP"};
  void SceneSlot(){previewWidth=host.opt.nativePreviewWidth;
   sceneCard=Put(studioBody,Card(null,0),Dock.Right);
   sceneGrip=host.PaneGrip(studioBody,Dock.Right,"3D preview",()=>sceneCard.Width,(n,reset)=>{
    host.opt.nativePreviewWidth=previewWidth=reset?0:n;SceneSize();
   },host.SaveLaunch,()=>new Stops(280,SceneBudget*.44,SceneBudget-362,44));
   sceneCard.Visibility=sceneGrip.Visibility=Visibility.Collapsed;
  }
  bool PreviewWithBrowser{get{return inspection!=null&&splitScene&&!expanded&&!hideCanvas&&!StudioFloat("Canvas")&&!hideTextures&&!StudioFloat("Textures")&&studioBody.ActualWidth>=1200;}}
  double SceneBudget{get{return studioBody.ActualWidth-host.Gap-(PreviewWithBrowser?browserCard.Width+host.Gap:0)-(studioBody.ActualWidth>=960&&!NoInspector?inspector.Width+host.Gap:0);}}
  void SceneSize(){
   bool open=live!=null&&!expanded&&!StudioFloat("3D preview");
   bool both=open&&splitScene;
   if(PreviewWithBrowser)browserCard.Width=Math.Min(browserCard.Width,Math.Max(202,studioBody.ActualWidth-945));browserCard.Visibility=both&&!PreviewWithBrowser?Visibility.Collapsed:Visibility.Visible;
   sceneCard.Visibility=open?Visibility.Visible:Visibility.Collapsed;
   sceneGrip.Visibility=both?Visibility.Visible:Visibility.Collapsed;
   if(!open)return;
   inspectorGrip.Visibility=inspector.Visibility=both&&studioBody.ActualWidth>=960&&!NoInspector?Visibility.Visible:Visibility.Collapsed;
   browserGrip.Visibility=both&&!PreviewWithBrowser?Visibility.Collapsed:Visibility.Visible;
   paintArea.Visibility=both?Visibility.Visible:Visibility.Collapsed;
   if(both){
    inspector.Width=Math.Min(inspector.Width,Math.Max(205,studioBody.ActualWidth-2*host.Gap-642));
    sceneCard.Width=host.ClampSize(previewWidth>0?previewWidth:SceneBudget*.44,280,SceneBudget-362);
   }else sceneCard.Width=Math.Max(280,studioBody.ActualWidth-browserCard.Width-host.Gap);
  }
  void OpenScene(){
   if(live!=null){CloseScene();return;}
   host.FinishResize();
   var body=new DockPanel();sceneCard.Child=body;
   sceneHead=Put(body,new DockPanel{Height=34,Margin=new Thickness(8,7,7,7),LastChildFill=false},Dock.Top);
   sceneFoot=Put(body,new DockPanel{Height=32,Margin=new Thickness(10,7,8,7)},Dock.Bottom);
   skyPanel=Put(body,new Grid{Focusable=true,ClipToBounds=true,Cursor=Cursors.Hand,Margin=new Thickness(6,0,6,0)});
   RoundPicker(skyPanel,8);
   lens=new PerspectiveCamera{NearPlaneDistance=.035,FarPlaneDistance=110,UpDirection=new Vector3D(0,1,0)};
   sceneView=Put(skyPanel,new Viewport3D{Camera=lens,IsHitTestVisible=false});
   beforeView=Put(skyPanel,new Viewport3D{Camera=lens,IsHitTestVisible=false});
   weatherPane=Put(skyPanel,new Grid{IsHitTestVisible=false});
   CreateHand();
   crosshair=Put(skyPanel,Word("+","FFFFFF",23));crosshair.HorizontalAlignment=HorizontalAlignment.Center;
   var tag=Put(skyPanel,new Border{Background=B("C61B1C21"),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,
    Margin=new Thickness(12),Padding=new Thickness(10,5,10,5),CornerRadius=new CornerRadius(6),IsHitTestVisible=false});
   sceneTag=Word("","FFFFFF",12);tag.Child=sceneTag;
   divider=Put(skyPanel,new Grid{Width=14,HorizontalAlignment=HorizontalAlignment.Left,Background=Brushes.Transparent,Cursor=Cursors.SizeWE});
   Put(divider,new Border{Width=2,Background=Brushes.White});
   Put(divider,new Border{Background=Brushes.White,Height=34,CornerRadius=new CornerRadius(7),VerticalAlignment=VerticalAlignment.Center,Child=host.Icon("flip-horizontal",12,"333333")});
   divider.MouseLeftButtonDown+=(s,e)=>{divider.CaptureMouse();e.Handled=true;};
   divider.MouseMove+=(s,e)=>{if(divider.IsMouseCaptured){dividerRatio=host.ClampSize(e.GetPosition(skyPanel).X/Math.Max(1,skyPanel.ActualWidth),.04,.96);ClipCompare();e.Handled=true;}};
   divider.MouseLeftButtonUp+=(s,e)=>{divider.ReleaseMouseCapture();e.Handled=true;};
   sparks=Put(skyPanel,new Grid{IsHitTestVisible=false});
   hotbar=Put(skyPanel,new Viewbox{VerticalAlignment=VerticalAlignment.Bottom,HorizontalAlignment=HorizontalAlignment.Center,
    IsHitTestVisible=false,Margin=new Thickness(15,0,15,10),MaxWidth=352});
   gearPanel=Put(skyPanel,new Border{Visibility=Visibility.Collapsed,Background=B("B0161720")});
   gearPanel.MouseLeftButtonDown+=(s,e)=>{SetInventory(false);e.Handled=true;};
   layoutBand=-1;
   skyPanel.SizeChanged+=(s,e)=>{
    if(s!=skyPanel||live==null)return;
    int band=e.NewSize.Width<510?0:e.NewSize.Width<650?1:2;
    if(band!=layoutBand){layoutBand=band;SceneControls();}
    sceneTag.MaxWidth=Math.Max(75,e.NewSize.Width-48);
    FitHand();
    ClipCompare();CameraPose();
   };
   HookCamera();comparison=0;splitScene=false;hud=false;ResetCamera();LoadScene();
   if(live==null)return;
   SizeStudio();WeatherLayer();skyPanel.Focus();host.Arrive(sceneCard,0,6);
   Note("Click to edit   ·   Drag to orbit   ·   Shift + click to edit while walking");
  }
  void CloseScene(){BlockStop();StopMonitor();
   if(StudioFloat("3D preview"))host.pagePanels.Dock("3D preview");
   host.FinishResize();
   ReleaseCamera();
   live=original=null;spinning=false;splitScene=gearOpen=hud=false;
   if(previewArchive!=null){previewArchive.Dispose();previewArchive=null;}
   textures3.Clear();
   if(sceneCard==null)return;
   if(weatherPane!=null)weatherPane.Children.Clear();
   if(sceneView!=null)sceneView.Children.Clear();
   if(beforeView!=null)beforeView.Children.Clear();
   if(skyPanel!=null)skyPanel.Children.Clear();
   sceneCard.Child=null;sceneView=beforeView=null;skyPanel=null;
   skyObjects.Children.Clear();ReleaseHand();heldItem=null;hotbar=null;gearPanel=null;sceneHead=sceneFoot=null;sceneTag=sceneHint=crosshair=null;weatherPane=divider=sparks=null;
   if(inspector!=null){SizeStudio();stage.Focus();}
   if(!host.busy)Note("Paint with left click   ·   Right click paints secondary   ·   E erases   ·   Alt samples   ·   Space pans");
  }
  void SetSplit(){
   if(inspection!=null||heartbeat!=null){splitScene=!splitScene;SizeStudio();return;}host.FinishResize();if(gearOpen)SetInventory(false);splitScene=!splitScene;
   SizeStudio();SceneControls();
   if(splitScene){stage.Focus();host.Arrive(paintArea,-6,0);}
   else skyPanel.Focus();
  }
  void SceneControls(){if(inspection!=null||heartbeat!=null)return;
   if(live==null)return;
   sceneHead.Children.Clear();sceneFoot.Children.Clear();
   bool tight=layoutBand==0,room=layoutBand==2;
   Put(sceneHead,Tool("x","Return to painting  ·  Esc",CloseScene),Dock.Right);
   Button more=null;
   more=Put(sceneHead,Tool("more","Preview options",()=>SceneMenu(more)),Dock.Right);
   Put(sceneHead,Tool("panel-right",splitScene?"Show textures":"Paint beside preview",SetSplit,splitScene),Dock.Right);
   if(!tight)Put(sceneHead,Tool("paint-eye","Compare vanilla and draft",()=>CompareScene((comparison+1)%3),comparison!=0),Dock.Right);
   Put(sceneHead,Tool("rotate-right","Auto orbit",Spin,spinning),Dock.Right);
   Put(sceneHead,Tool("restore","Reset camera  ·  R",()=>{ResetCamera();SceneControls();skyPanel.Focus();}),Dock.Right);
   if(!tight){
    
    Button time=null;
    time=Put(sceneHead,Tool(lightMode=="Day"?"sunlight":lightMode=="Night"?"moon":"sunset","Time and weather",()=>ClimateMenu(time)),Dock.Right);
    Put(sceneHead,Tool("paint-grid","Inventory  ·  E",()=>SetInventory(!gearOpen),gearOpen),Dock.Right);
   }
   var choose=Put(sceneHead,host.PickButton(biome,tight?"":"landscape",tight?88:135,b=>host.Popup(b,environments.Select(n=>ActPair(n,()=>ChangeBiome(n))))),Dock.Left,8);
   choose.Height=31;
   if(!tight){
    Put(sceneHead,ButtonFor("orbit",room?"Orbit":"",()=>{ResetCamera();SceneControls();skyPanel.Focus();},room?78:32,31,walking?Clear:Active,"Orbit the texture"),Dock.Left,3);
    Put(sceneHead,ButtonFor("walk",room?"Walk":"",()=>{Walk();skyPanel.Focus();},room?78:32,31,walking?Active:Clear,"Walk  ·  W A S D"));
   }
   foreach(FrameworkElement item in sceneHead.Children)item.Margin=new Thickness(2,0,2,0);
   if(tight){
    Put(sceneFoot,ButtonFor("play","",NativeLaunch,30,30,Raised,"Live Minecraft on supported versions · otherwise vanilla test"),Dock.Right,4);
    Put(sceneFoot,Tool(walking?"orbit":"walk",walking?"Orbit":"Walk  ·  W A S D",()=>{if(walking){ResetCamera();SceneControls();}else Walk();skyPanel.Focus();}),Dock.Right);
   }else Put(sceneFoot,ButtonFor("play",room?(HasBridge?"Minecraft":"Test in game"):"",NativeLaunch,room?118:32,30,Raised,"Live Minecraft on supported versions · otherwise vanilla test"),Dock.Right);
   sceneHint=Put(sceneFoot,Word(walking?(tight?"WASD · Drag":"W A S D   Move     ·     Drag   Look     ·     Space   Jump"):(tight?"Drag · Scroll":"Click   Edit     ·     Drag   Orbit     ·     Scroll   Zoom"),Muted,12));
   sceneTag.Text=(comparison==2?"Vanilla    /    My pack":comparison==1?"Vanilla":"Local draft")+"   ·   "+Human(key);
   if(comparison!=0&&!entries.ContainsKey(key))sceneTag.Text="Custom texture   ·   No vanilla match";
   handView.Visibility=hud&&comparison==0?Visibility.Visible:Visibility.Collapsed;
   crosshair.Visibility=walking||hud?Visibility.Visible:Visibility.Collapsed;
   DrawHud();
   PoseHand();
  }
  void ChangeBiome(string name){
   biome=name;ResetCamera();hud=name=="PvP";LoadScene();if(live!=null){if(hud){CompareScene(0);Walk();}skyPanel.Focus();}
  }
  void SceneMenu(Button b){
   host.Popup(b,new[]{
    ActPair("Inventory",()=>SetInventory(!gearOpen)),
    ActPair("Time and weather",()=>ClimateMenu(b)),
    ActPair("My pack",()=>CompareScene(0)),ActPair("Vanilla",()=>CompareScene(1)),ActPair("Compare side by side",()=>CompareScene(2)),
    ActPair("First-person item",()=>{hud=!hud;if(hud){CompareScene(0);Walk();Equip();}SceneControls();skyPanel.Focus();}),
    ActPair(HasBridge?"Live Minecraft":"Test in game",NativeLaunch),ActPair("Vanilla snapshot",GamePreview)
   });
  }
  void ClimateMenu(Button b){
   host.Popup(b,new[]{"Day","Sunset","Night","Clear","Rain","Snowfall"}.Select(n=>ActPair(n,()=>{
    if(n=="Day"||n=="Sunset"||n=="Night")lightMode=n;else weather=n;
    LightScene();WeatherLayer();SceneControls();skyPanel.Focus();
   })));
  }
  void WeatherLayer(){
   weatherPane.Children.Clear();if(weather=="Clear")return;
   bool snow=weather=="Snowfall";
   var rng=new Random(27);
   var art=new DrawingGroup();
   using(var dc=art.Open())for(int i=0;i<70;i++)
    dc.DrawRectangle(snow?Brushes.White:Brushes.LightBlue,null,new Rect(rng.Next(252),rng.Next(235),snow?3:1,snow?3:17));
   art.Freeze();
   var brush=new DrawingBrush(art){TileMode=TileMode.Tile,ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,256,256)};
   var shift=new TranslateTransform();
   Put(weatherPane,new Border{Background=brush,Opacity=snow?.78:.52,Margin=new Thickness(-260),RenderTransform=shift});
   if(host.Motion)shift.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(0,256,TimeSpan.FromSeconds(snow?3:.45)){RepeatBehavior=RepeatBehavior.Forever});
  }
 }
}
