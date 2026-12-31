using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
partial class Slate {
 // Original pixel panorama, drawn once in a small buffer then scaled by whole texels.
 static ImageBrush dusk;
 static ImageBrush Horizon(){
  if(dusk!=null)return dusk;
  const int w=512,h=134;
  var p=new int[w*h];var r=new Random(1408);
  Func<int,int,double,int> mix=(a,b,t)=>{
   t=Math.Max(0,Math.Min(1,t));int value=0;
   for(int k=0;k<24;k+=8)value|=(int)(((a>>k)&255)*(1-t)+((b>>k)&255)*t)<<k;
   return value;
  };
  Action<int,int,int,int,int> rect=(x,y,dx,dy,c)=>{
   for(int j=Math.Max(0,y);j<Math.Min(h,y+dy);j++)for(int i=Math.Max(0,x);i<Math.Min(w,x+dx);i++)p[j*w+i]=c;
  };
  for(int y=0;y<h;y++)for(int x=0;x<w;x++){
   int sky=y<45?mix(0x292158,0xc277af,y/45.0):mix(0xc277af,0xffad7e,(y-45)/30.0);
   double dist=Math.Sqrt((x-350)*(x-350)*.25+(y-56)*(y-56));
   p[y*w+x]=mix(sky,0xffcc82,Math.Pow(Math.Max(0,1-dist/69),1.8));
  }
  for(int i=0;i<114;i++){var x=r.Next(w);var y=r.Next(33);rect(x,y,1,1,mix(p[y*w+x],0xfff2da,r.NextDouble()));}
  for(int i=0;i<18;i++){
   int x=r.Next(130,w),y=r.Next(13,54);
   for(int j=0;j<8;j++){
    int a=x+r.Next(-26,27),b=y+r.Next(-3,4);
    rect(a,b,r.Next(9,40),r.Next(1,4),mix(p[b*w+Math.Min(a,w-1)],j<4?0xffaba8:0x965d9f,.39));
   }
  }
  rect(337,39,25,25,0xffefb0);rect(337,58,25,6,0xffdb99);
  Action<int,int,int,int> fir=(x,y,n,c)=>{
   rect(x,y-n,Math.Max(1,n/14),n,c);
   for(int i=2;i<n*.84;i++){
    int a=(int)(i*.18+(i%(n/5+1))*.34);
    rect(x-a,y-n+i,a*2+1,1,c);
   }
  };
  for(int z=0;z<4;z++){
   int baseColor=new[]{0xb66387,0x844e88,0x503d76,0x30295b}[z];
   for(int x=0;x<w;x+=2){
    double rise=Math.Min(1,Math.Abs(x-349.0)/110);
    int y=(int)(70+z*6-rise*(22+10*Math.Sin(x*.054+z*3)+6*Math.Cos(x*.123+z))+r.Next(3));
    rect(x,y,2,101,mix(baseColor,0xf09c9d,Math.Max(0,(y-64)*.008)));
    if(z>=2&&r.Next(2)==0)fir(x,y+2,r.Next(4,6+z*2),baseColor);
   }
  }
  for(int y=86;y<h;y++){
   int shift=r.Next(-4,5);
   for(int x=0;x<w;x++){
    int a=mix(p[(171-y)*w+Math.Min(511,Math.Max(0,x+shift))],0x68529a,.53);
    p[y*w+x]=mix(a,0xf58c96,Math.Max(0,1-Math.Abs(x-349.0)/64)*.8);
   }
   for(int i=0;i<8;i++)rect(350+r.Next(-26,25),y,r.Next(1,12),1,i<2?0xffd590:0xcf7896);
  }
  for(int z=0;z<2;z++)for(int x=0;x<w;x+=3){
   int c=z==0?0x27234b:0x14132a;
   int y=(int)(111+z*21-Math.Min(52,Math.Abs(x-354)*.34)+Math.Sin(x*.06)*6+r.Next(4));
   rect(x,y,3,h,c);
   if(r.Next(3)==0&&(x<300||x>402))fir(x,y+3,r.Next(10,30),c);
  }
  fir(462,111,81,0x14132a);fir(493,103,58,0x14132a);fir(241,101,48,0x232044);
  for(int y=0;y<h;y++)for(int x=0;x<w;x++){
   double t=Math.Max(.04,Math.Min(1,(322-x)/205.0));
   p[y*w+x]=mix(p[y*w+x],0x10101c,t*.88+.08*y/h);
  }
  var bmp=BitmapSource.Create(w,h,96,96,PixelFormats.Bgr32,null,p,w*4);bmp.Freeze();
  dusk=new ImageBrush(bmp){Stretch=Stretch.Fill};dusk.Freeze();return dusk;
 }
}
