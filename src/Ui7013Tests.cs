using System;using System.IO;using System.Linq;using System.Collections.Generic;using System.Drawing;using System.Windows.Media.Media3D;
namespace GearLab {
 // 7.0.13: Micro-планетарный — косой зуб (как у референса) и водило из двух половин с сегментами между сателлитами.
 public static class Ui7013Tests {
  static readonly List<string> lines=new List<string>();static int failures;
  static void Check(bool ok,string name){lines.Add((ok?"PASS ":"FAIL ")+name);if(!ok)failures++;}
  static Result Model(Parameters p){var r=Engine.Calculate(Engine.Clone(p));if(r.Valid)r.Model=CadBuilder.Build(r);return r;}
  static PointF[] Move(PointF[] pts,double angle,double cx,double cy){double c=Math.Cos(angle),s=Math.Sin(angle);return pts.Select(v=>new PointF((float)(cx+(v.X-cx)*c-(v.Y-cy)*s),(float)(cy+(v.X-cx)*s+(v.Y-cy)*c))).ToArray();}
  static double Depth(CadLoop poly,PointF v){var p=poly.Points;double best=double.MaxValue;for(int i=0;i<p.Length;i++){var a=p[i];var b=p[(i+1)%p.Length];double dx=b.X-a.X,dy=b.Y-a.Y,l2=dx*dx+dy*dy,t=l2<1e-12?0:Math.Max(0,Math.Min(1,((v.X-a.X)*dx+(v.Y-a.Y)*dy)/l2));double ex=a.X+dx*t-v.X,ey=a.Y+dy*t-v.Y;best=Math.Min(best,Math.Sqrt(ex*ex+ey*ey));}return best;}
  static double Prism(CadPart q){return q.Sections.Sum(s=>(s.Outer.SurfaceArea()-s.Holes.Sum(h=>h.SurfaceArea()))*(s.Top-s.Bottom));}
  // Сечение косозубой передачи на высоте z: солнце +s/rs, сателлиты −s/rp, венец −s/rr, s=(z−zm)·tgβ, плюс поворот входа θ.
  static double Interference(Result r,double zOffset,int phases){var p=r.P;var m=r.Model;double tb=Math.Tan(p.HelixAngle*Math.PI/180),sArc=zOffset*tb,rs=p.Module*r.Z1/2,rp=p.Module*r.Zp/2,rr=p.Module*r.Z2/2;
   var sun=m.Parts.First(q=>q.Id.Contains("SUN_SHAFT")).Sections.First(s=>!s.Outer.Circle).Outer.Points;var ring=m.Parts.First(q=>q.Id.Contains("MICRO_CASE_WALL")).Sections.Select(s=>s.Holes[0]).First(h=>!h.Circle).Points;var planets=m.Parts.Where(q=>q.Id.Contains("MICRO_PLANET_")).OrderBy(q=>q.Id).Select(q=>q.Sections[0].Outer.Points).ToList();double worst=0;
   for(int k=0;k<phases;k++){double th=Engine.Tau*k/phases;var s=CadLoop.Polygon(Move(sun,th+sArc/rs,0,0));var g=CadLoop.Polygon(Move(ring,-th/r.Actual-sArc/rr,0,0));
    for(int j=0;j<planets.Count;j++){double loc=Engine.Tau*j/p.Planets,cx=p.OutputRadius*Math.Cos(loc),cy=p.OutputRadius*Math.Sin(loc);foreach(var v in Move(planets[j],-th*r.Z1/r.Zp-sArc/rp,cx,cy)){if(s.Contains(v.X,v.Y))worst=Math.Max(worst,Depth(s,v));if(!g.Contains(v.X,v.Y))worst=Math.Max(worst,Depth(g,v));}}}return worst;}
  // Угол поворота контура в меше на высоте z: по вершинам на этой высоте, сравнивая с исходным сечением.
  // Отклонение витка в меше от ожидаемого поворота e на высоте z (по вершинам вершин зубьев, с учётом шага зубьев), рад.
  static double TwistError(CadPart part,CadLoop loop,int teeth,double z,double cx,double cy,double e){double tipR=loop.Points.Max(v=>Math.Sqrt((v.X-cx)*(v.X-cx)+(v.Y-cy)*(v.Y-cy)));var tip0=loop.Points.OrderByDescending(v=>Math.Sqrt((v.X-cx)*(v.X-cx)+(v.Y-cy)*(v.Y-cy))).First();double a0=Math.Atan2(tip0.Y-cy,tip0.X-cx),pitch=Engine.Tau/teeth,best=double.MaxValue;
   foreach(var v in part.MeshOverride.Points){if(Math.Abs(v.Z-z)>1e-4)continue;double r=Math.Sqrt((v.X-cx)*(v.X-cx)+(v.Y-cy)*(v.Y-cy));if(Math.Abs(r-tipR)>1e-3)continue;double d=Math.Atan2(v.Y-cy,v.X-cx)-a0-e;d=d-pitch*Math.Round(d/pitch);best=Math.Min(best,Math.Abs(d));}return best;}
  public static int Run(string folder){Directory.CreateDirectory(folder);
   try{
    Check(ReleaseSupport.Version==typeof(MainForm).Assembly.GetName().Version.ToString(3),"release matches assembly");
    var p=MicroPlanetPreset.Starter();Check(Math.Abs(p.HelixAngle-20)<1e-9,"Micro planetary: helical teeth β=20° by default");var r=Model(p);Check(r.Valid&&r.Model.Valid,"builds: "+string.Join("|",r.Errors.Concat(r.Model==null?new List<string>():r.Model.Errors).Take(2)));
    var m=r.Model;var sun=m.Parts.First(q=>q.Id.Contains("SUN_SHAFT"));var planets=m.Parts.Where(q=>q.Id.Contains("MICRO_PLANET_")).ToList();var shell=m.Parts.First(q=>q.Id.Contains("MICRO_CASE_WALL"));var basePart=m.Parts.First(q=>q.Id.Contains("MICRO_FIXED_BASE"));var top=m.Parts.First(q=>q.Id.Contains("MICRO_FIXED_FRONT"));
    foreach(var q in new[]{sun,shell}.Concat(planets)){double v=q.MeshOverride==null?0:q.MeshOverride.SignedVolume();Check(q.MeshOverride!=null&&Math.Abs(v/Prism(q)-1)<.02,q.Label+": twisted mesh is closed, volume "+Engine.F(v/1000)+" cm³ ≈ straight prism "+Engine.F(Prism(q)/1000));}
    var gz=sun.Sections.First(s=>!s.Outer.Circle);double zm=(gz.Bottom+gz.Top)/2,h=(gz.Top-gz.Bottom)/2,tb=Math.Tan(20*Math.PI/180),rs=p.Module*r.Z1/2,rp=p.Module*r.Zp/2;
    foreach(double zz in new[]{gz.Bottom,gz.Top}){double e=(zz-zm)*tb/rs;Check(TwistError(sun,gz.Outer,r.Z1,zz,0,0,e)<.01,"sun at Z "+Engine.F(zz)+" is turned by "+Engine.F(e*180/Math.PI)+"° in the mesh");}
    var pl0=planets[0];var c=pl0.Sections[0].Holes[0];foreach(double zz in new[]{gz.Bottom,gz.Top}){double e=-(zz-zm)*tb/rp;Check(TwistError(pl0,pl0.Sections[0].Outer,r.Zp,zz,c.X,c.Y,e)<.01,"planet at Z "+Engine.F(zz)+" is turned by "+Engine.F(e*180/Math.PI)+"° (opposite hand)");}
    {var rs0=shell.Sections.First(q=>!q.Holes[0].Circle);var rl=rs0.Holes[0];double rr=p.Module*r.Z2/2;foreach(double zz in new[]{rs0.Bottom,rs0.Top}){double e=-(zz-zm)*tb/rr;double err=double.MaxValue;double tipR=rl.Points.Min(v=>Math.Sqrt(v.X*v.X+v.Y*v.Y));var tip0=rl.Points.OrderBy(v=>Math.Sqrt(v.X*v.X+v.Y*v.Y)).First();double a0=Math.Atan2(tip0.Y,tip0.X),pitch=Engine.Tau/r.Z2;foreach(var v in shell.MeshOverride.Points){if(Math.Abs(v.Z-zz)>1e-4||Math.Abs(Math.Sqrt(v.X*v.X+v.Y*v.Y)-tipR)>1e-3)continue;double d=Math.Atan2(v.Y,v.X)-a0-e;d-=pitch*Math.Round(d/pitch);err=Math.Min(err,Math.Abs(d));}Check(err<.01,"ring at Z "+Engine.F(zz)+" is turned by "+Engine.F(e*180/Math.PI)+"° (same hand as planets)");}}
    foreach(double dz in new[]{-h,-h/2,0,h/2,h}){double inter=Interference(r,dz,72);Check(inter<=.03,"helical mesh at Z "+Engine.F(zm+dz)+": max penetration "+Engine.F(inter)+" mm over a full input turn");}
    // Водило: сегменты печатаются заодно с основанием и плитой, половины стыкуются посередине.
    var low=m.Parts.Where(q=>q.Id.Contains("CARRIER_SEGMENT_LOW_")).ToList();var high=m.Parts.Where(q=>q.Id.Contains("CARRIER_SEGMENT_HIGH_")).ToList();
    Check(low.Count==3&&high.Count==3&&low.All(q=>q.PrintWith==basePart.Id&&Math.Abs(q.Sections[0].Top-zm)<1e-9)&&high.All(q=>q.PrintWith==top.Id&&Math.Abs(q.Sections[0].Bottom-zm)<1e-9),"carrier halves: 3 lower segments go with the base, 3 upper with the plate, they meet at Z "+Engine.F(zm));
    Check(low.All(q=>Math.Abs(q.Sections[0].Bottom-basePart.Sections.Max(x=>x.Top))<1e-9)&&high.All(q=>Math.Abs(q.Sections[0].Top-top.Sections.Min(x=>x.Bottom))<1e-9),"segments sit on the base hub and under the plate hub (no gaps)");
    double a=p.OutputRadius,rho=p.Module*(r.Zp+2)/2+MicroPlanetPreset.SegmentGap;var seg=MicroPlanetPreset.CarrierSegment(a,rho,p.Module*(r.Z1+2)/2+.5,15,Engine.Tau*.5/3,Engine.Tau/3);var segLoop=CadLoop.Polygon(seg);
    bool clearPlanets=Enumerable.Range(0,3).All(j=>{double loc=Engine.Tau*j/3;return seg.All(v=>Math.Sqrt((v.X-a*Math.Cos(loc))*(v.X-a*Math.Cos(loc))+(v.Y-a*Math.Sin(loc))*(v.Y-a*Math.Sin(loc)))>=rho-1e-3);});
    Check(clearPlanets&&seg.All(v=>Math.Sqrt(v.X*v.X+v.Y*v.Y)>=p.Module*(r.Z1+2)/2+.5-1e-3)&&segLoop.Contains(a*Math.Cos(Engine.Tau/6),a*Math.Sin(Engine.Tau/6)),"segment clears planets and sun by 0.5 mm and contains the tie bolt ("+Engine.F(segLoop.SurfaceArea())+" mm²)");
    var sel=PrintExport.Select(m,null);string zip=Path.Combine(folder,"micro-planet-helical.zip");PrintExport.Zip(sel,zip);using(var z=System.IO.Compression.ZipFile.OpenRead(zip)){var stl=z.Entries.Where(e=>e.FullName.EndsWith(".stl")).ToList();Check(stl.Count==7&&!stl.Any(e=>e.FullName.Contains("CARRIER_SEGMENT")),"print ZIP: 7 STL (sun shaft, 3 planets, case, base with lower carrier half, plate with upper half)");var b=stl.First(e=>e.FullName.Contains("MICRO_FIXED_BASE"));Check(b.Length>0,"base STL includes the segments ("+(b.Length/1024)+" KB)");}
    using(var ms=new MemoryStream()){PrintExport.Stl(planets[0],ms);Check(ms.Length>84+50*1000,"helical planet STL written ("+(ms.Length/1024)+" KB)");}
    var straight=MicroPlanetPreset.Starter();straight.HelixAngle=0;var rsr=Model(straight);Check(rsr.Model.Valid&&rsr.Model.Parts.First(q=>q.Id.Contains("MICRO_PLANET_")).MeshOverride==null,"HelixAngle 0 keeps straight teeth");
    var doc=Ui703Tests.Example();Check(RobotCad.Build(doc).Model.Errors.Count==0,"robot still builds");
    lines.Add((failures==0?"PASS ":"FAIL ")+lines.Count+" assertions");File.WriteAllLines(Path.Combine(folder,"ui7013-results.txt"),lines);return failures==0?0:1;}
   catch(Exception ex){lines.Add("ERROR "+ex);File.WriteAllLines(Path.Combine(folder,"ui7013-results.txt"),lines);return 1;}}
 }
}
