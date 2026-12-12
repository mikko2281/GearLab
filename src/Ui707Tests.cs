using System;using System.IO;using System.Linq;using System.Collections.Generic;using System.Drawing;using System.Windows.Media.Media3D;
namespace GearLab {
 // 7.0.7: крепёж корпуса M2…M5 (мотор всегда M3), эксцентриковый вал в экспорте для печати, посадка вала на NEMA 17.
 public static class Ui707Tests {
  static readonly List<string> lines=new List<string>();static int failures;
  static void Check(bool ok,string name){lines.Add((ok?"PASS ":"FAIL ")+name);if(!ok)failures++;}
  static double EdgeDistance(CadLoop loop,double x,double y){if(loop.Circle)return Math.Abs(Math.Sqrt((x-loop.X)*(x-loop.X)+(y-loop.Y)*(y-loop.Y))-loop.R);double best=double.MaxValue;var p=loop.Points;for(int i=0;i<p.Length;i++){var a=p[i];var c=p[(i+1)%p.Length];double dx=c.X-a.X,dy=c.Y-a.Y,l2=dx*dx+dy*dy;double t=l2<1e-12?0:Math.Max(0,Math.Min(1,((x-a.X)*dx+(y-a.Y)*dy)/l2));double ex=a.X+dx*t-x,ey=a.Y+dy*t-y;best=Math.Min(best,Math.Sqrt(ex*ex+ey*ey));}return best;}
  static bool Inside(CadLoop loop,double x,double y){return loop.Circle?Math.Sqrt((x-loop.X)*(x-loop.X)+(y-loop.Y)*(y-loop.Y))<loop.R:loop.Contains(x,y);}
  // Профиль вала мотора на высоте h над торцем: круг R2,33, выше начала лыски — с лыской 1,725 мм от оси по +X.
  static IEnumerable<PointF> MotorShaft(double h){return Ui709Tests.ShaftProfile(h,false);}
  // 7.0.9: реальный вал NEMA 17 — Ø5, лыска 2,0 от оси с 9 мм от торца до конца (24 мм).
  static IEnumerable<PointF> RealShaft(double h){return Ui709Tests.ShaftProfile(h,true);}
  static Result Model(Parameters p){var r=Engine.Calculate(Engine.Clone(p));r.Model=CadBuilder.Build(r);return r;}
  static double Radius(CadPart part){return part.Sections.Max(s=>{var b=s.Outer.Bounds();return Math.Max(b[1]-b[0],b[3]-b[2])/2;});}
  public static int Run(string folder){Directory.CreateDirectory(folder);
   try{
    Check(ReleaseSupport.Version==typeof(MainForm).Assembly.GetName().Version.ToString(3),"release matches assembly");
    // Крепёж корпуса меняется, винты мотора — нет.
    var probe=Ui703Tests.Example();var j0=probe.Ordered()[1];
    foreach(double d in new[]{2.0,2.5,3}){var p=Engine.Clone(j0.ReducerSettings);p.ModelBolt=d;var r=Model(p);
     var tie=r.Model.Parts.Where(q=>q.Id.Contains("FRAME_TIE_ROD")).ToList();var motor=r.Model.Parts.Where(q=>q.Id.Contains("MOTOR_SCREW")).ToList();
     Check(r.Valid&&r.Model.Valid,"micro reducer builds with M"+Engine.F(d)+": "+string.Join("|",r.Model.Errors.Take(1)));
     Check(tie.Count==6&&tie.All(q=>Math.Abs(q.Sections.Min(s=>{var b=s.Outer.Bounds();return (b[1]-b[0])/2;})-d/2)<.01),"M"+Engine.F(d)+": tie rods follow the housing size");
     Check(motor.Count==4&&motor.All(q=>Math.Abs(q.Sections.Min(s=>{var b=s.Outer.Bounds();return (b[1]-b[0])/2;})-1.5)<.01)&&motor.All(q=>q.Label.Contains("M3")),"M"+Engine.F(d)+": motor screws stay M3");
     var basePart=r.Model.Parts.First(q=>q.Id.Contains("MICRO_FIXED_BASE"));double h=MotorStepModel.BoltPitch/2;
     Check(new[]{-1,1}.All(sx=>new[]{-1,1}.All(sy=>basePart.Sections.Where(s=>s.Outer.Contains(sx*h,sy*h)||(s.Outer.Circle&&Math.Sqrt(2)*h<s.Outer.R)).All(s=>s.Holes.Any(o=>o.Circle&&Math.Sqrt((o.X-sx*h)*(o.X-sx*h)+(o.Y-sy*h)*(o.Y-sy*h))+1.5<=o.R+1e-6)))),"M"+Engine.F(d)+": M3 motor screws pass the base at pitch 31.4");}
    var outcome=new Dictionary<double,string>();
    foreach(double d in RobotCad.HousingBoltSizes){var doc=Ui703Tests.Example();string error=null;try{RobotCad.ApplyHousingBolt(doc,d);RobotCad.CompactLayout(doc);}catch(Exception err){error=err.Message;}outcome[d]=error;
     if(error!=null){Check(error.Contains("M"+Engine.F(d))&&error.Contains("J"),"M"+Engine.F(d)+" refused with a clear reason: "+error.Split('\n')[0]);continue;}
     var build=RobotCad.Build(doc);Check(doc.Validate().Count==0&&build.Model.Errors.Count==0,"M"+Engine.F(d)+": robot rebuilds");
     Check(doc.HousingBolt==d&&doc.Joints.All(j=>j.BoltDiameter==d&&j.ReducerSettings.ModelBolt==d),"M"+Engine.F(d)+": every joint and reducer uses it");
     Check(doc.Joints.All(j=>Math.Abs(j.ReducerSettings.MotorMount-31.4)<1e-9),"M"+Engine.F(d)+": motor mount unchanged (31.4, M3)");
     var screws=build.Entries.Values.Where(e=>e.Id.Contains("_base_screw_")&&!e.Id.EndsWith("_head")).ToList();Check(screws.Count==4&&screws.All(e=>Math.Abs(e.Shape.Diameter-d)<1e-9),"M"+Engine.F(d)+": base screws and holes resized");
     var tool=build.Entries.Values.Where(e=>e.Id.Contains("_tool_screw_")&&!e.Id.EndsWith("_head")).ToList();Check(tool.Count==4&&tool.All(e=>Math.Abs(e.Shape.Diameter-d)<1e-9),"M"+Engine.F(d)+": tool flange screws resized");
     var motorScrews=build.Entries.Values.Where(e=>e.Part.Label.Contains("винт мотора")).ToList();Check(motorScrews.Count==24&&motorScrews.All(e=>e.Part.Label.Contains("M3")),"M"+Engine.F(d)+": 24 motor screws stay M3");}
    Check(new[]{2.0,2.5,3}.All(d=>outcome[d]==null),"M2, M2.5, M3 are accepted by the Ø42 micro reducers");/* 7.0.10: M4 принимается (гнёзда гаек гранью к оси, гайка ISO 4032 7 мм), M5 — нет */Check(outcome[4]==null,"M4 is accepted since 7.0.10");Check(outcome[5]!=null&&outcome[5].Contains("максимум M4"),"M5 is refused and the largest size that fits (M4) is named");
    // Экспорт для печати содержит эксцентриковые валы.
    var ex=Ui703Tests.Example();var eb=RobotCad.Build(ex);var print=eb.ForExport(true,null);var shafts=print.Parts.Where(q=>(q.SourceId??q.Id).Contains("ECCENTRIC_SHAFT")).ToList();
    Check(shafts.Count==6,"print export includes 6 eccentric shafts");string zip=Path.Combine(folder,"robot_print.zip");PrintExport.Zip(print,zip);
    using(var z=System.IO.Compression.ZipFile.OpenRead(zip)){var names=z.Entries.Select(e=>e.FullName).ToList();var ids=shafts.Select(q=>q.Id).ToList();Check(ids.All(id=>names.Any(nm=>nm.Contains(id))),"print ZIP has the 6 eccentric shaft STL files ("+names.Count+" files)");}
    // Посадка эксцентрикового вала на вал NEMA 17.
    foreach(var j in ex.Ordered()){string n=j.Name.Split('·')[0].Trim();var p=j.ReducerSettings;Check(p.ShaftFlat>0&&p.ShaftClearance>=.1,n+": bore with flat and print clearance ("+Engine.F(p.ShaftClearance)+")");
     var r=Model(p);var g=RobotCad.CompactGeometry(j);double face=g.MotorFace+g.Top;var shaft=r.Model.Parts.First(q=>q.Id.Contains("ECCENTRIC_SHAFT"));
     double minGap=double.MaxValue,minWall=double.MaxValue,flatLen=0;bool fits=true;string where="";
     foreach(var s in shaft.Sections){var bore=s.Holes.FirstOrDefault(o=>Inside(o,0,0));if(bore==null){fits=false;where="no bore z "+Engine.F(s.Bottom);continue;}
      for(double z=Math.Max(s.Bottom,face);z<=Math.Min(s.Top,face+MotorStepModel.NemaShaftLength);z+=.25){foreach(var pt in MotorShaft(z-face).Concat(RealShaft(z-face))){if(z-face>MotorStepModel.ShaftLength&&Math.Abs(Math.Sqrt(pt.X*pt.X+pt.Y*pt.Y)-MotorStepModel.Shaft/2)<.05)continue;if(!Inside(bore,pt.X,pt.Y)){fits=false;where="z "+Engine.F(z-face);}else minGap=Math.Min(minGap,EdgeDistance(bore,pt.X,pt.Y));}}
      if(!bore.Circle){double lo=Math.Max(s.Bottom-face,MotorStepModel.NemaFlatStart),hi=Math.Min(s.Top-face,MotorStepModel.NemaShaftLength);if(hi>lo)flatLen+=hi-lo;}
      var pts=bore.Circle?Enumerable.Range(0,64).Select(i=>new PointF((float)(bore.R*Math.Cos(i*Math.PI/32)),(float)(bore.R*Math.Sin(i*Math.PI/32)))).ToArray():bore.Points;foreach(var q in pts)minWall=Math.Min(minWall,EdgeDistance(s.Outer,q.X,q.Y));}
     Check(fits,n+": NEMA 17 shaft (STEP model and real Ø5 with flat) slides through the bore "+where);Check(minGap>=.1,n+": radial clearance ≥ 0.1 mm everywhere ("+Engine.F(minGap)+")");
     Check(flatLen>=10,n+": flat engages over "+Engine.F(flatLen)+" mm");Check(minWall>=.8,n+": thinnest printed wall around the bore "+Engine.F(minWall)+" mm");}
    lines.Add((failures==0?"PASS ":"FAIL ")+lines.Count+" assertions");File.WriteAllLines(Path.Combine(folder,"ui707-results.txt"),lines);return failures==0?0:1;}
   catch(Exception ex){lines.Add("ERROR "+ex);File.WriteAllLines(Path.Combine(folder,"ui707-results.txt"),lines);return 1;}}
 }
}
