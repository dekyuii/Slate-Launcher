using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Security.Cryptography;

// Links are immutable after publication. Saving the workspace never writes a checkout.
class GitLink {
 public string Root;
 public Dictionary<string,string> Baseline=new Dictionary<string,string>();
 public GitLink With(string path,string text){
  var next=new GitLink{Root=Root,Baseline=new Dictionary<string,string>(Baseline)};
  if(text==null)next.Baseline.Remove(path);else next.Baseline[path]=GitRepo.Version(text);
  return next;
 }
}
class GitChange {
 public string File,Kind,Mark,Disk,Local;
 public bool Conflict,External,Blocked;
 public int Added,Removed;
 public bool IsStaged{get{return Kind=="Staged";}}
}
class GitCommit {
 public string Id,Author,Subject,Date;
}
class GitSnapshot {
 public string Branch,Head,Index,Author,Email;
 public string[] Branches;
 public Dictionary<string,string> Disk;
 public List<GitChange> Changes=new List<GitChange>();
 public bool CanSwitch{get{return Head!=""&&Changes.Count==0;}}
 public int Staged{get{return Changes.Count(c=>c.IsStaged);}}
 public bool Unmerged,Origin,Published;
 internal Dictionary<string,string> Flags;
 internal Dictionary<string,GitChange> Totals;
 internal GitSnapshot RefreshCopy(){
  var copy=(GitSnapshot)MemberwiseClone();
  copy.Changes=new List<GitChange>();return copy;
 }
}
partial class GitRepo {
 internal static bool TestMode;
 public readonly string Root;
 static readonly UTF8Encoding Utf8=new UTF8Encoding(false,true);
 static readonly UTF8Encoding Output=new UTF8Encoding(false);
 public GitRepo(string path){Root=Path.GetFullPath(path);}
 public static string FindGit(){
  var bins=new List<string>();
  foreach(var prefix in new[]{Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs")})
   if(!string.IsNullOrWhiteSpace(prefix))bins.Add(Path.Combine(prefix,"Git","cmd"));
  bins.AddRange((Environment.GetEnvironmentVariable("PATH")??"").Split(';'));
  foreach(string item in bins){
   string folder=item.Trim().Trim('"');
   if(!Regex.IsMatch(folder,@"^[a-zA-Z]:[\\/]"))continue;
   try{var p=Path.Combine(folder,"git.exe");if(File.Exists(p))return p;}catch(ArgumentException){}
  }
  throw new InvalidOperationException("Install Git for Windows, then restart Slate.");
 }
 static string Quote(string s){
  if(s.IndexOf('\0')>=0)throw new ArgumentException("Invalid Git argument.");
  var b=new StringBuilder("\"");int slashes=0;
  foreach(char c in s){
   if(c=='\\'){slashes++;continue;}
   b.Append('\\',c=='"'?slashes*2+1:slashes);slashes=0;b.Append(c);
  }
  return b.Append('\\',slashes*2).Append('"').ToString();
 }
 static string Read(StreamReader stream,int limit){
  var buf=new char[8192];int n;var result=new StringBuilder();
  while((n=stream.Read(buf,0,buf.Length))>0)if(result.Length<limit)result.Append(buf,0,Math.Min(n,limit-result.Length));
  return result.ToString();
 }
 string Invoke(string input,bool acceptOne,params string[] args){
  var start=new ProcessStartInfo(FindGit(),"--no-pager "+(args[0]=="check-ignore"?"":"--literal-pathspecs ")+"-c color.ui=false -c core.quotePath=false "+string.Join(" ",args.Select(Quote))){
   WorkingDirectory=Root,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Output,StandardErrorEncoding=Output
  };
  foreach(string key in new[]{"GIT_DIR","GIT_WORK_TREE","GIT_COMMON_DIR","GIT_INDEX_FILE","GIT_OBJECT_DIRECTORY","GIT_ALTERNATE_OBJECT_DIRECTORIES","GIT_PREFIX","GIT_CONFIG_COUNT"})start.EnvironmentVariables.Remove(key);
  start.EnvironmentVariables["GIT_TERMINAL_PROMPT"]="0";start.EnvironmentVariables["GIT_OPTIONAL_LOCKS"]="0";
  start.EnvironmentVariables["GIT_NO_LAZY_FETCH"]="1";start.EnvironmentVariables["LC_ALL"]="C";
  if(TestMode){start.EnvironmentVariables["GIT_CONFIG_NOSYSTEM"]="1";start.EnvironmentVariables["GIT_CONFIG_GLOBAL"]="NUL";}
  using(var proc=Process.Start(start)){
   var stdout=Task.Run(()=>Read(proc.StandardOutput,4000001));
   var stderr=Task.Run(()=>Read(proc.StandardError,4096));
   var write=Task.Run(()=>{try{using(var pipe=proc.StandardInput.BaseStream){if(input!=null){var bytes=Utf8.GetBytes(input);pipe.Write(bytes,0,bytes.Length);}}}catch(IOException){}});
   if(!proc.WaitForExit(args.Any(a=>a=="clone"||a=="pull"||a=="fetch"||a=="push")?120000:30000)){try{proc.Kill();}catch(InvalidOperationException){}throw new Exception("Git timed out. Refresh the repository to check its state.");}
   if(!Task.WaitAll(new Task[]{stdout,stderr,write},5000))throw new Exception("Git did not close its output streams.");
   string output=stdout.Result;
   if(proc.ExitCode!=0&&!(acceptOne&&proc.ExitCode==1)){
    string msg=stderr.Result.Trim();if(msg=="")msg="Git "+args[0]+" failed. "+output.Trim();throw new Exception(Regex.Replace(msg,@"https?://[^\s]+","[remote URL]"));
   }
   if(output.Length>4000000&&!args.Contains("diff")&&!args.Contains("show"))throw new Exception("This repository is too large to list in Slate.");
   return output;
  }
 }
 internal string Run(params string[] args){return Invoke(null,false,args);}
 public static string Version(string text){
  if(text==null)return null;
  using(var h=SHA256.Create())return Convert.ToBase64String(h.ComputeHash(Utf8.GetBytes(text)));
 }
 public void Init(){
  if(Directory.EnumerateFileSystemEntries(Root).Any())throw new Exception("Choose an empty folder for the new repository.");
  Run("init","-b","main");
 }
 void VerifyRoot(){
  if(!Directory.Exists(Path.Combine(Root,".git"))&&!File.Exists(Path.Combine(Root,".git")))throw new Exception("Select the top folder of a Git working tree.");
  if(Run("rev-parse","--show-prefix").Trim()!="")throw new Exception("Open the root folder of the repository.");
 }
 public static bool Supported(string file){
  return Regex.IsMatch(file,@"\.(md|txt|json|csv|gitignore|gitattributes|java|gradle|kts|properties|js|ts|mcfunction|mcmeta|lang|toml)$",RegexOptions.IgnoreCase);
 }
 public string SafePath(string name){
  string path=Root;
  foreach(var part in name.Split('/')){
   if(part==""||part=="."||part==".."||part.EndsWith(".")||part.Trim()!=part||part.Equals(".git",StringComparison.OrdinalIgnoreCase)||Regex.IsMatch(part,@"^git~[0-9]+$",RegexOptions.IgnoreCase)||
     part.IndexOfAny(Path.GetInvalidFileNameChars())>=0||Regex.IsMatch(part,@"^(?:con|aux|nul|prn|com[1-9]|lpt[1-9])(?:\.|$)",RegexOptions.IgnoreCase))
    throw new Exception("Unsupported repository path. "+name);
   path=Path.Combine(path,part);
   try{
    if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new Exception("Slate skips symbolic links and junctions. "+name);
   }catch(FileNotFoundException){}catch(DirectoryNotFoundException){}
  }
  return path;
 }
 string ReadFile(string name){
  var path=SafePath(name);
  if(!File.Exists(path))return null;
  if(new FileInfo(path).Length>8000000)throw new Exception(name+" exceeds the 8 MB import limit.");
  string text=Utf8.GetString(File.ReadAllBytes(path));
  if(text.IndexOf('\0')>=0)throw new InvalidDataException("This file contains binary data.");
  return text.TrimStart('\uFEFF');
 }
 public Dictionary<string,string> Files(){
  VerifyRoot();var files=new Dictionary<string,string>();var insensitive=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  var names=Run("ls-files","--cached","--others","--exclude-standard","-z").Split('\0');
  int size=0;
  foreach(string name in names.Distinct().Where(Supported)){
   string value;
   try{value=ReadFile(name);}catch(DecoderFallbackException){continue;}catch(InvalidDataException){continue;}
   if(value==null)continue;
   if(!insensitive.Add(name))throw new Exception("Two files differ only by case. "+name);
   size+=Utf8.GetByteCount(value);
   if(size>8000000||files.Count>=1000)throw new Exception("Slate supports 1,000 text files up to 8 MB per project.");
   files[name]=value;
  }
  return files;
 }
 public GitLink Link(Dictionary<string,string> files){
  return new GitLink{Root=Root,Baseline=files.ToDictionary(f=>f.Key,f=>Version(f.Value))};
 }
 string Head(){return Invoke(null,true,"rev-parse","--verify","--quiet","HEAD").Trim();}
 string Index(){return Version(Run("ls-files","--stage","-z"));}
 public GitSnapshot Status(GitLink link,Dictionary<string,string> workspace){
  var s=new GitSnapshot{Disk=Files()};
  var flags=new Dictionary<string,string>();
  foreach(string item in Run("status","--porcelain=v1","-z","--no-renames","--untracked-files=all").Split('\0')){
   if(item.Length<4)continue;flags[item.Substring(3)]=item.Substring(0,2);
  }
  s.Head=Head();s.Branch=Invoke(null,true,"symbolic-ref","--quiet","--short","HEAD").Trim();
  if(s.Branch=="")s.Branch="Detached "+s.Head.Substring(0,Math.Min(8,s.Head.Length));
  s.Branches=Run("for-each-ref","--format=%(refname:short)","refs/heads").Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);
  s.Index=Index();
  s.Origin=Run("remote").Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Contains("origin");
  s.Flags=flags;
  MatchWorkspace(s,link,workspace);
  if(s.Staged>0){s.Author=Config("user.name");s.Email=Config("user.email");}
  ReadLineCounts(s);
  s.Totals=s.Changes.Where(c=>c.IsStaged||c.Kind=="Working tree").ToDictionary(c=>c.Kind+"/"+c.File);
  if(s.Origin&&s.Head!="")s.Published=Run("for-each-ref","--format=%(refname)","refs/remotes/origin/"+s.Branch).Trim()=="refs/remotes/origin/"+s.Branch;
  return s;
 }
 static void MatchWorkspace(GitSnapshot s,GitLink link,Dictionary<string,string> workspace){
  var flags=s.Flags;
  foreach(string path in flags.Keys.Union(workspace.Keys).Union(link.Baseline.Keys).Union(s.Disk.Keys).OrderBy(n=>n)){
   string xy,local,disk,old;
   if(!flags.TryGetValue(path,out xy))xy="  ";
   workspace.TryGetValue(path,out local);s.Disk.TryGetValue(path,out disk);link.Baseline.TryGetValue(path,out old);
   bool blocked=xy.Contains("U")||xy=="AA"||xy=="DD";
   bool external=local!=disk&&Version(disk)!=old;
   bool edit=local!=disk&&Version(local)!=old;
   if(blocked)s.Unmerged=true;
   if(xy[0]!=' '&&xy[0]!='?'&&!blocked)s.Changes.Add(new GitChange{File=path,Kind="Staged",Mark=xy[0].ToString(),Disk=disk,Local=local});
   if(edit||external||xy[1]!=' '||blocked){
    var m=new GitChange{File=path,Disk=disk,Local=local,External=external,Conflict=external&&edit,Blocked=blocked};
    m.Kind=blocked?"Unmerged":edit?"Slate":xy[1]!=' '?"Working tree":"Disk";
    m.Mark=blocked||m.Conflict?"!":edit?(local==null?"D":disk==null?"A":"M"):xy[1]=='?'?"U":xy[1]==' '?"↻":xy[1].ToString();
    s.Changes.Add(m);
   }
  }
 }
 // Editing text only changes the workspace side of the comparison.
 public static GitSnapshot LocalStatus(GitSnapshot prior,GitLink link,Dictionary<string,string> workspace){
  var next=prior.RefreshCopy();
  MatchWorkspace(next,link,workspace);
  foreach(var c in next.Changes){
   GitChange original;
   if(c.Kind=="Slate")CountEdit(c);
   else if(prior.Totals.TryGetValue(c.Kind+"/"+c.File,out original)){c.Added=original.Added;c.Removed=original.Removed;}
  }
  return next;
 }
 public List<GitCommit> History(){
  if(Head()=="")return new List<GitCommit>();
  string[] parts=Run("log","-40","-z","--format=%H%x00%an%x00%as%x00%s").Split('\0');
  var items=new List<GitCommit>();
  for(int i=0;i+3<parts.Length;i+=4)items.Add(new GitCommit{Id=parts[i],Author=parts[i+1],Date=parts[i+2],Subject=parts[i+3]});
  return items;
 }
 public string Inspect(GitCommit item){
  return Run("show","--no-ext-diff","--no-textconv","--format=%h  %s%n%an  ·  %as%n","--stat","--patch",item.Id,"--");
 }
 public string Diff(GitChange c){
  if(c.IsStaged)return Run("diff","--cached","--no-textconv","--no-ext-diff","--",c.File);
  if(c.Kind=="Disk")return "File changed outside Slate. Load the disk version to update the editor.\n\n"+(c.Disk??"File removed.");
  if(c.Kind=="Slate"){
   if(c.Disk==null)return Lines(c.Local,"+");
   if(c.Local==null)return Lines(c.Disk,"-");
   SafePath(c.File);
   return Invoke(c.Local,true,"diff","--no-index","--no-ext-diff","--no-textconv","--",c.File,"-");
  }
  if(c.Mark=="A"||c.Mark=="U")return c.Disk==null?"New file. Preview unavailable for this format.":Lines(c.Disk,"+");
  return Run("diff","--no-textconv","--no-ext-diff","--",c.File);
 }
 static string Lines(string text,string prefix){
  if(string.IsNullOrEmpty(text))return "Empty file";
  return prefix+text.Replace("\r\n","\n").Replace("\n","\n"+prefix);
 }
}

partial class GitRepo {
 public void Stage(GitChange change){StageBatch(new[]{change});}
 public void StageBatch(GitChange[] batch){
  VerifyRoot();
  if(batch.Length==0)throw new Exception("Choose changes first.");
  foreach(var item in batch){
   if(item.Kind=="Slate"&&(!Supported(item.File)||ReadFile(item.File)!=item.Disk))throw new IOException("Cannot save "+item.File+". Refresh to check the file type and contents.");
   if(item.Conflict||item.Blocked||item.Kind=="Disk"||item.IsStaged)throw new Exception("Refresh and resolve the file before staging.");
  }
  string paths=string.Join("\0",batch.Select(b=>b.File))+"\0";
  string ignored=Invoke(paths,true,"check-ignore","-z","--stdin");
  if(ignored.Length>0)throw new Exception("Ignored by Git. "+ignored.Split('\0')[0]);
  foreach(var change in batch)WriteChange(change);
  Invoke(paths,false,"add","-A","--pathspec-from-file=-","--pathspec-file-nul");
 }
 void WriteChange(GitChange change){
  var name=change.File;
  var path=SafePath(name);
  if(change.Kind=="Slate"){
   if(!Supported(name))throw new Exception("Save this file with a supported text extension before staging.");
   if(ReadFile(name)!=change.Disk)throw new IOException("The file changed on disk. Refresh before saving.");
   if(change.Local==null){
    if(change.Disk==null)throw new IOException("The file has already been removed.");
    File.Delete(path);
   }else{
    Directory.CreateDirectory(Path.GetDirectoryName(path));
    if(change.Disk==null){
     using(var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
     using(var w=new StreamWriter(f,Utf8))w.Write(change.Local);
    }else{
     string temp=Path.Combine(Path.GetDirectoryName(path),".slate-"+Guid.NewGuid().ToString("N")+".tmp");
     bool bom;
     using(var f=File.OpenRead(path))bom=f.ReadByte()==239&&f.ReadByte()==187&&f.ReadByte()==191;
     try{
      File.WriteAllText(temp,change.Local,new UTF8Encoding(bom,true));
      if(ReadFile(name)!=change.Disk)throw new IOException("The file changed during save. Refresh and review.");
      File.Replace(temp,path,null);
     }finally{if(File.Exists(temp))File.Delete(temp);}
    }
   }
  }else if(Supported(name)&&ReadFile(name)!=change.Disk)throw new IOException("The file changed. Refresh and review.");
 }
 public void Unstage(GitSnapshot status,GitChange change){
  VerifyRoot();EnsureCurrent(status);
  if(!change.IsStaged)throw new Exception("Choose a staged file.");
  if(status.Head=="")Run("rm","--cached","--",change.File);
  else Run("restore","--staged","--",change.File);
 }
 public void EnsureCurrent(GitSnapshot status){
  string head=Head(),branch=Invoke(null,true,"symbolic-ref","--quiet","--short","HEAD").Trim();
  if(branch=="")branch="Detached "+head.Substring(0,Math.Min(8,head.Length));
  if(head!=status.Head||branch!=status.Branch||Index()!=status.Index)throw new Exception("The branch or index has changed. Refresh before continuing.");
 }
 public string Config(string key){return Invoke(null,true,"config","--get",key).Trim();}
 public void Commit(GitSnapshot status,string message,string name=null,string email=null,bool amend=false){
  VerifyRoot();
  if(status.Staged==0||status.Unmerged||string.IsNullOrWhiteSpace(message))throw new Exception("Stage changes and enter a commit message.");
  EnsureCurrent(status);
  var args=new List<string>();
  if(name!=null)args.AddRange(new[]{"-c","user.name="+name,"-c","user.email="+email});
  args.Add("commit");
  if(amend){
   if(status.Head=="")throw new Exception("No commit to amend.");
   args.Add("--amend");
  }
  args.AddRange(new[]{"-F","-"});
  Invoke(message.Trim()+"\n",false,args.ToArray());
 }
 public Dictionary<string,string> SwitchBranch(GitLink link,Dictionary<string,string> workspace,string name,bool create){
  if(string.IsNullOrWhiteSpace(name)||name.StartsWith("-")||name.Contains("@{"))throw new Exception("Choose a valid branch name.");
  Run("check-ref-format","--branch",name);
  var status=Status(link,workspace);
  if(!status.CanSwitch)throw new Exception("Commit your changes and sync the editor before changing branches.");
  if(create)Run("switch","-c",name);
  else{
   if(!status.Branches.Contains(name))throw new Exception("Choose an existing local branch.");
   Run("switch","--no-guess",name);
  }
  return Files();
 }
}


partial class GitRepo {
 internal static bool Https(string input){
  Uri uri;
  return Uri.TryCreate(input,UriKind.Absolute,out uri)&&uri.Scheme=="https"&&uri.UserInfo==""&&uri.Query==""&&uri.Fragment==""&&uri.AbsolutePath!="/"&&!input.Any(char.IsWhiteSpace);
 }
 public void Clone(string source){
  if(!Https(source)&&!Directory.Exists(source))throw new Exception("Choose a repository URL without embedded credentials.");
  if(Directory.EnumerateFileSystemEntries(Root).Any())throw new Exception("Choose an empty destination folder.");
  Run("clone","--no-recurse-submodules","--",source,".");
  VerifyRoot();
 }
 public void Connect(string url){
  VerifyRoot();
  if(!Https(url))throw new Exception("Enter a valid HTTPS repository URL.");
  Run("remote","add","origin",url);
 }
 public void Fetch(){
  VerifyRoot();
  Run("fetch","--no-recurse-submodules","origin");
 }
 public string PushTarget(){
  VerifyRoot();
  string target=Run("remote","get-url","--push","--all","origin").Trim();
  if(target.Contains("\n")||target=="")throw new Exception("Choose a single push destination for origin in Git first.");
  return target;
 }
 public void Push(GitSnapshot snapshot,string target){
  if(PushTarget()!=target)throw new Exception("The destination changed. Review origin again.");
  EnsureCurrent(snapshot);
  if(snapshot.Head==""||Run("branch","--show-current").Trim()!=snapshot.Branch)throw new Exception("Check out a local branch before pushing.");
  Run("-c","remote.origin.mirror=false","push","--no-follow-tags","--recurse-submodules=no","origin",snapshot.Head+":refs/heads/"+snapshot.Branch);
 }
 public Dictionary<string,string> Pull(GitLink link,Dictionary<string,string> workspace,GitSnapshot expected){
  var status=Status(link,workspace);
  if(!status.CanSwitch||status.Head!=expected.Head||status.Branch!=expected.Branch||!status.Branches.Contains(status.Branch))
   throw new Exception("Commit outstanding changes and sync the editor before pulling.");
  Run("pull","--ff-only","--no-rebase","--no-recurse-submodules","origin","refs/heads/"+status.Branch);
  return Files();
 }
}


// Read Git's per-file statistics in batches. Unsaved edits are compared in
// memory so opening the dock never writes an editor buffer to the checkout.
partial class GitRepo {
 static string[] TextLines(string text){
  if(string.IsNullOrEmpty(text))return new string[0];
  text=text.Replace("\r\n","\n");
  if(text.EndsWith("\n"))text=text.Substring(0,text.Length-1);
  return text.Split('\n');
 }
 static void CountEdit(GitChange change){
  string[] a=TextLines(change.Disk),b=TextLines(change.Local);
  int first=0,n=a.Length,m=b.Length;
  while(first<n&&first<m&&a[first]==b[first])first++;
  while(first<n&&first<m&&a[n-1]==b[m-1]){n--;m--;}
  if((long)(n-first)*(m-first)>500000)return;
  int shared=0;
  if(n>first&&m>first){
   var line=new int[m-first+1];
   for(int i=first;i<n;i++){
    int prev=0;
    for(int j=first;j<m;j++){
     int k=j-first+1,old=line[k];
     line[k]=a[i]==b[j]?prev+1:Math.Max(old,line[k-1]);prev=old;
    }
   }
   shared=line[m-first];
  }
  change.Removed=n-first-shared;change.Added=m-first-shared;
 }
 void ReadLineCounts(GitSnapshot state){
  foreach(var change in state.Changes){
   if(change.Kind=="Slate")CountEdit(change);
   if(change.Mark=="U")change.Added=TextLines(change.Disk).Length;
  }
  foreach(var staged in new[]{false,true}){
   var group=state.Changes.Where(c=>c.IsStaged==staged&&(staged||c.Kind=="Working tree"&&c.Mark!="U")).ToDictionary(c=>c.File);
   if(group.Count==0)continue;
   var args=new List<string>{"diff","--no-renames","--no-textconv","--no-ext-diff","--numstat","-z"};
   if(staged)args.Add("--cached");
   foreach(var stat in Run(args.ToArray()).Split('\0')){
    string[] data=stat.Split(new[]{'\t'},3);GitChange c;
    if(data.Length!=3||!group.TryGetValue(data[2],out c))continue;
    int.TryParse(data[0],out c.Added);int.TryParse(data[1],out c.Removed);
   }
  }
 }
 public void UnstageBatch(GitSnapshot state,GitChange[] changes){
  VerifyRoot();EnsureCurrent(state);
  if(changes.Length==0||changes.Any(c=>!c.IsStaged))throw new Exception("Select staged files.");
  string files=string.Join("\0",changes.Select(c=>c.File))+"\0";
  if(state.Head=="")Invoke(files,false,"rm","--cached","--pathspec-from-file=-","--pathspec-file-nul");
  else Invoke(files,false,"restore","--staged","--pathspec-from-file=-","--pathspec-file-nul");
 }
}