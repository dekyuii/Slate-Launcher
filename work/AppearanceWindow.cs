using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using System.Windows.Shapes;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Globalization;

partial class Slate {
 sealed partial class ThemeStudio:Window {
  readonly Slate host;
  PanelMenu paneMenu;
  public async System.Threading.Tasks.Task TestDocking(){
   paneMenu.Float("Picker");paneMenu.Float("Sample");await System.Threading.Tasks.Task.Delay(330);UpdateLayout();
   Must(Window.GetWindow(pickerPane)!=this&&listPane.ActualWidth>ActualWidth*.6,"Appearance panels free list space");
   paneMenu.DockAll();await System.Threading.Tasks.Task.Delay(330);UpdateLayout();
   Must(Window.GetWindow(pickerPane)==this&&pickerPane.IsVisible,"Appearance controls dock");
  }
  void ConfigurePanels(DockPanel column,DockPanel navigation){
   var menu=paneMenu=new PanelMenu(host,titlePane,this);
   Action fit=()=>{
    bool sample=samplePane.Visibility==Visibility.Visible&&!menu.Floating("Sample");
    bool picker=pickerPane.Visibility==Visibility.Visible&&!menu.Floating("Picker");
    bool list=listPane.Visibility==Visibility.Visible&&!menu.Floating("Settings list");
    bool nav=navigationPane.Visibility==Visibility.Visible&&!menu.Floating("Categories");
    column.Visibility=sample||picker?Visibility.Visible:Visibility.Collapsed;
    column.Width=list?266:Math.Max(242,ActualWidth-(nav?navigationPane.ActualWidth+Palette.Size("PanelGap"):0)-16);
    navigation.Width=menu.Floating("Categories")?double.NaN:164;
    samplePane.Height=sample&&!picker?Math.Max(108,column.ActualHeight-Palette.Size("PanelGap")):double.NaN;
    menu.Fit();
   };
   menu.Layout=fit;
   Action<string,Border> register=(key,p)=>menu.Add(key,p,()=>p.Visibility=p.Visibility==Visibility.Collapsed?Visibility.Visible:Visibility.Collapsed);
   register("Categories",navigationPane);register("Settings list",listPane);register("Picker",pickerPane);register("Sample",samplePane);
   SizeChanged+=(s,e)=>fit();Closing+=(s,e)=>menu.DockAll(false);fit();
  }
  readonly bool dark;
  readonly string itemPath;
  readonly List<Tone> items=new List<Tone>();
  readonly Dictionary<string,Button> navButtons=new Dictionary<string,Button>();
  const string LogoGroup="Logo & title";
  sealed class EditState {
   public Appearance Look;
   public TitleOptions Title;
  }
  readonly List<EditState> undo=new List<EditState>(),redo=new List<EditState>();
  TitleOptions titleOptions;
  Image titleLogo;
  TitleMark previewTitle;
  StackPanel titleControls;
  public Appearance draft;
  bool saved,updating;
  string group="Workspace";
  Tone current;
  readonly StackPanel choices=new StackPanel();
  readonly ScrollViewer scroll=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Hidden};
  readonly TextBox search=new TextBox();TextBox hex;
  readonly TextBlock groupTitle=L("",16,Fg,true),message=L("",12,Hint);
  readonly Dictionary<Button,Tone> rows=new Dictionary<Button,Tone>();
  readonly StackPanel inspector=new StackPanel();
  Button undoBtn,redoBtn,commit,resetOne;
  Border swatch,hexBox;
  Grid sv,hue,alpha;
  Ellipse cursor;
  Border hueMark,alphaMark,gradientBase,opacityTrack;
  TextBlock percent,relation;
  double H,S,V,A;
  const string Fg=Ink,Hint=Muted,EdgeColor="FieldLine";
  static TextBlock L(string text,double size=13,string color=Fg,bool bold=false){
   return new TextBlock{Text=text,FontSize=size,FontFamily=Sans,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,Foreground=B(color),VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
  }
  static Border Frame(UIElement inner,string fill,int radius=7,string edge=null){
   return new Border{Child=inner,Background=B(fill),CornerRadius=new CornerRadius(radius),BorderThickness=new Thickness(edge==null?0:1),BorderBrush=edge==null?null:B(edge)};
  }
  static Button Chip(object label,Action act,string help,string bg="00000000",double width=double.NaN,double height=32){
   var b=new UI.MotionButton{Content=label,FontFamily=Sans,FontSize=13,Foreground=B(Fg),Background=B(bg),Height=height,Width=width,Padding=new Thickness(10,0,10,0),Cursor=Cursors.Hand,Template=chipStyle,HorizontalContentAlignment=HorizontalAlignment.Center};
   AutomationProperties.SetName(b,help);if(!(label is string))b.ToolTip=help;
   b.Click+=(s,e)=>act();return b;
  }
  static readonly ControlTemplate chipStyle=(ControlTemplate)XamlReader.Parse(@"<ControlTemplate xmlns:ui='clr-namespace:UI;assembly=Slate' xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'>
   <Grid><Border Background='{Binding Face,RelativeSource={RelativeSource TemplatedParent}}' CornerRadius='7' Padding='{TemplateBinding Padding}'><ContentPresenter HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='Center'/></Border><ui:Feedback/></Grid>
   <ControlTemplate.Triggers>
   <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='.45'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");
  Button Symbol(string name,string tip,Action act,int size=16){
   var b=Chip(host.Icon(name,size,"Icon"),act,tip,"00000000",32);b.Padding=new Thickness(0);return b;
  }
  static void Field(TextBox t,string name){
   t.Background=Brushes.Transparent;t.BorderThickness=new Thickness(0);t.Padding=new Thickness(0);t.Foreground=B(Fg);t.CaretBrush=B("Caret");
   t.FontSize=13;t.VerticalContentAlignment=VerticalAlignment.Center;t.SelectionBrush=B("Selection");AutomationProperties.SetName(t,name);
  }
  readonly Border titlePane=new UI.SmoothBorder(),actionPane=new UI.SmoothBorder(),navigationPane=new UI.SmoothBorder(),
   listPane=new UI.SmoothBorder(),pickerPane=new UI.SmoothBorder(),samplePane=new UI.SmoothBorder();
  readonly ScrollViewer picker=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Hidden};
  void ArrangePanes(){
   var shell=(Border)Content;
   shell.CornerRadius=new CornerRadius(Palette.Size("WindowRadius"));
   StylePane(titlePane,"HeaderFill","HeaderLine");
   StylePane(navigationPane,"ExplorerFill","ExplorerLine");
   StylePane(listPane,Paper,"PanelLine");
   StylePane(pickerPane,"ProjectFill","ProjectLine");
   StylePane(samplePane,Night,"EditorLine");
   StylePane(actionPane,"OutputFill","OutputLine");
   int gap=Palette.Size("PanelGap");
   titlePane.Margin=new Thickness(0,0,0,gap);
   actionPane.Margin=new Thickness(0,gap,0,0);
   navigationPane.Margin=new Thickness(0,0,gap,0);
   listPane.Margin=new Thickness(0,0,gap,0);
   samplePane.Margin=new Thickness(0,gap,0,0);if(paneMenu!=null)paneMenu.Layout();
  }
  public ThemeStudio(Slate window,string path,bool folder){
   host=window;Owner=window;ShowInTaskbar=false;dark=host.state.DarkMode;itemPath=path;
   draft=host.state.Look(dark).Clone();
   titleOptions=host.state.TitleBar;
   SetBinding(Window.IconProperty,new System.Windows.Data.Binding{Source=host,Path=new PropertyPath(Window.IconProperty)});
   Palette.Attach(host.state);Palette.Preview(dark,draft,false);
   if(path!=null){
    group="This item";
    foreach(bool icon in new[]{true,false}){
     string key=host.ItemColor(path,folder,icon,folder&&!host.collapsed.Contains(path),true);
     items.Add(Palette.Specs[key]);
    }
    host.ApplyDesign(true,true);
   }
   items.AddRange(Palette.Items);
   var area=SystemParameters.WorkArea;
   Title="Slate   ·   Appearance";WindowStyle=WindowStyle.None;AllowsTransparency=true;Background=Brushes.Transparent;
   System.Windows.Shell.WindowChrome.SetWindowChrome(this,new System.Windows.Shell.WindowChrome{ResizeBorderThickness=new Thickness(5),CaptionHeight=0,GlassFrameThickness=new Thickness(0),UseAeroCaptionButtons=false});
   MinWidth=Math.Min(738,area.Width);Width=Math.Min(862,area.Width);MinHeight=Math.Min(480,area.Height);Height=Math.Min(642,area.Height);
   WindowStartupLocation=WindowStartupLocation.CenterOwner;UseLayoutRounding=true;FontFamily=Sans;
   var body=new DockPanel{Margin=new Thickness(8)};
   Content=new UI.SmoothBorder{Background=B("Canvas"),Child=body};
   TitleBar(body);BottomBar(body);
   var navigation=new DockPanel{Width=164};
   Put(body,navigationPane,Dock.Left);navigationPane.Child=navigation;
   navigationPane.Padding=new Thickness(12);Navigation(navigation);
   var column=Put(body,new DockPanel{Width=266},Dock.Right);
   Put(column,samplePane,Dock.Bottom);samplePane.Padding=new Thickness(12);
   picker.Content=inspector;pickerPane.Child=picker;pickerPane.Padding=new Thickness(12);Put(column,pickerPane);
   var mid=new DockPanel();Put(body,listPane);listPane.Child=mid;listPane.Padding=new Thickness(10,10,10,10);
   var heading=Put(mid,new DockPanel{Margin=new Thickness(8,0,0,10)},Dock.Top);
   Put(heading,Symbol("restore","Reset section",ResetSection),Dock.Right);
   Put(heading,groupTitle);
   scroll.Content=choices;Put(mid,scroll);
   ConfigurePanels(column,navigation);ArrangePanes();
   BuildList();
   PreviewKeyDown+=(s,e)=>{
    if(e.Key==Key.Escape){e.Handled=true;Close();}
    if(Keyboard.Modifiers==ModifierKeys.Control){
     if(e.Key==Key.Z||e.Key==Key.Y){e.Handled=true;History(e.Key==Key.Y);}
     if(e.Key==Key.Enter){e.Handled=true;Apply();}
     if(e.Key==Key.F){e.Handled=true;search.Focus();search.SelectAll();}
    }
   };
   Closed+=(s,e)=>{
    host.titleMark.Display(host.state.TitleBar);
    Palette.Attach(host.state);Palette.Select(dark,false);host.ApplyDesign();host.UpdateTooltipColors();
    if(saved)host.Persist();
    host.code.Focus();
   };
  }
  void TitleBar(DockPanel body){
   var header=new DockPanel{Background=Brushes.Transparent,Margin=new Thickness(14,0,8,0)};
   Put(body,titlePane,Dock.Top);titlePane.Child=header;titlePane.Height=48;
   header.MouseLeftButtonDown+=(s,e)=>{if(e.ButtonState==MouseButtonState.Pressed)DragMove();};
   Put(header,Symbol("x","Close without applying",Close,18),Dock.Right);
   var preview=Put(header,Chip("Hold to preview",()=>{},"Hold to see your workspace","Raised",118),Dock.Right,12);
   preview.PreviewMouseLeftButtonDown+=(s,e)=>{Opacity=.045;};
   preview.LostMouseCapture+=(s,e)=>Opacity=1;preview.PreviewMouseLeftButtonUp+=(s,e)=>Opacity=1;Deactivated+=(s,e)=>Opacity=1;
   redoBtn=Put(header,Symbol("refresh-cw","Redo   Ctrl+Y",()=>History(true)),Dock.Right,8);
   redoBtn.Content=new TextBlock{FontFamily=new FontFamily("Segoe UI Symbol"),Text="↷",FontSize=21};
   undoBtn=Put(header,Symbol("restore","Undo   Ctrl+Z",()=>History(false)),Dock.Right);
   undoBtn.Content=new TextBlock{FontFamily=new FontFamily("Segoe UI Symbol"),Text="↶",FontSize=21};
   titleLogo=Put(header,new Image{Source=Brand.Mark(),Width=18,Height=23},Dock.Left,11);
   PreviewTitle();
   Put(header,L("Appearance",17,Fg,true),Dock.Left,14);
   Button preset=null;var caption=Row();Put(caption,L("Presets",13),Dock.Left,7);Put(caption,host.Icon("chevron-down",14,Hint));
   preset=Put(header,Chip(caption,()=>Presets(preset),"Choose a palette","Raised",100),Dock.Right,8);
   var tag=Put(header,Frame(L(dark?"Dark":"Indigo",12,Sun,true),"Active",6),Dock.Left);tag.Padding=new Thickness(10,3,10,3);tag.VerticalAlignment=VerticalAlignment.Center;tag.HorizontalAlignment=HorizontalAlignment.Left;

  }
  void BottomBar(DockPanel body){
   var foot=new DockPanel{Margin=new Thickness(10,0,10,0)};
   Put(body,actionPane,Dock.Bottom);actionPane.Child=foot;actionPane.Height=52;
   commit=Put(foot,Chip(L("Apply",13,"AccentInk",true),Apply,"Apply changes",Accent,92,34),Dock.Right);
   Put(foot,Chip("Cancel",Close,"Cancel","Raised",78,34),Dock.Right,8);
   var down=Row();Put(down,host.Icon("download",15,"Icon"),Dock.Left,6);Put(down,L("Import"));
   Put(foot,Chip(down,Import,"Import theme","Raised",88),Dock.Left,6);
   var up=Row();Put(up,host.Icon("upload",15,"Icon"),Dock.Left,6);Put(up,L("Export"));
   Put(foot,Chip(up,Export,"Export theme","Raised",88),Dock.Left,6);
   Put(foot,Chip("Reset theme",ResetAll,"Reset current theme"),Dock.Left,6);
   Put(foot,message);
  }
  void Navigation(DockPanel panel){
   var input=new DockPanel();var frame=Put(panel,Frame(input,"Field",7,"FieldLine"),Dock.Top);
   frame.Height=34;frame.Padding=new Thickness(8,0,7,0);frame.Margin=new Thickness(0,0,0,12);
   Put(input,host.Icon("search",15,Hint),Dock.Left);
   var box=Put(input,new Grid{Margin=new Thickness(6,0,0,0)});var placeholder=Put(box,L("Find a setting",12,Hint));
   Field(search,"Find a setting");Put(box,search);var sections=Put(panel,new DockPanel{Margin=new Thickness(0,0,0,12)},Dock.Top);
   Put(sections,L("Sections",14,Hint));host.HeaderSearch(sections,frame,search,"Find a setting");
   search.TextChanged+=(s,e)=>{placeholder.Visibility=search.Text.Length>0?Visibility.Collapsed:Visibility.Visible;BuildList();};
   var list=new StackPanel();Put(panel,new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden});
   string[] glyphs={"layers","panel-top","terminal","file","folder-open","file-script","file-text","square","settings","box","square-terminal","git-branch","repo","panel-right","expand"};
   int i=0;
   foreach(var category in items.Select(x=>x.Group).Distinct()){
    var line=Row();
    string glyph=category=="This item"?"pin":glyphs[i++];
    Put(line,host.Icon(glyph,16,"Icon"),Dock.Left,10);
    Put(line,L(category,13,Fg));
    var b=Put(list,Chip(line,()=>{group=category;search.Clear();BuildList();},category,"00000000",double.NaN,28));
    b.ToolTip=null;b.HorizontalContentAlignment=HorizontalAlignment.Left;b.Margin=new Thickness(0,0,0,1);
    navButtons.Add(category,b);
   }
  }
  void BuildList(){
   string q=search.Text.Trim();
   foreach(var kv in navButtons)kv.Value.Background=B(q==""&&kv.Key==group?"NavPick":"00000000");
   groupTitle.Text=q==""?group:"Results";
   choices.Children.Clear();rows.Clear();titleControls=null;previewTitle=null;
   bool showTitle=q==""?group==LogoGroup:q.Length>=3&&new[]{"Show Slate logo","Show app name","Hide Slate logo","Hide app name","Title bar",LogoGroup,"Taskbar icon","Windows icon"}.Any(label=>Contains(label,q));
   if(q==""&&group=="This item"){
    var target=Put(choices,L(itemPath,13,Sun));target.ToolTip=itemPath;target.Margin=new Thickness(8,0,8,12);
   }
   var seen=new HashSet<string>();
   foreach(var item in items.Where(t=>q==""?t.Group==group:(showTitle&&t.Group==LogoGroup)||Contains(t.Name+" "+t.Group+" "+t.Key,q))){
    if(!seen.Add(item.Key))continue;
    var line=new DockPanel();
    var mark=Put(line,Frame(null,Raised,5,"ButtonLine"),Dock.Left,10);mark.Width=mark.Height=19;mark.VerticalAlignment=VerticalAlignment.Center;
    if(item.Metric)mark.Child=host.Icon(item.Key=="FilledIcons"?"layers":"expand",12,Hint);
    var val=Put(line,L("",12,Hint),Dock.Right);val.FontFamily=host.Mono;val.Margin=new Thickness(5,0,0,0);
    Put(line,L(item.Name,13));
    Button row=null;row=Put(choices,Chip(line,()=>Pick(item),item.Name,"00000000",double.NaN,38));
    row.Margin=new Thickness(0,0,0,2);row.HorizontalContentAlignment=HorizontalAlignment.Stretch;
    row.ToolTip=item.Name+"   ·   "+item.Group;rows[row]=item;
   }
   if(showTitle){
    titleControls=Put(choices,new StackPanel{Margin=new Thickness(8,8,8,0)});
    TitleControls();
   }
   scroll.ScrollToHome();
   if(rows.Count==0){commit.IsEnabled=true;Put(choices,L("No settings found",13,Hint)).Margin=new Thickness(8,6,0,0);inspector.Children.Clear();Put(inspector,L("Try a different search",13,Hint));current=null;return;}
   Pick(rows.Values.First());
  }
  void RedrawRows(){
   foreach(var kv in rows){
    Tone t=kv.Value;var line=(DockPanel)kv.Key.Content;
    var val=(TextBlock)line.Children[1];bool custom=draft.Colors.ContainsKey(t.Key)||draft.Sizes.ContainsKey(t.Key)||draft.Styles.ContainsKey(t.Key);
    val.Text=t.Key=="FilledIcons"?(SizeValue(t)==1?"Filled":"Outline"):t.Metric?SizeValue(t)+" px":"#"+Palette.Hex(t.Key);
    val.Foreground=B(custom?Sun:Hint);
    if(!t.Metric)((Border)line.Children[0]).Background=B(t.Key);
    kv.Key.Background=B(t==current?"TreePick":"00000000");
   }
   undoBtn.IsEnabled=undo.Count>0;redoBtn.IsEnabled=redo.Count>0;
   message.Text=undo.Count>0?"Live preview   ·   Ctrl+Enter to apply":"";
  }
  int SizeValue(Tone t){return t.Key=="CodeSize"?host.EditorPointSize:Palette.Size(t.Key);}
  public void Pick(Tone item){
   if(current!=item)picker.ScrollToHome();
   current=item;commit.IsEnabled=true;inspector.Children.Clear();RedrawRows();
   var head=Put(inspector,new DockPanel{Margin=new Thickness(0,0,0,10)});
   resetOne=Put(head,Symbol("restore","Reset this setting",ResetOne),Dock.Right);
   Put(head,L(item.Name,16,Fg,true)).ToolTip=item.Name;
   var info=Put(inspector,new DockPanel{Height=26,Margin=new Thickness(0,-5,0,11)});
   if(item.Group=="Syntax"&&item.Key!="PlainCode"){
    int bits;draft.Styles.TryGetValue(item.Key,out bits);
    foreach(int mask in new[]{2,1}){
     var symbol=L(mask==1?"B":"I",14,Fg,mask==1);if(mask==2)symbol.FontStyle=FontStyles.Italic;
     var toggle=Put(info,Chip(symbol,()=>ToggleFace(mask),mask==1?"Bold":"Italic",(bits&mask)!=0?"Active":"Raised",28,24),Dock.Right,3);
     toggle.Padding=new Thickness(0);
    }
   }
   relation=Put(info,L("",12,Hint));
   if(item.Key=="FilledIcons")IconPanel();else if(item.Metric)SizePanel();else ColorPanel();
   UpdateState();SampleCard();
  }
  void UpdateState(){
   string k=current.Key;
   resetOne.IsEnabled=draft.Sizes.ContainsKey(k)||draft.Colors.ContainsKey(k)||draft.Styles.ContainsKey(k);
   relation.Text=resetOne.IsEnabled?"Custom value":k=="LogoTop"?"Lighter shade of logo color":k=="LogoMid"?"Darker shade of logo color":current.Parent==null?"Theme default":"Follows "+Palette.Specs[current.Parent].Name.ToLowerInvariant();
  }
  public void ToggleFace(int bit){
   int flags;draft.Styles.TryGetValue(current.Key,out flags);Checkpoint();flags^=bit;
   if(flags==0)draft.Styles.Remove(current.Key);else draft.Styles[current.Key]=flags;
   host.RefreshTextPaint();Pick(current);
  }
  void PreviewTitle(){
   host.titleMark.Display(titleOptions);
   titleLogo.Visibility=titleOptions.HideLogo?Visibility.Collapsed:Visibility.Visible;
   if(previewTitle!=null)previewTitle.Display(titleOptions);
  }
  void SetTitlePart(bool logo,bool visible){
   Checkpoint();
   if(logo)titleOptions.HideLogo=!visible;else titleOptions.HideName=!visible;
   PreviewTitle();RedrawRows();
  }
  void TitleControls(){
   titleControls.Children.Clear();
   Put(titleControls,new Border{Height=1,Background=B("Rule"),Margin=new Thickness(0,0,0,12)});
   Put(titleControls,L("Title bar",14,Fg,true)).Margin=new Thickness(0,0,0,5);
   foreach(bool logo in new[]{true,false}){
    string label=logo?"Show Slate logo":"Show app name";
    var line=Put(titleControls,new DockPanel{LastChildFill=false,Height=35});
    Put(line,L(label));
    host.SwitchControl(line,label,logo?!titleOptions.HideLogo:!titleOptions.HideName,v=>SetTitlePart(logo,v));
   }
   var bar=Row();bar.VerticalAlignment=VerticalAlignment.Center;
   previewTitle=Put(bar,new TitleMark(true));previewTitle.Display(titleOptions);
   foreach(string caption in new[]{"File","Edit","View","Tools","Help"})Put(bar,L(caption,12,"ButtonText"),Dock.Left,12);
   var preview=Put(titleControls,Frame(new Viewbox{Child=bar,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,HorizontalAlignment=HorizontalAlignment.Left},"HeaderFill",7,"HeaderLine"));
   preview.Margin=new Thickness(0,11,0,0);preview.Padding=new Thickness(11,0,0,0);preview.Height=44;
   preview.ToolTip="Title bar preview";
  }
  void SaveIcon(){
   var dialog=new Microsoft.Win32.SaveFileDialog{Filter="Windows icon (*.ico)|*.ico",FileName="Slate.ico"};
   if(dialog.ShowDialog(this)!=true)return;
   try{
    using(var file=File.Create(dialog.FileName))Brand.SaveIcon(file,Brand.Mark(true));
    message.Text="Icon saved";
   }catch(Exception){message.Text="Could not save icon";}
  }
  void SampleCard(){
   if(current.Key=="FilledIcons"){
    var icons=new UniformGrid{Columns=5,Rows=2};
    foreach(string glyph in new[]{"home","box","paint-brush","square-terminal","settings","folder","file-image","layers","save","trash-2"})
     Put(icons,host.Icon(glyph,20,glyph=="trash-2"?Red:null));
    samplePane.Child=icons;return;
   }
   if(current.Group==LogoGroup){
    var body=new DockPanel{Height=80,VerticalAlignment=VerticalAlignment.Center};
    Put(body,new Image{Source=Brand.Mark(true),Width=64,Height=64,VerticalAlignment=VerticalAlignment.Center},Dock.Left,16);
    var options=Put(body,new StackPanel{VerticalAlignment=VerticalAlignment.Center});
    Put(options,L("Windows icon",14,Fg,true)).Margin=new Thickness(0,0,0,7);
    var save=Row();Put(save,host.Icon("save",15,"Icon"),Dock.Left,7);Put(save,L("Save .ico"));
    Put(options,Chip(save,SaveIcon,"Save icon for a Windows shortcut","Raised",105,29)).HorizontalAlignment=HorizontalAlignment.Left;
    samplePane.Child=body;
    return;
   }
   var view=new StackPanel();
   samplePane.Child=view;
   var tab=Put(view,Row());Put(tab,host.Icon("file-script",14),Dock.Left,7);Put(tab,Word("main.js","TabTitle",12));
   Put(view,new Border{Background=B("Rule"),Height=1,Margin=new Thickness(0,8,0,7)});
   foreach(string row in new[]{"Gutter:1  |Keyword:const |PlainCode:x |Operator:= |Number:42","Gutter:2  |Builtin:log|Bracket:(|SyntaxString:\"Slate\"|Punctuation:, |PlainCode:x|Bracket:)","Gutter:3  |Comment:// preview"}){
    var line=Put(view,Row());
    foreach(var segment in row.Split('|')){
     string[] parts=segment.Split(':');var text=Put(line,Word(parts[1],parts[0],12));text.FontFamily=host.Mono;
     int flags;if(draft.Styles.TryGetValue(parts[0],out flags)){if((flags&1)!=0)text.FontWeight=FontWeights.Bold;if((flags&2)!=0)text.FontStyle=FontStyles.Italic;}
    }
   }
  }


  static Color HSV(double h,double s,double v,double a){
   double c=v*s,m=v-c,x=c*(1-Math.Abs(h*6%2-1));
   double r=0,g=0,b=0;
   switch((int)(h*6)%6){
    case 0:r=c;g=x;break;case 1:r=x;g=c;break;case 2:g=c;b=x;break;
    case 3:g=x;b=c;break;case 4:r=x;b=c;break;case 5:r=c;b=x;break;
   }
   return Color.FromArgb((byte)Math.Round(a*255),(byte)Math.Round((r+m)*255),(byte)Math.Round((g+m)*255),(byte)Math.Round((b+m)*255));
  }
  void ToHSV(Color c){
   double r=c.R/255.0,g=c.G/255.0,b=c.B/255.0;
   double max=Math.Max(r,Math.Max(g,b)),min=Math.Min(r,Math.Min(g,b)),delta=max-min;
   V=max;S=max==0?0:delta/max;A=c.A/255.0;
   if(delta>0)H=(((max==r?(g-b)/delta:max==g?2+(b-r)/delta:4+(r-g)/delta)+6)%6)/6;
  }
  static Grid Strip(StackPanel parent,double height,double gap){
   var track=Put(parent,new Grid{Height=height,Cursor=Cursors.Cross,Margin=new Thickness(0,0,0,gap)});
   return track;
  }
  static Border Marker(Grid panel){
   return Put(panel,new Border{HorizontalAlignment=HorizontalAlignment.Left,Width=7,Height=12,CornerRadius=new CornerRadius(3),Background=B("36272A34"),BorderBrush=Brushes.White,BorderThickness=new Thickness(2),IsHitTestVisible=false});
  }
  void Drag(Grid track,Action<double,double> set){
   track.SetValue(TrackProperty,true);
   Action<MouseEventArgs> move=e=>{
    Point p=e.GetPosition(track);
    set(Math.Min(1,Math.Max(0,p.X/track.ActualWidth)),Math.Min(1,Math.Max(0,p.Y/track.ActualHeight)));
    PaintColor(HSV(H,S,V,A),false);
   };
   track.MouseLeftButtonDown+=(s,e)=>{Checkpoint();track.CaptureMouse();move(e);e.Handled=true;};
   track.MouseMove+=(s,e)=>{if(track.IsMouseCaptured)move(e);};
   track.MouseLeftButtonUp+=(s,e)=>{if(track.IsMouseCaptured)track.ReleaseMouseCapture();};
   track.SizeChanged+=(s,e)=>{if(current!=null&&!current.Metric&&cursor!=null)Pointers();};
  }
  void ColorPanel(){
   sv=Strip(inspector,130,14);
   gradientBase=Put(sv,Frame(null,Raised,7));
   Put(sv,new Border{CornerRadius=new CornerRadius(7),Background=new LinearGradientBrush(Colors.White,Color.FromArgb(0,255,255,255),0)});
   Put(sv,new Border{CornerRadius=new CornerRadius(7),Background=new LinearGradientBrush(Color.FromArgb(0,0,0,0),Colors.Black,90)});
   cursor=Put(sv,new Ellipse{HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,Stroke=Brushes.White,StrokeThickness=2,Width=13,Height=13,IsHitTestVisible=false});
   cursor.Effect=new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=4,ShadowDepth=0,Opacity=.7};
   hue=Strip(inspector,12,11);
   var spectrum=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,0)};
   for(int i=0;i<=6;i++)spectrum.GradientStops.Add(new GradientStop(HSV(i/6.0,1,1,1),i/6.0));
   Put(hue,new Border{Background=spectrum,CornerRadius=new CornerRadius(5)});hueMark=Marker(hue);
   var al=Put(inspector,new DockPanel{Height=22,Margin=new Thickness(0,0,0,11)});
   percent=Put(al,L("",12,Hint),Dock.Right);percent.Width=45;percent.TextAlignment=TextAlignment.Right;
   alpha=Put(al,new Grid{Height=12,Cursor=Cursors.Hand,ToolTip="Opacity"});
   var pattern=new DrawingGroup();
   using(var dc=pattern.Open()){
    dc.DrawRectangle(B("39393F"),null,new Rect(0,0,12,12));dc.DrawRectangle(B("65656D"),null,new Rect(0,0,6,6));dc.DrawRectangle(B("65656D"),null,new Rect(6,6,6,6));
   }
   Put(alpha,new Border{CornerRadius=new CornerRadius(5),Background=new DrawingBrush(pattern){TileMode=TileMode.Tile,ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,12,12)}});
   opacityTrack=Put(alpha,new Border{CornerRadius=new CornerRadius(5)});alphaMark=Marker(alpha);
   Drag(sv,(x,y)=>{S=x;V=1-y;});Drag(hue,(x,y)=>H=x);Drag(alpha,(x,y)=>A=x);
   var line=Put(inspector,new DockPanel{Height=35});
   swatch=Put(line,Frame(null,Raised,7,"ButtonLine"),Dock.Left,8);swatch.Width=35;
   var field=new DockPanel();hexBox=Put(line,Frame(field,"Field",7,EdgeColor));hexBox.Padding=new Thickness(8,0,2,0);
   Put(field,Symbol("copy","Copy hex",()=>{Clipboard.SetText("#"+Palette.Hex(current.Key));message.Text="Color copied";}),Dock.Right);
   // Reuse just the value, never a TextBox that already has a visual parent.
   var input=new TextBox();hex=input;
   Field(input,"Hex color, RGB or ARGB");input.FontFamily=host.Mono;input.MaxLength=9;
   input.ToolTip="#RRGGBB or #AARRGGBB";
   Put(field,input);
   input.TextChanged+=(s,e)=>{
    if(updating)return;
    string v=input.Text.Trim().TrimStart('#').ToUpperInvariant();
    bool valid=Palette.Valid(v);hexBox.BorderBrush=B(valid?EdgeColor:"Error");commit.IsEnabled=valid;
    if(!valid){message.Text="Enter #RRGGBB or #AARRGGBB";return;}
    if(Palette.Hex(current.Key)==v){message.Text="";return;}
    Checkpoint();var c=B(v) as SolidColorBrush;ToHSV(c.Color);PaintColor(c.Color,true);
   };
   input.GotKeyboardFocus+=(s,e)=>input.SelectAll();
   input.LostKeyboardFocus+=(s,e)=>{if(!commit.IsEnabled&&input==hex){commit.IsEnabled=true;RenderValue(false);message.Text="Invalid hex discarded";}};
   var presets=Put(inspector,new UniformGrid{Rows=1,Columns=9,Height=24,Margin=new Thickness(0,11,0,0)});
   foreach(var color in new[]{"FF848C","FFAB76","FFE487","68E0AC","58DEDC","6ABEFF","B49AFF","ED8BD6","ECEEF4"}){
    var circle=new Ellipse{Width=17,Height=17,Fill=B(color)};
    var chip=Put(presets,Chip(circle,()=>{Checkpoint();var c=((SolidColorBrush)B(color)).Color;c.A=(byte)Math.Round(A*255);ToHSV(c);PaintColor(c,false);},"#"+color,"00000000",double.NaN,24));chip.Padding=new Thickness(0);
   }
   commit.IsEnabled=true;ToHSV(Palette.Get(current.Key).Color);RenderValue(false);
  }
  void Pointers(){
   cursor.RenderTransform=new TranslateTransform(S*(sv.ActualWidth-12),(1-V)*(sv.ActualHeight-12));
   hueMark.RenderTransform=new TranslateTransform(H*(hue.ActualWidth-7),0);
   alphaMark.RenderTransform=new TranslateTransform(A*(alpha.ActualWidth-7),0);
  }
  void RenderValue(bool typing){
   var color=Palette.Get(current.Key).Color;
   swatch.Background=B(current.Key);gradientBase.Background=new SolidColorBrush(HSV(H,1,1,1));
   opacityTrack.Background=new LinearGradientBrush(Color.FromArgb(0,color.R,color.G,color.B),Color.FromRgb(color.R,color.G,color.B),0);
   percent.Text=Math.Round(A*100)+"%";Pointers();
   if(!typing){
    updating=true;hex.Text="#"+Palette.Hex(current.Key);updating=false;hexBox.BorderBrush=B(EdgeColor);commit.IsEnabled=true;
   }
  }
  void PaintColor(Color c,bool typing){
   draft.Colors[current.Key]=Palette.Format(c);
   Palette.Preview(dark,draft,false);
   host.RefreshWindowIcon(true);
   if(current.Group=="Syntax"||current.Group=="Source control")host.RefreshTextPaint();
   if(current.Key=="FoldFocus"||current.Key=="FoldMarker"||current.Key=="Sun")host.ApplyFolds();
   RedrawRows();RenderValue(typing);UpdateState();
  }
  void IconPanel(){
   foreach(bool fill in new[]{false,true}){
    int value=fill?1:0;
    bool active=SizeValue(current)==value;
    string label=fill?"Filled":"Outline";
    var row=new DockPanel();
    var examples=Put(row,Row(),Dock.Right);
    foreach(string glyph in new[]{"home","box","settings"})
     Put(examples,host.Icon(glyph,18,active?Accent:Hint,fill),Dock.Left,8);
    Put(row,L(label,14,active?Accent:Fg,true));
    var option=Put(inspector,Chip(row,()=>{if(!active)Adjust(current,value-SizeValue(current));},label,active?"Active":"Raised",double.NaN,46));
    option.HorizontalContentAlignment=HorizontalAlignment.Stretch;
    option.Margin=new Thickness(0,0,0,8);option.ToolTip=null;
   }
   var hint=Put(inspector,L("Uses your icon colours. Fine details stay visible as cutouts or lines.",12,Hint));
   hint.TextWrapping=TextWrapping.Wrap;hint.Margin=new Thickness(0,4,0,8);
  }
  void SizePanel(){
   var nav=Put(inspector,new DockPanel());var t=current;
   var minus=Put(nav,Symbol("minus","Decrease",()=>Adjust(t,-1)),Dock.Left);
   var plus=Put(nav,Symbol("plus","Increase",()=>Adjust(t,1)),Dock.Right);
   var value=Put(nav,L(SizeValue(t)+" px",24,Fg,true));value.TextAlignment=TextAlignment.Center;
   minus.Background=plus.Background=B("Raised");
   minus.IsEnabled=SizeValue(t)>t.Min;plus.IsEnabled=SizeValue(t)<t.Max;
   var hint=Put(inspector,L(t.Min+" – "+t.Max+" px",12,Hint));hint.TextAlignment=TextAlignment.Center;
   var meter=Put(inspector,new UniformGrid{Columns=6,Margin=new Thickness(0,16,0,0)});
   for(int i=t.Min;i<=t.Max;i+=Math.Max(1,(t.Max-t.Min)/16)){
    int px=i;var b=Put(meter,Chip(i.ToString(),()=>Adjust(t,px-SizeValue(t)),i+" px",i==SizeValue(t)?"Active":"Raised"));b.Margin=new Thickness(2);b.Padding=new Thickness(0);
   }
  }
  void Adjust(Tone t,int delta){
   Checkpoint();draft.Sizes[t.Key]=Math.Max(t.Min,Math.Min(t.Max,SizeValue(t)+delta));UpdateAll();
  }
  EditState CaptureEdit(){return new EditState{Look=draft.Clone(),Title=titleOptions};}
  public void Checkpoint(){undo.Add(CaptureEdit());if(undo.Count>64)undo.RemoveAt(0);redo.Clear();}
  public void History(bool forward){
   var source=forward?redo:undo;if(source.Count==0)return;
   (forward?undo:redo).Add(CaptureEdit());var savedEdit=source.Last();source.RemoveAt(source.Count-1);
   draft=savedEdit.Look;titleOptions=savedEdit.Title;UpdateAll();
  }
  public void UpdateAll(){
   Palette.Preview(dark,draft,false);host.ApplyDesign();ArrangePanes();
   if(titleControls!=null)TitleControls();
   PreviewTitle();
   if(current!=null)Pick(current);else RedrawRows();
  }
  public void ResetOne(){Checkpoint();draft.Colors.Remove(current.Key);draft.Sizes.Remove(current.Key);draft.Styles.Remove(current.Key);UpdateAll();}
  void ResetSection(){
   if(rows.Count==0)return;
   Checkpoint();
   if(group==LogoGroup&&search.Text.Trim()=="")titleOptions=new TitleOptions();
   foreach(var t in rows.Values){draft.Colors.Remove(t.Key);draft.Sizes.Remove(t.Key);draft.Styles.Remove(t.Key);}UpdateAll();
  }
  public void ResetAll(){
   Checkpoint();draft=KeepLocal();UpdateAll();message.Text="Reset theme   ·   Item colors kept";
  }
  Appearance KeepLocal(){
   var ret=new Appearance{Version=1};
   foreach(var kv in draft.Colors.Where(p=>p.Key.StartsWith("@")))ret.Colors.Add(kv.Key,kv.Value);
   return ret;
  }
  public string Encode(){
   var data=draft.Clone();data.Version=1;
   data.Colors=Palette.Specs.Values.Where(i=>!i.Metric&&!i.Key.StartsWith("@")&&(i.Parent==null||draft.Colors.ContainsKey(i.Key))).Select(t=>t.Key).ToDictionary(k=>k,k=>Palette.Hex(k));
   foreach(var t in Palette.Items.Where(t=>t.Metric))data.Sizes[t.Key]=SizeValue(t);
   return Runner.Json().Serialize(data);
  }
  public void Decode(string json){
   if(json.Length>65536)throw new InvalidDataException();
   var incoming=Runner.Json().Deserialize<Appearance>(json);
   if(incoming==null||incoming.Colors==null||incoming.Sizes==null||incoming.Styles==null||incoming.Colors.Count+incoming.Sizes.Count==0)throw new InvalidDataException();
   incoming.Upgrade();
   var result=KeepLocal();
   foreach(var kv in incoming.Colors){
    Tone t;
    if(kv.Key.StartsWith("@")||!Palette.Specs.TryGetValue(kv.Key,out t)||t.Metric||!Palette.Valid(kv.Value))throw new InvalidDataException();
    result.Colors.Add(kv.Key,kv.Value.ToUpperInvariant());
   }
   foreach(var kv in incoming.Styles){
    Tone t;
    if(!Palette.Specs.TryGetValue(kv.Key,out t)||t.Group!="Syntax"||kv.Value<0||kv.Value>3)throw new InvalidDataException();
    result.Styles.Add(kv.Key,kv.Value);
   }
   foreach(var kv in incoming.Sizes){
    Tone t;
    if(!Palette.Specs.TryGetValue(kv.Key,out t)||!t.Metric||kv.Value<t.Min||kv.Value>t.Max)throw new InvalidDataException();
    result.Sizes.Add(kv.Key,kv.Value);
   }
   Checkpoint();draft=result;UpdateAll();
  }
  void Presets(Button anchor){
   var list=new StackPanel();
   var menu=Frame(list,"Menu",10,"MenuLine");menu.Padding=new Thickness(6);
   var popup=new Popup{PlacementTarget=anchor,Placement=PlacementMode.Bottom,VerticalOffset=6,AllowsTransparency=true,StaysOpen=false,Child=menu};
   foreach(var swatch in new[]{
    new[]{"Tide","71E7C9","FF99CA","A8BDFF"},new[]{"Ember","FFAC7D","FF877A","E5B1FC"},
    new[]{"Iris","B9A0FF","E4A3FF","7DCAFF"},new[]{"Daybreak","5252BE","AC3962","2756AC"}}){
    var line=new DockPanel();
    for(int i=3;i>=1;i--)Put(line,new Ellipse{Width=13,Height=13,Fill=B(swatch[i])},Dock.Right,5);
    Put(line,L(swatch[0]));
    var b=Put(list,Chip(line,()=>{popup.IsOpen=false;Preset(swatch[0]);},swatch[0],"00000000",196,38));
    b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
   }
   host.PopupMotion(popup);popup.IsOpen=true;
  }
  public void Preset(string name){
   Checkpoint();
   var next=KeepLocal();
   next.Sizes=new Dictionary<string,int>(draft.Sizes);
   next.Styles=new Dictionary<string,int>(draft.Styles);
   string spec;
   switch(name){
    case "Tide":spec="081113 101D20 0B1619 2D4449 18292B 233D3F 14282B 71E7C9 FF99CA A8BDFF 75E4D0 76DFB9";break;
    case "Ember":spec="100D0C 211B19 191514 433631 302825 4B3830 2B2320 FFAC7D FF877A E5B1FC F5B556 B5DEA4";break;
    case "Iris":spec="0E0B17 1A1628 131022 393352 2B2640 3F365B 231E37 B9A0FF E4A3FF 7DCAFF A696FF 79E1C5";break;
    case "Daybreak":spec="DCE0EA F6F7FC FFFFFF CDD3E1 E9ECF7 DCE1FA F1F3FC 5252BE AC3962 2756AC 0D7A81 10774C";break;
    default:throw new ArgumentException("Unknown preset");
   }
   string[] parts=spec.Split(' ');
   Action<int,string> paint=(i,keys)=>{foreach(string k in keys.Split(' '))next.Colors[k]=parts[i];};
   paint(0,"Canvas");paint(1,"Paper Dialog Menu Context Notice");paint(2,"Night Field Search");
   paint(3,"PanelLine EditorLine Rule FieldLine SearchLine ButtonLine TabLine DialogLine OrbitLine MenuLine NoticeLine ContextLine");
   paint(4,"Raised Keycap Orbit TrashEntry");paint(5,"Tab TreePick Active MenuHover");paint(6,"CurrentLine");
   paint(7,"Accent Caret Sun");paint(8,"Keyword");paint(9,"Function file-script");paint(10,"Folder");paint(11,"SyntaxString");
   next.Colors["AccentInk"]=name=="Daybreak"?"FFFFFF":"15141C";
   next.Colors["Selection"]="55"+parts[7];
   if(name=="Daybreak"){
    foreach(var cluster in new[]{
     "202333 Ink Log ToolInk Icon Gutter FoldMarker DetailText Label ControlText KeyLabel OrbitText TrashText",
     "60677C Muted Time Comment Operator SwitchOff","995012 Number Bracket Modified Warning file-json HistoryIcon",
     "5F44B7 Sun file-md file-script GitIcon","B32C4A Literal Error file-git ClearIcon",
     "137255 Success Staged OutputIcon file-data","336491 file-text SaveIcon LayerIcon","FFFFFF SwitchDot SwitchIdle"}){
     var set=cluster.Split(' ');foreach(var k in set.Skip(1))next.Colors[k]=set[0];
    }
   }
   draft=next;UpdateAll();message.Text=name+"   ·   Undo available";
  }
  void Import(){
   var dialog=new Microsoft.Win32.OpenFileDialog{Filter="Slate theme (*.json)|*.json"};
   if(dialog.ShowDialog(this)!=true)return;
   try{
    if(new FileInfo(dialog.FileName).Length>65536)throw new InvalidDataException();
    Decode(File.ReadAllText(dialog.FileName));message.Text="Imported   ·   Apply to keep";
   }catch(Exception){message.Text="Cannot read this theme";}
  }
  void Export(){
   var dialog=new Microsoft.Win32.SaveFileDialog{Filter="Slate theme (*.json)|*.json",FileName=dark?"Slate Dark.json":"Slate Indigo.json"};
   if(dialog.ShowDialog(this)!=true)return;
   try{File.WriteAllText(dialog.FileName,Encode());message.Text="Theme exported";}catch(Exception){message.Text="Export failed";}
  }
  public void Apply(){
   if(!commit.IsEnabled)return;
   if(dark)host.state.DarkStyle=draft;else host.state.IndigoStyle=draft;
   host.state.TitleBar=titleOptions;
   saved=true;Close();
  }
 }
}
