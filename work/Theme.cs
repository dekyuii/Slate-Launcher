using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Markup;
using System.Linq;

// The same brushes stay attached across theme changes, including to open
// menus, logs, icons, tabs and syntax colors.
static partial class Palette {
 sealed class Pair {
  public readonly Color Indigo,Dark;
  public readonly SolidColorBrush Brush;
  public Pair(string indigo,string dark){
   Indigo=Parse(indigo);Dark=Parse(dark);
   Brush=new SolidColorBrush(Dark);
  }
  public void Select(Color to,bool animate){
   Color from=Brush.Color;if(from==to&&!Brush.HasAnimatedProperties)return;
   Brush.BeginAnimation(SolidColorBrush.ColorProperty,null);
   Brush.Color=to;
   if(!animate||from==to)return;
   var fade=new ColorAnimation(from,to,TimeSpan.FromMilliseconds(SlateTokens.Selection)){
    FillBehavior=FillBehavior.Stop,EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}
   };
   Brush.BeginAnimation(SolidColorBrush.ColorProperty,fade);
  }
 }
 static Color Parse(string hex){return (Color)ColorConverter.ConvertFromString("#"+hex);}
 //                         Indigo     Dark
 static readonly Dictionary<string,Pair> colors=new Dictionary<string,Pair>{
  {"ToolInk", new Pair("FFFFFF","FFFFFF")},
  {"Canvas",       new Pair("0C0D16","090909")},
  {"Paper",        new Pair("151623","161616")},
  {"Night",        new Pair("10111C","101010")},
  {"Raised",       new Pair("222436","242424")},
  {"Field",        new Pair("10121F","101010")},
  {"PanelLine",    new Pair("303249","303030")},
  {"EditorLine",   new Pair("35374F","2B2B2B")},
  {"FieldLine",    new Pair("34364A","373737")},
  {"ButtonLine",   new Pair("303349","393939")},
  {"Rule",         new Pair("292C41","303030")},
  {"Ink",          new Pair("F0F1FA","EBEBEB")},
  {"Muted",        new Pair("A0A6BF","A2A2A2")},
  {"ControlText",  new Pair("CDD1E4","D3D3D3")},
  {"Label",        new Pair("C8CCDE","CACACA")},
  {"Accent",       new Pair("6963F8","AD9AFF")},
  {"AccentInk",    new Pair("FFFFFF","19132C")},
  {"Active",       new Pair("343464","313131")},
  {"Tab",          new Pair("282A46","262626")},
  {"TabLine",      new Pair("484977","424242")},
  {"SwitchOff",    new Pair("3B4056","414141")},
  {"SwitchDot",    new Pair("FAFBFF","211937")},
  {"Highlight",    new Pair("26A7AEFF","18FFFFFF")},
  {"ActionHover",  new Pair("30FFFFFF","34FFFFFF")},
  {"CurrentLine",  new Pair("232940","202020")},
  {"Selection",    new Pair("675E5FCC","77646675")},
  {"Gutter",       new Pair("797F9B","838383")},
  {"Caret",        new Pair("B0AFFF","C4B5FF")},
  {"Search",       new Pair("1B1D2F","1E1E1E")},
  {"SearchLine",   new Pair("313449","333333")},
  {"Keycap",       new Pair("25273B","282828")},
  {"KeyLabel",     new Pair("BDC1DA","C1C1CF")},
  {"Orbit",        new Pair("222348","202020")},
  {"OrbitLine",    new Pair("393A6A","383838")},
  {"OrbitText",    new Pair("D1D4F0","D8D3E6")},
  {"Ring1",        new Pair("A092FF","B29AFF")},
  {"Ring2",        new Pair("7B77ED","9074D0")},
  {"Ring3",        new Pair("635ED0","70579F")},
  {"Ring4",        new Pair("524EA5","59427D")},
  {"Ring5",        new Pair("424180","433358")},
  {"Menu",         new Pair("1E2030","202020")},
  {"MenuLine",     new Pair("393B52","3B3B3B")},
  {"MenuHover",    new Pair("393961","363636")},
  {"Context",      new Pair("1E2032","202020")},
  {"ContextLine",  new Pair("484C6A","41414A")},
  {"Dialog",       new Pair("1A1C2C","1B1B1B")},
  {"DialogLine",   new Pair("414464","3B3B3B")},
  {"Veil",         new Pair("90080914","93000000")},
  {"Notice",       new Pair("23263D","232323")},
  {"NoticeLine",   new Pair("444868","404048")},
  {"TrashEntry",   new Pair("202336","212121")},
  {"TreePick",new Pair("313466","303030")},
  {"Time",         new Pair("868DAA","888894")},
  {"Log",          new Pair("D8DBEB","DADADA")}
 };
 static readonly Dictionary<string,SolidColorBrush> fixedColors=new Dictionary<string,SolidColorBrush>();
 public static bool Themed(string key){return key!=null&&colors.ContainsKey(key);}
 public static SolidColorBrush Get(string key){
  Pair slot;if(colors.TryGetValue(key,out slot))return slot.Brush;
  SolidColorBrush brush;
  if(!fixedColors.TryGetValue(key,out brush)){
   brush=new SolidColorBrush(Parse(key));brush.Freeze();fixedColors.Add(key,brush);
  }
  return brush;
 }

}

partial class Slate {
 public static Brush B(string key){return Palette.Get(key);}
 Button modeButton;
 void ThemeShortcut(DockPanel bar){
  modeButton=Put(bar,Btn("","",ToggleTheme,32,32),Dock.Right,6);
  UpdateModeButton();
 }
 void UpdateModeButton(){
  string label=state.DarkMode?"Switch to Indigo":"Switch to Dark";
  modeButton.ToolTip=label;
  AutomationProperties.SetName(modeButton,label);
  modeButton.Content=Icon("moon",18,state.DarkMode?Sun:GlyphInk);
 }
 void ToggleTheme(){SetDark(!state.DarkMode);}
 void SetDark(bool dark){
  if(state.DarkMode==dark)return;
  state.DarkMode=dark;
  Palette.Attach(state);Palette.Select(dark,Motion);ApplyDesign(true,state.Look(dark).Colors.Keys.Any(k=>k.StartsWith("@")));UpdateTooltipColors();
  UpdateModeButton();
  if(sizeDisplay!=null)sizeDisplay.Text=EditorPointSize.ToString();
  Pulse(modeButton);
  Persist();
 }
 void ThemeSetting(StackPanel stack){
  var choices=Put(stack,new Grid{Height=86,Margin=new Thickness(0,2,0,10)});
  choices.ColumnDefinitions.Add(new ColumnDefinition());choices.ColumnDefinitions.Add(new ColumnDefinition());
  AutomationProperties.SetName(choices,"Color theme");
  var buttons=new Button[2];var checks=new FrameworkElement[2];
  Action update=()=>{
   for(int i=0;i<2;i++){
    bool selected=(i==0)==state.DarkMode;
    checks[i].Visibility=selected?Visibility.Visible:Visibility.Hidden;
    buttons[i].BorderBrush=B(selected?Sun:"FieldLine");
    buttons[i].Background=B(selected?Active:Raised);
    AutomationProperties.SetItemStatus(buttons[i],selected?"Selected":"");
   }
  };
  for(int i=0;i<2;i++){
   bool dark=i==0;var title=dark?"Dark":"Indigo";
   var b=buttons[i]=Put(choices,Btn("","",()=>{SetDark(dark);update();},double.NaN,86,Raised,title+" theme"));
   Grid.SetColumn(b,i);b.Margin=new Thickness(i==0?0:5,0,i==0?5:0,0);
   b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
   var body=new StackPanel{Margin=new Thickness(8,0,8,0)};b.Content=body;
   Put(body,ThemeSwatch(dark));
   var label=Put(body,new DockPanel{Margin=new Thickness(3,6,3,0)});
   checks[i]=Put(label,Icon("check",16,Sun),Dock.Right);
   Put(label,Txt(title,13,true));
  }
  update();
 }
 // Small previews use fixed colors from each scheme even when the rest
 // of the window transitions to the other scheme.
 FrameworkElement ThemeSwatch(bool dark){
  var c=new Canvas{Width=148,Height=44,ClipToBounds=true,IsHitTestVisible=false};
  Action<double,double,double,double,double,string> block=(x,y,w,h,r,token)=>{
   Brush paint=Palette.Themed(token)?new SolidColorBrush(Palette.Sample(token,dark)):B(token);
   var box=Put(c,new UI.SmoothBorder{Width=w,Height=h,CornerRadius=new CornerRadius(r),Background=paint});
   Canvas.SetLeft(box,x);Canvas.SetTop(box,y);
  };
  block(0,0,148,44,5,"Canvas");block(3,3,33,38,3,"Paper");block(39,3,106,38,3,"Night");
  block(7,9,19,3,1.5,"Muted");block(6,16,27,7,2,"Active");block(10,18,15,3,1.5,"Ink");block(10,27,13,3,1.5,"Muted");
  block(47,10,15,3,1.5,"Keyword");block(66,10,23,3,1.5,"Ink");block(94,10,18,3,1.5,"SyntaxString");
  block(54,18,19,3,1.5,"Function");block(77,18,9,3,1.5,"Bracket");
  block(47,26,14,3,1.5,"Keyword");block(119,27,19,8,2,"Accent");
  return new Viewbox{Child=c,Height=44,Stretch=Stretch.Uniform};
 }
}

partial class Slate {
 // WPF freezes application resources. Tooltips use their own copies so the live brushes stay animatable.
 void UpdateTooltipColors(){
  var app=Application.Current.Resources;
  foreach(string key in new[]{"Menu","MenuLine","Ink"})app["Slate"+key]=new SolidColorBrush(Palette.Sample(key,state.DarkMode));
 }
 void ThemeResources(){
  var app=Application.Current.Resources;
  UpdateTooltipColors();
  app[typeof(ToolTip)]=(Style)XamlReader.Parse(@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ToolTip'>
    <Setter Property='Foreground' Value='{DynamicResource SlateInk}'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ToolTip'>
      <Border Background='{DynamicResource SlateMenu}' BorderBrush='{DynamicResource SlateMenuLine}' CornerRadius='6' BorderThickness='1' Padding='9,5'>
        <ContentPresenter/>
      </Border>
    </ControlTemplate></Setter.Value></Setter>
  </Style>");
 }
 ContextMenu PointerMenu(FrameworkElement target,IEnumerable<KeyValuePair<string,Action>> actions){
  var m=MakeMenu(target,actions);
  m.Placement=PlacementMode.MousePoint;m.MinWidth=148;m.VerticalOffset=0;
  target.ContextMenu=m;
  return m;
 }
 void TextMenu(TextBox box){
  var menu=PointerMenu(box,new Dictionary<string,Action>{
   {"Cut",box.Cut},{"Copy",box.Copy},{"Paste",box.Paste},{"Select all",box.SelectAll}
  });
  menu.Opened+=(s,e)=>{
   ((MenuItem)menu.Items[0]).IsEnabled=((MenuItem)menu.Items[1]).IsEnabled=box.SelectionLength>0;
   ((MenuItem)menu.Items[3]).IsEnabled=box.Text.Length>0;
  };
 }
}


