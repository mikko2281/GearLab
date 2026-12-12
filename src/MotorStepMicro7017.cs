using System;using System.Linq;using System.Windows.Media.Media3D;

namespace GearLab {

 // 7.0.18: вал мотора из STEP — отдельная сетка, чтобы в анимации он вращался вместе со входом.
 // Тело 2 STEP («передняя крышка, бурт и вал») делится по треугольникам: всё, что целиком внутри R вала + 0,12 мм, — вал.
 public static class MotorStepShaft {
  static SceneMesh shaft,cover;
  static void Split(){if(shaft!=null)return;var m=MotorStepModel.Mesh(2);double limit=MotorStepModel.Shaft/2+.12;Func<int,bool> inside=i=>{var v=m.Points[i];return Math.Sqrt(v.X*v.X+v.Y*v.Y)<limit;};
   var a=new System.Collections.Generic.List<int>();var b=new System.Collections.Generic.List<int>();for(int t=0;t+2<m.Indices.Length;t+=3){bool s=inside(m.Indices[t])&&inside(m.Indices[t+1])&&inside(m.Indices[t+2]);(s?a:b).AddRange(new[]{m.Indices[t],m.Indices[t+1],m.Indices[t+2]});}
   shaft=Pack(m,a);cover=Pack(m,b);}
  static SceneMesh Pack(SceneMesh m,System.Collections.Generic.List<int> tri){var map=new System.Collections.Generic.Dictionary<int,int>();var pts=new System.Collections.Generic.List<Point3D>();var nor=new System.Collections.Generic.List<Vector3D>();var idx=new int[tri.Count];for(int k=0;k<tri.Count;k++){int o=tri[k],n;if(!map.TryGetValue(o,out n)){n=pts.Count;map[o]=n;pts.Add(m.Points[o]);nor.Add(m.Normals!=null&&o<m.Normals.Length?m.Normals[o]:new Vector3D(0,0,1));}idx[k]=n;}return new SceneMesh{Points=pts.ToArray(),Normals=nor.ToArray(),Indices=idx};}
  public static SceneMesh Shaft(){Split();return shaft;}
  public static SceneMesh Cover(){Split();return cover;}
  public static bool IsShaft(CadPart part){return part!=null&&part.MeshOverride!=null&&part.MeshOverride==Shaft();}
  public static bool IsCover(CadPart part){return part!=null&&part.MeshOverride!=null&&part.MeshOverride==Cover();}
 }

 public sealed partial class CadBuilder {

  // 7.0.17: в Micro-компоновках (циклоида, планетарный, ПТК) вместо габаритной болванки показывается 3D-модель мотора NEMA 17
  // из STEP пользователя (MotorStepModel, те же 6 тел, что в «Робототехнике»). Ид основного тела прежний (…MOTOR_REFERENCE),
  // остальные тела — …MOTOR_REFERENCE_REAR/FRONT/CONN1–3. Сечения статора оставлены (габарит), но в координатах мотора:
  // торец мотора — z=0 модели STEP, положение задаёт Placement.
  public static bool StepMotorFits(Parameters p){return p.MotorFrame>=41&&p.MotorFrame<=43.5&&p.MotorMount>=30.5&&p.MotorMount<=31.8&&p.MotorPilot>=21.5&&p.MotorPilot<=22.5;}
  public static bool MicroLayout(Parameters p){return (p.Kind==0||p.Kind==3||p.Kind==4)&&p.CycloidLayout==1;}

  void MotorFromStep(){if(Drive710.Is23(p)){
    var motor23=model.Parts.FirstOrDefault(x=>x.Reference&&x.Id.EndsWith("MOTOR_REFERENCE"));
    if(motor23==null)return;
    if(MicroLayout(p)||p.Kind==0)Drive741.Attach(motor23);else Drive741.Mount(model,p,motor23);return;}if(!MicroLayout(p)||!StepMotorFits(p))return;var body=model.Parts.FirstOrDefault(q=>q.Reference&&q.Id.EndsWith("MOTOR_REFERENCE")&&q.MeshOverride==null&&q.Sections.Count>0);if(body==null)return;
   double face=body.Sections[0].Top;foreach(var s in body.Sections){s.Bottom-=face;s.Top-=face;}body.Placement.Translate(new Vector3D(0,0,face));
   body.MeshOverride=MotorStepModel.Mesh(0);body.Label=MotorStepModel.Names[0];body.Color=MotorStepModel.Colors[0];body.Note="3D-модель мотора из "+MotorStepModel.Source+" (6 тел: статор, крышки, вал, разъём). Только для вида и STEP; размеры посадки редуктора — из параметров мотора (вал Ø"+Engine.F(p.Shaft)+", бурт Ø"+Engine.F(p.MotorPilot)+").";
   int index=model.Parts.IndexOf(body);
   for(int i=1;i<MotorStepModel.Count;i++){var mesh=MotorStepModel.Mesh(i);var part=new CadPart(body.Id+"_"+MotorStepModel.Keys[i].Substring(6).ToUpperInvariant(),MotorStepModel.Names[i],"reference",MotorStepModel.Colors[i]){MeshOverride=mesh,Reference=true,Placement=body.Placement};
    double x0=mesh.Points.Min(v=>v.X),x1=mesh.Points.Max(v=>v.X),y0=mesh.Points.Min(v=>v.Y),y1=mesh.Points.Max(v=>v.Y),z0=mesh.Points.Min(v=>v.Z),z1=mesh.Points.Max(v=>v.Z);
    part.Sections.Add(new CadSection(z0,Math.Max(z1,z0+.01),CadLoop.Polygon(new[]{new System.Drawing.PointF((float)x0,(float)y0),new System.Drawing.PointF((float)x1,(float)y0),new System.Drawing.PointF((float)x1,(float)y1),new System.Drawing.PointF((float)x0,(float)y1)}),null));
    part.Note="Тело "+(i+1)+" из "+MotorStepModel.Source+".";if(i==2){part.MeshOverride=MotorStepShaft.Cover();part.Note+=" Вал вынесен отдельно (вращается в анимации).";}model.Parts.Insert(index+i,part);}
   // 7.0.18: вал мотора — отдельная деталь, вращается со входом редуктора. В STEP вал остаётся в составе тела 2 (точное тело из файла).
   var front=model.Parts.First(q=>MotorStepShaft.IsCover(q));var sm=MotorStepShaft.Shaft();var shaftPart=new CadPart(body.Id+"_SHAFT","Мотор NEMA 17 · вал (STEP, вращается)","reference",System.Drawing.Color.FromArgb(205,210,216)){MeshOverride=sm,Reference=true,Placement=body.Placement};double r=sm.Points.Max(v=>Math.Sqrt(v.X*v.X+v.Y*v.Y));shaftPart.Sections.Add(new CadSection(sm.Points.Min(v=>v.Z),sm.Points.Max(v=>v.Z),CadLoop.Round(0,0,r),null));shaftPart.Note="Вал мотора из "+MotorStepModel.Source+": вращается вместе с входом редуктора.";model.Parts.Insert(model.Parts.IndexOf(front)+1,shaftPart);}
 }
}
