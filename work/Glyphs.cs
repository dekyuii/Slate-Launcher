using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.IO;

partial class Slate {
 // A single outline, coordinate grid and ink for all non-semantic icons.
 const string GlyphInk="Icon";
 const double GlyphStroke=2;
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
 new FrameworkElement Icon(string name,int size=16,string color=null){
  string ink=color??SymbolInk(name);
  string key=name+"|"+ink;
  DrawingImage image;
  if(!artCache.TryGetValue(key,out image)){
   // Only the mark inside the page changes between file types.
   const string photo="M10 3H5Q3 3 3 5V19Q3 21 5 21H19Q21 21 21 19V14 M5 21L13 13L21 19 M7 8A1.4 1.4 0 1 0 9.8 8A1.4 1.4 0 1 0 7 8 ";
   string path=name=="png-in"?photo+"M18 2V10 M14 6L18 10L22 6":
    name=="png-out"?photo+"M18 10V2 M14 6L18 2L22 6":
    name=="file-vector"?"M8 11A1.5 1.5 0 1 0 11 11A1.5 1.5 0 1 0 8 11 M4 19L9 15L12 17L16 13L20 16":
    name=="file-image"?"M5 3H19Q21 3 21 5V19Q21 21 19 21H5Q3 21 3 19V5Q3 3 5 3Z M7 8A1.5 1.5 0 1 0 10 8A1.5 1.5 0 1 0 7 8 M5 21L15 11L21 17":
    name=="animated-image"?"M3 8V18Q3 21 6 21H16 M9 3H19Q21 3 21 5V15Q21 17 19 17H9Q7 17 7 15V5Q7 3 9 3Z M12 7L17 10L12 13Z":icons[name];
   if(name!="file-image"&&name.StartsWith("file-",StringComparison.Ordinal))path=icons["file"]+" "+path;
   var pen=new Pen(B(ink),GlyphStroke){
    LineJoin=PenLineJoin.Round,StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round
   };
   var art=new DrawingGroup();
   using(var dc=art.Open()){
    dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,24,24));
    dc.DrawGeometry(null,pen,Geometry.Parse(path));
   }
   image=new DrawingImage(art);
   if(!Palette.Themed(ink))image.Freeze();
   artCache.Add(key,image);
  }
  return new Image{Source=image,Width=size,Height=size,VerticalAlignment=VerticalAlignment.Center,Stretch=Stretch.Fill,IsHitTestVisible=false};
 }
}
