using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Media.Animation;

sealed class Appearance {
 public Dictionary<string,string> Colors=new Dictionary<string,string>();
 public Dictionary<string,int> Styles=new Dictionary<string,int>();
 public Dictionary<string,int> Sizes=new Dictionary<string,int>();
 // Older theme exports wrote fixed fold colors even when no override was set.
 public int Version;
 public void Upgrade(){
  if(Version!=0||Colors==null)return;
  Version=1;
  string top,mid,low,accent;
  if(!Colors.TryGetValue("LogoTop",out top))return;
  bool daybreak=top=="5F44B7"&&Colors.TryGetValue("Accent",out accent)&&accent=="5252BE";
  if(Colors.TryGetValue("LogoMid",out mid)&&Colors.TryGetValue("LogoLow",out low)){
   if(top=="C7BFFF"||daybreak)Colors.Remove("LogoTop");
   if(mid=="8071F0")Colors.Remove("LogoMid");
   if(low=="A799FF")Colors.Remove("LogoLow");
  }else if(daybreak)Colors.Remove("LogoTop");
 }
 public Appearance Clone(){return new Appearance{Version=Version,Styles=new Dictionary<string,int>(Styles),Colors=new Dictionary<string,string>(Colors),Sizes=new Dictionary<string,int>(Sizes)};}
 public void Rename(string project,string from,string to,bool copy){
  foreach(var kind in new[]{"icon","text"}){
   string first="@"+project+"|"+kind+"|"+from;
   foreach(var key in Colors.Keys.Where(k=>k==first||k.StartsWith(first+"/",StringComparison.Ordinal)).ToList()){
    Colors["@"+project+"|"+kind+"|"+to+key.Substring(first.Length)]=Colors[key];
    if(!copy)Colors.Remove(key);
   }
  }
 }
}
partial class State {
 public Appearance DarkStyle=new Appearance(),IndigoStyle=new Appearance();
 public Appearance Look(bool dark){return dark?DarkStyle:IndigoStyle;}
}
sealed class Tone {
 public string Group,Key,Name,Parent;
 public int Min,Max,Standard;
 public bool Metric {get{return Max>0;}}
 public Tone(string group,string key,string name,string parent=null){Group=group;Key=key;Name=name;Parent=parent;}
}
static partial class Palette {
 // A derived role follows its parent until explicitly overridden.
 const string Catalog=@"
[Workspace]
Canvas|Window background
Paper|Panel base
Night|Editor background
Accent|Accent
AccentInk|On accent
Active|Active controls
NavPick|Active tool|=Active
Ink|Primary text
Muted|Secondary text
ControlText|Control text
Label|Setting labels
Sun|Secondary accent|B7B4FF
HeaderFill|Title bar|=Paper
RailFill|Activity bar|=Paper
ExplorerFill|Explorer|=Paper
ProjectFill|Project panel|=Paper
OutputFill|Console|=Paper
GitFill|Source control|=Paper
[Logo & title]
LogoColor|Logo color|=Accent
LogoTop|Upper fold|=LogoColor
LogoMid|Center fold|=LogoColor
LogoLow|Lower fold|=LogoColor
LogoTile|Icon background|=HeaderFill
LogoText|App name color|=Ink
[Syntax]
Keyword|Keywords|C5A0FF
SyntaxString|Strings|6FE3C0
Comment|Comments|89A4A8
Function|Functions|71C7FF
Builtin|Built-in functions|=Function
SyntaxType|Types|=Function
Number|Numbers|FFAD77
Literal|Booleans|FF95BF
NilValue|Null|=Literal
Operator|Operators|B3BBD8
Bracket|Parentheses|FFD38D
Brace|Curly braces|=Bracket
Square|Square brackets|=Bracket
Punctuation|Punctuation|=Operator
PlainCode|Identifiers and text|=Ink
[Editor]
Night|Editor background
Gutter|Line numbers
CurrentLine|Current line
Selection|Text selection
Caret|Caret
FoldMarker|Folding controls|797F97
FoldFocus|Active fold|373446
StatusText|Status line|=Muted
Tab|Selected tab
TabTitle|Selected tab text|=Ink
IdleTab|Inactive tab|00000000
IdleTabTitle|Inactive tab text|=Muted
CrumbText|Breadcrumb|=Ink
RunFill|Run button|=Accent
RunText|Run text and icon|=AccentInk
ToolButton|Editor buttons|=Raised
[Explorer]
ExplorerFill|Background
TreePick|Selection
RootLabel|Project name|=Muted
FolderLabel|Folder names|=Ink
FileLabel|File names|=ControlText
Disclosure|Expand arrows|=Muted
Folder|Folders|50DFCF
FolderOpen|Open folders|=Folder
RootFolder|Project icon|=Folder
TrashText|Trash label|CCD0E3
[File icons]


file-json|JSON|FFCD70
file-md|Markdown|B3A2FF
file-text|Plain text|BCC8DC
file-data|CSV and TSV|79E7AD
file-git|Git files|FF9578
file-jar|Java archives|=Icon
file-image|Images|86E894
file-style|Stylesheets|F9A0EB
file-markup|HTML|FF9966
file-script|JS and TS|55C2FF
file|Other files|=Icon
[File names]


file-jsonLabel|JSON|=FileLabel
file-mdLabel|Markdown|=FileLabel
file-textLabel|Plain text|=FileLabel
file-dataLabel|CSV and TSV|=FileLabel
file-gitLabel|Git files|=FileLabel
file-jarLabel|Java archives|=FileLabel
file-imageLabel|Images|=FileLabel
file-styleLabel|Stylesheets|=FileLabel
file-markupLabel|HTML|=FileLabel
file-scriptLabel|JS and TS|=FileLabel
fileLabel|Other files|=FileLabel
[Borders]
PanelLine|Panel base
EditorLine|Editor
HeaderLine|Title bar|=PanelLine
RailLine|Activity bar|=PanelLine
ExplorerLine|Explorer|=PanelLine
ProjectLine|Project|=PanelLine
OutputLine|Console|=PanelLine
GitLine|Source control|=PanelLine
Rule|Dividers
TabLine|Selected tab
ButtonLine|Buttons
FieldLine|Input fields
FocusLine|Input focus|767CEC
SearchLine|Command bar
MenuLine|Menus
ContextLine|Context menus
DialogLine|Dialogs
NoticeLine|Notifications
OrbitLine|Project card
[Controls]
Raised|Button background
ButtonText|Button text|=Ink
Field|Input background
Search|Command bar
Keycap|Shortcut key
KeyLabel|Shortcut text
SwitchOn|Switch on|=Accent
SwitchOff|Switch off
SwitchDot|Active switch knob
SwitchIdle|Inactive switch knob|FAFBFF
SuccessFlash|Success flash|1B493F
ErrorFlash|Error flash|563040
Danger|Destructive action|BD3B5F
DangerText|Destructive action text|FFFFFF
DangerLine|Destructive action outline|CA697E
[Icons]
FilledIcons|Icon style|0,1,0
Icon|Default icons|FFFFFF
ToolInk|Toolbar icons
NavFiles|Explorer|=ToolInk
NavSearch|Search|=ToolInk
NavGit|Source control|=ToolInk
NavHistory|History|=ToolInk
NavProject|Project|=ToolInk
NavLibrary|Library|=ToolInk
NavSettings|Settings|=ToolInk
ToolOpen|Open file|=ToolInk
ToolSave|Save file|=ToolInk
ToolClear|Clear editor|=ToolInk
GitIcon|Branch|B8A1FF
HistoryIcon|History|F3B882
OutputIcon|Terminal|64DDB6
BookIcon|Book|F1A0D1
LayerIcon|Layers|91ACFF
ExplorerIcon|Files|A79AFF
SaveIcon|Save|98BAFF
AddIcon|New file|7AE2B9
ClearIcon|Eraser|F5A4B4
[Console]
OutputFill|Background
Time|Timestamps
Log|Messages
Success|Success|60DCB2
Error|Errors|FF8496
Warning|Warnings|FFBF70
OutputIcon|Output tab
HistoryIcon|History tab
OutputTab|Active tab|=Active
OutputCount|Issue counts|=ControlText
[Source control]
GitFill|Background
DiffFill|Diff background|=Night
DiffText|Unchanged lines|=Log
Addition|Added lines|=Success
Removal|Removed lines|=Error
Modified|Modified files|FFCC74
Hunk|Diff headings|=Sun
Staged|Staged files|C1EEDB
TickLine|Checkbox outline|78819C
CommitIdle|Disabled commit|504E79
CommitIdleText|Disabled commit text|D4D4EF
[Project]
ProjectFill|Background
BuildFill|Build button|=Accent
BuildText|Build text and icon|=AccentInk
Orbit|Orbit card
OrbitText|Orbit caption
Planet|Orbit center|BCB8FF
Moon1|Inner satellite|F6F4FF
Moon2|Middle satellite|8DE7D5
Moon3|Outer satellite|A6A1FF
Ring1|First ring
Ring2|Second ring
Ring3|Third ring
Ring4|Fourth ring
Ring5|Fifth ring
[Menus & dialogs]
Menu|Menus and tooltips
MenuHover|Menu highlight
Context|Context menu
Dialog|Dialog background
DetailText|Dialog details|C9CCE3
Veil|Dimmed backdrop
Notice|Notifications
TrashEntry|Trash rows
[Size & shape]
WindowRadius|Window corners|0,26,20
PanelRadius|Panel corners|0,24,12
ControlRadius|Button corners|0,15,7
ButtonWeight|Button border width|0,3,1
TabRadius|Tab corners|0,16,8
PanelWeight|Panel border width|0,3,1
PanelGap|Panel gap|4,18,8
RowHeight|Explorer row height|24,44,30
IndentSize|Folder indentation|8,24,14
TreeSize|Explorer icons|12,22,16
TabSize|Tab width|104,216,142
TabHeight|Tab height|28,46,36
OutputSize|Console font|10,21,13
CodeSize|Editor font|12,22,15
";
 public static List<Tone> Items=new List<Tone>();
 public static Dictionary<string,Tone> Specs=new Dictionary<string,Tone>();
 public static Appearance Editing=new Appearance();
 static State owner;
 static bool isDark=true;
 static Palette(){
  string group="";
  foreach(var raw in Catalog.Split('\n')){
   var row=raw.Trim();if(row=="")continue;
   if(row[0]=='['){group=row.Trim('[',']');continue;}
   var p=row.Split('|');string k=p[0];var t=new Tone(group,k,p[1]);
   if(p.Length==3){
    string v=p[2];
    if(v.Contains(",")){
     var nums=v.Split(',').Select(int.Parse).ToArray();t.Min=nums[0];t.Max=nums[1];t.Standard=nums[2];
    }else if(v.StartsWith("=")){
     t.Parent=v.Substring(1);colors.Add(k,new Pair("000000","000000"));
    }else colors.Add(k,new Pair(v,v));
   }
   if(!t.Metric&&!colors.ContainsKey(k))throw new InvalidOperationException(k);
   Items.Add(t);if(!Specs.ContainsKey(k))Specs.Add(k,t);
  }
 }
 public static void Attach(State s){
  owner=s;
  if(s.DarkStyle==null)s.DarkStyle=new Appearance();
  if(s.IndigoStyle==null)s.IndigoStyle=new Appearance();
  s.DarkStyle.Upgrade();s.IndigoStyle.Upgrade();
 }
 public static int Size(string key){
  int value;var spec=Specs[key];
  return Editing.Sizes.TryGetValue(key,out value)?Math.Max(spec.Min,Math.Min(spec.Max,value)):spec.Standard;
 }
 public static bool Valid(string s){
  return s!=null&&(s.Length==6||s.Length==8)&&Regex.IsMatch(s,@"\A[0-9a-fA-F]+\z");
 }
 // Preserve the chosen hue and opacity across the highlight and shadow.
 static Color Shade(Color source,double amount){
  double scale=1-Math.Abs(amount),offset=Math.Max(amount,0)*255;
  return Color.FromArgb(source.A,(byte)Math.Round(source.R*scale+offset),
    (byte)Math.Round(source.G*scale+offset),(byte)Math.Round(source.B*scale+offset));
 }
 static Color Resolve(string key,bool dark,Appearance look){
  string hex;
  if(look!=null&&look.Colors.TryGetValue(key,out hex)&&Valid(hex))return Parse(hex);
  Tone spec;if(Specs.TryGetValue(key,out spec)&&spec.Parent!=null){
   var inherited=Resolve(spec.Parent,dark,look);
   if(key=="LogoTop")return Shade(inherited,.44);
   if(key=="LogoMid")return Shade(inherited,-.32);
   return inherited;
  }
  return dark?colors[key].Dark:colors[key].Indigo;
 }
 public static Color Sample(string key,bool dark){
  return Resolve(key,dark,dark==isDark?Editing:owner==null?null:owner.Look(dark));
 }
 public static string Hex(string key){return Format(Sample(key,isDark));}
 public static string Format(Color c){return c.ToString(CultureInfo.InvariantCulture).Substring(c.A==255?3:1);}
 public static void Preview(bool dark,Appearance look,bool animate){
  Editing=look;isDark=dark;
  foreach(var kv in colors)kv.Value.Select(Resolve(kv.Key,dark,look),animate);
 }
 public static void Select(bool dark,bool animate){Preview(dark,owner.Look(dark),animate);}
 public static string Local(string key,string parent,bool create=false){
  if(!create&&!Editing.Colors.ContainsKey(key)&&!Specs.ContainsKey(key))return parent;
  if(!Specs.ContainsKey(key)){
   Specs.Add(key,new Tone("This item",key,key.Contains("|icon|")?"Icon":"Name",parent));colors.Add(key,new Pair("000000","000000"));
  }
  Specs[key].Parent=parent;colors[key].Select(Resolve(key,isDark,Editing),false);
  return key;
 }
}


class Colorizer:ICSharpCode.AvalonEdit.Rendering.DocumentColorizingTransformer {
 readonly Func<string> file;
 public Colorizer(Func<string> current=null){file=current;}

 protected override void ColorizeLine(ICSharpCode.AvalonEdit.Document.DocumentLine line){
  var text=CurrentContext.Document.GetText(line);
  string language=file==null?null:PlatformEditor.Language(file());
  bool comment=language=="Function"&&text.TrimStart().StartsWith("#");
  if(language==null)return;
  foreach(Match m in PlatformEditor.Tokens.Matches(text)){
   int end=m.Index+m.Length;while(end<text.Length&&char.IsWhiteSpace(text[end]))end++;
   bool call=end<text.Length&&text[end]=='(';
   string role=comment?"Comment":PlatformEditor.Role(language,m.Value,call);if(role==null)continue;
   var brush=Palette.Get(role);
   int flags;Palette.Editing.Styles.TryGetValue(role,out flags);
   ChangeLinePart(line.Offset+m.Index,line.Offset+m.Index+m.Length,e=>{
    e.TextRunProperties.SetForegroundBrush(brush);
    if(flags!=0){
     var face=e.TextRunProperties.Typeface;
     e.TextRunProperties.SetTypeface(new Typeface(face.FontFamily,(flags&2)!=0?FontStyles.Italic:face.Style,(flags&1)!=0?FontWeights.Bold:face.Weight,face.Stretch));
    }
   });
  }
 }
}

partial class Slate {
 int EditorPointSize{get{return Palette.Editing.Sizes.ContainsKey("CodeSize")?Palette.Size("CodeSize"):state.Size;}}
 string ItemColor(string path,bool folder,bool icon,bool open=false,bool force=false){
  string parent=folder?(path==""?(icon?"RootFolder":"RootLabel"):icon?(open?"FolderOpen":"Folder"):"FolderLabel"):icon?SymbolInk(FileGlyph(path)):FileGlyph(path)+"Label";
  if(path=="")return parent;
  string key="@"+P.Identity+"|"+(icon?"icon":"text")+"|"+path;
  // Open and closed folders share one local override.
  if(folder&&icon&&!Palette.Editing.Colors.ContainsKey(key)&&!force&&!Palette.Specs.ContainsKey(key))return parent;
  return Palette.Local(key,parent,force);
 }
 static void StylePane(Border pane,string fill,string line){
  pane.Background=B(fill);pane.BorderBrush=B(line);
  pane.CornerRadius=new CornerRadius(Palette.Size("PanelRadius"));
  pane.BorderThickness=new Thickness(Palette.Size("PanelWeight"));
 }
 bool paintingTabs;
 string layoutStyle;
 void ApplyDesign(bool refresh=true,bool local=false){
  RefreshGlyphs();
  RefreshWindowIcon();
  StylePane(frame,"HeaderFill","HeaderLine");StylePane(railFrame,"RailFill","RailLine");
  railFrame.Padding=new Thickness(9-Palette.Size("PanelWeight"));
  StylePane(side,"ExplorerFill","ExplorerLine");StylePane(right,"ProjectFill","ProjectLine");
  StylePane(editor,"Night","EditorLine");StylePane(console,"OutputFill","OutputLine");StylePane(gitDock,"GitFill","GitLine");
  backdrop.CornerRadius=new CornerRadius(WindowState==WindowState.Maximized?0:Palette.Size("WindowRadius"));
  if(overlay!=null)overlay.CornerRadius=backdrop.CornerRadius;
  frame.Margin=new Thickness(0,0,0,Gap);railFrame.Margin=new Thickness(0,0,Gap,0);
  leftGrip.Width=rightGrip.Width=bottomGrip.Height=Gap;
  code.FontSize=second.FontSize=EditorPointSize;
  outputText.FontSize=outputText.Document.FontSize=Palette.Size("OutputSize");
  logBody.LineHeight=Palette.Size("OutputSize")+11;
  string next=String.Join(",",new[]{Palette.Size("TabRadius"),TreeHeight,TreeIconSize,TreeIndent,Palette.Size("TabSize"),Palette.Size("TabHeight")});
  bool rebuild=layoutStyle!=next||local;layoutStyle=next;
  if(!refresh)return;
  Layout();ApplyFolds();
  if(gitDiff!=null)StylePane(gitDiff,"DiffFill","EditorLine");
  if(rebuild){
  Tree();tabs.Children.Clear();paintingTabs=true;
  try{
  foreach(string name in P.Tabs)TabButton(name,P.File);
  Put(tabs,Btn("plus","",NewFile,36,36,Raised,"New file"));Crumbs();
  }finally{paintingTabs=false;}
  }
  RefreshButtonCorners(surface);RefreshTextPaint();
 }
 static void RefreshButtonCorners(DependencyObject node){
  var b=node as UI.SmoothBorder;if(b!=null&&b.TemplatedParent is Button)b.InvalidateVisual();
  for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)RefreshButtonCorners(VisualTreeHelper.GetChild(node,i));
 }
 void RefreshTextPaint(){
  code.TextArea.TextView.Redraw();
  if(second.IsVisible)second.TextArea.TextView.Redraw();
  if(gitViewer!=null&&gitViewer.IsVisible)gitViewer.TextArea.TextView.Redraw();
 }
 void Customize(){OpenAppearance(null,false);}
 void ItemAppearance(string path,bool folder){OpenAppearance(path,folder);}
 void OpenAppearance(string path,bool folder){
  if(overlay!=null)CloseLayer();
  var studio=new ThemeStudio(this,path,folder);studio.Loaded+=(s,e)=>PickerZoom((FrameworkElement)studio.Content,.965,SlateTokens.Window);studio.ShowDialog();
 }
}
