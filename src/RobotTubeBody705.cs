using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Media.Media3D;

namespace GearLab {

 // 7.0.5: трубчатый корпус по концепту пользователя (Blender): весь робот — трубы одного диаметра.
 // Сустав — бочка из двух половин с швом: неподвижная половина (мотор, основание редуктора) принадлежит предыдущему звену,
 // вращающаяся (хомут на выходном кольце) — своему. Звенья — изогнутые полые трубы (Z/L-образные), Т-узлы на поворотных осях.
 public static partial class RobotCad {

  const double TubeWall=2.2,TubeSeam=.75;
  static readonly Color TubeDark=Color.FromArgb(46,49,54),TubeOrange=Color.FromArgb(232,116,38);

  // Геометрия бочки сустава: шов, длины половин до оси соседней трубы.
  public sealed class TubeJointGeometry {public double R,Ri,Seam,Rotating,Fixed;}
  public static TubeJointGeometry TubeGeometry(RobotJoint j){var g=CompactGeometry(j);double r=g.CapR,seam=g.Collar?g.CollarLo-TubeSeam:-1;
   double fixedLength=seam-g.CapEnd+2;return new TubeJointGeometry{R=r,Ri=r-TubeWall,Seam=seam,Rotating=-seam+r+4,Fixed=fixedLength+r+2};}

  // ---------- сетка: полая труба, протянутая по ломаной со скруглёнными углами ----------
  static Vector3D Unit(Vector3D v){v.Normalize();return v;}
  static Vector3D Rotate(Vector3D v,Vector3D k,double a){k.Normalize();return v*Math.Cos(a)+Vector3D.CrossProduct(k,v)*Math.Sin(a)+k*Vector3D.DotProduct(k,v)*(1-Math.Cos(a));}

  public static SceneMesh SweepTube(IList<Point3D> corners,double fillet,double ro,double ri,int around){
   var pts=new List<Point3D>();var tan=new List<Vector3D>();
   for(int i=0;i<corners.Count;i++){
    if(i==0){pts.Add(corners[0]);tan.Add(Unit(corners[1]-corners[0]));continue;}
    if(i==corners.Count-1){pts.Add(corners[i]);tan.Add(Unit(corners[i]-corners[i-1]));continue;}
    var d0=Unit(corners[i]-corners[i-1]);var d1=Unit(corners[i+1]-corners[i]);double cos=Math.Max(-1,Math.Min(1,Vector3D.DotProduct(d0,d1)));double theta=Math.Acos(cos);
    if(theta<1e-4){pts.Add(corners[i]);tan.Add(d0);continue;}
    double t=fillet*Math.Tan(theta/2);t=Math.Min(t,Math.Min((corners[i]-corners[i-1]).Length,(corners[i+1]-corners[i]).Length)*.999);double rad=t/Math.Tan(theta/2);
    var a=corners[i]-d0*t;var n=Unit(d1-d0*cos);var c=a+n*rad;var k=Vector3D.CrossProduct(d0,d1);int steps=Math.Max(6,(int)Math.Ceiling(theta/(Math.PI/2)*16));
    for(int s=0;s<=steps;s++){double phi=theta*s/steps;var rv=Rotate(a-c,k,phi);pts.Add(c+rv);tan.Add(Unit(Rotate(d0,k,phi)));}
   }
   // параллельный перенос базиса
   var u=new List<Vector3D>();var t0=tan[0];var guess=Math.Abs(t0.Z)<.9?new Vector3D(0,0,1):new Vector3D(1,0,0);u.Add(Unit(guess-t0*Vector3D.DotProduct(guess,t0)));
   for(int i=1;i<pts.Count;i++){var prev=u[i-1];var ti=tan[i];var w=prev-ti*Vector3D.DotProduct(prev,ti);u.Add(w.Length<1e-9?prev:Unit(w));}
   var P=new List<Point3D>();var N=new List<Vector3D>();var I=new List<int>();int m=pts.Count;
   Func<int,int,bool,int> ring=(i,jj,inner)=>(inner?m*around:0)+i*around+jj;
   for(int pass=0;pass<2;pass++)for(int i=0;i<m;i++){var v=Vector3D.CrossProduct(tan[i],u[i]);for(int jj=0;jj<around;jj++){double a=2*Math.PI*jj/around;var dir=u[i]*Math.Cos(a)+v*Math.Sin(a);P.Add(pts[i]+dir*(pass==0?ro:ri));N.Add(pass==0?dir:-dir);}}
   for(int i=0;i<m-1;i++)for(int jj=0;jj<around;jj++){int j2=(jj+1)%around;
    I.AddRange(new[]{ring(i,jj,false),ring(i+1,jj,false),ring(i+1,j2,false),ring(i,jj,false),ring(i+1,j2,false),ring(i,j2,false)});
    I.AddRange(new[]{ring(i,jj,true),ring(i+1,j2,true),ring(i+1,jj,true),ring(i,jj,true),ring(i,j2,true),ring(i+1,j2,true)});}
   foreach(int end in new[]{0,m-1}){int baseIndex=P.Count;var normal=end==0?-tan[0]:tan[m-1];for(int jj=0;jj<around;jj++){P.Add(P[ring(end,jj,false)]);N.Add(normal);}for(int jj=0;jj<around;jj++){P.Add(P[ring(end,jj,true)]);N.Add(normal);}
    for(int jj=0;jj<around;jj++){int j2=(jj+1)%around;int o1=baseIndex+jj,o2=baseIndex+j2,i1=baseIndex+around+jj,i2=baseIndex+around+j2;if(end==0)I.AddRange(new[]{o1,i2,o2,o1,i1,i2});else I.AddRange(new[]{o1,o2,i2,o1,i2,i1});}}
   var mesh=new SceneMesh{Points=P.ToArray(),Normals=N.ToArray(),Indices=I.ToArray()};
   if(mesh.SignedVolume()<0){var flipped=new int[mesh.Indices.Length];for(int i=0;i<flipped.Length;i+=3){flipped[i]=mesh.Indices[i];flipped[i+1]=mesh.Indices[i+2];flipped[i+2]=mesh.Indices[i+1];}mesh.Indices=flipped;}
   return mesh;}

  static RobotCadEntry AddMesh(RobotBuild b,RobotJoint j,string key,string label,bool input,double density,Color color,SceneMesh mesh,string note){
   string id=j.Id+"_"+key;var part=new CadPart(id,label,"housing",color){MeshOverride=mesh};part.Note=note;
   var shape=new MechanismPart{Kind="block",Name=label,SizeX=10,SizeY=10,Length=10,Id=id,Density=density};
   var entry=new RobotCadEntry{Id=id,JointId=j.Id,OwnerId=input?j.ParentId:j.Id,Shape=shape,Part=part,Local=Matrix3D.Identity,InputSide=input,Category="Корпус",Printable=true,Density=density,MassOverride=-1};
   b.Entries[id]=entry;b.Model.Parts.Add(part);return entry;}

  // Настоящая модель мотора из STEP пользователя вместо болванки: корпус (несёт массу мотора), крышки с валом, разъём.
  // face — положение переднего торца мотора по оси сустава. Возвращает false, если мотор сустава другого типоразмера.
  public static bool AddMotorModel(RobotBuild b,RobotJoint j,Matrix3D axis,double face){if(!MotorStepModel.Fits(j))return false;
   var local=RobotMath.Translation(j.MotorOffsetX,j.MotorOffsetY,face)*axis;
   for(int i=0;i<MotorStepModel.Count;i++){string id=j.Id+"_"+MotorStepModel.Keys[i];var mesh=MotorStepModel.Mesh(i);var part=new CadPart(id,MotorStepModel.Names[i],"reference",MotorStepModel.Colors[i]){MeshOverride=mesh,Reference=true};part.Note="3D-модель из "+MotorStepModel.Source+". Масса мотора — из параметров сустава ("+Engine.F(j.MotorMass)+" кг), записана на статор.";
    var shape=new MechanismPart{Kind="block",Name=MotorStepModel.Names[i],SizeX=j.MotorFrame,SizeY=j.MotorFrame,Length=j.MotorLength,Id=id,Density=7850};
    b.Entries[id]=new RobotCadEntry{Id=id,JointId=j.Id,OwnerId=j.ParentId,Shape=shape,Part=part,Local=local,InputSide=true,Category="Мотор",Printable=false,Density=7850,MassOverride=i==0?j.MotorMass:0};b.Model.Parts.Add(part);}
   return true;}

  static CadSection Ring(double lo,double hi,double ro,double ri){return new CadSection(lo,hi,CadLoop.Round(0,0,ro),new[]{CadLoop.Round(0,0,ri)});}

  // ---------- сборка сустава ----------
  static void BuildTubeJoint(RobotBuild b,RobotJoint j){
   var axis=RobotMath.Frame(j.Axis);var g=CompactGeometry(j);var t=TubeGeometry(j);double density=j.Density;
   if(j.Mode!=RobotJointMode.Неподвижный){
    if(!AddMotorModel(b,j,axis,g.MotorFace)){var motor=Box("Мотор · монтажный габарит",j.MotorFrame,j.MotorFrame,g.MotorFace-j.MotorLength,j.MotorLength);motor.X=j.MotorOffsetX;motor.Y=j.MotorOffsetY;var me=Add(b,j,"motor",motor,axis,true,"Мотор",false,7850,false,j.MotorMass);me.Part.Color=Color.FromArgb(34,36,40);
    Add(b,j,"motor_shaft",MotorRound(j,"Вал мотора · круглый монтажный габарит",j.MotorShaft,Math.Min(j.MotorShaftLength,-g.MotorFace-2),g.MotorFace),axis,true,"Мотор",false,7850,false,0);}
    if(j.ReducerSettings==null&&j.CustomTransmission==null&&j.TrainSettings==null){var shell=Round("Габарит передачи · механизм не выбран",j.GearboxDiameter,j.GearboxLength,0,-j.GearboxLength);var se=Add(b,j,"case",shell,axis,true,"Передача",false,density);se.Part.Color=TubeOrange;}else AddTransmission(b,j,axis);
    // внутренний фланец с квадратным гнездом — держит основание редуктора (часть неподвижной половины бочки)
    AddRaw(b,j,"socket","Гнездо привода · внутренний фланец бочки",axis,true,"Корпус",density,TubeDark,new[]{new CadSection(g.SocketLo,g.SocketHi,CadLoop.Round(0,0,t.Ri+.3),new[]{Inflate(g.Base,CompactFit)})},"Вклеивается или печатается заодно с трубой предыдущего звена.");
    // внутренний хомут на выходном кольце (часть вращающейся половины)
    if(g.Collar)AddRaw(b,j,"collar","Хомут выхода · внутренний фланец бочки",axis,false,"Корпус",density,TubeDark,new[]{Ring(g.CollarLo,g.CollarHi,t.Ri+.3,g.OutR+.25)},"Охватывает вращающееся кольцо редуктора; печатается заодно с трубой звена.");
    if(string.IsNullOrEmpty(j.ParentId))TubePedestal(b,j,g,t,axis);
    TubeLink(b,j,g,t);
   }
   Add(b,j,"joint_guide",Round("Ось шарнира",14,5,0,-2.5),axis,true,"Скелет",false,0,true);Add(b,j,"end_guide",Round("Конец кости · переместите для изменения длины",12,5,0,-2.5),axis*RobotMath.Translation(j.EndX,j.EndY,j.EndZ),false,"Скелет",false,0,true);
  }

  static void TubePedestal(RobotBuild b,RobotJoint j,CompactDriveGeometry g,TubeJointGeometry t,Matrix3D axis){
   double ground=-Math.Max(Vector3D.DotProduct(new Vector3D(j.OffsetX,j.OffsetY,j.OffsetZ),j.Axis),-g.CapEnd+6);
   var floorHoles=new List<CadLoop>{CadLoop.Round(0,0,7)};for(int i=0;i<4;i++){double a=Math.PI/4+i*Math.PI/2;floorHoles.Add(CadLoop.Round(t.Ri*.62*Math.Cos(a),t.Ri*.62*Math.Sin(a),HousingHole(b.Document.HousingBolt)/2));}
   AddRaw(b,j,"pedestal","Основание · труба Ø"+Engine.F(2*t.R)+" с дном 4 × "+BoltName(b.Document.HousingBolt),axis,true,"Корпус",j.Density,TubeDark,new[]{new CadSection(ground,ground+4,CadLoop.Round(0,0,t.R),floorHoles),Ring(ground+4,t.Seam-TubeSeam,t.R,t.Ri)},"Неподвижная нижняя половина бочки J1; дно крепится к столу четырьмя винтами крепежа корпуса изнутри.");for(int i=0;i<4;i++){double a=Math.PI/4+i*Math.PI/2,bolt=b.Document.HousingBolt;HousingScrew(b,j,"base_screw_"+i,axis,t.Ri*.62*Math.Cos(a),t.Ri*.62*Math.Sin(a),ground+4,4+Math.Max(8,2*bolt),bolt,true,"Винт "+BoltName(bolt)+" · основание к столу");}
  }

  static void TubeLink(RobotBuild b,RobotJoint j,CompactDriveGeometry g,TubeJointGeometry t){
   var child=b.Document.Joints.FirstOrDefault(c=>c.ParentId==j.Id);double density=j.Density;var a=j.Axis;var end=new Vector3D(j.EndX,j.EndY,j.EndZ);var origin=new Point3D(0,0,0);
   var start=origin+a*(t.Seam+TubeSeam);
   if(child==null){ // вращающийся фланец инструмента
    var axis=RobotMath.Frame(a);var holes=new List<CadLoop>{CadLoop.Round(0,0,3)};for(int i=0;i<4;i++){double ang=Math.PI/4+i*Math.PI/2;holes.Add(CadLoop.Round(14*Math.Cos(ang),14*Math.Sin(ang),HousingHole(b.Document.HousingBolt)/2));}
    AddRaw(b,j,"tool_flange","Фланец инструмента · вращающаяся половина бочки",axis,false,"Корпус",density,TubeOrange,new[]{Ring(t.Seam+TubeSeam,2,t.R,t.Ri),new CadSection(2,6,CadLoop.Round(0,0,t.R),holes)},"Торец 4 × М3 под инструмент.");
    if(b.Document.ReferenceGripper){double bolt=b.Document.HousingBolt;AddToolGeometry(b,j,RobotMath.Translation(0,0,6)*axis,28,HousingHole(bolt),4);for(int i=0;i<4;i++){double ang=Math.PI/4+i*Math.PI/2;HousingScrew(b,j,"tool_screw_"+i,axis,14*Math.Cos(ang),14*Math.Sin(ang),10,4+4+Math.Max(4,bolt),bolt,false,"Винт "+BoltName(bolt)+" · инструмент к фланцу");}}return;}
   var tc=TubeGeometry(child);var ca=child.Axis;double dot=Vector3D.DotProduct(a,ca);var co=new Point3D(end.X,end.Y,end.Z);
   var childSeam=co+ca*(tc.Seam-TubeSeam);bool jVertical=Math.Abs(a.Z)>.9,cVertical=Math.Abs(ca.Z)>.9;string name=j.Name.Split('·')[0].Trim()+"→"+child.Name.Split('·')[0].Trim();
   if(Math.Abs(dot)>.98||(!jVertical&&cVertical)){ // изогнутая труба: от шва j вдоль оси j, поворот, прямой участок, поворот, вдоль оси ребёнка к его шву
    var p1=start+a*(t.Rotating-TubeSeam);var p2=childSeam-ca*(tc.Fixed-TubeSeam)*(1);var path=new List<Point3D>{start,p1};
    if(!cVertical||jVertical)path.Add(p2);path.Add(childSeam);
    var clean=new List<Point3D>();foreach(var p in path)if(clean.Count==0||(p-clean[clean.Count-1]).Length>.5)clean.Add(p);
    bool longLink=Math.Abs(dot)>.98;
    AddMesh(b,j,"tube","Звено "+name+" · изогнутая полая труба Ø"+Engine.F(2*t.R)+", стенка "+Engine.F(TubeWall)+" мм",false,density,longLink?TubeOrange:TubeDark,SweepTube(clean,t.R,t.R,t.Ri,48),"Печать PETG двумя половинами по плоскости изгиба или с поддержками; внутри проходит кабель.").Part.Pipe=new[]{t.R,t.Ri,t.R}.Concat(clean.SelectMany(q=>new[]{q.X,q.Y,q.Z})).ToArray();return;}
   if(jVertical&&!cVertical){ // Т-узел: вертикальная стойка от шва j и горизонтальная неподвижная половина бочки ребёнка
    var axis=RobotMath.Frame(a);double h=Vector3D.DotProduct(end,a);AddRaw(b,j,"tube","Т-узел "+name+" · стойка",axis,false,"Корпус",density,TubeDark,new[]{Ring(t.Seam+TubeSeam,h-t.Ri*.2,t.R,t.Ri)},"Вертикальная стойка врастает в горизонтальную бочку.");
    var caxis=RobotMath.Frame(ca)*RobotMath.Translation(co.X,co.Y,co.Z);double stem=Vector3D.DotProduct(new Vector3D(-co.X,-co.Y,-co.Z),ca);double far=Math.Min(tc.Seam-tc.Fixed+t.R*0,stem-t.R-6);
    AddRaw(b,j,"barrel","Т-узел "+name+" · неподвижная половина бочки",caxis,false,"Корпус",density,TubeDark,new[]{new CadSection(far-TubeWall,far,CadLoop.Round(0,0,tc.R),null),Ring(far,tc.Seam-TubeSeam,tc.R,tc.Ri)},"Закрытый торец со стороны мотора; стойка входит снизу.");return;}
  }

  // Расстановка суставов под трубчатый корпус: длины звеньев сохраняются, смещения считаются от бочек.
  public static void TubeLayout(RobotDocument doc){
   var ordered=doc.Ordered();if(ordered.Count==0)return;var root=ordered[0];
   if(Compact(root)&&Math.Abs(root.Axis.Z)>.9){var g=CompactGeometry(root);root.OffsetX=0;root.OffsetY=0;root.OffsetZ=-g.CapEnd+6;}
   foreach(var j in ordered){var child=doc.Joints.FirstOrDefault(c=>c.ParentId==j.Id);if(!Compact(j))continue;var t=TubeGeometry(j);var a=j.Axis;
    if(child==null){var tool=a*(6+(doc.ReferenceGripper?60:10));j.EndX=tool.X;j.EndY=tool.Y;j.EndZ=tool.Z;continue;}
    var tc=TubeGeometry(child);var ca=child.Axis;var end=new Vector3D(j.EndX,j.EndY,j.EndZ);var planar=end-a*Vector3D.DotProduct(end,a);double L=planar.Length;double dot=Vector3D.DotProduct(a,ca);bool jVertical=Math.Abs(a.Z)>.9,cVertical=Math.Abs(ca.Z)>.9;Vector3D result;
    if(Math.Abs(dot)>.98){var dir=L>1e-6?planar/L:new Vector3D(0,0,1);double min=t.R+tc.R+20;L=Math.Max(L,min);
     // seam_c = p2 + ca*Fixed ; origin_c = seam_c - ca*Seam_c ; p2 = a*(Seam+Rotating) + dir*L
     result=a*(t.Seam+t.Rotating)+dir*L+ca*(tc.Fixed-tc.Seam);}
    else if(jVertical&&!cVertical){double h=Math.Max(Vector3D.DotProduct(end,a),t.Seam+59);const double stem=40;result=a*h+ca*(stem-tc.Seam);}
    else if(!jVertical&&cVertical){double v=Math.Max(Vector3D.DotProduct(end,ca)-(-tc.Seam),tc.Fixed);result=a*(t.Seam+t.Rotating)+ca*(v-tc.Seam);}
    else result=end;
    j.EndX=result.X;j.EndY=result.Y;j.EndZ=result.Z;child.OffsetX=0;child.OffsetY=0;child.OffsetZ=0;}
  }
 }
}
