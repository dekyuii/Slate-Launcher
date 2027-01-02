using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using System.Linq;
using System.IO;
using System.IO.Compression;
using System.Threading;
using System.Threading.Tasks;

partial class Slate {
 new static string Language(string n){return PlatformEditor.Language(n)??(n.EndsWith(".md")?"Markdown":"Text");}
 void Run(){CheckMod();}
 void RunEntry(){OpenPart(ModProject.MainFile(P.Platform,P.Files));}
 void NewModule(){NewModSource();}
 void Library(int pageIndex=0){ModGuide();}
 void Build(){ExportMod();}

 static void WriteArchive(Project project,Stream stream){
  using(var zip=new ZipArchive(stream,ZipArchiveMode.Create,true)){
   Action<string,bool> add=(path,folder)=>{
    if(path.Contains("\\")||path.Contains(":")||path.Split('/').Any(s=>s==""||s=="."||s==".."))throw new InvalidDataException("Invalid project path");
    var entry=zip.CreateEntry(folder?path+"/":path);
    if(!folder)using(var w=new StreamWriter(entry.Open(),new UTF8Encoding(false)))w.Write(project.Files[path]);
   };
   foreach(var dir in project.Folders.Distinct())add(dir,true);
   foreach(var name in project.Files.Keys)add(name,false);
  }
 }
 void ExportProject(){
  var d=new Microsoft.Win32.SaveFileDialog{Title="Export project",Filter="ZIP archive|*.zip",FileName=string.Concat(P.Name.Split(Path.GetInvalidFileNameChars()))+".zip"};
  if(d.ShowDialog(this)!=true)return;
  try{using(var m=new MemoryStream()){WriteArchive(P,m);File.WriteAllBytes(d.FileName,m.ToArray());}Log("Exported "+P.Files.Count+" files");Notify("Project exported");}
  catch(Exception ex){Announce("Editor",ex.Message,NoticeState.Error);}
 }
}
