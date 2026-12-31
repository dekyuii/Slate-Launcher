using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;
using ICSharpCode.AvalonEdit.Document;
partial class Trashed {
 public List<string> Order=new List<string>();
 public string Path,Source,Id,Stamp;
 public bool Folder;
 public Project Payload;
 public bool Whole;
}
partial class Slate {
 class Option{
 public string Label,Glyph,Hint;
 public Action Call;
 public bool Warn;
 public Option(string name,string icon,Action cb,string hint="",bool red=false){Label=name;Glyph=icon;Call=cb;Hint=hint;Warn=red;}
 }
 static Option Act(string name,string icon,Action callback,string hint=""){return new Option(name,icon,callback,hint);}
 static Option Danger(string name,Action callback){return new Option(name,"trash-2",callback,"",true);}
 static string Prefix(string dir){return dir==""?"":dir+"/";}
 static string ParentPath(string n){return n.Contains("/")?n.Substring(0,n.LastIndexOf('/')):"";}
 static bool Under(string k,string n){return k==n||k.StartsWith(n+"/",StringComparison.Ordinal);}
 static bool Eq(string a,string b){return string.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
 static bool HasDir(Project p,string name){
 return p.Folders.Any(d=>Eq(d,name));
 }
 static bool Used(Project p,string name){return p.Files.Keys.Any(k=>Eq(k,name))||HasDir(p,name);}
 static void Parents(Project p,string path){
 for(string d=ParentPath(path);d!="";d=ParentPath(d))if(!p.Folders.Contains(d))p.Folders.Add(d);
 }
 static void Normalize(Project p){
 if(p.Folders==null){p.Folders=new List<string>();}
 foreach(string n in p.Files.Keys)Parents(p,n);
 foreach(string n in p.Folders.ToList())Parents(p,n);
 if(p.Pinned==null)p.Pinned=new List<string>();p.Pinned.RemoveAll(k=>!p.Files.ContainsKey(k));
 if(p.Identity==null)p.Identity=Guid.NewGuid().ToString("N");
 }
 static string Invalid(Project p,string path,string from=null){
 if(path.Length>250||path.Split('/').Length>32||path.Split('/').Any(x=>x.Trim()!=x||x==""||x.EndsWith(".")||x.IndexOfAny(Path.GetInvalidFileNameChars())>=0))return "Use a valid relative path, such as src/Tools.java.";
 if(from!=null&&path.StartsWith(from+"/",StringComparison.OrdinalIgnoreCase))return "Choose a location outside this item.";
 if(Used(p,path)&&!Eq(path,from))return "That name is already in use. Choose another name.";
 for(string dir=ParentPath(path);dir!="";dir=ParentPath(dir)){
 if(p.Files.Keys.Any(x=>Eq(x,dir)))return "A file is already using that folder name.";
 if(HasDir(p,dir)&&!p.Folders.Contains(dir))return "Match the capitalization of the parent folder.";
 }
 return null;
 }
 void Bind(FrameworkElement el,Func<List<Option>> options){
 el.MouseRightButtonUp+=(s,e)=>{if(e.Handled||overlay!=null)return;e.Handled=true;ContextAt(e.GetPosition(surface),options());};
 el.KeyDown+=(s,e)=>{if(e.Handled||overlay!=null)return;if(e.Key==Key.Apps||(e.Key==Key.F10&&Keyboard.Modifiers==ModifierKeys.Shift)){e.Handled=true;ContextAt(el.TranslatePoint(new Point(12,el.ActualHeight),surface),options(),true);}};
 }
 void ItemBindings(FrameworkElement el,string path,bool folder,bool tab=false){
 DragItem(el,path,folder,tab);Bind(el,()=>ItemMenu(path,folder,tab));
 el.KeyDown+=(s,e)=>{if(e.Handled||overlay!=null||Keyboard.Modifiers!=ModifierKeys.None)return;
 if(e.Key==Key.F2){e.Handled=true;Rename(path,folder);}
 if(e.Key==Key.Delete){e.Handled=true;RemovePrompt(path,folder);}};
 }
 StackPanel contextRows;
 void ContextAt(Point pt,List<Option> items,bool key=false){
 if(overlay!=null)CloseLayer();
 var col=new StackPanel();contextRows=col;
 var panel=Box(col,5,"Context",12);panel.Width=218;panel.Background=B("Context");panel.BorderBrush=B("ContextLine");
 var buttons=new List<Button>();
 foreach(var opt in items){
 if(opt==null){Put(col,Rule()).Margin=new Thickness(8,4,8,4);continue;}
 var b=Put(col,Btn("","",()=>{CloseLayer();opt.Call();},double.NaN,32));
 AutomationProperties.SetName(b,opt.Label);b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.Padding=new Thickness(10,0,9,0);
 string ink=opt.Warn?Red:Ink;
 var row=new DockPanel();Put(row,Icon(opt.Glyph,16,opt.Warn?Red:null),Dock.Left,10);if(opt.Warn)b.Uid="danger";
 if(opt.Hint!="")Put(row,Word(opt.Hint,Muted,12),Dock.Right);
 Put(row,Word(opt.Label,ink,13));b.Content=row;buttons.Add(b);
 }
 var canvas=new Canvas{Background=Brushes.Transparent,Focusable=true};overlay=Put(surface,new Border{Child=canvas});
 canvas.MouseDown+=(s,e)=>{if(e.OriginalSource==canvas){e.Handled=true;CloseLayer();}};
 Put(canvas,panel);panel.Measure(new Size(218,double.PositiveInfinity));
 Canvas.SetLeft(panel,Math.Max(6,Math.Min(pt.X-3,surface.ActualWidth-226)));
 Canvas.SetTop(panel,Math.Max(6,Math.Min(pt.Y-3,surface.ActualHeight-panel.DesiredSize.Height-8)));
 KeyboardNavigation.SetTabNavigation(canvas,KeyboardNavigationMode.Cycle);
 canvas.PreviewKeyDown+=(s,e)=>{if(e.Key!=Key.Up&&e.Key!=Key.Down)return;int idx=buttons.FindIndex(x=>x.IsKeyboardFocused);
 buttons[(idx<0?(e.Key==Key.Up?buttons.Count-1:0):(idx+buttons.Count+(e.Key==Key.Up?-1:1))%buttons.Count)].Focus();e.Handled=true;};
 if(key)buttons[0].Focus();else canvas.Focus();PickerZoom(panel,.965,165);
 }
 List<Option> ItemMenu(string n,bool folder,bool tab=false){
 var a=new List<Option>();bool project=n=="";
 if(folder){
 a.Add(Act("New file","file-plus",()=>NewAt(n,false)));
 a.Add(Act("New folder","folder",()=>NewAt(n,true)));a.Add(Act(IsJava?"New Java class":"New script","file-script",NewModSource));
 if(project){a.Add(Act("Open folder","folder-open",()=>Import(true)));a.Add(Act("New project","plus",NewProject));}
 }else{
 if(!tab)a.Add(Act("Open",FileGlyph(n),()=>Open(n)));
 a.Add(Act("Open to the side","panel-right",()=>Split(n)));



 if(tab){
 if(ClosedFiles().Count>0)a.Add(Act("Reopen closed tab","restore",Reopen));
 a.Add(Act(P.Pinned.Contains(n)?"Unpin tab":"Pin tab","pin",()=>Pin(n)));
 a.Add(Act("Close tab","x",()=>CloseTab(n)));
 if(P.Tabs.Count>1)a.Add(Act("Close other tabs","panel-right",()=>{foreach(var f in P.Tabs.Where(k=>k!=n&&!P.Pinned.Contains(k)))Remember(ClosedFiles(),f);P.Tabs=P.Tabs.Where(k=>k==n||P.Pinned.Contains(k)).ToList();Open(n);Persist();}));
 }
 }
 a.Add(null);
 if(!project)a.Add(Act("Customize colors","layers",()=>ItemAppearance(n,folder)));
 a.Add(Act(project?"Rename project":"Rename","pencil",()=>Rename(n,folder),"F2"));
 if(!project)a.Add(Act("Move to…","folder-open",()=>Rename(n,folder,true)));
 a.Add(Act("Duplicate","copy",()=>Duplicate(n,folder)));
 if(!project)a.Add(Act("Copy path","link",()=>{Clipboard.SetText(n);Notify("Copied "+n);}));
 if(!folder)a.Add(Act("Export file…","upload",()=>ExportOne(n)));
 if(project)a.Add(Act("Open Trash","trash-2",TrashView));
 a.Add(null);a.Add(Danger(project?"Trash project…":"Move to Trash",()=>RemovePrompt(n,folder)));
 return a;
 }
 List<Option> TrashActions(){
 var options=new List<Option>{Act("Open Trash","trash-2",TrashView)};
 if(state.Bin.Count>0){options.Add(Act("Restore last item","restore",()=>Restore(state.Bin[0])));options.Add(null);options.Add(Danger("Empty Trash…",()=>Purge(null)));}
 return options;
 }
 void EditorMenu(){
 code.TextArea.ContextMenu=null;
 code.TextArea.PreviewMouseRightButtonUp+=(s,e)=>{if(overlay!=null)return;e.Handled=true;
 var actions=new List<Option>();
 if(!code.IsReadOnly){
 if(code.CanUndo)actions.Add(Act("Undo","restore",()=>code.Undo(),"Ctrl Z"));
 if(code.CanRedo)actions.Add(Act("Redo","refresh-cw",()=>code.Redo(),"Ctrl Y"));
 if(code.SelectionLength>0){actions.Add(Act("Cut","scissors",()=>code.Cut(),"Ctrl X"));actions.Add(Act("Copy","copy",()=>code.Copy(),"Ctrl C"));}
 actions.Add(Act("Paste","clipboard",()=>code.Paste(),"Ctrl V"));
 actions.Add(Act("Select all","file-text",()=>code.SelectAll(),"Ctrl A"));actions.Add(null);
 actions.Add(Act("Check project","check",CheckMod,"F5"));


 actions.Add(Act("Save revision","save",Save,"Ctrl S"));actions.Add(Act("Show in Explorer","folder-open",()=>{Explorer();Tree();}));
 }
 actions.Add(Act("New file","plus",NewFile,"Ctrl N"));
 ContextAt(e.GetPosition(surface),actions);};
 }
 void CloseTab(string n){
 int idx=P.Tabs.IndexOf(n);if(idx<0)return;
 Remember(ClosedFiles(),n);P.Pinned.Remove(n);P.Tabs.RemoveAt(idx);Open(n==P.File?(P.Tabs.Count==0?"":P.Tabs[Math.Min(idx,P.Tabs.Count-1)]):P.File);Persist();
 }
 void Explorer(){
 hideSide=false;showRightSmall=false;mode=0;fileGroup=0;typeFilter.Visibility=Visibility.Visible;typeFilter.ToolTip="Filter by type";typeFilter.Background=B(Clear);heading.Text="Explorer";filter.Text="";collapsed.Clear();Layout();
 }
 void RefreshFiles(string active){
 QueueDock();
 Normalize(P);
 if(!IsSource(P.Entry)||!P.Files.ContainsKey(P.Entry))P.Entry=P.Files.Keys.FirstOrDefault(IsSource)??"";
 P.Tabs=P.Tabs.Where(P.Files.ContainsKey).Distinct().ToList();
 if(active!=""&&!P.Files.ContainsKey(active))active=P.Tabs.LastOrDefault()??"";
 renderedProject=null;Explorer();Open(active);Check(false);Persist();CountTrash();
 }
 void NewAt(string dir,bool folder){
 string start=folder?"New folder":DefaultName;
 AskPanel(folder?"New folder":"New file",start,v=>{
 string name=Prefix(dir)+v.Replace('\\','/');
 if(folder)P.Folders.Add(name);else P.Files.Add(name,"");
 RefreshFiles(folder?P.File:name);
 },"Create",s=>Invalid(P,Prefix(dir)+s.Replace('\\','/')));
 }
 void Rename(string n,bool folder,bool move=false){
 if(n==""){AskPanel("Rename project",P.Name,v=>{P.Name=v;RefreshFiles(P.File);},"Rename",s=>state.Projects.Any(x=>x!=P&&Eq(x.Name,s))?"That project name is in use.":null);return;}
 Func<string,string> dest=s=>(move?"":Prefix(ParentPath(n)))+s.Replace('\\','/');
 AskPanel(move?"Move to project path":folder?"Rename folder":"Rename file",move?n:Path.GetFileName(n),v=>Relocate(n,dest(v),folder,false),move?"Move":"Rename",s=>!move&&(s.Contains("/")||s.Contains("\\"))?"Use Move to change the parent folder.":Invalid(P,dest(s),n));
 }
 string FreeName(Project p,string n,bool folder,string suffix){
 var ext=folder?"":Path.GetExtension(n);var stub=n.Substring(0,n.Length-ext.Length)+suffix;
 string candidate=stub+ext;int i=2;while(Used(p,candidate))candidate=stub+" "+(i++)+ext;return candidate;
 }
 void Duplicate(string n,bool folder){
 if(n==""){
 var clone=Runner.Json().Deserialize<Project>(Runner.Json().Serialize(P));clone.Git=null;clone.Identity=Guid.NewGuid().ToString("N");clone.Name=FreeProject(P.Name+" copy");state.Projects.Add(clone);Switch(state.Projects.Count-1);return;
 }
 Relocate(n,FreeName(P,n,folder," copy"),folder,true);
 }
 string FreeProject(string name){var value=name;int i=2;while(state.Projects.Any(p=>Eq(p.Name,value)))value=name+" "+i++;return value;}
 void Relocate(string from,string to,bool folder,bool copy){
 if(from==to)return;
 string issue=Invalid(P,to,copy?null:from);if(issue!=null){Notify(issue);return;}
 state.DarkStyle.Rename(P.Identity,from,to,copy);state.IndigoStyle.Rename(P.Identity,from,to,copy);
 Func<string,string> rename=s=>Under(s,from)?to+s.Substring(from.Length):s;
 var keys=P.Files.Keys.Where(k=>Under(k,from)).ToArray();
 foreach(string f in keys){
 string dest=rename(f);var text=P.Files[f];
 if(!copy){P.Files.Remove(f);if(docs.ContainsKey(f)){docs[dest]=docs[f];docs.Remove(f);}}
 P.Files[dest]=text;
 }
 if(copy)P.Folders.AddRange(P.Folders.Where(d=>Under(d,from)).Select(rename).ToArray());
 else{
 if(splitOwner==P&&splitName!=null)splitName=rename(splitName);closedFiles[P]=ClosedFiles().Select(rename).ToList();
 P.Folders=P.Folders.Select(rename).ToList();P.Tabs=P.Tabs.Select(rename).ToList();P.Pinned=P.Pinned.Select(rename).ToList();P.Entry=rename(P.Entry);
 foreach(var rev in P.Revisions)rev.Name=rename(rev.Name);
 }
 RefreshFiles(copy?(folder?P.File:to):rename(P.File));Notify((copy?"Duplicated as ":"Moved to ")+to);
 }
 void ExportOne(string n){
 var d=new Microsoft.Win32.SaveFileDialog{FileName=Path.GetFileName(n)};
 if(d.ShowDialog(this)==true){File.WriteAllText(d.FileName,P.Files[n]);Log("Exported "+n);}
 }

 Border notice;
 async void Notify(string message,Action undo=null){
 if(notice!=null)surface.Children.Remove(notice);
 var row=new DockPanel();Put(row,Icon(undo==null?"circle-check":"trash-2",17,undo==null?Green:message.StartsWith("Removed ")?Red:Sun),Dock.Left,10);
 if(undo!=null)Put(row,Btn("","Undo",()=>{surface.Children.Remove(notice);notice=null;undo();},60,28,Active),Dock.Right);
 var label=Put(row,Txt(message,13));if(message.StartsWith("Removed "))label.Foreground=B(Red);label.MaxWidth=295;label.Margin=new Thickness(0,0,10,0);
 var tile=notice=Put(surface,Box(row,9,"Notice",12));tile.BorderBrush=B("NoticeLine");tile.Padding=new Thickness(14,8,10,8);tile.Margin=new Thickness(0,0,0,28);tile.HorizontalAlignment=HorizontalAlignment.Center;tile.VerticalAlignment=VerticalAlignment.Bottom;Reveal(tile,0,12,0,210);
 await Task.Delay(undo==null?2100:6400);if(notice!=tile)return;Glide(tile,OpacityProperty,0,175);await Task.Delay(185);if(notice==tile){surface.Children.Remove(tile);notice=null;}
 }
 void ConfirmAction(string title,string detail,string label,Action apply){
 var stack=new StackPanel();var top=Put(stack,Row());Put(top,Icon("trash-2",20,Red),Dock.Left,10);Put(top,Txt(title,17,true)).MaxWidth=336;
 var note=Put(stack,Word(detail,"DetailText",14));note.TextWrapping=TextWrapping.Wrap;note.Margin=new Thickness(0,14,0,22);note.LineHeight=21;
 var row=Put(stack,Row());row.HorizontalAlignment=HorizontalAlignment.Right;
 var cancel=Put(row,Btn("","Cancel",CloseLayer,84,36,Raised),Dock.Left,9);
 Put(row,Btn("trash-2",label,()=>{CloseLayer();apply();},174,36,Raised));
 Layer(stack,410);cancel.Focus();
 }
 void RemovePrompt(string path,bool folder){
 if(!folder){TrashItem(path,false);return;}
 int count=path==""?P.Files.Count:P.Files.Keys.Count(k=>Under(k,path));
 string which=path==""?"project":"folder";
 ConfirmAction("Move "+which+" to Trash?","“"+(path==""?P.Name:path)+"” contains "+count+" file"+(count==1?"":"s")+". You can restore it from Trash. Original files on disk stay untouched.","Move to Trash",()=>TrashItem(path,true));
 }
 void TrashItem(string n,bool folder){
 var t=new Trashed{Path=n==""?P.Name:n,Id=P.Identity,Source=P.Name,Folder=folder,Whole=n=="",Stamp=DateTime.Now.ToString("MMM d, HH:mm")};
 if(t.Whole){
 t.Payload=P;state.Bin.Insert(0,t);state.Projects.RemoveAt(state.Index);
 if(state.Projects.Count==0)state.Projects.Add(Starter());
 Switch(Math.Min(state.Index,state.Projects.Count-1));
 }else{
 var cut=new Project{Platform=P.Platform,File=P.File,Entry=P.Entry,Name=P.Name,
 Files=P.Files.Where(k=>Under(k.Key,n)).ToDictionary(k=>k.Key,k=>k.Value),
 Folders=P.Folders.Where(k=>Under(k,n)).ToList(),
 Tabs=P.Tabs.Where(k=>Under(k,n)).ToList(),Revisions=P.Revisions.Where(r=>Under(r.Name,n)).ToList()};
 if(cut.Files.Count==0&&cut.Folders.Count==0)return;
 t.Order=P.Tabs.ToList();t.Payload=cut;state.Bin.Insert(0,t);
 foreach(var f in cut.Files.Keys){P.Files.Remove(f);docs.Remove(f);}
 P.Folders.RemoveAll(k=>Under(k,n));P.Revisions.RemoveAll(r=>Under(r.Name,n));RefreshFiles(P.File);
 }
 CountTrash();Log("Moved "+t.Path+" to Trash");Notify("Moved "+Path.GetFileName(t.Path)+" to Trash",()=>Restore(t));
 }
 void Restore(Trashed t){
 if(!state.Bin.Contains(t))return;
 if(t.Whole){
 t.Payload.Name=FreeProject(t.Payload.Name);state.Projects.Add(t.Payload);state.Bin.Remove(t);Switch(state.Projects.Count-1);CountTrash();Notify("Restored "+P.Name);return;
 }
 var dest=state.Projects.FirstOrDefault(x=>x.Identity==t.Id);
 if(dest==null){
 var held=state.Bin.FirstOrDefault(x=>x.Whole&&x.Id==t.Id);
 if(held!=null){Notify("Restore the project “"+held.Path+"” first.");return;}
 dest=new Project{Platform=t.Payload.Platform,Name=FreeProject(t.Source+" restored"),Identity=t.Id,Folders=new List<string>(),File="",Entry=""};state.Projects.Add(dest);
 }
 string target=t.Path;
 if(Invalid(dest,target)!=null&& !Used(dest,target))target=Path.GetFileName(t.Path);
 if(Used(dest,target))target=FreeName(dest,target,t.Folder," restored");
 if(Invalid(dest,target)!=null){target=FreeName(dest,Path.GetFileName(t.Path),t.Folder," restored");}
 var cut=t.Payload;Func<string,string> map=k=>Under(k,t.Path)?target+k.Substring(t.Path.Length):k;
 foreach(var item in cut.Files)dest.Files.Add(map(item.Key),item.Value);
 dest.Folders.AddRange(cut.Folders.Select(map));dest.Tabs.AddRange(cut.Tabs.Select(map));
 if(t.Order!=null)dest.Tabs=t.Order.Select(map).Where(x=>dest.Tabs.Contains(x)).Concat(dest.Tabs).Distinct().ToList();
 foreach(var rev in cut.Revisions){rev.Name=map(rev.Name);dest.Revisions.Add(rev);}
 if(Under(cut.Entry,t.Path)&&IsSource(map(cut.Entry)))dest.Entry=map(cut.Entry);
 state.Bin.Remove(t);
 if(P!=dest){state.Index=state.Projects.IndexOf(dest);docs.Clear();}
 string active=Under(cut.File,t.Path)?map(cut.File):(t.Folder?dest.File:target);
 RefreshFiles(active);Log("Restored "+target);Notify("Restored "+target);
 }
 void Purge(Trashed t){
 ConfirmAction(t==null?"Empty Trash?":"Delete permanently?",(t==null?"All "+state.Bin.Count+" items":"“"+t.Path+"”")+" will be removed from Slate’s Trash. This cannot be undone.","Delete permanently",()=>{
 if(t==null)state.Bin.Clear();else state.Bin.Remove(t);
 if(notice!=null){surface.Children.Remove(notice);notice=null;}
 Persist();CountTrash();TrashView();
 });
 }
 void TrashView(){
 var stack=new StackPanel();var top=Put(stack,new DockPanel());var close=Put(top,Btn("x","",CloseLayer,32,32,Clear,"Close Trash"),Dock.Right);
 Put(top,Icon("trash-2",20),Dock.Left,10);Put(top,Txt("Trash",18,true));
 Put(stack,Word("Deleted workspace copies from all projects",Muted,13)).Margin=new Thickness(0,4,0,12);
 if(state.Bin.Count==0)Put(stack,Box(Txt("Trash is empty",14),16,Night,9));
 else{
 var items=new StackPanel();
 Put(stack,new ScrollViewer{Content=items,MaxHeight=296,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden});
 foreach(var t in state.Bin){
 var row=new DockPanel{Height=48};var tile=Put(items,Box(row,5,"TrashEntry",8));tile.Margin=new Thickness(0,0,0,6);tile.Padding=new Thickness(12,4,6,4);
 Put(row,Btn("trash-2","",()=>Purge(t),32,32,Clear,"Delete permanently"),Dock.Right).Uid="danger";
 Put(row,Btn("restore","Restore",()=>{CloseLayer();Restore(t);},94,32,Active),Dock.Right,4);
 Put(row,Icon(t.Whole?"box":t.Folder?"folder":FileGlyph(t.Path),18),Dock.Left,10);
 var info=Put(row,new StackPanel{VerticalAlignment=VerticalAlignment.Center,ToolTip=t.Path});
 Put(info,new FadeClip(Txt(t.Path,14,true),t.Path));Put(info,Word((t.Whole?"Project":t.Source)+"   ·   "+t.Stamp,Muted,12));
 }
 var empty=Put(stack,Btn("trash-2","Empty Trash…",()=>Purge(null),136,32));empty.Uid="danger";empty.HorizontalAlignment=HorizontalAlignment.Right;empty.Margin=new Thickness(0,10,0,0);
 }
 Layer(stack,504);close.Focus();
 }
}


