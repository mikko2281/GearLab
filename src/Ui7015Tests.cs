using System;using System.IO;using System.Linq;using System.Collections.Generic;using System.Drawing;
namespace GearLab {
 // 7.0.15: каждый подшипник можно надеть на свой вал/шейку с одного из концов — без ступенек больше отверстия подшипника.
 public static class Ui7015Tests {
  static readonly List<string> lines=new List<string>();static int failures;
  static void Check(bool ok,string name){lines.Add((ok?"PASS ":"FAIL ")+name);if(!ok)failures++;}
  static bool Inside(CadLoop outer,double cx,double cy,double r){var pts=outer.Circle?Enumerable.Range(0,64).Select(i=>new PointF((float)(outer.X+outer.R*Math.Cos(i*Math.PI/32)),(float)(outer.Y+outer.R*Math.Sin(i*Math.PI/32)))).ToArray():outer.Points;return pts.All(v=>Math.Sqrt((v.X-cx)*(v.X-cx)+(v.Y-cy)*(v.Y-cy))<=r+.02);}
  // Для каждой опоры: деталь, на шейке которой она сидит, и можно ли снять/надеть опору вниз или вверх.
  public static List<string> Blocked(CadAssembly m){var bad=new List<string>();
   foreach(var b in m.Parts.Where(q=>q.Role=="bearing"&&q.BearingSource==null&&q.Sections.Count>0)){var s=b.Sections[0];var bore=s.Holes.FirstOrDefault();if(bore==null||!bore.Circle)continue;double z0=s.Bottom,z1=s.Top,cx=bore.X,cy=bore.Y,r=bore.R;
    foreach(var shaft in m.Parts.Where(q=>q!=b&&q.Role!="bearing"&&!q.Reference&&q.Role!="fastener"&&q.Sections.Any(x=>x.Top>z0+1e-6&&x.Bottom<z1-1e-6&&x.Outer.Circle&&Math.Abs(x.Outer.R-r)<.06&&Math.Abs(x.Outer.X-cx)<1e-4&&Math.Abs(x.Outer.Y-cy)<1e-4))){
     bool down=shaft.Sections.Where(x=>x.Bottom<z0-1e-6).All(x=>Inside(x.Outer,cx,cy,r)),up=shaft.Sections.Where(x=>x.Top>z1+1e-6).All(x=>Inside(x.Outer,cx,cy,r));
     if(!down&&!up)bad.Add(b.Label+" на «"+shaft.Label+"»");}}
   return bad;}
  static Result Model(Parameters p){var r=Engine.Calculate(Engine.Clone(p));if(r.Valid)r.Model=CadBuilder.Build(r,false);return r;}
  public static int Run(string folder){Directory.CreateDirectory(folder);
   try{
    Check(ReleaseSupport.Version==typeof(MainForm).Assembly.GetName().Version.ToString(3),"release matches assembly");
    var cases=new List<KeyValuePair<string,Parameters>>();cases.Add(new KeyValuePair<string,Parameters>("Micro cycloid 20:1",MicroPreset.Starter()));
    foreach(var t in new[]{new[]{4.0,1},new[]{3.0,1},new[]{12.0,2},new[]{16.0,2},new[]{50.0,3}}){var q=MicroPlanetPreset.Starter();q.PlanetStages=(int)t[1];q.Ratio=t[0];Engine.FitOverall(q);cases.Add(new KeyValuePair<string,Parameters>("Micro planetary "+Engine.F(t[0])+":1",q));}
    foreach(var c in cases){var r=Model(c.Value);Check(r.Valid&&r.Model!=null&&r.Model.Valid,c.Key+": builds");if(r.Model==null)continue;int count=r.Model.Parts.Count(q=>q.Role=="bearing");var bad=Blocked(r.Model);Check(bad.Count==0,c.Key+": every bearing on a shaft/journal slides on from one end ("+count+" bearings) "+string.Join("; ",bad));}
    var multi=Model(cases.Last().Value);var sh=multi.Model.Parts.First(x=>x.Id.Contains("SUN_SHAFT"));var hex=sh.Sections[0].Outer;var socket=multi.Model.Parts.First(x=>x.Id.Contains("STACK_CARRIER_HIGH_2")).Sections[0].Holes.First(h=>!h.Circle);
    Check(hex.Points.Length==6&&Inside(hex,0,0,multi.P.MicroJournal/2-.04)&&hex.Points.All(v=>socket.Contains(v.X,v.Y)),"output sun shaft: hex spigot fits inside the Ø"+Engine.F(multi.P.MicroJournal)+" journal and inside the carrier socket");
    lines.Add((failures==0?"PASS ":"FAIL ")+lines.Count+" assertions");File.WriteAllLines(Path.Combine(folder,"ui7015-results.txt"),lines);return failures==0?0:1;}
   catch(Exception ex){lines.Add("ERROR "+ex);File.WriteAllLines(Path.Combine(folder,"ui7015-results.txt"),lines);return 1;}}
 }
}
