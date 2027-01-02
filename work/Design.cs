using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Animation;
using System.Windows.Markup;
using System.Windows.Threading;
using System.Windows.Documents;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Windows.Shapes;
using System.Threading.Tasks;
using Path=System.IO.Path;
using Shape=System.Windows.Shapes.Path;
partial class Slate {
 const string Paper="Paper",Raised="Raised",Ink="Ink",Muted="Muted",Accent="Accent",Active="Active",Clear="00000000",Green="Success",Red="Error",Edge="Rule",Sun="Sun",Night="Night";
 static FontFamily Family(string name){return new FontFamily(new Uri("pack://application:,,,/"),"./type/#"+name);}
 static FontFamily Sans{get{return Family("IBM Plex Sans");}}
 static readonly string[] CodeFaces={"Lilex","JetBrains Mono","Consolas"};
 string CodeFace{get{return CodeFaces.Contains(state.EditorFont)?state.EditorFont:CodeFaces[0];}}
 static FontFamily CodeFamily(string face){return face=="Consolas"?new FontFamily("Consolas"):Family(face);}
 FontFamily Mono{get{return CodeFamily(CodeFace);}}
 void SetCodeFace(string face){
  state.EditorFont=face;
  code.FontFamily=second.FontFamily=status.FontFamily=outputText.FontFamily=outputText.Document.FontFamily=Mono;
  Persist();
 }
 void FontSetting(StackPanel stack){
  var line=Put(stack,new DockPanel{Height=44,LastChildFill=false});
  Put(line,Txt("Editor font"));
  var label=Txt(CodeFace,13);label.FontFamily=Mono;
  Button picker=null;
  Action<string> choose=face=>{
   SetCodeFace(face);
   label.Text=CodeFace;label.FontFamily=Mono;
   picker.ToolTip=CodeFace;
   System.Windows.Automation.AutomationProperties.SetName(picker,"Editor font, "+CodeFace);
  };
  picker=Put(line,Btn("","",()=>picker.ContextMenu.IsOpen=true,176,32,Raised,CodeFace),Dock.Right);
  System.Windows.Automation.AutomationProperties.SetName(picker,"Editor font, "+CodeFace);
  picker.ContextMenu=MakeMenu(picker,CodeFaces.Select(f=>new KeyValuePair<string,Action>(f,()=>choose(f))),true);
  picker.HorizontalContentAlignment=HorizontalAlignment.Stretch;picker.Padding=new Thickness(10,0,8,0);
  var row=new DockPanel();picker.Content=row;
  Put(row,Icon("chevron-down",14),Dock.Right);
  Put(row,label);
 }

 Border frame,railFrame;
 Button runButton,saveButton,buildButton;
 TextBlock sync,watch,watchDot;
 FrameworkElement syncIcon;
 bool Motion{get{return state.Animate&&SystemParameters.ClientAreaAnimation;}}
 Grid surface=new Grid();
 Border overlay;
 static void Animate(DependencyObject target,DependencyProperty property,double start,double end,int duration,int delay=0){
 if(start==end)return;
 var ease=new CubicEase{EasingMode=EasingMode.EaseOut};
 var tween=new DoubleAnimation(start,end,TimeSpan.FromMilliseconds(duration)){BeginTime=TimeSpan.FromMilliseconds(delay),EasingFunction=ease,FillBehavior=FillBehavior.Stop};
 if(target is UIElement)((UIElement)target).BeginAnimation(property,tween);else ((Animatable)target).BeginAnimation(property,tween);
 }
 void Reveal(FrameworkElement item,int dx=0,int dy=6,int delay=0,int duration=SlateTokens.Window,double alpha=.25){
 if(!Motion||!IsLoaded)return;
 Arrive(item,dx,dy,delay,duration,alpha);
 }
 void Entrance(){Reveal(frame,0,-6,0,SlateTokens.Window);Reveal(railFrame,-6,0,25,SlateTokens.Window);Reveal(side,-10,0,48,SlateTokens.Window);Reveal(editor,0,9,70,SlateTokens.Window);Reveal(console,0,10,106,SlateTokens.Window);Reveal(right,10,0,130,SlateTokens.Window);}
 static Border Box(UIElement child,int pad=12,string color=Paper,int radius=12){
 return new UI.SmoothBorder{Child=child,Padding=new Thickness(pad),Background=Surface(color),CornerRadius=new CornerRadius(radius),BorderBrush=B(color==Paper?"PanelLine":"FieldLine"),BorderThickness=new Thickness(1)};}
 Button Btn(string icon,string label,Action action,double width=32,double height=32,string bg=Clear,string hint=null,int iconSize=0,string iconInk=null){
 bool danger=Removal(label)||Removal(hint)||(icon=="trash-2"&&hint!="Clear list");
 if(danger){icon="trash-2";iconInk=Red;if(bg==Accent)bg=Raised;}
 var primary=bg==Accent;string iconColor=label=="Run"&&primary?"RunText":label=="Build"&&primary?"BuildText":primary?"AccentInk":iconInk;
 var content=Row();if(icon!="")Put(content,Icon(icon,iconSize>0?iconSize:IconSize(icon,height,bg),iconColor),Dock.Left,label==""?0:8);
 if(label!=""){var tx=Put(content,Txt(label,13.5,bg==Accent));tx.Foreground=B(danger?Red:bg==Clear?"ControlText":primary?iconColor:"ButtonText");}
 bool filled=bg==Raised;
 if(iconInk=="ToolOpen"||iconInk=="ToolSave"||iconInk=="ToolClear")bg="ToolButton";
 if(primary&&label=="Run")bg="RunFill";else if(primary&&label=="Build")bg="BuildFill";
 var b=new UI.MotionButton{Content=content,Width=width,Height=height,Template=template,Background=Surface(bg),Cursor=Cursors.Hand,ToolTip=hint,HorizontalContentAlignment=HorizontalAlignment.Center,BorderBrush=B("ButtonLine"),BorderThickness=new Thickness(filled?1:0),RenderTransformOrigin=new Point(.5,.5)};
 if(string.Equals(hint,label,StringComparison.OrdinalIgnoreCase))b.ToolTip=null;
 else if(Removal(hint)){
  var tip=Row();Put(tip,Icon("trash-2",15,Red),Dock.Left,7);Put(tip,Word(hint,Red));
  b.ToolTip=tip;
 }
 System.Windows.Automation.AutomationProperties.SetName(b,hint??label);b.Click+=(s,e)=>action();return b;
 }
 static Border Rule(bool vertical=false){var b=new Border{Background=B(Edge)};if(vertical){b.Width=1;b.Height=18;b.Margin=new Thickness(8,0,8,0);}else{b.Height=1;b.Margin=new Thickness(0,16,0,0);}return b;}

 void ProjectArt(){
 Button b=null;
 b=Put(settings,Btn("","",()=>Popup(b,state.Projects.Select((project,index)=>new KeyValuePair<string,Action>(project.Name,()=>Switch(index))).Concat(new[]{new KeyValuePair<string,Action>("＋ New project",NewProject)})),double.NaN,80,"Orbit","Switch project"));
 b.Margin=new Thickness(0,10,0,12);b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
 var space=new Grid{Height=80};OrbitLines(space);
 ((Canvas)space.Children[0]).HorizontalAlignment=HorizontalAlignment.Right;
 space.SizeChanged+=(s,e)=>space.Clip=new RectangleGeometry(new Rect(1,1,Math.Max(0,space.ActualWidth-2),78),6,6);
 var left=Put(space,new StackPanel{Margin=new Thickness(16,0,0,0),VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Left});
 var name=Put(left,Row());Put(name,Txt(P.Name,18,true),Dock.Left,8).MaxWidth=106;Put(name,Icon("chevron-down",16));
 var desc=Put(left,Row());desc.Margin=new Thickness(0,5,0,0);watchDot=Put(desc,Txt("●",10),Dock.Left,6);watch=Put(desc,Txt("",12));watch.Foreground=B("OrbitText");Watching();
 b.BorderThickness=new Thickness(1);b.BorderBrush=B("OrbitLine");
 b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.Content=space;ItemBindings(b,"",true);
 }
 void Watching(){watch.Text=P.Watch?"Watching files":"Watch paused";watchDot.Foreground=B(P.Watch?Green:Muted);}

 void HeaderDetails(DockPanel h){
 Put(h,Rule(true),Dock.Right);
 var saved=Put(h,Row(),Dock.Right,10);syncIcon=Put(saved,Icon("circle-check",16,Green),Dock.Left,6);sync=Put(saved,Txt("Saved",12.5));sync.Foreground=B(Muted);
 ThemeShortcut(h);
 var drag=Put(h,new Grid{Background=Brushes.Transparent});drag.MouseLeftButtonDown+=(s,e)=>{if(e.ClickCount==2)Maximize();else DragMove();};
 var cmd=Put(drag,Btn("","",Commands,32,30,"Search","Search files and commands (Ctrl+K)"));
 commandHint=Txt("",12);KeyHints();
 cmd.ToolTip=new StackPanel{Children={Txt("Search files and commands",13),commandHint}};
 cmd.Padding=new Thickness(0);cmd.Content=Icon("search",16,Muted);cmd.HorizontalAlignment=HorizontalAlignment.Center;
 drag.SizeChanged+=(s,e)=>{cmd.Visibility=drag.ActualWidth<36?Visibility.Collapsed:Visibility.Visible;};
 }
 void Sync(string message,bool clean){
 if(sync==null)return;sync.Text=message;syncIcon.Opacity=clean?1:.3;
 if(clean&&Motion)Reveal(syncIcon,0,2,0,SlateTokens.Selection);
 }
 static TextBlock Word(string s,string tint,int sz=13){var t=Txt(s,sz);t.Foreground=B(tint);return t;}
 void Popup(Button anchor,IEnumerable<KeyValuePair<string,Action>> items){MakeMenu(anchor,items).IsOpen=true;}
 ContextMenu MakeMenu(FrameworkElement anchor,IEnumerable<KeyValuePair<string,Action>> items,bool previewFont=false){
 var m=new ContextMenu{PlacementTarget=anchor,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom,VerticalOffset=5,FontFamily=Sans,MinWidth=Math.Max(SlateTokens.MenuWidth,anchor.ActualWidth),MaxHeight=390};
 m.Background=B("Menu");m.BorderBrush=B("MenuLine");
 m.Template=(ControlTemplate)XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ContextMenu'><Border Background='{TemplateBinding Background}' CornerRadius='10' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' Padding='4'><ScrollViewer VerticalScrollBarVisibility='Hidden'><ItemsPresenter/></ScrollViewer></Border></ControlTemplate>");
 var it=(ControlTemplate)XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:ui='clr-namespace:UI;assembly=Slate' TargetType='MenuItem'><Grid VerticalAlignment='Center'><Border Name='Row' CornerRadius='6' Background='Transparent' Padding='12,0' MinHeight='32'><ContentPresenter ContentSource='Header'/></Border><ui:Feedback Highlight='{Binding IsHighlighted,RelativeSource={RelativeSource TemplatedParent}}' CornerRadius='6'/></Grid><ControlTemplate.Triggers><Trigger Property='IsEnabled' Value='False'><Setter TargetName='Row' Property='Opacity' Value='0.44'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");
 foreach(var pair in items){var cols=pair.Key.Split(new[]{"    "},StringSplitOptions.None);var line=new DockPanel();if(cols.Length>1)Put(line,Word(cols[1],Muted,12),Dock.Right);if(previewFont){
  var mark=Put(line,Icon("check",16,Sun),Dock.Right);
  m.Opened+=(s,e)=>mark.Visibility=CodeFace==pair.Key?Visibility.Visible:Visibility.Hidden;
  Put(line,Word(pair.Key,Ink)).FontFamily=CodeFamily(pair.Key);
 }else {
  bool selected=cols[0].StartsWith("\u2713");
  if(selected){
   cols[0]=cols[0].Substring(1).TrimStart();
   Put(line,new Border{Width=6,Height=6,CornerRadius=new CornerRadius(3),Background=B(Sun),VerticalAlignment=VerticalAlignment.Center},Dock.Right);
  }
  string glyph=StudioGlyph(cols[0])??ActionGlyph(cols[0])??"layers";
  if(glyph!=null)Put(line,Icon(glyph,16,Removal(cols[0])?Red:selected?Sun:Muted),Dock.Left,SlateTokens.Gap);
  Put(line,Word(cols[0],Removal(cols[0])?Red:selected?Sun:Ink),Dock.Left,20).MaxWidth=300;
 }
 var item=new MenuItem{Header=line,Template=it,Background=B("MenuHover")};
 if(pair.Key.StartsWith("\u2713")){item.Template=(ControlTemplate)XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:ui='clr-namespace:UI;assembly=Slate' TargetType='MenuItem'><Grid VerticalAlignment='Center'><Border CornerRadius='6' Background='{TemplateBinding Background}' Padding='12,0' MinHeight='32'><ContentPresenter ContentSource='Header'/></Border><ui:Feedback Highlight='{Binding IsHighlighted,RelativeSource={RelativeSource TemplatedParent}}' CornerRadius='6'/></Grid></ControlTemplate>");}item.Click+=(s,e)=>pair.Value();m.Items.Add(item);}
 m.Opened+=(s,e)=>PickerZoom(m,.965,SlateTokens.Dropdown);return m;
 }
 static string StudioGlyph(string title){
 switch(title.Split('\u00b7')[0].Trim()){
 case "All categories":return "filter";
 case "System":return "settings";
 case "World":return "landscape";
 case "Input":return "keyboard";
 case "Gear":return "box";
 case "View":return "paint-eye";
 case "Orbit":case "Auto orbit":return "orbit";
 case "Main hand":case "Off hand":return "paint-pan";
 case "Third person":case "Equipment studio":return "person";
 case "Open sky":case "Daylight":case "Sky light":case "Brightness":case "Light background":return "sunlight";
 case "Dark background":return "moon";
 case "Block light":case "Torch room":case "Glowstone room":case "Lighting chamber":return "studio-lamp";
 case "Block scene":case "Neutral studio":case "Sealed room":case "Interior build":return "home";
 case "Manual samples":return "settings";
 case "Underground":case "Biome":case "Overworld materials":case "Taiga":case "Jungle":case "Nether materials":case "End materials":return "landscape";
 case "Material lab":case "Redstone lab":return "box";
 case "White":return "square";
 case "Transparency lab":case "Dark checks":case "White and grey":return "paint-grid";
 }
 return null;
 }
 void CloseLayer(){if(gitBusy)return;if(overlay!=null)DismissLayer(overlay);overlay=null;code.Focus();}
 void Layer(StackPanel content,int w){
 HideCompletion();if(overlay!=null)CloseLayer();
 var panel=Box(content,16,"Dialog",15);panel.Width=w;panel.BorderBrush=B("DialogLine");panel.HorizontalAlignment=HorizontalAlignment.Center;panel.VerticalAlignment=VerticalAlignment.Center;
 
 overlay=Put(surface,new UI.SmoothBorder{Background=B("Veil"),CornerRadius=backdrop.CornerRadius,Child=panel});
 overlay.MouseDown+=(s,e)=>{if(e.OriginalSource==overlay)CloseLayer();};
 KeyboardNavigation.SetTabNavigation(panel,KeyboardNavigationMode.Cycle);PickerZoom(panel,.965,SlateTokens.Window);
 }
 void Commands(){
 var stack=new StackPanel();var results=new StackPanel();var view=new ScrollViewer{Content=results,Height=304,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden};
 var actions=new List<KeyValuePair<string,Action>>();var buttons=new List<Button>();int selected=0;
 Action<int> focus=i=>{if(buttons.Count==0)return;selected=(i+buttons.Count)%buttons.Count;for(int j=0;j<buttons.Count;j++)buttons[j].Background=j==selected?Surface(Active):B(Clear);buttons[selected].BringIntoView(new Rect(0,-22,Math.Max(1,buttons[selected].ActualWidth),82));};
 TextBox input=null;
 Action populate=()=>{
 buttons.Clear();results.Children.Clear();actions.Clear();
 var commands=new Dictionary<string,Action>{{"Project tools",()=>ChoosePlatform(false)},{"Customize appearance",Customize},{"Run file    F5",Run},{"Build project    Ctrl+B",Build},{"Save revision    Ctrl+S",Save},{"New file    Ctrl+N",NewFile},{"Open folder",()=>Import(true)},{"New project",NewProject},{"Export file",Export},{"Check files",()=>Check(true)},{"Toggle project panel",ToggleRight},{"Search project    Ctrl+F",()=>Mode(1)},{"Open Trash",TrashView},{"New folder",()=>NewAt("",true)},{"Preferences",Preferences},{"Toggle dark mode",ToggleTheme}};
 foreach(var pair in StudioCommands())commands[pair.Key]=pair.Value;
 {commands[IsJava?"Open mod info":"Open manifest"]=()=>OpenPart(ModManifest);if(!IsJava)commands["New function"]=NewFunction;}
 foreach(var file in P.Files.Keys.Where(k=>Contains(k,input.Text)).Take(30))actions.Add(new KeyValuePair<string,Action>(file,()=>Open(file)));
 foreach(var shortcut in shortcuts.Take(7))commands[shortcut.Name]=shortcut.Apply;
 actions.AddRange(WithBindings(commands).Where(p=>Contains(p.Key,input.Text)));
 actions=actions.OrderByDescending(x=>state.HistoryKeys.Count(k=>k==x.Key)).ThenBy(x=>state.HistoryKeys.Contains(x.Key)?state.HistoryKeys.IndexOf(x.Key):999).ToList();
 foreach(var item in actions.Take(60)){
 var s=item.Key.Split(new[]{"    "},StringSplitOptions.None);var b=Put(results,Btn("","",()=>InvokeCommand(item),double.NaN,38));
 b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.Padding=new Thickness(12,0,12,0);var row=new DockPanel();b.Content=row;
 Put(row,Icon(P.Files.ContainsKey(item.Key)?FileGlyph(item.Key):CommandGlyph(s[0]),16),Dock.Left,12);
 if(s.Length>1)Put(row,Word(s[1],Muted,12),Dock.Right);Put(row,new FadeClip(Txt(s[0],14),s[0]));
 buttons.Add(b);}
 if(buttons.Count==0)Put(results,Word("No matching files or commands",Muted));focus(0);};
 input=Search(stack,"Search files and commands",populate);Put(stack,view);
 input.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Up||e.Key==Key.Down){focus(selected+(e.Key==Key.Down?1:-1));e.Handled=true;}else if(e.Key==Key.Enter&&buttons.Count>0){InvokeCommand(actions[selected]);e.Handled=true;}};
 Layer(stack,480);populate();input.Focus();
 }
 TextBlock sizeDisplay;
 void Preferences(){
 var stack=new StackPanel();var head=Put(stack,new DockPanel());var close=Put(head,Btn("x","",CloseLayer,32,32,Clear,"Close preferences"),Dock.Right);Put(head,Btn("keyboard","Shortcuts",ShortcutSettings,106,32,Raised),Dock.Right,8);Put(head,Txt("Preferences",17,true));
 Put(stack,Rule()).Margin=new Thickness(0,8,0,12);
 ThemeSetting(stack);
 Put(stack,Btn("settings","Customize appearance",Customize,double.NaN,34,Raised)).Margin=new Thickness(0,0,0,6);
 FontSetting(stack);
 var size=Put(stack,new DockPanel{Height=44});var sizeBox=Put(size,Row(),Dock.Right);var text=sizeDisplay=Txt(EditorPointSize.ToString(),14,true);text.Width=44;text.TextAlignment=TextAlignment.Center;
 Action<int> change=by=>{int pts=Math.Min(22,Math.Max(12,EditorPointSize+by));state.Look(state.DarkMode).Sizes["CodeSize"]=pts;code.FontSize=second.FontSize=pts;text.Text=pts.ToString();Persist();};
 Put(sizeBox,Btn("minus","",()=>change(-1),32,32,Raised,"Smaller text"));Put(sizeBox,text);Put(sizeBox,Btn("plus","",()=>change(1),32,32,Raised,"Larger text"));Put(size,Txt("Editor font size"));
 var wrap=Put(stack,new DockPanel{Height=44,LastChildFill=false});Put(wrap,Txt("Word wrap"));SwitchControl(wrap,"Word wrap",state.Wrap,v=>{SetWrap(v);Persist();});
 var hints=Put(stack,new DockPanel{Height=44,LastChildFill=false});Put(hints,Txt("Code suggestions"));SwitchControl(hints,"Code suggestions",state.Suggest,v=>{state.Suggest=v;Persist();});
 var motion=Put(stack,new DockPanel{Height=44,LastChildFill=false});Put(motion,Txt("Interface animations"));SwitchControl(motion,"Interface animations",state.Animate,v=>{state.Animate=v;Settings();Persist();});
 Put(stack,Word("Slate also follows the Windows animation setting.",Muted,12));Layer(stack,374);close.Focus();
 }
 void SwitchControl(DockPanel panel,string name,bool v,Action<bool> set){
 var transform=new TranslateTransform(v?16:0,0);
 var dot=new UI.SmoothBorder{Width=SlateTokens.Knob,Height=SlateTokens.Knob,CornerRadius=new CornerRadius(7),Background=B(v?"SwitchDot":"SwitchIdle"),HorizontalAlignment=HorizontalAlignment.Left,RenderTransform=transform};
 Func<Brush> trackColor=()=>B(v?"SwitchOn":"SwitchOff");
 var track=new UI.SmoothBorder{Width=SlateTokens.SwitchWidth,Height=SlateTokens.SwitchHeight,CornerRadius=new CornerRadius(10),Background=trackColor(),Padding=new Thickness(3),Child=dot};
 var b=Put(panel,Btn("","",()=>{v=!v;double x=transform.X;var from=((SolidColorBrush)track.Background).Color;transform.X=v?16:0;
 dot.Background=B(v?"SwitchDot":"SwitchIdle");
 if(Motion){
  Animate(transform,TranslateTransform.XProperty,x,transform.X,SlateTokens.Toggle);
  var paint=new SolidColorBrush(from);track.Background=paint;
  var tween=UI.Feedback.Tint(from,((SolidColorBrush)trackColor()).Color,SlateTokens.Toggle);
  tween.Completed+=(s,e)=>{if(track.Background==paint)track.Background=trackColor();};
  paint.BeginAnimation(SolidColorBrush.ColorProperty,tween);
 }else track.Background=trackColor();
 set(v);},40,30,Clear,name),Dock.Right);
 b.Content=track;
 }
 void TabButton(string name,string active){
 bool on=name==active;var row=Row();var box=Put(tabs,Box(row,0,on?"Tab":"IdleTab",Palette.Size("TabRadius")),Dock.Left,6);
 box.BorderBrush=B(on?"TabLine":Clear);box.Background=on?B("Tab"):B("IdleTab");box.Width=Palette.Size("TabSize");box.Height=Palette.Size("TabHeight");
 var t=Put(row,Btn(FileGlyph(name),Path.GetFileName(name),()=>Open(name),box.Width-32,box.Height-2,Clear,name,0,ItemColor(name,false,true)));t.Padding=new Thickness(10,0,0,0);t.HorizontalContentAlignment=HorizontalAlignment.Left;
 var caption=(TextBlock)((StackPanel)t.Content).Children[1];caption.Foreground=B(on?"TabTitle":"IdleTabTitle");caption.FontWeight=on?FontWeights.SemiBold:FontWeights.Regular;FadeClip.Wrap(t,name);
 bool pinned=P.Pinned.Contains(name);var close=Put(row,Btn(pinned?"pin":"x","",()=>{if(pinned)Pin(name);else CloseTab(name);},30,box.Height-2,Clear,pinned?"Unpin tab":"Close tab"));close.Opacity=on?.86:.55;
 ItemBindings(box,name,false,true);if(on&&!paintingTabs){Dispatcher.BeginInvoke(new Action(()=>box.BringIntoView(new Rect(-26,0,194,36))));if(tabs.IsLoaded)Reveal(box,0,2,0,SlateTokens.Selection,.70);}
 }
 void Pulse(FrameworkElement el){
 if(!Motion)return;var s=new ScaleTransform(1,1);el.RenderTransformOrigin=new Point(.5,.5);el.RenderTransform=s;
 Animate(s,ScaleTransform.ScaleXProperty,.92,1,SlateTokens.Dropdown);Animate(s,ScaleTransform.ScaleYProperty,.92,1,SlateTokens.Dropdown);
 }
 void Spin(FrameworkElement el){
 if(!Motion)return;var angle=new RotateTransform();el.RenderTransformOrigin=new Point(.5,.5);el.RenderTransform=angle;
 angle.BeginAnimation(RotateTransform.AngleProperty,new DoubleAnimation(0,360,TimeSpan.FromMilliseconds(930)){RepeatBehavior=RepeatBehavior.Forever});
 }
 void ResetFlash(Button button){var orig=button.Tag as Tuple<object,Brush>;if(orig==null)return;button.Content=orig.Item1;button.Background=orig.Item2;button.Tag=null;}
 async void Flash(Button button,string label,bool ok){
 ResetFlash(button);button.Tag=Tuple.Create(button.Content,button.Background);
 var row=Row();Put(row,Icon(ok?"check":"x",18,ok?Green:Red),Dock.Left,label==""?0:6);if(label!="")Put(row,Txt(label,13,true));
 button.Content=row;button.Background=B(ok?"SuccessFlash":"ErrorFlash");Reveal(row,0,3,0,SlateTokens.Selection);await Task.Delay(1050);
 if(button.Content==row)ResetFlash(button);
 }
 List<string> drawnMessages=new List<string>();
 Project logProject;
 int drawnPage=-1;
 Paragraph logBody;
 RichTextBox outputText;
 RichTextBox outputScroll{get{return outputText;}}
 void ShowLogs(){
 RefreshCounts();
 bool end=outputText.ExtentHeight-outputText.ViewportHeight-outputText.VerticalOffset<20;
 var items=Messages().Reverse().Where(s=>Contains(s,query.Text)).Take(250).Reverse().ToList();
 int start=0;
 if(logProject==P&&page==drawnPage&&drawnMessages.Count>0&&items.Count>=drawnMessages.Count&&drawnMessages.SequenceEqual(items.Take(drawnMessages.Count)))start=drawnMessages.Count;
 else logBody.Inlines.Clear();
 drawnPage=page;drawnMessages=items;logProject=P;
 if(items.Count==0){logBody.Inlines.Add(new Run(query.Text!=""?"No matching messages":page==1?"No problems found":page==2?"No activity yet":"Output cleared"){Foreground=B(Muted)});return;}
 if(start==items.Count)return;
 foreach(string s in items.Skip(start)){
 bool timed=s.Length>=11&&s[2]==':'&&s[5]==':';
 string msg=timed?s.Substring(11):s;
 bool ok=msg=="All checks passed"||msg=="Finished"||msg.StartsWith("Saved ")||msg.StartsWith("Built ");
 bool warning=page==1&&msg.StartsWith("Warning  ");
 bool error=page==1||lists[1].Contains(msg)||msg.Contains("time or memory limit");
 if(logBody.Inlines.Count>0)logBody.Inlines.Add(new LineBreak());
 if(timed)logBody.Inlines.Add(new Run(s.Substring(0,8)+"  "){Foreground=B("Time"),FontSize=12});
 var ic=Icon(warning?"triangle-alert":ok?"circle-check":error?"circle-x":msg.StartsWith("Checking")?"check-check":msg.StartsWith("Project")?"folder-open":"terminal",14,warning?WarningInk:ok?Green:error?Red:null);
 logBody.Inlines.Add(new InlineUIContainer(ic){BaselineAlignment=BaselineAlignment.Center});
 AddLogLine(msg,B(warning?WarningInk:ok?Green:error?Red:"Log"));}
 if(end)Dispatcher.BeginInvoke(new Action(()=>outputScroll.ScrollToEnd()),DispatcherPriority.Loaded);
 }
 void LogPanel(DockPanel panel){
 logBody=new Paragraph{Margin=new Thickness(0),LineHeight=24};var doc=new FlowDocument(logBody){FontFamily=Mono,FontSize=13,Foreground=B(Ink),PagePadding=new Thickness(0)};
 outputText=Put(panel,new RichTextBox(doc){Background=Brushes.Transparent,BorderThickness=new Thickness(0),IsReadOnly=true,IsDocumentEnabled=true,IsUndoEnabled=false,Padding=new Thickness(0),VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,Margin=new Thickness(6,11,4,0),Foreground=B(Ink),FontFamily=Mono,FontSize=13});
 var m=PointerMenu(outputText,new Dictionary<string,Action>{{"Copy selection",()=>outputText.Copy()},{"Copy all output",()=>{string txt=string.Join("\n",Messages().Where(x=>Contains(x,query.Text)));if(txt!="")Clipboard.SetText(txt);}}});
 m.Opened+=(s,e)=>((MenuItem)m.Items[0]).IsEnabled=!outputText.Selection.IsEmpty;
 }
}


// ExportDesign.ps1 supplies these metrics and Theme.cs colours to Fabric.
static class SlateTokens {
 public const int Unit=4;
 public const int Inset=12;
 public const int Section=16;
 public const int Gutter=24;
 public const int RowHeight=32;
 public const int HintDelay=600;
 public const int Hover=135;
 public const int Press=80;
 public const int Selection=180;
 public const int Tooltip=150;
 public const int Backdrop=400;
 public const int Toggle=150;
 public const int Dropdown=180;
 public const int Navigation=180;
 public const int Window=250;
 public const int PanelRadius=12;
 public const int ControlRadius=7;
 public const int MenuRadius=10;
 public const int Gap=8;
 public const int IconStroke=2;
 public const int IconSize=16;
 public const int SwitchWidth=36;
 public const int SwitchHeight=20;
 public const int Knob=14;
 public const int Heading=24;
 public const int Body=13;
 public const int Caption=12;
 public const int MenuRow=31;
 public const int MenuWidth=176;
 public const int LayoutWidth=32;
 public const int LayoutHeight=32;
}
