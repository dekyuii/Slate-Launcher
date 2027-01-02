using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
partial class Slate {
 sealed partial class Studio {
  DockPanel studioBody,inspector,paintArea,browserBody;
  Border browserCard,browserGrip,inspectorGrip,folderGrip,packBar,searchField;
  DockPanel galleryHead,libraryPanel;
  StackPanel folders;
  ScrollViewer listing,folderList;
  Button expandButton,smaller,larger;
  TextBlock libraryHeading;
  bool expanded,showFolders,wideGallery;
  int columns=1,rowHeight=96,firstVisible;
  double itemWidth=80;
  double BrowserSpace{get{return StudioFloat("Textures")||hideTextures?0:browserCard.Width;}}
  double CenterBudget{get{return Math.Max(407,studioBody.ActualWidth-2*host.Gap-362);}}
  void SizeStudio(){
   double w=studioBody.ActualWidth;
   bool compact=w<960;
   var opt=host.opt;
   var state=expanded?Visibility.Collapsed:Visibility.Visible;
   inspector.Visibility=inspectorGrip.Visibility=browserGrip.Visibility=paintArea.Visibility=state;
   FitFolders();
   inspector.Width=host.ClampSize(opt.inspectorWidth>0?opt.inspectorWidth:compact?210:238,205,CenterBudget-202);
   browserCard.Width=expanded?w:host.ClampSize(opt.textureWidth>0?opt.textureWidth:compact?206:260,202,CenterBudget-inspector.Width);
   SceneSize();ArrangePanels();
  }
  double FolderLimit{get{return Math.Max(140,browserBody.ActualWidth-174-host.Gap);}}
  void FitFolders(){
   folderList.Width=host.ClampSize(host.opt.folderWidth>0?host.opt.folderWidth:174,140,FolderLimit);
   folderGrip.Visibility=folderList.Visibility=showFolders?Visibility.Visible:Visibility.Collapsed;
   category.Visibility=showFolders?Visibility.Collapsed:Visibility.Visible;
  }
  void GallerySize(double width){
   if(width<1)return;
   // Keep a little space between the show and hide thresholds during a snap.
   bool foldersNow=width>=(showFolders?308:320);
   bool full=width>=(wideGallery?690:710);
   bool opened=foldersNow&&!showFolders;
   showFolders=foldersNow;
   FitFolders();
   if(full!=wideGallery){
    wideGallery=full;
    bool focused=search.IsKeyboardFocusWithin;
    if(full){
    libraryPanel.Children.Remove(tabs);
    galleryHead.LastChildFill=false;
    Space(Put(galleryHead,tabs,Dock.Left),0,0,24);
    
   }else{
    galleryHead.Children.Remove(tabs);
    galleryHead.LastChildFill=true;
    DockPanel.SetDock(tabs,Dock.Top);
    Space(tabs,0,8);
    libraryPanel.Children.Insert(1,tabs);
   }
    if(focused)search.Focus();
    libraryHeading.Text=full?"Texture explorer":"Textures";
    RefreshLibrary();
   }else if(opened)FolderRows();
   if(opened)host.Arrive(folderList,-6,0);
  }
  void ToggleBrowser(){
   if(!host.pagePanels.ToggleWindow("Textures"))ExpandBrowser(!expanded);
  }
  void BrowserGlyph(bool maximized){
   bool wide=expanded||maximized;
   host.ChangeGlyph(expandButton,wide?"shrink":"expand",16,StudioFloat("Textures")?(maximized?"Restore texture window":"Maximize texture window"):(expanded?"Return to canvas  ·  Esc":"Expand texture explorer"));
  }
  void ExpandBrowser(bool wide){
   if(expanded==wide)return;
   host.FinishResize();
   expanded=wide;
   SizeStudio();
   BrowserGlyph(false);
   Note(wide?"Click a texture to paint   ·   Ctrl + wheel resizes thumbnails   ·   Esc returns to canvas":"Paint with left click   ·   Right click paints secondary   ·   E erases   ·   Alt samples   ·   Space pans");
   if(wide)listing.Focus();else stage.Focus();
   if(wide){host.Arrive(folderList,-8,0);host.Arrive(libraryArea,0,9,12);}
   else{host.Arrive(packBar,0,-6);host.Arrive(paintArea,0,9);host.Arrive(inspector,9,0,16);}
  }
  void Browser(DockPanel left){
   cells.Clear();previewQueue.Clear();expanded=showFolders=wideGallery=false;
   host.opt.thumbnailSize=Limit(host.opt.thumbnailSize,4);
   libraryPanel=left;
   var head=galleryHead=Space(Put(left,new DockPanel(),Dock.Top),0,8);
   expandButton=Put(head,Tool("expand","Expand texture explorer",ToggleBrowser),Dock.Right);
   category=Put(head,Tool("filter","Filter by folder",Categories),Dock.Right);
   libraryHeading=Put(head,Txt("Textures",17,true));
   libraryHeading.Cursor=Cursors.Hand;libraryHeading.ToolTip="Toggle texture explorer";
   libraryHeading.MouseLeftButtonDown+=(s,e)=>{e.Handled=true;ToggleBrowser();};
   tabs=Space(Put(left,new DockPanel{Height=30},Dock.Top),0,8);
   search=host.Search(left,"Find a texture",()=>{query=search.Text;ResetScroll();RefreshLibrary();},0,"search",true);
   searchField=(Border)left.Children[left.Children.Count-1];searchField.Height=32;host.HeaderSearch(head,searchField,search,"Find a texture");
   search.KeyDown+=(s,e)=>{
    if(e.Key==Key.Enter&&filtered.Length>0){OpenThumbnail(filtered[0]);e.Handled=true;}
    else if(e.Key==Key.Escape){if(search.Text!="")search.Clear();else ExpandBrowser(false);e.Handled=true;}
   };
   var foot=Space(Put(left,new DockPanel(),Dock.Bottom),5);
   larger=Put(foot,Tool("plus","Larger thumbnails",()=>ResizeIcons(1)),Dock.Right);
   smaller=Put(foot,Tool("minus","Smaller thumbnails",()=>ResizeIcons(-1)),Dock.Right);
   pageText=Put(foot,Word("",Muted,12));
   browserBody=Put(left,new DockPanel());
   folders=new StackPanel();folderList=Put(browserBody,Scroll(folders),Dock.Left);
   folderGrip=host.PaneGrip(browserBody,Dock.Left,"texture folders",()=>folderList.Width,(n,reset)=>{
    host.opt.folderWidth=reset?0:host.ClampSize(n,140,FolderLimit);FitFolders();
   },host.SaveLaunch,()=>new Stops(140,174,FolderLimit,40));
   libraryArea=Put(browserBody,new Grid{ClipToBounds=true});
   browserBody.SizeChanged+=(s,e)=>{if(s==browserBody)GallerySize(e.NewSize.Width);};
   grid=new Canvas{VerticalAlignment=VerticalAlignment.Top,ClipToBounds=true,Background=Brushes.Transparent};
   var viewer=listing=Put(libraryArea,Scroll(grid));viewer.Focusable=true;viewer.VerticalContentAlignment=VerticalAlignment.Top;
   libMessage=Put(libraryArea,new StackPanel{VerticalAlignment=VerticalAlignment.Center});
   viewer.ScrollChanged+=(s,e)=>{
    if(viewer!=listing||e.OriginalSource!=viewer)return;
    if(e.VerticalChange!=0)Realize();
   };
   viewer.SizeChanged+=(s,e)=>{if(viewer==listing)Reflow();};
   viewer.PreviewKeyDown+=(s,e)=>{
    if(e.Key==Key.Home){viewer.ScrollToTop();e.Handled=true;}
    if(e.Key==Key.End){viewer.ScrollToBottom();e.Handled=true;}
    if(e.Key==Key.PageDown){viewer.PageDown();e.Handled=true;}
    if(e.Key==Key.PageUp){viewer.PageUp();e.Handled=true;}
   };
   viewer.PreviewMouseWheel+=(s,e)=>{
    if(Keyboard.Modifiers==ModifierKeys.Control){ResizeIcons(e.Delta>0?1:-1);e.Handled=true;}
   };
   if(query!="")search.Text=query;
  }
  void ResizeIcons(int delta){
   int size=Limit(host.opt.thumbnailSize+delta,4);
   if(size==host.opt.thumbnailSize)return;
   host.opt.thumbnailSize=size;host.SaveLaunch();Reflow();
  }
  void ResetScroll(){
   firstVisible=0;ScrollFades.Cancel(listing);listing.ScrollToTop();
  }
  void Folder(string name){group=name;ResetScroll();RefreshLibrary();}
  string[] Sources(){return (mine?draft.files.Keys:entries.Keys).ToArray();}
  static string TopFolder(string k){return k.Split('/')[0];}
  static string CategoryName(string name){
   switch(name){
    case "block":return "Blocks";case "item":return "Items";case "entity":return "Entities";
    case "gui":return "GUI";case "font":return "Fonts";case "particle":return "Particles";
    default:return Human(name);
   }
  }
  void Categories(){
   var names=Sources().Select(TopFolder).Distinct().OrderBy(s=>s);
   host.Popup(category,new[]{""}.Concat(names).Select(c=>ActPair((c==group?"✓  ":"")+(c==""?"All textures":CategoryName(c)),()=>Folder(c))));
  }
  void FolderRows(){
   folders.Children.Clear();
   var names=Sources();
   Action<string,int> add=(name,count)=>{
    var b=Put(folders,ButtonFor("","",()=>Folder(name),double.NaN,34,group==name?"NavPick":Clear));
    b.Padding=new Thickness(9,0,9,0);b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
    var line=new DockPanel();b.Content=line;
    Put(line,host.Icon(name==""?"paint-grid":name==group?"folder-open":"folder",15,name==""?Muted:"Folder"),Dock.Left,8);
    Put(line,Word(count.ToString(),Muted,12),Dock.Right);
    Put(line,Txt(name==""?"All textures":CategoryName(name),13,group==name));
   };
   add("",names.Length);
   foreach(var g in names.GroupBy(TopFolder).OrderByDescending(g=>g.Count()).ThenBy(g=>g.Key))add(g.Key,g.Count());
  }
  void UpdateCount(){if(countLabel!=null)countLabel.Text="My pack  "+draft.files.Count;}
  void RefreshLibrary(){
   if(!Visible||tabs==null)return;
   tabs.Children.Clear();
   Action<bool> change=v=>{if(!Flush())return;mine=v;group="";ResetScroll();RefreshLibrary();};
   Put(tabs,ButtonFor("","Vanilla",()=>change(false),74,30,mine?Clear:"NavPick"),Dock.Left,3);
   var pack=Put(tabs,ButtonFor("","",()=>change(true),wideGallery?110:double.NaN,30,mine?"NavPick":Clear),Dock.Left);
   countLabel=Word("",mine?Ink:Muted,13);pack.Content=countLabel;UpdateCount();
   if(wideGallery)Put(tabs,new Border());if(showFolders)FolderRows();
   category.Background=Surface(group==""?Clear:"NavPick");
   category.ToolTip=group==""?"Filter by folder":CategoryName(group)+" · Change folder";
   string term=query.Trim().Replace(' ','_');
   var names=(mine?draft.files.Keys.AsEnumerable():orderedTextures).Where(k=>(group==""||k.StartsWith(group+"/"))&&k.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0);
   filtered=!mine&&group==""&&term==""?orderedTextures:mine?names.OrderBy(k=>k).ToArray():names.ToArray();
   libMessage.Children.Clear();
   if(!mine&&entries.Count==0&&loading)Put(libMessage,host.Ghost(Placeholder.Textures,260));
   else if(filtered.Length==0){
    bool empty=!mine&&entries.Count==0;
    var info=Put(libMessage,Word(empty?(string.IsNullOrEmpty(libraryError)?"No textures found for "+version+".":libraryError):mine&&draft.files.Count==0?"Paint a texture to add it to your pack.":"No matches. Try another search or folder.",Muted));
    info.TextWrapping=TextWrapping.Wrap;info.TextAlignment=TextAlignment.Center;
    if(empty&&!loading)Space(Put(libMessage,ButtonFor("refresh-cw","Retry",async()=>await Library(),102,32,Raised)),12);
    if(group!="")Space(Put(libMessage,ButtonFor("","Clear filter",()=>Folder(""),102,32,Raised)),8);
   }
   cells.Clear();grid.Children.Clear();previewQueue.Clear();Reflow();
  }
  void Reflow(){
   if(listing==null||!Visible)return;
   int size=host.opt.thumbnailSize;
   if(larger.IsEnabled!=(size<3)){larger.IsEnabled=size<3;larger.Opacity=larger.IsEnabled?1:.38;}
   if(smaller.IsEnabled!=(size>0)){smaller.IsEnabled=size>0;smaller.Opacity=smaller.IsEnabled?1:.38;}
   string info=(group==""?"":CategoryName(group)+"  ·  ")+filtered.Length.ToString("N0")+(filtered.Length==1?" file":" files")+(wideGallery?"    ·    Java "+version:"");
   if(pageText.Text!=info){pageText.Text=info;pageText.ToolTip=info;}
   double width=listing.ActualWidth;
   if(width<1)return;
   int desired=wideGallery?new[]{88,112,144,188}[size]:new[]{58,76,100,142}[size];
   int n=Math.Max(1,(int)(width/desired));
   double cell=width/n;
   int h=(int)Math.Min(desired,cell)+(wideGallery?40:29);
   int anchor=Math.Min(firstVisible,Math.Max(0,filtered.Length-1));
   bool reposition=columns!=n||h!=rowHeight;
   bool repositionCells=reposition||Math.Abs(cell-itemWidth)>.1;
   columns=n;itemWidth=cell;rowHeight=h;
   if(repositionCells)foreach(var pair in cells)PositionCell(pair.Value.button,pair.Key);
   grid.Height=((filtered.Length+n-1)/n)*h;
   if(reposition){ScrollFades.Cancel(listing);listing.ScrollToVerticalOffset(anchor/n*h);}
   Realize();
  }
  class FileCell{public Button button;public Image image;public string path;}
  void PositionCell(Button button,int i){
   button.Width=itemWidth-4;button.Height=rowHeight-4;
   Canvas.SetLeft(button,i%columns*itemWidth+2);Canvas.SetTop(button,i/columns*rowHeight+2);
  }
  class PreviewData{public BitmapSource image;public string tip;}
  readonly Dictionary<int,FileCell> cells=new Dictionary<int,FileCell>();
  readonly Dictionary<string,PreviewData> thumbs=new Dictionary<string,PreviewData>();
  readonly Queue<int> previewQueue=new Queue<int>();
  ZipArchive archive;
  bool queued;
  public void Detach(){
   if(packPopup!=null)packPopup.IsOpen=false;
   if(live!=null)CloseScene();
   previewQueue.Clear();
   if(archive!=null){archive.Dispose();archive=null;}
  }
  void Highlight(){
   foreach(var cell in cells.Values)cell.button.Background=Surface(cell.path==key?"NavPick":Clear);
  }
  void OpenThumbnail(string name){
   Select(name);
   if(expanded&&name==key)ExpandBrowser(false);
  }
  void Realize(){
   if(!Visible||listing.ActualHeight<1||listing.ActualWidth<1)return;
   double top=Math.Max(0,Math.Min(listing.VerticalOffset,grid.Height-listing.ActualHeight));
   firstVisible=(int)(top/rowHeight)*columns;
   int start=Math.Max(0,firstVisible-columns);
   int end=Math.Min(filtered.Length,((int)Math.Ceiling((top+listing.ActualHeight)/rowHeight)+1)*columns);
   foreach(int i in cells.Keys.Where(i=>i<start||i>=end).ToList()){
    grid.Children.Remove(cells[i].button);cells.Remove(i);
   }
   for(int i=start;i<end;i++){
    if(cells.ContainsKey(i))continue;
    string name=filtered[i];
    var btn=Put(grid,ButtonFor("","",()=>OpenThumbnail(name),itemWidth-4,rowHeight-4,name==key?"NavPick":Clear,name+".png"));
    PositionCell(btn,i);
    btn.Padding=new Thickness(3,4,3,3);btn.HorizontalContentAlignment=HorizontalAlignment.Stretch;
    btn.VerticalContentAlignment=VerticalAlignment.Stretch;
    var stack=new DockPanel();btn.Content=stack;
    var label=wideGallery?name.Split('/').Last().Replace("_","_\u200b")+".png":Human(name);
    var caption=Put(stack,Word(label,Ink,wideGallery?12:11),Dock.Bottom);
    caption.TextAlignment=TextAlignment.Center;caption.Height=wideGallery?34:30;
    caption.TextWrapping=TextWrapping.Wrap;caption.Margin=new Thickness(0,4,0,0);
    var image=Put(stack,new Image{Stretch=Stretch.Uniform,Margin=new Thickness(4,3,4,0)});
    RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.NearestNeighbor);
    var file=new FileCell{button=btn,image=image,path=name};cells[i]=file;
    // The panel listens on press. Reserve both halves of the click for the tile.
    btn.MouseRightButtonDown+=(s,e)=>e.Handled=true;
    if(!mine)btn.MouseRightButtonUp+=(s,e)=>e.Handled=true;
    if(mine)btn.MouseRightButtonUp+=(s,e)=>{
     e.Handled=true;
     if(!draft.files.ContainsKey(name))return;
     if(btn.ContextMenu==null){
      btn.ContextMenu=host.MakeMenu(btn,new[]{ActPair("Remove from pack",()=>Remove(name))});
      btn.ContextMenu.Placement=System.Windows.Controls.Primitives.PlacementMode.MousePoint;
     }
     btn.ContextMenu.IsOpen=true;
    };
    PreviewData data;
    if(!mine&&thumbs.TryGetValue(name,out data))Display(file,data);
    else previewQueue.Enqueue(i);
   }
   QueuePreviews();
  }
  static void Display(FileCell file,PreviewData data){
   file.image.Source=data.image;file.button.ToolTip=data.tip;
  }
  void QueuePreviews(){
   if(queued||previewQueue.Count==0)return;
   queued=true;
   host.Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>{
    queued=false;if(!Visible)return;
    var clock=System.Diagnostics.Stopwatch.StartNew();
    while(previewQueue.Count>0&&clock.ElapsedMilliseconds<5){
     FileCell cell;
     if(!cells.TryGetValue(previewQueue.Dequeue(),out cell)||cell.image.Source!=null)continue;
     try{
      var name=cell.path;
      if(!mine&&archive==null)archive=ZipFile.OpenRead(library);
      var p=mine?Saved(name):Vanilla(archive,name);
      var art=Art(p.w,p.h,mine?Composite(p):p.Layer.px);
      if(p.h>p.w&&!string.IsNullOrEmpty(p.meta))art=new CroppedBitmap(art,new Int32Rect(0,0,p.w,p.w));
      var data=new PreviewData{image=art,tip=name+".png\nPNG image   ·   "+p.w+" × "+p.h+" px"+(mine?"   ·   "+p.layers.Count+" layers":"   ·   "+archive.GetEntry(name+".png").Length.ToString("N0")+" bytes")};
      if(!mine){
       if(thumbs.Count>=300)thumbs.Clear();
       if(p.w*p.h<=65536)thumbs[name]=data;
      }
      Display(cell,data);
     }catch(Exception ex){cell.button.ToolTip=ex.Message;cell.button.Content=Txt("?");}
    }
    QueuePreviews();
   }));
  }
 }
}
