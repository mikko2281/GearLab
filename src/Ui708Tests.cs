using System;using System.IO;using System.Linq;using System.Collections.Generic;
namespace GearLab {
 // 7.0.8: правки корпуса Micro по распечатке пользователя. Вращающийся корпус без буртиков у дисков и без верхней губы
 // (верхняя опора и диски вставляются сверху, корпус не трёт неподвижные внутренние кольца); губа над верхней опорой — на неподвижной плите.
 public static class Ui708Tests {
  static readonly List<string> lines=new List<string>();static int failures;
  static void Check(bool ok,string name){lines.Add((ok?"PASS ":"FAIL ")+name);if(!ok)failures++;}
  static double MinRadius(CadLoop h){return h.Circle?h.R:h.Points.Min(v=>Math.Sqrt(v.X*v.X+v.Y*v.Y));}
  static double OuterRadius(CadLoop o){if(o.Circle)return o.R;return o.Points.Max(v=>Math.Sqrt(v.X*v.X+v.Y*v.Y));}
  static bool Near(double a,double b){return Math.Abs(a-b)<1e-6;}
  static Result Model(Parameters p){var r=Engine.Calculate(Engine.Clone(p));r.Model=CadBuilder.Build(r);return r;}
  static void Micro(string name,Parameters p,bool exact){
   var r=Model(p);Check(r.Valid&&r.Model.Valid,name+": builds: "+string.Join("|",r.Model.Errors.Take(2)));if(!r.Model.Valid)return;
   double g=p.ModelGap,largeOD=p.ModelCaseOuter,hubR=p.ModelCaseInner/2,largeB=p.ModelCaseBearingB,t=p.ModelCover,packet=2*Math.Max(p.Thickness,p.BearingWidth)+p.DiscGap;
   double rear=t+g,rearEnd=rear+largeB,front=rearEnd+g+packet+g,frontEnd=front+largeB,topZ=frontEnd+g+Fasteners.HeadHeight(p.ModelBolt),tips=p.Radius-p.Roller/2;
   var shell=r.Model.Parts.First(q=>q.Id.Contains("MICRO_CASE_WALL"));var plate=r.Model.Parts.First(q=>q.Id.Contains("MICRO_FIXED_FRONT"));
   // 1. Сборка: выше нижней опоры корпус нигде не уже наружного кольца крупной опоры, кроме пояса зацепов (диски входят вместе с ним).
   var above=shell.Sections.Where(s=>s.Bottom>=front-1e-6).ToList();
   Check(above.Count>0&&above.All(s=>s.Holes[0].Circle&&s.Holes[0].R>=largeOD/2-1e-6)&&Near(above.Max(s=>s.Top),topZ-g),name+": upper bearing seat runs to the top face (bearing inserts from the top), no lip");
   var middle=shell.Sections.Where(s=>s.Bottom>=rearEnd-1e-6&&s.Top<=front+1e-6).ToList();
   if(p.IntegratedRing){Check(middle.Count==1&&Near(middle[0].Bottom,rearEnd)&&Near(middle[0].Top,front)&&!middle[0].Holes[0].Circle,name+": tooth band runs between the bearings without 0.15 mm shoulders ("+Engine.F(rearEnd)+"…"+Engine.F(front)+")");
    Check(shell.Sections.All(s=>MinRadius(s.Holes[0])>=tips-1e-4),name+": rotating case never reaches below the tooth tips R"+Engine.F(tips)+" (was R"+Engine.F(hubR+g)+" over the fixed inner rings)");}
   // 2. Губа неподвижной плиты: над верхней опорой с зазором, по радиусу — с зазором до посадки корпуса.
   var lip=plate.Sections.Where(s=>s.Top<=topZ+1e-6&&OuterRadius(s.Outer)>hubR+1e-6).ToList();
   Check(lip.Count==1&&Near(OuterRadius(lip[0].Outer),largeOD/2-g)&&Near(lip[0].Bottom,frontEnd+Math.Max(g,.25))&&Near(lip[0].Top,topZ),name+": fixed front plate has the lip R"+Engine.F(largeOD/2-g)+" at Z "+Engine.F(frontEnd+Math.Max(g,.25))+"…"+Engine.F(topZ));
   Check(lip.Count==1&&lip[0].Bottom-frontEnd>=g-1e-6&&largeOD/2-OuterRadius(lip[0].Outer)>=g-1e-6,name+": lip clears the bearing top and the rotating case by ≥ "+Engine.F(g)+" mm");
   Check(lip.Count==1&&OuterRadius(lip[0].Outer)>largeOD/2-(largeOD/2-hubR)/2,name+": lip covers the outer ring of the upper bearing (axial stop)");
   // Плита и корпус не пересекаются по объёму.
   bool clash=false;foreach(var a in plate.Sections)foreach(var b in shell.Sections){if(Math.Min(a.Top,b.Top)-Math.Max(a.Bottom,b.Bottom)<=1e-6)continue;if(OuterRadius(a.Outer)>MinRadius(b.Holes[0])+1e-6)clash=true;}
   Check(!clash,name+": front plate and rotating case do not overlap");
   if(exact){// числа из STEP пользователя (Micro Ø42, 20:1, M3)
    Check(Near(lip[0].Bottom,20.0)&&Near(lip[0].Top,22.0)&&Near(above.Min(s=>s.Bottom),15.75)&&Near(above.Max(s=>s.Top),21.85)&&Near(middle[0].Bottom,8.15)&&Near(middle[0].Top,15.75),name+": matches the user's printed fix (lip Z 20…22, seat 15.75…21.85, teeth 8.15…15.75)");}
   var printed=PrintExport.Select(r.Model,null);Check(printed.Parts.Count==6,name+": six printed parts");
  }
  public static int Run(string folder){Directory.CreateDirectory(folder);
   try{
    Check(ReleaseSupport.Version==typeof(MainForm).Assembly.GetName().Version.ToString(3),"release matches assembly");
    var p=MicroPreset.Starter();Micro("micro 20:1 printed teeth",p,true);
    foreach(int ratio in new[]{9,30}){var q=MicroPreset.Starter();q.Ratio=ratio;if(Engine.FitOverall(q))Micro("micro "+ratio+":1",q,false);}
    foreach(double bolt in new[]{2.0,2.5}){var q=MicroPreset.Starter();q.ModelBolt=bolt;Micro("micro 20:1 M"+Engine.F(bolt),q,false);}
    var rollers=MicroPreset.Starter();rollers.IntegratedRing=false;Micro("micro 20:1 separate rollers",rollers,false);
    // Робот: все 6 суставов строятся с новым корпусом.
    var doc=Ui703Tests.Example();var build=RobotCad.Build(doc);Check(build.Model.Errors.Count==0,"robot example builds: "+string.Join("|",build.Model.Errors.Take(2)));
    var range=RobotSolver.CheckRange(build,24);Check(range.PotentialCollisions==0,"robot: no collisions");
    lines.Add((failures==0?"PASS ":"FAIL ")+lines.Count+" assertions");File.WriteAllLines(Path.Combine(folder,"ui708-results.txt"),lines);return failures==0?0:1;}
   catch(Exception ex){lines.Add("ERROR "+ex);File.WriteAllLines(Path.Combine(folder,"ui708-results.txt"),lines);return 1;}}
 }
}
