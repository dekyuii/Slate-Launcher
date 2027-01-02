using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Text.RegularExpressions;

partial class Slate {
 static bool Removal(string text){
  return !string.IsNullOrEmpty(text)&&Regex.IsMatch(text,@"\bremove\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
 }

 static Brush PromptTint(string key,double opacity){
  var color=Palette.Get(key).Color;
  color.A=(byte)Math.Round(color.A*opacity);
  return new SolidColorBrush(color);
 }
 bool Confirm(string message){
  string verb=message.Split(' ')[0];
  switch(verb){

   case "Delete":return Prompt("Delete file",message,"Delete","trash-2");
   case "Clear":return Prompt("Clear editor",message,"Clear","eraser");
   case "Disconnect":return Prompt("Disconnect repository",message,"Disconnect","unlink");
   case "Replace":return Prompt("Replace existing content",message,"Replace","triangle-alert");
   case "Restore":return Prompt("Restore revision",message,"Restore","restore");
   case "Push":return Prompt("Push to origin",message,"Push","upload");
   case "Fast-forward":return Prompt("Pull from origin",message,"Pull","download");
   case "Unstage":return Prompt("Unstage changes",message,"Unstage","minus");
   case "Save":return Prompt("Stage changes",message,"Save and stage","check-check");
   default:return Prompt("Confirm changes",message,"Continue","check");
  }
 }
 void NoticeDialog(string message,string title="Slate"){
  if(mainViews!=null&&message.IndexOf("\n\n",StringComparison.Ordinal)<0){
   Announce(title,message,NoticeState.Error);return;
  }
  Prompt(title,message,"OK","info",null);
 }
 // Modrinth mark from Simple Icons, in its original 24-unit view box.
 static readonly Geometry ModrinthMark=Geometry.Parse("M12.252.004a11.78 11.768 0 0 0-8.92 3.73 11 10.999 0 0 0-2.17 3.11 11.37 11.359 0 0 0-1.16 5.169c0 1.42.17 2.5.6 3.77.24.759.77 1.899 1.17 2.529a12.3 12.298 0 0 0 8.85 5.639c.44.05 2.54.07 2.76.02.2-.04.22.1-.26-1.7l-.36-1.37-1.01-.06a8.5 8.489 0 0 1-5.18-1.8 5.34 5.34 0 0 1-1.3-1.26c0-.05.34-.28.74-.5a37.572 37.545 0 0 1 2.88-1.629c.03 0 .5.45 1.06.98l1 .97 2.07-.43 2.06-.43 1.47-1.47c.8-.8 1.48-1.5 1.48-1.52 0-.09-.42-1.63-.46-1.7-.04-.06-.2-.03-1.02.18-.53.13-1.2.3-1.45.4l-.48.15-.53.53-.53.53-.93.1-.93.07-.52-.5a2.7 2.7 0 0 1-.96-1.7l-.13-.6.43-.57c.68-.9.68-.9 1.46-1.1.4-.1.65-.2.83-.33.13-.099.65-.579 1.14-1.069l.9-.9-.7-.7-.7-.7-1.95.54c-1.07.3-1.96.53-1.97.53-.03 0-2.23 2.48-2.63 2.97l-.29.35.28 1.03c.16.56.3 1.16.31 1.34l.03.3-.34.23c-.37.23-2.22 1.3-2.84 1.63-.36.2-.37.2-.44.1-.08-.1-.23-.6-.32-1.03-.18-.86-.17-2.75.02-3.73a8.84 8.839 0 0 1 7.9-6.93c.43-.03.77-.08.78-.1.06-.17.5-2.999.47-3.039-.01-.02-.1-.02-.2-.03Zm3.68.67c-.2 0-.3.1-.37.38-.06.23-.46 2.42-.46 2.52 0 .04.1.11.22.16a8.51 8.499 0 0 1 2.99 2 8.38 8.379 0 0 1 2.16 3.449 6.9 6.9 0 0 1 .4 2.8c0 1.07 0 1.27-.1 1.73a9.37 9.369 0 0 1-1.76 3.769c-.32.4-.98 1.06-1.37 1.38-.38.32-1.54 1.1-1.7 1.14-.1.03-.1.06-.07.26.03.18.64 2.56.7 2.78l.06.06a12.07 12.058 0 0 0 7.27-9.4c.13-.77.13-2.58 0-3.4a11.96 11.948 0 0 0-5.73-8.578c-.7-.42-2.05-1.06-2.25-1.06Z");
 static Border ConfirmationSurface(StackPanel stack){
  var card=Box(stack,20,Paper,14);
  var color=Palette.Get("Notice").Color;color.A=255;
  card.Background=new SolidColorBrush(color);
  card.BorderBrush=PromptTint("NoticeLine",.48);
  return card;
 }
 static Border ConfirmationInset(UIElement child,int padding){
  var inset=Box(child,padding,Paper,8);
  var color=Palette.Get("Notice").Color;
  inset.Background=new SolidColorBrush(Color.FromRgb((byte)(color.R*.62),(byte)(color.G*.62),(byte)(color.B*.62)));
  inset.BorderThickness=new Thickness(0);
  return inset;
 }
 bool ConfirmMod(ModInfo mod,ModInfo[] files){
  return ConfirmSelection(new[]{mod},files,0);
 }
 void SelectionHero(DockPanel hero,ModInfo[] items,int target,Brush surface){
  int count=items.Length,shown=Math.Min(count,8);
  bool stacked=count>4;
  var icons=Put(hero,new Canvas{Height=36,Width=36+26*(shown-1+(count>shown?1:0))},stacked?Dock.Top:Dock.Left);
  icons.HorizontalAlignment=HorizontalAlignment.Left;
  icons.Margin=stacked?new Thickness(0,0,0,8):new Thickness(0,0,12,0);
  for(int i=0;i<shown+(count>shown?1:0);i++){
   bool more=i==shown;
   var image=more?null:DecodeModIcon(items[i]);
   FrameworkElement art=image!=null?(FrameworkElement)new Image{Source=image,Stretch=Stretch.UniformToFill}:
    Icon(more?"plus":target==0?"file-jar":"layers",more?17:20,Accent);
   var inset=Box(art,0,Raised,8);
   if(more)inset.Background=PromptTint(Accent,.15);
   inset.Width=inset.Height=32;inset.BorderThickness=new Thickness(0);
   inset.Clip=new RectangleGeometry(new Rect(0,0,32,32),8,8);
   var frame=Put(icons,new Border{Child=inset,BorderThickness=new Thickness(2),BorderBrush=surface,CornerRadius=new CornerRadius(10)});
   frame.ToolTip=more?(count-shown)+" more":items[i].title;
   Canvas.SetLeft(frame,26*i);
  }
  var labels=Put(hero,new StackPanel{VerticalAlignment=VerticalAlignment.Center});
  string names=items[0].title+(count==2?" & ":", ")+items[1].title;
  var line=Put(labels,new DockPanel{HorizontalAlignment=HorizontalAlignment.Left});
  if(count>2)Put(line,Txt(" & more",16,true),Dock.Right);
  Put(line,Txt(names,16,true)).ToolTip=names;
  Space(Put(labels,Word(count+" "+titles[target].ToLowerInvariant()+" selected","DetailText",13)),4);
 }
 bool ConfirmSelection(ModInfo[] items,ModInfo[] files,int target,LibraryEntry[] removal=null){
  bool removing=removal!=null;
  bool folders=removing&&removal.Any(x=>x.directory);
  var mod=items[0];
  var selected=new System.Collections.Generic.HashSet<string>(items.Select(x=>x.id));
  if(!selected.IsSubsetOf(files.Select(x=>x.id)))throw new InvalidOperationException("A selected item is missing from the installation plan.");
  var root=Array.Find(files,x=>x.id==mod.id);
  string verb=removing?"Remove":target>=3?"Download":"Install";
  string caption=verb+" "+(items.Length==1?LibraryKind(target):titles[target].ToLowerInvariant());
  var dialog=new Window{Owner=this,Title=caption,WindowStyle=WindowStyle.None,AllowsTransparency=true,
   Background=Brushes.Transparent,ShowInTaskbar=false,ResizeMode=ResizeMode.NoResize,FontFamily=Sans,
   UseLayoutRounding=true,Width=Math.Min(436,ActualWidth-32),SizeToContent=SizeToContent.Height,
   WindowStartupLocation=WindowStartupLocation.CenterOwner};
  var stack=new StackPanel();
  var card=ConfirmationSurface(stack);
  dialog.Content=card;
  var head=Put(stack,new DockPanel());
  string glyph=removing?"trash-2":"download",tint=removing?Red:Accent;
  var badge=Put(head,Box(Icon(glyph,19,tint),8,Raised,9),Dock.Left,12);
  badge.Background=PromptTint(tint,.12);badge.BorderThickness=new Thickness(0);
  Put(head,Btn("x","",()=>dialog.Close(),28,28,Clear,"Close"),Dock.Right);
  var heading=Put(head,Txt(caption,17,true));if(removing)heading.Foreground=B(Red);
  var hero=Space(Put(stack,new DockPanel()),16,16);
  if(items.Length>1)SelectionHero(hero,items,target,card.Background);
  else{
   var image=DecodeModIcon(mod);
   var art=Box(image==null?Icon(folders?"folder":target==0?"file-jar":"layers",32,Accent):(FrameworkElement)new Image{Source=image,Stretch=Stretch.UniformToFill},0,Raised,10);
   art.Width=art.Height=48;art.Clip=new RectangleGeometry(new Rect(0,0,48,48),10,10);
   art.BorderThickness=new Thickness(0);
   Put(hero,art,Dock.Left,12);
   var labels=Put(hero,new StackPanel{VerticalAlignment=VerticalAlignment.Center});
   var title=Put(labels,Txt(mod.title,17,true));
   title.TextWrapping=TextWrapping.Wrap;title.LineStackingStrategy=LineStackingStrategy.BlockLineHeight;title.LineHeight=23;title.MaxHeight=46;title.TextTrimming=TextTrimming.CharacterEllipsis;
   title.ToolTip=mod.title;title.ToolTipOpening+=(s,e)=>e.Handled=title.ActualHeight<44;
   string release=Regex.Replace(root.number??"", @"^mc\d+\.\d+(?:\.\d+)?-(?=\d)|-fabric$|\+(?:mc)?\d+\.\d+(?:\.\d+)?$", "",RegexOptions.IgnoreCase);
   var version=Space(Put(labels,Word(string.IsNullOrWhiteSpace(release)?(removing&&root.title==mod.title?Friendly(LibraryKind(target)):root.title):"Version "+release,"DetailText",13)),4);
   if(release!=root.number)version.ToolTip=root.number;
  }
  var disclosure=new StackPanel();
  Space(Put(stack,ConfirmationInset(disclosure,0)),0,16);
  var expand=Put(disclosure,Btn("","",()=>{},double.NaN,36,Clear,removing?"Inspect items to remove":"Inspect installation files"));
  expand.FocusVisualStyle=null;
  expand.HorizontalContentAlignment=HorizontalAlignment.Stretch;expand.Padding=new Thickness(12,0,12,0);
  var bar=new DockPanel{LastChildFill=false};expand.Content=bar;
  Put(bar,Icon("layers",16,Accent),Dock.Left,8);
  var arrow=Put(bar,Icon("chevron-down",14,Ink),Dock.Right);
  arrow.RenderTransformOrigin=new Point(.5,.5);
  Put(bar,Word(files.Length+(folders?(files.Length==1?" folder":" items"):(files.Length==1?" file":" files"))+" to "+verb.ToLowerInvariant(),Ink));
  int dependencies=files.Count(f=>!selected.Contains(f.id));
  if(dependencies>0)Put(bar,Word(dependencies+(dependencies==1?" dependency":" dependencies"),"DetailText",12),Dock.Right,8);
  var list=new StackPanel{Margin=new Thickness(5,0,5,6)};
  for(int i=0;i<files.Length;i++){
   var f=files[i];
   var line=Put(list,new DockPanel{Margin=new Thickness(8,4,8,4)});
   string fileIcon=removing?(removal[i].directory?"folder":target==0?"file-jar":FileGlyph(f.title)):FileGlyph(f.title);
   Put(line,Icon(fileIcon,18,selected.Contains(f.id)?Accent:Ink),Dock.Left,8);
   var text=Put(line,new StackPanel{VerticalAlignment=VerticalAlignment.Center});
   var file=Put(text,Word(f.title,Ink,13));file.TextWrapping=TextWrapping.Wrap;file.TextTrimming=TextTrimming.None;
   if(removing){
    string disk=System.IO.Path.GetFileName(removal[i].path);
    if(disk!=f.title){
     var actual=Put(text,Word(disk,Muted,12));actual.TextWrapping=TextWrapping.Wrap;actual.TextTrimming=TextTrimming.None;
    }
   }
  }
  var scroll=Put(disclosure,Scroll(list));
  scroll.Height=0;scroll.Opacity=0;scroll.ClipToBounds=true;
  var turn=new RotateTransform();arrow.RenderTransform=turn;
  bool open=false;
  expand.Click+=(s,e)=>{
   open=!open;
   if(open)scroll.ScrollToTop();
   list.Measure(new Size(disclosure.ActualWidth,double.PositiveInfinity));
   double available=Math.Min(ActualHeight,SystemParameters.WorkArea.Height)-dialog.ActualHeight+scroll.ActualHeight-48;
   double height=Math.Min(list.DesiredSize.Height,Math.Min(184,Math.Max(52,available)));
   scroll.IsEnabled=open;
   Glide(scroll,HeightProperty,open?height:0,SlateTokens.Dropdown);
   Glide(scroll,OpacityProperty,open?1:0,SlateTokens.Dropdown);
   Glide(turn,RotateTransform.AngleProperty,open?180:0,SlateTokens.Dropdown);
  };
  if(removing){
   var note=Space(Put(stack,Word(folders?"Folders move to Slate trash with all their contents.":target==0?"Other mods may depend on these files. Settings are kept.":"Moves to Slate trash. Undo from the notification.","DetailText",13)),0,16);
   note.TextWrapping=TextWrapping.Wrap;note.LineHeight=18;
  }
  var foot=Put(stack,new DockPanel{LastChildFill=false});
  var confirm=Put(foot,Btn(glyph,verb,()=>dialog.DialogResult=true,!removing&&target>=3?122:104,36,removing?Raised:Accent),Dock.Right);
  if(removing){confirm.Background=PromptTint(Red,.12);confirm.BorderBrush=PromptTint(Red,.28);}
  var cancel=Put(foot,Btn("","Cancel",()=>dialog.DialogResult=false,84,36,Raised),Dock.Right,8);
  if(target==0){
   var fabric=Put(foot,ReleaseMark("Fabric"),Dock.Left,12);fabric.ToolTip=removing?"Fabric":"Selects Fabric";
   System.Windows.Automation.AutomationProperties.SetName(fabric,(string)fabric.ToolTip);
  }
  if(!removing||removal.All(x=>System.IO.Path.GetFileName(x.path).StartsWith("slate-",StringComparison.OrdinalIgnoreCase))){
  var source=Put(foot,new System.Windows.Shapes.Path{Data=ModrinthMark,Width=18,Height=18,Stretch=Stretch.Uniform,
   Fill=B(Green),VerticalAlignment=VerticalAlignment.Center,ToolTip="Modrinth"},Dock.Left);
  System.Windows.Automation.AutomationProperties.SetName(source,"Source: Modrinth");
  }
  dialog.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){e.Handled=true;dialog.Close();}};
  dialog.SizeChanged+=(s,e)=>{
   if(dialog.IsLoaded&&e.HeightChanged)dialog.Top=Top+(ActualHeight-e.NewSize.Height)/2;
  };
  dialog.Loaded+=(s,e)=>{cancel.Focus();PickerZoom(card,.965,SlateTokens.Window);};
  return dialog.ShowDialog()==true;
 }
 bool Prompt(string title,string message,string action,string glyph,string cancel="Cancel",Action alternative=null){
  bool destructive=Removal(action)||glyph=="trash-2";
  string tint=destructive?Red:glyph=="triangle-alert"?Sun:Accent;
  var dialog=new Window{Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner,
   Title=title,WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=Brushes.Transparent,
   ShowInTaskbar=false,ResizeMode=ResizeMode.NoResize,Width=396,SizeToContent=SizeToContent.Height,
   FontFamily=Sans,UseLayoutRounding=true};
  var stack=new StackPanel();
  var card=ConfirmationSurface(stack);
  dialog.Content=card;
  var header=Put(stack,new DockPanel());
  var badge=Box(Icon(glyph,19,tint),8,Raised,9);
  badge.Background=PromptTint(tint,.12);
  badge.BorderThickness=new Thickness(0);
  Put(header,badge,Dock.Left,12);
  Put(header,Btn("x","",()=>dialog.Close(),30,32,Clear,"Close"),Dock.Right);
  var heading=Put(header,Txt(title,17,true));
  if(destructive)heading.Foreground=B(Red);
  var content=new StackPanel();
  var body=Put(content,Word(message,"DetailText",13));
  body.TextWrapping=TextWrapping.Wrap;body.TextTrimming=TextTrimming.None;body.LineHeight=18;
  var scroll=Put(stack,new ScrollViewer{Content=ConfirmationInset(content,12),MaxHeight=Math.Min(320,SystemParameters.WorkArea.Height*.52),
   HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
  scroll.Margin=new Thickness(0,16,0,0);
  var row=Put(stack,Row());row.HorizontalAlignment=HorizontalAlignment.Right;row.Margin=new Thickness(0,16,0,0);
  Button safe=null;
  if(cancel!=null)safe=Put(row,Btn("",cancel,()=>{if(alternative!=null)alternative();dialog.DialogResult=false;},Math.Max(82,28+cancel.Length*7),35,Raised),Dock.Left,8);
  var yes=Put(row,Btn(action=="OK"?"check":glyph,action,()=>dialog.DialogResult=true,Math.Max(96,56+action.Length*7),35,destructive?Raised:Accent));
  if(destructive){
   yes.Background=PromptTint(Red,.12);
   yes.BorderBrush=PromptTint(Red,.28);
  }
  dialog.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){e.Handled=true;dialog.Close();}};
  dialog.Loaded+=(s,e)=>{(safe??yes).Focus();PickerZoom((FrameworkElement)dialog.Content,.965,SlateTokens.Window);};
  return dialog.ShowDialog()==true;
 }
}
