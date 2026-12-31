using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
partial class Slate {
 void SetWrap(bool on){
  state.Wrap=on;if(second!=null)second.WordWrap=on;code.WordWrap=on;
  code.HorizontalScrollBarVisibility=on?ScrollBarVisibility.Disabled:ScrollBarVisibility.Hidden;
 }
 class LineHit {public string Path,Text;public int Number,Column,InText;}
 IEnumerable<LineHit> SearchLines(string query){
  if(query.Length==0||query.Contains("\n")||query.Contains("\r"))yield break;
  foreach(var file in P.Files.OrderByDescending(f=>f.Key==P.File).ThenBy(f=>f.Key)){
   string text=file.Value;int from=0,number=1;
   while(from<text.Length){
    int at=text.IndexOf(query,from,StringComparison.OrdinalIgnoreCase);
    if(at<0)break;
    int offset=from;
    for(int i=from;i<at;i++)if(text[i]=='\n'){number++;offset=i+1;}
    int end=text.IndexOf('\n',at);if(end<0)end=text.Length;
    int left=at-offset<=34?offset:at-20;
    bool trimmed=left!=offset;
    while(left<at&&char.IsWhiteSpace(text[left]))left++;
    yield return new LineHit{Path=file.Key,Text=(trimmed?"… ":"")+text.Substring(left,Math.Min(end,at+query.Length+100)-left).TrimEnd('\r'),Number=number,Column=at-offset+1,InText=at-left+(trimmed?2:0)};
    number++;from=end+1;
   }
  }
 }
 void FindAcross(){
  string text=code.SelectionLength>0&&code.SelectionLength<128&&!code.SelectedText.Contains("\n")?code.SelectedText:"";
  FindAcross(text);
 }
 void FindAcross(string query){
  var panel=new StackPanel();var head=Put(panel,new DockPanel());
  Put(head,Btn("x","",CloseLayer,32,32,Clear,"Close search"),Dock.Right);
  var count=Put(head,Word("",Muted,12),Dock.Right,12);Put(head,Txt("Find in project",17,true));
  var rows=new StackPanel();var list=new ScrollViewer{Content=rows,Height=310,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden};
  var buttons=new List<Button>();var actions=new List<Action>();int active=0;
  TextBox input=null;
  Action<int> focus=i=>{
   if(buttons.Count==0)return;active=(i+buttons.Count)%buttons.Count;
   for(int n=0;n<buttons.Count;n++)buttons[n].Background=B(active==n?Active:Clear);
   buttons[active].BringIntoView(new Rect(0,-16,1,88));
  };
  Action update=()=>{
   string q=input.Text;rows.Children.Clear();buttons.Clear();actions.Clear();list.ScrollToTop();
   var hits=SearchLines(q).Take(101).ToArray();
   count.Text=hits.Length==0?"":hits.Length==101?"First 100 lines":hits.Length==1?"1 line":hits.Length+" lines";
   if(hits.Length==0){Put(rows,Word(q==""?"Type to search project files.":"No matching lines",Muted)).Margin=new Thickness(6,14,0,0);return;}
   foreach(var hit in hits.Take(100)){
    Action open=()=>{CloseLayer();Jump(hit.Path,hit.Number,hit.Column);code.Select(code.CaretOffset,q.Length);};
    var b=Put(rows,Btn("","",open,double.NaN,56,Clear,hit.Path));b.Focusable=false;
    b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.Padding=new Thickness(12,0,12,0);
    var row=new DockPanel();b.Content=row;Put(row,Icon(FileGlyph(hit.Path),16),Dock.Left,10);
    Put(row,Word("Ln "+hit.Number,Muted,12),Dock.Right);
    var body=Put(row,new StackPanel{Margin=new Thickness(0,0,10,0),VerticalAlignment=VerticalAlignment.Center});
    Put(body,new FadeClip(Word(hit.Path,Muted,12),hit.Path));
    var txt=Word("",Ink,13);txt.FontFamily=Mono;
    txt.Inlines.Add(new Run(hit.Text.Substring(0,hit.InText)));
    txt.Inlines.Add(new Run(hit.Text.Substring(hit.InText,q.Length)){Foreground=B(Sun),FontWeight=FontWeights.Bold});
    txt.Inlines.Add(new Run(hit.Text.Substring(hit.InText+q.Length)));
    Put(body,new FadeClip(txt,hit.Text));buttons.Add(b);actions.Add(open);
   }
   focus(0);
  };
  input=Search(panel,"Search across all files",update);input.MaxLength=256;
  input.PreviewKeyDown+=(s,e)=>{
   if(e.Key==Key.Up||e.Key==Key.Down){e.Handled=true;focus(active+(e.Key==Key.Down?1:-1));}
   if(e.Key==Key.Enter&&actions.Count>0){e.Handled=true;actions[active]();}
  };
  Put(panel,list);Layer(panel,544);if(query=="")update();else input.Text=query;input.Focus();input.SelectAll();
 }
}
