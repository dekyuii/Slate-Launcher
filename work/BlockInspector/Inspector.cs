using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Interop;
using System.Threading.Tasks;
using System.Collections.Generic;

partial class Slate {
 static readonly bool BlockTest=Environment.GetEnvironmentVariable("SLATE_BLOCK_TEST")=="yes";
 sealed partial class Studio {
  static readonly string[] BlockNames={"Diamond ore","Stone","Oak planks","Oak stairs","Bricks","Oak trapdoor","Glass","Red stained glass"};
  static readonly string[] BlockKeys={"diamond_ore","stone","oak_planks","oak_planks","bricks","oak_trapdoor","glass","red_stained_glass"};
  Inspection inspection;
  void BlockOpen(){
   if(live!=null){CloseScene();return;}
   if(version!="1.21.6"){host.NoticeDialog("Block inspection requires Java Edition 1.21.6.");return;}
   if(expanded)ExpandBrowser(false);
   if(!entries.ContainsKey("block/diamond_ore")){host.NoticeDialog("Let the 1.21.6 texture library finish loading, then reopen the inspector.");return;}
   int which=Array.FindIndex(BlockKeys,k=>"block/"+k==key);
   if(which<0){which=0;Select("block/diamond_ore");}
   live=new SceneData();splitScene=true;
   inspection=new Inspection(this,which);
   SizeStudio();inspection.Run();
  }
  void BlockStop(){
   var old=inspection;inspection=null;if(old!=null)old.Stop();
  }
  sealed class Inspection{
   [DllImport("interop.dll")] static extern int setup(ref IntPtr handle,out IntPtr surface);
   [DllImport("interop.dll")] static extern int consume();
   [DllImport("interop.dll")] static extern void cleanup();
   [DllImport("interop.dll")] static extern int sample([Out] uint[] pixels);
   static readonly System.Threading.SemaphoreSlim gate=new System.Threading.SemaphoreSlim(1,1);
   readonly Studio s;readonly Slate host;
   readonly D3DImage image=new D3DImage();
   readonly Grid view;readonly TextBlock status,message;
   readonly DockPanel toolbar;
   Process child;Stream pipe,response;
   volatile bool stopped,ready;bool inflight,dirty=true,paint=true,stand,spin;
   int index,sky=15,lamp;
   float y=.65f,x=.48f,zoom=2.85f,px,py,ty=.65f,tx=.48f,tz=2.85f,tpx,tpy;
   Point last;bool pan;
   long previous,editAt;
   string failure="";
   readonly Stopwatch clock=Stopwatch.StartNew();
   readonly List<double> frames=new List<double>(),latencies=new List<double>(),render=new List<double>(),sharing=new List<double>();
   int step;long lastFrame;int[] restored;
   readonly TaskCompletionSource<bool> done=new TaskCompletionSource<bool>();
   static void Check(int h){if(h!=0)throw new Exception("Direct3D "+h.ToString("X"));}
   public Inspection(Studio owner,int start){
    s=owner;host=s.host;index=start;
    var box=new DockPanel();s.sceneCard.Child=box;
    toolbar=Put(box,new DockPanel{Height=32,Margin=new Thickness(9,8,8,5)},Dock.Top);
    var footer=Put(box,new DockPanel{Margin=new Thickness(11,6,8,8),Height=32},Dock.Bottom);
    Put(footer,s.Tool("restore","Reset view",Reset),Dock.Right);
    Put(footer,s.Tool("plus","Zoom in",()=>Zoom(.88f)),Dock.Right);
    Put(footer,s.Tool("minus","Zoom out",()=>Zoom(1.14f)),Dock.Right);
    status=Put(footer,Word("Starting renderer…",Muted,12));
    view=Put(box,new Grid{Background=B("Canvas"),ClipToBounds=true,Margin=new Thickness(7,0,7,0),Cursor=Cursors.Hand,Focusable=true});
    RoundPicker(view,8);
    var display=Put(view,new Border{Background=new ImageBrush(image){Stretch=Stretch.UniformToFill,AlignmentX=AlignmentX.Center,AlignmentY=AlignmentY.Center}});
    RenderOptions.SetBitmapScalingMode(display,BitmapScalingMode.HighQuality);
    message=Put(view,Word("Preparing Minecraft 1.21.6…",Muted,13));
    message.HorizontalAlignment=HorizontalAlignment.Center;
    message.VerticalAlignment=VerticalAlignment.Center;message.TextWrapping=TextWrapping.Wrap;message.Margin=new Thickness(16);
    view.MouseDown+=(o,e)=>{if(e.ChangedButton==MouseButton.Left||e.ChangedButton==MouseButton.Right||e.ChangedButton==MouseButton.Middle){
      last=e.GetPosition(view);view.Focus();view.CaptureMouse();pan=e.ChangedButton!=MouseButton.Left||Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
      if(spin){spin=false;Tools();}e.Handled=true;}};
    view.MouseMove+=(o,e)=>{
     if(!view.IsMouseCaptured)return;
     var next=e.GetPosition(view);var d=next-last;last=next;
     if(pan){var scale=.728*zoom/Math.Max(1,view.ActualHeight);tpx=Clamp(tpx+d.X*scale,-3,3);tpy=Clamp(tpy-d.Y*scale,-3,3);}
     else{ty+=(float)d.X*.009f;tx=Clamp(tx+d.Y*.009,-1.56,1.56);}
    };
    view.MouseUp+=(o,e)=>{view.ReleaseMouseCapture();e.Handled=true;};
    view.MouseWheel+=(o,e)=>{Zoom((float)Math.Pow(.88,e.Delta/120.0));e.Handled=true;};
    view.SizeChanged+=(o,e)=>dirty=true;
    view.IsVisibleChanged+=(o,e)=>dirty=true;
    image.IsFrontBufferAvailableChanged+=(o,e)=>dirty=true;
    Tools();host.Closed+=OnClose;
   }
   static float Clamp(double v,double lo,double hi){return (float)Math.Max(lo,Math.Min(hi,v));}
   void Zoom(float k){tz=Clamp(tz*k,1.18,10);}
   void Reset(){tx=.48f;ty=.65f;tpx=tpy=0;tz=stand?5.4f:2.85f;spin=false;Tools();}
   void Tools(){
    toolbar.Children.Clear();
    Put(toolbar,s.Tool("x","Close inspector",s.CloseScene),Dock.Right);
    Button lighting=null;
    lighting=Put(toolbar,s.Tool("sunlight","Sky and block light",()=>{
      host.Popup(lighting,new[]{
       ActPair("Sky light · "+sky,()=>host.Popup(lighting,Enumerable.Range(0,16).Reverse().Select(i=>ActPair(i.ToString(),()=>{sky=i;dirty=true;})))),
       ActPair("Block light · "+lamp,()=>host.Popup(lighting,Enumerable.Range(0,16).Select(i=>ActPair(i.ToString(),()=>{lamp=i;dirty=true;})))),
       ActPair("Daylight",()=>{sky=15;lamp=0;dirty=true;}),
       ActPair("Torchlight",()=>{sky=0;lamp=13;dirty=true;})});
    }),Dock.Right);
    Put(toolbar,s.Tool("layers","Stone base · inspect ambient occlusion",()=>{stand=!stand;Reset();dirty=true;},stand),Dock.Right);
    Put(toolbar,s.Tool("rotate-right","Auto orbit",()=>{spin=!spin;Tools();},spin),Dock.Right);
    Put(toolbar,host.PickButton(BlockNames[index],"box",156,b=>host.Popup(b,BlockNames.Select((n,i)=>ActPair(n,()=>Choose(i))))),Dock.Left);
   }
   void Choose(int i){
    index=i;s.Select("block/"+BlockKeys[i]);Change();Tools();
   }
   public void Change(){
    if(stopped)return;
    if("block/"+BlockKeys[index]!=s.key){
     int i=Array.FindIndex(BlockKeys,k=>"block/"+k==s.key);
     if(i>=0){index=i;Tools();}
    }
    dirty=paint=true;editAt=clock.ElapsedTicks;
   }
   void OnClose(object o,EventArgs e){Stop();}
   void Fail(string msg){
    if(stopped)return;
    status.Text="Renderer unavailable";message.Visibility=Visibility.Visible;
    message.Text=msg;message.ToolTip=failure;
    if(BlockTest){File.WriteAllText("block-failure.txt",msg+"\n"+failure);host.Close();}
   }
   public async void Run(){
    await gate.WaitAsync();
    bool allocated=false;
    try{
     if(stopped)return;
     var dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"blocks");
     var paths=File.ReadAllLines(Path.Combine(dir,"runtime.txt"));
     IntPtr handle=IntPtr.Zero,surface;allocated=true;Check(setup(ref handle,out surface));
     image.Lock();try{image.SetBackBuffer(D3DResourceType.IDirect3DSurface9,surface);}finally{image.Unlock();}
     string args="-Xms96m -Xmx640m -XX:+UseG1GC -cp \""+dir+";"+paths[1]+"/*;"+paths[2]+"\" lab.Probe "+handle.ToInt64()+" \""+Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"interop.dll")+"\"";
     if(BlockTest)args+=" test \""+Environment.CurrentDirectory+"\"";var psi=new ProcessStartInfo(paths[0],args){UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardInput=true,RedirectStandardError=true,CreateNoWindow=true,WorkingDirectory=dir};
     child=new Process{StartInfo=psi};
     child.ErrorDataReceived+=(o,e)=>{if(e.Data!=null){var t=failure+e.Data+"\n";failure=t.Length>4096?t.Substring(t.Length-4096):t;}};
     child.Start();child.BeginErrorReadLine();pipe=child.StandardInput.BaseStream;response=child.StandardOutput.BaseStream;
     var init=Task.Run(()=>response.ReadByte());
     if(await Task.WhenAny(init,Task.Delay(60000))!=init||await init!=1)throw new IOException("Could not start the block renderer. Check the runtime paths and graphics driver.");
     if(stopped)return;
     ready=true;previous=clock.ElapsedTicks;if(BlockTest)CompositionTarget.Rendering+=Presented;
     new System.Threading.Thread(Pace){IsBackground=true,Name="Slate frame clock"}.Start();
     await done.Task;
    }catch(Exception ex){Fail(ex.Message);}
    finally{
     CompositionTarget.Rendering-=Presented;ready=false;
     if(child!=null){
      try{if(pipe!=null)pipe.Close();var p=child;if(!p.WaitForExit(200))p.Kill();}catch{}
      child.Dispose();child=null;
     }
     if(allocated){
      image.Lock();try{image.SetBackBuffer(D3DResourceType.IDirect3DSurface9,IntPtr.Zero);}finally{image.Unlock();}
      cleanup();
     }
     gate.Release();
    }
   }
   public void Stop(){
    if(stopped)return;stopped=true;
    host.Closed-=OnClose;CompositionTarget.Rendering-=Presented;
    if(child!=null&&!ready)try{child.Kill();}catch{}
    done.TrySetResult(true);
   }
   static float Ease(ref float v,float target,float k){
    if(Math.Abs(v-target)<.00015f)v=target;else v+=(target-v)*k;
    return v;
   }
   double Ms(long ticks){return ticks*1000.0/Stopwatch.Frequency;}
   [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern IntPtr CreateWaitableTimerExW(IntPtr attr,string name,uint flags,uint access);
   [DllImport("kernel32.dll")]static extern bool SetWaitableTimer(IntPtr timer,ref long time,int period,IntPtr callback,IntPtr argument,bool resume);
   [DllImport("kernel32.dll")]static extern int WaitForSingleObject(IntPtr handle,uint millis);
   [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr handle);
   int queued;volatile bool idle;
   void Pace(){
    IntPtr timer=CreateWaitableTimerExW(IntPtr.Zero,null,2,0x1f0003);
    try{
     double deadline=Ms(clock.ElapsedTicks);
     while(!stopped&&ready){
      double ms=Ms(clock.ElapsedTicks);
      long due=-(long)((deadline-ms)*10000);
      if(due<0){
       if(timer!=IntPtr.Zero&&SetWaitableTimer(timer,ref due,0,IntPtr.Zero,IntPtr.Zero,false))WaitForSingleObject(timer,200);
       else System.Threading.Thread.Sleep((int)(-due/10000));
      }
      if(stopped||!ready||host.Dispatcher.HasShutdownStarted)return;
      deadline=(ms>deadline+18?ms:deadline)+(idle?100:1000.0/60);
      if(System.Threading.Interlocked.Exchange(ref queued,1)==0){
       host.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Render,new Action(()=>{
        System.Threading.Interlocked.Exchange(ref queued,0);Tick();
       }));
      }
     }
    }finally{if(timer!=IntPtr.Zero)CloseHandle(timer);}
   }
   void Presented(object sender,EventArgs e){
    if(nextEdit!=0){if(step>131)display.Add(Ms(clock.ElapsedTicks-nextEdit));nextEdit=0;}
   }
   void Tick(){
    if(stopped||!ready||inflight)return;
    var win=Window.GetWindow(view);
    idle=!view.IsVisible||!image.IsFrontBufferAvailable||win==null||win.WindowState==WindowState.Minimized;
    if(idle)return;
    long now=clock.ElapsedTicks;
    double dt=Math.Min(.05,Ms(now-previous)*.001);
    previous=now;
    if(BlockTest){try{if(!Exercise())return;}catch(Exception ex){Fail(ex.ToString());return;}}
    if(spin)ty+=(float)dt*.52f;
    if(!dirty&&y==ty&&x==tx&&zoom==tz&&px==tpx&&py==tpy)return;
    float k=host.Motion?(float)(1-Math.Exp(-23*dt)):1;
    Ease(ref y,ty,k);Ease(ref x,tx,k);Ease(ref zoom,tz,k);Ease(ref px,tpx,k);Ease(ref py,tpy,k);
    dirty=false;
    int dim=s.pic.w;
    if("block/"+BlockKeys[index]!=s.key||s.pic.h!=dim||dim<16||dim>512||(dim&(dim-1))!=0||!string.IsNullOrEmpty(s.pic.meta)){
     message.Text="Choose a supported static block above · 16–512 px";message.Visibility=Visibility.Visible;
     status.Text="Outside inspection set";return;
    }
    var pixels=paint?s.composite:null;
    long changed=editAt;paint=false;
    float scale=(float)Math.Max(1,view.ActualHeight/Math.Max(1,view.ActualWidth));
    Frame(index,dim,pixels,y,x,zoom*scale,px,py,stand,sky,lamp,changed);
   }
   static void Number(Stream stream,float v){
    var bytes=BitConverter.GetBytes(v);Array.Reverse(bytes);stream.Write(bytes,0,4);
   }
   async void Frame(int i,int n,int[] data,float a,float b,float r,float dx,float dy,bool floor,int sun,int light,long changed){
    inflight=true;
    try{
     var timings=await Task.Run(()=>{
      using(var bytes=new MemoryStream()){
       bytes.WriteByte((byte)i);bytes.WriteByte((byte)(n>>8));bytes.WriteByte((byte)n);bytes.WriteByte((byte)((data==null?0:1)+(floor?2:0)));
       bytes.WriteByte((byte)sun);bytes.WriteByte((byte)light);
       foreach(float value in new[]{a,b,r,dx,dy})Number(bytes,value);
       if(data!=null){
        byte[] buf=new byte[data.Length*4];Buffer.BlockCopy(data,0,buf,0,buf.Length);
        for(int p=0;p<buf.Length;p+=4)Array.Reverse(buf,p,4);bytes.Write(buf,0,buf.Length);
       }
       bytes.WriteTo(pipe);pipe.Flush();
      }
      var ack=new byte[16];
      for(int p=0;p<16;){int got=response.Read(ack,p,16-p);if(got==0)throw new EndOfStreamException("Minecraft renderer stopped.");p+=got;}
      Array.Reverse(ack);
      return new[]{BitConverter.ToInt64(ack,8),BitConverter.ToInt64(ack,0)};
     });
     if(stopped)return;
     image.Lock();
     try{Check(consume());image.AddDirtyRect(new Int32Rect(0,0,960,540));}
     finally{image.Unlock();}
     message.Visibility=Visibility.Collapsed;
     status.Text=(i==7?"Translucent":i==5||i==6?"Cutout":"Opaque")+"   ·   Sky "+sun+"   ·   Block "+light;
     status.ToolTip="Drag to orbit · Shift + drag to pan · Scroll to zoom";
     if(BlockTest)Measure(changed,timings);
    }catch(Exception ex){if(!stopped)Fail(ex.Message);done.TrySetResult(true);}
    finally{inflight=false;}
   }
   long nextEdit;
   readonly List<double> display=new List<double>();
   string memory="";
   uint[] reference;
   void Shot(string filename){
    var rgb=new uint[960*540];Check(sample(rgb));
    var raw=File.ReadAllBytes("direct-"+(step-1)+".raw");
    int different=0;
    for(int j=0;j<rgb.Length;j++)if((rgb[j]&0xffffff)!=(BitConverter.ToUInt32(raw,j*4)&0xffffff))different++;
    File.AppendAllText("accuracy.txt",filename+" mismatches "+different+" / "+rgb.Length+"\n");
    if(different>0)throw new InvalidDataException("Native frame mismatch");
    if(filename=="baseline")reference=rgb;
    else if(reference!=null){
     int changed=0;
     for(int j=0;j<rgb.Length;j++)if(rgb[j]!=reference[j])changed++;
     File.AppendAllText("accuracy.txt",filename+" changed vs baseline "+changed+"\n");
     if((filename=="restored")!=(changed==0))throw new InvalidDataException("Unexpected difference "+filename);
    }
    var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();
    encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(System.Windows.Media.Imaging.BitmapSource.Create(960,540,96,96,PixelFormats.Bgr32,null,rgb,3840)));
    using(var f=File.Create(filename+".png"))encoder.Save(f);
   }
   bool Exercise(){
    if(step==0){s.Select("block/diamond_ore");restored=(int[])s.pic.Layer.px.Clone();step++;return true;}
    
    if(step<11){
     if(step==1){Shot("diamond");host.LaunchShot(host,"inspector");}
     if(step==9)host.LaunchShot(host,"glass");if(step>=2)Shot("material"+(step-2));
     if(step<9)Choose(step-1);
     if(step==9){Choose(0);stand=true;zoom=tz=5.4f;}
     if(step==10){stand=false;zoom=tz=2.85f;}
     dirty=true;step++;return true;
    }
    if(step>=11&&step<=15){
     if(step==11){Shot("baseline");s.pic.Layer.px[136]=unchecked((int)0xffff0099);s.Render();}
     if(step==12){Shot("painted");host.LaunchShot(host,"live-edit");s.pic.Layer.px[136]=restored[136];s.Render();}
     if(step==13){Shot("restored");sky=0;lamp=12;}
     if(step==14){Shot("torch");sky=15;lamp=0;tpx=px=.18f;tpy=py=-.1f;zoom=tz=3.8f;ty=y=.4f;}
     if(step==15){Shot("camera");Reset();}
     dirty=true;step++;return true;
    }
    if(step>1330){
     var report="Frame interval, native draw + edit, GPU handoff, edit to WPF submit, edit to next WPF rendering callback. Median / p95 / p99.\nSamples "+frames.Count+" · "+(frames.Count*1000/frames.Sum()).ToString("F2")+" FPS · "+frames.Count(dt=>dt>20)+" over 20ms\n";
     foreach(var row in new[]{frames,render,sharing,latencies,display}){
      row.Sort();report+=string.Format("{0:F3} / {1:F3} / {2:F3} ms\n",row[row.Count/2],row[row.Count*95/100],row[row.Count*99/100]);
     }
     File.WriteAllText("block-results.txt",report+memory);
     s.pic.Layer.px=restored;s.Render();host.Close();return false;
    }
    if(step==130||step==730||step==1330){
     child.Refresh();memory+="Step "+step+" JVM "+child.WorkingSet64+" WPF "+Process.GetCurrentProcess().WorkingSet64+"\n";
    }
    step++;ty+=.016f;long t=clock.ElapsedTicks;
    s.pic.Layer.px[(step*11)%256]=unchecked((int)(0xff0099ff|((uint)(step%256)<<16)));s.Render();editAt=t;
    return true;
   }
   void Measure(long changed,long[] times){
    var now=clock.ElapsedTicks;
    if(step>131){frames.Add(Ms(now-lastFrame));render.Add(times[0]*.000001);sharing.Add(times[1]*.000001);latencies.Add(Ms(now-changed));nextEdit=changed;}
    lastFrame=now;
   }
  }
 }
}


