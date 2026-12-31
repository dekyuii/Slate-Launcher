using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Threading.Tasks;
partial class Slate {
 static ModifierKeys testModifiers=ModifierKeys.None;
 static void Must(bool ok,string title){if(!ok)throw new Exception("Test failed — "+title);File.AppendAllText("checks.txt",title+" passed\n");}
 static void ClickTheme(Button b){b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
 static Project Starter(){
  var files=ModProject.Template(TargetPlatform.Java,"Slate");
  string first=ModProject.MainFile(TargetPlatform.Java,files);
  return new Project{Name="Slate",Platform=TargetPlatform.Java,Files=files,File=first,Entry=first,Tabs=new List<string>{first,ModProject.JavaManifest}};
 }
 static bool SupportedProject(Project p){return p!=null&&(p.Platform==TargetPlatform.Java||p.Platform==TargetPlatform.Bedrock);}
 void LoadMinecraft(){
  string old=data;
  data=Path.Combine(Path.GetDirectoryName(old),"minecraft-workspace.json");
  string source=File.Exists(data)?data:old;
  if(!File.Exists(source))return;
  var loaded=Runner.Json().Deserialize<State>(File.ReadAllText(source));
  state=MigrateProjects(loaded,source==old);
 }
 static State MigrateProjects(State loaded,bool first){
  var active=loaded.Projects.ElementAtOrDefault(loaded.Index);
  loaded.Projects.RemoveAll(p=>!SupportedProject(p));
  loaded.Index=Math.Max(0,loaded.Projects.IndexOf(active));
  if(first){
   loaded.Bin.RemoveAll(t=>t.Whole?!SupportedProject(t.Payload):!loaded.Projects.Any(p=>p.Identity==t.Id));
   loaded.Recent.RemoveAll(id=>!loaded.Projects.Any(p=>p.Identity==id));
   loaded.HistoryKeys.Clear();
  }
  return loaded;
 }
 static string JsonLayout(string old,bool pretty){
  Runner.Json().DeserializeObject(old);
  var sb=new StringBuilder();int depth=0;bool quoted=false,escape=false;char last=' ';
  Action line=()=>{if(pretty)sb.Append('\n').Append(' ',depth*2);};
  foreach(char c in old){
   if(quoted){sb.Append(c);if(escape)escape=false;else if(c=='\\')escape=true;else if(c=='"')quoted=false;continue;}
   if(char.IsWhiteSpace(c))continue;
   if(c=='}'||c==']'){depth--;if(last!='{'&&last!='[')line();}
   else if(last=='{'||last=='['||last==',')line();
   sb.Append(c);last=c;
   if(c=='"')quoted=true;
   if(c=='{'||c=='[')depth++;
   if(pretty&&c==':')sb.Append(' ');
  }
  return sb.ToString();
 }
 async void MinecraftTest(){
  File.WriteAllText("checks.txt","");await Task.Delay(600);
  var sample=new State{Index=1,Projects=new List<Project>{new Project(),Starter()}};
  var migrated=MigrateProjects(Runner.Json().Deserialize<State>(Runner.Json().Serialize(sample)),true);
  Must(migrated.Projects.Count==1&&migrated.Index==0&&migrated.Projects[0].Platform==TargetPlatform.Java,"Only Minecraft projects migrate");
  Must(IsJava&&P.File.EndsWith(".java")&&Check(false),"Fabric starter");
  double priorWidth=editHost.ActualWidth;
  var motionSamples=new List<double>();
  EventHandler measure=(sender,args)=>motionSamples.Add(editHost.ActualWidth);
  System.Windows.Media.CompositionTarget.Rendering+=measure;
  try{editorMenuPanels.Float("Explorer");await Task.Delay(340);}
  finally{System.Windows.Media.CompositionTarget.Rendering-=measure;}
  double wide=editHost.ActualWidth;
  File.WriteAllText("panel-frames.txt",string.Join(", ",motionSamples));
  Must(wide>priorWidth&&(!Motion||motionSamples.Any(v=>v>priorWidth+2&&v<wide-2)),"Explorer detachment animates live editor width");
  Must(!Motion||motionSamples.Max()<=wide+5,"Small spring overshoot on panel fill");
  editorMenuPanels.Dock("Explorer");await Task.Delay(330);
  Must(editHost.ActualWidth==priorWidth,"Separate window docks without drift");
  bool animated=state.Animate;state.Animate=false;
  editorMenuPanels.Toggle("Explorer");UpdateLayout();
  Must(editHost.ActualWidth==wide,"Panel fills instantly in reduced motion");
  editorMenuPanels.Toggle("Explorer");UpdateLayout();state.Animate=animated;
  editorMenuPanels.Float("Explorer");editorMenuPanels.Float("Console");await Task.Delay(150);
  Must(editHost.ActualWidth>priorWidth&&leftGrip.Visibility==Visibility.Collapsed&&bottomGrip.Visibility==Visibility.Collapsed,"Editor area reflows");
  ClickTheme(expandButton);await Task.Delay(120);
  Must(!expanded&&editHost.IsVisible&&Window.GetWindow(console).WindowState==WindowState.Maximized,"Floating console maximizes independently");
  ClickTheme(expandButton);await Task.Delay(120);
  Must(Window.GetWindow(console).WindowState==WindowState.Normal,"Floating console restores");
  editorMenuPanels.Float("Editor");await Task.Delay(80);
  Must(Window.GetWindow(code)!=this,"Separate editor window");
  editorMenuPanels.DockAll();await Task.Delay(330);
  Must(Window.GetWindow(code)==this&&editHost.ActualWidth==priorWidth,"Editor returns to original column");
  var theme=new ThemeStudio(this,null,false);theme.Show();await Task.Delay(150);await theme.TestDocking();theme.Close();
  NewProject();await Task.Delay(160);LaunchShot(this,"platform-picker");CloseLayer();CreatePlatformProject(TargetPlatform.Bedrock,"Sky");
  await Task.Delay(160);LaunchShot(this,"platform-bedrock");
  Must(!IsJava&&Check(false)&&P.File=="scripts/main.js","Bedrock starter");
  using(var m=new MemoryStream()){WriteArchive(P,m);Must(m.ToArray().Length>0,"Pack archive");}
  var json="{\"key\":[\"a b\",{},42]}";
  Must(JsonLayout(JsonLayout(json,true),false)==json,"JSON round trip");
  Switch(0);await Task.Delay(160);LaunchShot(this,"platform-java");Must(IsJava&&Check(false),"Return to Java");Close();
 }
}
partial class Slate {
 bool hideConsole,hideRail;
 PanelMenu pagePanels,editorMenuPanels;
 bool Detached(string key){return editorMenuPanels!=null&&editorMenuPanels.Floating(key);}
 void DockWindows(){if(pagePanels!=null)pagePanels.DockAll(false);if(editorMenuPanels!=null)editorMenuPanels.DockAll(false);}
 void SoloPanel(Border panel,string label){
  pagePanels.Add(label,panel,()=>panel.Visibility=panel.IsVisible?Visibility.Collapsed:Visibility.Visible);
 }
 void EditorPanels(){
  var menu=editorMenuPanels=new PanelMenu(this,frame);menu.Layout=Layout;
  menu.Add("Navigation",railFrame,()=>{hideRail=!hideRail;Layout();});
  menu.Add("Explorer",side,()=>{if(side.IsVisible){hideSide=true;Layout();}else Mode(mode);});
  menu.Add("Project",right,ToggleRight);
  menu.Add("Source control",gitDock,ToggleSource);
  menu.Add("Console",console,()=>{if(expanded)Expand();hideConsole=!hideConsole;Layout();});
  menu.Add("Editor",editHost,ExpandDocked);
  menu.BeforeFloat=name=>{
   if(name=="Console"&&expanded)ExpandDocked();
   if(name=="Source control"&&wideReview){wideReview=false;HideReview();Layout();}
  };
  menu.WindowChanged=(name,full)=>{
   if(name=="Console")ChangeGlyph(expandButton,full?"shrink":"expand",18,full?"Restore output window":"Expand output");
  };
 }
 bool noHero,noWorkspace,noPopular;
 void HomePanels(DockPanel grid,Border hero,DockPanel cards,Border workspace,Border popular,Action fitHero,Action fitTools){
  var menu=pagePanels;
  Action apply=()=>{
   bool gameOff=noHero||menu.Floating("Game"),toolsOff=noWorkspace||menu.Floating("Workspace"),modsOff=noPopular||menu.Floating("Modrinth");
   FinishResize();
   hero.Visibility=grid.Children[1].Visibility=gameOff?Visibility.Collapsed:Visibility.Visible;
   workspace.Visibility=toolsOff?Visibility.Collapsed:Visibility.Visible;
   popular.Visibility=modsOff?Visibility.Collapsed:Visibility.Visible;
   cards.Children[1].Visibility=toolsOff||modsOff?Visibility.Collapsed:Visibility.Visible;
   cards.Visibility=toolsOff&&modsOff?Visibility.Collapsed:Visibility.Visible;
   if(toolsOff&&modsOff){hero.Height=grid.ActualHeight;grid.Children[1].Visibility=Visibility.Collapsed;}else fitHero();
   if(modsOff)workspace.Width=grid.ActualWidth;else fitTools();
   menu.Fit();
  };
  pagePanels.Add("Game",hero,()=>{noHero=!noHero;if(noHero&&noWorkspace&&noPopular)noPopular=false;apply();});
  pagePanels.Add("Workspace",workspace,()=>{noWorkspace=!noWorkspace;if(noHero&&noWorkspace&&noPopular)noHero=false;apply();});
  pagePanels.Add("Modrinth",popular,()=>{noPopular=!noPopular;if(noHero&&noWorkspace&&noPopular)noHero=false;apply();});
  menu.Layout=apply;  grid.SizeChanged+=(s,e)=>apply();apply();
 }
 sealed partial class Studio {
  Border colorCard,layerCard,colorGrip,toolsCard,canvasCard;
  bool hideCanvas,hideTextures,hideTools,hideColor,hideLayers,hidePackBar;
  bool StudioFloat(string key){return host.pagePanels!=null&&host.pagePanels.Floating(key);}
  bool NoInspector{get{return (hideColor||StudioFloat("Color"))&&(hideLayers||StudioFloat("Layers"));}}
  Action colorFit;
  void StudioPanels(){
   var menu=host.pagePanels;menu.Layout=SizeStudio;
   menu.BeforeFloat=name=>{if(name=="Textures"&&expanded)ExpandBrowser(false);};
   menu.WindowChanged=(name,full)=>{if(name=="Textures")BrowserGlyph(full);};
   Action apply=()=>{host.FinishResize();SizeStudio();};
   Action painting=()=>{if(expanded)ExpandBrowser(false);if(live!=null&&!splitScene&&!StudioFloat("3D preview"))SetSplit();};
   menu.Add("Pack toolbar",packBar,()=>{hidePackBar=!hidePackBar;apply();});
   menu.Add("Textures",browserCard,()=>{if(expanded)ExpandBrowser(false);if(live!=null&&splitScene&&!PreviewWithBrowser){hideTextures=false;SetSplit();}else hideTextures=!hideTextures;apply();});
   menu.Add("Tools",toolsCard,()=>{hideTools=toolsCard.IsVisible;painting();apply();});
   menu.Add("Color",colorCard,()=>{hideColor=colorCard.IsVisible;painting();apply();});
   menu.Add("Layers",layerCard,()=>{hideLayers=layerCard.IsVisible;painting();apply();});
   menu.Add("3D preview",sceneCard,()=>{if(expanded)ExpandBrowser(false);BlockOpen();});
   menu.Add("Canvas",canvasCard,()=>{hideCanvas=canvasCard.IsVisible;if(!hideCanvas)painting();apply();});
  }
  void ArrangePanels(){
   if(colorCard==null||toolsCard==null)return;
   packBar.Visibility=expanded||hidePackBar?Visibility.Collapsed:Visibility.Visible;
   toolsCard.Visibility=hideTools?Visibility.Collapsed:Visibility.Visible;
   colorCard.Visibility=hideColor?Visibility.Collapsed:Visibility.Visible;
   layerCard.Visibility=hideLayers?Visibility.Collapsed:Visibility.Visible;
   colorGrip.Visibility=hideColor||hideLayers||StudioFloat("Layers")||StudioFloat("Color")?Visibility.Collapsed:Visibility.Visible;
   if(NoInspector)inspector.Visibility=inspectorGrip.Visibility=Visibility.Collapsed;
   if((hideTextures&&!expanded)||StudioFloat("Textures")){
    browserCard.Visibility=browserGrip.Visibility=Visibility.Collapsed;
    if(live!=null&&!splitScene&&!StudioFloat("3D preview"))sceneCard.Width=Math.Max(280,studioBody.ActualWidth);
   }
   canvasCard.Visibility=hideCanvas?Visibility.Collapsed:Visibility.Visible;
   if((hideCanvas||StudioFloat("Canvas"))&&!expanded){
    bool tools=!hideTools&&!StudioFloat("Tools");
    double free=studioBody.ActualWidth-(tools?46+host.Gap:0)-(inspector.Visibility==Visibility.Visible?inspector.Width+host.Gap:0);
    if(live!=null&&!StudioFloat("3D preview")){
     if(splitScene){sceneGrip.Visibility=Visibility.Collapsed;sceneCard.Width=Math.Max(280,free);}
    }else if(!hideTextures&&!StudioFloat("Textures")){
     browserGrip.Visibility=Visibility.Collapsed;browserCard.Width=Math.Max(202,free);
    }else if(!NoInspector){inspectorGrip.Visibility=Visibility.Collapsed;inspector.Width=Math.Max(205,free+inspector.Width+host.Gap);}
   }
   host.pagePanels.Fit();colorFit();
  }
 }
}
