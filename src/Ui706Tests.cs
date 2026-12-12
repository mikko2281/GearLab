using System;using System.IO;using System.Linq;using System.Collections.Generic;using System.Windows.Media.Media3D;
namespace GearLab {
 // 7.0.6: настоящий мотор NEMA 17 из STEP пользователя: модель на месте болванки, совпадение крепежа, бурта и вала с редуктором, место в трубе.
 public static class Ui706Tests {
  static readonly List<string> lines=new List<string>();static int failures;
  static void Check(bool ok,string name){lines.Add((ok?"PASS ":"FAIL ")+name);if(!ok)failures++;}
  static bool Inside(CadLoop hole,double x,double y,double r){if(hole.Circle)return Math.Sqrt((hole.X-x)*(hole.X-x)+(hole.Y-y)*(hole.Y-y))+r<=hole.R+1e-6;if(!hole.Contains(x,y))return false;var pts=hole.Points;for(int i=0;i<pts.Length;i++){var a=pts[i];var c=pts[(i+1)%pts.Length];double dx=c.X-a.X,dy=c.Y-a.Y,l2=dx*dx+dy*dy;double t=l2<1e-12?0:Math.Max(0,Math.Min(1,((x-a.X)*dx+(y-a.Y)*dy)/l2));double ex=a.X+dx*t-x,ey=a.Y+dy*t-y;if(Math.Sqrt(ex*ex+ey*ey)<r-1e-6)return false;}return true;}
  static bool Solid(CadSection s,double x,double y,double r){bool inOuter=s.Outer.Circle?Math.Sqrt((s.Outer.X-x)*(s.Outer.X-x)+(s.Outer.Y-y)*(s.Outer.Y-y))-r<s.Outer.R:s.Outer.Contains(x,y);if(!inOuter)return false;return !s.Holes.Any(h=>Inside(h,x,y,r));}
  public static int Run(string folder){Directory.CreateDirectory(folder);
   try{
    Check(ReleaseSupport.Version==typeof(MainForm).Assembly.GetName().Version.ToString(3),"release matches assembly");
    for(int i=0;i<MotorStepModel.Count;i++){var m=MotorStepModel.Mesh(i);Check(m.Points.Length>0&&m.SignedVolume()>0,"STEP mesh "+i+" is closed ("+Engine.F(m.SignedVolume()/1000)+" cm3)");}
    var body=MotorStepModel.Mesh(0).Points.Concat(MotorStepModel.Mesh(1).Points).Concat(MotorStepModel.Mesh(2).Points).Where(p=>p.Z<=.01).ToList();
    Check(Math.Abs(body.Max(p=>p.X)-body.Min(p=>p.X)-41.9)<.05&&Math.Abs(-body.Min(p=>p.Z)-37.5)<.05,"STEP motor: 41.9 frame, 37.5 long");
    var shaft=MotorStepModel.Mesh(2).Points.Where(p=>p.Z>2.5).ToList();Check(Math.Abs(shaft.Max(p=>p.Z)-23.2)<.05&&shaft.Max(p=>Math.Sqrt(p.X*p.X+p.Y*p.Y))<2.4,"STEP shaft Ø4.66 × 23.2");
    var j0=new RobotJoint();j0.MotorTemplate=RobotMotorTemplate.STEPPERONLINE_по_вашему_STEP;j0.ApplyMotorTemplate();Check(Math.Abs(j0.MotorBoltPitch-31.4)<1e-9&&Math.Abs(j0.MotorShaft-4.66)<1e-9,"template uses STEP pitch 31.4 and shaft 4.66");
    var doc=Ui703Tests.Example();var build=RobotCad.Build(doc);Check(build.Model.Errors.Count==0,"example builds: "+string.Join("|",build.Model.Errors.Take(2)));
    foreach(var j in doc.Ordered()){string n=j.Name.Split('·')[0].Trim();RobotCadEntry e;
     Check(build.Entries.TryGetValue(j.Id+"_motor",out e)&&e.Part.MeshOverride!=null&&MotorStepModel.Keys.All(k=>build.Entries.ContainsKey(j.Id+"_"+k)),n+": real motor model (6 STEP bodies) instead of a block");
     Check(Math.Abs(build.Mass(e)-j.MotorMass)<1e-9&&MotorStepModel.Keys.Skip(1).All(k=>build.Mass(build.Entries[j.Id+"_"+k])==0),n+": motor mass from the joint ("+Engine.F(j.MotorMass)+" kg), counted once");
     var p=Engine.Clone(j.ReducerSettings);Check(Math.Abs(p.MotorMount-31.4)<1e-9&&Math.Abs(p.MotorPilot-22)<1e-9&&Math.Abs(p.Shaft-MotorStepModel.NemaShaft)<1e-9,n+": reducer mount matched to the motor (pitch "+Engine.F(p.MotorMount)+")");
     var r=Engine.Calculate(p);r.Model=CadBuilder.Build(r);var g=RobotCad.CompactGeometry(j);double zf=g.MotorFace+g.Top;
     var parts=r.Model.Parts.Where(q=>!q.Id.Contains("MOTOR_REFERENCE")&&q.BearingSource==null).ToList();var basePart=parts.Where(q=>q.Role=="fixed").OrderBy(q=>q.Sections.Min(s=>s.Bottom)).First();var first=basePart.Sections.OrderBy(s=>s.Bottom).First();
     Check(Math.Abs(first.Bottom-zf)<1e-6,n+": motor face sits on the reducer base");
     double h=MotorStepModel.BoltPitch/2;bool bolts=new[]{-1,1}.All(sx=>new[]{-1,1}.All(sy=>first.Holes.Any(o=>Inside(o,sx*h,sy*h,1.5))));Check(bolts,n+": 4 × M3 pass the base holes at pitch 31.4");
     bool pilot=basePart.Sections.Where(s=>s.Top>zf+1e-6&&s.Bottom<zf+MotorStepModel.PilotHeight-1e-6).All(s=>s.Holes.Any(o=>Inside(o,0,0,MotorStepModel.Pilot/2)));Check(pilot,n+": Ø22 pilot enters the base pocket");
     var clash=new List<string>();foreach(var q in parts)foreach(var s in q.Sections){if(s.Top<=zf+MotorStepModel.PilotHeight+1e-6||s.Bottom>=zf+MotorStepModel.ShaftLength-1e-6)continue;bool coupled=PartMotion.Bind(r,q).Kind=="input";if(coupled)continue;/* посадка входного вала — в --ui707-test по профилю вала с лыской */if(Solid(s,0,0,MotorStepModel.Shaft/2+(coupled?0:.05)))clash.Add(q.Label+" z "+Engine.F(s.Bottom)+".."+Engine.F(s.Top)+" holes "+string.Join(",",s.Holes.Select(o=>o.Circle?"R"+Engine.F(o.R)+"@"+Engine.F(o.X)+","+Engine.F(o.Y):"poly"+o.Points.Length)));}
     Check(clash.Count==0,n+": motor shaft path is free (input bore fits the shaft without gap, other parts ≥ 0.05 mm): "+string.Join("; ",clash.Take(2)));
     var input=parts.FirstOrDefault(q=>PartMotion.Bind(r,q).Kind=="input");double engage=input==null?0:Math.Min(input.Sections.Max(s=>s.Top),zf+MotorStepModel.ShaftLength)-Math.Max(input.Sections.Min(s=>s.Bottom),zf);Check(engage>=8,n+": shaft engages the input shaft over "+Engine.F(engage)+" mm");
     var t=RobotCad.TubeGeometry(j);Check(MotorStepModel.BodyRadius<=t.Ri-.3&&MotorStepModel.ConnectorRadius<=t.Ri-.3,n+": motor and connector fit inside the tube ("+Engine.F(MotorStepModel.ConnectorRadius)+" < "+Engine.F(t.Ri)+")");
     double rear=g.MotorFace-MotorStepModel.Length-MotorStepModel.ConnectorRear,bend=t.Seam-(t.Fixed-t.R);Check(rear>=bend,n+": connector stays before the tube bend ("+Engine.F(rear-bend)+" mm)");}
    // STEP всего робота: трубы — гранёные тела, мотор — точные тела из исходного STEP.
    string step=Path.Combine(folder,"robot_tube_motor.step");StepExport.Write(build.ForExport(false,null),step);var text=File.ReadAllText(step);int breps=System.Text.RegularExpressions.Regex.Matches(text,"MANIFOLD_SOLID_BREP").Count;
    Check(breps>=6*6+20,"robot STEP written: "+breps+" solids, "+Engine.F(new FileInfo(step).Length/1048576.0)+" MB");Check(System.Text.RegularExpressions.Regex.Matches(text,"B_SPLINE|CYLINDRICAL_SURFACE").Count>0,"motor exported with its original exact surfaces");
    var range=RobotSolver.CheckRange(build,24);Check(range.PotentialCollisions==0,"no collisions with the real motor");
    lines.Add((failures==0?"PASS ":"FAIL ")+lines.Count+" assertions");File.WriteAllLines(Path.Combine(folder,"ui706-results.txt"),lines);return failures==0?0:1;}
   catch(Exception ex){lines.Add("ERROR "+ex);File.WriteAllLines(Path.Combine(folder,"ui706-results.txt"),lines);return 1;}}
 }
}
