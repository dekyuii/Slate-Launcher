using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Linq;
using System.IO;
using ICSharpCode.AvalonEdit;

partial class Slate {
 Border gitDock,gitDiff;
 Grid editHost;
 Button sourceButton;
 TextBox gitSummary,gitBody;
 bool sourceOpen,wideReview,sortByPath;
 int dockRead;
 string amendHead;
 DispatcherTimer dockDelay;
 Action firstDiff;
 void ToggleSource(){if(sourceOpen)HideSource();else GitView();}
 void ShowSource(){zen=false;
  if(!sourceOpen){
   FinishResize();
   sourceOpen=true;Layout();Reveal(gitDock,8,0,0,SlateTokens.Selection,.76);
  }
 }
 void HideReview(){
  if(gitDiff==null)return;
  gitPreview++;
  gitDiff.Visibility=Visibility.Collapsed;
  if(!expanded)editor.Visibility=Visibility.Visible;
  gitSelected=null;
  if(gitActiveRow!=null){gitActiveRow.Background=B(Clear);gitActiveRow=null;}
 }
 void HideSource(){
  FinishResize();
  if(Detached("Source control"))editorMenuPanels.Dock("Source control");
  dockRead++;if(dockDelay!=null)dockDelay.Stop();
  HideReview();sourceOpen=false;wideReview=false;
  gitDock.Child=null;gitSelected=null;amendHead=null;
  if(gitDiff!=null)editHost.Children.Remove(gitDiff);
  gitDiff=null;gitViewer=null;firstDiff=null;
  UpdateFileMarks(null);
  gitStatus=null;gitProject=null;gitLog=null;gitSummary=null;gitBody=null;
  Layout();code.Focus();
 }
 bool SourceKey(KeyEventArgs e){
  if(!sourceOpen)return false;
  if(e.Key==Key.G&&Keyboard.Modifiers==(ModifierKeys.Shift|ModifierKeys.Control)){HideSource();e.Handled=true;return true;}
  if(e.Key==Key.Escape){
   if(gitDiff!=null&&gitDiff.IsVisible){HideReview();code.Focus();}
   else if(gitDock.IsKeyboardFocusWithin)HideSource();
   else return false;
   e.Handled=true;return true;
  }
  // Let the native summary and description fields handle their own shortcuts.
  if(gitDock.IsKeyboardFocusWithin&&Keyboard.FocusedElement is TextBox)return true;
  if(gitDiff!=null&&gitDiff.IsVisible&&e.Key!=Key.Tab&&e.Key!=Key.LeftCtrl&&e.Key!=Key.RightCtrl){
   if(Keyboard.Modifiers==ModifierKeys.Control&&(e.Key==Key.C||e.Key==Key.A))return true;
   if(Keyboard.Modifiers==ModifierKeys.Control||e.Key==Key.F5){HideReview();code.Focus();}
  }
  return false;
 }
 bool CurrentEdit(GitChange c){
  string local;P.Files.TryGetValue(c.File,out local);
  if(gitProject==P&&c.Local==local)return true;
  Notify("The editor changed. Review the updated diff.");ReadDock(false);return false;
 }
 void QueueDock(){
  if(!sourceOpen||gitBusy||gitProject!=P||P.Git==null||gitLog!=null)return;
  dockRead++;
  if(dockDelay==null){
   dockDelay=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(760)};
   dockDelay.Tick+=(s,e)=>{
    dockDelay.Stop();if(!sourceOpen||gitBusy||gitProject!=P||gitLog!=null)return;
    if(gitDock.IsKeyboardFocusWithin&&Keyboard.FocusedElement is TextBox||overlay!=null){dockDelay.Start();return;}
    ReadDock(false,true);
   };
  }
  dockDelay.Stop();dockDelay.Start();
 }
 async void ReadDock(bool history,bool localOnly=false){
  if(P.Git==null||gitBusy)return;
  if(dockDelay!=null)dockDelay.Stop();
  var project=P;var link=P.Git;int id=++dockRead;
  var repo=new GitRepo(link.Root);var files=new Dictionary<string,string>(P.Files);
  gitProject=project;
  if(gitDock.Child==null){
   var wait=Row();wait.HorizontalAlignment=HorizontalAlignment.Center;wait.VerticalAlignment=VerticalAlignment.Center;
   var spin=Put(wait,Icon("loader-circle",16,Sun),Dock.Left,9);Spin(spin);Put(wait,Word("Reading repository…",Muted));
   gitDock.Child=wait;
  }
  try{
   var previous=gitStatus;
   var info=await Task.Run(()=>localOnly&&previous!=null?GitRepo.LocalStatus(previous,link,files):repo.Status(link,files));
   var log=history?await Task.Run(()=>repo.History()):null;
   if(!sourceOpen||id!=dockRead||P!=project||link!=P.Git||gitBusy)return;
   if(gitDock.IsKeyboardFocusWithin&&Keyboard.FocusedElement is TextBox){QueueDock();return;}
   gitStatus=info;gitLog=log;
   RenderGit();
  }catch(Exception ex){
   if(id==dockRead&&P==project&&sourceOpen){HideSource();GitError(ex.GetBaseException().Message);}
  }
 }
 Button Picker(Panel parent,string glyph,string text,double width,Action<Button> show){
  Button b=null;
  b=Put(parent,Btn("","",()=>show(b),width,32,Raised,text));
  b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.Padding=new Thickness(8,0,8,0);
  var row=new DockPanel();b.Content=row;Put(row,Icon(glyph,15),Dock.Left,7);Put(row,Icon("chevron-down",14),Dock.Right);
  Put(row,new FadeClip(Word(text,Ink,13),text));return b;
 }
 void RepoMenu(Button b){
  var options=new List<KeyValuePair<string,Action>>();
  for(int i=0;i<state.Projects.Count;i++){
   var p=state.Projects[i];int at=i;
   if(p.Git!=null)options.Add(ActPair(p.Name,()=>{if(state.Index!=at)Switch(at);GitView();}));
  }
  options.Add(ActPair("Open repository…",()=>ChooseGit(false)));
  options.Add(ActPair("Clone from URL…",CloneGit));
  options.Add(ActPair("Disconnect repository",DisconnectGit));
  Popup(b,options);
 }
 Button TickBox(string hint,bool on,Action toggle){
  var b=Btn("","",toggle,24,28,Clear,hint);
  StyleTick(b,on);return b;
 }
 void StyleTick(Button b,bool on,bool mixed=false){
  var tick=Box(null,0,on?Accent:Clear,5);tick.Width=tick.Height=16;
  tick.BorderBrush=B(on?Accent:"TickLine");
  if(on||mixed)tick.Child=Icon(mixed?"minus":"check",13,on?"AccentInk":Sun);
  var prior=b.Content as Border;
  if(Motion&&prior!=null&&b.IsLoaded){
   var before=prior.Background as SolidColorBrush;
   var after=tick.Background as SolidColorBrush;
   if(before!=null&&after!=null){
    var paint=new SolidColorBrush(after.Color);tick.Background=paint;
    var transition=UI.Feedback.Tint(before.Color,after.Color,SlateTokens.Toggle);
    transition.Completed+=(s,e)=>tick.Background=after;
    paint.BeginAnimation(SolidColorBrush.ColorProperty,transition);
   }
  }
  if(Motion&&tick.Child!=null)Animate(tick.Child,OpacityProperty,0,1,SlateTokens.Toggle);
  b.Content=tick;
  System.Windows.Automation.AutomationProperties.SetHelpText(b,mixed?"Partly staged":on?"Checked":"Unchecked");
 }
 TextBox CommitField(Panel parent,string hint,string value,bool longForm){
  var grid=Put(parent,new Grid{Height=longForm?60:36,Margin=new Thickness(12,0,12,0)});
  var place=Put(grid,Word(hint,Muted,13));place.IsHitTestVisible=false;
  var input=Put(grid,new TextBox{Text=value,Background=Brushes.Transparent,BorderThickness=new Thickness(0),
    Padding=new Thickness(0),Foreground=B(Ink),CaretBrush=B("Caret"),FontSize=13,
    AcceptsReturn=longForm,TextWrapping=longForm?TextWrapping.Wrap:TextWrapping.NoWrap,
    VerticalContentAlignment=longForm?VerticalAlignment.Top:VerticalAlignment.Center,
    VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,HorizontalScrollBarVisibility=ScrollBarVisibility.Hidden});
  if(longForm){place.VerticalAlignment=VerticalAlignment.Top;place.Margin=input.Margin=new Thickness(0,7,0,4);}
  input.MaxLength=longForm?10000:250;TextMenu(input);
  Action hintState=()=>place.Visibility=input.Text.Length==0?Visibility.Visible:Visibility.Hidden;
  hintState();input.TextChanged+=(s,e)=>hintState();
  System.Windows.Automation.AutomationProperties.SetName(input,hint);
  return input;
 }
 void CommitForm(DockPanel dock){
  var info=gitStatus;
  string value;drafts.TryGetValue(P.Identity,out value);
  var parts=(value??"").Split(new[]{"\n\n"},2,StringSplitOptions.None);
  var fields=new StackPanel();var wrap=Put(dock,Box(fields,0,"Field",9),Dock.Top);
  wrap.Margin=new Thickness(0,8,0,8);
  gitSummary=CommitField(fields,"Summary (required)",parts[0],false);
  Put(fields,Rule()).Margin=new Thickness(0);
  gitBody=CommitField(fields,"Description",parts.Length==2?parts[1]:"",true);
  Put(fields,Rule()).Margin=new Thickness(0);
  var line=Put(fields,new DockPanel{Height=32,Margin=new Thickness(4,0,8,0)});
  Button amend=null;
  Action toggleAmend=()=>{
   amendHead=amendHead==info.Head?null:info.Head;
   StyleTick(amend,amendHead==info.Head);
  };
  amend=Put(line,TickBox("Amend last commit",amendHead==info.Head,toggleAmend),Dock.Left,4);
  var label=Put(line,Word("Amend last commit",info.Head==""?Muted:"Label",12));
  amend.IsEnabled=info.Head!="";if(amend.IsEnabled){label.Cursor=Cursors.Hand;label.MouseLeftButtonUp+=(s,e)=>toggleAmend();}
  var buttons=Put(dock,new DockPanel{Height=34},Dock.Top);buttons.Margin=new Thickness(0,0,0,10);
  Button options=null;
  var edits=info.Changes.Where(c=>c.Kind=="Slate"&&!c.Conflict&&c.Local!=null&&GitRepo.Supported(c.File)).ToArray();
  options=Put(buttons,Btn("chevron-down","",()=>{
   var actions=new List<KeyValuePair<string,Action>>();
   if(edits.Length!=0)actions.Add(ActPair("Stage editor files",()=>StageEdits(edits)));
   if(info.Staged>0)actions.Add(ActPair("Unstage all",UnstageAll));
   actions.Add(ActPair("Clear message",()=>{gitSummary.Clear();gitBody.Clear();gitSummary.Focus();}));
   Popup(options,actions);
  },34,34,Active,"More commit actions"),Dock.Right);
  var commit=Put(buttons,Btn("check",info.Staged==0?"Commit staged":"Commit "+info.Staged+(info.Staged==1?" file":" files"),
    ()=>GitCommitNow(drafts[P.Identity]),double.NaN,34,Accent,"Commit staged changes (Ctrl+Enter)"));
  commit.Margin=new Thickness(0,0,3,0);commit.Opacity=1;
  var caption=(StackPanel)commit.Content;
  Action update=()=>{
   drafts[P.Identity]=gitSummary.Text+(gitBody.Text.Length==0?"":"\n\n"+gitBody.Text);
   commit.IsEnabled=info.Staged>0&&!info.Unmerged&&!string.IsNullOrWhiteSpace(gitSummary.Text);
   commit.Background=B(commit.IsEnabled?Accent:"CommitIdle");
   string ink=commit.IsEnabled?"AccentInk":"CommitIdleText";
   ((TextBlock)caption.Children[1]).Foreground=B(ink);
   ((Image)caption.Children[0]).Source=((Image)Icon("check",18,ink)).Source;
  };
  foreach(var input in new[]{gitSummary,gitBody}){
   input.TextChanged+=(s,e)=>update();
   input.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Enter&&Keyboard.Modifiers==ModifierKeys.Control){
    e.Handled=true;if(commit.IsEnabled)GitCommitNow(drafts[P.Identity]);
   }};
  }
  update();
 }
 void UnstageAll(){
  var info=gitStatus;var repo=new GitRepo(P.Git.Root);
  if(info.Staged==0||!Confirm("Unstage all "+info.Staged+" files? Working files stay on disk."))return;
  GitRefresh(()=>Task.Run(()=>repo.UnstageBatch(info,info.Changes.Where(c=>c.IsStaged).ToArray())));
 }
 void StageAll(GitChange[] items){
  if(items.Length==0){UnstageAll();return;}
  if(items.Any(e=>!CurrentEdit(e)))return;
  var repo=new GitRepo(P.Git.Root);var status=gitStatus;var link=P.Git;
  if(!Confirm("Save and stage "+items.Length+" files? Deletions, conflicts and unsupported files are excluded."))return;
  GitRefresh(async()=>{
   var next=await Task.Run(()=>{
    repo.EnsureCurrent(status);repo.StageBatch(items);
    var saved=new GitLink{Root=link.Root,Baseline=new Dictionary<string,string>(link.Baseline)};
    foreach(var c in items.Where(i=>i.Kind=="Slate"))saved.Baseline[c.File]=GitRepo.Version(c.Local);
    return saved;
   });
   P.Git=next;Persist();
  });
 }
}

partial class Slate {
 DockPanel ReviewPanel(){
  if(gitDiff!=null)editHost.Children.Remove(gitDiff);
  var preview=new DockPanel();
  gitDiff=Put(editHost,Box(preview,14,"DiffFill",12));gitDiff.Visibility=Visibility.Collapsed;
  StylePane(gitDiff,"DiffFill","EditorLine");
  var bar=Put(preview,new DockPanel{Height=32},Dock.Top);
  Put(bar,Btn("x","",()=>{HideReview();code.Focus();},28,28,Clear,"Return to the editor (Esc)"),Dock.Right);
  Put(bar,Icon("diff",18,Sun),Dock.Left,9);
  gitTitle=Put(bar,Word("Review",Ink,14));gitTitle.FontWeight=FontWeights.SemiBold;
  gitTitle.Margin=new Thickness(0,0,5,0);
  Put(preview,Rule(),Dock.Top).Margin=new Thickness(0,10,0,10);
  gitViewer=Put(preview,new TextEditor{FontFamily=Mono,FontSize=13,Background=B("DiffFill"),Foreground=B("DiffText"),
   IsReadOnly=true,HorizontalScrollBarVisibility=ScrollBarVisibility.Hidden,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,ShowLineNumbers=false});
  gitViewer.TextArea.TextView.LineTransformers.Add(new GitColors());
  gitViewer.TextArea.Caret.CaretBrush=B("Caret");gitViewer.TextArea.SelectionBrush=B("Selection");
  return bar;
 }
 string StatusTint(GitChange item){
  return item.Mark=="A"||item.Mark=="U"?"Addition":item.Mark=="M"?"Modified":item.Mark=="!"||item.Mark=="D"?"Removal":Sun;
 }
 Button ChangeRow(StackPanel list,GitChange change,DockPanel bar){
  var line=Put(list,new DockPanel{Height=34});
  var c=change;
  string help=c.IsStaged?"Unstage":c.Kind=="Slate"?(c.Local==null?"Delete and stage":"Save and stage"):"Stage";
  var tick=Put(line,TickBox(help+" "+c.File,c.IsStaged,()=>GitStage(c)),Dock.Left,3);
  if(c.Kind=="Disk"||c.Conflict||c.Blocked){
   tick.IsEnabled=false;tick.ToolTip="Review this file first";
  }
  Button b=null;
  b=Put(line,Btn("","",()=>PreviewGit(b,bar,c,null),double.NaN,31,Clear,c.File+" · "+c.Kind));
  b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.Padding=new Thickness(4,0,5,0);
  var row=new DockPanel();b.Content=row;
  var mark=Put(row,Word(c.Mark,StatusTint(c),12),Dock.Right);
  mark.FontFamily=Mono;mark.FontWeight=FontWeights.Bold;mark.Width=13;mark.TextAlignment=TextAlignment.Right;mark.Margin=new Thickness(5,0,0,0);
  if(c.Removed>0)Put(row,Word("−"+c.Removed,"Removal",11),Dock.Right).FontFamily=Mono;
  if(c.Added>0)Put(row,Word("+"+c.Added,"Addition",11),Dock.Right,c.Removed>0?4:0).FontFamily=Mono;
  var text=Row();
  Put(text,Word(Path.GetFileName(c.File),c.IsStaged?"Staged":Ink,13),Dock.Left,6);
  Put(text,Word(ParentPath(c.File),Muted,11));
  var fade=Put(row,new FadeClip(text,c.File));fade.Margin=new Thickness(0,0,5,0);
  return b;
 }
 void RenderGit(){
  if(!sourceOpen||gitProject!=P)return;
  bool history=gitLog!=null;
  var info=gitStatus;var items=info.Changes;
  UpdateFileMarks(info);
  var preferredName=gitSelected;HideReview();
  var bar=ReviewPanel();
  var dock=new DockPanel();var head=Put(dock,new DockPanel{Height=30},Dock.Top);
  Put(head,Btn("x","",HideSource,27,28,Clear,"Close source control",15),Dock.Right);
  Put(head,Btn(wideReview?"shrink":"expand","",()=>{
   if(editorMenuPanels.ToggleWindow("Source control"))return;
   wideReview=!wideReview;Layout();
   if(wideReview&&firstDiff!=null&&!gitDiff.IsVisible)firstDiff();
   else if(!wideReview)HideReview();
   var button=(Button)head.Children[1];ChangeGlyph(button,wideReview?"shrink":"expand",15,wideReview?"Restore layout":"Expand review");
  },28,28,Clear,wideReview?"Restore layout":"Expand review",15),Dock.Right);
  Button more=null;
  more=Put(head,Btn("more","",()=>RemoteMenu(more),28,28,Clear,info.Origin?"Fetch, pull or push":"Connect origin",17),Dock.Right);
  Put(head,Btn("refresh-cw","",()=>ReadDock(history),28,28,Clear,"Refresh repository",15),Dock.Right);
  Put(head,Txt("Source control",15,true));
  Put(dock,Rule(),Dock.Top).Margin=new Thickness(0,8,0,8);
  var views=Put(dock,new DockPanel{Height=30},Dock.Top);
  Put(views,Btn("diff",items.Count.ToString(),()=>{if(history){gitSelected=null;ReadDock(false);}},59,30,history?Clear:Active,"Changes"),Dock.Left,6);
  Put(views,Btn("history","",()=>{if(!history){gitSelected=null;ReadDock(true);}},32,30,history?Active:Clear,"Commit history"),Dock.Left,5);
  Put(views,Btn("box","",ToggleRight,32,30,Clear,"Project settings"),Dock.Left);
  var viewName=Put(views,Word(history?"History":"Changes",Muted,12));viewName.HorizontalAlignment=HorizontalAlignment.Right;viewName.Margin=new Thickness(0,0,5,0);
  var pickers=Put(dock,new DockPanel{Height=32,Margin=new Thickness(0,10,0,0)},Dock.Top);
  var branch=Picker(pickers,"git-branch",info.Branch,111,BranchMenu);DockPanel.SetDock(branch,Dock.Right);
  branch.Margin=new Thickness(6,0,0,0);
  Picker(pickers,"repo",P.Name,double.NaN,RepoMenu).ToolTip=P.Git.Root;
  var foot=Put(dock,new DockPanel{Height=34,Margin=new Thickness(0,6,0,0)},Dock.Bottom);
  Button remote=null;
  remote=Put(foot,Btn(info.Origin?"upload":"link",info.Origin?(info.Published?"Push":"Publish branch"):"Connect",()=>{if(info.Origin)PushBranch();else RemoteMenu(remote);},info.Origin&&!info.Published?126:102,29,Raised,info.Origin?"Push current branch":"Connect origin",14),Dock.Right);
  remote.IsEnabled=!info.Origin||info.Branches.Contains(info.Branch);
  Put(foot,Word(info.Staged+" staged  ·  "+(items.Count-info.Staged)+" unstaged",Muted,12));
  Put(dock,Rule(),Dock.Bottom).Margin=new Thickness(0,5,0,0);
  if(!history)CommitForm(dock);
  var list=new StackPanel();var scroll=new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden};
  Action preferred=null;firstDiff=null;
  if(history){
   var label=Put(dock,Word(gitLog.Count+(gitLog.Count==1?" recent commit":" recent commits"),Muted,12),Dock.Top);
   label.Margin=new Thickness(4,14,0,6);
   foreach(var entry in gitLog){
    Button b=null;Action select=()=>PreviewGit(b,bar,null,entry);
    b=Put(list,Btn("","",select,double.NaN,55,Clear,entry.Subject));
    b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.Padding=new Thickness(9,0,9,0);
    var body=new StackPanel();b.Content=body;
    Put(body,new FadeClip(Word(entry.Subject,Ink,13),entry.Subject));
    var sub=Put(body,Row());sub.Margin=new Thickness(0,4,0,0);
    Put(sub,Word(entry.Id.Substring(0,7),Sun,12),Dock.Left,10).FontFamily=Mono;
    Put(sub,Word(entry.Date,Muted,12));
    if(firstDiff==null)firstDiff=select;
   }
  }else{
   var all=items.Where(c=>!c.IsStaged&&!c.Blocked&&!c.Conflict&&c.Kind!="Disk"&&c.Mark!="D"&&GitRepo.Supported(c.File)).ToArray();
   var toolbar=Put(dock,new DockPanel{Height=32},Dock.Top);
   var group=Put(toolbar,TickBox(all.Length>0?"Stage all eligible files":"Unstage all",all.Length==0&&info.Staged>0,()=>StageAll(all)),Dock.Left,7);
   group.IsEnabled=all.Length+info.Staged>0;StyleTick(group,all.Length==0&&info.Staged>0,all.Length>0&&info.Staged>0);
   Put(toolbar,Btn("sort","",()=>{sortByPath=!sortByPath;RenderGit();},27,28,sortByPath?Active:Clear,sortByPath?"Sort by name":"Sort by path",15),Dock.Right);
   Put(toolbar,Btn("restore","",UnstageAll,27,28,Clear,"Unstage all",15),Dock.Right).IsEnabled=info.Staged>0;
   Put(toolbar,Txt(items.Count+(items.Count==1?" change":" changes"),13,true),Dock.Left,9);
   Put(toolbar,Word(info.Staged+" staged",Muted,12));
   foreach(var change in items.OrderBy(c=>sortByPath?c.File:Path.GetFileName(c.File)).ThenBy(c=>c.IsStaged)){
    var b=ChangeRow(list,change,bar);
    Action select=()=>PreviewGit(b,bar,change,null);
    if(firstDiff==null)firstDiff=select;
    if(preferredName==change.File&&preferred==null)preferred=select;
   }
  }
  if(firstDiff==null){
   var empty=Put(list,new StackPanel{Margin=new Thickness(4,32,4,4)});
   var glyph=Put(empty,Icon(history?"history":"circle-check",24,history?Sun:Green));glyph.HorizontalAlignment=HorizontalAlignment.Center;
   var title=Put(empty,Word(history?"No commits yet":"Working tree clean",Muted,13));title.HorizontalAlignment=HorizontalAlignment.Center;title.Margin=new Thickness(0,10,0,0);
  }
  Put(dock,scroll);gitDock.Child=dock;
  if(preferred!=null)preferred();else if((history||wideReview)&&firstDiff!=null)firstDiff();
 }
}
