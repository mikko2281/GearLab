using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows.Media.Media3D;

namespace GearLab {

 // 7.0.3: компоновка «компактный привод» (как Armold): корпус тонкого редуктора сам служит суставом.
 // Звено — плита, которая хомутом охватывает вращающееся кольцо редуктора и квадратным гнездом держит основание
 // следующего редуктора; мотор закрыт тонким колпаком. Никаких двойных стенок вокруг привода.
 public sealed class CompactDriveGeometry {
  public bool Collar;            // выход — наружное кольцо (хомут), иначе — торец сверху
  public double Top,OutLo,OutHi,OutR,RedR,MotorFace,SquareTop,CapR,CapEnd,SocketLo,SocketHi,CollarLo,CollarHi,FrontR,FrontLo;
  public CadLoop Base;           // контур неподвижного основания (гнездо), в координатах сустава
  public double Thickness{get{return SocketHi-SocketLo;}}
  public double Clear{get{return Math.Max(CapR,RedR);}}  // радиус, который нужно обойти соседям
  public double Hold{get{return Math.Max(CapR,RobotCad.LoopRadius(Base)+4);}} // полуширина гнезда
 }

 public static partial class RobotCad {

  const double CompactWall=2,CompactGap=1.5,CompactFit=.3;
  static readonly Color CompactBody=Color.FromArgb(46,49,54),CompactAccent=Color.FromArgb(235,118,39);
  static readonly Dictionary<string,CompactDriveGeometry> compactCache=new Dictionary<string,CompactDriveGeometry>();

  public static bool Compact(RobotJoint j){return j!=null&&j.BodyStyle==RobotBodyStyle.Компактный_привод;}

  public static CompactDriveGeometry CompactGeometry(RobotJoint j){
   string key=null;try{key=new JavaScriptSerializer{MaxJsonLength=int.MaxValue}.Serialize(j.ReducerSettings)+"|"+Engine.N(j.MotorFrame)+"|"+Engine.N(j.MotorLength)+"|"+Engine.N(j.GearboxDiameter)+"|"+Engine.N(j.GearboxLength);}catch{}
   CompactDriveGeometry g;if(key!=null)lock(compactCache)if(compactCache.TryGetValue(key,out g))return g;
   g=ComputeCompact(j);if(key!=null)lock(compactCache)compactCache[key]=g;return g;
  }

  static double Radius(CadPart part){double r=0;foreach(var s in part.Sections){var b=s.Outer.Bounds();r=Math.Max(r,Math.Max(Math.Max(Math.Abs(b[0]),Math.Abs(b[1])),Math.Max(Math.Abs(b[2]),Math.Abs(b[3]))));if(!s.Outer.Circle)foreach(var p in s.Outer.Points)r=Math.Max(r,Math.Sqrt((double)p.X*p.X+(double)p.Y*p.Y));}return r;}

  static CompactDriveGeometry ComputeCompact(RobotJoint j){
   var g=new CompactDriveGeometry();double motorDiag=j.MotorFrame*Math.Sqrt(2)/2;g.CapR=motorDiag+.6+CompactWall;
   Result r=null;if(j.ReducerSettings!=null&&j.ReducerSettings.Kind<5&&j.TrainSettings==null&&j.CustomTransmission==null){try{var p=Engine.Clone(j.ReducerSettings);r=Engine.Calculate(p);r.Model=CadBuilder.Build(r);if(!r.Valid||!r.Model.Valid)r=null;else g.Top=RobotReducerKit.Envelope(r,p.Kind)[2];}catch{r=null;}}
   if(r==null){ // передача без модели: торцевой выход, круглое основание по габариту
    g.Collar=false;g.RedR=j.GearboxDiameter/2;g.OutR=Math.Max(8,j.BearingOuter/2);g.OutLo=-2;g.OutHi=0;g.MotorFace=-j.GearboxLength;g.SquareTop=g.MotorFace+8;g.Base=CadLoop.Round(0,0,g.RedR);g.FrontR=g.RedR;g.FrontLo=-j.GearboxLength;
   }else{
    var parts=r.Model.Parts.Where(p=>!p.Id.Contains("MOTOR_REFERENCE")&&p.Sections.Count>0).ToList();
    var outputs=parts.Where(p=>p.BearingSource==null&&p.Role!="bearing"&&(RobotTransmission60.OutputPart(r,p)||IsOutput(r,p))).ToList();
    var fixedParts=parts.Where(p=>p.Role=="fixed"||(p.Role=="housing"&&!outputs.Contains(p)&&!PartMotion.Bind(r,p).Moving)).ToList();if(fixedParts.Count==0)fixedParts=parts.Where(p=>!outputs.Contains(p)).ToList();
    g.RedR=parts.Max(p=>Radius(p));
    var ring=outputs.OrderByDescending(Radius).FirstOrDefault();
    if(ring!=null){g.OutR=Radius(ring);g.OutLo=ring.Sections.Min(s=>s.Bottom)-g.Top;g.OutHi=ring.Sections.Max(s=>s.Top)-g.Top;}else{g.OutR=j.BearingOuter/2;g.OutLo=-2;g.OutHi=0;}
    var basePart=fixedParts.OrderBy(p=>p.Sections.Min(s=>s.Bottom)).First();var sections=basePart.Sections.OrderBy(s=>s.Bottom).ToList();var first=sections[0];g.Base=first.Outer;g.MotorFace=first.Bottom-g.Top;double top=first.Top;
    foreach(var s in sections.Skip(1)){if(s.Bottom>top+1e-6)break;var b0=first.Outer.Bounds();var b1=s.Outer.Bounds();if(Math.Abs(b0[1]-b1[1])>.05||Math.Abs(b0[3]-b1[3])>.05||s.Outer.Circle!=first.Outer.Circle)break;top=s.Top;}
    g.SquareTop=top-g.Top;
    var front=fixedParts.Where(p=>p!=basePart).OrderByDescending(p=>p.Sections.Max(s=>s.Top)).FirstOrDefault();g.FrontR=front==null?0:Radius(front);g.FrontLo=front==null?0:front.Sections.Where(s=>{var b=s.Outer.Bounds();return b[1]>g.OutR-1;}).Select(s=>s.Bottom-g.Top).DefaultIfEmpty(0).Min();
    double around=0;if(ring!=null)foreach(var q in parts.Where(q=>!outputs.Contains(q)))foreach(var sct in q.Sections){double lo=sct.Bottom-g.Top,hi=sct.Top-g.Top;if(hi<=g.OutLo+1||lo>=g.OutHi-1)continue;var bb=sct.Outer.Bounds();around=Math.Max(around,Math.Max(Math.Max(Math.Abs(bb[0]),Math.Abs(bb[1])),Math.Max(Math.Abs(bb[2]),Math.Abs(bb[3]))));}
    g.Collar=ring!=null&&g.OutR>=around+.2&&g.OutHi-g.OutLo>=8;
   }
   g.CapEnd=g.MotorFace-j.MotorLength-CompactWall;
   g.SocketLo=g.MotorFace-2.5;g.SocketHi=Math.Max(g.SocketLo+6,g.SquareTop);
   if(g.Collar){g.CollarLo=Math.Max(g.OutLo,g.SquareTop)+1.35;g.CollarHi=g.CollarLo+g.Thickness;if(g.CollarHi>g.OutHi-.8){g.CollarHi=g.OutHi-.8;}}
   else{g.CollarLo=.6;g.CollarHi=.6+g.Thickness;}
   return g;
  }

  static bool IsOutput(Result r,CadPart p){string kind=null;try{kind=PartMotion.Bind(r,p).Kind;}catch{}if(kind!=null&&p.Role!="bearing"){if(kind=="ring")return r.P!=null&&r.P.RingOutput;if(kind.IndexOf("output",StringComparison.OrdinalIgnoreCase)>=0)return true;}TransmissionMotion m;if(r.Engineering==null||r.TransmissionMotions==null||!r.TransmissionMotions.TryGetValue(p.Id,out m)||m.Orbit)return false;double s=Math.Abs(r.Engineering.SpeedGain);return s>0&&Math.Abs(Math.Abs(m.Gain)-s)<=1e-6*Math.Max(1,s);}

  // ---------- геометрия контуров ----------
  static PointF P(double x,double y){return new PointF((float)x,(float)y);}
  static CadLoop Stadium(double x0,double y0,double x1,double y1,double r){double dx=x1-x0,dy=y1-y0,l=Math.Sqrt(dx*dx+dy*dy);if(l<1e-6)return CadLoop.Round(x0,y0,r);double a=Math.Atan2(dy,dx);var pts=new List<PointF>();for(int i=0;i<=24;i++){double t=a+Math.PI/2+Math.PI*i/24;pts.Add(P(x0+r*Math.Cos(t),y0+r*Math.Sin(t)));}for(int i=0;i<=24;i++){double t=a-Math.PI/2+Math.PI*i/24;pts.Add(P(x1+r*Math.Cos(t),y1+r*Math.Sin(t)));}return CadLoop.Polygon(pts.ToArray());}
  static CadLoop Inflate(CadLoop loop,double d){if(loop.Circle)return CadLoop.Round(loop.X,loop.Y,loop.R+d);var c=loop.Points.Aggregate(new double[2],(s,p)=>{s[0]+=p.X;s[1]+=p.Y;return s;});double cx=c[0]/loop.Points.Length,cy=c[1]/loop.Points.Length;return CadLoop.Polygon(loop.Points.Select(p=>{double vx=p.X-cx,vy=p.Y-cy,l=Math.Sqrt(vx*vx+vy*vy);return l<1e-9?p:P(p.X+vx/l*d,p.Y+vy/l*d);}).ToArray());}
  static CadLoop MoveLoop(CadLoop loop,double x,double y){return loop.Move(x,y);}

  // «Надгробие»: прямоугольник шириной 2w вниз по оси g на глубину depth, сверху полукруг; снизу — выемка над неподвижной крышкой родителя.
  static CadLoop Upright(double w,double gx,double gy,double depth,double notchHalf,double notchDepth){double ex=-gy,ey=gx;var pts=new List<PointF>();
   for(int i=0;i<=32;i++){double t=Math.PI*i/32;double ax=Math.Cos(t),ay=Math.Sin(t);pts.Add(P(w*(ax*ex-ay*gx),w*(ax*ey-ay*gy)));}
   Func<double,double,PointF> at=(across,down)=>P(across*ex+down*gx,across*ey+down*gy);
   pts.Add(at(-w,depth));if(notchHalf>0&&notchHalf<w-3){pts.Add(at(-notchHalf,depth));pts.Add(at(-notchHalf,notchDepth));pts.Add(at(notchHalf,notchDepth));pts.Add(at(notchHalf,depth));}pts.Add(at(w,depth));
   return CadLoop.Polygon(pts.ToArray());}

  // «D-полка»: полукруг радиуса w вокруг центра и прямой хвост длиной reach по направлению (qx,qy).
  static CadLoop Shelf(double w,double qx,double qy,double reach){double ex=-qy,ey=qx;var pts=new List<PointF>();for(int i=0;i<=32;i++){double t=Math.PI/2+Math.PI*i/32;double c=Math.Cos(t),s=Math.Sin(t);pts.Add(P(w*(c*qx+s*ex),w*(c*qy+s*ey)));}pts.Add(P(reach*qx-w*ex,reach*qy-w*ey));pts.Add(P(reach*qx+w*ex,reach*qy+w*ey));return CadLoop.Polygon(pts.ToArray());}

  static RobotCadEntry AddRaw(RobotBuild b,RobotJoint j,string key,string label,Matrix3D local,bool input,string category,double density,Color color,IEnumerable<CadSection> sections,string note=null){
   string id=j.Id+"_"+key;var part=new CadPart(id,label,category=="Крепёж"?"fastener":category=="Мотор"?"reference":"housing",color);part.Sections.AddRange(sections);part.Reference=category=="Мотор";part.Note=note;
   var shape=new MechanismPart{Kind="block",Name=label,SizeX=10,SizeY=10,Length=10,Id=id,Density=density};
   var entry=new RobotCadEntry{Id=id,JointId=j.Id,OwnerId=input?j.ParentId:j.Id,Shape=shape,Part=part,Local=local,InputSide=input,Category=category,Printable=category=="Корпус",Density=density,MassOverride=-1};
   b.Entries[id]=entry;b.Model.Parts.Add(part);return entry;}

  static Matrix3D Inverse(Matrix3D m){m.Invert();return m;}
  static Vector3D Dir(Matrix3D m,Vector3D v){return m.Transform(v);}

  // ---------- сборка сустава (7.0.4: компоновка как у Armold) ----------
  // Каждый привод — «бочка» радиуса Rb: неподвижный стакан (часть предыдущего звена) держит мотор и основание редуктора,
  // вращающаяся гильза (часть своего звена) охватывает выходное кольцо; между ними — шов. Звено — полая балка-«стадион»
  // в плоскости, перпендикулярной оси, сбоку от бочек; оси соседних суставов чередуются, поэтому звенья идут зигзагом.
  const double ArmGap=1.0,ArmBox=22,ArmWall=2.2,ArmCover=10;
  static double Rb(CompactDriveGeometry g){return g.CapR;}

  static void BuildCompactJoint(RobotBuild b,RobotJoint j){
   var axis=RobotMath.Frame(j.Axis);var g=CompactGeometry(j);bool moving=j.Mode!=RobotJointMode.Неподвижный;double density=j.Density;
   if(moving){
    var motor=Box("Мотор · монтажный габарит",j.MotorFrame,j.MotorFrame,g.MotorFace-j.MotorLength,j.MotorLength);motor.X=j.MotorOffsetX;motor.Y=j.MotorOffsetY;var me=Add(b,j,"motor",motor,axis,true,"Мотор",false,7850,false,j.MotorMass);me.Part.Color=Color.FromArgb(34,36,40);
    Add(b,j,"motor_shaft",MotorRound(j,"Вал мотора · круглый монтажный габарит",j.MotorShaft,Math.Min(j.MotorShaftLength,-g.MotorFace-2),g.MotorFace),axis,true,"Мотор",false,7850,false,0);
    if(j.ReducerSettings==null&&j.CustomTransmission==null&&j.TrainSettings==null){var shell=Round("Габарит передачи · механизм не выбран",j.GearboxDiameter,j.GearboxLength,0,-j.GearboxLength);var se=Add(b,j,"case",shell,axis,true,"Передача",false,density);se.Part.Color=CompactAccent;}else AddTransmission(b,j,axis);
    var parent=string.IsNullOrEmpty(j.ParentId)?null:b.Document.Find(j.ParentId);
    if(parent==null)CompactPedestal(b,j,g,axis);else ArmCup(b,j,g,axis);
    CompactLink(b,j,g,axis);
   }
   Add(b,j,"joint_guide",Round("Ось шарнира",14,5,0,-2.5),axis,true,"Скелет",false,0,true);Add(b,j,"end_guide",Round("Конец кости · переместите для изменения длины",12,5,0,-2.5),axis*RobotMath.Translation(j.EndX,j.EndY,j.EndZ),false,"Скелет",false,0,true);
  }

  // Неподвижный стакан привода: торцевая стенка с выводом проводов, тонкая обечайка, внутренний фланец с квадратным гнездом.
  static void ArmCup(RobotBuild b,RobotJoint j,CompactDriveGeometry g,Matrix3D axis){double r=Rb(g),ri=r-ArmWall;
   var s=new List<CadSection>{new CadSection(g.CapEnd,g.CapEnd+ArmWall,CadLoop.Round(0,0,r),new[]{CadLoop.Round(0,r-9,4)}),new CadSection(g.CapEnd+ArmWall,g.SocketLo,CadLoop.Round(0,0,r),new[]{CadLoop.Round(0,0,ri)}),new CadSection(g.SocketLo,g.SocketHi,CadLoop.Round(0,0,r),new[]{Inflate(g.Base,CompactFit)})};
   AddRaw(b,j,"cup","Стакан привода · стенка "+Engine.F(ArmWall)+" мм · часть предыдущего звена",axis,true,"Корпус",j.Density,CompactBody,s,"Неподвижная часть бочки: держит мотор и квадратное основание редуктора. Печать PETG, стенки сплошные.");}

  static void CompactPedestal(RobotBuild b,RobotJoint j,CompactDriveGeometry g,Matrix3D axis){
   double ground=-Math.Max(Vector3D.DotProduct(new Vector3D(j.OffsetX,j.OffsetY,j.OffsetZ),j.Axis),-g.CapEnd+6);double r=Rb(g),ri=r-ArmWall,foot=5;
   var holes=new List<CadLoop>{CadLoop.Round(0,0,6)};for(int i=0;i<4;i++){double a=Math.PI/4+i*Math.PI/2;holes.Add(CadLoop.Round((r+8)*Math.Cos(a),(r+8)*Math.Sin(a),2.75));}
   var s=new List<CadSection>{new CadSection(ground,ground+foot,CadLoop.Round(0,0,r+14),holes),new CadSection(ground+foot,g.SocketLo,CadLoop.Round(0,0,r),new[]{CadLoop.Round(0,0,ri)}),new CadSection(g.SocketLo,g.SocketHi,CadLoop.Round(0,0,r),new[]{Inflate(g.Base,CompactFit)})};
   AddRaw(b,j,"pedestal","Основание · колонна-стакан с фланцем 4 × Ø5,5",axis,true,"Корпус",j.Density,CompactBody,s,"Колонна закрывает мотор J1; внутренний фланец держит основание редуктора; фланец крепится к столу винтами М5.");
  }

  // Контур оранжевой накладки: полоса между двумя круглыми торцевыми крышками, концы вогнуты по крышкам.
  static CadLoop CoverLoop(double x0,double y0,double x1,double y1,double h,double rc){double dx=x1-x0,dy=y1-y0,d=Math.Sqrt(dx*dx+dy*dy);double a0=Math.Sqrt(Math.Max(.25,rc*rc-h*h));if(d<2*a0+12)return null;double ux=dx/d,uy=dy/d,vx=-uy,vy=ux;var pts=new List<PointF>();
   Func<double,double,PointF> at=(s,t)=>P(x0+ux*s+vx*t,y0+uy*s+vy*t);
   pts.Add(at(a0,-h));pts.Add(at(d-a0,-h));double t0=Math.Atan2(-h,-a0),span=2*Math.PI-2*Math.Atan2(h,a0)*0-(Math.Atan2(h,-a0)-t0);int n=20;for(int i=1;i<n;i++){double t=t0-span*i/n;pts.Add(at(d+rc*Math.Cos(t),rc*Math.Sin(t)));}
   pts.Add(at(d-a0,h));pts.Add(at(a0,h));double u0=Math.Atan2(h,a0),span0=2*u0;for(int i=1;i<n;i++){double t=u0-span0*i/n;pts.Add(at(rc*Math.Cos(t),rc*Math.Sin(t)));}
   return CadLoop.Polygon(pts.ToArray());}

  // Полая балка звена с оранжевой накладкой и чёрными торцевыми крышками.
  static void ArmBeam(RobotBuild b,RobotJoint j,Matrix3D axis,string key,double x1,double y1,double r,double lo,double hi,double clip,bool coverTop,double density,string label){
   double nx=0,ny=0,l=Math.Sqrt(x1*x1+y1*y1);if(l>1e-6){nx=x1/l;ny=y1/l;}
   Func<double,CadLoop> outline=rr=>{var st=Stadium(0,0,x1,y1,rr);return clip>0?Clip(st,nx,ny,clip):st;};
   var outer=outline(r);var cavity=outline(r-ArmWall);if(clip>0)cavity=Clip(Stadium(0,0,x1,y1,r-ArmWall),nx,ny,clip-ArmWall);
   var s=new List<CadSection>{new CadSection(lo,lo+ArmWall,outer,null),new CadSection(lo+ArmWall,hi-ArmWall,outer,new[]{cavity}),new CadSection(hi-ArmWall,hi,outer,null)};
   AddRaw(b,j,key,label+" · полая балка, стенки "+Engine.F(ArmWall)+" мм",axis,false,"Корпус",density,CompactBody,s,"Полая балка: печать двумя половинами по шву или с поддержками; внутри проходит кабель.");
   double h=r-2.5,rc=r-1;CadLoop cover=null,ccav=null;
   if(clip>0){double d=clip+rc;cover=CoverLoop(0,0,nx*d,ny*d,h,rc);ccav=CoverLoop(0,0,nx*d,ny*d,h-2,rc+2);if(cover!=null&&ccav!=null){cover=Clip(cover,nx,ny,clip-1);ccav=Clip(ccav,nx,ny,clip-3);}}
   else if(coverTop){cover=CoverLoop(0,0,x1,y1,h,rc);ccav=CoverLoop(0,0,x1,y1,h-2,rc+2);}
   if(cover!=null&&ccav!=null)AddRaw(b,j,key+"_cover","Накладка звена · оранжевый PETG, полая, стенка 2 мм",axis,false,"Корпус",density,CompactAccent,new[]{new CadSection(hi,hi+ArmCover-2,cover,new[]{ccav}),new CadSection(hi+ArmCover-2,hi+ArmCover,cover,null)},"Защёлкивающаяся накладка между торцевыми крышками; закрывает кабель внутри балки.");
   foreach(var c in clip>0?new[]{new[]{0.0,0.0}}:new[]{new[]{0.0,0.0},new[]{x1,y1}}){var holes=Enumerable.Range(0,6).Select(i=>CadLoop.Round(c[0]+(r-9)*Math.Cos(i*Math.PI/3),c[1]+(r-9)*Math.Sin(i*Math.PI/3),1.1)).ToList();
    AddRaw(b,j,key+"_cap"+(c[0]==0&&c[1]==0?"0":"1"),"Торцевая крышка бочки · 6 × М2",axis,false,"Корпус",density,CompactBody,new[]{new CadSection(hi,hi+ArmCover-2,CadLoop.Round(c[0],c[1],r-3),new[]{CadLoop.Round(c[0],c[1],r-5)}),new CadSection(hi+ArmCover-2,hi+ArmCover,CadLoop.Round(c[0],c[1],r-3),holes)});}
  }

  static void CompactLink(RobotBuild b,RobotJoint j,CompactDriveGeometry g,Matrix3D axis){
   var child=b.Document.Joints.FirstOrDefault(c=>c.ParentId==j.Id);double density=j.Density,r=Rb(g),ri=r-ArmWall;
   var inverse=Inverse(axis);var end=new Vector3D(j.EndX,j.EndY,j.EndZ);
   double faceTop=ArmGap;bool vertical=Math.Abs(j.Axis.Z)>.9;
   if(vertical&&!string.IsNullOrEmpty(j.ParentId)&&g.Collar)AddRaw(b,j,"seam_ring","Кольцо шва · оранжевый PETG",axis,false,"Корпус",density,CompactAccent,new[]{new CadSection(g.CollarLo,g.CollarLo+6,CadLoop.Round(0,0,r+.5),new[]{CadLoop.Round(0,0,r-.5)})});
   // Вращающаяся гильза: хомут на выходном кольце + обечайка вокруг неподвижной крышки.
   Func<double,List<CadSection>> sleeve=top=>{var s=new List<CadSection>();if(g.Collar){s.Add(new CadSection(g.CollarLo,g.CollarHi,CadLoop.Round(0,0,r),new[]{CadLoop.Round(0,0,g.OutR+.25)}));s.Add(new CadSection(g.CollarHi,top,CadLoop.Round(0,0,r),new[]{CadLoop.Round(0,0,ri)}));}else s.Add(new CadSection(ArmGap*.5,Math.Max(top,ArmGap*.5+3),CadLoop.Round(0,0,r),new[]{CadLoop.Round(0,0,Math.Max(4,g.OutR*.4))}));return s;};
   if(child==null){var s=sleeve(faceTop);var plate=new List<CadLoop>{CadLoop.Round(0,0,3)};for(int i=0;i<4;i++){double a=Math.PI/4+i*Math.PI/2;plate.Add(CadLoop.Round(14*Math.Cos(a),14*Math.Sin(a),1.7));}s.Add(new CadSection(faceTop,faceTop+4,CadLoop.Round(0,0,r),plate));
    AddRaw(b,j,"tool_flange","Фланец инструмента · гильза на выходном кольце",axis,false,"Корпус",density,CompactBody,s,"Охватывает вращающееся кольцо; торцевая плита 4 × М3 под инструмент.");
    if(b.Document.ReferenceGripper)AddToolGeometry(b,j,RobotMath.Translation(0,0,faceTop+4)*axis,28,3.4,4);return;}
   var gc=CompactGeometry(child);var ca=child.Axis;var childAxis=RobotMath.Frame(ca);double dot=Vector3D.DotProduct(j.Axis,ca);
   var childToJ=childAxis*RobotMath.Translation(end.X,end.Y,end.Z)*inverse;var co=childToJ.Transform(new Point3D(0,0,0));bool cVertical=Math.Abs(ca.Z)>.9;
   if(Math.Abs(dot)>.98){ // зигзаг: полая балка сбоку от бочек
    AddRaw(b,j,"sleeve","Гильза выхода · хомут на кольце",axis,false,"Корпус",density,CompactBody,sleeve(faceTop));
    ArmBeam(b,j,axis,"link",co.X,co.Y,Math.Max(r,Rb(gc)),faceTop,faceTop+ArmBox,0,true,density,"Звено "+j.Name.Split('·')[0].Trim()+"→"+child.Name.Split('·')[0].Trim());return;}
   if(vertical&&!cVertical){ // Т-образный узел: гильза поднимается вверх и врастает в горизонтальный стакан следующего привода
    double top=co.Z-Rb(gc)+ArmWall+1;AddRaw(b,j,"sleeve","Т-узел · вертикальная гильза до стакана "+child.Name.Split('·')[0].Trim(),axis,false,"Корпус",density,CompactBody,sleeve(top));return;}
   if(!vertical&&cVertical){ // балка вверх до вертикального стакана следующего привода
    AddRaw(b,j,"sleeve","Гильза выхода · хомут на кольце",axis,false,"Корпус",density,CompactBody,sleeve(faceTop));
    double l=Math.Sqrt(co.X*co.X+co.Y*co.Y);double cupBottom=l+gc.CapEnd+4;ArmBeam(b,j,axis,"link",co.X,co.Y,r,faceTop,faceTop+ArmBox,cupBottom,true,density,"Звено "+j.Name.Split('·')[0].Trim()+"→"+child.Name.Split('·')[0].Trim());
    // оранжевое кольцо-шов на следующем приводе — как у образца
    return;}
   AddRaw(b,j,"sleeve","Гильза выхода",axis,false,"Корпус",density,CompactBody,sleeve(faceTop));ArmBeam(b,j,axis,"link",co.X,co.Y,r,faceTop,faceTop+ArmBox,0,false,density,"Звено");
  }

  static CadLoop TransformLoop(CadLoop loop,Matrix3D m){if(loop.Circle){var c=m.Transform(new Point3D(loop.X,loop.Y,0));return CadLoop.Round(c.X,c.Y,loop.R);}return CadLoop.Polygon(loop.Points.Select(p=>{var t=m.Transform(new Point3D(p.X,p.Y,0));return P(t.X,t.Y);}).ToArray());}

  // Отсекает контур полуплоскостью: оставляет точки с проекцией на (nx,ny) не больше limit.
  static CadLoop Clip(CadLoop loop,double nx,double ny,double limit){var pts=loop.Circle?loop.Sample(96):loop.Points;var result=new List<PointF>();for(int i=0;i<pts.Length;i++){var a=pts[i];var c=pts[(i+1)%pts.Length];double da=a.X*nx+a.Y*ny-limit,dc=c.X*nx+c.Y*ny-limit;if(da<=0)result.Add(a);if((da<0&&dc>0)||(da>0&&dc<0)){double t=da/(da-dc);result.Add(P(a.X+(c.X-a.X)*t,a.Y+(c.Y-a.Y)*t));}}return CadLoop.Polygon(result.ToArray());}

  public static double LoopRadius(CadLoop loop){if(loop.Circle)return Math.Sqrt(loop.X*loop.X+loop.Y*loop.Y)+loop.R;return loop.Points.Max(p=>Math.Sqrt((double)p.X*p.X+(double)p.Y*p.Y));}

  // Оранжевая полоса-накладка 1,2 мм на наружной стороне звена между хомутом и гнездом.
  static void AddStripe(RobotBuild b,RobotJoint j,Matrix3D axis,double dx,double dy,double from,double to,double r,CadLoop light,double top,double density){
   if(to-from<2*r*.6||r<6)return;double a=from+r*.0,c=to-r*.0;var outline=Stadium(dx*(from+r),dy*(from+r),dx*Math.Max(from+r,to-r),dy*Math.Max(from+r,to-r),r);var holes=new List<CadLoop>();
   if(light!=null){var h=CadLoop.Round(light.X,light.Y,light.R+2);var bb=outline.Bounds();holes.Add(h);}
   AddRaw(b,j,"link_stripe","Накладка звена · 1,2 мм · оранжевый PETG",axis,false,"Корпус",density,CompactAccent,new[]{new CadSection(top,top+1.2,outline,holes)},"Декоративная накладка на клею; не несёт нагрузки.");
  }

  // Двухпальцевый захват — общая геометрия для эталонного и компактного варианта.
  static void AddToolGeometry(RobotBuild b,RobotJoint j,Matrix3D local,double boltCircle,double boltDiameter,int bolts){
   double diameter=boltCircle+10;var adapter=Round("Адаптер захвата · совпадающий крепёж",diameter,4,12,0);adapter.Holes.AddRange(Pattern(boltCircle/2,boltDiameter,bolts,Math.PI/4));var e=Add(b,j,"tool_adapter",adapter,local,false,"Инструмент",true,1270);e.Part.Color=Color.FromArgb(37,39,43);
   var palm=Box("Захват · компоновочный корпус",60,28,4,30);e=Add(b,j,"tool_palm",palm,local,false,"Инструмент",true,1270);e.Part.Color=Color.FromArgb(37,39,43);
   double opening=b.Document.GripperOpening;
   for(int side=-1;side<=1;side+=2){var carriage=Box("Захват · ползун",6,22,34,8);carriage.X=side*(opening/2+3);e=Add(b,j,"tool_carriage_"+side,carriage,local,false,"Инструмент",false,7850);e.Part.Color=Color.FromArgb(70,74,79);
    var finger=Box("Захват · палец",4,12,42,14);finger.X=side*(opening/2+2);e=Add(b,j,"tool_jaw_"+side,finger,local,false,"Инструмент",true,1270);e.Part.Color=Color.FromArgb(37,39,43);
    var tip=Box("Захват · наружная часть пальца",3,12,56,8);tip.X=side*(opening/2+2.5);e=Add(b,j,"tool_tip_"+side,tip,local,false,"Инструмент",true,1270);e.Part.Color=Color.FromArgb(37,39,43);
    var pad=Box("Захват · контактная накладка",1,12,56,8);pad.X=side*(opening/2+.5);e=Add(b,j,"tool_pad_"+side,pad,local,false,"Инструмент",true,1100);e.Part.Color=CompactAccent;}
   foreach(var item in b.Entries.Values.Where(p=>p.JointId==j.Id&&(p.Id.Contains("_tool_carriage_")||p.Id.Contains("_tool_jaw_")||p.Id.Contains("_tool_tip_")||p.Id.Contains("_tool_pad_")))){item.GripperSide=item.Id.EndsWith("_-1")?-1:1;item.GripperReferenceOpening=opening;item.GripperSlide=item.Local.Transform(new Vector3D(item.GripperSide,0,0));}
   b.Notes.Add("Двухпальцевый захват — редактируемая компоновочная модель с совпадающими отверстиями адаптера. Привод пальцев, усилие зажима и его крепёж ещё не рассчитаны.");
  }

  // Расстановка суставов (7.0.4): длины звеньев сохраняются, смещения по осям считаются от размеров приводов.
  public static void CompactLayout(RobotDocument doc){TubeLayout(doc);}
  // 7.0.4: раскладка балок (не используется с 7.0.5, оставлена для истории)
  public static void BeamLayout(RobotDocument doc){
   var ordered=doc.Ordered();if(ordered.Count==0)return;
   var root=ordered[0];if(Compact(root)&&Math.Abs(root.Axis.Z)>.9){var g=CompactGeometry(root);root.OffsetX=0;root.OffsetY=0;root.OffsetZ=-g.CapEnd+6+ArmColumn;}
   foreach(var j in ordered){var child=doc.Joints.FirstOrDefault(c=>c.ParentId==j.Id);if(!Compact(j))continue;var g=CompactGeometry(j);
    if(child==null){var tool=j.Axis*(ArmGap+4+(doc.ReferenceGripper?60:10));j.EndX=tool.X;j.EndY=tool.Y;j.EndZ=tool.Z;continue;}
    var gc=CompactGeometry(child);var a=j.Axis;var ca=child.Axis;var end=new Vector3D(j.EndX,j.EndY,j.EndZ);var planar=end-a*Vector3D.DotProduct(end,a);double L=planar.Length;
    bool jVertical=Math.Abs(a.Z)>.9,cVertical=Math.Abs(ca.Z)>.9;double dot=Vector3D.DotProduct(a,ca);Vector3D result;
    if(Math.Abs(dot)>.98){var dir=L>1e-6?planar/L:new Vector3D(0,0,1);double min=Rb(g)+Rb(gc)+4;double axial=dot<0?ArmGap+gc.CapEnd:ArmGap+ArmBox-gc.CapEnd;result=a*axial+dir*Math.Max(L,min);}
    else if(jVertical&&!cVertical)result=a*(Rb(gc)+8)+ca*(-gc.CapEnd/2);
    else if(!jVertical&&cVertical){double h=Math.Max(Vector3D.DotProduct(end,ca),Rb(g)+(-gc.CapEnd)+8);result=ca*h+a*(ArmGap+ArmBox/2);}
    else result=end;
    j.EndX=result.X;j.EndY=result.Y;j.EndZ=result.Z;child.OffsetX=0;child.OffsetY=0;child.OffsetZ=0;}
  }
  const double ArmColumn=40;

 }
}
