using System;using System.IO;using System.Linq;using System.Collections.Generic;using System.Windows.Media.Media3D;
namespace GearLab {
 // 7.0.18: вал мотора из STEP вращается в анимации вместе со входом редуктора.
 public static class Ui7018Tests {
  static readonly List<string> lines=new List<string>();static int failures;
  static void Check(bool ok,string name){lines.Add((ok?"PASS ":"FAIL ")+name);if(!ok)failures++;}
  static Result Model(Parameters p){var r=Engine.Calculate(Engine.Clone(p));if(r.Valid)r.Model=CadBuilder.Build(r,false);return r;}
  public static int Run(string folder){Directory.CreateDirectory(folder);
   try{
    Check(ReleaseSupport.Version==typeof(MainForm).Assembly.GetName().Version.ToString(3),"release matches assembly");
    var full=MotorStepModel.Mesh(2);var sh=MotorStepShaft.Shaft();var cv=MotorStepShaft.Cover();Check(sh.Indices.Length+cv.Indices.Length==full.Indices.Length&&sh.Indices.Length>0,"тело 2 STEP разделено на вал ("+sh.Indices.Length/3+" треуг.) и крышку ("+cv.Indices.Length/3+"), ничего не потеряно");
    double rmax=sh.Points.Max(v=>Math.Sqrt(v.X*v.X+v.Y*v.Y)),zmax=sh.Points.Max(v=>v.Z);Check(rmax<=MotorStepModel.Shaft/2+.12&&Math.Abs(zmax-MotorStepModel.ShaftLength)<.1,"вал — цилиндр R"+Engine.F(rmax)+" до z="+Engine.F(zmax)+" от торца мотора");
    var cases=new List<KeyValuePair<string,Parameters>>{new KeyValuePair<string,Parameters>("Micro ПТК 15:1",MicroPtkPreset.Starter()),new KeyValuePair<string,Parameters>("Micro циклоида 20:1",MicroPreset.Starter()),new KeyValuePair<string,Parameters>("Micro планетарный 4:1",MicroPlanetPreset.Starter())};
    foreach(var c in cases){var r=Model(c.Value);Check(r.Valid&&r.Model!=null&&r.Model.Valid,c.Key+": строится");if(r.Model==null)continue;
     var shaft=r.Model.Parts.Where(MotorStepShaft.IsShaft).ToList();Check(shaft.Count==1&&shaft[0].Reference&&shaft[0].Id.Contains("MOTOR_REFERENCE"),c.Key+": вал мотора — отдельная деталь");if(shaft.Count!=1)continue;
     var m=PartMotion.Bind(r,shaft[0]);var input=r.Model.Parts.First(q=>q.Id=="wave_input"||q.Id.Contains("ECCENTRIC_SHAFT")||q.Id.Contains("SUN_SHAFT"));var mi=PartMotion.Bind(r,input);
     double phase=.9;var a=m.At(phase,0);var b=mi.At(phase,0);var probe=new Point3D(2,0,0);var pa=a.Transform(probe);var pb=b.Transform(probe);
     Check(m.Kind=="input"&&Math.Abs(Math.Atan2(pa.Y,pa.X)-phase)<1e-6&&Math.Abs(pa.X-pb.X)<1e-6&&Math.Abs(pa.Y-pb.Y)<1e-6,c.Key+": вал мотора поворачивается на тот же угол, что и вход ("+Engine.F(Math.Atan2(pa.Y,pa.X)*180/Math.PI)+"°)");
     var others=r.Model.Parts.Where(q=>q.Reference&&!MotorStepShaft.IsShaft(q)).ToList();Check(others.All(q=>{var t=PartMotion.Bind(r,q).At(phase,0);return t.IsIdentity||Math.Abs(t.Transform(probe).X-2)<1e-9&&Math.Abs(t.Transform(probe).Y)<1e-9;}),c.Key+": статор, крышки и разъём неподвижны");
     var map=ExplodeLayout.Build(r.Model);Check(Math.Abs(map[shaft[0]])<1e-9,c.Key+": в разнесённом виде вал остаётся в моторе");
     if(!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("GEARLAB_KERNEL_BRIDGE"))&&(c.Key.Contains("15:1")||c.Key.Contains("20:1"))){var step=Path.Combine(folder,(c.Key.Contains("15:1")?"micro-ptk":"micro-cycloid")+"-shaft.step");StepExport.Write(r.Model,step);string text=File.ReadAllText(step);int solids=System.Text.RegularExpressions.Regex.Matches(text,"MANIFOLD_SOLID_BREP|BREP_WITH_VOIDS").Count;Check(solids==r.Model.Parts.Count-1,c.Key+": STEP — вал не дублируется (тел "+solids+", деталей "+r.Model.Parts.Count+" с отдельным валом)");}
     }
    lines.Add((failures==0?"PASS ":"FAIL ")+lines.Count+" assertions");File.WriteAllLines(Path.Combine(folder,"ui7018-results.txt"),lines);return failures==0?0:1;}
   catch(Exception ex){lines.Add("ERROR "+ex);File.WriteAllLines(Path.Combine(folder,"ui7018-results.txt"),lines);return 1;}}
 }
}
