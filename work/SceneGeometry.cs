using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Media3D;

partial class Slate {
 sealed partial class Studio {
  // Each batch shares a texture. Geometry is retained while the paint layers change.
  sealed partial class Blocks {
   public readonly Dictionary<string,MeshGeometry3D> batches=new Dictionary<string,MeshGeometry3D>();
   public readonly Dictionary<int,int> floor=new Dictionary<int,int>();
   public readonly HashSet<int> blocked=new HashSet<int>();
   public static int Cell(int x,int z){return x*128+z;}
   public int Height(int x,int z){int n;return floor.TryGetValue(Cell(x,z),out n)?n:0;}
   public void Quad(string name,Point3D origin,Vector3D right,Vector3D up,double u=0,double v=0,double endU=1,double endV=1){
    MeshGeometry3D m;
    if(!batches.TryGetValue(name,out m))batches[name]=m=new MeshGeometry3D();
    int i=m.Positions.Count;
    m.Positions.Add(origin);m.Positions.Add(origin+right);m.Positions.Add(origin+right+up);m.Positions.Add(origin+up);
    m.TextureCoordinates.Add(new Point(u,endV));m.TextureCoordinates.Add(new Point(endU,endV));
    m.TextureCoordinates.Add(new Point(endU,v));m.TextureCoordinates.Add(new Point(u,v));
    m.TriangleIndices.Add(i);m.TriangleIndices.Add(i+1);m.TriangleIndices.Add(i+2);
    m.TriangleIndices.Add(i);m.TriangleIndices.Add(i+2);m.TriangleIndices.Add(i+3);
   }
   public void Box3(string tile,double x,double y,double z,double w=1,double h=1,double d=1,string cap=null,bool bottom=true){
    if(w==1&&d==1&&h>=1)Occupy(tile,(int)x,(int)y,(int)z);
    x-=w/2;z-=d/2;
    var a=new Vector3D(w,0,0);var b=new Vector3D(0,h,0);var c=new Vector3D(0,0,d);
    Quad(tile,new Point3D(x,y,z+d),a,b);
    Quad(tile,new Point3D(x+w,y,z),-a,b);
    Quad(tile,new Point3D(x+w,y,z+d),-c,b);
    Quad(tile,new Point3D(x,y,z),c,b);
    Quad(cap??tile,new Point3D(x,y+h,z+d),a,-c);
    if(bottom)Quad(cap??tile,new Point3D(x,y,z),a,c);
   }
   public void Seal(){foreach(var mesh in batches.Values)mesh.Freeze();}
   public static Blocks Model(bool block,int[] pixels,int width,int height){
    var model=new Blocks();
    if(block)model.Box3("@",0,.22,0,1.35,1.35,1.35);
    else {
     // Keep the original pixels on both broad faces. Extrude only the silhouette.
     int w=Math.Min(width,96),h=Math.Min(height,96);
     double dx=1.72*width/Math.Max(width,height)/w,dy=1.72*height/Math.Max(width,height)/h;
     double left=-w*dx/2,top=.98+h*dy/2;
     var depth=new Vector3D(0,0,.115);
     var mask=new bool[w+2,h+2];
     for(int j=0;j<h;j++)for(int i=0;i<w;i++)
      mask[i+1,j+1]=((uint)pixels[(j*height/h)*width+i*width/w]>>24)>4;
     for(int j=0;j<h;j++){
      double y=top-(j+1)*dy,v=(double)j/h,v2=(j+1.0)/h;
      var vertical=new Vector3D(0,dy,0);
      int start=0;
      for(int i=0;i<w;i++){
       if(!mask[i+1,j+1])continue;
       double x=left+i*dx,u=(double)i/w,u2=(i+1.0)/w;
       var across=new Vector3D(dx,0,0);
       if(!mask[i,j+1]){start=i;model.Quad("@",new Point3D(x,y,-.0575),depth,vertical,u,v,u2,v2);}
       if(!mask[i+2,j+1]){
        model.Quad("@",new Point3D(x+dx,y,.0575),-depth,vertical,u,v,u2,v2);
        var run=new Vector3D(dx*(i-start+1),0,0);
        model.Quad("@",new Point3D(left+start*dx,y,.0575),run,vertical,(double)start/w,v,u2,v2);
        model.Quad("@",new Point3D(x+dx,y,-.0575),-run,vertical,u2,v,(double)start/w,v2);
       }
       if(!mask[i+1,j])model.Quad("@",new Point3D(x,y+dy,.0575),across,-depth,u,v,u2,v2);
       if(!mask[i+1,j+2])model.Quad("@",new Point3D(x,y,-.0575),across,depth,u,v,u2,v2);
      }
     }
    }
    return model;
   }
   void Tree(int x,int y,int z,bool pine,int height){
    string trunk=pine?"spruce_log":"oak_log",leaf=pine?"spruce_leaves":"oak_leaves";
    blocked.Add(Cell(x,z));
    for(int i=0;i<height;i++)Box3(trunk,x,y+i,z,1,1,1,trunk+"_top",false);
    for(int n=0;n<(pine?5:3);n++){
     int r=pine?new[]{2,1,2,1,0}[n]:n==2?1:2;
     for(int a=-r;a<=r;a++)for(int b=-r;b<=r;b++){
      if((r>0&&Math.Abs(a)+Math.Abs(b)>r*2-1)||(a==0&&b==0&&n<2))continue;
      Box3(leaf,x+a,y+height-2+n,z+b);
      if(pine&&n>=3)Box3("snow",x+a,y+height-1+n,z+b,1,.12,1,null,false);
     }
    }
   }
   void Cabin(int x,int z){
    for(int a=-3;a<=3;a++)for(int b=-2;b<=2;b++){
     Box3("cobblestone",x+a,-1,z+b);
     if(Math.Abs(a)<3&&Math.Abs(b)<2)continue;
     if(b==2&&a==0){Box3("oak_planks",x,2,z+b);continue;}
     blocked.Add(Cell(x+a,z+b));
     for(int i=0;i<3;i++)Box3(Math.Abs(a)==3&&Math.Abs(b)==2?"oak_log":i==1&&Math.Abs(a)==2?"glowstone":"oak_planks",x+a,i,z+b);
    }
    for(int a=-4;a<=4;a++)for(int b=-3;b<=3;b++){
     Box3("spruce_planks",x+a,5-Math.Abs(b),z+b);
     if(Math.Abs(a)==3)for(int n=3;n<5-Math.Abs(b);n++)Box3("oak_planks",x+a,n,z+b);
    }
    for(int i=0;i<4;i++)Box3("cobblestone",x+2,3+i,z);
   }
   public static Blocks Landscape(string scene){
    var m=new Blocks();
    bool frost=scene=="Snow",desert=scene=="Desert",cave=scene=="Caves",hell=scene=="Nether",end=scene=="End",gallery=scene=="Showcase"||scene=="PvP";
    bool green=!hell&&!end&&!desert&&!cave&&!gallery;
    string ground=hell?"netherrack":end?"end_stone":desert?"sand":frost?"snow":cave?"stone":gallery?"polished_andesite":"grass_block_top";
    string wall=green?(frost?"snow":"grass_block_side"):ground;
    const int radius=19;
    var rng=new Random(972);
    for(int z=-radius;z<=radius;z++)for(int x=-radius;x<=radius;x++){
     double r=Math.Sqrt(x*x+z*z);
     int y=(int)(Math.Max(0,r-6)*(.26+.14*Math.Cos(x*.49)+.15*Math.Sin(z*.5)));
     if(gallery)y=0;
     if(green&&Math.Abs(x+8)<6&&Math.Abs(z+10)<5)y=0;
     if(green&&Math.Abs(x)<6&&z<0)y=Math.Min(y,Math.Max(0,(-z-7)/4));
     if(green&&Math.Abs(x-7-Math.Sin(z*.39)*2)<1.8)y=-1;
     m.floor[Cell(x,z)]=y;
    }
    for(int z=-radius;z<=radius;z++)for(int x=-radius;x<=radius;x++){
     int y=m.Height(x,z);
     double r=Math.Sqrt(x*x+z*z);
     string tile=ground;
     if(green&&y<0)tile=frost?"ice":"water_still";
     else if(green&&!frost&&(Math.Abs(x+1.65*Math.Sin(z*.42))<1.5||r<2))tile=rng.Next(6)==0?"coarse_dirt":"dirt_path_top";
     else if(cave&&rng.Next(12)==0)tile=rng.Next(2)==0?"coal_ore":"iron_ore";
     else if(hell&&rng.Next(17)==0)tile="magma";
     else if(gallery&&(x+z)%2==0)tile="stone_bricks";
     m.Quad(tile,new Point3D(x-.5,y,z+.5),new Vector3D(1,0,0),new Vector3D(0,0,-1));
     for(int side=0;side<4;side++){
      int a=side==0?1:side==1?-1:0,b=side==2?1:side==3?-1:0;
      for(int h=y-1;h>=m.Height(x+a,z+b);h--)
       m.Quad(h==y-1?wall:green?"dirt":ground,new Point3D(x+(a-b)*.5,h,z+(b+a)*.5),new Vector3D(b,0,-a),new Vector3D(0,1,0));
     }
     if(cave||hell){
      int ceiling=8+(int)(1.7*Math.Sin(.4*x)+1.3*Math.Cos(.63*z));
      m.Box3(rng.Next(19)==0?"glowstone":ground,x,ceiling,z,1,2,1);
     }
     if(r<4||y<0||r>18||gallery)continue;
     if(green){
      if(Math.Abs(x+8)<6&&Math.Abs(z+10)<5)continue;
      if(Math.Abs(x)>2&&rng.Next(scene=="Forest"?18:46)==0)m.Tree(x,y,z,frost,rng.Next(4,6));
      else if(!frost&&tile==ground&&rng.Next(11)==0){
       string flower=rng.Next(2)==0?"poppy":"dandelion";
       for(int n=0;n<4;n++){
        double a=n==0?.36:n==1?-.36:0,b=n==2?.36:n==3?-.36:0;
        m.Quad(flower,new Point3D(x-a,y,z-b),new Vector3D(a*2,0,b*2),new Vector3D(0,.72,0));
       }
      }
     }else if(desert&&rng.Next(37)==0){
      m.blocked.Add(Cell(x,z));int ht=rng.Next(1,4);
      for(int i=0;i<ht;i++)m.Box3("cactus_side",x,y+i,z,.85,1,.85,"cactus_top");
     }else if((cave||hell||end)&&rng.Next(end?85:27)==0){
      int ht=end?12:rng.Next(2,9);
      m.blocked.Add(Cell(x,z));
      for(int i=0;i<ht;i++)m.Box3(end?"obsidian":i==1?"glowstone":hell?"blackstone":"stone",x,y+i,z);
      if(end)m.Box3("purple_stained_glass",x,y+ht,z);
     }
    }
    if(green){
     m.Cabin(-8,-10);
     m.Tree(4,m.Height(4,-13),-13,frost,4);
     m.Tree(-1,m.Height(-1,-18),-18,frost,4);
     if(!frost){
      var plants=new Random(231);
      for(int i=0;i<170;i++){
       int x=plants.Next(-17,18),z=plants.Next(-17,18),y=m.Height(x,z);
       if(y<0||Math.Abs(x+1.65*Math.Sin(z*.42))<2||m.blocked.Contains(Cell(x,z))||
          Math.Abs(x+8)<5&&Math.Abs(z+10)<4||x*x+z*z<10)continue;
       for(int n=0;n<4;n++){
        double a=n==0?.39:n==1?-.39:0,b=n==2?.39:n==3?-.39:0;
        m.Quad("short_grass",new Point3D(x-a,y,z-b),new Vector3D(2*a,0,2*b),new Vector3D(0,.77,0));
       }
      }
     }
    }
    if(desert)for(int n=0;n<6;n++)for(int a=n-5;a<=5-n;a++)for(int b=n-5;b<=5-n;b++){
     m.Box3("sandstone",-6+a,n,-10+b);m.blocked.Add(Cell(-6+a,-10+b));
    }
    if(!cave&&!hell&&!end)for(int i=0;i<24;i++)m.Box3("#E2EEFF",rng.Next(-38,39),rng.Next(10,15),rng.Next(-38,39),rng.Next(4,16),.55,rng.Next(3,8));
    if(scene=="PvP"){
     for(int n=-9;n<=9;n++)for(int side=0;side<4;side++){
      int x=side<2?n:side==2?9:-9,z=side>=2?n:side==0?9:-9;
      m.blocked.Add(Cell(x,z));
      for(int i=0;i<(n%3==0?5:3);i++)m.Box3(i==4?"glowstone":i==0?"cobblestone":"stone_bricks",x,i,z);
     }
    }else if(gallery){
     string[] samples={"diamond_ore","emerald_ore","iron_ore","gold_ore","coal_ore","redstone_ore","lapis_ore","netherrack","obsidian","stone","grass_block_top","sand","oak_planks","bookshelf","crafting_table_front","bricks","tnt_side","glowstone"};
     for(int i=0;i<samples.Length;i++){
      int x=i%9-4,z=i<9?-4:4;
      m.Box3("stone_bricks",x,0,z);m.Box3(samples[i],x,1,z);m.blocked.Add(Cell(x,z));
     }
    }
    m.Box3("polished_andesite",0,0,0,1.94,.16,1.94);
    m.Box3("stone_bricks",0,.16,0,1.66,.06,1.66);
    m.Quad("contact",new Point3D(-.81,.223,.81),new Vector3D(1.62,0,0),new Vector3D(0,0,-1.62));
    m.blocked.Add(Cell(0,0));
    if(cave||hell)foreach(int side in new[]{-1,1}){
     m.Box3(ground,side*3,0,-3);m.Box3("glowstone",side*3,1,-3);m.blocked.Add(Cell(side*3,-3));
    }
    return m;
   }
  }
 }
}
