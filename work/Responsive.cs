using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Linq;
using System.IO;
using System.Threading;

// Copy mutable collections on the UI thread. File contents are immutable strings.
partial class Project {
 internal Project ForSave(){
  var copy=(Project)MemberwiseClone();
  copy.Folders=Folders==null?null:Folders.ToList();
  copy.Files=new Dictionary<string,string>(Files);
  copy.Tabs=Tabs.ToList();copy.Pinned=Pinned.ToList();
  copy.Revisions=Revisions.Select(r=>new Revision{Name=r.Name,Text=r.Text,Stamp=r.Stamp}).ToList();
  return copy;
 }
}
partial class Trashed {
 internal Trashed ForSave(){
  var copy=(Trashed)MemberwiseClone();
  copy.Payload=Payload.ForSave();copy.Order=Order==null?null:Order.ToList();
  return copy;
 }
}
partial class State {
 internal State ForSave(){
  var copy=(State)MemberwiseClone();
  copy.DarkStyle=DarkStyle.Clone();copy.IndigoStyle=IndigoStyle.Clone();
  copy.Keys=new Dictionary<string,string>(Keys);copy.Layouts=Layouts.ToList();copy.Recent=Recent.ToList();copy.HistoryKeys=HistoryKeys.ToList();
  copy.Projects=Projects.Select(p=>p.ForSave()).ToList();
  copy.Bin=Bin.Select(t=>t.ForSave()).ToList();

  return copy;
 }
}
partial class Slate {
 readonly object fileLock=new object();
 int saveTicket,editTicket,checkTicket;
 void StoreState(State snapshot,int ticket){
  var json=Runner.Json().Serialize(snapshot);
  lock(fileLock){
   // A manual save or a more recent edit may have arrived while encoding.
   if(ticket!=Volatile.Read(ref saveTicket))return;
   Directory.CreateDirectory(Path.GetDirectoryName(data));
   File.WriteAllText(data+".tmp",json);
   if(File.Exists(data))File.Replace(data+".tmp",data,data+".bak");
   else File.Move(data+".tmp",data);
  }
 }
 void Persist(){
  StoreState(state,Interlocked.Increment(ref saveTicket));
  Sync("Saved",true);
 }
 async Task SaveEdits(){
  autosave.Stop();
  int pending=Interlocked.Increment(ref saveTicket),edit=editTicket;
  var snapshot=state.ForSave();
  var project=P;
  var source=snapshot.Projects[snapshot.Index];
  int check=++checkTicket;
  var doc=code.Document;
  string text=folds!=null&&doc.TextLength<=400000?doc.Text:null;
  if(findBox.Visibility==System.Windows.Visibility.Visible)CountMatches();
  try{
   await Task.Run(()=>StoreState(snapshot,pending));
   if(pending!=saveTicket||edit!=editTicket)return;
   Sync("Saved",true);
  }catch(Exception ex){
   if(pending==saveTicket){Sync("Unsaved",false);Announce("Editor","Autosave failed. "+ex.Message,NoticeState.Error);}
  }
  if(P!=project||edit!=editTicket)return;
  try{
   var result=await Task.Run(()=>new {
    issues=source.Watch?ModProject.Check(source):null,
    regions=text==null?null:FindFolds(text)
   });
   if(P!=project||edit!=editTicket)return;
   if(result.regions!=null&&code.Document==doc&&folds!=null)folds.UpdateFoldings(result.regions,-1);
   if(result.issues!=null&&check==checkTicket&&project.Watch&&pending==saveTicket){
    bool changed=!lists[1].SequenceEqual(result.issues);
    lists[1]=result.issues;
    RefreshCounts();
    if(changed&&page==1)ShowLogs();
   }
  }catch(Exception ex){if(check==checkTicket)Announce("Editor","Could not check files. "+ex.Message,NoticeState.Error);}
 }
 // Keep the tree and its scroll offset alive when only the active file changes.
 readonly Dictionary<string,Button> fileRows=new Dictionary<string,Button>();
 Project treeOwner;
 string[] treeNames,treeDirs;
 HashSet<string> treeClosed;
 string treeFile,treeTitle;
 void IndexExplorer(){
  fileRows.Clear();
  treeOwner=mode==0&&filter.Text==""?P:null;
  if(treeOwner==null)return;
  treeFile=P.File;treeTitle=P.Name;treeNames=P.Files.Keys.ToArray();
  treeDirs=P.Folders.ToArray();treeClosed=new HashSet<string>(collapsed);
 }
 void HighlightFile(){
  if(treeOwner!=P||mode!=0||filter.Text!=""||treeTitle!=P.Name||
    !treeClosed.SetEquals(collapsed)||!P.Files.Keys.SequenceEqual(treeNames)||!P.Folders.SequenceEqual(treeDirs)){
   Tree();return;
  }
  Button b;
  if(treeFile==P.File)return;
  if(!string.IsNullOrEmpty(treeFile)&&fileRows.TryGetValue(treeFile,out b))PaintFile(b,false);
  if(P.File!=""&&fileRows.TryGetValue(P.File,out b))PaintFile(b,true);
  treeFile=P.File;
 }
}
