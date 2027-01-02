using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.IO.Compression;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
partial class Slate{
 sealed partial class Studio {
  Button ButtonFor(string symbol,string caption,Action action,double width,double height=30,string bg=Clear,string hint=null){
   return host.Btn(symbol,caption,action,width,height,bg,hint);
  }
  Button Tool(string sym,string tip,Action fn,bool selected=false){
   var b=ButtonFor(sym,"",fn,30,30,selected?"NavPick":Clear,tip);
   b.Padding=new Thickness(0);return b;
  }
  Border saveMark;
  void SaveState(string label){
   if(saveText==null||saveText.Text==label)return;
   saveText.Text=label;
   bool saved=label=="Saved",failed=label=="Save failed";
   saveMark.Child=host.Icon(saved?"save-check":failed?"triangle-alert":"save",16,saved?Green:failed?Red:Muted);
   saveText.Foreground=B(failed?Red:Muted);
  }
  static void RoundPicker(Grid grid,double radius){
   grid.SizeChanged+=(s,e)=>grid.Clip=new RectangleGeometry(new Rect(e.NewSize),radius,radius);
  }
  TextBlock saveText,titleText,dimText,countLabel,pageText;
  StackPanel rail,options,layers;
  DockPanel layerHeader,tabs;
  Canvas grid;
  Grid libraryArea;
  StackPanel libMessage;
  TextBox search;
  Button category,undoButton,redoButton,compare;
  bool mine;
  string group="",query="";
  
  string[] filtered=new string[0];
  
  static readonly string[] featured={"diamond_sword","netherite_sword","iron_sword","golden_sword","diamond_pickaxe","bow","trident","shield","diamond","emerald","gold_ingot","apple","netherrack","grass_block_top","stone","oak_planks","diamond_ore","obsidian","glowstone","bookshelf","crafting_table_front","tnt_side","dirt","sand","torch","water_bucket","ender_pearl","totem_of_undying"};
  static string Human(string s){s=s.Split('/').Last().Replace('_',' ');return char.ToUpper(s[0])+s.Substring(1);}
  static int Rank(string k){
   if(!Regex.IsMatch(k,@"^(items?|blocks?)/[^/]+$"))return 1000;
   int i=Array.IndexOf(featured,k.Split('/')[1]);
   return i<0?1000:i;
  }
  public async void Show(bool entering){
   int gap=Palette.Size("PanelGap");
   var shell=host.launchBody;
   var bar=new DockPanel();
   packBar=Space(Put(shell,Card(bar,9),Dock.Top),0,gap);
   Put(bar,ButtonFor("download","Install",()=>Export(true),98,34,Accent),Dock.Right);
   var archiveButton=Put(bar,ButtonFor("folder-open","ZIP",()=>{},84,34,Raised,"Pack and texture files"),Dock.Right,8);
   archiveButton.Click+=(s,e)=>host.Popup(archiveButton,new[]{
    ActPair("Import ZIP…",ImportZip),ActPair("Export ZIP…",()=>Export(false)),ActPair("Manage packs…",ShelfMenu),
    ActPair("Import PNG…",Import),ActPair("Export PNG…",SavePng)});
   Put(bar,Rule(true),Dock.Right);
   Put(bar,ButtonFor("plus","New",()=>PathDialog(true),74,34,Clear,"New texture"),Dock.Right);
   Put(bar,host.PickButton(version,"layers",122,host.Versions),Dock.Left,8);
   var title=host.Input(bar,draft.name,"Pack name",133);title.MaxLength=64;
   title.TextChanged+=(s,e)=>{draft.name=title.Text;Schedule(false);};
   var extras=Put(bar,Row(),Dock.Right,5);
   Put(extras,Tool("color-fan","Adjust colors",AdjustColors));
   Put(extras,Tool("play","Animation timeline",Timeline));
   Put(extras,Tool("history","Texture history",Revisions));
   Put(extras,Rule(true));
   bar.SizeChanged+=(s,e)=>extras.Visibility=bar.ActualWidth>790?Visibility.Visible:Visibility.Collapsed;
   var status=Space(Put(bar,new DockPanel()),0,0,12);
   saveMark=Put(status,new Border{VerticalAlignment=VerticalAlignment.Center},Dock.Left,6);
   saveText=Put(status,Word("",Muted,12));
   SaveState(dirty?"Saving…":"Saved");
   var body=Put(shell,new DockPanel());studioBody=body;
   var left=new DockPanel();browserCard=Put(body,Card(left,12),Dock.Left);
   browserGrip=host.PaneGrip(body,Dock.Left,"textures",()=>browserCard.Width,(n,reset)=>{
    host.opt.textureWidth=reset?0:host.ClampSize(n,202,CenterBudget-inspector.Width);SizeStudio();
   },host.SaveLaunch,()=>new Stops(202,body.ActualWidth<960?206:260,CenterBudget-inspector.Width,40));
   SceneSlot();
   inspector=Put(body,new DockPanel(),Dock.Right);
   inspectorGrip=host.PaneGrip(body,Dock.Right,"inspector",()=>inspector.Width,(n,reset)=>{
    host.opt.inspectorWidth=reset?0:host.ClampSize(n,205,CenterBudget-BrowserSpace);SizeStudio();
   },host.SaveLaunch,()=>new Stops(205,body.ActualWidth<960?210:238,CenterBudget-BrowserSpace,34));
   var center=Put(body,new DockPanel());paintArea=center;
   Browser(left);Inspector(inspector,gap);
   SizeStudio();body.SizeChanged+=(s,e)=>{if(body==studioBody)SizeStudio();};
   rail=new StackPanel();var scroll=Scroll(rail);var strip=Space(Put(center,Card(scroll,6),Dock.Left),0,0,0,gap);strip.Width=46;toolsCard=strip;
   var board=new DockPanel();canvasCard=Put(center,Card(board,0));
   var head=Put(board,new DockPanel{Margin=new Thickness(12,8,12,8)},Dock.Top);
   Button more=null;more=Put(head,Tool("more","Texture actions",()=>Actions(more)),Dock.Right);
   Put(head,Tool("box","Native preview",BlockOpen),Dock.Right);
   compare=Put(head,Tool("paint-eye","Hold to see the vanilla texture",()=>{}),Dock.Right);
   compare.PreviewMouseLeftButtonDown+=(s,e)=>{
    if(!entries.ContainsKey(key))return;
    try{using(var zip=ZipFile.OpenRead(library)){
     var p=Vanilla(zip,key);art.Source=Art(p.w,p.h,p.Layer.px);titleText.Text="Vanilla · "+Human(key);
    }}catch(Exception ex){Note(ex.Message,true);}
   };
   compare.LostMouseCapture+=(s,e)=>{Render();titleText.Text=Human(key);};
   redoButton=Put(head,Tool("redo","Redo  ·  Ctrl Y",()=>History(true)),Dock.Right);
   undoButton=Put(head,Tool("undo","Undo  ·  Ctrl Z",()=>History(false)),Dock.Right);
   AddTabs(head);
   options=Space(Put(board,Row(),Dock.Top),0,8,10,10);
   var foot=Put(board,new DockPanel{Margin=new Thickness(12,4,12,4)},Dock.Bottom);
   Put(foot,Tool("expand","Fit canvas  ·  Ctrl 0",()=>Zoom(0,new Point())),Dock.Right);
   Action<int> scale=dir=>Zoom(dir,new Point(stage.ActualWidth/2,stage.ActualHeight/2));
   Put(foot,Tool("plus","Zoom in",()=>scale(1)),Dock.Right);
   zoomText=Put(foot,Word("",Ink,12),Dock.Right);zoomText.Width=48;zoomText.TextAlignment=TextAlignment.Center;
   Put(foot,Tool("minus","Zoom out",()=>scale(-1)),Dock.Right);
   dimText=Put(foot,Word("",Muted,12),Dock.Left,14);coords=Put(foot,Word("",Muted,12));
   Stage(board);Tools();RefreshPicture();RefreshLibrary();StudioPanels();SizeStudio();
   if(entering){
    host.Arrive(packBar,0,-7);host.Arrive(browserCard,-11,0,15);
    host.Arrive(center,0,12,10);host.Arrive(inspector,11,0,28);
   }
   if(!host.busy)Note("Paint with left click   ·   Right click paints secondary   ·   E erases   ·   Alt samples   ·   Space pans");
   await Library();if(Visible&&!previewClosed&&live==null&&HasInspector(version)&&entries.Count>0)BlockOpen();
  }
  void Select(string name){
   if(!Flush())return;
   if(key==name&&(draft.files.ContainsKey(name)||entries.ContainsKey(name))){stage.Focus();return;}
   KeepView();
   try{
    Load(name);ViewState view;if(views.TryGetValue(name,out view)){zoom=view.scale;panX=view.x;panY=view.y;selection=view.region;}
    Tabs();Schedule(false);RefreshPicture();Highlight();stage.Focus();
    Note(name+".png   ·   "+(draft.files.ContainsKey(name)?"In your pack":"Vanilla reference · Paint to add to your pack"));
   }catch(Exception ex){Note(ex.Message,true);}
  }
  void Remove(string name){
   if(!Flush()||!draft.files.ContainsKey(name)||!host.Prompt("Remove texture",name+" will be removed from this pack.","Remove","trash-2"))return;
   string id=draft.files[name];draft.files.Remove(name);views.Remove(name);draft.open.Remove(name);
   if(key==name){
    string fallback=entries.ContainsKey(name)?name:draft.files.Keys.FirstOrDefault();
    if(fallback!=null)Load(fallback);else {key=VersionPath("item/diamond");pic=Sample();selection=Int32Rect.Empty;undo.Clear();redo.Clear();zoom=panX=panY=0;}
   }
   Schedule(false);if(Flush())File.Delete(FileFor(id));
   if(inspection!=null)inspection.Invalidate();else if(live!=null)LoadScene();
   Tabs();RefreshPicture();RefreshLibrary();
  }
  void RefreshPicture(){
   if(currentTabMeta!=pic.meta)Tabs();
   titleText.Text=Human(key);titleText.ToolTip=key+".png";dimText.Text=pic.w+" × "+pic.h+" px";
   undoButton.Opacity=undo.Count>0?1:.38;redoButton.Opacity=redo.Count>0?1:.38;
   compare.Visibility=entries.ContainsKey(key)?Visibility.Visible:Visibility.Collapsed;
   Render();Layout();LayerList();if(texturePalette)Swatches();
  }
  static readonly Dictionary<Key,string> bindings=new Dictionary<Key,string>{
   {Key.P,"pencil"},{Key.B,"paint-brush"},{Key.E,"eraser"},{Key.F,"paint-fill"},{Key.I,"pipette"},
   {Key.L,"paint-line"},{Key.R,"square"},{Key.O,"paint-oval"},{Key.S,"marquee"},{Key.V,"paint-move"},{Key.H,"paint-pan"},{Key.D,"color-fan"}};
  static readonly string[] labels={"Pencil","Brush","Eraser","Bucket fill","Eyedropper","Line","Rectangle","Ellipse","Select","Move layer","Pan","Gradient"};
  void Choose(string name){
   tool=name;stage.Cursor=name=="paint-pan"?Cursors.Hand:Cursors.Cross;Tools();stage.Focus();
   if(tool=="color-fan")Note("Set the end color, choose a start color, then drag across a selection or layer.");
   else if(tool=="marquee")Note("Drag to select   ·   Ctrl C / X / V to copy, cut or paste   ·   Esc deselects");
   else if(tool=="paint-fill")Note("Fill a connected area   ·   Shift click replaces every matching pixel");
   else Note("Paint with left click   ·   Right click paints secondary   ·   E erases   ·   Alt samples   ·   Space pans");
  }
  void Tools(){
   rail.Children.Clear();options.Children.Clear();int index=0;
   Button canvas=null;
   canvas=Put(options,Tool("color-fan","Canvas background",()=>host.Popup(canvas,new[]{"Dark checks","White","White and grey"}.Select((n,i)=>ActPair((host.opt.canvasStyle==i?"\u2713  ":"")+n,()=>{
    host.opt.canvasStyle=i;host.SaveLaunch();paper.Background=CanvasBrush();showGrid=i!=1;Layout();Tools();
   })))),Dock.Right,4);
   foreach(var pair in bindings){
    string value=pair.Value;
    if(index==5||index==8)Space(Put(rail,Rule()),4,5,3,3);
    var b=Space(Put(rail,Tool(value,labels[index]+"  ·  "+pair.Key,()=>Choose(value),tool==value)),1,1);
    if(tool==value){Put(options,Word(labels[index],Ink,13),Dock.Left,8);}
    index++;
   }
   if(tool=="marquee"){
    Put(options,Tool("copy","Copy selection  ·  Ctrl C",()=>CopySelection(false)),Dock.Left,3);
    Put(options,Tool("clipboard","Paste into new layer  ·  Ctrl V",Paste),Dock.Left,3);
    Put(options,Tool("x","Deselect  ·  Esc",()=>SetSelection(Int32Rect.Empty)),Dock.Left,3);
   }else if(tool=="color-fan"){
    Put(options,ButtonFor("","Set end",()=>{gradientEnd=ink;Tools();},67,29,Raised,"Use current color as gradient end"),Dock.Left,4);
    Put(options,Tool("paint-oval","Radial gradient",()=>{radial=!radial;Tools();},radial));return;
   }else if(tool!="pipette"&&tool!="paint-fill"&&tool!="paint-move"&&tool!="paint-pan"){
    var size=Put(options,host.PickButton(diameter+" px","",78,b=>host.Popup(b,new[]{1,2,3,4,5,6,8,12,16,24,32,48,64}.Select(n=>ActPair((diameter==n?"\u2713  ":"")+n+" px",()=>{diameter=n;Tools();})))),Dock.Left,4);size.Height=30;
   }
   Put(options,Tool("paint-grid","Pixel grid  ·  G",()=>{showGrid=!showGrid;Tools();Layout();},showGrid),Dock.Left,4);
   Put(options,Tool("paint-mirror","Mirror strokes  ·  M",()=>{mirror=!mirror;Tools();},mirror),Dock.Left,4);
   if(tool=="pencil"||tool=="paint-brush"||tool=="eraser")Put(options,Tool("refresh-cw","Wrap strokes across edges",()=>{seamless=!seamless;Tools();},seamless));
   if(tool=="square"||tool=="paint-oval")Put(options,Tool("paint-fill","Filled shapes",()=>{filled=!filled;Tools();},filled));
  }
  void Actions(Button more){
   var items=new List<KeyValuePair<string,Action>>();
   items.Add(ActPair("Adjust colors…",AdjustColors));
   items.Add(ActPair("Animation timeline…",Timeline));
   items.Add(ActPair("Texture history…",Revisions));
   items.Add(ActPair("Texture path…",()=>PathDialog(false)));
   items.Add(ActPair("Export PNG…",SavePng));
   if(CanScale(2))items.Add(ActPair("Double resolution    "+(pic.w*2)+" × "+(pic.h*2),()=>Scale(2)));
   if(CanScale(.5))items.Add(ActPair("Halve resolution    "+(pic.w/2)+" × "+(pic.h/2),()=>Scale(.5)));
   foreach(string n in new[]{"Flip horizontally","Flip vertically","Rotate 90°","Clear layer"}){
    if(n.StartsWith("Rotate")&&pic.w!=pic.h)continue;
    items.Add(ActPair(n,()=>Transform(n)));
   }
   if(entries.ContainsKey(key)){
    items.Add(ActPair("Restore vanilla",()=>{
     using(var zip=ZipFile.OpenRead(library)){var original=Vanilla(zip,key);selection=Int32Rect.Empty;Edit(()=>pic=original);}
    }));
   }
   if(changed||draft.files.ContainsKey(key))items.Add(ActPair("Remove from pack",()=>Remove(key)));
   host.Popup(more,items);
  }
  bool CanScale(double ratio){
   double w=pic.w*ratio,h=pic.h*ratio;
   return w%1==0&&h%1==0&&w<=4096&&h<=4096&&w*h<=1048576&&w*h*pic.layers.Count<=16777216;
  }
  void Scale(double ratio){
   if(!CanScale(ratio))return;
   int w=(int)(pic.w*ratio),h=(int)(pic.h*ratio);
   selection=Int32Rect.Empty;zoom=panX=panY=0;
   Edit(()=>{
    foreach(var layer in pic.layers){
     var scaled=new int[w*h];
     for(int y=0;y<h;y++)for(int x=0;x<w;x++)scaled[y*w+x]=layer.px[(y*pic.h/h)*pic.w+x*pic.w/w];
     layer.px=scaled;
    }
    pic.w=w;pic.h=h;
   });
  }
  void SavePng(){
   var dialog=new Microsoft.Win32.SaveFileDialog{Filter="PNG|*.png",FileName=key.Split('/').Last()+".png"};
   if(dialog.ShowDialog(host.launcher)!=true)return;
   try{File.WriteAllBytes(dialog.FileName,Png(pic));Note("PNG exported.");}catch(Exception ex){Note(ex.Message,true);}
  }
  void Import(){
   var d=new Microsoft.Win32.OpenFileDialog{Filter="Textures and packs|*.png;*.zip|PNG texture|*.png|Java resource pack|*.zip"};
   if(d.ShowDialog(host.launcher)!=true)return;
   if(d.FileName.EndsWith(".zip",StringComparison.OrdinalIgnoreCase)){CreatePack(false,d.FileName);return;}
   try{
    if(new FileInfo(d.FileName).Length>16777216)throw new InvalidDataException("Use a PNG under 16 MB.");
    using(var stream=File.OpenRead(d.FileName)){
     var p=Decode(stream,"Imported");
     if(pic.w==p.w&&pic.h==p.h){AddLayer(p.Layer);return;}
     if(!Ask("Replace this canvas with the "+p.w+" × "+p.h+" PNG? You can undo this change."))return;
     selection=Int32Rect.Empty;Edit(()=>pic=p);Zoom(0,new Point());
    }
   }catch(Exception ex){Note(ex.Message,true);}
  }
  void PathDialog(bool create){
   if(!Flush())return;
   var pane=new StackPanel{Width=274};
   Space(Put(pane,Txt(create?"New texture":"Texture path",16,true)),0,8);
   int i=1;while(draft.files.ContainsKey(VersionPath("block/tile_"+i)))i++;
   var name=host.Input(pane,create?VersionPath("block/tile_"+i):key,"Path without .png");
   var msg=Space(Put(pane,Word("Example   "+VersionPath("item/diamond_sword"),Muted,12)),5,10);
   var buttons=Put(pane,new DockPanel());var pop=new Popup{PlacementTarget=stage,Placement=PlacementMode.Center,AllowsTransparency=true,StaysOpen=false,Child=Card(pane,18,"Menu")};
   int n=16;
   Action apply=()=>{
    string path=VersionPath(name.Text.Trim());
    if(!Valid(path)||(!entries.ContainsKey(path)&&!Regex.IsMatch(path,@"^[a-z0-9_./-]+$"))||(draft.files.ContainsKey(path)&&(create||path!=key))){msg.Text="Enter a unique folder/name.";return;}
    if(!Flush())return;
    pop.IsOpen=false;
    if(create){selection=Int32Rect.Empty;pic=Flat(n,n,new int[n*n],"Layer 1");undo.Clear();redo.Clear();zoom=panX=panY=0;}
    else if(path!=key&&draft.files.ContainsKey(key)){draft.files[path]=draft.files[key];draft.files.Remove(key);}
    if(!create)draft.open.Remove(key);views.Remove(path);key=path;Tabs();Schedule(true);Flush();mine=true;group="";ResetScroll();search.Text="";RefreshLibrary();RefreshPicture();
   };
   Put(buttons,ButtonFor("",create?"Create":"Apply",apply,94,34,Accent),Dock.Right);
   if(create){
    var sizes=Put(buttons,ButtonFor("chevron-right","16 × 16",()=>{},136,34,Raised,"Click to cycle resolution"));
    sizes.HorizontalAlignment=HorizontalAlignment.Left;
    sizes.Click+=(s,e)=>{n=n==512?16:n*2;((StackPanel)sizes.Content).Children.OfType<TextBlock>().First().Text=n+" × "+n;};
   }
   name.KeyDown+=(s,e)=>{if(e.Key==Key.Enter)apply();if(e.Key==Key.Escape)pop.IsOpen=false;};
   host.PopupMotion(pop);pop.IsOpen=true;name.Focus();name.SelectAll();
  }

  Grid plane,hueBar,alphaBar;
  Border picker,hHandle,aHandle,chip,alphaGradient;
  TextBox hex;
  bool updating;
  double hue,sat,value,alpha;
  UniformGrid palette;
  static Color Hsv(double h,double s,double v,double a){
   double c=v*s,m=v-c,x=c*(1-Math.Abs(h*6%2-1));
   double r=0,g=0,b=0;
   switch((int)(h*6)%6){
    case 0:r=c;g=x;break;case 1:r=x;g=c;break;case 2:g=c;b=x;break;
    case 3:g=x;b=c;break;case 4:r=x;b=c;break;case 5:r=c;b=x;break;
   }
   return Color.FromArgb((byte)Math.Round(a*255),(byte)Math.Round((r+m)*255),(byte)Math.Round((g+m)*255),(byte)Math.Round((b+m)*255));
  }
  static void Drag(Grid track,Action<double,double> change,Action start=null,Action finish=null){
   track.SetValue(TrackProperty,true);
   Action<MouseEventArgs> update=e=>{Point p=e.GetPosition(track);change(Math.Min(1,Math.Max(0,p.X/track.ActualWidth)),Math.Min(1,Math.Max(0,p.Y/track.ActualHeight)));};
   track.MouseLeftButtonDown+=(s,e)=>{if(start!=null)start();track.Focus();track.CaptureMouse();update(e);e.Handled=true;};
   track.MouseMove+=(s,e)=>{if(track.IsMouseCaptured)update(e);};
   track.MouseLeftButtonUp+=(s,e)=>track.ReleaseMouseCapture();
   if(finish!=null)track.LostMouseCapture+=(s,e)=>finish();
  }
  static Border Dot(Grid g,int d){
   return Put(g,new Border{Width=d,Height=d,VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Left,CornerRadius=new CornerRadius(d/2),BorderBrush=Brushes.White,BorderThickness=new Thickness(2),Background=B("32151515"),IsHitTestVisible=false});
  }
  static void Place(Grid g,Border mark,double x,double y){
   mark.RenderTransform=new TranslateTransform(x*(g.ActualWidth-mark.Width),y*(g.ActualHeight-mark.Height));
  }
  Border secondChip,primaryFrame,secondaryFrame;
  void SwapColors(){int temp=ink;ink=secondary;secondary=temp;SetInk(editSecondary?secondary:ink);}
  void ColorChip(DockPanel row,bool second){
   var frame=Put(row,new Border{Width=31,Height=34,Padding=new Thickness(2),CornerRadius=new CornerRadius(7),BorderThickness=new Thickness(1),Cursor=Cursors.Hand,ToolTip=second?"Secondary · Right click to paint":"Primary · Left click to paint"},Dock.Left,4);
   var bg=new Grid{Background=Checks()};frame.Child=bg;RoundPicker(bg,4);
   if(second){secondaryFrame=frame;secondChip=Put(bg,new Border());}else{primaryFrame=frame;chip=Put(bg,new Border());}
   frame.MouseLeftButtonDown+=(s,e)=>{editSecondary=second;SetInk(second?secondary:ink);e.Handled=true;};
  }
  static Brush ColorInk(int n){return new SolidColorBrush(Color.FromArgb((byte)(n>>24),(byte)(n>>16),(byte)(n>>8),(byte)n));}
  void SetInk(int argb,bool fromText=false){
   double r=((argb>>16)&255)/255.0,g=((argb>>8)&255)/255.0,b=(argb&255)/255.0;
   value=Math.Max(r,Math.Max(g,b));double delta=value-Math.Min(r,Math.Min(g,b));
   sat=value==0?0:delta/value;alpha=((uint)argb>>24)/255.0;
   if(delta>0)hue=(((value==r?(g-b)/delta:value==g?2+(b-r)/delta:4+(r-g)/delta)+6)%6)/6;
   PaintColor(fromText);
  }
  void PaintColor(bool fromText=false){
   var c=Hsv(hue,sat,value,alpha);
   int current=(c.A<<24)|(c.R<<16)|(c.G<<8)|c.B;
   if(editSecondary)secondary=current;else ink=current;
   plane.Background=new SolidColorBrush(Hsv(hue,1,1,1));
   chip.Background=ColorInk(ink);secondChip.Background=ColorInk(secondary);
   primaryFrame.BorderBrush=B(editSecondary?Clear:Accent);secondaryFrame.BorderBrush=B(editSecondary?Accent:Clear);
   alphaGradient.Background=new LinearGradientBrush(Hsv(hue,sat,value,0),Hsv(hue,sat,value,1),0);
   Place(plane,picker,sat,1-value);Place(hueBar,hHandle,hue,.5);Place(alphaBar,aHandle,alpha,.5);
   if(!fromText){updating=true;hex.Text="#"+current.ToString("X8").Substring(c.A==255?2:0);hex.Foreground=B(Ink);updating=false;}
   alphaBar.ToolTip="Paint opacity  ·  "+Math.Round(alpha*100)+"%";
  }
  bool texturePalette;
  void Swatches(){
   palette.Children.Clear();
   int[] defaults={unchecked((int)0xffff8187),unchecked((int)0xffffb46a),unchecked((int)0xffffdb74),unchecked((int)0xff60dda4),unchecked((int)0xff58c7fc),unchecked((int)0xffad9aff),unchecked((int)0xfff1f1f1),unchecked((int)0xff17151e)};
   IEnumerable<int> colors=draft.recent.Concat(defaults);
   if(texturePalette&&composite!=null)colors=composite.Where(c=>(c>>24)!=0).GroupBy(c=>c).OrderByDescending(g=>g.Count()).Take(8).Select(g=>g.Key).Concat(colors);
   foreach(int color in colors.Distinct().Take(8)){
    var b=Put(palette,ButtonFor("","",()=>SetInk(color),double.NaN,23,Clear,"#"+color.ToString("X8")));
    b.Padding=new Thickness();b.Content=new Border{Width=18,Height=18,CornerRadius=new CornerRadius(5),Background=new SolidColorBrush(Color.FromArgb((byte)(color>>24),(byte)(color>>16),(byte)(color>>8),(byte)color)),BorderBrush=B(Edge),BorderThickness=new Thickness(1)};
   }
  }
  void Inspector(DockPanel right,int gap){
   var col=new StackPanel();colorCard=Put(right,Card(col,12),Dock.Top);
   var head=Space(Put(col,new DockPanel()),0,7);
   Put(head,Tool("pipette","Sample a pixel  ·  I",()=>Choose("pipette")),Dock.Right);
   Put(head,Tool("refresh-cw","Swap colors  ·  X",SwapColors),Dock.Right);
   Put(head,Tool("color-fan","Switch between texture colors and recent colors",()=>{texturePalette=!texturePalette;Swatches();Note(texturePalette?"Swatches from this texture":"Recent colors");}),Dock.Right);
   Put(head,Txt("Color",16,true));
   plane=Put(col,new Grid{Height=98,Cursor=Cursors.Cross,Focusable=true});
   Put(plane,new Border{Background=new LinearGradientBrush(Colors.White,Color.FromArgb(0,255,255,255),0)});
   Put(plane,new Border{Background=new LinearGradientBrush(Color.FromArgb(0,0,0,0),Colors.Black,90)});
   RoundPicker(plane,8);picker=Dot(plane,13);
   hueBar=Space(Put(col,new Grid{Height=12,Cursor=Cursors.Cross,Focusable=true}),10);
   var spectrum=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,0)};
   for(int n=0;n<=6;n++)spectrum.GradientStops.Add(new GradientStop(Hsv(n/6.0,1,1,1),n/6.0));
   Put(hueBar,new Border{Background=spectrum,CornerRadius=new CornerRadius(5)});
   hHandle=Dot(hueBar,12);
   alphaBar=Space(Put(col,new Grid{Height=12,Cursor=Cursors.Cross,Focusable=true,Background=Checks()}),9);
   RoundPicker(alphaBar,6);alphaGradient=Put(alphaBar,new Border());aHandle=Dot(alphaBar,12);
   Drag(plane,(x,y)=>{sat=x;value=1-y;PaintColor();});
   Drag(hueBar,(x,y)=>{hue=x;PaintColor();});
   Drag(alphaBar,(x,y)=>{alpha=x;PaintColor();});
   var colors=Space(Put(col,new DockPanel()),10,6);
   ColorChip(colors,false);ColorChip(colors,true);

   hex=host.Input(colors,"","Hex color  ·  #RRGGBB or #AARRGGBB");hex.MaxLength=9;
   hex.TextChanged+=(s,e)=>{
    if(updating)return;string str=hex.Text.Trim().TrimStart('#');
    if(Regex.IsMatch(str,@"^([0-9a-fA-F]{6}|[0-9a-fA-F]{8})$")){
     hex.Foreground=B(Ink);SetInk(Convert.ToInt32(str.Length==6?"FF"+str:str,16),true);
    }else hex.Foreground=B("Error");
   };
   hex.LostKeyboardFocus+=(s,e)=>PaintColor();
   hex.KeyDown+=(s,e)=>{if(e.Key==Key.Enter)stage.Focus();};
   palette=Put(col,new UniformGrid{Rows=1,Columns=8});Swatches();SetInk(editSecondary?secondary:ink);
   plane.SizeChanged+=(s,e)=>PaintColor();
   Action height=colorFit=()=>plane.Height=StudioFloat("Color")?Math.Max(48,colorCard.ActualHeight-184):hideLayers||StudioFloat("Layers")?Math.Max(48,right.ActualHeight-184):host.ClampSize(host.opt.colorHeight>0?host.opt.colorHeight:Math.Min(184,right.ActualHeight*.22-20),48,right.ActualHeight-gap-330);
   colorGrip=host.PaneGrip(right,Dock.Top,"color and layers",()=>plane.Height,(n,reset)=>{
    host.opt.colorHeight=reset?0:host.ClampSize(n,48,right.ActualHeight-gap-330);height();
   },host.SaveLaunch,()=>new Stops(48,Math.Min(184,right.ActualHeight*.22-20),right.ActualHeight-gap-330,28));
   right.SizeChanged+=(s,e)=>{if(right==inspector)height();};
   colorCard.SizeChanged+=(s,e)=>{if(s==colorCard&&StudioFloat("Color"))height();};
   var layerDock=new DockPanel();layerCard=Put(right,Card(layerDock,10));
   layerHeader=Put(layerDock,new DockPanel(),Dock.Top);
   Put(layerHeader,Tool("plus","New layer",()=>AddLayer(new Sheet{name="Layer "+(pic.layers.Count+1),px=new int[pic.w*pic.h]})),Dock.Right);
   Put(layerHeader,Tool("copy","Duplicate layer",()=>{var copy=pic.Layer.Clone();copy.name+=" copy";AddLayer(copy);}),Dock.Right);
   Put(layerHeader,Tool("trash-2","Delete layer",()=>{if(pic.layers.Count>1)Edit(()=>{pic.layers.RemoveAt(pic.active);pic.active=Math.Max(0,pic.active-1);});else Note("Use Clear layer to empty the last layer.");}),Dock.Right);
   Put(layerHeader,Txt("Layers",16,true));
   blendPicker=Space(Put(layerDock,host.PickButton("Normal","layers",double.NaN,b=>host.Popup(b,blendNames.Select((name,index)=>ActPair(name,()=>{if(pic.Layer.blend!=index)Edit(()=>pic.Layer.blend=index);})))),Dock.Top),4,1);
   blendPicker.Height=28;blendPicker.ToolTip="Layer blend mode";
   var opacityBar=Space(Put(layerDock,new DockPanel(),Dock.Top),5,8);
   opacityText=Put(opacityBar,Word("",Muted,12),Dock.Left,8);opacityText.Width=82;
   var track=Put(opacityBar,new Grid{Background=Brushes.Transparent,Height=18,Cursor=Cursors.Hand});
   Put(track,new Border{Background=B(Edge),Height=5,CornerRadius=new CornerRadius(3)});
   opacityLevel=Put(track,new Border{Height=5,HorizontalAlignment=HorizontalAlignment.Left,CornerRadius=new CornerRadius(3),Background=B(Accent)});
   track.SizeChanged+=(s,e)=>Opacity();
   Picture snap=null;
   Drag(track,(x,y)=>{pic.Layer.opacity=(int)Math.Round(x*100);Opacity();Render();},()=>snap=pic.Clone(),()=>{if(snap!=null&&snap.Layer.opacity!=pic.Layer.opacity)Record(snap);snap=null;});
   layers=new StackPanel();Put(layerDock,Scroll(layers));
  }
  TextBlock activeLayerInfo;
  TextBlock opacityText;Border opacityLevel; Button blendPicker;
  void Opacity(){if(activeLayerInfo!=null)activeLayerInfo.Text=blendNames[pic.Layer.blend]+"   ·   "+pic.Layer.opacity+"%";opacityLevel.Width=((Grid)opacityLevel.Parent).ActualWidth*pic.Layer.opacity/100;opacityText.Text="Opacity  "+pic.Layer.opacity+"%";}
  void AddLayer(Sheet layer){
   if(pic.layers.Count>=128||(pic.layers.Count+1)*pic.w*pic.h>16777216){Note("Layer limit reached.");return;}
   Edit(()=>{pic.active++;pic.layers.Insert(pic.active,layer);});
  }
  void ShiftLayer(int offset){
   int at=pic.active+offset;if(at<0||at>=pic.layers.Count)return;
   Edit(()=>{var l=pic.Layer;pic.layers.RemoveAt(pic.active);pic.active=at;pic.layers.Insert(at,l);});
  }
  void LayerList(){
   activeLayerInfo=null;layers.Children.Clear();Opacity();
   ((TextBlock)((DockPanel)blendPicker.Content).Children[2]).Text=blendNames[pic.Layer.blend];
   for(int j=pic.layers.Count-1;j>=0;j--){
    int n=j;var layer=pic.layers[j];
    var row=new DockPanel();var frame=Space(Put(layers,Box(row,4,n==pic.active?"NavPick":Clear,6)),2,2);
    frame.BorderThickness=new Thickness(0);
    Put(row,Tool(layer.visible?"paint-eye":"paint-hidden","Toggle layer visibility",()=>Edit(()=>layer.visible=!layer.visible)),Dock.Left,4);
    var preview=Put(row,new Grid{Width=28,Height=28,Background=Checks()},Dock.Left,8);RoundPicker(preview,5);
    var img=Put(preview,new Image{Source=Art(pic.w,pic.h,layer.px)});
    RenderOptions.SetBitmapScalingMode(img,BitmapScalingMode.NearestNeighbor);
    var menu=Put(row,Tool("more","Layer actions",()=>{}),Dock.Right);
    Action<bool> actions=pointer=>{
     var items=new List<KeyValuePair<string,Action>>();
     items.Add(ActPair("Rename…",()=>Rename(layer)));
     if(n<pic.layers.Count-1)items.Add(ActPair("Move up",()=>{pic.active=n;ShiftLayer(1);}));
     if(n>0){
      items.Add(ActPair("Move down",()=>{pic.active=n;ShiftLayer(-1);}));
      items.Add(ActPair("Merge down",()=>Edit(()=>{
       var bottom=pic.layers[n-1];var both=Flat(pic.w,pic.h,bottom.px,"Merged");
       both.layers[0]=bottom;both.layers.Add(layer);
       bottom.px=Composite(both);bottom.blend=0;bottom.opacity=100;bottom.visible=true;pic.layers.RemoveAt(n);pic.active=n-1;
      })));
     }
     items.Add(ActPair("Duplicate layer",()=>{pic.active=n;var copy=layer.Clone();copy.name+=" copy";AddLayer(copy);}));
     if(pic.layers.Count>1)items.Add(ActPair("Remove layer",()=>Edit(()=>{pic.layers.RemoveAt(n);pic.active=Math.Max(0,n-1);})));
     var popup=host.MakeMenu(menu,items);
     if(pointer){frame.Tag=popup;popup.Placement=PlacementMode.MousePoint;}
     popup.IsOpen=true;
    };
    menu.Click+=(s,e)=>actions(false);
    frame.MouseRightButtonDown+=(s,e)=>e.Handled=true;
    frame.MouseRightButtonUp+=(s,e)=>{e.Handled=true;actions(true);};
    var caption=Put(row,new StackPanel{VerticalAlignment=VerticalAlignment.Center});
    var label=Put(caption,Txt(layer.name,13,n==pic.active));label.ToolTip=layer.name;
    label.TextTrimming=TextTrimming.CharacterEllipsis;
    var info=Put(caption,Word(blendNames[layer.blend]+"   ·   "+layer.opacity+"%",Muted,11));
    if(n==pic.active)activeLayerInfo=info;
    info.Visibility=Visibility.Collapsed;
    row.SizeChanged+=(s,e)=>{
     bool large=e.NewSize.Width>=318;
     info.Visibility=large?Visibility.Visible:Visibility.Collapsed;
     preview.Width=preview.Height=large?40:28;
    };

    frame.Cursor=Cursors.Hand;
    frame.MouseLeftButtonDown+=(s,e)=>{pic.active=n;LayerList();stage.Focus();};
   }
  }
  void Rename(Sheet layer){
   var pane=new StackPanel();var input=host.Input(pane,layer.name,"Layer name",200);input.MaxLength=32;
   var pop=new Popup{PlacementTarget=layers,Placement=PlacementMode.Center,AllowsTransparency=true,StaysOpen=false,Child=Card(pane,10,"Menu")};
   Action apply=()=>{if(input.Text.Trim()!="")Edit(()=>layer.name=input.Text.Trim());pop.IsOpen=false;};
   Space(Put(pane,ButtonFor("","Rename",apply,96,30,Accent)),7).HorizontalAlignment=HorizontalAlignment.Right;
   input.KeyDown+=(s,e)=>{if(e.Key==Key.Enter)apply();if(e.Key==Key.Escape)pop.IsOpen=false;};
   host.PopupMotion(pop);pop.IsOpen=true;input.Focus();input.SelectAll();
  }
 }
}

