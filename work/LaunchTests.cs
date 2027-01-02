using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Threading.Tasks;
using System.IO.Compression;
partial class Slate{
 void VerifySpring(){
  if(!Motion)return;
  double size=200,low=200,high=200;int saves=0;
  var drag=new SnapDrag(this,()=>size,()=>new Stops(100,200,800,40),
   (n,reset)=>{size=n;low=Math.Min(low,n);high=Math.Max(high,n);},()=>saves++);
  drag.Begin(false);drag.Move(40);drag.Step(.04);
  Must(size>216&&size<240,"Snap gains speed in the first 40 ms");
  drag.Move(80);drag.Step(.08);Must(size>280,"Motion carries across successive stops");
  drag.Move(-1000);drag.Release();drag.Step(.105);
  Must(low>=100&&size==100&&activeDrag==null&&saves==1,"Quick reversal respects the hard stop and saves once");
  drag.Begin(false);drag.Move(540);drag.Release();drag.Step(.1);
  Must(high>640&&high<=645,"Large throws damp down to a small overshoot");
  drag.Step(.27);Must(size==640&&saves==2&&activeDrag==null,"Exact position committed after overshoot");
 }
 async Task MeasureSnap(Border grip,string area,Func<double> size,double offset,double expected){
  var drag=(SnapDrag)grip.Tag;
  double original=size();
  var elapsed=System.Diagnostics.Stopwatch.StartNew();
  var times=new System.Collections.Generic.List<double>();
  var intervals=new System.Collections.Generic.List<double>();
  var values=new System.Collections.Generic.List<double>();
  TimeSpan last=TimeSpan.MinValue;
  EventHandler sample=(s,e)=>{
   var t=((RenderingEventArgs)e).RenderingTime;
   if(last==t||activeDrag!=drag)return;
   double now=elapsed.Elapsed.TotalMilliseconds;
   if(last!=TimeSpan.MinValue)intervals.Add(now-times.Last());
   last=t;times.Add(now);values.Add(size());
  };
  CompositionTarget.Rendering+=sample;
  try{
   for(int i=0;i<4;i++){
    last=TimeSpan.MinValue;drag.Begin(false);drag.Move(5);
    Must(size()==original,area+" ignores small movements "+i);
    drag.Move(offset);drag.Release();
    await Task.Delay(300);
    Must(activeDrag==null&&Math.Abs(size()-expected)<.1,area+" settled on stop "+i);
    last=TimeSpan.MinValue;drag.Begin(true);await Task.Delay(300);
    Must(activeDrag==null&&Math.Abs(size()-original)<.1,area+" reset "+i);
   }
  }finally{CompositionTarget.Rendering-=sample;}
  File.WriteAllLines("snap-"+area+".csv",times.Select((t,i)=>t+","+values[i]));
  var gaps=intervals.OrderBy(g=>g).ToArray();
  if(gaps.Length>0)File.AppendAllText("frame-checks.txt",String.Format("{0}   {1} intervals   median {2:F1} ms   p95 {3:F1} ms   max {4:F1} ms\n",area,gaps.Length,gaps[gaps.Length/2],gaps[(int)(gaps.Length*.95)],gaps.Last()));
  if(Motion){
   Must(values.Distinct().Count()>3,area+" rendered intermediate positions");
   double past=values.Max()-expected,back=original-values.Min();
   Must(past>1&&past<=5&&back>1&&back<=5,area+" subtle spring in both directions");
   File.AppendAllText("frame-checks.txt",String.Format("{0}   overshoot {1:F1} px   reset overshoot {2:F1} px\n",area,past,back));
  }
  drag.Begin(false);drag.Move(offset);await Task.Delay(60);drag.Move(0);drag.Release();
  // A fractional home size is committed on the first frame after the spring ends.
  var reversal=System.Diagnostics.Stopwatch.StartNew();
  while(activeDrag==drag&&reversal.ElapsedMilliseconds<350)await Task.Delay(8);
  Must(activeDrag==null&&Math.Abs(size()-original)<.1,area+" reverses without drift");
  bool was=state.Animate;state.Animate=false;
  drag.Begin(false);drag.Move(offset);drag.Release();
  Must(activeDrag==null&&Math.Abs(size()-expected)<.1,area+" instant in reduced motion");
  drag.Begin(true);state.Animate=was;
 }
 void LaunchShot(Window window,string file){
  ShotElement((FrameworkElement)window.Content,file);
 }
 void ShotElement(FrameworkElement el,string file){
  el.UpdateLayout();
  var bmp=new RenderTargetBitmap((int)el.ActualWidth,(int)el.ActualHeight,96,96,PixelFormats.Pbgra32);bmp.Render(el);
  var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));using(var stream=File.Create(file+".png"))png.Save(stream);
 }
 async Task VerifyNotifications(){
  bool before=state.Animate;
  try{
   state.Animate=false;
   int count=noticeList.Children.Count;
   var item=Announce("Resource pack","Checking files…",NoticeState.Working);
   var tile=noticeList.Children[0];
   item.Progress("Importing textures",4,12);
   item.Set("Imported",NoticeState.Success);
   Must(noticeList.Children.Count==count+1&&noticeList.Children[0]==tile,"Progress stays in one notification");
   var error=Announce("Editor","Test failure",NoticeState.Error);
   await Task.Delay(60);
   Must(noticeList.Children.Count==count+2&&noticeHost.TranslatePoint(new Point(),mainViews).Y>=64,"Notices stack below the header");
   error.Dismiss();item.Dismiss();
   Must(noticeList.Children.Count==count,"Reduced motion dismisses immediately");
  }finally{state.Animate=before;}
 }
 async void TestLaunch(){
  File.WriteAllText("checks.txt","");
  VerifySpring();
  await VerifyNotifications();
  Must(releases.Keys.All(v=>Cover(UpdateKey(v))!=null)&&Cover("fabric")!=null,"All release families and Fabric have local artwork");
  Must(UpdateKey("1.21.10")=="1.21.9"&&UpdateKey("1.21.1")=="1.21"&&UpdateKey("1.7.10")=="1.7","Game drop boundaries");
  var backdrop=(Border)((DockPanel)launchBody.Children[0]).Children[0];
  ((Button)((Grid)backdrop.Child).Children[1]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Task.Delay(180);
  var gallery=(StackPanel)((Border)galleryTest.Child).Child;
  ShotElement((Border)galleryTest.Child,"version-gallery");
  var choices=(WrapPanel)((ScrollViewer)gallery.Children[1]).Content;
  Must(choices.Children.Count==updateNames.Count,"All updates in gallery");
  var first=choices.Children.OfType<Button>().First(x=>x.ToolTip.ToString().StartsWith("Tricky Trials"));
  first.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Must(choices.Children.Count==2,"Tricky Trials patches");
  Must(!Motion||gallery.Children[1].RenderTransform is TranslateTransform,"Update to patch transition");
  var query=(TextBox)((Border)((Grid)((Grid)((Grid)gallery.Children[0]).Children[1]).Children[0]).Children[0]).Child;
  Must(((Grid)((Grid)gallery.Children[0]).Children[1]).MaxWidth==34,"Version search starts collapsed");
  query.Focus();await Task.Delay(340);
  Must(((Border)query.Parent).ActualWidth>150,"Version search expands");
  query.Text="1.21.1";Must(((Button)choices.Children[0]).ToolTip.ToString().EndsWith("  1.21.1"),"Exact patch before partial matches");
  query.Text="1.8.9";Must(choices.Children.Count==1,"Find legacy version");
  var toolbar=(DockPanel)gallery.Children[2];
  var modes=(StackPanel)toolbar.Children[1];
  ((Button)choices.Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  var picked=(Button)choices.Children[0];
  Must(picked.RenderTransform.Value.IsIdentity&&(!Motion||((Border)picked.Tag).RenderTransform is ScaleTransform),"Only the selected checkmark animates");
  Must(!modes.Children[1].IsEnabled&&opt.version=="1.21.1","Legacy pick disables Fabric without committing");
  Must(SunsetRelease("1.8.9")&&SunsetRelease("1.7.2")&&SunsetRelease("1.7.10")&&!SunsetRelease("1.8.8")&&!SunsetRelease("1.21.1"),"Classic sunset versions");
  Must(releases.Keys.All(v=>SunsetRelease(v)||File.Exists(Path.Combine(RuntimeDir,"backdrops",UpdateKey(v)+".jpg"))||Cover(UpdateKey(v))!=null),"Every version has a backdrop");
  query.Text="tiny takeover";Must(choices.Children.Count==3,"Find named game drop");
  galleryTest.IsOpen=false;galleryTest=null;
  var background=(ImageBrush)((Border)homeArt.Children[homeArt.Children.Count-1]).Background;
  Must(background.Stretch==Stretch.UniformToFill&&background.ImageSource.Width>1000,"Backdrop preserves artwork proportions");
  var action=(Button)((StackPanel)((StackPanel)((Grid)backdrop.Child).Children[2]).Children[2]).Children[0];
  if(Motion){
   // Keep the physical pointer from re-entering during the synthetic hover test.
   backdrop.IsHitTestVisible=false;await Task.Delay(80);
   var lens=(ScaleTransform)background.RelativeTransform;
   backdrop.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice,0){RoutedEvent=Mouse.MouseMoveEvent});
   action.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice,0){RoutedEvent=Mouse.MouseEnterEvent});
   await Task.Delay(350);
   Must(lens.ScaleX==1&&lens.ScaleY==1&&action.RenderTransform.Value.IsIdentity,"Artwork and Play remain stationary");
   action.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice,0){RoutedEvent=Mouse.MouseLeaveEvent});
   backdrop.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice,0){RoutedEvent=Mouse.MouseLeaveEvent});
   await Task.Delay(700);
   backdrop.IsHitTestVisible=true;
   Must(lens.ScaleX<1.005&&action.RenderTransform.Value.IsIdentity,"Artwork and Play settle after pointer leaves");
  }
  var remove=Btn("","Remove",()=>{},110);
  var content=(StackPanel)remove.Content;
  Must(content.Children[0] is Image&&((TextBlock)content.Children[1]).Foreground==B(Red),"Removal buttons have a red bin and label");
  var menu=MakeMenu(remove,new[]{ActPair("Remove from pack",()=>{})});
  var entry=(DockPanel)((MenuItem)menu.Items[0]).Header;
  Must(entry.Children[0] is Image&&((TextBlock)entry.Children[1]).Foreground==B(Red),"Pack menu removal has a red bin and label");
  foreach(bool accept in new[]{false,true}){
   var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(420)};
   timer.Tick+=(sender,args)=>{
    timer.Stop();
    var prompt=OwnedWindows.OfType<Window>().First(w=>w.Title=="Remove account");
    LaunchShot(prompt,"confirmation");
    var footer=(StackPanel)((StackPanel)((Border)prompt.Content).Child).Children[2];
    ((Button)footer.Children[accept?1:0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   };
   timer.Start();
   Must(Prompt("Remove account","Orbit will be signed out of Slate on this device. Your Microsoft account will stay active.","Remove","trash-2")==accept,"Account dialog returns "+accept);
  }
  File.WriteAllText("frame-checks.txt","Movement "+Motion+" · WPF tier "+(RenderCapability.Tier>>16)+"\n");
  for(int j=0;j<200&&cached.Count==0;j++)await Task.Delay(160);
  LaunchShot(launcher,"launcher");Must(cached.Values.Any(a=>a.items.Length>0),"Live Modrinth response");
  var pageBefore=landing;
  landing.Scroll(-120,System.Diagnostics.Stopwatch.GetTimestamp());await Task.Delay(340);
  Must(landing.Position>0&&landing.Position<.5,"Wheel pull leaves a partial landing position");
  landing.Scroll(-9,System.Diagnostics.Stopwatch.GetTimestamp());double hold=landing.Position;
  await Task.Delay(300);Must(landing.Position==hold,"Precise input stays at rest");
  Navigate("Mods");await Task.Delay(400);
  Must(landing==pageBefore&&landing.Position==1&&launchBody==landing.mods&&navHighlight==modsMark,"Anchored Mods navigation");
  Navigate("Home");await Task.Delay(400);
  Must(landing==pageBefore&&landing.Position==0&&launchBody==landing.home&&navHighlight==homeMark,"Anchored Home navigation");
  Navigate("Mods");await Task.Delay(360);
  landing.Scroll(-120,System.Diagnostics.Stopwatch.GetTimestamp());await Task.Delay(320);
  landing.Scroll(-9,System.Diagnostics.Stopwatch.GetTimestamp());
  Must(landing.Position==1&&landing.Children.Count==2,"Mods ends the landing page for wheel and precise scrolling");
  Navigate("Home");await Task.Delay(360);
  Must(releases.ContainsKey("1.7.2")&&releases.ContainsKey("1.21.1"),"Minecraft release catalog");
  Versions(null);await Task.Delay(100);
  gallery=(StackPanel)((Border)galleryTest.Child).Child;
  query=(TextBox)((Border)((Grid)((Grid)((Grid)gallery.Children[0]).Children[1]).Children[0]).Children[0]).Child;
  query.Text="1.8.9";
  ClickTheme((Button)((WrapPanel)((ScrollViewer)gallery.Children[1]).Content).Children[0]);
  ClickTheme((Button)((DockPanel)gallery.Children[2]).Children[0]);
  await Task.Delay(350);
  Must(opt.version=="1.8.9"&&!FabricReady&&!opt.fabric,"Apply switches legacy version to Vanilla");
  LaunchShot(launcher,"classic-sunset");
  opt.version="1.21.1";opt.fabric=true;SaveLaunch();
  opt.linearMods=false;queryMods="sodium";LaunchView("Mods");for(int j=0;j<180&&loadingMods.Count>0;j++)await Task.Delay(160);
  LaunchShot(launcher,"mods");Must(cached.Count>=2,"Live search");
  Must(ActionGlyph("Import PNG…")=="png-in"&&ActionGlyph("Export PNG…")=="png-out"&&ActionGlyph("Import ZIP…")=="download","Separate PNG transfer marks");
  Icon("png-in");Icon("png-out");
  var gridPanel=(DockPanel)((Border)launchBody.Children[0]).Child;
  var gridList=(StackPanel)((ScrollViewer)gridPanel.Children[gridPanel.Children.Count-1]).Content;
  Must(gridList.Children[0] is System.Windows.Controls.Primitives.UniformGrid,"Search opens in grid view");
  ClickTheme(LayoutChoice(true));await Task.Delay(250);
  Must(opt.linearMods&&queryMods=="sodium","List view preserves search");
  var resultsPanel=(DockPanel)((Border)launchBody.Children[0]).Child;
  var resultsList=(StackPanel)((ScrollViewer)resultsPanel.Children[resultsPanel.Children.Count-1]).Content;
  var hit=((Grid)resultsList.Children[0]).Children.OfType<DockPanel>().Single().Children.OfType<Button>().First(b=>b.Tag is ModInfo);
  ClickTheme(hit);await Task.Delay(380);
  Must(chosenMod!=null&&view=="Mod detail","Mod row opens native details");
  ModBack();await Task.Delay(350);
  Must(view=="Mods"&&queryMods=="sodium","Project back preserves search");
  OpenMod(new ModInfo{id="NNAgCjsB",title="Entity Culling",author="tr7zw"},null,null,null);
  for(int i=0;i<160&&chosenMod.project==null;i++)await Task.Delay(175);
  Must(chosenMod.project!=null&&chosenMod.project.followers>0&&chosenMod.project.games.Length>0&&chosenMod.project.client!="","Live project compatibility and stats");
  for(int i=0;i<80&&chosenMod.pictures.Count==0;i++)await Task.Delay(170);
  await Task.Delay(350);LaunchShot(this,"mod-description");
  var detailShell=(DockPanel)launchBody.Children[0];
  var detailBody=(DockPanel)detailShell.Children[2];
  var modSections=(StackPanel)detailBody.Children[0];
  Action<string> showSection=t=>ClickTheme(modSections.Children.OfType<Button>().First(b=>object.Equals(b.ToolTip,t)||System.Windows.Automation.AutomationProperties.GetName(b)==t));
  showSection("Changelog");
  for(int i=0;i<140&&chosenMod.builds.Count==0;i++)await Task.Delay(175);
  Must(chosenMod.builds.Count>0&&chosenMod.builds[0].Any(v=>v.notes.Length>0),"Live changelog");
  await Task.Delay(340);LaunchShot(this,"mod-changelog");
  showSection("Versions");await Task.Delay(360);LaunchShot(this,"mod-versions");
  Must(chosenMod.tab=="Versions"&&chosenMod.builds[0].Length>0,"Release browser");
  chosenMod.onlyCurrent=true;showSection("Changelog");
  for(int i=0;i<180&&!chosenMod.builds.ContainsKey(-1);i++)await Task.Delay(170);
  Must(chosenMod.builds.ContainsKey(-1)&&chosenMod.builds[-1].Length>0&&chosenMod.builds[-1].All(v=>v.games.Contains(opt.version)&&v.loaders.Contains("fabric")),"Filtered releases match version and loader");
  ModBack();await Task.Delay(350);
  pagePanels.Float("Mods");Must(pagePanels.Floating("Mods"),"Detached Mods page");pagePanels.DockAll();
  var plan=await Work("plan","P7dR8mSH");Must(plan.items.Length>0,"Fabric API plan");await Work("install","P7dR8mSH",plan.digest);
  var jar=Directory.GetFiles(Path.Combine(GameDir,"mods"),"*.jar").First();
  using(var archive=ZipFile.OpenRead(jar))Must(archive.GetEntry("fabric.mod.json")!=null,"Isolated Modrinth install");
  installed=true;LaunchView("Mods");await Task.Delay(360);LaunchShot(this,"installed-mods");
  var installedPanel=(DockPanel)((Border)launchBody.Children[0]).Child;
  var installedList=(StackPanel)((ScrollViewer)installedPanel.Children[installedPanel.Children.Count-1]).Content;
  var localRow=((Grid)installedList.Children[1]).Children.OfType<DockPanel>().Single();
  Must(localRow.Children.OfType<Button>().Any(b=>System.Windows.Automation.AutomationProperties.GetName(b)=="Remove mod"),"Installed mod removal action");
  Must(localRow.Children.OfType<Button>().Any(b=>System.Windows.Automation.AutomationProperties.GetName(b)=="Show in folder"),"Installed mod folder action");
  ClickTheme(localRow.Children.OfType<Button>().First(b=>b.Tag is ModInfo));
  await Task.Delay(500);
  Must(chosenMod.tab=="Preferences"&&chosenMod.localId!=""&&chosenMod.localVersion!="","Preferences inspect installed Fabric metadata");
  var fixtureSettings=Path.Combine(testDir,"fixture-settings.json");
  File.WriteAllText(fixtureSettings,"{}");var oldSettings=File.ReadAllBytes(fixtureSettings);
  WriteModConfig(fixtureSettings,oldSettings,"{\"enabled\":true}");
  Must(Directory.GetFiles(testDir,"fixture-settings.json.*.slate-backup").Length==1&&File.ReadAllText(fixtureSettings).Contains("enabled"),"Save and back up mod preferences");
  bool conflict=false;
  try{WriteModConfig(fixtureSettings,oldSettings,"{}");}catch(IOException){conflict=true;}
  Must(conflict&&File.ReadAllText(fixtureSettings).Contains("enabled"),"Keep concurrent mod edits");
  LaunchShot(this,"mod-preferences");ModBack();installed=false;
  feedback="";LaunchView("Accounts");await Task.Delay(300);LaunchShot(launcher,"accounts");
  var signPage=(StackPanel)((ScrollViewer)((Border)launchBody.Children[0]).Child).Content;
  var fields=signPage.Children.OfType<StackPanel>().First();
  var idBox=(TextBox)((Border)fields.Children[0]).Child;
  var signButton=fields.Children.OfType<Button>().Last();
  Must(loginNotice.IsVisible&&loginNotice.Text.Contains("Setup required"),"Microsoft setup shown before first click");
  ClickTheme(signButton);
  Must(!busy&&loginNotice.Text.Contains("first")&&opt.client=="","Missing application ID has inline guidance");
  idBox.Text="invalid";ClickTheme(signButton);
  Must(!busy&&loginNotice.Text.Contains("Invalid")&&opt.client=="","Malformed application ID has inline guidance");
  idBox.Text=Guid.NewGuid().ToString();ClickTheme(fields.Children.OfType<Button>().First());
  Must(loginNotice.Text.Contains("saved")&&Runner.Json().Deserialize<LaunchOptions>(File.ReadAllText(PrefFile)).client==idBox.Text,"Valid public ID saved");
  opt.client="";SaveLaunch();
  opt.accounts.Add(new Account{id="example1",title="Demo1"});opt.accounts.Add(new Account{id="example2",title="Demo2"});LaunchView("Accounts");
  var sections=(StackPanel)((ScrollViewer)((Border)launchBody.Children[0]).Child).Content;
  var profiles=sections.Children.OfType<DockPanel>().ToArray();
  foreach(int i in new[]{1,2,0}){
   ClickTheme(profiles[i].Children.OfType<Button>().Last());
   Must(Player==(i==0?"Guest":"Demo"+i),"Local account switch "+i);
  }
  opt.accounts.Clear();LaunchView("Settings");await Task.Delay(300);LaunchShot(launcher,"settings");
  opt.ram=5120;SaveLaunch();Must(Runner.Json().Deserialize<LaunchOptions>(File.ReadAllText(PrefFile)).ram==5120,"Launcher settings persisted");
  var shift=new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(launcher),0,Key.RightShift){RoutedEvent=Keyboard.KeyDownEvent};
  WorkspaceKey(launcher,shift);
  Must(!shift.Handled,"Launcher leaves Right Shift alone");
  var setup=new LaunchOptions{version="1.21.6",fabric=true};
  Must(setup.clientHud&&ClientSupported(setup),"Native HUD available by default on Fabric 1.21.6");
  setup.fabric=false;Must(!ClientSupported(setup),"Vanilla has no Slate shortcut");
  setup.fabric=true;setup.version="1.21.8";Must(!ClientSupported(setup),"Other versions have no desktop fallback");
  PlayGame();Must(view=="Accounts"&&!busy,"Guest requires authentication for full game");
  string fixture=Path.Combine(testDir,"fixture-textures.zip");
  if(File.Exists(fixture)){Directory.CreateDirectory(Path.Combine(home,"textures"));File.Copy(fixture,Path.Combine(home,"textures",opt.version+".zip"),true);}
  OpenMaker();await Task.Delay(100);
  Must(!surface.IsVisible&&launcher.IsVisible&&view=="Pack Studio"&&studio!=null,"Native pack tab independent of editor");
  await studio.VerifyDesk();
  var handle=new System.Windows.Interop.WindowInteropHelper(this).Handle;
  var editorButton=((DockPanel)launchBody.Parent).Children.OfType<Border>().SelectMany(w=>((DockPanel)w.Child).Children.OfType<Button>()).First(b=>System.Windows.Automation.AutomationProperties.GetName(b)=="Editor");
  ClickTheme(editorButton);await Task.Delay(60);
  Must(!Motion||editor.Opacity<1,"Editor eases in on navigation");
  await Task.Delay(320);LaunchShot(this,"embedded-editor");
  Must(editor.Opacity==1&&frame.Opacity==1&&console.Opacity==1,"Editor entrance finishes fully visible");
  var explorerHead=(DockPanel)heading.Parent;
  var searchSlot=(Grid)explorerHead.Parent;
  var inputRow=(Grid)searchSlot.Children[1];
  ClickTheme(explorerHead.Children.OfType<Button>().First(b=>object.Equals(b.ToolTip,"Search files")));
  await Task.Delay(370);
  Must(filter.IsKeyboardFocused&&explorerHead.Opacity==0&&Math.Abs(inputRow.ActualWidth-searchSlot.ActualWidth)<2,"Explorer search replaces the whole header");
  LaunchShot(this,"explorer-search");
  ClickTheme((Button)inputRow.Children[1]);await Task.Delay(360);
  Must(explorerHead.Opacity==1&&inputRow.Opacity==0,"Explorer title and actions restored");
  double widthBefore=editHost.ActualWidth;
  editorMenuPanels.Float("Explorer");editorMenuPanels.Float("Console");await Task.Delay(130);
  Must(editHost.ActualWidth>widthBefore&&leftGrip.Visibility==Visibility.Collapsed&&bottomGrip.Visibility==Visibility.Collapsed,"Floating editor panels reclaim both axes");
  editorMenuPanels.Float("Editor");await Task.Delay(100);
  Must(Window.GetWindow(code)!=this&&code.IsVisible,"Live editor moved to a separate window");
  editorMenuPanels.DockAll();await Task.Delay(330);
  Must(Window.GetWindow(code)==this&&Math.Abs(editHost.ActualWidth-widthBefore)<1,"Dock all restores editor geometry");
  await MeasureSnap(leftGrip,"Explorer",()=>side.Width,64,288);
  await MeasureSnap(bottomGrip,"Console",()=>console.Height,73,console.Height+64);
  Split(P.Tabs.First(f=>f!=P.File));await Task.Delay(120);
  var splitDrag=(SnapDrag)seam.Tag;double span=splitGrid.ActualWidth-6;
  splitDrag.Begin(false);splitDrag.Move(span*.12);splitDrag.Release();await Task.Delay(290);
  Must(Math.Abs(splitRatio-.6)<.005,"Split editor snaps to 60 percent");
  splitDrag.Begin(true);await Task.Delay(280);Must(splitRatio==.5,"Split reset restores equal panes");EndSplit();
  Must(view=="Editor"&&surface.IsVisible&&!launcherSurface.IsVisible&&frame.IsVisible&&Window.GetWindow(code)==launcher&&Application.Current.Windows.Count==1,"Editor replaces launcher in one window");
  var savedDoc=code.Document;int pos=code.CaretOffset=Math.Min(7,code.Text.Length);
  ClickTheme(editorHome);await Task.Delay(100);
  Must(view=="Home"&&!surface.IsVisible&&launcherSurface.IsVisible&&handle==new System.Windows.Interop.WindowInteropHelper(launcher).Handle,"Slate mark returns to home in the original window");
  OpenEditor();await Task.Delay(120);Must(code.Document==savedDoc&&code.CaretOffset==pos,"Editor document and caret survive switching");
  OpenMaker();await Task.Delay(120);Must(view=="Pack Studio"&&studio!=null&&launcherSurface.IsVisible,"Editor to Pack Studio in place");
  ShowLauncher();await Task.Delay(300);
  MaxLaunch();await Task.Delay(390);
  Must(WindowState==WindowState.Maximized&&mainViews.RenderTransform.Value.IsIdentity,"Maximize settles at full size");
  MaxLaunch();await Task.Delay(390);
  Must(WindowState==WindowState.Normal&&mainViews.RenderTransform.Value.IsIdentity,"Restore settles at normal size");
  MinimizeFrame(this);await Task.Delay(390);
  Must(WindowState==WindowState.Minimized,"Minimize completes");
  WindowState=WindowState.Normal;await Task.Delay(440);
  Must(mainViews.Opacity==1&&mainViews.RenderTransform.Value.IsIdentity,"Restore after minimize resets frame");
  launcher.Close();
 }
}

partial class Slate{
 sealed partial class Studio{
  async Task VerifyScene(){
   OpenScene();await Task.Delay(390);
   Must(live!=null&&sceneCard.IsVisible&&live.subject.Children.Count==1&&live.surfaces.Count>8,"3D item preview "+host.feedback);
   host.LaunchShot(host,"scene");
   host.pagePanels.Float("3D preview");await Task.Delay(120);
   Must(Window.GetWindow(sceneCard)!=host&&paintArea.IsVisible&&live!=null,"Live preview floated beside canvas");
   host.pagePanels.DockAll();await Task.Delay(120);
   lightMode="Night";LightScene();await Task.Delay(110);host.LaunchShot(host,"scene-night");
   lightMode="Day";LightScene();
   Must(SurfaceAt(new Point(skyPanel.ActualWidth*.5,skyPanel.ActualHeight*.5))==key,"Ray hit selected texture");
   string ground=SurfaceAt(new Point(50,skyPanel.ActualHeight-26));
   Must(ground!=null&&ground.StartsWith("block/"),"Ray hit terrain "+ground);
   PickSurface(new Point(50,skyPanel.ActualHeight-26));await Task.Delay(80);
   Must(key==ground&&splitScene&&paintArea.IsVisible,"Pick terrain opens live editor");
   SetSplit();Select("item/diamond_sword");await Task.Delay(110);
   var pos=lens.Position;
   Spin();await Task.Delay(360);Must(lens.Position!=pos,"Preview spins around selected item");
   ResetCamera();Walk();double fromX=walkX,fromZ=walkZ;MoveCamera(1,1,.15);Must(walkX>fromX&&walkZ<fromZ&&!CanStep(0,0)&&!CanStep(20,2),"Walk and collision");
   ChangeBiome("Snow");Select("block/netherrack");await Task.Delay(220);
   host.LaunchShot(host,"scene-snow");
   Must(live.map.batches.ContainsKey("snow")&&lastSubject==key,"Change biome and block without closing preview");
   SetSplit();await Task.Delay(280);
   Must(paintArea.IsVisible&&stage.ActualWidth>180&&skyPanel.ActualWidth>220,"Split preview with live painting");
   var old=live.subject.Children[0];int pixel=pic.Layer.px[0];pic.Layer.px[0]=-1;Render();await Task.Delay(160);
   Must(live.subject.Children[0]!=old&&composite[0]==-1,"Preview updates before save");
   pic.Layer.px[0]=pixel;Render();await Task.Delay(180);host.LaunchShot(host,"scene-split");
   SetSplit();CompareScene(2);await Task.Delay(150);
   Must(beforeView.IsVisible&&beforeView.Camera==lens&&sceneView.Clip!=null,"Vanilla comparison shares camera");
   CompareScene(0);Select("item/diamond_sword");
   foreach(var scene in environments){
    ChangeBiome(scene);await Task.Delay(140);
    Must(live!=null&&live.map.floor.Count>1000&&sceneCard.IsVisible,"3D environment "+scene);
    if(scene=="Desert"){
     lightMode="Sunset";LightScene();await Task.Delay(140);host.LaunchShot(host,"scene-evening");
     lightMode="Day";LightScene();
    }
   }
   await Task.Delay(260);host.LaunchShot(host,"scene-pvp");
   Must(hud&&walking&&hotbar.IsVisible&&live.surfaces.ContainsKey(GearPath(false)),"Armored model and HUD");
   var resting=pose.Matrix;
   Must(handGeometry.Children.Count==1&&handView.IsVisible,"First person has 3D geometry");
   HitPreview();
   if(host.Motion){
    HandFrame(.1,0);Must(pose.Matrix!=resting,"Swing follows a 3D arc");
    host.LaunchShot(host,"scene-swing");
    HandFrame(.32,0);Must(swing==1&&sweep==null,"Swing resets after recovery");
    HandFrame(.1,.4);Must(stride>0,"Bob follows distance");
    HandFrame(.6,0);Must(stride==0,"Bob comes to rest");
   }
   await Task.Delay(350);
   SetInventory(true);await Task.Delay(130);host.LaunchShot(host,"scene-inventory");
   Must(gearOpen&&gearPanel.IsVisible,"Open inventory in world");SetInventory(false);
   ChangeBiome("Plains");
   weather="Rain";WeatherLayer();Must(weatherPane.Children.Count==1,"Rain overlay");
   weather="Clear";WeatherLayer();Must(weatherPane.Children.Count==0,"Clear weather");
   CloseScene();
   Must(live==null&&!frameActive&&previewArchive==null&&paintArea.IsVisible&&draft.files.Count==0,"Closing releases camera and leaves pack untouched");
   Select("item/diamond_sword");
  }
  public async Task VerifyDesk(){
   for(int i=0;i<450&&loading;i++)await Task.Delay(120);
   Must(entries.Count>2000,"Official reference library "+libraryError);
   await Task.Delay(420);host.LaunchShot(host.launcher,"maker");
   host.pagePanels.Float("Textures");await Task.Delay(340);
   var textureWindow=Window.GetWindow(browserCard);
   Must(textureWindow!=host&&textureWindow.AllowsTransparency&&textureWindow.Content is UI.SmoothBorder,"Smooth floating frame");
   textureWindow.Width=512;await Task.Delay(160);
   Must(folderList.IsVisible&&folders.Children.Count>8&&paintArea.IsVisible&&!expanded,"Resizing a detached browser reveals folders");
   host.LaunchShot(textureWindow,"texture-window");
   Folder("block");ClickTheme(expandButton);await Task.Delay(220);
   Must(textureWindow.WindowState==WindowState.Maximized&&wideGallery&&canvasCard.IsVisible&&!expanded&&group=="block","Expand targets the texture window only");
   ClickTheme(expandButton);await Task.Delay(180);
   textureWindow.Width=284;await Task.Delay(160);
   Must(!folderList.IsVisible&&category.IsVisible&&group=="block"&&textureWindow.WindowState==WindowState.Normal,"Narrow window retains folder filter");
   Folder("");host.pagePanels.DockAll();await Task.Delay(330);
   host.pagePanels.Toggle("Textures");await Task.Delay(320);
   Must(!browserCard.IsVisible&&canvasCard.IsVisible,"Remove textures");
   host.pagePanels.Toggle("Textures");await Task.Delay(320);
   Must(browserCard.IsVisible&&canvasCard.IsVisible,"Restore textures");
   double startWidth=canvasCard.ActualWidth;
   foreach(var part in new[]{"Layers","Color","Textures","Tools","Pack toolbar"})host.pagePanels.Float(part);
   await Task.Delay(180);
   Must(host.OwnedWindows.Count>=5&&canvasCard.ActualWidth>startWidth+250,"Detached inspectors free canvas space");
   host.LaunchShot(host,"detached-workspace");host.LaunchShot(Window.GetWindow(colorCard),"floating-color");
   host.pagePanels.Float("Canvas");await Task.Delay(120);
   Must(Window.GetWindow(stage)!=host&&stage.IsVisible,"Detached paint surface");
   host.pagePanels.DockAll();await Task.Delay(330);
   Must(Window.GetWindow(stage)==host&&Math.Abs(canvasCard.ActualWidth-startWidth)<2,"All studio panels redock");
   Must(host.noticeHost!=null&&host.noticeHost.VerticalAlignment==VerticalAlignment.Top&&host.launchBody.ActualHeight>0,"No idle bottom bar");
   Must(plane.Clip is RectangleGeometry&&alphaBar.Clip is RectangleGeometry,"Rounded color controls");
   Must(saveMark.Child is Image,"Pack save status shows an icon");
   Must(new[]{"Flip horizontally","Flip vertically","Rotate 90°","Clear layer"}.All(n=>ActionGlyph(n)!=null),"Transform menu has icons");
   host.LaunchShot(host.launcher,"maker-compact");
   await host.MeasureSnap(browserGrip,"Texture",()=>browserCard.Width,70,340);
   host.opt.textureWidth=392;SizeStudio();await Task.Delay(180);
   Must(folderList.IsVisible&&!expanded&&paintArea.IsVisible,"Docked width reveals folders beside the canvas");
   host.LaunchShot(host,"texture-resized");
   host.opt.textureWidth=335;host.opt.inspectorWidth=261;host.opt.colorHeight=128;
   SizeStudio();await Task.Delay(120);
   Must(browserCard.ActualWidth==335&&inspector.ActualWidth==261&&stage.ActualWidth>230,"Docked panels resize around the canvas");
   host.opt.textureWidth=host.opt.inspectorWidth=host.opt.colorHeight=0;SizeStudio();await Task.Delay(150);
   Must(cells.Count>0&&cells.Count<100&&cells.Values.First().image.Source!=null,"Virtual texture preview viewport");
   ExpandBrowser(true);await Task.Delay(460);host.LaunchShot(host.launcher,"texture-explorer");
   Must(expanded&&folderList.IsVisible&&folders.Children.Count>8&&!paintArea.IsVisible&&cells.Count<180,"Expanded file explorer and folder list");
   int initialColumns=columns;ResizeIcons(1);await Task.Delay(120);Must(columns<initialColumns,"Larger thumbnails reflow the grid");ResizeIcons(-1);await Task.Delay(100);
   listing.ScrollToVerticalOffset(rowHeight*100);await Task.Delay(230);
   Must(firstVisible>=100&&cells.Count<180&&cells.Values.Any(c=>c.image.Source!=null),"Continuous virtual scroll through the library");
   Folder("item");await Task.Delay(100);Must(filtered.Length>100&&filtered.All(f=>f.StartsWith("item/")),"Explorer folder filter");
   Folder("");await Task.Delay(110);ClickTheme(cells.Values.First(c=>c.path=="item/diamond_sword").button);await Task.Delay(150);
   Must(!expanded&&paintArea.IsVisible&&key=="item/diamond_sword","Open thumbnail in canvas");
   Must(entries.ContainsKey("block/netherrack")&&entries.ContainsKey("item/diamond_sword"),"Version references for blocks and items");
   search.Text="diamond sword";Must(filtered.Contains("item/diamond_sword"),"Search normalized item names");search.Clear();
   Select("item/diamond_sword");Must(pic.w==16&&draft.files.Count==0,"Preview does not export unedited artwork");
   await VerifyScene();
   var basePixels=Composite(pic);
   AddLayer(new Sheet{px=new int[256],name="Highlights"});
   SetInk(unchecked((int)0xffe378aa));Must(ink==unchecked((int)0xffe378aa),"Full spectrum color");
   editSecondary=true;SetInk(unchecked((int)0xff12ab34));secondaryStroke=true;
   Must(paintInk==unchecked((int)0xff12ab34)&&ink==unchecked((int)0xffe378aa),"Independent right and left inks");
   SwapColors();Must(ink==unchecked((int)0xff12ab34),"Swap ink");SwapColors();
   secondaryStroke=false;editSecondary=false;SetInk(ink);
   Must(BlendPixel(-1,ink,1)==ink&&BlendPixel(-1,ink,2)==-1&&BlendPixel(0,ink,3)==ink,"Multiply, screen and transparent overlay");
   hideLayers=hideColor=hideTextures=true;SizeStudio();
   Must(inspector.Visibility==Visibility.Collapsed&&browserCard.Visibility==Visibility.Collapsed&&paintArea.Visibility==Visibility.Visible,"Reclaim canvas space");
   hideLayers=hideColor=hideTextures=false;SizeStudio();
   Must(inspector.Visibility==Visibility.Visible&&browserCard.Visibility==Visibility.Visible,"Restore studio panels");
   stroke=pic.Clone();dragTool="pencil";lastX=lastY=startX=startY=0;DrawTo(4,0);Finish();
   Must(pic.Layer.px.Count(c=>c==ink)==5,"Continuous pixel stroke");
   History(false);Must(Composite(pic).SequenceEqual(basePixels),"Undo whole stroke");
   History(true);Must(pic.Layer.px[2]==ink,"Redo whole stroke");
   pic.Layer.blend=2;pic.Layer.opacity=60;Must(Flush(),"Persist layer project");
   var testRoot=WriteTestPack();Must(File.Exists(Path.Combine(testRoot,"resourcepacks","Slate-Preview.zip"))&&File.ReadAllText(Path.Combine(testRoot,"options.txt")).Contains("file/Slate-Preview.zip"),"Isolated preview pack and settings");
   var testCopy=SnapshotPack();var signature=await Task.Run(()=>testCopy.StageNative());
   Must(File.Exists(Path.Combine(NativeFolder,"resourcepacks","Slate","assets","minecraft","textures",key+".png")),"Native pack contains edited texture");
   testCopy.revision=signature;Must(await Task.Run(()=>testCopy.StageNative())==signature&&!Directory.Exists(Path.Combine(NativeFolder,"last-pack")),"Identical pack skips reload");
   var nativeSample=Art(pic.w,pic.h,Composite(pic));
   using(var file=File.Create(Path.Combine(NativeFolder,"minecraft-123.png"))){
    var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(nativeSample));encoder.Save(file);
   }
   Must(CompareCapture(NativeFolder,123,nativeSample).StartsWith("0 different"),"Native comparison fixture");
   var frameFile=Path.Combine(testDir,"fixture.frames");
   if(File.Exists(frameFile)){
    host.previewProcess=System.Diagnostics.Process.GetCurrentProcess();host.previewVersion=version;host.previewSession="test";
    File.Copy(frameFile,Path.Combine(NativeFolder,"test.frames"),true);
    StartMonitor();await Task.Delay(450);
    Must(bitmap!=null&&bitmap.PixelWidth==2&&bitmap.PixelHeight==2&&pixels[2]==255&&pixels[8]==255&&pixels[14]==102,"Java frame reader preserves RGB and row order");
    CloseScene();host.previewProcess=null;
    Must(frames==null&&mapping==null&&heartbeat==null,"Closing native preview disposes mapping and timer");
   }

   var legacy=Path.Combine(testDir,"legacy-test.paint");
   using(var writer=new BinaryWriter(new GZipStream(File.Create(legacy),CompressionMode.Compress))){
    foreach(int n in new[]{1,1,1,0})writer.Write(n);
    writer.Write("");writer.Write(1);writer.Write("Original");writer.Write(true);writer.Write(100);writer.Write(ink);
   }
   var oldArt=ReadPaint(legacy);Must(oldArt.Layer.blend==0&&oldArt.Layer.px[0]==ink,"Earlier paint drafts open as Normal");
   mine=true;ResetScroll();RefreshLibrary();await Task.Delay(100);
   Must(filtered.Length==1&&grid.TranslatePoint(new Point(),listing).Y<8,"Single pack texture anchored at top");
   Must(FileGlyph("logo.SVG")=="file-vector"&&FileGlyph("texture.png")=="file-image","Separate vector and bitmap icons");
   Must(HasAnimation("{\"animation\":{}}")&&!HasAnimation("{\"texture\":{}}")&&!HasAnimation(null),"Animation metadata detection");
   var tabButton=(Button)((StackPanel)((Border)tabRow.Children[0]).Child).Children[0];
   Must(tabButton.Padding.Left==8&&tabButton.Padding.Right==(draft.open.Count==1?8:4),"Texture tab padding");
   host.LaunchShot(host,"pack-single");
   var layerRow=(Border)layers.Children[0];
   var layerClick=new MouseButtonEventArgs(Mouse.PrimaryDevice,Environment.TickCount,MouseButton.Right){RoutedEvent=Mouse.MouseUpEvent};
   layerRow.RaiseEvent(layerClick);
   Must(layerClick.Handled&&layerRow.Tag is ContextMenu&&((ContextMenu)layerRow.Tag).IsOpen,"Layer menu takes precedence over panel");
   ((ContextMenu)layerRow.Tag).IsOpen=false;
   var tile=cells[0].button;
   bool panelReceived=false;
   MouseButtonEventHandler observed=(s,e)=>panelReceived=true;
   grid.MouseRightButtonDown+=observed;
   var down=new MouseButtonEventArgs(Mouse.PrimaryDevice,Environment.TickCount,MouseButton.Right){RoutedEvent=Mouse.MouseDownEvent};
   tile.RaiseEvent(down);
   grid.MouseRightButtonDown-=observed;
   Must(down.Handled&&!panelReceived,"Pack thumbnail claims the right press");
   var up=new MouseButtonEventArgs(Mouse.PrimaryDevice,Environment.TickCount,MouseButton.Right){RoutedEvent=Mouse.MouseUpEvent};
   tile.RaiseEvent(up);await Task.Delay(100);
   Must(up.Handled&&tile.ContextMenu!=null&&tile.ContextMenu.IsOpen&&tile.ContextMenu.Items.Count==1&&draft.files.Count==1,"Right click opens only the texture action and retains the draft");
   tile.ContextMenu.IsOpen=false;mine=false;RefreshLibrary();
   var saved=Saved(key);Must(saved.layers.Count==2&&saved.Layer.blend==2&&saved.Layer.opacity==60&&saved.Layer.px[2]==ink,"Lossless layer storage");pic.Layer.blend=0;
   SetSelection(new Int32Rect(0,0,3,1));CopySelection(false);SetSelection(new Int32Rect(2,6,1,1));Paste();
   Must(pic.layers.Count==3&&pic.Layer.px[98]==ink&&pic.Layer.px.Count(c=>c==ink)==3,"Region copy and paste as new layer");
   History(false);Choose("pencil");
   Scale(2);Must(pic.w==32&&pic.h==32&&pic.Layer.px[33]==ink,"Nearest-neighbor layer enlargement");
   Scale(.5);Must(pic.w==16&&Composite(pic).SequenceEqual(Composite(saved)),"Resize restores source pixels");
   int beforeColor=ink;hex.Text="#8048AD92";Must(ink==unchecked((int)0x8048ad92),"Alpha hex input");SetInk(beforeColor);
   texturePalette=true;Swatches();Must(palette.Children.Count==8,"Texture swatches");texturePalette=false;
   Select("block/netherrack");Select("item/diamond_sword");Must(pic.layers.Count==2,"Layer restoration on selection");
   var keep=pic.Clone();
   pic=Flat(8,8,new int[64],"Test");startX=startY=lastX=lastY=0;
   stroke=pic.Clone();dragTool="square";DrawTo(6,6);Flood(3,3,-1);
   Must(pic.Layer.px[27]==-1&&pic.Layer.px[63]==0,"Rectangle and bounded bucket fill");
   dragTool="paint-oval";DrawTo(5,5);Must(pic.Layer.px.Any(c=>c==ink),"Ellipse tool");
   stroke=null;pic=keep;
   group="block";query="netherrack";RefreshLibrary();Must(filtered.Length==1&&grid.Children.Count==1,"Filter blocks and search netherrack");
   query=group="";RefreshLibrary();
   Select("block/water_flow");Must(pic.h>pic.w&&pic.meta!=null,"Animated reference strip");
   Edit(()=>pic.Layer.px[0]=ink);
   using(var zip=new ZipArchive(new MemoryStream(PackBytes()),ZipArchiveMode.Read)){
    Must(zip.GetEntry("assets/minecraft/textures/block/water_flow.png.mcmeta")!=null&&zip.GetEntry("assets/minecraft/textures/item/diamond_sword.png")!=null&&zip.GetEntry("assets/minecraft/textures/block/netherrack.png")==null,"Edited-only pack ZIP and animation metadata");
   }
   Select("item/diamond_sword");host.launcher.Width=860;host.launcher.Height=580;await Task.Delay(200);host.LaunchShot(host.launcher,"maker-small");
   Must(stage.ActualWidth>200&&stage.ActualHeight>200,"Compact canvas");
   host.launcher.Width=1072;host.launcher.Height=708;
   await Task.Delay(180);
   foreach(var show in new Dictionary<string,Action>{{"pack-adjust",AdjustColors},{"pack-timeline",Timeline},{"pack-revisions",Revisions},{"pack-manager",ShelfMenu}}){
    show.Value();await Task.Delay(140);Must(packPopup!=null&&packPopup.IsOpen,show.Key);
    if(show.Key=="pack-timeline"){
     var pane=(StackPanel)((Border)packPopup.Child).Child;
     var tools=(StackPanel)pane.Children[3];
     ClickTheme((Button)tools.Children[2]);ClickTheme((Button)tools.Children[8]);
     ClickTheme((Button)tools.Children[0]);await Task.Delay(200);ClickTheme((Button)tools.Children[0]);
     Must(((ScrollViewer)pane.Children[2]).Content is StackPanel&&((StackPanel)((ScrollViewer)pane.Children[2]).Content).Children.Count==2,"Timeline duplication and playback");
    }
    host.ShotElement((FrameworkElement)packPopup.Child,show.Key);packPopup.IsOpen=false;await Task.Delay(80);
   }
   var intact=pic.Clone();dragTool="color-fan";startX=startY=0;gradientEnd=-1;DrawTo(15,0);
   Must(pic.Layer.px[0]==ink&&pic.Layer.px[15]==-1,"Linear gradient endpoints");
   pic=intact;Render();
   Must(titleText.Text==Human(key),"Tab title follows active picture");
   Must(tabRow.Children.Count>=2&&draft.open.Contains(key),"Texture tabs follow selection");
   Must(Directory.GetFiles(Path.Combine(folder,"history",draft.files[key])).Length>0,"Persistent layer snapshots");
   Must(Adjust(unchecked((int)0x80ff0000),120,0,0,0)==unchecked((int)0x8000ff00),"Hue rotation retains alpha");
   var anim=pic.Clone();var seq=new Sequence(anim);seq.frames.Add(0);seq.times.Add(5);seq.Apply(anim);
   Must(anim.h==32&&new Sequence(anim).times[1]==5,"Animation timing round trip");
   var packId=Guid.NewGuid().ToString("N");var dest=PackFolder(packId);Directory.CreateDirectory(dest);
   string sample=Path.Combine(root,"example.zip");
   using(var z=ZipFile.Open(sample,ZipArchiveMode.Create)){
    Write(z,"Example/pack.mcmeta",new byte[0]);Write(z,"Example/notes.txt",new byte[]{1,2});
    Write(z,"Example/"+TextureRoot+key+".png",Png(anim));
    Write(z,"Example/"+TextureRoot+key+".png.mcmeta",System.Text.Encoding.UTF8.GetBytes(anim.meta));
   }
   await Task.Run(()=>ReadPackZip(sample,dest));
   var imported=new Studio(host,version,packId);
   using(var z=new ZipArchive(new MemoryStream(imported.PackBytes()),ZipArchiveMode.Read))
    Must(imported.pic.h==32&&z.GetEntry("notes.txt")!=null&&z.GetEntry(TextureRoot+key+".png.mcmeta")!=null,"ZIP import and re-export with extra files");
   Must(!SafeEntry("../bad")&&!SafeEntry("C:/bad"),"Unsafe archive paths rejected");
   OpenPack(packId);await Task.Delay(180);Must(host.studio.folder==dest,"Switch packs");
   host.studio.CreatePack(true);await Task.Delay(180);Must(host.studio.folder!=dest&&host.studio.pic.h==32,"Duplicate pack independently");
   host.studio.OpenPack("");await Task.Delay(200);Must(host.studio.folder==Shelf,"Original draft retained");
   foreach(string ver in new[]{"1.7.10","1.21.11"}){
    var other=new Studio(host,ver);other.key=other.VersionPath("item/diamond");other.pic=Sample();other.Schedule(true);
    using(var zip=new ZipArchive(new MemoryStream(other.PackBytes()),ZipArchiveMode.Read)){
     var meta=new StreamReader(zip.GetEntry("pack.mcmeta").Open()).ReadToEnd();
     Must(meta.Contains(ver=="1.21.11"?"min_format":"pack_format")&&zip.GetEntry("assets/minecraft/textures/"+(ver=="1.7.10"?"items":"item")+"/diamond.png")!=null,"Texture path and pack metadata "+ver);
    }
   }
  }
 }
}
