using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Linq;
using System.IO;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Rendering;

class GitColors:DocumentColorizingTransformer {
 protected override void ColorizeLine(DocumentLine line){
  if(line.Length==0)return;
  var text=CurrentContext.Document.GetText(line);
  string key=text.StartsWith("@@")?"Hunk":text.StartsWith("diff --git")||text.StartsWith("+++ ")||text.StartsWith("--- ")?"Muted":text[0]=='+'?"Addition":text[0]=='-'?"Removal":null;
  if(key!=null)ChangeLinePart(line.Offset,line.EndOffset,e=>e.TextRunProperties.SetForegroundBrush(Slate.B(key)));
 }
}

partial class Slate {
 bool gitBusy;
 int gitPreview;
 readonly Dictionary<string,string> drafts=new Dictionary<string,string>();
 GitSnapshot gitStatus;
 List<GitCommit> gitLog;
 TextEditor gitViewer;
 string gitSelected;
 Button gitAction,gitDisk;
 TextBlock gitTitle;
 Button gitActiveRow;
 Project gitProject;
 void GitRow(){
  if(P.Git==null)return;
  var row=LabelRow("Git");
  var b=Put(row,Btn("git-branch","Changes",GitView,112,30,Clear,P.Git.Root),Dock.Right);
  b.HorizontalContentAlignment=HorizontalAlignment.Right;
 }
 void GitView(){
  if(gitBusy)return;
  if(overlay!=null)CloseLayer();
  gitSelected=null;HideReview();ShowSource();
  if(P.Git==null)GitWelcome();else ReadDock(false);
 }
 void GitWelcome(){
  gitProject=P;
  var dock=new DockPanel();var header=Put(dock,new DockPanel{Height=32},Dock.Top);
  Put(header,Btn("x","",HideSource,28,28,Clear,"Close source control"),Dock.Right);
  Put(header,Txt("Source control",16,true));
  Put(dock,Rule(),Dock.Top).Margin=new Thickness(0,8,0,0);
  var body=Put(dock,new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8,0,8,18)});
  var icon=Put(body,Icon("git-branch",32,Sun));icon.HorizontalAlignment=HorizontalAlignment.Center;
  var title=Put(body,Txt(P.Name,17,true));title.HorizontalAlignment=HorizontalAlignment.Center;title.Margin=new Thickness(0,12,0,4);
  var note=Put(body,Word("Start tracking this project or open an existing repository.",Muted,13));
  note.TextWrapping=TextWrapping.Wrap;note.TextAlignment=TextAlignment.Center;note.LineHeight=20;note.Margin=new Thickness(0,4,0,20);
  Put(body,Btn("folder-open","Open repository",()=>ChooseGit(false),double.NaN,34,Accent));
  Put(body,Btn("plus","Create repository",()=>ChooseGit(true),double.NaN,34,Raised)).Margin=new Thickness(0,8,0,8);
  Put(body,Btn("link","Clone from URL",CloneGit,double.NaN,32,Clear));
  var trust=Put(body,Word("Open trusted repositories only. Git may run configured hooks and filters.",Muted,12));
  trust.Margin=new Thickness(0,20,0,0);trust.TextWrapping=TextWrapping.Wrap;trust.TextAlignment=TextAlignment.Center;
  gitDock.Child=dock;
 }
 void ChooseGit(bool create){
  if(gitBusy)return;
  if(create&&P.Git!=null){Notify("This project already has a repository.");return;}
  using(var picker=new System.Windows.Forms.FolderBrowserDialog{
   Description=create?"Choose an empty folder for "+P.Name:"Choose a trusted Git repository. Git may run configured hooks and filters.",
   ShowNewFolderButton=create
  }){
   if(picker.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;
   OpenGit(picker.SelectedPath,create);
  }
 }
 void OpenGit(string path,bool create,string url=null){
  var repo=new GitRepo(path.TrimEnd('\\','/')+Path.DirectorySeparatorChar);
  var exists=state.Projects.FindIndex(p=>p.Git!=null&&Eq(p.Git.Root,repo.Root));
  if(exists>=0){if(state.Index!=exists)Switch(exists);GitView();return;}
  GitRefresh(async()=>{
   if(create){
    await Task.Run(()=>repo.Init());
    P.Git=new GitLink{Root=repo.Root};
   }else{
    if(url!=null)await Task.Run(()=>repo.Clone(url));
    var files=await Task.Run(()=>repo.Files());
    var link=repo.Link(files);
    Add(new DirectoryInfo(repo.Root).Name,files);
    P.Git=link;
   }
   gitSelected=null;Settings();Persist();
  });
 }
 void DisconnectGit(){
  if(!Confirm("Disconnect this repository? The editor copy, repository files and Git history will all be kept."))return;
  HideSource();P.Git=null;gitProject=null;gitStatus=null;gitLog=null;
  CloseLayer();Settings();Persist();Notify("Disconnected repository");
 }
 void GitRefresh(Func<Task> operation=null,bool history=false){
  if(!gitBusy)RunGit(operation,history);
 }
 async void RunGit(Func<Task> operation,bool history){
  await GitWork(operation,history);
 }
 async Task GitWork(Func<Task> operation,bool history){
  if(gitBusy)return;
  gitBusy=true;gitPreview++;dockRead++;
  var progress=overlay!=null;
  if(overlay==null){
   var wait=new StackPanel();var row=Put(wait,Row());
   var mark=Put(row,Icon("loader-circle",18,Sun),Dock.Left,10);Spin(mark);Put(row,Txt("Reading repository…"));
   Layer(wait,238);
  }
  var current=overlay;current.Child.IsEnabled=false;
  Border busy=null;
  if(progress){
   var row=Row();var mark=Put(row,Icon("loader-circle",18,Sun),Dock.Left,10);
   Spin(mark);Put(row,Txt("Updating repository…",13));
   busy=Put(surface,Box(row,14,"Dialog",10));busy.HorizontalAlignment=HorizontalAlignment.Center;
   busy.VerticalAlignment=VerticalAlignment.Center;Panel.SetZIndex(busy,160);
   current.Child.Opacity=.62;Reveal(busy,0,3,0,120);
  }
  string error=null;
  try{
   if(operation!=null)await operation();
   var link=P.Git;var copy=new Dictionary<string,string>(P.Files);
   var repo=new GitRepo(link.Root);
   var info=await Task.Run(()=>repo.Status(link,copy));
   var log=history?await Task.Run(()=>repo.History()):null;
   gitProject=P;gitStatus=info;gitLog=log;
  }catch(Exception ex){error=ex.GetBaseException().Message;}
  finally{gitBusy=false;current.Child.IsEnabled=true;current.Child.Opacity=1;if(busy!=null)surface.Children.Remove(busy);}
  if(overlay!=current)return;
  if(error!=null){
   if(testing)throw new Exception(error);
   GitError(error);return;
  }
  CloseLayer();ShowSource();RenderGit();
 }
 void GitError(string message){
  var box=new StackPanel();var head=Put(box,new DockPanel());
  Put(head,Btn("x","",CloseLayer,32,32,Clear,"Close"),Dock.Right);
  Put(head,Icon("triangle-alert",18,Red),Dock.Left,10);Put(head,Txt("Git needs attention",16,true));
  var reason=Word(message.Trim(),Ink,13);reason.TextWrapping=TextWrapping.Wrap;reason.LineHeight=20;
  Put(box,new ScrollViewer{Content=reason,MaxHeight=202,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,Margin=new Thickness(0,12,0,20)});
  var row=Put(box,Row());row.HorizontalAlignment=HorizontalAlignment.Right;
  if(P.Git!=null)Put(row,Btn("unlink","Disconnect",DisconnectGit,118,32,Raised),Dock.Left,8);
  Put(row,Btn("refresh-cw",P.Git!=null?"Refresh":"Go back",GitView,110,32,Accent));
  Layer(box,470);
 }
 void ApplyCheckout(Dictionary<string,string> files){
  P.Files=files;P.Git=new GitRepo(P.Git.Root).Link(files);
  P.Folders=new List<string>();Normalize(P);
  string file=files.ContainsKey(P.File)?P.File:files.Keys.FirstOrDefault(IsSource)??files.Keys.FirstOrDefault()??"";
  docs.Clear();gitSelected=null;RefreshFiles(file);
 }
 void BranchMenu(Button anchor){
  var opts=new List<KeyValuePair<string,Action>>();
  Action<string,bool> change=(name,create)=>{
   var repo=new GitRepo(P.Git.Root);var link=P.Git;var copy=new Dictionary<string,string>(P.Files);
   GitRefresh(async()=>{
    var files=await Task.Run(()=>repo.SwitchBranch(link,copy,name,create));
    ApplyCheckout(files);Log("Switched to "+name);
   });
  };
  if(gitStatus.CanSwitch){
   opts.Add(ActPair("Create branch…",()=>AskPanel("Create branch","feature/",name=>change(name,true))));
   foreach(string branch in gitStatus.Branches.Where(s=>s!=gitStatus.Branch))opts.Add(ActPair(branch,()=>change(branch,false)));
  }else opts.Add(ActPair(gitStatus.Head==""?"Commit first to create a branch":"Commit and sync before switching",()=>{}));
  opts.Add(ActPair("Open another repository…",()=>ChooseGit(false)));
  opts.Add(ActPair("Disconnect repository",DisconnectGit));
  Popup(anchor,opts);
 }
 static KeyValuePair<string,Action> ActPair(string label,Action act){return new KeyValuePair<string,Action>(label,act);}
 void GitStage(GitChange item){
  if(!CurrentEdit(item))return;
  var repo=new GitRepo(P.Git.Root);var status=gitStatus;
  if(item.Kind=="Slate"&&item.Local==null&&!Confirm("Delete "+item.File+" from the repository folder and stage the deletion?"))return;
  GitRefresh(async()=>{
   if(item.IsStaged)await Task.Run(()=>repo.Unstage(status,item));
   else{
    await Task.Run(()=>{repo.EnsureCurrent(status);repo.Stage(item);});
    if(item.Kind=="Slate"){P.Git=P.Git.With(item.File,item.Local);Persist();}
   }
  });
 }
 void GitUseDisk(GitChange item){
  if(!CurrentEdit(item))return;
  if(item.Conflict&&!Confirm("Replace the Slate copy of "+item.File+" with the version on disk? Your current copy will remain in Saved revisions."))return;
  GitRefresh(async()=>{
   var repo=new GitRepo(P.Git.Root);string text;
   var files=await Task.Run(()=>repo.Files());files.TryGetValue(item.File,out text);
   if(text!=item.Disk)throw new Exception("The file changed since the preview. Refresh to review it.");
   if(item.Local!=null)P.Revisions.Insert(0,new Revision{Name=item.File,Text=item.Local,Stamp=DateTime.Now.ToString("HH:mm:ss")});
   if(text==null)P.Files.Remove(item.File);else P.Files[item.File]=text;
   P.Git=P.Git.With(item.File,text);docs.Remove(item.File);RefreshFiles(P.File);
  });
 }
 void GitCommitNow(string message){
  if(string.IsNullOrWhiteSpace(message))return;
  var status=gitStatus;var repo=new GitRepo(P.Git.Root);
  bool amend=status.Head!=""&&amendHead==status.Head;
  if(amend&&!Confirm("Replace the last commit on "+status.Branch+"? This rewrites its history."))return;
  Action<string,string> commit=(name,email)=>GitRefresh(async()=>{
   await Task.Run(()=>repo.Commit(status,message,name,email,amend));
   drafts.Remove(P.Identity);amendHead=null;gitSelected=null;
   Log("Committed "+status.Staged+" staged "+(status.Staged==1?"file":"files")+" on "+status.Branch);
   Notify("Commit created");
  });
  if(!string.IsNullOrWhiteSpace(status.Author)&&!string.IsNullOrWhiteSpace(status.Email)){commit(null,null);return;}
  var pane=new StackPanel();Put(pane,Txt("Commit author",17,true));
  Put(pane,Word("These details apply to this commit only.",Muted)).Margin=new Thickness(0,8,0,4);
  var nameField=Search(pane,"Author name",()=>{});nameField.Text=status.Author;
  var emailField=Search(pane,"Author email",()=>{});emailField.Text=status.Email;
  var row=Put(pane,Row());row.HorizontalAlignment=HorizontalAlignment.Right;
  Put(row,Btn("left","Back",GitView,76,34,Raised),Dock.Left,8);
  Put(row,Btn("check","Commit",()=>{
   string name=nameField.Text.Trim(),email=emailField.Text.Trim();
   if(name==""||!email.Contains("@")){Notify("Enter the author name and email.");return;}
   commit(name,email);
  },108,34,Accent));
  Layer(pane,390);nameField.Focus();
 }
}

partial class Slate {
 async void PreviewGit(Button row,DockPanel bar,GitChange item,GitCommit entry){
  if(gitBusy||gitProject!=P)return;
  if(expanded)Expand();
  int ticket=++gitPreview;
  if(gitActiveRow!=null)gitActiveRow.Background=B(Clear);
  row.Background=B("TreePick");gitActiveRow=row;
  gitDiff.Visibility=Visibility.Visible;editor.Visibility=Visibility.Hidden;
  var repo=new GitRepo(P.Git.Root);
  bar.Children.Remove(gitAction);bar.Children.Remove(gitDisk);
  if(item!=null){
   gitSelected=item.File;
   string label=item.IsStaged?"Unstage":item.Kind=="Slate"?(item.Local==null?"Delete & stage":"Save & stage"):"Stage";
   gitAction=Btn(item.IsStaged?"minus":"plus",label,()=>GitStage(item),item.Kind=="Slate"?148:100,30,Raised);
   gitAction.Visibility=item.Conflict||item.Blocked||item.Kind=="Disk"?Visibility.Collapsed:Visibility.Visible;
   gitDisk=Btn("","Use disk",()=>GitUseDisk(item),80,30,Clear,"Load the working tree version into Slate");
   gitDisk.Visibility=item.External&&!item.Blocked?Visibility.Visible:Visibility.Collapsed;
   DockPanel.SetDock(gitAction,Dock.Right);DockPanel.SetDock(gitDisk,Dock.Right);
   bar.Children.Insert(1,gitAction);bar.Children.Insert(2,gitDisk);gitAction.Margin=new Thickness(0,0,5,0);
   gitTitle.Text=Path.GetFileName(item.File);gitTitle.ToolTip=item.File;
  }else{gitTitle.Text=entry.Id.Substring(0,8)+"   "+entry.Author;gitTitle.ToolTip=entry.Subject;}
  var viewer=gitViewer;
  ScrollFades.Cancel(ScrollFades.First<ScrollViewer>(viewer));
  viewer.Text="Loading diff…";
  try{
   string change=await Task.Run(()=>item==null?repo.Inspect(entry):repo.Diff(item));
   if(ticket!=gitPreview||viewer!=gitViewer)return;
   if(item!=null){
    int at=change.IndexOf("@@",StringComparison.Ordinal);if(change.StartsWith("diff --git")&&at>=0)change=change.Substring(at);
    string note=item.Conflict?"Both copies changed. Use disk or keep editing in Slate.":item.Blocked?"Unmerged file. Resolve this conflict in Git.":item.Kind=="Slate"?"Editor changes compared with the file on disk":item.External?"The disk version differs from your editor copy.":"";
    if(note!="")change=note+"\n\n"+change;
   }
   if(change.Length>80000)change=change.Substring(0,80000)+"\n\nPreview truncated.";
   viewer.Text=string.IsNullOrWhiteSpace(change)?"No text differences.":change;
   viewer.ScrollToHome();
  }catch(Exception ex){if(ticket==gitPreview&&viewer==gitViewer)viewer.Text=ex.GetBaseException().Message;}
 }
}


partial class Slate {
 void StageEdits(GitChange[] edits){
  if(edits.Any(e=>!CurrentEdit(e)))return;
  if(!Confirm("Save and stage "+edits.Length+" edited files in "+P.Git.Root+"? Deletions, conflicts and disk-only changes are excluded."))return;
  var repo=new GitRepo(P.Git.Root);var selected=gitStatus;var link=P.Git;
  GitRefresh(async()=>{
   P.Git=await Task.Run(()=>{
    repo.EnsureCurrent(selected);repo.StageBatch(edits);
    var copy=new GitLink{Root=link.Root,Baseline=new Dictionary<string,string>(link.Baseline)};
    foreach(var c in edits)copy.Baseline[c.File]=GitRepo.Version(c.Local);
    return copy;
   });
   Persist();
  });
 }
 static string CheckRemote(string value){return GitRepo.Https(value)?null:"Use an HTTPS repository URL without a username, token, or query.";}
 void CloneGit(){
  AskPanel("Clone a trusted Git repository","https://",url=>{
   using(var picker=new System.Windows.Forms.FolderBrowserDialog{Description="Choose an empty destination for the clone",ShowNewFolderButton=true}){
    if(picker.ShowDialog()==System.Windows.Forms.DialogResult.OK)OpenGit(picker.SelectedPath,false,url);
   }
  },"Clone",CheckRemote);
 }
 void RemoteMenu(Button anchor){
  var link=P.Git;var repo=new GitRepo(link.Root);var status=gitStatus;
  if(!status.Origin){
   AskPanel("Connect origin","https://",url=>GitRefresh(async()=>{
    await Task.Run(()=>repo.Connect(url));Log("Connected origin");
   }),"Connect",CheckRemote);
   return;
  }
  var menu=new List<KeyValuePair<string,Action>>();
  menu.Add(ActPair("Fetch origin",()=>GitRefresh(async()=>{
   await Task.Run(()=>repo.Fetch());Log("Fetched origin");Notify("Fetched origin");
  })));
  if(status.Branches.Contains(status.Branch)){
   menu.Add(ActPair("Pull current branch",()=>{
    if(!status.CanSwitch){Notify("Commit and sync changes before pulling.");return;}
    if(!Confirm("Fast-forward "+status.Branch+" from origin and update the editor files?"))return;
    var workspace=new Dictionary<string,string>(P.Files);
    GitRefresh(async()=>{
     var files=await Task.Run(()=>repo.Pull(link,workspace,status));
     ApplyCheckout(files);Log("Pulled "+status.Branch+" from origin");Notify("Branch up to date");
    });
   }));
   menu.Add(ActPair("Push current branch…",PushBranch));
  }
  Popup(anchor,menu);
 }
 void PushBranch(){
  var repo=new GitRepo(P.Git.Root);var status=gitStatus;
  GitRefresh(async()=>{
    string dest=await Task.Run(()=>repo.PushTarget());
    string display=System.Text.RegularExpressions.Regex.Replace(dest,@"(://)[^/]*@","$1");
    display=display.Split('?','#')[0];
    if(!Confirm("Push committed changes from "+status.Branch+" to the same branch on origin?\n\n"+display+"\n\nThis will update the remote repository."))return;
    await Task.Run(()=>repo.Push(status,dest));Log("Pushed "+status.Branch+" to origin");Notify("Push complete");
  });
 }
}