using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.IO;

partial class Slate {
 // A single outline, coordinate grid and ink for all non-semantic icons.
 const string GlyphInk="Icon";
 const double GlyphStroke=SlateTokens.IconStroke;
 readonly Dictionary<string,DrawingImage> artCache=new Dictionary<string,DrawingImage>();
 void ChangeGlyph(Button button,string name,int size,string label){
  button.Content=Icon(name,size);button.ToolTip=label;
  System.Windows.Automation.AutomationProperties.SetName(button,label);
 }
 static int IconSize(string name,double height,string bg){
  if(height==36&&bg==Clear)return 20;
  if(height==36||name=="plus"||name=="refresh-cw"||name=="expand"||name=="shrink")return 18;
  return 16;
 }
 static string FileGlyph(string name){
  switch(Path.GetExtension(name).ToLowerInvariant()){


   case ".jar":return "file-jar";
   case ".csv":case ".tsv":return "file-data";
   case ".gitattributes":case ".gitignore":return "file-git";
   case ".jpg":case ".jpeg":case ".png":case ".webp":return "file-image";
   case ".svg":return "file-vector";
   case ".css":case ".scss":return "file-style";
   case ".html":case ".htm":return "file-markup";
   case ".java":case ".mcfunction":case ".js":case ".jsx":case ".ts":case ".tsx":return "file-script";
   case ".md":case ".markdown":return "file-md";
   case ".mcmeta":case ".json":return "file-json";
   case ".gradle":case ".properties":case ".kts":case ".toml":return "file-data";
   case ".txt":return "file-text";
   default:return "file";
  }
 }
 static string SymbolInk(string name){
  switch(name){
   case "folder":return "Folder";case "folder-open":return "FolderOpen";case "file":return "file";


   case "file-jar":return "file-jar";
   case "file-md":return "file-md";
   case "file-json":return "file-json";
   case "file-text":return "file-text";
   case "file-data":return "file-data";
   case "file-git":return "file-git";
   case "file-vector":case "animated-image":case "file-image":return "file-image";
   case "file-style":return "file-style";
   case "file-markup":return "file-markup";
   case "file-script":return "file-script";
   case "git-branch":return "GitIcon";
   case "history":return "HistoryIcon";
   case "triangle-alert":return "Warning";
   case "square-terminal":return "OutputIcon";
   case "book":return "BookIcon";
   case "box":case "layers":return "LayerIcon";
   case "explorer":return "ExplorerIcon";
   case "save":return "SaveIcon";
   case "file-plus":return "AddIcon";
   case "eraser":return "ClearIcon";
   default:return GlyphInk;
  }
 }
 static string CommandGlyph(string command){return ActionGlyph(command)??"terminal";}
 static string ActionGlyph(string command){
  if(Removal(command))return "trash-2";
  if(command.StartsWith("Float ")||command=="Move to window")return "external-link";
  if(command.StartsWith("Dock "))return "panel-right";
  if(command.StartsWith("Hide "))return "paint-hidden";
  if(command=="Show in folder")return "folder";
  if(command=="Preferences")return "settings";
  if(command=="View details")return "info";
  if(command=="Open project")return "external-link";
  if(command=="Install"||command=="Download")return "download";
  if(command=="Clear selection")return "x";
  if(command=="Copy link"||command=="Copy links")return "link";
  if(command=="Copy path"||command=="Copy paths"||command=="Copy name"||command=="Copy names")return "copy";
  if(command.StartsWith("Show "))return "paint-eye";
  command=command.TrimEnd('…');
  switch(command){
   case "Source control":case "Open Git repository":case "Initialize Git repository":return "git-branch";
   case "Run file":return "play";
   case "Save revision":return "save";
   case "Build project":return "layers";
   case "Check files":return "check-check";
   case "Open folder":return "folder-open";
   case "New file":return "file-plus";
   case "New project":return "box";
   case "Export file":return "upload";
   case "Search project":return "search";
   case "Open Trash":return "trash-2";
   case "New module":return "file-script";
   case "Script library":case "API guide":case "Snippets":return "book";
   case "Find and replace":return "search";
   case "Run entry":case "Run selection":return "play";
   case "Preferences":return "settings";
   case "Toggle dark mode":return "moon";
   case "Toggle project panel":return "panel-right";
   case "New folder":return "folder";
   case "Reopen closed tab":case "Restore vanilla":return "restore";
   case "Recent projects":case "Saved revisions":return "history";
   case "Trash":return "trash-2";
   case "Minecraft launcher":return "home";
   case "Resource pack maker":return "paint-brush";
   case "Project tools":return "settings";
   case "Open files":return "explorer";
   case "Export project ZIP":return "upload";
   case "Export PNG":return "png-out";
   case "Undo":return "undo";
   case "Redo":return "redo";
   case "Select all":return "marquee";
   case "Find in project":return "search";
   case "Go to line":return "marker";
   case "Go to definition":return "link";
   case "Toggle comment":return "comment";
   case "Suggest":return "color-fan";
   case "Format document":return "file-text";
   case "Command menu":return "square-terminal";
   case "Customize appearance":return "color-fan";
   case "Split editor":return "panel-right";
   case "Close split":return "x";
   case "Zen mode":case "Double resolution":case "Expand or restore output":return "expand";
   case "Workspace layouts":return "panel-top";
   case "Keyboard shortcuts":return "keyboard";
   case "Explorer":return "explorer";
   case "Project":case "＋ New project":return "box";
   case "Fold all":case "Halve resolution":return "shrink";
   case "Unfold all":return "chevron-down";
   case "Stop":return "square";
   case "Build":return "layers";

   case "About Slate":return "info";
   case "Create branch":return "git-branch";
   case "Open repository":case "Open another repository":return "repo";
   case "Disconnect repository":return "unlink";
   case "Clone from URL":return "link";
   case "Fetch origin":return "refresh-cw";
   case "Pull current branch":return "download";
   case "Push current branch":return "upload";
   case "Stage editor files":return "plus";
   case "Unstage all":return "minus";
   case "Clear message":return "eraser";
   case "Texture path":return "folder";
   case "Import ZIP":return "download";
   case "Import PNG":return "png-in";
   case "Export ZIP":return "upload";
   case "Manage packs":case "Open texture":return "folder-open";
   case "Duplicate layer":return "copy";
   case "Rename":return "pencil";
   case "Move up":return "up";
   case "Move down":return "down";
   case "Merge down":return "layers";
   case "Plains":case "Forest":case "Desert":case "Snow":case "Caves":case "Nether":case "End":return "landscape";
   case "Adjust colors":return "color-fan";
   case "Animation timeline":return "play";
   case "Texture history":return "history";
   case "Inventory":return "paint-grid";
   case "PvP":case "Showcase":case "My pack":return "box";
   case "Day":case "Clear":case "Time and weather":return "sunlight";
   case "Sunset":return "sunset";
   case "Night":return "moon";
   case "Rain":case "Snowfall":return "paint-fill";
   case "Vanilla":return "paint-eye";
   case "Compare side by side":return "panel-right";
   case "First-person item":return "walk";
   case "Test in game":return "play";
   case "Flip horizontally":return "flip-horizontal";
   case "Flip vertically":return "flip-vertical";
   case "Rotate 90°":return "rotate-right";
   case "Clear layer":return "eraser";
   default:return null;
  }
 }
 // One silhouette per glyph, independent of size, theme and tint. Closed
 // contours carry ink. Inset strokes cut through it to the actual backdrop.
 static readonly Dictionary<string,Geometry> solids=new Dictionary<string,Geometry>();
 static Geometry SolidIcon(string name,Geometry original){
  Geometry result;
  if(solids.TryGetValue(name,out result))return result;
  var stroke=new Pen(Brushes.Black,GlyphStroke){LineJoin=PenLineJoin.Round,StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
  Func<Geometry,Geometry,Geometry> add=(a,b)=>a==null?b:Geometry.Combine(a,b,GeometryCombineMode.Union,null);
  Func<Geometry,Geometry,Geometry> cut=(a,b)=>Geometry.Combine(a,b,GeometryCombineMode.Exclude,null);
  Func<Geometry,Geometry> wide=g=>g.GetWidenedPathGeometry(stroke,.04,ToleranceType.Absolute);
  // Open contours that meet at a seam need explicit shapes. Never close
  // arbitrary lines (chevrons, window controls, arrows) into triangles.
  string body=null,holes=null,lines=null,accent=null;
  switch(name){

   case "save-check":
    body="M2 5Q2 2 5 2H16L22 8V12H16L12 16V22H5Q2 22 2 19Z";
    holes="M8 2H15V9H8Z M6 14H12V20H6Z";accent="M14 18L16.5 20.5L22 15";break;
   case "png-in":case "png-out":
    body="M5 2H12V9Q12 13 16 13H22V19Q22 22 19 22H5Q2 22 2 19V5Q2 2 5 2Z";
    holes="M4 19L10 12L13 16L16 14L20 19Z M10 8A2 2 0 1 1 6 8A2 2 0 1 1 10 8Z";
    accent=name=="png-in"?"M18 2V10 M14 6L18 10L22 6":"M18 10V2 M14 6L18 2L22 6";break;
   case "pipette":
    body="M2 17L11 8L16 13L7 22H2Z M13 7L18 2Q22 1 22 6L17 11Z";
    lines="M6 18L11 13";accent="M11 7L17 13";break;
   case "external-link":
    body="M5 5H12L7 10V17H14L19 12V19Q19 22 16 22H5Q2 22 2 19V8Q2 5 5 5Z";
    accent="M15 3H21V9 M10 14L21 3";break;
   case "paint-brush":body="M8 12Q14 4 20 2Q23 1 22 4Q20 10 12 16Z M7 13L11 17Q10 23 1 21C5 19 2 14 7 13Z";break;
   case "trash-2":body="M5 8H19L18 20Q18 22 16 22H8Q6 22 6 20Z M3 4H8L9 2H15L16 4H21V6H3Z";lines="M10 11V18 M14 11V18";break;
   case "folder-open":body="M1 17V6Q1 3 4 3H10L13 6H19Q21 6 21 9H6Q4 9 3 12Z M2 20L5 12Q5.4 11 7 11H22Q23.5 11 23 13L20 20Q19.5 21 18 21H3Z";break;
   case "person":body="M17 7A5 5 0 1 1 7 7A5 5 0 1 1 17 7Z M3 21Q3 14 12 14Q21 14 21 21V22H3Z";break;
   case "pin":body="M6 2H18V5H16V10L20 14V16H4V14L8 10V5H6Z M11 16H13V21L12 23L11 21Z";break;
   case "paint-fill":body="M1 13L10 3L20 13L10 22Z M21 15Q16 22 21 22Q26 22 21 15Z";lines="M4 4L11 11 M3 13H18";break;
   case "clipboard":body="M3 6Q3 4 6 4H7V8H17V4H18Q21 4 21 6V20Q21 22 19 22H5Q3 22 3 20Z M9 1H15V6H9Z";break;
   case "book":body="M2 3Q7 1 11 5V22Q6 19 1 21V4Z M22 3Q17 1 13 5V22Q18 19 23 21V4Z";break;
   case "layers":body="M1 7L12 1L23 7L12 13Z M1 12L4 10.7L12 15L20 10.7L23 12L12 18Z M1 17L4 15.7L12 20L20 15.7L23 17L12 23Z";break;
   case "search":body="M18.5 10.3A8.2 8.2 0 1 1 2.1 10.3A8.2 8.2 0 1 1 18.5 10.3Z";holes="M15 10.3A4.7 4.7 0 1 1 5.6 10.3A4.7 4.7 0 1 1 15 10.3Z";accent="M16 16L21 21";break;
   case "paint-hidden":body="M1 12Q12 -4 23 12Q12 28 1 12Z";lines="M2 2L22 22";break;
   case "file-image":body="M4 2H20Q22 2 22 4V20Q22 22 20 22H4Q2 22 2 20V4Q2 2 4 2Z";holes="M4 19L10 13L12 15L17 10L20 13V19Z M10 8A2 2 0 1 1 6 8A2 2 0 1 1 10 8Z";break;
   case "square":case "restoreWindow":return solids[name]=wide(original);
  }
  if(name=="settings"){
   var shell=PathGeometry.CreateFromGeometry(original).Figures[0];
   result=cut(new PathGeometry(new[]{shell}),new EllipseGeometry(new Point(12,12),3.8,3.8));
  }else if(body!=null){
   result=Geometry.Parse(body);
   if(holes!=null)result=cut(result,Geometry.Parse(holes));
   if(lines!=null)result=cut(result,wide(Geometry.Parse(lines)));
   if(accent!=null)result=add(result,wide(Geometry.Parse(accent)));
  }else{
   Geometry fill=null,details=null,extras=null;
   foreach(var fig in PathGeometry.CreateFromGeometry(original).Figures){
    var part=new PathGeometry(new[]{fig});
    var flat=fig.GetFlattenedPathFigure(.06,ToleranceType.Absolute);
    var last=flat.Segments.Count==0?null:flat.Segments[flat.Segments.Count-1] as PolyLineSegment;
    bool loop=fig.IsClosed||last!=null&&last.Points.Count>0&&(last.Points[last.Points.Count-1]-fig.StartPoint).Length<.15;
    if(fill!=null&&fill.Bounds.Contains(part.Bounds)){
     details=add(details,loop?part:wide(part));
    }else if(loop){
     fill=add(fill,add(part,wide(part)));
    }else extras=add(extras,wide(part));
   }
   result=fill==null?extras:details==null?fill:cut(fill,details);
   if(fill!=null&&extras!=null)result=add(result,extras);
  }
  if(result==null||result.Bounds.IsEmpty)result=wide(original);
  result.Freeze();return solids[name]=result;
 }
 readonly Dictionary<string,Action<bool>> liveGlyphs=new Dictionary<string,Action<bool>>();
 bool filledGlyphs;
 void RefreshGlyphs(){
  bool next=Palette.Size("FilledIcons")==1;
  if(next==filledGlyphs)return;
  filledGlyphs=next;
  foreach(var change in liveGlyphs.Values)change(next);
  UpdatePlay();
 }

 new FrameworkElement Icon(string name,int size=16,string color=null,bool? filled=null){
  string ink=color??SymbolInk(name);
  if(launcher!=null&&view!="Editor"&&(name=="folder"||name=="folder-open")&&(ink=="Folder"||ink=="FolderOpen")){
   ink=GlyphInk;filled=false;
  }
  string key=name+"|"+ink+(filled.HasValue?"|"+filled.Value:"");
  DrawingImage image;
  if(!artCache.TryGetValue(key,out image)){
   // Only the mark inside the page changes between file types.
   const string photo="M10 3H5Q3 3 3 5V19Q3 21 5 21H19Q21 21 21 19V14 M5 21L13 13L21 19 M7 8A1.4 1.4 0 1 0 9.8 8A1.4 1.4 0 1 0 7 8 ";
   string path=name=="png-in"?photo+"M18 2V10 M14 6L18 10L22 6":
    name=="png-out"?photo+"M18 10V2 M14 6L18 2L22 6":
    name=="file-jar"?"M10 11C9 9.7 11.4 9.3 10.5 7.8 M12.6 11C11.5 9.5 14.4 9 13 6.8 M7.6 13H15.2Q15 18.5 11.4 18.5Q7.8 18.5 7.6 13 M15.2 13.6C18.5 13.1 18 16.8 14.5 16.8 M7.4 18.6H15.6":
    name=="file-vector"?"M8 11A1.5 1.5 0 1 0 11 11A1.5 1.5 0 1 0 8 11 M4 19L9 15L12 17L16 13L20 16":
    name=="file-image"?"M5 3H19Q21 3 21 5V19Q21 21 19 21H5Q3 21 3 19V5Q3 3 5 3Z M7 8A1.5 1.5 0 1 0 10 8A1.5 1.5 0 1 0 7 8 M5 21L15 11L21 17":
    name=="animated-image"?"M3 8V18Q3 21 6 21H16 M9 3H19Q21 3 21 5V15Q21 17 19 17H9Q7 17 7 15V5Q7 3 9 3Z M12 7L17 10L12 13Z":icons[name];
   if(name!="file-image"&&name.StartsWith("file-",StringComparison.Ordinal))path=icons["file"]+" "+path;
   var pen=new Pen(B(ink),name=="file-jar"?1.32:GlyphStroke){
    LineJoin=PenLineJoin.Round,StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round
   };
   var outline=Geometry.Parse(path);outline.Freeze();
   var art=new DrawingGroup();
   art.Children.Add(new GeometryDrawing(Brushes.Transparent,null,new RectangleGeometry(new Rect(0,0,24,24))));
   var glyph=new GeometryDrawing(null,pen,outline);
   art.Children.Add(glyph);
   Action<bool> paint=solid=>{
    glyph.Geometry=solid?SolidIcon(name,outline):outline;
    glyph.Brush=solid?pen.Brush:null;
    glyph.Pen=solid?null:pen;
   };
   paint(filled??Palette.Size("FilledIcons")==1);
   if(!filled.HasValue){
    if(liveGlyphs.Count==0)filledGlyphs=Palette.Size("FilledIcons")==1;
    liveGlyphs.Add(key,paint);
   }
   image=new DrawingImage(art);
   artCache.Add(key,image);
  }
  return new Image{Source=image,Width=size,Height=size,VerticalAlignment=VerticalAlignment.Center,Stretch=Stretch.Fill,IsHitTestVisible=false};
 }
}
