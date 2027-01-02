using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Windows.Automation;

partial class Slate {
 Button guideButton;

 bool IsJava {get{return P.Platform==TargetPlatform.Java;}}
 string ModOutput {get{return IsJava?"Export source ZIP":"Export .mcpack";}}
 string ModManifest {get{return IsJava?ModProject.JavaManifest:ModProject.PackManifest;}}
 string DefaultName {get{return IsJava?"NewClass.java":"new.js";}}
 string DefaultPath {get{

  if(!IsJava)return "scripts/"+DefaultName;
  string main=ModProject.MainFile(P.Platform,P.Files);
  return (main.EndsWith(".java")?Prefix(ParentPath(main)):ModProject.JavaRoot)+DefaultName;
 }}
 static readonly Dictionary<TargetPlatform,ImageSource> platformImages=new Dictionary<TargetPlatform,ImageSource>();
 static FrameworkElement PlatformIcon(TargetPlatform mode,int size){
  ImageSource source;
  if(!platformImages.TryGetValue(mode,out source)){
   using(var stream=typeof(Slate).Assembly.GetManifestResourceStream("Platform."+mode)){
    source=System.Windows.Media.Imaging.BitmapFrame.Create(stream,System.Windows.Media.Imaging.BitmapCreateOptions.PreservePixelFormat,System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
    source.Freeze();
    platformImages.Add(mode,source);
   }
  }
  var image=new Image{Source=source,Width=size,Height=size,IsHitTestVisible=false,VerticalAlignment=VerticalAlignment.Center};
  RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
  if(mode==TargetPlatform.Bedrock)image.Clip=new RectangleGeometry(new Rect(0,0,size,size),size*.21,size*.21);
  return image;
 }
 void PlatformBadge(DockPanel top){
  var button=Put(top,Btn("","",()=>ChoosePlatform(false),double.NaN,27,Raised,"Change project tools"),Dock.Right,6);
  button.Padding=new Thickness(9,0,8,0);
  var row=Row();button.Content=row;
  Put(row,PlatformIcon(P.Platform,15),Dock.Left,6);
  Put(row,Word(IsJava?"Java":"Bedrock",Ink,12),Dock.Left,6);
  Put(row,Icon("chevron-down",13,Muted));
 }
 void ChoosePlatform(bool create){

  var mode=P.Platform;
  var panel=new StackPanel();var head=Put(panel,new DockPanel{Height=32});
  Put(head,Btn("x","",CloseLayer,32,32,Clear,"Close"),Dock.Right);
  Put(head,Txt(create?"New project":"Project tools",18,true));
  var sub=Put(panel,Word(create?"Choose a platform for your starter files and tools.":"Change tools for this project. Your files stay as they are.",Muted,13));
  sub.Margin=new Thickness(0,1,0,15);
  var cards=new Dictionary<TargetPlatform,Button>();
  var ticks=new Dictionary<TargetPlatform,FrameworkElement>();
  Action paint=()=>{
   foreach(var kv in cards){
    bool active=kv.Key==mode;
    kv.Value.Background=B(active?"NavPick":"Field");
    kv.Value.BorderBrush=B(active?"Accent":"FieldLine");
    ticks[kv.Key].Visibility=active?Visibility.Visible:Visibility.Hidden;
    AutomationProperties.SetItemStatus(kv.Value,active?"Selected":"");
   }
  };
  foreach(var item in new[]{TargetPlatform.Java,TargetPlatform.Bedrock}){
   var label=ModProject.Title(item);
   var b=Put(panel,Btn("","",()=>{mode=item;paint();},double.NaN,62,Raised,label));
   b.ToolTip=null;b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.Padding=new Thickness(14,0,14,0);b.Margin=new Thickness(0,0,0,8);
   cards[item]=b;
   var row=new DockPanel();b.Content=row;
   ticks[item]=Put(row,Icon("circle-check",18,Accent),Dock.Right);
   Put(row,PlatformIcon(item,28),Dock.Left,14);
   var text=Put(row,new StackPanel{VerticalAlignment=VerticalAlignment.Center});
   Put(text,Txt(label,14,true));
   Put(text,Word(item==TargetPlatform.Java?"Fabric client mods and Gradle projects":"JavaScript, behavior packs and functions",Muted,12)).Margin=new Thickness(0,2,0,0);
  }
  paint();
  TextBox nameBox=null;
  if(create){
   Put(panel,Txt("Project name",13,true)).Margin=new Thickness(0,5,0,6);
   nameBox=new TextBox{BorderThickness=new Thickness(0),Background=Brushes.Transparent,Foreground=B(Ink),CaretBrush=B(Ink),FontSize=14,Text=FreeProject("Untitled"),VerticalContentAlignment=VerticalAlignment.Center,MaxLength=72};
   TextMenu(nameBox);AutomationProperties.SetName(nameBox,"Project name");
   var input=Put(panel,Box(nameBox,9,"Field",7));input.Height=38;
  }
  Action accept=()=>{
   if(create){
    string name=nameBox.Text.Trim();
    if(name==""||state.Projects.Any(p=>Eq(p.Name,name))){sub.Foreground=B(Red);sub.Text="Choose a unique project name.";nameBox.Focus();return;}
    CloseLayer();CreatePlatformProject(mode,name);
   }else{CloseLayer();ChangePlatform(mode);}
  };
  var foot=Put(panel,new DockPanel{Margin=new Thickness(0,16,0,0),LastChildFill=false});
  Put(foot,Btn("",create?"Create project":"Apply",accept,create?124:90,34,Accent),Dock.Right);
  Put(foot,Btn("","Cancel",CloseLayer,82,34,Raised),Dock.Right,8);
  if(!create)Put(foot,Btn("plus","New project",NewProject,115,34,Clear));
  panel.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Enter&&e.OriginalSource==nameBox){e.Handled=true;accept();}};
  Layer(panel,420);
  if(create){nameBox.Focus();nameBox.SelectAll();}else cards[mode].Focus();
 }
 void CreatePlatformProject(TargetPlatform mode,string name){
  Add(name,ModProject.Template(mode,name),mode);
  collapsed.Clear();Tree();
 }
 void ChangePlatform(TargetPlatform mode){
  if(mode==P.Platform)return;
  P.Platform=mode;
  CloseHint();HideCompletion();renderedProject=null;fileGroup=0;
  RefreshFiles(P.File);Log("Using "+ModProject.Title(mode)+" tools");Check(true);
 }
 void RefreshPlatform(){
  if(runButton==null)return;
  guideButton.ToolTip="Project guide (Ctrl+L)";
  AutomationProperties.SetName(guideButton,(string)guideButton.ToolTip);

   ResetFlash(runButton);
   var row=Row();Put(row,Icon("check",16,"RunText"),Dock.Left,8);
   var txt=Put(row,Txt("Check",13.5,true));txt.Foreground=B("RunText");
   runButton.Content=row;runButton.ToolTip="Check metadata and JSON (F5)";
   AutomationProperties.SetName(runButton,(string)runButton.ToolTip);

  groups[1]=IsJava?"Java sources":"Scripts and functions";
  if(typeFilter!=null)typeFilter.ToolTip=fileGroup==0?"Filter by type":groups[fileGroup];
 }
 void ModSettings(){
  var pair=Put(settings,new UniformGrid2());
  buildButton=Put(pair,Btn("upload",IsJava?"Source ZIP":".mcpack",Build,double.NaN,36,Accent,ModOutput));
  buildButton.Background=B("BuildFill");
  Put(pair,Btn("folder","Open folder",()=>Import(true),double.NaN,36,Raised));
  ((Button)pair.Children[0]).Margin=new Thickness(0,0,4,0);((Button)pair.Children[1]).Margin=new Thickness(4,0,0,0);
  Sub(IsJava?"Fabric mod":"Behavior pack");
  ToolRow(IsJava?"Mod info":"Manifest",IsJava?"fabric.mod.json":"manifest.json","file-json",()=>OpenPart(ModManifest));
  ToolRow(IsJava?"Client":"Script",IsJava?"Java source":"JavaScript","file-script",()=>OpenPart(ModProject.MainFile(P.Platform,P.Files)));
  if(IsJava)ToolRow("Build file","Gradle","settings",()=>OpenPart(P.Files.ContainsKey("build.gradle.kts")?"build.gradle.kts":"build.gradle"));
  else ToolRow("Function","New function","plus",NewFunction);
  ToolRow("Source",IsJava?"New class":"New script","file-plus",NewModSource);
  Toggle("Watch files",P.Watch,v=>P.Watch=v);
  Sub("Tools");
  ToolRow("Validation","Check project","circle-check",CheckMod);
  ToolRow(IsJava?"Build":"Install",IsJava?"Build guide":"Pack guide","book",ModGuide);
  Select(LabelRow("Indent"),P.Indent,"",new[]{"4 spaces","2 spaces","Tabs"},n=>P.Indent=n,136);
  ToolRow("Textures","Pack Studio","paint-brush",OpenMaker);
  GitRow();
 }
 void ToolRow(string title,string label,string icon,Action callback){
  var b=Put(LabelRow(title),Btn(icon,label,callback,136,31,Raised,label,15),Dock.Right);
  b.HorizontalContentAlignment=HorizontalAlignment.Left;b.Padding=new Thickness(9,0,4,0);
 }
 void OpenPart(string path){
  if(P.Files.ContainsKey(path)){Open(path);return;}
  Notify("Missing "+path);
 }
 void NewFunction(){
  AskPanel("New Bedrock function","functions/example.mcfunction",n=>{
   P.Files[n]="say Hello from Slate!\n";RefreshFiles(n);
  },"Create",s=>!Regex.IsMatch(s,@"^functions/[a-z0-9_/-]+\.mcfunction$")?"Use functions/name.mcfunction.":Invalid(P,s));
 }
 void NewModSource(){
  AskPanel(IsJava?"New Java class":"New JavaScript file",DefaultPath,n=>{
   string text;
   if(IsJava){
    string pkg=ParentPath(n).Substring("src/main/java".Length).Trim('/').Replace('/','.');
    text=(pkg!=""?"package "+pkg+";\n\n":"")+"public class "+Path.GetFileNameWithoutExtension(n)+" {\n\n}\n";
   }else text="import { world } from \"@minecraft/server\";\n\n";
   P.Files[n]=text;RefreshFiles(n);
  },"Create",s=>{
   if(IsJava&&!Regex.IsMatch(s,@"^src/main/java/(?:[a-zA-Z_]\w*/)*[a-zA-Z_]\w*\.java$"))return "Use src/main/java/Name.java with valid identifiers.";
   if(!IsJava&&(!s.StartsWith("scripts/")||!s.EndsWith(".js")))return "Use scripts/name.js.";
   return Invalid(P,s);
  });
 }
 void CheckMod(){
  bool ok=Check(true);if(!ok)Page(1);
  Flash(runButton,ok?"Valid":"Issues",ok);
 }
 void ExportMod(){
  if(!Check(true)){Page(1);Notify("Fix the project issues before exporting.");return;}
  string ext=IsJava?".zip":".mcpack";
  var d=new Microsoft.Win32.SaveFileDialog{Title=ModOutput,Filter=(IsJava?"Gradle source project":"Bedrock behavior pack")+"|*"+ext,DefaultExt=ext,FileName=string.Concat(P.Name.Split(Path.GetInvalidFileNameChars()))+ext};
  if(d.ShowDialog(this)!=true)return;
  try{
   using(var m=new MemoryStream()){WriteArchive(P,m);File.WriteAllBytes(d.FileName,m.ToArray());}
   Log(IsJava?"Exported Gradle sources. Extract and run gradle build to compile a JAR.":"Exported behavior pack. Open the .mcpack in Minecraft for Windows.");
   Flash(buildButton,"Exported",true);
  }catch(Exception ex){Announce("Editor","Export failed. "+ex.Message,NoticeState.Error);}
 }
 void ModGuide(){
  var box=new StackPanel();var head=Put(box,new DockPanel());
  Put(head,Btn("x","",CloseLayer,32,32,Clear,"Close"),Dock.Right);
  Put(head,Txt(IsJava?"Build a Fabric mod":"Test a behavior pack",17,true));
  string[] lines=IsJava?new[]{
   "Write the client code in Java. The starter targets Minecraft 1.21.1 with Fabric Loader.",
   "Press F5 to check JSON, mod metadata and entrypoint paths. Ctrl+B exports the Gradle source ZIP.",
   "Extract the ZIP. For the starter, use JDK 21 and Gradle 8.14. Run gradle runClient in the project folder to test.",
   "Run gradle build to compile. Find the mod JAR in build/libs."
  }:new[]{
   "Start in scripts/main.js. Import additional scripts there. Declare modules and dependencies in manifest.json.",
   "Press F5 to check JSON, pack IDs and script paths. Ctrl+B exports a .mcpack file.",
   "Open the pack in Minecraft for Windows and activate it under Behavior Packs for a test world.",
   "The starter sends a welcome message on spawn. Try /function welcome in a world with commands enabled."
  };
  int i=0;
  foreach(var line in lines){
   var row=Put(box,new DockPanel{Margin=new Thickness(0,13,0,0)});
   var number=Put(row,Word((++i).ToString("00"),Sun),Dock.Left,12);number.VerticalAlignment=VerticalAlignment.Top;
   var note=Put(row,Word(line,Ink));note.TextWrapping=TextWrapping.Wrap;note.LineHeight=20;
  }
  var footer=Put(box,new DockPanel{LastChildFill=false,Margin=new Thickness(0,20,0,0)});
  Put(footer,Btn("upload",ModOutput,()=>{CloseLayer();ExportMod();},172,34,Accent),Dock.Right);
  Put(footer,Btn("check-check","Check project",()=>{CloseLayer();CheckMod();},118,34,Raised),Dock.Right,8);
  Layer(box,438);
 }
}
