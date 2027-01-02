using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Windows.Threading;
using System.Windows.Markup;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Rendering;
using ICSharpCode.AvalonEdit.Document;
class Revision {public string Name,Text,Stamp;}
partial class Project{
 public GitLink Git;
 public string Identity=Guid.NewGuid().ToString("N");public List<string> Folders;
 public string Name,Entry,File,Dest="dist/",Indent="4 spaces";
 public bool Watch=true,Maps=true,Minify=false,Format=true;
 public List<Revision> Revisions=new List<Revision>();
 public Dictionary<string,string> Files=new Dictionary<string,string>();
 public List<string> Pinned=new List<string>();
 public List<string> Tabs=new List<string>();
}
partial class State{public double ExplorerWidth,ProjectWidth,SourceWidth,OutputHeight;public bool Wrap=false;public bool Suggest=true;public bool DarkMode=true;public List<Trashed> Bin=new List<Trashed>();public bool Animate=true;public string EditorFont="Lilex";public int Size=15;public List<Project> Projects=new List<Project>();public int Index=0;}
partial class Slate:Window {
 static bool testing;
 static string testDir;
 [STAThread] static void Main(string[] args){
 InstallHintPolicy();

 launcherTest=args.Contains("--launchertest");testing=launcherTest||args.Contains("--selftest");testDir=Environment.CurrentDirectory;GitRepo.TestMode=testing;
 try{var app=new Application();app.DispatcherUnhandledException+=(s,e)=>{if(testing){File.WriteAllText("failed.txt",e.Exception.ToString());Environment.Exit(1);}MessageBox.Show(e.Exception.Message,"Slate");e.Handled=true;};var editor=new Slate();if(testing&&!launcherTest)app.Run(editor);else{app.ShutdownMode=ShutdownMode.OnMainWindowClose;app.MainWindow=editor.NewLauncher();app.Run(app.MainWindow);}}
 catch(Exception ex){if(testing)File.WriteAllText("failed.txt",ex.ToString());else MessageBox.Show(ex.Message,"Slate");}
 }

 static T Resource<T>(string name){using(var r=new StreamReader(typeof(Slate).Assembly.GetManifestResourceStream(name)))return Runner.Json().Deserialize<T>(r.ReadToEnd());}
 Dictionary<string,string> icons=Resource<Dictionary<string,string>>("icons");
 State state=new State();
 Project P{get{return state.Projects[state.Index];}}
 string data=Path.Combine(testing?Path.Combine(testDir,"test-native-data"):Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SlateNative"),"workspace.json");
 StackPanel tree=new StackPanel(),tabs=Row(),settings=new StackPanel();
 DockPanel root=new DockPanel(),body=new DockPanel(),center=new DockPanel();
 Border side,right,console,editor;
 TextEditor code=new TextEditor();
 TextBlock status=Txt("",12),heading=Txt("Explorer",16,true);
 TextBox filter,query;
 Button[] nav=new Button[3],pages=new Button[3];
 List<string>[] lists={new List<string>(),new List<string>(),new List<string>()};
 HashSet<string> collapsed=new HashSet<string>{"assets","tests"};
 Dictionary<string,TextDocument> docs=new Dictionary<string,TextDocument>();
 DispatcherTimer autosave=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(550)};
 bool switching,expanded;
 int mode,page;
 static StackPanel Row(){return new StackPanel{Orientation=Orientation.Horizontal};}
 static TextBlock Txt(string t,double size=14,bool bold=false){return new TextBlock{Text=t,Foreground=B(Ink),FontSize=size,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};}
 static T Put<T>(Panel p,T e,Dock d=Dock.Left,double gap=0) where T:FrameworkElement{
 DockPanel.SetDock(e,d);p.Children.Add(e);if(gap>0)e.Margin=new Thickness(0,0,gap,0);return e;}

 void Menu(Panel parent,string name,Dictionary<string,Action> items){
 Button b=null;b=Put(parent,Btn("",name,()=>Popup(b,WithBindings(items)),name=="Tools"?60:48));}
 void HeaderSearch(DockPanel head,Border field,TextBox input,string hint,FrameworkElement outer=null,int duration=SlateTokens.Window,Action clear=null){
  // Keep a single layout slot so opening search never moves the list below it.
  var parent=(Panel)head.Parent;int index=parent.Children.IndexOf(head);
  var slot=new Grid{Height=Math.Max(32,field.Height),Margin=head.Margin};
  DockPanel.SetDock(slot,DockPanel.GetDock(head));head.Margin=new Thickness();
  parent.Children.Remove(head);parent.Children.Insert(index,slot);Put(slot,head);
  var face=outer??field;
  ((Panel)face.Parent).Children.Remove(face);face.Margin=new Thickness();
  var open=Btn("search","",()=>input.Focus(),32,32,Clear,hint);
  DockPanel.SetDock(open,Dock.Right);head.Children.Insert(head.Children[head.Children.Count-1] is Button?head.Children.Count:Math.Max(0,head.Children.Count-1),open);
  if(head.Children[head.Children.Count-1]==open)head.LastChildFill=false;
  var editor=Put(slot,new Grid{HorizontalAlignment=HorizontalAlignment.Right,ClipToBounds=true,MaxWidth=34,Opacity=0,IsHitTestVisible=false});
  field.Width=double.NaN;field.Margin=new Thickness();field.Padding=new Thickness(field.Padding.Left,0,32,0);
  Put(editor,face);
  slot.SizeChanged+=(s,e)=>editor.Width=slot.ActualWidth;
  bool shown=false;
  Action close=()=>{
   input.Clear();Keyboard.ClearFocus();open.Focus();
   if(clear!=null)clear();
  };
  var dismiss=Put(editor,Btn("x","",close,30,30,Clear,"Close search"));
  dismiss.HorizontalAlignment=HorizontalAlignment.Right;dismiss.IsTabStop=false;
  Action<bool> show=visible=>{
   if(shown==visible)return;shown=visible;
   double from=editor.ActualWidth>0?editor.ActualWidth:34;
   editor.BeginAnimation(MaxWidthProperty,null);
   editor.MaxWidth=visible?double.PositiveInfinity:34;
   editor.HorizontalAlignment=HorizontalAlignment.Right;editor.Width=slot.IsLoaded?slot.ActualWidth:double.NaN;
   editor.IsHitTestVisible=visible;head.IsHitTestVisible=!visible;KeyboardNavigation.SetTabNavigation(head,visible?KeyboardNavigationMode.None:KeyboardNavigationMode.Continue);
   Glide(head,OpacityProperty,visible?0:1,SlateTokens.Hover);
   Glide(editor,OpacityProperty,visible?1:0,SlateTokens.Selection);
   if(Motion&&slot.IsLoaded){
    var ease=new System.Windows.Media.Animation.QuadraticEase{EasingMode=System.Windows.Media.Animation.EasingMode.EaseInOut};
    var tween=new System.Windows.Media.Animation.DoubleAnimation(from,visible?Math.Max(34,slot.ActualWidth):34,TimeSpan.FromMilliseconds(duration)){
     EasingFunction=ease,FillBehavior=System.Windows.Media.Animation.FillBehavior.Stop};
    editor.BeginAnimation(MaxWidthProperty,tween);
   }
  };
  input.GotKeyboardFocus+=(s,e)=>show(true);
  editor.IsKeyboardFocusWithinChanged+=(s,e)=>{if(!editor.IsKeyboardFocusWithin&&input.Text.Length==0)show(false);};
  input.TextChanged+=(s,e)=>show(input.Text.Length>0||editor.IsKeyboardFocusWithin);
  input.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){e.Handled=true;close();}};
  if(input.Text.Length>0)show(true);
 }
 void CompactSearch(Border box,TextBox input,string hint){
  box.HorizontalAlignment=HorizontalAlignment.Left;
  box.ClipToBounds=true;box.MaxWidth=34;box.Cursor=Cursors.Hand;box.ToolTip=hint;
  var fill=box.Background;var stroke=box.BorderThickness;
  box.Background=Brushes.Transparent;box.BorderThickness=new Thickness();
  bool expanded=false;
  Action<bool> resize=open=>{
   if(open==expanded)return;
   expanded=open;box.Background=open?fill:Brushes.Transparent;box.BorderThickness=open?stroke:new Thickness();
   double from=box.ActualWidth>0?box.ActualWidth:34;
   var parent=box.Parent as FrameworkElement;
   double to=34;
   if(open){
    to=double.IsNaN(box.Width)?Math.Max(100,Math.Min(440,parent==null||parent.ActualWidth<50?260:parent.ActualWidth)):box.Width;
    box.HorizontalAlignment=double.IsNaN(box.Width)?HorizontalAlignment.Stretch:HorizontalAlignment.Left;
   }else box.HorizontalAlignment=HorizontalAlignment.Left;
   box.Cursor=open?Cursors.IBeam:Cursors.Hand;box.ToolTip=open?null:hint;
   box.BeginAnimation(MaxWidthProperty,null);box.MaxWidth=open?double.PositiveInfinity:34;
   if(Motion&&box.IsLoaded&&Math.Abs(from-to)>1){
    var tween=new System.Windows.Media.Animation.DoubleAnimation(from,to,TimeSpan.FromMilliseconds(SlateTokens.Window)){
     EasingFunction=new System.Windows.Media.Animation.CubicEase{EasingMode=System.Windows.Media.Animation.EasingMode.EaseOut},FillBehavior=System.Windows.Media.Animation.FillBehavior.Stop};
    box.BeginAnimation(MaxWidthProperty,tween);
   }
  };
  box.PreviewMouseLeftButtonDown+=(s,e)=>{
   if(!expanded){e.Handled=true;resize(true);input.Focus();}
   else if(e.GetPosition(box).X<31)input.Focus();
  };
  input.PreviewKeyDown+=(s,e)=>{
   if(e.Key==Key.Escape&&input.Text.Length==0){resize(false);Keyboard.ClearFocus();}
  };
  input.GotKeyboardFocus+=(s,e)=>resize(true);
  input.LostKeyboardFocus+=(s,e)=>resize(input.Text.Length>0);
  input.TextChanged+=(s,e)=>resize(input.IsKeyboardFocused||input.Text.Length>0);
  if(input.Text.Length>0)resize(true);
 }
 TextBox Search(Panel parent,string placeholder,Action change,int width=0,string icon="search",bool inline=false){
 var row=new DockPanel();Put(row,Icon(icon),Dock.Left);var grid=Put(row,new Grid{Margin=new Thickness(8,0,0,0)});
 var hint=Put(grid,Txt(placeholder,13));hint.Foreground=B(Muted);hint.IsHitTestVisible=false;
 var t=Put(grid,new TextBox{BorderThickness=new Thickness(0),Background=Brushes.Transparent,Foreground=B(Ink),CaretBrush=B(Ink),FontSize=13,VerticalContentAlignment=VerticalAlignment.Center});
 TextMenu(t);
 t.TextChanged+=(s,e)=>{hint.Visibility=t.Text==""?Visibility.Visible:Visibility.Hidden;change();};
 System.Windows.Automation.AutomationProperties.SetName(t,placeholder);
 var box=Put(parent,Box(row,7,"Field",8),width==0?Dock.Top:Dock.Left);box.Height=width==0?36:32;if(width>0)box.Width=width;else box.Margin=new Thickness(0,12,0,12);
 if(!inline&&(placeholder.StartsWith("Search")||placeholder.StartsWith("Find")))CompactSearch(box,t,placeholder);
 t.GotKeyboardFocus+=(s,e)=>box.BorderBrush=B("FocusLine");t.LostKeyboardFocus+=(s,e)=>box.BorderBrush=B("FieldLine");return t;
 }
 Slate(){
 InstallFeedback();
 Title="Slate";FontFamily=Sans;Background=B("Canvas");Foreground=B(Ink);UseLayoutRounding=true;
 var area=SystemParameters.WorkArea;Width=Math.Min(1200,area.Width-48);Height=Math.Min(744,area.Height-40);MinWidth=Math.Min(800,area.Width);MinHeight=Math.Min(540,area.Height);
 WindowStartupLocation=WindowStartupLocation.CenterScreen;WindowStyle=WindowStyle.None;
 System.Windows.Shell.WindowChrome.SetWindowChrome(this,new System.Windows.Shell.WindowChrome{CaptionHeight=0,ResizeBorderThickness=new Thickness(5),GlassFrameThickness=new Thickness(0),CornerRadius=new CornerRadius(0),UseAeroCaptionButtons=false});
 ScrollFades.Install(()=>Motion,()=>testing?testModifiers:Keyboard.Modifiers);FrameSetup();WatchFrame(this);
 if(!testing)LoadMinecraft();
 Palette.Attach(state);Palette.Select(state.DarkMode,false);ThemeResources();
 bool firstLaunch=!testing&&state.Projects.Count==0;
 if(state.Projects.Count==0)state.Projects.Add(Starter());
 foreach(var p in state.Projects)Normalize(p);SetupKeys();Remember(state.Recent,P.Identity);Header();Put(root,body);Panels();Editor();EditorMenu();ConsoleView();EditorPanels();ApplyDesign(false);
 autosave.Tick+=async(s,e)=>await SaveEdits();
 Closing+=(s,e)=>{
  if(gitBusy||busy){e.Cancel=true;if(view=="Editor")Sync("Finish the current task before closing.",false);else StatusNote("Finish the current task before closing.");return;}
  FinishResize();if(studio!=null&&!studio.Flush()){e.Cancel=true;return;}
  if(!finishingClose&&Motion&&IsVisible&&WindowState!=WindowState.Minimized){
   e.Cancel=true;
   FrameTransition(this,.945,9,140,()=>{finishingClose=true;try{Close();}finally{finishingClose=false;}});
   return;
  }
  DockWindows();
  if(!testing)Persist();if(launcher!=null)SaveLaunch();
 };
 PreviewKeyDown+=WorkspaceKey;







 SizeChanged+=(s,e)=>Layout();
 Loaded+=(s,e)=>{Open(P.File);Log("Project opened");Check(true);Layout();if(launcher==null)Entrance();if(firstLaunch&&launcher==null)NewProject();
 if(testing&&!launcherTest)MinecraftTest();

};
 }
 void WorkspaceKey(object s,KeyEventArgs e){
 if(launcher!=null&&view!="Editor"){
  if(view=="Pack Studio"&&studio!=null)studio.Shortcut(e);
  return;
 }
 if(gitBusy){e.Handled=true;return;}if(overlay!=null){if(e.Key==Key.Escape){CloseLayer();e.Handled=true;}return;}if(SourceKey(e))return;if(ExtraKey(e)||EditorKey(e)){e.Handled=true;return;}if(e.Key==Key.F5){Run();e.Handled=true;}
 if(Keyboard.Modifiers==ModifierKeys.Control){switch(e.Key){case Key.K:Commands();break;case Key.S:Save();break;case Key.N:NewFile();break;case Key.O:Import(false);break;case Key.B:Build();break;case Key.F:Mode(1);break;default:return;}e.Handled=true;}}
 void Header(){
 var h=new DockPanel();frame=Put(root,Box(h,0),Dock.Top);frame.Height=46;frame.Background=B(Paper);frame.Padding=new Thickness(12,0,6,0);frame.Margin=new Thickness(0,0,0,8);
 SetupBrand(h);
 Put(h,Btn("x","",Close,40,32,Clear,"Close"),Dock.Right);
 var maximize=Put(h,Btn("square","",Maximize,40,32,Clear,"Maximize"),Dock.Right);
 StateChanged+=(s,e)=>{bool full=WindowState==WindowState.Maximized;ChangeGlyph(maximize,full?"restoreWindow":"square",16,full?"Restore window":"Maximize");};
 Put(h,Btn("minus","",()=>MinimizeFrame(this),40,32,Clear,"Minimize"),Dock.Right);
 Menu(h,"File",new Dictionary<string,Action>{{"New file    Ctrl+N",NewFile},{"Reopen closed tab",Reopen},{"Recent projects",RecentProjects},{"New folder",()=>NewAt("",true)},{"New module",()=>NewModule()},{"Trash",TrashView},{"New project",NewProject},{"Minecraft launcher",ShowLauncher},{"Resource pack maker",OpenMaker},{"Project tools",()=>ChoosePlatform(false)},{"Open files    Ctrl+O",()=>Import(false)},{"Open Git repository",()=>ChooseGit(false)},{"Open folder",()=>Import(true)},{"Save revision    Ctrl+S",Save},{"Export file",Export},{"Export project ZIP",ExportProject}});
 Menu(h,"Edit",new Dictionary<string,Action>{{"Undo",()=>code.Undo()},{"Redo",()=>code.Redo()},{"Select all",()=>code.SelectAll()},{"Search project    Ctrl+F",()=>Mode(1)},{"Find in project    Ctrl+Shift+F",FindAcross},{"Find and replace    Ctrl+H",ShowFind},{"Go to line    Ctrl+G",GoLine},{"Go to definition    F12",GoDefinition},{"Toggle comment    Ctrl+/",ToggleComment},{"Suggest    Ctrl+Space",SuggestManual},{"Format document",FormatDocument}});
 Menu(h,"View",new Dictionary<string,Action>{{"Source control    Ctrl+Shift+G",GitView},{"Command menu    Ctrl+K",Commands},{"Customize appearance",Customize},{"Preferences",Preferences},{"Toggle dark mode",ToggleTheme},{"Split editor",()=>Split(P.File)},{"Close split",EndSplit},{"Zen mode",Zen},{"Workspace layouts",LayoutMenu},{"Keyboard shortcuts",ShortcutSettings},{"Explorer",()=>Mode(0)},{"Project",ToggleRight},{"Saved revisions",()=>Mode(2)},{"Script library    Ctrl+L",()=>Library()},{"Fold all",()=>FoldAll(true)},{"Unfold all",()=>FoldAll(false)},{"Expand or restore output",Expand}});
 Menu(h,"Tools",new Dictionary<string,Action>{{"Project tools",()=>ChoosePlatform(false)},{"Run file    F5",Run},{"Run entry    Ctrl+Enter",RunEntry},{"Build    Ctrl+B",Build}});
 Menu(h,"Help",new Dictionary<string,Action>{{"API guide",()=>Library(3)},{"Keyboard shortcuts",ShortcutGuide},{"About Slate",()=>NoticeDialog("Slate for Windows  •  "+ModProject.Title(P.Platform)+"\n\n"+"F5 checks project metadata. Ctrl+B exports your project."+"\n\nImports are local copies. Use Export to write changes to disk.","Slate")}});
 PanelsButton(h,()=>editorMenuPanels);
 HeaderDetails(h);
 }
 Button launcherMax;
 readonly HashSet<Window> leavingWindows=new HashSet<Window>();
 bool finishingClose;
 void FrameTransition(Window window,double zoom,double drop,int ms,Action after=null){
  var body=window.Content as FrameworkElement;
  if(body==null||!Motion||!window.IsVisible){
   if(after!=null)after();
   return;
  }
  bool leaving=after!=null;
  if(leaving&&!leavingWindows.Add(window))return;
  var scale=new ScaleTransform();var shift=new TranslateTransform();
  var group=new TransformGroup();group.Children.Add(scale);group.Children.Add(shift);
  body.RenderTransformOrigin=new Point(.5,.5);body.RenderTransform=group;
  Func<double,double,System.Windows.Media.Animation.DoubleAnimation> tween=(a,b)=>
   new System.Windows.Media.Animation.DoubleAnimation(leaving?b:a,leaving?a:b,TimeSpan.FromMilliseconds(ms)){
    EasingFunction=new System.Windows.Media.Animation.CubicEase{EasingMode=leaving?System.Windows.Media.Animation.EasingMode.EaseIn:System.Windows.Media.Animation.EasingMode.EaseOut}};
  scale.BeginAnimation(ScaleTransform.ScaleXProperty,tween(zoom,1));
  scale.BeginAnimation(ScaleTransform.ScaleYProperty,tween(zoom,1));
  shift.BeginAnimation(TranslateTransform.YProperty,tween(drop,0));
  var fade=tween(leaving?0:.62,1);
  fade.Completed+=(s,e)=>{
   if(leaving)leavingWindows.Remove(window);
   if(body.RenderTransform!=group)return;
   body.BeginAnimation(OpacityProperty,null);body.RenderTransform=Transform.Identity;
   if(leaving&&window.IsVisible)after();
  };
  body.BeginAnimation(OpacityProperty,fade);
 }
 void MinimizeFrame(Window window){
  FrameTransition(window,.78,Math.Min(window.ActualHeight*.25,165),165,()=>window.WindowState=WindowState.Minimized);
 }
 void WatchFrame(Window window){
  var previous=window.WindowState;
  window.StateChanged+=(s,e)=>{
   var before=previous;previous=window.WindowState;
   if(window==this&&launcherMax!=null){
    bool full=previous==WindowState.Maximized;
    ChangeGlyph(launcherMax,full?"restoreWindow":"square",14,full?"Restore window":"Maximize");
   }
   if(previous==WindowState.Minimized||leavingWindows.Contains(window))return;
   if(before==WindowState.Minimized)FrameTransition(window,.78,Math.Min(window.ActualHeight*.25,165),215);
   else FrameTransition(window,previous==WindowState.Maximized?.92:1.065,0,190);
  };
  window.Closed+=(s,e)=>leavingWindows.Remove(window);
 }
 void Maximize(){WindowState=WindowState==WindowState.Normal?WindowState.Maximized:WindowState.Normal;}

 void Panels(){
 var rail=new DockPanel{LastChildFill=false};railFrame=Put(body,Box(rail,8),Dock.Left,8);railFrame.Width=54;railFrame.Background=B(Paper);
 Put(rail,Btn("settings","",Preferences,36,36,Clear,"Preferences",0,"NavSettings"),Dock.Bottom);
 string[] keys={"explorer","search","history","box"},names={"Explorer","Search","Saved revisions","Project"};
 for(int i=0;i<4;i++){int j=i;var b=Put(rail,Btn(keys[i],"",()=>{if(j==3)ToggleRight();else Mode(j);},36,36,i==0?"NavPick":Clear,names[i],0,new[]{"NavFiles","NavSearch","NavHistory","NavProject"}[i]),Dock.Top);b.Margin=new Thickness(0,0,0,10);if(i<3)nav[i]=b;}
 var source=sourceButton=Put(rail,Btn("git-branch","",ToggleSource,36,36,Clear,"Source control (Ctrl+Shift+G)",0,"NavGit"),Dock.Top);
 rail.Children.Remove(source);rail.Children.Insert(3,source);source.Margin=new Thickness(0,0,0,10);
 guideButton=Put(rail,Btn("book","",()=>Library(),36,36,Clear,"Project guide (Ctrl+L)",0,"NavLibrary"),Dock.Top);
 var explorer=new DockPanel();side=Put(body,Box(explorer),Dock.Left);leftGrip=Divider(body,Dock.Left,"Explorer");side.Width=216;side.Padding=new Thickness(9,10,9,10);heading.Margin=new Thickness(4,0,0,0);
 var top=Put(explorer,new DockPanel{Height=36},Dock.Top);
 Put(top,Btn("refresh-cw","",()=>{Tree();Check(true);Reveal(tree,0,4);},32,32,Clear,"Refresh and check"),Dock.Right);
 Put(top,Btn("plus","",NewFile,32,32,Clear,"New file"),Dock.Right);Put(top,heading);
 ExplorerFilter(explorer,top);
 TrashDock(explorer);var browse=Put(explorer,new ScrollViewer{Content=tree,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden});Bind(browse,()=>ItemMenu("",true));
 right=Put(body,Box(new ScrollViewer{Content=settings,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden}),Dock.Right);right.Width=292;right.Padding=new Thickness(16,12,16,12);
 gitDock=Put(body,Box(null,12),Dock.Right);gitDock.Width=314;gitDock.Visibility=Visibility.Collapsed;
 rightGrip=Divider(body,Dock.Right,"side panel");
 Put(body,center);
 }
 bool hideRight,hideSide,showRightSmall;
 Border leftGrip,rightGrip,bottomGrip;
 int Gap{get{return Palette.Size("PanelGap");}}
 double PaneBudget(){return ActualWidth-70-Gap-382;}
 double ClampSize(double n,double min,double max){return Math.Max(min,Math.Min(max,n));}
 void SizePanes(){
  bool l=!Detached("Explorer")&&side.Visibility==Visibility.Visible,r=sourceOpen&&!Detached("Source control")||!Detached("Project")&&right.Visibility==Visibility.Visible;
  leftGrip.Visibility=l?Visibility.Visible:Visibility.Collapsed;
  rightGrip.Visibility=r?Visibility.Visible:Visibility.Collapsed;


  bottomGrip.Visibility=Detached("Console")||Detached("Editor")||expanded||hideConsole||zen?Visibility.Collapsed:Visibility.Visible;
  double available=PaneBudget()-(l?Gap:0)-(r?Gap:0);
  double w=sourceOpen?state.SourceWidth:state.ProjectWidth;
  double rw=ClampSize(w>0?w:sourceOpen?314:292,sourceOpen?310:282,available-(l?182:0));
  (sourceOpen&&!Detached("Source control")?gitDock:right).Width=rw;
  side.Width=ClampSize(state.ExplorerWidth>0?state.ExplorerWidth:216,182,available-(r?rw:0));
  double h=state.OutputHeight>0?state.OutputHeight:ClampSize(ActualHeight*.26,144,256);
  console.Height=expanded?Math.Max(0,ActualHeight-62-Gap):ClampSize(h,112,ActualHeight-292-Gap);
  if(Detached("Editor")||expanded)console.Height=Math.Max(0,center.ActualHeight>0?center.ActualHeight:ActualHeight-62-Gap);
  if(editorMenuPanels!=null)editorMenuPanels.Fit();
 }
 void ResizePane(Dock edge,double size,bool reset){
  if(edge==Dock.Bottom)state.OutputHeight=reset?0:ClampSize(size,112,ActualHeight-292-Gap);
  else if(edge==Dock.Left)state.ExplorerWidth=reset?0:ClampSize(size,182,PaneBudget()-Gap-(rightGrip.Visibility==Visibility.Visible?Gap+(sourceOpen?gitDock:right).Width:0));
  else{
   double value=reset?0:ClampSize(size,sourceOpen?310:282,PaneBudget()-Gap-(side.Visibility==Visibility.Visible?Gap+side.Width:0));
   if(sourceOpen)state.SourceWidth=value;else state.ProjectWidth=value;
  }
  SizePanes();
 }
 Border Divider(DockPanel host,Dock edge,string name){
  return PaneGrip(host,edge,name,()=>edge==Dock.Bottom?console.Height:edge==Dock.Left?side.Width:(sourceOpen?gitDock:right).Width,
   (n,reset)=>ResizePane(edge,n,reset),Persist,()=>EditorStops(edge));
 }
 Border PaneGrip(DockPanel host,Dock edge,string name,Func<double> read,Action<double,bool> resize,Action commit,Func<Stops> stops,FrameworkElement dragSpace=null){
  bool horizontal=edge==Dock.Bottom||edge==Dock.Top;
  var grip=Put(host,new Border{Background=Brushes.Transparent,Cursor=horizontal?Cursors.SizeNS:Cursors.SizeWE,
   ToolTip="Drag to snap "+name+" • Double-click to reset"},edge);
  if(horizontal)grip.Height=Gap;else grip.Width=Gap;
  var line=new Border{Background=B(Muted),CornerRadius=new CornerRadius(1),Opacity=0,
   Width=horizontal?44:2,Height=horizontal?2:44,IsHitTestVisible=false};
  grip.Child=line;
  grip.MouseEnter+=(s,e)=>Glide(line,OpacityProperty,1,SlateTokens.Hover);
  grip.MouseLeave+=(s,e)=>{if(!grip.IsMouseCaptured)Glide(line,OpacityProperty,0,SlateTokens.Hover);};
  AttachSnap(grip,dragSpace??host,edge,read,stops,resize,commit);
  return grip;
 }
 void Layout(){
 bool narrow=ActualWidth<1060;
 gitDock.Visibility=sourceOpen?Visibility.Visible:Visibility.Collapsed;
 sourceButton.Background=B(sourceOpen?"NavPick":Clear);
 right.Visibility=splitHide||sourceOpen&&!Detached("Source control")||hideRight||narrow&&!showRightSmall?Visibility.Collapsed:Visibility.Visible;
 side.Visibility=hideSide||wideReview||narrow&&(sourceOpen&&!Detached("Source control")||!Detached("Project")&&right.Visibility==Visibility.Visible)?Visibility.Collapsed:Visibility.Visible;
 for(int j=0;j<3;j++)nav[j].Background=Surface(j==mode&&side.Visibility==Visibility.Visible?"NavPick":Clear);
 ApplyZen();editHost.Visibility=expanded?Visibility.Collapsed:Visibility.Visible;SizePanes();if(zen)bottomGrip.Visibility=Visibility.Collapsed;
 }
 void ToggleRight(){zen=false;if(splitHide){splitHide=false;hideRight=false;showRightSmall=true;Layout();return;}if(sourceOpen){HideSource();hideRight=false;showRightSmall=true;Layout();return;}hideRight=right.Visibility==Visibility.Visible;showRightSmall=!hideRight&&ActualWidth<1060;Layout();if(!hideRight)Reveal(right,14,0);}
 void Mode(int m){zen=false;
 if(sourceOpen&&(ActualWidth<1060||wideReview))HideSource();
 hideSide=mode==m&&side.IsVisible&&m!=1;showRightSmall=false;Layout();if(!hideSide)Reveal(side,-8,0);
 mode=m;typeFilter.Visibility=m==2?Visibility.Collapsed:Visibility.Visible;heading.Text=new[]{"Explorer","Search","Revisions"}[m];filter.Text="";
 for(int j=0;j<3;j++)nav[j].Background=Surface(j==mode&&side.IsVisible?"NavPick":Clear);
 Tree();if(m==1)filter.Focus();
 }
 void Tree(){
 IndexExplorer();tree.Children.Clear();string q=filter.Text;
 if(mode==2){
 foreach(var r in P.Revisions.Where(r=>Contains(r.Name,q))){
 var row=Put(tree,Btn("history",r.Stamp+"   "+Path.GetFileName(r.Name),()=>{if(Confirm("Restore "+r.Name+"?")){P.Files[r.Name]=r.Text;docs.Remove(r.Name);Open(r.Name);Persist();}},double.NaN,32,Clear,r.Name));FadeClip.Wrap(row,r.Name);}
 if(tree.Children.Count==0)Put(tree,Txt("No saved revisions",13));return;}
 var files=P.Files.Keys.Where(n=>(fileGroup==0||GroupOf(n)==fileGroup)&&(Contains(n,q)||(mode==1&&Contains(P.Files[n],q)))).ToList();
 if((q!=""||fileGroup!=0)&&files.Count==0){Put(tree,Word("No matching files",Muted));return;}Branch("",files,0);
 }
 static bool Contains(string s,string q){return s.IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0;}
 const int DisclosureSize=12,DisclosureGap=5;
 static int TreeIndent{get{return Palette.Size("IndentSize");}}
 static int TreeIconSize{get{return Palette.Size("TreeSize");}}
 static int TreeHeight{get{return Palette.Size("RowHeight");}}
 void Branch(string path,List<string> files,int depth){
 bool open=fileGroup!=0||filter.Text!=""||!collapsed.Contains(path);
 var b=Put(tree,Btn("","",()=>{bool opened=!collapsed.Add(path);if(opened)collapsed.Remove(path);Tree();if(opened){int index=0;foreach(Button child in tree.Children){string file=child.ToolTip as string;if(file!=null&&file.StartsWith(path==""?"":path+"/")){Reveal(child,-6,0,Math.Min(85,index++*16),SlateTokens.Selection);if(index>16)break;}}}},double.NaN,TreeHeight));
 b.Padding=new Thickness(0);var row=(StackPanel)b.Content;Put(row,Icon(open?"chevron-down":"chevron-right",DisclosureSize,"Disclosure"),Dock.Left,DisclosureGap);Put(row,Icon(open?"folder-open":"folder",TreeIconSize,ItemColor(path,true,true,open)),Dock.Left,8);var label=Put(row,Txt(path==""?P.Name.ToUpperInvariant():Path.GetFileName(path),path==""?12:13,true));label.Foreground=B(ItemColor(path,true,false));
 FadeClip.Wrap(b,path==""?P.Name:path);b.Margin=new Thickness(3+depth*TreeIndent,0,0,0);
 ItemBindings(b,path,true);if(!open)return;
 var prefix=path==""?"":path+"/";
 var local=files.Where(n=>n.StartsWith(prefix,StringComparison.Ordinal)).Select(n=>n.Substring(prefix.Length)).ToList();
 var dirs=local.Where(n=>n.Contains("/")).Select(n=>n.Split('/')[0]).Distinct().ToList();
 if(fileGroup==0&&filter.Text=="")foreach(var d in P.Folders.Where(dir=>ParentPath(dir)==path).Select(Path.GetFileName))if(!dirs.Contains(d))dirs.Add(d);
 foreach(var d in dirs)Branch(prefix+d,files,depth+1);
 foreach(var n in local.Where(n=>!n.Contains("/"))){
 string file=prefix+n;
 var f=Put(tree,Btn(FileGlyph(file),n,()=>{Open(file);if(mode==1&&filter.Text!=""){int pos=code.Text.IndexOf(filter.Text,StringComparison.OrdinalIgnoreCase);if(pos>=0){code.Select(pos,filter.Text.Length);code.ScrollToLine(code.Document.GetLineByOffset(pos).LineNumber);}}},double.NaN,TreeHeight,Clear,file,TreeIconSize,ItemColor(file,false,true)));
 fileRows[file]=f;ItemBindings(f,file,false);ExplorerItem(f,file,depth+1,P.File==file);
 }}
 void Editor(){
 console=Put(center,Box(null),Dock.Bottom);bottomGrip=Divider(center,Dock.Bottom,"output");
 editHost=Put(center,new Grid());
 var ed=new DockPanel();editor=Put(editHost,Box(ed));editor.Background=B(Night);editor.BorderBrush=B("EditorLine");editor.Padding=new Thickness(16,12,16,16);
 tabShelf=Put(ed,new ScrollViewer{Content=tabs,HorizontalScrollBarVisibility=ScrollBarVisibility.Hidden,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled},Dock.Top);
 InstallFind(ed);
 var bottom=Put(ed,new DockPanel(),Dock.Bottom);footerShelf=bottom;bottom.Margin=new Thickness(0,12,0,0);
 Put(bottom,Btn("folder-open","",()=>Import(false),36,36,Raised,"Open files",0,"ToolOpen"),Dock.Left,8);
 saveButton=Put(bottom,Btn("save","",Save,36,36,Raised,"Save revision",0,"ToolSave"),Dock.Left,8);
 Put(bottom,Btn("eraser","",()=>{if(P.File!=""&&Confirm("Clear this file?"))code.Document.Remove(0,code.Document.TextLength);},36,36,Raised,"Clear editor",0,"ToolClear"),Dock.Left,8);
 runButton=Put(bottom,Btn("play","Run",Run,88,36,Accent,"Run file (F5)"),Dock.Left,8);
 editor.SizeChanged+=(s,e)=>{if(e.PreviousSize.Width==0||(e.PreviousSize.Width<444)!=(e.NewSize.Width<444))Status();};
 status.FontFamily=Mono;status.Foreground=B("StatusText");status.HorizontalAlignment=HorizontalAlignment.Right;Put(bottom,status);
 topRule=Put(ed,Rule(),Dock.Top);topRule.Margin=new Thickness(0,9,0,0);bottomRule=Put(ed,Rule(),Dock.Bottom);bottomRule.Margin=new Thickness(0,10,0,0);
 PreparePanes(ed);code.FontFamily=Mono;code.FontSize=state.Size;code.Background=B(Night);code.Foreground=B("PlainCode");code.LineNumbersForeground=B("Gutter");code.ShowLineNumbers=true;SetWrap(state.Wrap);code.VerticalScrollBarVisibility=ScrollBarVisibility.Hidden;
 ((FrameworkElement)code.TextArea.LeftMargins[0]).Margin=new Thickness(8,0,20,0);code.TextArea.LeftMargins[1].Visibility=Visibility.Collapsed;
 code.TextArea.SelectionBrush=B("Selection");code.TextArea.Caret.CaretBrush=B("Caret");code.Options.HighlightCurrentLine=true;code.TextArea.TextView.CurrentLineBackground=B("CurrentLine");code.TextArea.TextView.CurrentLineBorder=new Pen(B("CurrentLine"),1);
 code.TextArea.TextView.LineTransformers.Add(new Colorizer(()=>P.File));code.TextArea.Caret.PositionChanged+=(s,e)=>Status();
 InstallHints();code.TextChanged+=(s,e)=>{if(switching||P.File=="")return;editTicket++;P.Files[P.File]=code.Text;QueueDock();Sync("Editing",false);autosave.Stop();autosave.Start();};
 }
 void Status(){status.Text=P.File==""?"Open a file":String.Format(editor.ActualWidth>0&&editor.ActualWidth<444?"{0}:{1}  ·  {2}":"Ln {0}, Col {1}   •   {2}",code.TextArea.Caret.Line,code.TextArea.Caret.Column,Language(P.File));}
 void Open(string n){
 if(sourceOpen){if(gitProject!=P)HideSource();else HideReview();}
 ClearExtra();
 if(splitName!=null&&(splitOwner!=P||n==""||!P.Tabs.Contains(splitName)||!docs.ContainsKey(splitName)||!P.Files.ContainsKey(splitName)))EndSplit();
 double restoreScroll=-1,oldScroll=code.VerticalOffset;int restoreCaret=0,oldCaret=code.CaretOffset;
 if(splitName!=null&&n==splitName&&P.File!=n&&P.Tabs.Contains(P.File)&&docs.ContainsKey(P.File)){
  restoreScroll=second.VerticalOffset;restoreCaret=second.CaretOffset;
  splitName=P.File;rightActive=!rightActive;
 }
 bool changed=P.File!=n;bool same=!changed&&docs.ContainsKey(n)&&code.Document==docs[n];switching=true;P.File=n;
 if(n!=""&&!P.Tabs.Contains(n))P.Tabs.Add(n);
 if(n!=""&&!docs.ContainsKey(n))docs[n]=new TextDocument(P.Files[n]);
 if(!same){PrepareFile();code.Document=n==""?new TextDocument():docs[n];code.IsReadOnly=n=="";code.ScrollToHome();
 code.CaretOffset=code.Document.GetLineByNumber(code.Document.LineCount>16?1:code.Document.LineCount).Offset;LoadFolds();}
 tabs.Children.Clear();
 foreach(var name in P.Tabs)TabButton(name,n);
 Put(tabs,Btn("plus","",NewFile,36,36,Raised,"New file"));switching=false;
 Crumbs();if(restoreScroll>=0){second.CaretOffset=Math.Min(oldCaret,second.Document.TextLength);second.ScrollToVerticalOffset(oldScroll);code.CaretOffset=Math.Min(restoreCaret,code.Text.Length);code.ScrollToVerticalOffset(restoreScroll);}
 HighlightFile();if(renderedProject!=P||renderedCount!=P.Files.Count)Settings();Status();if(expanded)Expand();code.Focus();if(changed)Reveal(code,0,4,0,SlateTokens.Selection,.56);
 }
 Button expandButton;
 TextBlock errorCount,warningCount;
 const string WarningInk="Warning";
 Project issueProject;
 string[] runWarnings=new string[0],runErrors=new string[0];
 void SetReports(string[] result){
  issueProject=P;
  runWarnings=result.Length>3?result[3].Split(new[]{'\n'},StringSplitOptions.RemoveEmptyEntries):new string[0];
  runErrors=result.Length>4?result[4].Split(new[]{'\n'},StringSplitOptions.RemoveEmptyEntries):new string[0];
  RefreshCounts();
 }
 IEnumerable<string> Messages(){
  if(page!=1)return lists[page];
  return lists[1].Concat(runErrors).Concat(runWarnings);
 }
 void RefreshCounts(){
  if(issueProject!=P){issueProject=P;runWarnings=runErrors=new string[0];}
  int errors=lists[1].Count+runErrors.Length;
  errorCount.Text=errors.ToString();warningCount.Text=runWarnings.Length.ToString();
  pages[1].Background=B(page==1?"OutputTab":Clear);
 }
 void ConsoleCounts(DockPanel panel){
  console.Padding=new Thickness(12,12,12,5);
  var button=Put(panel,Btn("","",()=>{query.Clear();Page(1);},double.NaN,22,Clear,"Show problems"),Dock.Bottom);
  button.HorizontalAlignment=HorizontalAlignment.Right;
  var row=Row();button.Content=row;
  Put(row,Icon("circle-x",14,Red),Dock.Left,5);
  errorCount=Put(row,Word("0","OutputCount",12),Dock.Left,16);
  Put(row,Icon("triangle-alert",14,WarningInk),Dock.Left,5);
  warningCount=Put(row,Word("0","OutputCount",12),Dock.Left,3);
 }
 void ConsoleView(){
 var panel=new DockPanel();console.Child=panel;var bar=Put(panel,new DockPanel(),Dock.Top);
 string[] names={"Output","Problems","History"},icons={"square-terminal","triangle-alert","history"};
 for(int j=0;j<3;j++){int ix=j;pages[j]=Put(bar,Btn(icons[j],names[j],()=>Page(ix),96,32,j==0?"OutputTab":Clear),Dock.Left,4);}
 expandButton=Put(bar,Btn("expand","",Expand,32,32,Clear,"Expand output"),Dock.Right);
 Put(bar,Btn("trash-2","",()=>{lists[page].Clear();if(page==1)SetReports(new string[0]);ShowLogs();},32,32,Clear,"Clear list"),Dock.Right);
 var searchPanel=new StackPanel();
 query=Search(searchPanel,"Search",ShowLogs,0,"search",true);
 var logSearch=(Border)searchPanel.Children[0];logSearch.Height=32;
 HeaderSearch(bar,logSearch,query,"Search output");
 bar.SizeChanged+=(s,e)=>{
  double w=bar.ActualWidth-32;bool showSearch=w>=460;
  double pageWidth=w<324?Math.Max(36,Math.Floor((w-78)/3)):w<364?76:showSearch&&w<492?90:96;
  if(pages[0].Width!=pageWidth)foreach(var b in pages){b.Width=pageWidth;var labels=((StackPanel)b.Content).Children;labels[0].Visibility=pageWidth>=68&&pageWidth<90?Visibility.Collapsed:Visibility.Visible;labels[1].Visibility=pageWidth<68?Visibility.Collapsed:Visibility.Visible;}
 };
 ConsoleCounts(panel);LogPanel(panel);
 }
 void Expand(){if(editorMenuPanels.ToggleWindow("Console"))return;ExpandDocked();}
 void ExpandDocked(){zen=false;hideConsole=false;HideReview();expanded=!expanded;ChangeGlyph(expandButton,expanded?"shrink":"expand",18,expanded?"Restore output":"Expand output");editor.Visibility=expanded?Visibility.Collapsed:Visibility.Visible;DockPanel.SetDock(console,Dock.Bottom);Layout();Reveal(expanded?console:editor,0,6);}
 void Log(string text){var s=DateTime.Now.ToString("HH:mm:ss")+"   "+text;lists[0].Add(s);lists[2].Add(s);ShowLogs();}
 void Page(int i){bool ch=i!=page;page=i;for(int j=0;j<3;j++)pages[j].Background=Surface(i==j?"OutputTab":Clear);ShowLogs();if(ch)Reveal(outputText,0,5,0,SlateTokens.Selection);outputScroll.ScrollToEnd();}
 Project renderedProject;int renderedCount;
 void Settings(){if(sourceOpen&&gitProject==P)QueueDock();renderedProject=P;renderedCount=P.Files.Count;
 settings.Children.Clear();RefreshPlatform();
 var top=Put(settings,new DockPanel{Height=36});
 Put(top,Btn("x","",ToggleRight,32,32,Clear,"Hide project"),Dock.Right);PlatformBadge(top);Put(top,Txt("Project",16,true));
 ProjectArt();
 code.Options.ConvertTabsToSpaces=P.Indent!="Tabs";code.Options.IndentationSize=P.Indent=="2 spaces"?2:4;
 ModSettings();

 }
 class UniformGrid2:System.Windows.Controls.Primitives.UniformGrid{public UniformGrid2(){Columns=2;Rows=1;}}
 void Sub(string name){Put(settings,Rule()).Margin=new Thickness(0,18,0,0);var t=Put(settings,Txt(name,15,true));t.Margin=new Thickness(0,16,0,8);}
 DockPanel LabelRow(string name){var row=Put(settings,new DockPanel{Height=40,LastChildFill=false});Put(row,Word(name,"Label"));return row;}
 Button Select(Panel parent,string value,string icon,IEnumerable<string> values,Action<string> set,double w){
 Button b=null;
 b=Put(parent,Btn("","",()=>Popup(b,values.Select(n=>new KeyValuePair<string,Action>(n,()=>{set(n);Settings();Persist();}))),w,32,Raised,value),Dock.Right);
 b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.Padding=new Thickness(8,0,8,0);
 var row=new DockPanel();b.Content=row;Put(row,Icon("chevron-down",14),Dock.Right);
 if(icon!="")Put(row,Icon(icon=="file"?FileGlyph(value):icon),Dock.Left,6);Put(row,new FadeClip(Txt(value==""?"Choose file":value,13),value));return b;
 }
 void Toggle(string name,bool v,Action<bool> set){
 SwitchControl(LabelRow(name),name,v,value=>{set(value);Watching();Persist();if(P.Watch)Check(false);});
 }

 void NewFile(){AskPanel("New file in "+P.Name,DefaultPath,CreateFile,"Create",s=>Invalid(P,s.Replace((char)92,(char)47)));}
 void CreateFile(string value){string n=value.Replace('\\','/');
 if(n=="")return;
 if(P.Files.ContainsKey(n)||n.Split('/').Any(part=>part==""||part=="."||part==".."||part.IndexOfAny(Path.GetInvalidFileNameChars())>=0)){NoticeDialog("Choose a valid, unique file name.");return;}
 Parents(P,n);P.Files[n]="";
 collapsed.Clear();filter.Text="";Open(n);Persist();
 }
 void NewProject(){ChoosePlatform(true);}
 void Add(string name,Dictionary<string,string> files,TargetPlatform? selected=null){
 while(state.Projects.Any(p=>p.Name==name))name+=" copy";

 var mode=selected??ModProject.Detect(files);
 string first=ModProject.MainFile(mode,files);
 if(!files.ContainsKey(first))first=files.Keys.FirstOrDefault()??"";
 state.Projects.Add(new Project{Name=name,Platform=mode,Files=files,Entry=first,File=first,Indent=mode==TargetPlatform.Bedrock?"2 spaces":"4 spaces"});Switch(state.Projects.Count-1);
 }
 void Switch(int i){fileGroup=0;docs.Clear();state.Index=i;Normalize(P);Remember(state.Recent,P.Identity);Explorer();CountTrash();Open(P.File);Log("Opened "+P.Name);Check(true);Persist();}
 void Import(bool folder){
 string path="";string[] names;
 if(folder){
 using(var d=new System.Windows.Forms.FolderBrowserDialog{Description="Import a copy of a project’s text files",ShowNewFolderButton=false}){
 if(d.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;path=d.SelectedPath.TrimEnd('\\')+"\\";
 if(Directory.Exists(Path.Combine(path,".git"))||File.Exists(Path.Combine(path,".git"))){bool copy=false;if(Prompt("Open Git project","Git may run filters configured in this folder. Open it as a project only if you trust it.","Open project","git-branch","Import copy",()=>copy=true)){OpenGit(path,false);return;}if(!copy)return;}
 names=Directory.EnumerateFiles(path,"*",SearchOption.AllDirectories).Where(n=>!n.Substring(path.Length).Split((char)92).Contains(".git",StringComparer.OrdinalIgnoreCase)&&GitRepo.Supported(n)&&!Regex.IsMatch(n.Substring(path.Length),@"(^|[\\/])(node_modules|\.gradle|build|\.idea)([\\/]|$)",RegexOptions.IgnoreCase)).Take(1001).ToArray();}}
 else{var d=new Microsoft.Win32.OpenFileDialog{Multiselect=true,Filter="Source and text files|*.md;*.txt;*.json;*.csv;*.java;*.js;*.ts;*.mcfunction;*.gradle;*.kts;*.properties;*.mcmeta;*.lang;*.toml"};if(d.ShowDialog(this)!=true)return;names=d.FileNames;}
 if(names.Length==0||names.Length>1000||names.Sum(n=>new FileInfo(n).Length)>8000000){NoticeDialog("Choose 1–1000 source or text files totaling up to 8 MB.");return;}
 var files=new Dictionary<string,string>();foreach(string n in names)files[folder?n.Substring(path.Length).Replace('\\','/'):Path.GetFileName(n)]=File.ReadAllText(n);
 if(folder)Add(new DirectoryInfo(path).Name,files);
 else{if(files.Keys.Any(P.Files.ContainsKey)&&!Confirm("Replace matching workspace files?"))return;
 if(files.Keys.Any(k=>HasDir(P,k))){NoticeDialog("A folder is already using that name.");return;}foreach(var pair in files){P.Files[pair.Key]=pair.Value;docs.Remove(pair.Key);}Open(files.Keys.First());Persist();Check(true);}
 }
 void Export(){if(P.File=="")return;var d=new Microsoft.Win32.SaveFileDialog{FileName=Path.GetFileName(P.File)};if(d.ShowDialog(this)==true){File.WriteAllText(d.FileName,code.Text);Log("Exported "+P.File);}}
 void Save(){
 if(P.File=="")return;
 if(P.Format&&IsSource(P.File)){
 string s=Regex.Replace(code.Text,@"[ \t]+(?=\r?$)","",RegexOptions.Multiline);
 if(P.Indent!="Tabs")s=Regex.Replace(s,@"^\t+",m=>new string(' ',m.Length*code.Options.IndentationSize),RegexOptions.Multiline);
 if(s!=code.Text){int pos=code.CaretOffset;code.Document.Replace(0,code.Text.Length,s);code.CaretOffset=Math.Min(pos,s.Length);}}
 P.Revisions.Insert(0,new Revision{Name=P.File,Stamp=DateTime.Now.ToString("HH:mm:ss"),Text=code.Text});P.Revisions=P.Revisions.Take(20).ToList();
 Persist();Flash(saveButton,"",true);Log("Saved "+P.File);if(mode==2)Tree();
 }
 static bool IsSource(string name){return GitRepo.Supported(name)&&!Regex.IsMatch(name,@"^(dist|build|out)/");}
 bool Check(bool verbose){
 checkTicket++;lists[1]=ModProject.Check(P);RefreshCounts();if(verbose){Page(0);Log(lists[1].Count==0?(IsJava?"Fabric metadata and JSON checked":"Bedrock manifest and JSON checked"):string.Join("\n",lists[1]));}if(page==1)ShowLogs();return lists[1].Count==0;
 }
}
