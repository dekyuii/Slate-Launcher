using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Controls;

partial class Slate {
 sealed partial class Studio {
  sealed partial class Blocks {
   readonly HashSet<int> solid=new HashSet<int>();
   readonly Dictionary<int,int> roof=new Dictionary<int,int>();
   readonly List<Point3D> lamps=new List<Point3D>();
   readonly Dictionary<int,double> lightCache=new Dictionary<int,double>();
   static int Voxel(int x,int y,int z){return Cell(x,z)*128+y;}
   void Occupy(string tile,int x,int y,int z){
    solid.Add(Voxel(x,y,z));
    int top;
    if(!roof.TryGetValue(Cell(x,z),out top)||top<=y)roof[Cell(x,z)]=y+1;
    if(tile=="glowstone")lamps.Add(new Point3D(x,y+.5,z));
   }
   bool Solid(int x,int y,int z){return y<Height(x,z)||solid.Contains(Voxel(x,y,z));}
   double LocalLight(int x,int y,int z){
    int id=Voxel(x,y,z);
    double value;
    if(lightCache.TryGetValue(id,out value))return value;
    double d=100;
    foreach(var source in lamps){
     double dx=x-source.X,dy=y+.5-source.Y,dz=z-source.Z;
     d=Math.Min(d,dx*dx+dy*dy+dz*dz);
    }
    value=Math.Pow(Math.Max(0,1-Math.Sqrt(d)/10),2);
    lightCache[id]=value;return value;
   }
   double Sky(int x,int y,int z){
    int top;
    if(roof.TryGetValue(Cell(x,z),out top)&&top>y)return .56;
    if(Height(x,z)>y)return .68;
    return 1;
   }
   // WPF interpolates vertex normals. Use two directional lights as independent
   // skylight and lamp channels, keeping the static meshes when time changes.
   static Vector3D Channels(double daylight,double glow){
    double x=glow*.64,y=daylight*.76;
    return new Vector3D(x,y,Math.Sqrt(Math.Max(0,1-x*x-y*y)));
   }
   public void Shade(MeshGeometry3D mesh,bool scenery){
    var pts=mesh.Positions;
    var normals=new Vector3DCollection(pts.Count);
    for(int i=0;i<pts.Count;i+=4){
     Vector3D a=pts[i+1]-pts[i],b=pts[i+3]-pts[i];
     var n=Vector3D.CrossProduct(a,b);n.Normalize();
     double face=n.Y>.5?1:n.Y<-.5?.48:Math.Abs(n.X)>.75?.61:.8;
     if(!scenery)face=.25+.75*face;
     var center=pts[i]+.5*(a+b)+n*.04;
     int x=(int)Math.Floor(center.X+.5),y=(int)Math.Floor(center.Y),z=(int)Math.Floor(center.Z+.5);
     bool ao=scenery&&a.Length>=.8&&b.Length>=.8&&a.Length<=1.1&&b.Length<=1.1;
     for(int j=0;j<4;j++){
      var p=pts[i+j];
      int vx=(int)Math.Floor(p.X+.5),vy=(int)Math.Floor(p.Y),vz=(int)Math.Floor(p.Z+.5);
      double sky=Sky(x,y,z),glow=LocalLight(vx,vy,vz);
      if(ao){
       var s=(j==0||j==3)?-a:a;var t=j<2?-b:b;
       int sx=x+(int)s.X,sy=y+(int)s.Y,sz=z+(int)s.Z;
       int tx=x+(int)t.X,ty=y+(int)t.Y,tz=z+(int)t.Z;
       int cx=sx+tx-x,cy=sy+ty-y,cz=sz+tz-z;
       bool left=Solid(sx,sy,sz),right=Solid(tx,ty,tz);
       int covered=(left?1:0)+(right?1:0)+((left&&right)||Solid(cx,cy,cz)?1:0);
       sky=(sky+Sky(sx,sy,sz)+Sky(tx,ty,tz)+Sky(cx,cy,cz))*.25*(1-.105*covered);
      }
      normals.Add(Channels(face*sky,glow*(.65+.35*face)));
     }
    }
    mesh.Normals=normals;
   }
   public void Bake(){
    foreach(var mesh in batches.Values)Shade(mesh,true);
    Seal();
   }
  }
  readonly Model3DGroup skyObjects=new Model3DGroup();
  readonly TranslateTransform3D skyShift=new TranslateTransform3D();
  void TrackSky(){
   skyShift.OffsetX=lens.Position.X;skyShift.OffsetY=lens.Position.Y;skyShift.OffsetZ=lens.Position.Z;
  }
  void SkyDetails(bool night,bool warm,bool hidden){
   skyObjects.Children.Clear();skyObjects.Transform=skyShift;TrackSky();
   if(hidden)return;
   var sky=new Blocks();
   if(night){
    var random=new Random(367);
    for(int i=0;i<1250;i++){
     double theta=random.NextDouble()*Math.PI*2,altitude=random.NextDouble()*1.45;
     var direction=new Vector3D(Math.Sin(theta)*Math.Cos(altitude),Math.Sin(altitude),Math.Cos(theta)*Math.Cos(altitude));
     var a=new Vector3D(-Math.Cos(theta),0,Math.Sin(theta))*(.09+random.NextDouble()*.16);
     sky.Quad(i%3==0?"#C6D8FF":"#7687AD",new Point3D()+direction*83,a,Vector3D.CrossProduct(a,direction));
    }
   }
   double y=night?7:warm?4.5:30;
   sky.Quad(night?"#E7F1FF":"#FFF8D7",new Point3D(4,y,-72),new Vector3D(5,0,0),new Vector3D(0,5,0));
   sky.Seal();
   foreach(var entry in sky.batches)
    skyObjects.Children.Add(new GeometryModel3D(entry.Value,new EmissiveMaterial(new SolidColorBrush(Tone(entry.Key)))));
  }
  Color handLight;
  void LightScene(){
   bool night=lightMode=="Night",warm=lightMode=="Sunset",storm=weather!="Clear";
   bool nether=biome=="Nether",cave=biome=="Caves",end=biome=="End";
   string sky=night?"#070D21":warm?"#687BAC":"#74A6FF";
   string horizon=night?"#253555":warm?"#FFB171":"#C3DEFF";
   string day=night?"#596A98":warm?"#E1B4A2":"#FFFFFF";
   if(storm){sky=night?"#111729":"#65778D";horizon=night?"#21293F":"#AEBCCD";day=night?"#546182":"#CDD3DF";}
   if(end){sky="#100D18";horizon="#312435";day="#C1ADD4";}
   if(cave||nether){sky="#170F19";horizon=nether?"#872C1E":"#262836";day=nether?"#D7806A":"#8890A8";}
   skyPanel.Background=new LinearGradientBrush(Tone(sky),Tone(horizon),90);
   sunlight.Children.Clear();
   sunlight.Children.Add(new AmbientLight(Tone(nether?"#672D23":night||cave?"#17192A":"#353640")));
   sunlight.Children.Add(new DirectionalLight(Tone(day),new Vector3D(0,-1,0)));
   sunlight.Children.Add(new DirectionalLight(Tone(night||cave||nether?"#FFD18A":warm?"#FEBD76":"#AF793B"),new Vector3D(-1,0,0)));
   handLight=Tone(cave?"#DBB28D":nether?"#F99471":night?"#8796CA":day);
   SkyDetails(night,warm,storm||end||cave||nether);
   LightHand();
  }
 }
}
