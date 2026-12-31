using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.IO;
using System.Threading.Tasks;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Rendering;

class PanePreset {
 public string Name;
 public double Left,Right,Git,Bottom,Ratio;
 public bool HideLeft,HideRight,ShowSmall;
}
partial class State {
 public List<PanePreset> Layouts=new List<PanePreset>();
 public List<string> Recent=new List<string>(),HistoryKeys=new List<string>();
 public Dictionary<string,string> Keys=new Dictionary<string,string>();
}
partial class Slate {
 static void Remember(List<string> list,string key){
  list.Remove(key);list.Insert(0,key);if(list.Count>40)list.RemoveRange(40,list.Count-40);
 }
 Dictionary<Project,List<string>> closedFiles=new Dictionary<Project,List<string>>();
 List<string> ClosedFiles(){
  List<string> names;if(!closedFiles.TryGetValue(P,out names))closedFiles[P]=names=new List<string>();return names;
 }
 void Reopen(){
  var stack=ClosedFiles();
  while(stack.Count>0){
   var n=stack[0];stack.RemoveAt(0);
   if(P.Files.ContainsKey(n)&&!P.Tabs.Contains(n)){Open(n);Persist();return;}
  }
  Notify("No closed tabs in this project");
 }
 void RecentProjects(){
  var menu=new StackPanel();Put(menu,Txt("Recent projects",17,true)).Margin=new Thickness(6,0,0,12);
  var items=Put(menu,new StackPanel());
  foreach(var p in state.Projects.OrderBy(x=>x==P?-1:state.Recent.Contains(x.Identity)?state.Recent.IndexOf(x.Identity):999)){
   var b=Btn(p==P?"check":"folder",p.Name,()=>{CloseLayer();if(p!=P)Switch(state.Projects.IndexOf(p));},double.NaN,38,p==P?Active:Clear);
   b.HorizontalContentAlignment=HorizontalAlignment.Left;b.Padding=new Thickness(12,0,8,0);Put(items,b);
  }
  menu.Children.Remove(items);Put(menu,new ScrollViewer{Content=items,MaxHeight=310,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden});
  Layer(menu,384);
 }
 bool zen,splitHide;
 FrameworkElement tabShelf,footerShelf,topRule,bottomRule;
 Grid pathStrip;Button otherPath;
 void ActivateOther(){
  if(splitName==null)return;
  if(splitName==P.File){
   double vertical=second.VerticalOffset,old=code.VerticalOffset;
   int pos=second.CaretOffset;second.CaretOffset=code.CaretOffset;
   rightActive=!rightActive;Crumbs();code.CaretOffset=pos;
   code.ScrollToVerticalOffset(vertical);second.ScrollToVerticalOffset(old);code.Focus();
  }else Open(splitName);
 }
 void BrowsePath(string folder){
  if(zen)Zen();Explorer();Tree();
  var row=tree.Children.OfType<Button>().FirstOrDefault(x=>x.ToolTip as string==folder);
  if(row!=null)row.BringIntoView();
  var items=P.Files.Keys.Where(x=>ParentPath(x)==folder).OrderBy(x=>x).Select(x=>Act(Path.GetFileName(x),FileGlyph(x),()=>Open(x))).ToList();
  if(items.Count>0)ContextAt(crumbs.TranslatePoint(new Point(0,26),surface),items);
 }
 void Zen(){
  if(!zen){if(sourceOpen)HideSource();if(expanded)Expand();}
  zen=!zen;Layout();code.Focus();if(zen)Notify("Zen mode  ·  Esc to exit");
 }
 void ApplyZen(){
  foreach(var ui in new FrameworkElement[]{frame,tabShelf,footerShelf,topRule,bottomRule})if(ui!=null)ui.Visibility=zen?Visibility.Collapsed:Visibility.Visible;
  railFrame.Visibility=zen||hideRail?Visibility.Collapsed:Visibility.Visible;
  console.Visibility=zen||hideConsole?Visibility.Collapsed:Visibility.Visible;
  if(zen)side.Visibility=right.Visibility=gitDock.Visibility=Visibility.Collapsed;
 }
 void SaveLayout(){
  AskPanel("Save workspace layout","Layout "+(state.Layouts.Count+1),name=>{
   state.Layouts.Add(new PanePreset{Name=name,Left=state.ExplorerWidth,Right=state.ProjectWidth,Git=state.SourceWidth,Bottom=state.OutputHeight,HideLeft=hideSide,HideRight=hideRight,ShowSmall=showRightSmall,Ratio=splitName==null?.5:splitGrid.ColumnDefinitions[0].ActualWidth/Math.Max(1,splitGrid.ActualWidth-6)});
   Persist();Notify("Layout saved");
  },"Save",n=>String.IsNullOrWhiteSpace(n)?"Enter a name":state.Layouts.Any(x=>Eq(n,x.Name))?"Name already used":null);
 }
 void ApplyPreset(PanePreset p){
  zen=false;splitHide=false;if(expanded)Expand();state.ExplorerWidth=p.Left;state.ProjectWidth=p.Right;state.SourceWidth=p.Git;state.OutputHeight=p.Bottom;
  hideSide=p.HideLeft;hideRight=p.HideRight;showRightSmall=p.ShowSmall;
  splitRatio=p.Ratio>0&&p.Ratio<1?p.Ratio:.5;
  if(splitName!=null)SplitWidths();Layout();Persist();
 }
 void LayoutMenu(){
  var panel=new StackPanel();var head=Put(panel,new DockPanel());
  Put(head,Btn("plus","Save layout",()=>{CloseLayer();SaveLayout();},126,34,Raised),Dock.Right);Put(head,Txt("Workspace layouts",16,true));
  Put(panel,Rule()).Margin=new Thickness(0,12,0,8);
  var list=new StackPanel();Put(panel,new ScrollViewer{Content=list,MaxHeight=320,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden});
  foreach(var preset in new[]{new PanePreset{Name="Default"}}.Concat(state.Layouts)){
   var row=Put(list,new DockPanel());
   if(state.Layouts.Contains(preset))Put(row,Btn("trash-2","",()=>{state.Layouts.Remove(preset);Persist();LayoutMenu();},34,36,Clear,"Remove layout"),Dock.Right);
   var b=Put(row,Btn("panel-right",preset.Name,()=>{CloseLayer();ApplyPreset(preset);},double.NaN,38));b.HorizontalContentAlignment=HorizontalAlignment.Left;
  }
  Layer(panel,426);
 }
 Grid splitGrid;TextEditor second;Border seam;StackPanel crumbs;Button splitClose;
 string splitName;Project splitOwner;bool rightActive;double splitRatio=.5;
 void PreparePanes(DockPanel panel){
  pathStrip=Put(panel,new Grid{Height=29},Dock.Top);
  pathStrip.ColumnDefinitions.Add(new ColumnDefinition());
  pathStrip.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(6)});
  pathStrip.ColumnDefinitions.Add(new ColumnDefinition());
  var head=Put(pathStrip,new DockPanel());
  otherPath=Put(pathStrip,Btn("","",ActivateOther,double.NaN,26,Clear,"Focus other editor"));
  otherPath.HorizontalContentAlignment=HorizontalAlignment.Left;otherPath.Padding=new Thickness(8,0,0,0);
  splitClose=Put(head,Btn("x","",EndSplit,24,24,Clear,"Close split"),Dock.Right);
  crumbs=Row();Put(head,new ScrollViewer{Content=crumbs,HorizontalScrollBarVisibility=ScrollBarVisibility.Hidden,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled});
  splitGrid=Put(panel,new Grid());
  splitGrid.ColumnDefinitions.Add(new ColumnDefinition());
  splitGrid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(0)});
  splitGrid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(0)});
  Put(splitGrid,code);code.Margin=new Thickness(0,3,0,0);
  second=Put(splitGrid,new TextEditor{ShowLineNumbers=true,IsReadOnly=true,Background=B(Night),Foreground=B("PlainCode"),LineNumbersForeground=B("Gutter"),Margin=code.Margin,Visibility=Visibility.Collapsed,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,HorizontalScrollBarVisibility=ScrollBarVisibility.Hidden});
  ((FrameworkElement)second.TextArea.LeftMargins[0]).Margin=new Thickness(8,0,20,0);second.TextArea.LeftMargins[1].Visibility=Visibility.Collapsed;
  second.TextArea.TextView.LineTransformers.Add(new Colorizer(()=>splitName));
  second.PreviewMouseDown+=(s,e)=>{
   if(splitName==null)return;
   var pt=second.GetPositionFromPoint(e.GetPosition(second));
   ActivateOther();if(pt.HasValue)code.CaretOffset=code.Document.GetOffset(pt.Value.Location);
   e.Handled=true;
  };
  second.GotKeyboardFocus+=(s,e)=>{if(splitName!=null&&!switching)ActivateOther();};
  seam=Put(splitGrid,new Border{Width=6,Cursor=Cursors.SizeWE,Background=Brushes.Transparent,Visibility=Visibility.Collapsed,ToolTip="Drag to snap editors • Double-click for equal widths",
   Child=new Border{Width=1,Background=B("Rule"),IsHitTestVisible=false}});
  Grid.SetColumn(seam,1);
  Func<double> space=()=>Math.Max(260,splitGrid.ActualWidth-6);
  AttachSnap(seam,splitGrid,Dock.Left,()=>splitGrid.ColumnDefinitions[0].ActualWidth,
   ()=>new Stops(130,space()/2,space()-130,space()/10),
   (n,reset)=>{splitRatio=reset?.5:ClampSize(n/space(),0,1);SplitWidths();},()=>{});
  splitGrid.SizeChanged+=(s,e)=>{if(splitName!=null)SyncPathWidths();};
  code.SizeChanged+=(s,e)=>{if(splitName!=null)SyncPathWidths();};
  splitGrid.AllowDrop=true;
  splitGrid.PreviewDragOver+=(s,e)=>{if(e.Data.GetDataPresent(typeof(FileDrag))){e.Effects=DragDropEffects.Move;e.Handled=true;}};
  splitGrid.PreviewDrop+=(s,e)=>{var d=e.Data.GetData(typeof(FileDrag)) as FileDrag;if(d!=null){e.Handled=true;if(!d.Folder)Split(d.Name);}};
  MultiSetup();
 }
 void SyncPathWidths(){
  var c=pathStrip.ColumnDefinitions;
  c[0].Width=splitName==null?new GridLength(1,GridUnitType.Star):new GridLength(splitGrid.ColumnDefinitions[0].ActualWidth);
  c[1].Width=new GridLength(splitName==null?0:6);
  c[2].Width=splitName==null?new GridLength(0):new GridLength(1,GridUnitType.Star);
 }
 void SplitWidths(){
  var c=splitGrid.ColumnDefinitions;
  c[0].MinWidth=c[2].MinWidth=splitName==null?0:130;
  c[0].Width=new GridLength(splitName==null?1:splitRatio,GridUnitType.Star);
  c[1].Width=new GridLength(splitName==null?0:6);
  c[2].Width=splitName==null?new GridLength(0):new GridLength(1-splitRatio,GridUnitType.Star);
 }
 void EndSplit(){
  FinishResize();
  splitName=null;splitOwner=null;rightActive=false;second.Document=null;splitHide=false;SplitWidths();Crumbs();Layout();code.Focus();
 }
 void Split(string n){
  if(n==""||!P.Files.ContainsKey(n))return;
  if(P.File=="")Open(n);
  if(!P.Tabs.Contains(n))P.Tabs.Add(n);
  if(!docs.ContainsKey(n))docs[n]=new TextDocument(P.Files[n]);
  if(splitName==null&&right.Visibility==Visibility.Visible&&editor.ActualWidth<740)splitHide=true;
  splitOwner=P;splitName=n;rightActive=false;SplitWidths();Layout();Open(P.File);
 }
 void Crumbs(){
  crumbs.Children.Clear();SyncPathWidths();
  Grid.SetColumn((UIElement)pathStrip.Children[0],rightActive?2:0);Grid.SetColumn(otherPath,rightActive?0:2);
  otherPath.Visibility=splitName==null?Visibility.Collapsed:Visibility.Visible;
  Grid.SetColumn(code,rightActive?2:0);Grid.SetColumn(second,rightActive?0:2);
  second.Visibility=seam.Visibility=splitClose.Visibility=splitName==null?Visibility.Collapsed:Visibility.Visible;
  if(splitName!=null){
   if(second.Document!=docs[splitName])second.Document=docs[splitName];second.FontFamily=code.FontFamily;second.FontSize=code.FontSize;second.WordWrap=code.WordWrap;
  }
  if(P.File=="")return;
  Put(crumbs,Icon(FileGlyph(P.File),14,ItemColor(P.File,false,true)),Dock.Left,6);
  string dir="";
  foreach(string part in P.File.Split('/')){
   string path=dir+part;dir=path+"/";
   if(path==P.File){Put(crumbs,Word(part,"CrumbText",12));break;}
   var b=Put(crumbs,Btn("",part,()=>BrowsePath(path),double.NaN,24,Clear,path));
   ((TextBlock)((StackPanel)b.Content).Children[0]).FontSize=12;
   Put(crumbs,Icon("chevron-right",12,Muted),Dock.Left,4);
  }
  if(splitName!=null){
   var line=Row();Put(line,Icon(FileGlyph(splitName),14,ItemColor(splitName,false,true)),Dock.Left,6);Put(line,Word(splitName.Replace("/","  ›  "),Muted,12));otherPath.Content=new FadeClip(line,splitName);
  }
 }
 class FileDrag { public string Name;public bool Folder,Tab; }
 void DragItem(FrameworkElement el,string path,bool folder,bool tab){
  Point? down=null;
  el.PreviewMouseLeftButtonDown+=(s,e)=>down=e.GetPosition(surface);
  el.PreviewMouseLeftButtonUp+=(s,e)=>down=null;
  el.PreviewMouseMove+=(s,e)=>{
   if(!down.HasValue||path==""||e.LeftButton!=MouseButtonState.Pressed)return;
   Vector delta=e.GetPosition(surface)-down.Value;
   if(Math.Abs(delta.X)<SystemParameters.MinimumHorizontalDragDistance&&Math.Abs(delta.Y)<SystemParameters.MinimumVerticalDragDistance)return;
   down=null;Mouse.Capture(null);DragDrop.DoDragDrop(el,new FileDrag{Name=path,Folder=folder,Tab=tab},DragDropEffects.Move);
  };
  el.AllowDrop=true;
  el.DragOver+=(s,e)=>{if(e.Data.GetDataPresent(typeof(FileDrag))){e.Effects=DragDropEffects.Move;e.Handled=true;}};
  el.Drop+=(s,e)=>{
   var d=e.Data.GetData(typeof(FileDrag)) as FileDrag;if(d==null)return;e.Handled=true;
   DropFile(d,path,folder,tab);
  };
 }
 void DropFile(FileDrag d,string path,bool folder,bool tab){
   if(tab){if(!d.Folder)MoveTab(d.Name,path);return;}
   if(d.Folder&&Under(path,d.Name))return;
   string dest=Prefix(folder?path:ParentPath(path))+Path.GetFileName(d.Name);
   if(!Eq(d.Name,dest))Relocate(d.Name,dest,d.Folder,false);
 }
 void MoveTab(string name,string target){
  if(target==name||!P.Files.ContainsKey(name))return;
  int i=P.Tabs.IndexOf(target);if(i<0)return;
  P.Tabs.Remove(name);P.Tabs.Insert(Math.Min(i,P.Tabs.Count),name);P.Tabs=P.Tabs.OrderByDescending(p=>P.Pinned.Contains(p)).ToList();Open(name);Persist();
 }
}

partial class Slate {
 class ExtraCarets:IBackgroundRenderer {
  public List<int> Points=new List<int>();
  public KnownLayer Layer{get{return KnownLayer.Caret;}}
  public void Draw(TextView v,DrawingContext d){
   if(Points.Count==0||!v.VisualLinesValid)return;
   foreach(var off in Points){
    if(off<0||off>v.Document.TextLength)continue;
    var loc=v.Document.GetLocation(off);var line=v.GetVisualLine(loc.Line);if(line==null||line.FirstDocumentLine.LineNumber!=loc.Line)continue;
    var pt=v.GetVisualPosition(new TextViewPosition(loc),VisualYPosition.LineTop)-v.ScrollOffset;
    d.DrawRectangle(B("Caret"),null,new Rect(pt.X,pt.Y,2,v.DefaultLineHeight));
   }
  }
 }
 ExtraCarets extra=new ExtraCarets();bool applyingMany;
 void RefreshExtra(){code.TextArea.TextView.InvalidateLayer(KnownLayer.Caret);}
 void ClearExtra(){if(extra.Points.Count==0)return;extra.Points.Clear();RefreshExtra();}
 void MultiSetup(){
  code.TextArea.TextView.BackgroundRenderers.Add(extra);
  code.PreviewMouseLeftButtonDown+=(s,e)=>{
   if(Keyboard.Modifiers!=ModifierKeys.Alt||code.IsReadOnly){ClearExtra();return;}
   var pt=code.GetPositionFromPoint(e.GetPosition(code));if(!pt.HasValue)return;
   e.Handled=true;code.Focus();code.Select(code.CaretOffset,0);HideCompletion();
   int pos=code.Document.GetOffset(pt.Value.Location);
   if(pos!=code.CaretOffset&&!extra.Points.Remove(pos))extra.Points.Add(pos);
   RefreshExtra();
  };
  code.PreviewTextInput+=(s,e)=>{if(extra.Points.Count==0||String.IsNullOrEmpty(e.Text))return;e.Handled=true;Many(e.Text,0);};
  code.TextChanged+=(s,e)=>{if(!applyingMany)ClearExtra();};
 }
 void Many(string text,int erase){
  if(code.IsReadOnly)return;
  var doc=code.Document;var starts=extra.Points.Concat(new[]{code.CaretOffset}).Distinct().OrderBy(x=>x).ToList();
  int primary=starts.IndexOf(code.CaretOffset),shift=0;
  var next=new List<int>();applyingMany=true;
  try{
   using(doc.RunUpdate()){
    foreach(int point in starts){
     int p=point+shift,len=0;
     if(erase<0&&p>0){p--;len=1;if(p>0&&(doc.GetCharAt(p)=='\n'&&doc.GetCharAt(p-1)=='\r'||Char.IsLowSurrogate(doc.GetCharAt(p)))){p--;len++;}}
     if(erase>0&&p<doc.TextLength){len=1;if(p+1<doc.TextLength&&(doc.GetCharAt(p)=='\r'&&doc.GetCharAt(p+1)=='\n'||Char.IsHighSurrogate(doc.GetCharAt(p))))len++;}
     doc.Replace(p,len,text);shift+=text.Length-len;next.Add(p+text.Length);
    }
   }
   code.CaretOffset=next[primary];extra.Points=next.Where(n=>n!=code.CaretOffset).Distinct().ToList();RefreshExtra();
  }finally{applyingMany=false;}
 }
 bool MultiKey(Key k,ModifierKeys mod){
  if(!code.IsKeyboardFocusWithin||extra.Points.Count==0)return false;
  if(k==Key.Escape){ClearExtra();return true;}
  if(k==Key.LeftAlt||k==Key.RightAlt||k==Key.LeftCtrl||k==Key.RightCtrl||k==Key.LeftShift||k==Key.RightShift)return false;
  if(mod==ModifierKeys.Control&&k==Key.V){if(Clipboard.ContainsText())Many(Clipboard.GetText(),0);return true;}
  if(mod==ModifierKeys.None){
   if(k==Key.Back||k==Key.Delete){Many("",k==Key.Back?-1:1);return true;}
   if(k==Key.Enter||k==Key.Tab){Many(k==Key.Enter?"\n":code.Options.ConvertTabsToSpaces?new string(' ',code.Options.IndentationSize):"\t",0);return true;}
  }
  if((mod&ModifierKeys.Control)!=0||new[]{Key.Up,Key.Down,Key.Left,Key.Right,Key.Home,Key.End,Key.PageUp,Key.PageDown}.Contains(k))ClearExtra();
  return false;
 }
 class Shortcut {
  public string Name,Default;public Action Apply;
  public Shortcut(string name,string gesture,Action action){Name=name;Default=gesture;Apply=action;}
 }
 List<Shortcut> shortcuts;
 void SetupKeys(){
  shortcuts=new List<Shortcut>{
   new Shortcut("Split editor","Ctrl+Oem5",()=>Split(P.File)),
   new Shortcut("Close split","",EndSplit),
   new Shortcut("Reopen closed tab","Ctrl+Shift+T",Reopen),
   new Shortcut("Recent projects","Ctrl+Shift+O",RecentProjects),
   new Shortcut("Zen mode","F11",Zen),
   new Shortcut("Workspace layouts","Ctrl+Alt+L",LayoutMenu),
   new Shortcut("Keyboard shortcuts","Ctrl+Alt+K",ShortcutSettings),
   new Shortcut("Run file","F5",Run),new Shortcut("Run entry","Ctrl+Enter",RunEntry),
   new Shortcut("Build","Ctrl+B",Build),new Shortcut("Save revision","Ctrl+S",Save),
   new Shortcut("New file","Ctrl+N",NewFile),new Shortcut("Open files","Ctrl+O",()=>Import(false)),
   new Shortcut("Close tab","Ctrl+W",()=>{if(P.File!="")CloseTab(P.File);}),
   new Shortcut("Command menu","Ctrl+K",Commands),new Shortcut("Find in project","Ctrl+Shift+F",FindAcross),
   new Shortcut("Find and replace","Ctrl+H",ShowFind),new Shortcut("Go to line","Ctrl+G",GoLine),
   new Shortcut("Go to definition","F12",GoDefinition),new Shortcut("Source control","Ctrl+Shift+G",ToggleSource),
   new Shortcut("Script library","Ctrl+L",()=>Library()),new Shortcut("Search project","Ctrl+F",()=>Mode(1)),
   new Shortcut("Customize appearance","Ctrl+Alt+T",Customize),new Shortcut("Preferences","",Preferences),new Shortcut("Toggle dark mode","",ToggleTheme)
  };
 }
 string BindingFor(Shortcut s){string value;return state.Keys.TryGetValue(s.Name,out value)?value:s.Default;}
 string KeyLabel(string value){return value.Replace("Oem5","\\").Replace("OemPipe","\\");}
 static string Combo(Key k,ModifierKeys mod){
  return ((mod&ModifierKeys.Control)!=0?"Ctrl+":"")+((mod&ModifierKeys.Alt)!=0?"Alt+":"")+((mod&ModifierKeys.Shift)!=0?"Shift+":"")+(k==Key.Enter?"Enter":k==Key.Oem5?"Oem5":k.ToString());
 }
 bool ExtraKey(KeyEventArgs e){
  var k=e.Key==Key.System?e.SystemKey:e.Key;var m=Keyboard.Modifiers;
  if(MultiKey(k,m))return true;
  if(k==Key.Escape&&zen&&suggestions==null&&findBox.Visibility!=Visibility.Visible){Zen();return true;}
  if((m&ModifierKeys.Windows)!=0)return false;
  string gesture=Combo(k,m);
  var hit=shortcuts.FirstOrDefault(x=>BindingFor(x)==gesture);
  if(hit!=null){HideCompletion();hit.Apply();return true;}
  return shortcuts.Any(x=>x.Default==gesture);
 }
 TextBlock commandHint;
 void KeyHints(){
  if(commandHint!=null)commandHint.Text=KeyLabel(BindingFor(shortcuts.First(x=>x.Name=="Command menu"))).Replace("+"," ");
 }
 void ShortcutSettings(){
  var stack=new StackPanel();var head=Put(stack,new DockPanel());
  Put(head,Btn("restore","Reset all",()=>{state.Keys.Clear();KeyHints();Persist();ShortcutSettings();},108,32,Raised),Dock.Right);
  Put(head,Txt("Keyboard shortcuts",17,true));
  var note=Put(stack,Word("Choose an action, then press a shortcut. Esc closes.",Muted,12));note.Margin=new Thickness(0,8,0,12);
  var list=new StackPanel();Put(stack,new ScrollViewer{Content=list,Height=Math.Min(342,ActualHeight-178),VerticalScrollBarVisibility=ScrollBarVisibility.Hidden});
  foreach(var action in shortcuts){
   var row=Put(list,new DockPanel{Height=40});Button b=null;
   b=Put(row,Btn("","",()=>{b.Focus();b.Content=Word("Press keys…",Ink);},158,32,Raised,action.Name),Dock.Right);
   Action label=()=>b.Content=Word(BindingFor(action)==""?"Unassigned":KeyLabel(BindingFor(action)),Ink,13);
   label();b.LostKeyboardFocus+=(s,e)=>label();
   b.PreviewKeyDown+=(s,e)=>{
    Key k=e.Key==Key.System?e.SystemKey:e.Key;var mod=Keyboard.Modifiers;
    if(k==Key.Tab||k==Key.Escape)return;
    e.Handled=true;
    if(Keyboard.IsKeyDown(Key.LWin)||Keyboard.IsKeyDown(Key.RWin)||new[]{Key.LeftCtrl,Key.RightCtrl,Key.LeftShift,Key.RightShift,Key.LeftAlt,Key.RightAlt}.Contains(k))return;
    if((mod&(ModifierKeys.Control|ModifierKeys.Alt))==0&&(k<Key.F1||k>Key.F24)){note.Text="Use Ctrl, Alt or a function key.";return;}
    string gesture=Combo(k,mod);
    if(gesture=="Alt+F4"||gesture=="Ctrl+Shift+P"||gesture=="Ctrl+Space"||gesture=="Ctrl+OemQuestion"||gesture=="F3"||gesture=="Shift+F3"||gesture=="Shift+F5"||gesture=="Shift+Enter"||new[]{"Ctrl+Z","Ctrl+Y","Ctrl+A","Ctrl+V","Ctrl+X","Ctrl+C"}.Contains(gesture)){note.Text="Reserved shortcut";return;}
    var conflict=shortcuts.FirstOrDefault(x=>action!=x&&gesture==BindingFor(x));
    if(conflict!=null){note.Text="Already assigned to "+conflict.Name;return;}
    state.Keys[action.Name]=gesture;KeyHints();label();note.Text="Saved "+action.Name;Persist();
   };
   Put(row,Txt(CommandLabel(action.Name)??action.Name,13));
  }
  Layer(stack,446);
 }
 IEnumerable<KeyValuePair<string,Action>> WithBindings(IEnumerable<KeyValuePair<string,Action>> items){
  foreach(var pair in items){
   string label=pair.Key.Split(new[]{"    "},StringSplitOptions.None)[0];
   var action=shortcuts.FirstOrDefault(x=>x.Name==label||((label=="Build project"||label=="Check and build")&&x.Name=="Build"));
   var display=CommandLabel(label);if(display==null)continue;
   string keys=action==null?pair.Key.Substring(label.Length):BindingFor(action)==""?"":"    "+KeyLabel(BindingFor(action));
   yield return ActPair(display+keys,pair.Value);
  }
 }
 void InvokeCommand(KeyValuePair<string,Action> item){
  state.HistoryKeys.Insert(0,item.Key);if(state.HistoryKeys.Count>60)state.HistoryKeys.RemoveAt(60);CloseLayer();item.Value();
 }
}


partial class Slate {
}
