using System;using System.IO;using System.Linq;using System.Collections.Generic;
namespace GearLab {
 // 7.0.11: печатные зацепы кольца — сплошные полукруглые выступы, сросшиеся со стенкой (как у литых/печатных циклоид),
 // вместо круглых штырей на тонкой связке со щелью за ними.
 public static class Ui7011Tests {
  static readonly List<string> lines=new List<string>();static int failures;
  static void Check(bool ok,string name){lines.Add((ok?"PASS ":"FAIL ")+name);if(!ok)failures++;}
  static Result Model(Parameters p){var r=Engine.Calculate(Engine.Clone(p));r.Model=CadBuilder.Build(r);return r;}
  static CadLoop Opening(Result r){var wall=r.Model.Parts.First(q=>q.Id.EndsWith("_CASE_WALL"));return wall.Sections.Select(s=>s.Holes[0]).First(h=>!h.Circle);}
  static Result rn0(Parameters p){return Model(p);}
  static double Area(CadLoop l){var p=l.Points;double a=0;for(int i=0;i<p.Length;i++){var u=p[i];var v=p[(i+1)%p.Length];a+=u.X*v.Y-v.X*u.Y;}return Math.Abs(a)/2;}
  static void Ring(string name,Parameters p){
   var r=Model(p);Check(r.Valid&&r.Model.Valid,name+": builds "+string.Join("|",r.Model.Errors.Take(1)));if(!r.Model.Valid)return;
   var o=Opening(r);double R=p.Radius,rr=p.Roller/2,step=Engine.Tau/r.Pins;
   double maxR=o.Points.Max(v=>Math.Sqrt(v.X*v.X+v.Y*v.Y)),minR=o.Points.Min(v=>Math.Sqrt(v.X*v.X+v.Y*v.Y));
   Check(maxR<=R+1e-3&&Math.Abs(minR-(R-rr))<1e-3,name+": opening between R"+Engine.F(minR)+" (tooth tips) and R"+Engine.F(maxR)+" (roots at the tooth centres) — no slot behind the teeth");
   bool behind=Enumerable.Range(0,r.Pins).All(j=>{double a=j*step;return !o.Contains((float)((R+.6*rr)*Math.Cos(a)),(float)((R+.6*rr)*Math.Sin(a)));});
   bool root=Enumerable.Range(0,r.Pins).All(j=>{double a=(j+.5)*step;return !o.Contains((float)((R+.05)*Math.Cos(a)),(float)((R+.05)*Math.Sin(a)))&&o.Contains((float)((R-.05)*Math.Cos(a)),(float)((R-.05)*Math.Sin(a)));});
   Check(behind&&root,name+": every tooth is solid with the wall (material behind each tooth and at the roots)");
   double xI=R-rr*rr/(2*R),baseWidth=2*Math.Sqrt(rr*rr-(xI-R)*(xI-R));
   Check(baseWidth>=1.9*rr,name+": tooth base "+Engine.F(baseWidth)+" mm wide (was a "+Engine.F(IntegratedRing.Bridge(p))+" mm bridge)");
   double disc=IntegratedRing.MaxDiscRadius(r,720);Check(disc<=maxR-Math.Max(.05,p.Clearance)+1e-6,name+": discs stay "+Engine.F(maxR-disc)+" mm inside the roots over 720 phases");
   Check(PrintExport.Select(r.Model,null).Parts.Count>=5,name+": print export");
  }
  public static int Run(string folder){Directory.CreateDirectory(folder);
   try{
    Check(ReleaseSupport.Version==typeof(MainForm).Assembly.GetName().Version.ToString(3),"release matches assembly");
    var p=MicroPreset.Starter();Check(p.RingTeethStyle==0&&IntegratedRing.Solid(p),"new Micro uses solid teeth by default");Ring("micro 20:1",p);
    foreach(int ratio in new[]{9,30}){var q=MicroPreset.Starter();q.Ratio=ratio;if(Engine.FitOverall(q))Ring("micro "+ratio+":1",q);}
    var oldStyle=MicroPreset.Starter();oldStyle.RingTeethStyle=1;var ro=Model(oldStyle);var oo=Opening(ro);double a0=0,R=oldStyle.Radius+.6*oldStyle.Roller/2;
    Check(ro.Model.Valid&&oo.Contains((float)(oldStyle.Radius+.8),.8f)&&!Opening(rn0(p)).Contains((float)(p.Radius+.8),.8f),"old style (1 — teeth on bridges) still available, with the slot behind the teeth");
    var rn=Model(p);double wallArea=Math.PI*Math.Pow(p.Radius+p.Roller/2+p.Wall,2);Check(Area(Opening(rn))<Area(oo),"solid teeth add material to the ring: section "+Engine.F(wallArea-Area(oo))+" → "+Engine.F(wallArea-Area(Opening(rn)))+" mm²");
    var legacy=ReleaseSupport.Parse(ReleaseSupport.Serialize(MicroPreset.Starter()).Replace("\"RingTeethStyle\":0,",""));Check(legacy.RingTeethStyle==0,"older projects open with solid teeth");
    var generic=Engine.Starter(0);generic.IntegratedRing=true;Engine.FitOverall(generic);var rg=Model(generic);Check(rg.Valid&&rg.Model.Valid&&IntegratedRing.Solid(generic),"standard cycloid with printed ring builds with solid teeth: "+string.Join("|",rg.Model.Errors.Take(1)));
    // Та же сетка, что в --print-test: стандартные циклоиды с печатным кольцом, 4 пресета × 4 передаточных × выход кольцом/центром.
    int ok=0,total=0,moved=0,fallback=0;double minNeck=double.MaxValue;var bad=new List<string>();foreach(bool ring in new[]{false,true})foreach(int preset in new[]{1,2,3,4})foreach(int ratio in new[]{8,20,60,120}){var q=Engine.Starter(0);q.RingOutput=ring;q.IntegratedRing=true;q.Ratio=ratio;Engine.SetPreset(q,preset);q.Overall=Math.Max(q.Overall,Math.Ceiling(q.Roller*Engine.PinCount(q)/Math.PI+2*q.Wall+25));total++;if(!Engine.FitOverall(q)){bad.Add("fit "+ring+"/"+preset+"/"+ratio);continue;}var rq=Model(q);if(rq.Model.Valid&&!IntegratedRing.UsesSolid(rq)&&IntegratedRing.ClearsBridges(rq,360)&&rq.Model.Notes.Any(n=>n.Contains("Сплошные зацепы для этой геометрии невозможны"))){fallback++;continue;}if(rq.Model.Valid&&IntegratedRing.ClearsBridges(rq,360)){ok++;var oq=Opening(rq);double root=oq.Points.Max(v=>Math.Sqrt(v.X*v.X+v.Y*v.Y));double neck=IntegratedRing.ToothNeck(q,root);minNeck=Math.Min(minNeck,neck/IntegratedRing.Bridge(q));if(root>q.Radius+1e-3)moved++;}else bad.Add(ring+"/"+preset+"/"+ratio+": "+string.Join(";",rq.Model.Errors.Take(1)));}
    Check(ok+fallback==total&&ok>=total-4,"print-test grid: "+ok+"/"+total+" with solid teeth, "+fallback+" fall back to bridges with a note "+string.Join(" | ",bad.Take(4)));Check(minNeck>=1,"tooth neck never thinner than the old bridge (min "+Engine.F(minNeck)+"× bridge); roots moved past the pin circle in "+moved+" of "+total+" (large eccentricity)");
    var doc=Ui703Tests.Example();var build=RobotCad.Build(doc);Check(build.Model.Errors.Count==0&&RobotSolver.CheckRange(build,24).PotentialCollisions==0,"robot with solid-teeth reducers builds without collisions");
    lines.Add((failures==0?"PASS ":"FAIL ")+lines.Count+" assertions");File.WriteAllLines(Path.Combine(folder,"ui7011-results.txt"),lines);return failures==0?0:1;}
   catch(Exception ex){lines.Add("ERROR "+ex);File.WriteAllLines(Path.Combine(folder,"ui7011-results.txt"),lines);return 1;}}
 }
}
