using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.IO;
using ICSharpCode.AvalonEdit.Folding;
using ICSharpCode.AvalonEdit.Document;
using System.Windows.Documents;
partial class Slate {
 Border findBox,suggestions;
 TextBox findInput,replaceInput;
 TextBlock found;
 bool matchCase,regexMode,wholeWord;
 FoldingManager folds;
 Button caseButton,regexButton,wordButton;
 int suggestionIndex;
 List<Button> completions=new List<Button>();
 List<Action> choices=new List<Action>();
 Dictionary<TextDocument,int> positions=new Dictionary<TextDocument,int>();
 void PrepareFile(){
  ScrollFades.Cancel(ScrollFades.First<ScrollViewer>(code));
  HideCompletion();
  if(folds!=null){FoldingManager.Uninstall(folds);folds=null;}
  positions[code.Document]=code.CaretOffset;
  if(positions.Count>120)positions.Clear();
 }
 void ApplyFolds(){
  // AvalonEdit freezes these inputs. Supply disposable copies of the live palette.
  if(folds==null)return;
  FoldingMargin.SetFoldingMarkerBrush(code.TextArea,new SolidColorBrush(Palette.Sample("FoldMarker",state.DarkMode)));
  FoldingMargin.SetFoldingMarkerBackgroundBrush(code.TextArea,Brushes.Transparent);
  FoldingMargin.SetSelectedFoldingMarkerBrush(code.TextArea,new SolidColorBrush(Palette.Sample(Sun,state.DarkMode)));
  FoldingMargin.SetSelectedFoldingMarkerBackgroundBrush(code.TextArea,new SolidColorBrush(Palette.Sample("FoldFocus",state.DarkMode)));
 }
 void LoadFolds(){
  int pos;
  if(positions.TryGetValue(code.Document,out pos))code.CaretOffset=Math.Min(code.Document.TextLength,pos);
  if(PlatformEditor.Language(P.File)!=null){
   folds=FoldingManager.Install(code.TextArea);
   ApplyFolds();
   UpdateFolds();
  }
  if(code.CaretOffset>0)code.TextArea.Caret.BringCaretToView();
  CountMatches();
 }
 static readonly Regex BlockTokens=PlatformEditor.Tokens;
 void UpdateFolds(){
  if(folds==null||code.Document.TextLength>400000)return;
  folds.UpdateFoldings(FindFolds(code.Text),-1);
 }
 static NewFolding[] FindFolds(string text){
  var blocks=new List<NewFolding>();var starts=new Stack<int>();
  int offset=0;
  foreach(string line in text.Split('\n')){
   int end=offset+line.Length-(line.EndsWith("\r",StringComparison.Ordinal)?1:0);
   offset+=line.Length+1;
   foreach(Match hit in BlockTokens.Matches(line)){
    string t=hit.Value;
    if(t=="{"||t=="[")starts.Push(end);
    else if((t=="}"||t=="]")&&starts.Count>0){
     var start=starts.Pop();
     if(start<end)blocks.Add(new NewFolding(start,end){Name=" … "});
    }
   }
  }
  return blocks.GroupBy(f=>f.StartOffset).Select(g=>g.Last()).OrderBy(f=>f.StartOffset).ToArray();
 }
 void FoldAll(bool collapse){
  if(folds==null)return;
  UpdateFolds();
  foreach(var fold in folds.AllFoldings)fold.IsFolded=collapse;
 }
 void GoLine(){
  if(P.File=="")return;
  AskPanel("Go to line",code.TextArea.Caret.Line.ToString(),s=>Jump(P.File,int.Parse(s)),"Go",s=>{int n;return int.TryParse(s,out n)&&n>=1&&n<=code.Document.LineCount?null:"Choose a line from 1 to "+code.Document.LineCount;});
 }
 void Jump(string path,int number,int column=1){
  ScrollFades.Cancel(ScrollFades.First<ScrollViewer>(code));
  if(!P.Files.ContainsKey(path)){Notify("This file is no longer in the project.");return;}
  if(P.File!=path||expanded)Open(path);
  var line=code.Document.GetLineByNumber(Math.Max(1,Math.Min(number,code.Document.LineCount)));
  int pos=line.Offset+Math.Min(line.Length,Math.Max(0,column-1));
  RevealPosition(pos);code.Select(pos,0);code.CaretOffset=pos;code.ScrollToLine(line.LineNumber);code.Focus();
 }
 void RevealPosition(int offset){if(folds!=null)foreach(var f in folds.GetFoldingsContaining(offset).ToArray())f.IsFolded=false;}
 void AddLogLine(string message,Brush ink){
  var match=Regex.Match(message,@"^(.+?\.(?:mcmeta|json|java|js|mcfunction)):(\d+):",RegexOptions.IgnoreCase);
  int n;string path=match.Groups[1].Value;
  if(match.Success&&P.Files.ContainsKey(path)&&int.TryParse(match.Groups[2].Value,out n)){
   var link=new Hyperlink(new Run(" "+match.Value)){Foreground=ink,Cursor=Cursors.Hand,ToolTip="Go to line "+n,TextDecorations=TextDecorations.Underline};
   link.Click+=(s,e)=>Jump(path,n);logBody.Inlines.Add(link);
   logBody.Inlines.Add(new Run(message.Substring(match.Length)){Foreground=ink});
  }else logBody.Inlines.Add(new Run(" "+message){Foreground=ink});
 }
 void ToggleComment(){
  if(code.IsReadOnly)return;
  var lang=PlatformEditor.Language(P.File);
  if(lang=="JSON"){Notify("JSON does not support comments.");return;}
  string prefix=lang=="Function"?"#":lang==null?"--":"//";
  var d=code.Document;
  int start=d.GetLineByOffset(code.SelectionStart).LineNumber;
  int last=d.GetLineByOffset(code.SelectionStart+Math.Max(0,code.SelectionLength-1)).LineNumber;
  bool undo=Enumerable.Range(start,last-start+1).All(i=>Regex.IsMatch(d.GetText(d.GetLineByNumber(i)),@"^\s*(?:"+Regex.Escape(prefix)+"|$)"));
  using(d.RunUpdate()){
   for(int n=last;n>=start;n--){
    var line=d.GetLineByNumber(n);var text=d.GetText(line);int spaces=Regex.Match(text,@"^\s*").Length;
    if(spaces==text.Length)continue;
    if(undo)d.Remove(line.Offset+spaces,prefix.Length+(text.Substring(spaces).StartsWith(prefix+" ")?1:0));
    else d.Insert(line.Offset+spaces,prefix+" ");
   }
  }
  int offset=d.GetLineByNumber(start).Offset;code.Select(offset,d.GetLineByNumber(last).EndOffset-offset);
 }
 void Cycle(int direction){
  if(P.Tabs.Count==0)return;
  Open(P.Tabs[(P.Tabs.IndexOf(P.File)+direction+P.Tabs.Count)%P.Tabs.Count]);
 }
 void Pin(string path){
  if(!P.Pinned.Remove(path))P.Pinned.Add(path);
  P.Tabs=P.Tabs.OrderByDescending(n=>P.Pinned.Contains(n)).ToList();
  Open(P.File);Persist();
 }
 void InstallFind(DockPanel editorPanel){
  var content=new StackPanel();
  findBox=Put(editorPanel,Box(content,8,Paper,9),Dock.Top);
  findBox.Visibility=Visibility.Collapsed;findBox.Margin=new Thickness(0,8,0,0);
  var row=Put(content,new DockPanel{Height=32});
  Put(row,Btn("x","",CloseFind,28,30,Clear,"Close search"),Dock.Right);
  Put(row,Btn("chevron-down","",()=>NextMatch(false),28,30,Clear,"Next match (F3)"),Dock.Right);
  Put(row,Btn("up","",()=>NextMatch(true),28,30,Clear,"Previous match (Shift+F3)"),Dock.Right);
  regexButton=Put(row,Btn("",".*",()=>{regexMode=!regexMode;CountMatches();},30,30,Clear,"Regular expression"),Dock.Right);
  wordButton=Put(row,Btn("","W",()=>{wholeWord=!wholeWord;CountMatches();},30,30,Clear,"Whole word"),Dock.Right);
  caseButton=Put(row,Btn("","Aa",()=>{matchCase=!matchCase;CountMatches();},32,30,Clear,"Match case"),Dock.Right);
  found=Put(row,Word("",Muted,12),Dock.Right,4);
  findInput=Search(row,"Find in file",CountMatches);
  var other=Put(content,new DockPanel{Height=32,Margin=new Thickness(0,6,0,0)});
  Put(other,Btn("","Replace all",()=>ReplaceFound(true),88,32,Raised),Dock.Right);
  Put(other,Btn("","Replace",()=>ReplaceFound(false),80,32),Dock.Right,4);
  replaceInput=Search(other,"Replace with",()=>{});
  foreach(var field in new[]{findInput,replaceInput}){
   var control=(Border)((DockPanel)((Grid)field.Parent).Parent).Parent;
   control.Margin=new Thickness(0,0,6,0);control.Height=32;
   field.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Enter){if(s==replaceInput)ReplaceFound(false);else NextMatch(Keyboard.Modifiers==ModifierKeys.Shift);e.Handled=true;}};
  }
 }
 void ShowFind(){
  if(expanded)Expand();if(P.File=="")return;
  if(!findBox.IsVisible)PickerZoom(findBox,.987,SlateTokens.Dropdown);
  findBox.Visibility=Visibility.Visible;
  if(code.SelectionLength>0&&code.SelectionLength<200&&!code.SelectedText.Contains("\n"))findInput.Text=code.SelectedText;
  findInput.Focus();findInput.SelectAll();CountMatches();
 }
 void CloseFind(){findBox.Visibility=Visibility.Collapsed;code.Focus();}
 Regex Finder(){
  string query=regexMode?findInput.Text:Regex.Escape(findInput.Text);
  if(wholeWord)query=@"\b(?:"+query+@")\b";
  return new Regex(query,RegexOptions.Multiline|RegexOptions.CultureInvariant|(matchCase?RegexOptions.None:RegexOptions.IgnoreCase),TimeSpan.FromMilliseconds(80));
 }
 void CountMatches(){
  if(findBox==null||findBox.Visibility!=Visibility.Visible)return;
  caseButton.Background=B(matchCase?Active:Clear);regexButton.Background=B(regexMode?Active:Clear);wordButton.Background=B(wholeWord?Active:Clear);
  try{int count=findInput.Text==""?0:Finder().Matches(code.Text).Cast<Match>().Take(1000).Count();found.Text=count==1000?"999+":count.ToString();found.Foreground=B(Muted);}
  catch(ArgumentException){found.Text="Invalid";found.Foreground=B(Red);}
  catch(RegexMatchTimeoutException){found.Text="Timeout";found.Foreground=B(Red);}
 }
 void NextMatch(bool prev){
  if(findBox.Visibility!=Visibility.Visible){ShowFind();return;}
  if(findInput.Text=="")return;
  try{
   var re=Finder();string s=code.Text;
   Match target=null,last=null;
   if(prev){
    foreach(Match m in re.Matches(s)){if(m.Index<code.SelectionStart)target=m;last=m;}
    target=target??last;
   }else{
    int start=code.SelectionStart+code.SelectionLength;
    target=re.Match(s,start);if(!target.Success)target=re.Match(s);
   }
   if(target==null||!target.Success)return;
   RevealPosition(target.Index);code.CaretOffset=target.Index+target.Length;code.Select(target.Index,target.Length);
   code.ScrollToLine(code.Document.GetLineByOffset(target.Index).LineNumber);
  }catch(ArgumentException){CountMatches();}catch(RegexMatchTimeoutException){Notify("Search timed out");}
 }
 void ReplaceFound(bool all){
  if(code.IsReadOnly||findInput.Text=="")return;
  try{
   var re=Finder();string text=code.Text;
   int size=0;MatchEvaluator replace=m=>{
    string v=regexMode?m.Result(replaceInput.Text):replaceInput.Text;
    size+=v.Length;if(size>8000000)throw new ArgumentException("The replacement is too large.");return v;
   };
   if(all){
    string updated=re.Replace(text,replace);if(updated!=text)code.Document.Replace(0,text.Length,updated);
   }else{
    var hit=re.Match(text,code.SelectionStart);
    if(hit.Success&&hit.Index==code.SelectionStart&&hit.Length==code.SelectionLength){
     string v=replace(hit);code.Document.Replace(hit.Index,hit.Length,v);code.Select(hit.Index+v.Length,0);
    }
    NextMatch(false);
   }
   CountMatches();
  }catch(ArgumentException){Notify("Check the search pattern and replacement.");}catch(RegexMatchTimeoutException){Notify("Search timed out");}
 }
}


partial class Slate {
 Dictionary<string,Action> StudioCommands(){
  return new Dictionary<string,Action>{
   {"Script library    Ctrl+L",ModGuide},{"API guide",ModGuide},
   {"New module",()=>NewModule()},{"Find in project    Ctrl+Shift+F",FindAcross},{"Toggle word wrap",()=>{SetWrap(!state.Wrap);Persist();}},{"Run entry    Ctrl+Enter",RunEntry},
   {"Find and replace    Ctrl+H",ShowFind},{"Go to line    Ctrl+G",GoLine},{"Go to definition    F12",GoDefinition},{"Suggest    Ctrl+Space",SuggestManual},
   {"Toggle comment    Ctrl+/",ToggleComment},{"Fold all",()=>FoldAll(true)},{"Unfold all",()=>FoldAll(false)},
   {"Export project ZIP",ExportProject},{"Format document",FormatDocument},{"Minify JSON",()=>FormatJson(false)},{"Pin or unpin tab",()=>{if(P.File!="")Pin(P.File);}},
   {"Source control    Ctrl+Shift+G",GitView},{"Open Git repository",()=>ChooseGit(false)},{"Initialize Git repository",()=>ChooseGit(true)},{"Clone Git repository",CloneGit},{"Keyboard shortcuts",ShortcutGuide}
  };
 }
 void ShortcutGuide(){
  var panel=new StackPanel();var head=Put(panel,new DockPanel());
  Put(head,Btn("x","",CloseLayer,32,32,Clear,"Close"),Dock.Right);Put(head,Txt("Keyboard shortcuts",17,true));
  Put(head,Btn("","Edit",ShortcutSettings,52,32,Raised),Dock.Right,6);
  var list=new StackPanel();Put(panel,new ScrollViewer{Content=list,MaxHeight=355,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden});
  foreach(var cmd in WithBindings(StudioCommands().Keys.Concat(new[]{"Run file    F5","Check and build    Ctrl+B","Command menu    Ctrl+K","Next tab    Ctrl+Tab","Close tab    Ctrl+W","Reopen closed tab","Split editor","Recent projects","Zen mode","Workspace layouts","Toggle extra cursor    Alt+Click"}).Select(n=>ActPair(n,()=>{}))).Select(x=>x.Key)){
   var part=cmd.Split(new[]{"    "},StringSplitOptions.None);if(part.Length<2)continue;
   var row=Put(list,new DockPanel{Height=25});Put(row,Word(part[1],Sun),Dock.Right);Put(row,Word(part[0],Ink));
  }
  Layer(panel,370);
 }
 void FormatDocument(){
  if(code.IsReadOnly)return;
  if(P.File.EndsWith(".json",StringComparison.OrdinalIgnoreCase)){FormatJson(true);return;}
  if(Regex.IsMatch(code.Text,@"\[=*\[|\\\r?\n|\\z")){Notify("Skipped formatting to preserve multiline strings.");return;}
  string text=Regex.Replace(code.Text,@"[ \t]+(?=\r?$)","",RegexOptions.Multiline);
  if(P.Indent!="Tabs")text=Regex.Replace(text,@"^\t+",m=>new string(' ',m.Length*code.Options.IndentationSize),RegexOptions.Multiline);
  if(text!=code.Text)code.Document.Replace(0,code.Document.TextLength,text);
 }
 void FormatJson(bool pretty){
  if(code.IsReadOnly)return;
  if(!P.File.EndsWith(".json",StringComparison.OrdinalIgnoreCase)){Notify("Open a JSON file first.");return;}
  var doc=code.Document;var old=doc.Text;
  if(old.Length>90000){Notify("Format JSON supports files up to 90,000 characters.");return;}
  try{
   doc.Replace(0,old.Length,JsonLayout(old,pretty));

  }catch(Exception ex){Announce("Editor",ex.Message,NoticeState.Error);}
 }
}
