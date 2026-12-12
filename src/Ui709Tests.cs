using System;using System.IO;using System.Linq;using System.Collections.Generic;using System.Drawing;
namespace GearLab {
 // 7.0.9: вал мотора зацепляет печатный эксцентриковый вал. Отверстие с лыской под реальный вал NEMA 17 (Ø5, лыска 2,0 от оси)
 // и в отдельном редукторе Micro, и в роботе; старые проекты с круглым отверстием обновляются при открытии.
 public static class Ui709Tests {
  static readonly List<string> lines=new List<string>();static int failures;
  static void Check(bool ok,string name){lines.Add((ok?"PASS ":"FAIL ")+name);if(!ok)failures++;}
  // Профиль вала мотора на высоте h над торцем. real=false — вал из STEP (Ø4,65, лыска 1,725 с 3,67 мм), real=true — реальный NEMA 17 (Ø5, лыска 2,0 с 9 мм).
  public static IEnumerable<PointF> ShaftProfile(double h,bool real){double r=real?MotorStepModel.NemaShaft/2:MotorStepModel.Shaft/2,flat=real?MotorStepModel.NemaFlat:MotorStepModel.ShaftFlat,start=real?9:MotorStepModel.FlatStart,end=real?MotorStepModel.NemaShaftLength:MotorStepModel.FlatEnd,len=real?MotorStepModel.NemaShaftLength:MotorStepModel.ShaftLength;
   if(h<0||h>len)yield break;bool cut=h>=start&&h<=end;for(int i=0;i<96;i++){double a=2*Math.PI*i/96,x=r*Math.Cos(a),y=r*Math.Sin(a);if(cut&&x>flat)x=flat;yield return new PointF((float)x,(float)y);}}
  static bool Inside(CadLoop loop,double x,double y){return loop.Circle?Math.Sqrt((x-loop.X)*(x-loop.X)+(y-loop.Y)*(y-loop.Y))<loop.R:loop.Contains(x,y);}
  // Наибольший угол, на который вал с лыской проворачивается в отверстии до упора (вал по центру). 360 — не упирается.
  public static double FreeRotation(CadLoop bore,bool real){var pts=ShaftProfile(15,real).ToArray();for(double deg=.1;deg<=360;deg+=.1){double a=deg*Math.PI/180,c=Math.Cos(a),s=Math.Sin(a);if(pts.Any(p=>!Inside(bore,p.X*c-p.Y*s,p.X*s+p.Y*c)))return deg-.1;}return 360;}
  static Result Model(Parameters p){var r=Engine.Calculate(Engine.Clone(p));r.Model=CadBuilder.Build(r);return r;}
  static void ShaftFit(string name,Parameters p,double face){
   var r=Model(p);Check(r.Valid&&r.Model.Valid,name+": builds "+string.Join("|",r.Model.Errors.Take(1)));if(!r.Model.Valid)return;
   var shaft=r.Model.Parts.First(q=>q.Id.Contains("ECCENTRIC_SHAFT"));var bores=shaft.Sections.Select(s=>new{S=s,B=s.Holes.FirstOrDefault(o=>Inside(o,0,0))}).ToList();
   Check(bores.All(b=>b.B!=null),name+": eccentric shaft has a bore over its whole length");
   var d=bores.Where(b=>!b.B.Circle).ToList();
   Check(d.Count>0&&Math.Abs(d.Min(b=>b.S.Bottom)-(face+MotorStepModel.NemaFlatStart))<1e-6,name+": bore has a flat from "+Engine.F(MotorStepModel.NemaFlatStart)+" mm above the motor face");
   double rb=p.Shaft/2+p.ShaftClearance;Check(bores.Where(b=>b.B.Circle).All(b=>Math.Abs(b.B.R-rb)<1e-6)&&Math.Abs(rb-2.65)<1e-6,name+": round part Ø"+Engine.F(2*rb)+" (Ø5 shaft + 0.15 per side)");
   bool fits=true;double gap=double.MaxValue,len=0;string where="";
   foreach(var b in bores){for(double z=Math.Max(b.S.Bottom,face);z<=Math.Min(b.S.Top,face+MotorStepModel.NemaShaftLength);z+=.25)foreach(var real in new[]{true,false})foreach(var pt in ShaftProfile(z-face,real)){if(!Inside(b.B,pt.X,pt.Y)){fits=false;where=(real?"real":"STEP")+" z "+Engine.F(z-face);}}
    if(!b.B.Circle){double lo=Math.Max(b.S.Bottom-face,9),hi=Math.Min(b.S.Top-face,MotorStepModel.NemaShaftLength);if(hi>lo)len+=hi-lo;}}
   Check(fits,name+": real Ø5 NEMA 17 shaft and the STEP model shaft slide in "+where);
   if(d.Count==0)return;var bore=d[0].B;double real5=FreeRotation(bore,true),model=FreeRotation(bore,false);
   Check(real5<=8,name+": real NEMA 17 shaft catches the flat after "+Engine.F(real5)+"° (does not spin)");
   Check(model<=30,name+": STEP model shaft also catches after "+Engine.F(model)+"°");
   Check(len>=10,name+": flat engagement "+Engine.F(len)+" mm");
   double wall=double.MaxValue;foreach(var b in bores){var pts=b.B.Circle?Enumerable.Range(0,64).Select(i=>new PointF((float)(b.B.R*Math.Cos(i*Math.PI/32)),(float)(b.B.R*Math.Sin(i*Math.PI/32)))).ToArray():b.B.Points;foreach(var q in pts){double dist=b.S.Outer.Circle?b.S.Outer.R-Math.Sqrt((q.X-b.S.Outer.X)*(q.X-b.S.Outer.X)+(q.Y-b.S.Outer.Y)*(q.Y-b.S.Outer.Y)):1;wall=Math.Min(wall,dist);}}
   Check(wall>=.8,name+": thinnest printed wall "+Engine.F(wall)+" mm");
   var printed=PrintExport.Select(r.Model,null);var ps=printed.Parts.FirstOrDefault(q=>q.Id.Contains("ECCENTRIC_SHAFT"));Check(ps!=null&&ps.Sections.Any(s=>s.Holes.Any(o=>!o.Circle&&Inside(o,0,0))),name+": printed eccentric shaft keeps the flat");
  }
  public static int Run(string folder){Directory.CreateDirectory(folder);
   try{
    Check(ReleaseSupport.Version==typeof(MainForm).Assembly.GetName().Version.ToString(3),"release matches assembly");
    var p=MicroPreset.Starter();Check(Math.Abs(p.ShaftFlat-2)<1e-9&&Math.Abs(p.ShaftClearance-.15)<1e-9&&Math.Abs(p.Shaft-5)<1e-9,"new Micro reducer: Ø5 shaft with flat 2.0 and clearance 0.15 by default");
    ShaftFit("micro 20:1",p,-p.MicroAdapterHeight);
    foreach(int ratio in new[]{9,30}){var q=MicroPreset.Starter();q.Ratio=ratio;if(Engine.FitOverall(q))ShaftFit("micro "+ratio+":1",q,-q.MicroAdapterHeight);}
    var round=MicroPreset.Starter();round.ShaftFlat=0;var rr=Model(round);var rb=rr.Model.Parts.First(q=>q.Id.Contains("ECCENTRIC_SHAFT")).Sections.Select(s=>s.Holes.First(o=>Inside(o,0,0))).First();
    Check(FreeRotation(rb,true)>=360,"control: with a round bore (as printed in 7.0.8) the shaft spins freely — the check detects it");
    // Старые проекты: круглое отверстие без зазора → лыска и зазор; явный выбор «0 — круглый» с зазором сохраняется.
    var legacy=MicroPreset.Starter();legacy.ShaftFlat=0;legacy.ShaftClearance=0;var up=ReleaseSupport.Parse(ReleaseSupport.Serialize(legacy));Check(Math.Abs(up.ShaftFlat-2)<1e-9&&Math.Abs(up.ShaftClearance-.15)<1e-9,"old Micro project (round bore, no clearance) opens with the flat");
    var chosen=MicroPreset.Starter();chosen.ShaftFlat=0;var keep=ReleaseSupport.Parse(ReleaseSupport.Serialize(chosen));Check(keep.ShaftFlat==0&&Math.Abs(keep.ShaftClearance-.15)<1e-9,"explicit round bore (flat 0, clearance kept) is respected");
    // Робот.
    var doc=Ui703Tests.Example();foreach(var j in doc.Ordered()){var q=j.ReducerSettings;Check(Math.Abs(q.Shaft-5)<1e-9&&Math.Abs(q.ShaftFlat-2)<1e-9,j.Name.Split('·')[0].Trim()+": robot reducer bore for Ø5 shaft with flat 2.0");}
    var j1=doc.Ordered()[1];var g=RobotCad.CompactGeometry(j1);ShaftFit("robot "+j1.Name.Split('·')[0].Trim(),j1.ReducerSettings,g.MotorFace+g.Top);
    var old=Ui703Tests.Example();foreach(var j in old.Joints){j.ReducerSettings.Shaft=MotorStepModel.Shaft;j.ReducerSettings.ShaftFlat=MotorStepModel.ShaftFlat;}var reopened=RobotDocument.Parse(old.Serialize());
    Check(reopened.Joints.All(j=>Math.Abs(j.ReducerSettings.Shaft-5)<1e-9&&Math.Abs(j.ReducerSettings.ShaftFlat-2)<1e-9),"7.0.7 robot project (bore by the simplified STEP shaft Ø4.66) opens with the real Ø5 bore");
    var build=RobotCad.Build(doc);Check(build.Model.Errors.Count==0,"robot builds");Check(RobotSolver.CheckRange(build,24).PotentialCollisions==0,"robot: no collisions");
    lines.Add((failures==0?"PASS ":"FAIL ")+lines.Count+" assertions");File.WriteAllLines(Path.Combine(folder,"ui709-results.txt"),lines);return failures==0?0:1;}
   catch(Exception ex){lines.Add("ERROR "+ex);File.WriteAllLines(Path.Combine(folder,"ui709-results.txt"),lines);return 1;}}
 }
}
