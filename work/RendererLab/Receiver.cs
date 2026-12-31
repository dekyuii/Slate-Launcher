using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Threading.Tasks;

class Receiver {
 [DllImport("interop.dll")] static extern int setup(ref IntPtr handle,out IntPtr surface);
 [DllImport("interop.dll")] static extern int consume();
 [DllImport("interop.dll")] static extern int sample([Out] uint[] pixels);
 [DllImport("interop.dll")] static extern void cleanup();
 static void Check(int r){if(r!=0)throw new Exception("D3D "+r.ToString("X"));}
 static void Validate(int frame){
  var p=new uint[960*540];Check(sample(p));
  uint[] color={0xffff0000,0xff00ff00,0xff0000ff,0xff000000};
  int errors=0;
  for(int y=0;y<540;y++)for(int x=0;x<960;x++){
   uint expected=x==10&&y==10?0xff002a71|((uint)(frame&255)<<16):color[2*(y/270)+x/480];
   if(p[960*y+x]!=expected)errors++;
  }
  if(errors>0)throw new Exception("Pixel mismatches "+errors+" first "+p[0].ToString("X")+" changed "+p[9610].ToString("X"));
 }
 static async Task Run(string java,D3DImage image){
  IntPtr id=IntPtr.Zero,surface;
  Check(setup(ref id,out surface));
  image.Lock();image.SetBackBuffer(D3DResourceType.IDirect3DSurface9,surface);image.Unlock();
  var psi=new ProcessStartInfo(java,@"-cp "".;lib/*;"+Environment.GetEnvironmentVariable("SLATE_CLIENT")+@""" lab.Probe "+id.ToInt64()){
   RedirectStandardInput=true,RedirectStandardOutput=true,UseShellExecute=false,CreateNoWindow=true};
  using(var p=Process.Start(psi)){
   try{
    var t=new double[400];int validated=0;
    for(int i=-80;i<400;i++){
     long start=Stopwatch.GetTimestamp();
     p.StandardInput.WriteLine(i);
     string msg=await p.StandardOutput.ReadLineAsync();
     if(msg!=i.ToString())throw new Exception("Producer response "+msg);
     image.Lock();
     try{Check(consume());image.AddDirtyRect(new Int32Rect(0,0,960,540));}
     finally{image.Unlock();}
     if(i>=0)t[i]=(Stopwatch.GetTimestamp()-start)*1000.0/Stopwatch.Frequency;
     if(i%50==0||i==399){Validate(i);validated++;}
    }
    Array.Sort(t);
    Console.WriteLine("WPF front buffer {0}, {1} frames fully checked, transport median {2:F3} p95 {3:F3} p99 {4:F3} ms",image.IsFrontBufferAvailable,validated,t[199],t[379],t[395]);
   }finally{
    p.StandardInput.Close();p.WaitForExit(3000);
    image.Lock();image.SetBackBuffer(D3DResourceType.IDirect3DSurface9,IntPtr.Zero);image.Unlock();
    cleanup();
   }
  }
 }
 [STAThread] static int Main(string[] args){
  var app=new Application();var image=new D3DImage();
  var win=new Window{WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=Brushes.Transparent,ShowActivated=false,ShowInTaskbar=false,Width=960,Height=540,Left=-6000,Top=-6000,Content=new Image{Source=image}};
  win.Loaded+=async (s,e)=>{try{await Run(args[0],image);app.Shutdown(0);}catch(Exception ex){Console.WriteLine(ex);app.Shutdown(1);}};
  return app.Run(win);
 }
}


