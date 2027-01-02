using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Collections.Generic;
using System.IO;

partial class Slate {
 int fileGroup;
 Button typeFilter;
 string[] groups={"All files","Sources","Data and configuration","Documentation","Other files"};
 static int GroupOf(string path){
  var g=FileGlyph(path);
  if(PlatformEditor.IsScript(path))return 1;
  if(PlatformEditor.Language(path)=="Gradle"||g=="file-json"||g=="file-data"||g=="file-git")return 2;
  return g=="file-md"||g=="file-text"?3:4;
 }
 void FilterTypes(){
  Popup(typeFilter,groups.Select((g,i)=>ActPair((fileGroup==i?"✓  ":"    ")+g,()=>{
   fileGroup=i;typeFilter.Background=B(i==0?Clear:Active);
   typeFilter.ToolTip=i==0?"Filter by type":groups[i];Tree();
  })));
 }
 void ExplorerFilter(DockPanel parent,DockPanel top){
  filter=Search(parent,"Search files",Tree,0,"search",true);
  var line=(DockPanel)((Grid)filter.Parent).Parent;
  var part=(Border)line.Parent;part.Height=SlateTokens.RowHeight;part.Padding=new Thickness(8,0,4,0);part.Margin=new Thickness(0,8,0,8);
  typeFilter=Btn("filter","",FilterTypes,25,25,Clear,"Filter by type",14);
  DockPanel.SetDock(typeFilter,Dock.Right);line.Children.Insert(1,typeFilter);
  top.Margin=new Thickness(0,0,0,8);HeaderSearch(top,part,filter,"Search files");
 }
 void ExplorerItem(Button b,string name,int depth,bool picked){
  b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
  b.VerticalContentAlignment=VerticalAlignment.Stretch;
  b.Padding=new Thickness(0);
  var line=(StackPanel)b.Content;
  var label=line.Children.OfType<TextBlock>().First();label.FontSize=13;label.Foreground=B(ItemColor(name,false,false));
  var grid=new Grid{Height=TreeHeight};b.Content=grid;
  Put(grid,new FadeClip(line,name)).Margin=new Thickness(4+depth*TreeIndent+DisclosureSize+DisclosureGap,0,4,0);
  var mark=Put(grid,Word("",Muted,11));mark.HorizontalAlignment=HorizontalAlignment.Right;mark.Margin=new Thickness(0,0,8,0);mark.FontFamily=Mono;
  ApplyFileMark(b,name);PaintFile(b,picked);
 }
 void PaintFile(Button b,bool picked){
  b.Background=B(picked?"TreePick":Clear);
 }
}

partial class Slate {
 readonly Dictionary<string,GitChange> fileMarks=new Dictionary<string,GitChange>();
 void UpdateFileMarks(GitSnapshot status){
  fileMarks.Clear();
  if(status!=null)foreach(var change in status.Changes.OrderByDescending(c=>c.IsStaged))fileMarks[change.File]=change;
  foreach(var item in fileRows)ApplyFileMark(item.Value,item.Key);
 }
 void ApplyFileMark(Button row,string path){
  var parts=(Grid)row.Content;var label=(TextBlock)parts.Children[1];
  var clip=(FadeClip)parts.Children[0];GitChange c;
  bool visible=fileMarks.TryGetValue(path,out c);
  label.Text=visible?c.Mark:"";
  if(visible)label.Foreground=B(StatusTint(c));
  clip.Margin=new Thickness(clip.Margin.Left,0,visible?24:4,0);
 }
}
