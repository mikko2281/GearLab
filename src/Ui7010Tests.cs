using System;using System.IO;using System.Linq;using System.Collections.Generic;
namespace GearLab {
 // 7.0.10: средние болты (стяжки) Micro меняются отдельно от крепежа корпуса: M3 ⇄ M4 и любой стандартный размер, который помещается.
 public static class Ui7010Tests {
  static readonly List<string> lines=new List<string>();static int failures;
  static void Check(bool ok,string name){lines.Add((ok?"PASS ":"FAIL ")+name);if(!ok)failures++;}
  static double MinRadius(CadLoop h){if(h.Circle)return Math.Max(0,Math.Sqrt(h.X*h.X+h.Y*h.Y)-h.R);var p=h.Points;double best=double.MaxValue;for(int i=0;i<p.Length;i++){var a=p[i];var c=p[(i+1)%p.Length];double dx=c.X-a.X,dy=c.Y-a.Y,l2=dx*dx+dy*dy,t=l2<1e-12?0:Math.Max(0,Math.Min(1,-(a.X*dx+a.Y*dy)/l2));double x=a.X+dx*t,y=a.Y+dy*t;best=Math.Min(best,Math.Sqrt(x*x+y*y));}return best;}
  static double Width(CadLoop o){var b=o.Bounds();return b[1]-b[0];}
  static Result Model(Parameters p){var r=Engine.Calculate(Engine.Clone(p));r.Model=CadBuilder.Build(r);return r;}
  static Result Micro(double bolt,out string error){var p=MicroPreset.Starter();p.ModelBolt=bolt;error=null;if(!Engine.FitOverall(p)){error="autofit";}try{var r=Model(p);if(!r.Valid||!r.Model.Valid)error=string.Join("; ",r.Errors.Concat(r.Model.Errors).Take(2));return r;}catch(Exception ex){error=ex.Message;return null;}}
  public static int Run(string folder){Directory.CreateDirectory(folder);
   try{
    Check(ReleaseSupport.Version==typeof(MainForm).Assembly.GetName().Version.ToString(3),"release matches assembly");
    Check(Fasteners.NutAF(3)==5.5&&Fasteners.NutAF(4)==7&&Fasteners.NutAF(2)==4&&Fasteners.HeadDiameter(3)==1.84*3&&Fasteners.HeadHeight(3)==.7*3,"fastener table: ISO 4032 nuts, M3 head unchanged");
    var baseline=Model(MicroPreset.Starter());var accepted=new List<double>();
    foreach(double d in Fasteners.Sizes){string error;var r=Micro(d,out error);string n="micro 20:1 middle bolts "+Fasteners.Name(d);
     if(error!=null){Check(d>=5,n+": refused with a reason: "+error);continue;}accepted.Add(d);var p=r.P;double fit=Math.Max(.05,p.Clearance);
     var tie=r.Model.Parts.Where(q=>q.Id.Contains("FRAME_TIE_ROD")).ToList();var nuts=r.Model.Parts.Where(q=>q.Id.Contains("FRAME_NUT")).ToList();var sleeves=r.Model.Parts.Where(q=>q.Id.Contains("FIXED_HOLLOW_PIN")).ToList();
     Check(tie.Count==6&&tie.All(q=>Math.Abs(Width(q.Sections.OrderBy(s=>s.Bottom).First().Outer)-d)<.01),n+": 6 tie bolts "+Fasteners.Name(d));
     Check(nuts.Count==6&&nuts.All(q=>{var o=q.Sections[0].Outer;var c=new[]{o.Points.Average(v=>v.X),o.Points.Average(v=>v.Y)};double inr=o.Points.Select((v,i)=>{var w=o.Points[(i+1)%6];return Math.Abs((w.X-v.X)*(c[1]-v.Y)-(w.Y-v.Y)*(c[0]-v.X))/Math.Sqrt((w.X-v.X)*(w.X-v.X)+(w.Y-v.Y)*(w.Y-v.Y));}).Min();return Math.Abs(2*inr-Fasteners.NutAF(d))<.01;}),n+": nuts "+Engine.F(Fasteners.NutAF(d))+" mm across flats (ISO 4032)");
     Check(sleeves.Count==6&&sleeves.All(q=>q.Sections.All(s=>s.Holes.Any(h=>h.Circle&&Math.Abs(h.R-d/2)<1e-6))),n+": sleeves bored for "+Fasteners.Name(d));
     var basePart=r.Model.Parts.First(q=>q.Id.Contains("MICRO_FIXED_BASE"));var pocket=basePart.Sections.Where(s=>s.Bottom>=-1e-9&&s.Top<=Fasteners.NutHeight(d)+1e-6).OrderBy(s=>s.Bottom).First().Holes.Where(h=>!h.Circle&&h.Points.Length==6).ToList();
     Check(pocket.Count==6&&pocket.All(h=>MinRadius(h)>=p.ModelInputBearingD/2+p.Web-1e-6),n+": nut pockets keep "+Engine.F(p.Web)+" mm to the central bearing seat (min R "+Engine.F(pocket.Count>0?pocket.Min(h=>MinRadius(h)):0)+")");
     var front=r.Model.Parts.First(q=>q.Id.Contains("MICRO_FIXED_FRONT"));double top=front.Sections.Max(s=>s.Top);var cb=front.Sections.Where(s=>s.Top>top-1e-6).SelectMany(s=>s.Holes.Where(h=>h.Circle&&h.R>d/2+.2&&Math.Sqrt(h.X*h.X+h.Y*h.Y)>1)).ToList();
     Check(cb.Count==6&&cb.All(h=>2*h.R>=Fasteners.HeadDiameter(d)+1e-6)&&tie.All(q=>q.Sections.Max(s=>s.Top)<=top+1e-6),n+": heads sit in counterbores Ø"+Engine.F(cb.Count>0?2*cb[0].R:0)+", flush with the top");
     var motor=r.Model.Parts.Where(q=>q.Id.Contains("MOTOR_SCREW")).ToList();Check(motor.Count==4&&motor.All(q=>q.Label.Contains("M3")),n+": 4 motor screws stay M3");
     Check(PrintExport.Select(r.Model,null).Parts.Count==6,n+": print export");
     if(d==3)Check(Math.Abs(p.OutputRadius-baseline.P.OutputRadius)<1e-9&&r.Model.Parts.Count==baseline.Model.Parts.Count,n+": M3 pin radius unchanged ("+Engine.F(p.OutputRadius)+")");
     if(d==4)Check(p.OutputRadius>=MicroPreset.TieBoltMinRadius(p)-1e-9&&p.OutputRadius<=MicroPreset.TieBoltMaxRadius(p)+1e-9,n+": pin radius moved to "+Engine.F(p.OutputRadius)+" (window "+Engine.F(MicroPreset.TieBoltMinRadius(p))+"…"+Engine.F(MicroPreset.TieBoltMaxRadius(p))+")");}
    Check(new[]{2.0,2.5,3,4}.All(accepted.Contains),"M2, M2.5, M3 and M4 fit the Ø42 Micro ("+string.Join(", ",accepted.Select(Fasteners.Name))+")");
    string bad;Micro(3.5,out bad);Check(bad!=null&&bad.Contains("стандартный размер"),"non-standard M3.5 is refused with the list of sizes");
    // Робот: свой размер средних болтов, корпус отдельно.
    var doc=Ui703Tests.Example();string before=string.Join("|",doc.Ordered().Select(j=>ReleaseSupport.Serialize(j.ReducerSettings)));
    RobotCad.ApplyReducerBolt(doc,4);var build=RobotCad.Build(doc);
    Check(doc.ReducerBolt==4&&doc.HousingBolt==3&&doc.Joints.All(j=>j.ReducerSettings.ModelBolt==4&&j.BoltDiameter==3),"robot: middle bolts M4, housing stays M3");
    Check(build.Model.Errors.Count==0&&RobotSolver.CheckRange(build,24).PotentialCollisions==0,"robot with M4 middle bolts builds without collisions");
    Check(build.Entries.Values.Count(e=>e.Part.Label.Contains("винт мотора")&&e.Part.Label.Contains("M3"))==24&&build.Entries.Values.Count(e=>e.Part.Label.Contains("стяжной винт M4"))==36,"robot: 36 middle bolts M4, 24 motor screws M3");
    RobotCad.ApplyReducerBolt(doc,3);Check(string.Join("|",doc.Ordered().Select(j=>ReleaseSupport.Serialize(j.ReducerSettings)))==before,"robot: M4 → back to M3 restores the reducers exactly");
    RobotCad.ApplyReducerBolt(doc,2);Check(doc.Joints.All(j=>j.ReducerSettings.ModelBolt==2)&&doc.HousingBolt==3,"robot: middle bolts M2 on their own");
    RobotCad.ApplyHousingBolt(doc,5);Check(doc.HousingBolt==5&&doc.Joints.All(j=>j.ReducerSettings.ModelBolt==2&&j.BoltDiameter==5),"robot: housing M5 does not touch middle bolts M2");
    string refused=null;try{RobotCad.ApplyReducerBolt(doc,0);}catch(Exception ex){refused=ex.Message;}Check(refused!=null&&refused.Contains("максимум M4")&&doc.ReducerBolt==2,"robot: middle bolts «as housing» with housing M5 refused, largest fit M4 named: "+(refused??"").Split('\n')[0]);
   }catch(Exception ex){lines.Add("ERROR "+ex);failures++;}
   try{var doc=Ui703Tests.Example();doc.ReducerBolt=2;var again=RobotDocument.Parse(doc.Serialize());Check(again.ReducerBolt==2,"robot project keeps the middle bolt size");
    var d2=Ui703Tests.Example();string fail=null;try{RobotCad.ApplyHousingBolt(d2,5);}catch(Exception ex){fail=ex.Message;}Check(fail!=null&&d2.HousingBolt==3&&d2.Joints.All(j=>j.ReducerSettings.ModelBolt==3),"housing M5 with middle bolts «as housing» is refused and nothing changes");}
   catch(Exception ex){lines.Add("ERROR "+ex);failures++;}
   lines.Add((failures==0?"PASS ":"FAIL ")+lines.Count+" assertions");File.WriteAllLines(Path.Combine(folder,"ui7010-results.txt"),lines);return failures==0?0:1;}
 }
}
