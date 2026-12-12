using System;using System.IO;using System.Linq;using System.Collections.Generic;using System.Drawing;
namespace GearLab {
 // 7.0.12: Micro-планетарный редуктор (по описанию, BOM и видео сборки Sweep Dynamics 4:1 Micro Planetary Drive).
 public static class Ui7012Tests {
  static readonly List<string> lines=new List<string>();static int failures;
  static void Check(bool ok,string name){lines.Add((ok?"PASS ":"FAIL ")+name);if(!ok)failures++;}
  static object Loop(CadLoop l){if(l.Circle)return new Dictionary<string,object>{{"c",new[]{l.X,l.Y,l.R}}};return new Dictionary<string,object>{{"p",l.Points.Select(v=>new[]{Math.Round(v.X,3),Math.Round(v.Y,3)}).ToList()}};}
  static Result Model(Parameters p){var r=Engine.Calculate(Engine.Clone(p));if(r.Valid)r.Model=CadBuilder.Build(r);return r;}
  static PointF[] Move(PointF[] pts,double angle,double cx,double cy){double c=Math.Cos(angle),s=Math.Sin(angle);return pts.Select(v=>new PointF((float)(cx+(v.X-cx)*c-(v.Y-cy)*s),(float)(cy+(v.X-cx)*s+(v.Y-cy)*c))).ToArray();}
  static double Depth(CadLoop poly,PointF v){var p=poly.Points;double best=double.MaxValue;for(int i=0;i<p.Length;i++){var a=p[i];var b=p[(i+1)%p.Length];double dx=b.X-a.X,dy=b.Y-a.Y,l2=dx*dx+dy*dy,t=l2<1e-12?0:Math.Max(0,Math.Min(1,((v.X-a.X)*dx+(v.Y-a.Y)*dy)/l2));double ex=a.X+dx*t-v.X,ey=a.Y+dy*t-v.Y;best=Math.Min(best,Math.Sqrt(ex*ex+ey*ey));}return best;}
  // Наибольшее проникновение зубьев сателлитов в солнце и венец за полный оборот входа (по вершинам контуров).
  static double Interference(Result r,int phases){var p=r.P;var model=r.Model;var sun=model.Parts.First(q=>q.Id.Contains("SUN_SHAFT")).Sections.First(s=>!s.Outer.Circle).Outer.Points;var ring=model.Parts.First(q=>q.Id.Contains("MICRO_CASE_WALL")).Sections.Select(s=>s.Holes[0]).First(h=>!h.Circle).Points;
   var planets=model.Parts.Where(q=>q.Id.Contains("MICRO_PLANET_")).OrderBy(q=>q.Id).Select(q=>q.Sections[0].Outer.Points).ToList();double worst=0;
   for(int k=0;k<phases;k++){double th=Engine.Tau*k/phases;var s=CadLoop.Polygon(Move(sun,th,0,0));var g=CadLoop.Polygon(Move(ring,-th/r.Actual,0,0));
    for(int j=0;j<planets.Count;j++){double loc=Engine.Tau*j/p.Planets,cx=p.OutputRadius*Math.Cos(loc),cy=p.OutputRadius*Math.Sin(loc);var pl=Move(planets[j],-th*r.Z1/r.Zp,cx,cy);
     foreach(var v in pl){if(s.Contains(v.X,v.Y))worst=Math.Max(worst,Depth(s,v));if(!g.Contains(v.X,v.Y))worst=Math.Max(worst,Depth(g,v));}}}
   return worst;}
  static void Drive(string name,Parameters p){
   var r=Model(p);Check(r.Valid&&r.Model!=null&&r.Model.Valid,name+": builds "+string.Join("|",r.Errors.Concat(r.Model==null?new List<string>():r.Model.Errors).Take(2)));if(r.Model==null||!r.Model.Valid)return;
   double a=p.Module*(r.Z1+r.Zp)/2;Check(Math.Abs(a-p.OutputRadius)<1e-4&&r.Z2==r.Z1+2*r.Zp&&(r.Z1+r.Z2)%3==0,name+": Zs/Zp/Zr "+r.Z1+"/"+r.Zp+"/"+r.Z2+", m "+Engine.F(p.Module)+", planet axes = tie bolts R"+Engine.F(a)+", i "+Engine.F(r.Actual));
   var m=r.Model;Func<string,int> n=id=>m.Parts.Count(q=>q.Id.Contains(id));
   Check(n("SUN_SHAFT")==1&&n("MICRO_PLANET_")==3&&n("PLANET_ROLLER")==3&&n("FRAME_TIE_ROD")==6&&n("FRAME_NUT")==6&&n("MOTOR_SCREW")==4&&n("CASE_BEARING")>=2&&n("INPUT_REAR_BEARING")>=1&&n("INPUT_FRONT_BEARING")>=1&&n("CYCLOID_DISC")==0,name+": sun shaft, 3 planets on 3 rollers, carrier segments (7.0.13: inside base and plate), 6 tie bolts + nuts, 4 motor screws, bearings 30×37×4 ×2 and 7×13×4 ×2");
   var all=m.Parts.Where(q=>!q.Reference&&q.Sections.Count>0).SelectMany(q=>q.Sections).ToList();double w=all.Max(s=>{var b=s.Outer.Bounds();return Math.Max(Math.Abs(b[0]),Math.Abs(b[1]));});double top=m.Parts.First(q=>q.Id.Contains("MICRO_FIXED_FRONT")).Sections.Max(s=>s.Top);
   Check(Math.Abs(2*w-42)<.6&&Math.Abs(top-26)<1.5,name+": 42 × 42 frame, height "+Engine.F(top)+" mm above the motor face plate");
   double inter=Interference(r,120);Check(inter<=.03,name+": planets mesh with sun and ring over a full input turn (max penetration "+Engine.F(inter)+" mm)");
   var kinds=m.Parts.ToDictionary(q=>q.Id,q=>PartMotion.Bind(r,q).Kind);Check(kinds.Where(k=>k.Key.Contains("SUN_SHAFT")).All(k=>k.Value=="input")&&kinds.Where(k=>k.Key.Contains("MICRO_PLANET_")).All(k=>k.Value=="microPlanet")&&kinds[m.Parts.First(q=>q.Id.Contains("MICRO_CASE_WALL")).Id]=="microRing"&&kinds.Where(k=>k.Key.Contains("MICRO_FIXED")).All(k=>k.Value==null||k.Value=="fixed"),name+": animation — sun turns, planets spin in place, case with the ring is the output");
   var print=PrintExport.Select(m,null).Parts.Select(q=>q.Id).ToList();Check(print.Any(i=>i.Contains("SUN_SHAFT"))&&print.Count(i=>i.Contains("MICRO_PLANET_"))==3&&print.Any(i=>i.Contains("MICRO_CASE_WALL"))&&!print.Any(i=>i.Contains("ROLLER")||i.Contains("BEARING")),name+": print export: sun shaft, 3 planets, case, base, front plate ("+print.Count+" parts)");
   var sun=m.Parts.First(q=>q.Id.Contains("SUN_SHAFT"));Check(sun.Sections.Any(s=>s.Holes.Any(h=>!h.Circle)),name+": sun shaft keeps the D-bore for the NEMA 17 shaft");}
  public static int Run(string folder){Directory.CreateDirectory(folder);
   try{
    Check(ReleaseSupport.Version==typeof(MainForm).Assembly.GetName().Version.ToString(3),"release matches assembly");
    var p=MicroPlanetPreset.Starter();Check(p.Kind==3&&p.CycloidLayout==1&&p.Planets==3&&Math.Abs(p.Ratio-4)<1e-9,"Micro planetary starter: 4:1, 3 planets");Drive("micro planetary 4:1",p);
    foreach(double ratio in new[]{3.0}){var q=MicroPlanetPreset.Starter();q.Ratio=ratio;bool ok=Engine.FitOverall(q);string why="";if(!ok){for(int zs=9;zs<=40;zs++){int zr=MicroPlanetPreset.Ring(zs,ratio);if(zr==0)continue;var t=Engine.Clone(q);t.Module=.5;t.OutputRadius=t.Module*(zs+(zr-zs)/2)/2;why+=" zs"+zs+": "+string.Join(",",MicroPlanetPreset.Problems(t,zs,(zr-zs)/2,zr).Take(2))+";";if(why.Length>600)break;}}Check(ok,"autofit "+Engine.F(ratio)+":1"+why);if(ok)Drive("micro planetary "+Engine.F(ratio)+":1",q);}
    foreach(double ratio in new[]{5.0,7.0}){var big=MicroPlanetPreset.Starter();big.Ratio=ratio;bool fits=Engine.FitOverall(big);var rb5=Engine.Calculate(big);Check(!fits&&!rb5.Valid&&rb5.Errors.Count>0&&rb5.Errors[0].Contains("Достижимо"),Engine.F(ratio)+":1 does not fit the 42 mm frame with Ø5 rollers on M3 tie bolts: "+(rb5.Errors.Count>0?rb5.Errors[0]:""));}
    var m4=MicroPlanetPreset.Starter();m4.ModelBolt=4;Check(Engine.FitOverall(m4),"middle bolts M4: autofit keeps planets on the bolts");if(Engine.FitOverall(m4))Drive("micro planetary 4:1 M4",m4);
    var bad=MicroPlanetPreset.Starter();bad.AutoFit=false;bad.Module=.6;var rb=Engine.Calculate(bad);Check(!rb.Valid&&rb.Errors.Any(e=>e.Contains("стяжек")||e.Contains("Micro планетарный")),"manual module that moves planets off the bolts is refused with a reason");
    {var rp=Model(p);StepExport.Write(rp.Model,Path.Combine(folder,"micro-planet-4.step"));var printed=PrintExport.Select(rp.Model,null);PrintExport.Zip(printed,Path.Combine(folder,"micro-planet-4-print.zip"));Check(File.Exists(Path.Combine(folder,"micro-planet-4-print.zip")),"STEP and print ZIP written");
     var dump=rp.Model.Parts.Where(q=>!q.Reference).Select(q=>new Dictionary<string,object>{{"id",q.Id},{"label",q.Label},{"role",q.Role},{"sections",q.Sections.Select(x=>new Dictionary<string,object>{{"b",x.Bottom},{"t",x.Top},{"outer",Loop(x.Outer)},{"holes",x.Holes.Select(Loop).ToList()}}).ToList()}}).ToList();File.WriteAllText(Path.Combine(folder,"micro-planet-4.json"),new System.Web.Script.Serialization.JavaScriptSerializer{MaxJsonLength=int.MaxValue}.Serialize(dump));}
    var again=ReleaseSupport.Parse(ReleaseSupport.Serialize(p));Check(again.Kind==3&&again.CycloidLayout==1&&Model(again).Valid,"project round trip");
    var cyc=MicroPreset.Starter();var rc=Model(cyc);Check(rc.Valid&&rc.Model.Valid&&rc.Model.Parts.Count(q=>q.Id.Contains("CYCLOID_DISC"))==2,"Micro cycloid unchanged");
    lines.Add((failures==0?"PASS ":"FAIL ")+lines.Count+" assertions");File.WriteAllLines(Path.Combine(folder,"ui7012-results.txt"),lines);return failures==0?0:1;}
   catch(Exception ex){lines.Add("ERROR "+ex);File.WriteAllLines(Path.Combine(folder,"ui7012-results.txt"),lines);return 1;}}
 }
}
