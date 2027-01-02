using System;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.IO;

partial class Slate {

 void InstallHints(){
  code.TextArea.TextEntered+=(s,e)=>{
   if(state.Suggest&&e.Text.Length==1&&CanSuggest&&Regex.IsMatch(e.Text,@"[\w\.]")){
    Dispatcher.BeginInvoke(new Action(()=>Suggest(false)));
   }else HideCompletion();
  };
  code.TextArea.LostKeyboardFocus+=(s,e)=>HideCompletion();
  code.TextArea.TextView.ScrollOffsetChanged+=(s,e)=>HideCompletion();
  code.PreviewMouseDown+=(s,e)=>HideCompletion();

 }
 void CloseHint(){var t=code.ToolTip as ToolTip;if(t!=null){t.IsOpen=false;code.ToolTip=null;}}
 void HideCompletion(){
  if(suggestions!=null)surface.Children.Remove(suggestions);
  suggestions=null;completions.Clear();choices.Clear();
 }
 void HighlightHint(int delta){
  if(completions.Count==0)return;
  suggestionIndex=(suggestionIndex+delta+completions.Count)%completions.Count;
  for(int n=0;n<completions.Count;n++)completions[n].Background=B(n==suggestionIndex?Active:Clear);
 }
 void Suggest(bool force){
  bool fresh=suggestions==null;HideCompletion();CloseHint();
  if(code.IsReadOnly||overlay!=null||!code.IsKeyboardFocusWithin||!CanSuggest)return;
  int end=code.CaretOffset;
  var line=code.Document.GetLineByOffset(end);
  string before=code.Document.GetText(line.Offset,end-line.Offset);
  string prefix=Regex.Match(before,@"[A-Za-z_][\w.]*$").Value;
  if(!force&&(prefix.Length<2||before.Contains("//")))return;


  int wordStart=end-prefix.Length;
  var entries=new List<KeyValuePair<string,string>>();

   entries.AddRange(PlatformEditor.Hints(P.File));
   if(code.Document.TextLength<300000)foreach(Match m in PlatformEditor.Symbol.Matches(code.Text))entries.Add(new KeyValuePair<string,string>(m.Groups[1].Value,"Local"));

  var options=entries.Where(p=>p.Key.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)&&p.Key!=prefix).GroupBy(x=>x.Key).Select(g=>g.First()).Take(7).ToList();
  if(options.Count==0)return;
  var list=new StackPanel();
  suggestions=Box(list,5,"Menu",10);suggestions.Width=306;suggestions.BorderBrush=B("MenuLine");
  suggestions.HorizontalAlignment=HorizontalAlignment.Left;suggestions.VerticalAlignment=VerticalAlignment.Top;
  foreach(var opt in options){
   string name=opt.Key,kind=opt.Value;
   Action apply=()=>{
    HideCompletion();
    if(code.CaretOffset!=end)return;

    int bracket=name.IndexOf('(');
    bool call=bracket>=0&&(end==code.Document.TextLength||code.Document.GetCharAt(end)!='(');
    string insert=bracket<0?name:name.Substring(0,bracket)+(call?"()":"");
    code.Document.Replace(wordStart,prefix.Length,insert);
    code.CaretOffset=wordStart+insert.Length-(call&&!name.EndsWith("()")?1:0);
    code.Focus();
   };
   choices.Add(apply);
   var b=Put(list,Btn("","",apply,double.NaN,30,Clear,name));completions.Add(b);b.Focusable=false;
   b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.Padding=new Thickness(8,0,8,0);
   var row=new DockPanel();b.Content=row;Put(row,Icon("terminal",15),Dock.Left,7);
   Put(row,Word(kind,Muted,11),Dock.Right);var tx=Word(name,Ink,12);tx.FontFamily=Mono;
   Put(row,new FadeClip(tx,name)).Margin=new Thickness(0,0,6,0);
  }
  suggestionIndex=0;HighlightHint(0);
  var tv=code.TextArea.TextView;
  var caret=code.TextArea.Caret.CalculateCaretRectangle();
  var point=tv.TranslatePoint(new Point(caret.X-tv.HorizontalOffset,caret.Y-tv.VerticalOffset),surface);
  double h=12+30*options.Count,y=point.Y+caret.Height+4;
  if(y+h>surface.ActualHeight-10)y=point.Y-h-4;
  suggestions.Margin=new Thickness(Math.Max(8,Math.Min(point.X-12,surface.ActualWidth-316)),Math.Max(8,y),0,0);
  Put(surface,suggestions);Panel.SetZIndex(suggestions,80);if(fresh)PickerZoom(suggestions,.987,SlateTokens.Dropdown);
 }
 void SuggestManual(){code.Focus();Suggest(true);}
 void GoDefinition(){
  if(P.File=="")return;
  var line=code.Document.GetLineByOffset(code.CaretOffset);string text=code.Document.GetText(line);

  var match=Regex.Matches(text,@"\b[A-Za-z_]\w*\b").Cast<Match>().FirstOrDefault(m=>code.CaretOffset-line.Offset>=m.Index&&code.CaretOffset-line.Offset<=m.Index+m.Length);
  if(match!=null){
   foreach(string file in P.Files.Keys.Where(IsSource).OrderByDescending(f=>f==P.File)){
    foreach(Match m in PlatformEditor.Symbol.Matches(P.Files[file]))if(m.Groups[1].Value==match.Value){
     Open(file);int at=m.Groups[1].Index;Jump(file,code.Document.GetLineByOffset(at).LineNumber);code.CaretOffset=at;code.Select(at,match.Length);return;
    }
   }
  }
  Notify("No local definition found");
 }
 bool EditorKey(KeyEventArgs e){
  Key key=e.Key;var mod=Keyboard.Modifiers;bool ctrl=mod==ModifierKeys.Control;
  if(suggestions!=null){
   if(key==Key.Down||key==Key.Up){HighlightHint(key==Key.Down?1:-1);return true;}
   if(key==Key.Enter||key==Key.Tab){choices[suggestionIndex]();return true;}
   HideCompletion();if(key==Key.Escape)return true;
  }
  if(key==Key.Escape&&findBox.Visibility==Visibility.Visible){CloseFind();return true;}
  if(key==Key.F3){NextMatch(mod==ModifierKeys.Shift);return true;}
  if(key==Key.F12){GoDefinition();return true;}


  if(ctrl){
   switch(key){
    case Key.H:ShowFind();break;
    case Key.G:GoLine();break;
    case Key.Space:SuggestManual();break;
    case Key.Tab:Cycle(1);break;
    case Key.W:if(P.File!="")CloseTab(P.File);break;
    case Key.OemQuestion:ToggleComment();break;
    case Key.L:Library();break;
    case Key.Enter:RunEntry();break;
    default:return false;
   }
   return true;
  }
  if(mod==(ModifierKeys.Control|ModifierKeys.Shift)){
   if(key==Key.Tab){Cycle(-1);return true;}
   if(key==Key.F){FindAcross();return true;}
   if(key==Key.P){Commands();return true;}
   if(key==Key.G){GitView();return true;}
  }
  return false;
 }
}
