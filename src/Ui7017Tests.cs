using System;using System.IO;using System.Linq;using System.Collections.Generic;
namespace GearLab {
 // 7.0.17: в Micro-компоновках вместо болванки мотора — 3D-модель NEMA 17 из STEP пользователя.
 public static class Ui7017Tests {
  static readonly List<string> lines=new List<string>();static int failures;
  static void Check(bool ok,string name){lines.Add((ok?"PASS ":"FAIL ")+name);if(!ok)failures++;}
  static Result Model(Parameters p){var r=Engine.Calculate(Engine.Clone(p));if(r.Valid)r.Model=CadBuilder.Build(r,false);return r;}
  static double[] Box(CadPart q){var a=new CadAssembly();a.Parts.Add(q);return a.Bounds();}
  public static int Run(string folder){Directory.CreateDirectory(folder);
   try{
    Check(ReleaseSupport.Version==typeof(MainForm).Assembly.GetName().Version.ToString(3),"release matches assembly");
    var cases=new List<KeyValuePair<string,Parameters>>{new KeyValuePair<string,Parameters>("Micro ПТК 15:1",MicroPtkPreset.Starter()),new KeyValuePair<string,Parameters>("Micro циклоида 20:1",MicroPreset.Starter()),new KeyValuePair<string,Parameters>("Micro планетарный 4:1",MicroPlanetPreset.Starter())};
    var multi=MicroPlanetPreset.Starter();multi.PlanetStages=2;multi.Ratio=12;Engine.FitOverall(multi);cases.Add(new KeyValuePair<string,Parameters>("Micro планетарный 12:1",multi));
    foreach(var c in cases){var r=Model(c.Value);var p=r.P;Check(r.Valid&&r.Model!=null&&r.Model.Valid,c.Key+": строится");if(r.Model==null)continue;
     var motor=r.Model.Parts.Where(q=>q.Id.Contains("MOTOR_REFERENCE")&&!MotorStepShaft.IsShaft(q)).ToList();/* 7.0.18: вал — отдельная деталь, проверяется в Ui7018 */Check(motor.Count==MotorStepModel.Count&&motor.All(q=>q.Reference&&q.MeshOverride!=null)&&Enumerable.Range(0,MotorStepModel.Count).All(i=>motor.Any(q=>MotorStepModel.Index(q)==i)),c.Key+": мотор — 6 тел из STEP вместо болванки");
     var body=motor.First(q=>MotorStepModel.Index(q)==0);double face=-p.MicroAdapterHeight;var b=Box(body);var fm=motor.First(q=>MotorStepModel.Index(q)==2);double flange=fm.MeshOverride.Points.Where(v=>Math.Sqrt(v.X*v.X+v.Y*v.Y)>15).Max(v=>v.Z)+fm.Placement.OffsetZ;Check(Math.Abs(body.Placement.OffsetZ-face)<1e-9&&Math.Abs(flange-face)<.3&&b[5]<face&&Math.Abs(b[0]+b[1])<.6&&Math.Abs(b[2]+b[3])<.6&&b[1]-b[0]>41&&b[1]-b[0]<43,c.Key+": статор под основанием, торец фланца на z="+Engine.F(flange)+" (основание с адаптером начинается с "+Engine.F(face)+"), по оси, ширина "+Engine.F(b[1]-b[0]));
     var front=r.Model.Parts.FirstOrDefault(MotorStepShaft.IsShaft)??motor.First(q=>MotorStepModel.Index(q)==2);var f=Box(front);Check(f[5]>face+20&&f[5]<face+MotorStepModel.ShaftLength+.5,c.Key+": вал мотора из STEP поднимается до z="+Engine.F(f[5]));
     var map=ExplodeLayout.Build(r.Model);Check(motor.All(q=>Math.Abs(map[q])<1e-9),c.Key+": в разнесённом виде мотор неподвижен");
     Check(!PrintExport.Select(r.Model,null).Parts.Any(q=>q.Id.Contains("MOTOR_REFERENCE")),c.Key+": мотор не попадает в печать");
     int meshErrors=0;foreach(var q in motor){try{if(SceneMesher.Build(q,System.Threading.CancellationToken.None).Points.Count()==0)meshErrors++;}catch{meshErrors++;}}Check(meshErrors==0,c.Key+": тела мотора показываются");
     if(!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("GEARLAB_KERNEL_BRIDGE"))&&c.Key.Contains("15:1")||c.Key.Contains("20:1")&&!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("GEARLAB_KERNEL_BRIDGE"))){var step=Path.Combine(folder,(c.Key.Contains("15:1")?"micro-ptk":"micro-cycloid")+"-motor.step");StepExport.Write(r.Model,step);string text=File.ReadAllText(step);int solids=System.Text.RegularExpressions.Regex.Matches(text,"MANIFOLD_SOLID_BREP|BREP_WITH_VOIDS").Count;Check(new FileInfo(step).Length>100000&&(text.Contains("MOTOR_REFERENCE")||solids>=r.Model.Parts.Count(q=>!MotorStepShaft.IsShaft(q))),c.Key+": STEP с мотором записан ("+new FileInfo(step).Length/1024+" КБ, тел "+solids+" при "+r.Model.Parts.Count+" деталях)");}
     if(c.Key.Contains("15:1")){Ui7014Tests.Dump(r,Path.Combine(folder,"ptk-motor.json"),false);Ui7014Tests.Dump(r,Path.Combine(folder,"ptk-motor-x.json"),true);}}
    var plain=Engine.Starter(0);Engine.SetPreset(plain,2);var pr=Model(plain);Check(pr.Valid&&pr.Model.Valid&&pr.Model.Parts.Count(q=>q.Id.Contains("MOTOR_REFERENCE"))<=1&&pr.Model.Parts.Where(q=>q.Id.Contains("MOTOR_REFERENCE")).All(q=>q.MeshOverride==null),"обычная компоновка: мотор по параметрам, как раньше");
    var odd=MicroPtkPreset.Starter();odd.MotorFrame=56;odd.MotorMount=47;odd.MotorPilot=38;var orr=Model(odd);Check(orr.Model==null||!orr.Model.Parts.Any(q=>MotorStepModel.Index(q)>=0),"мотор не NEMA 17 — STEP-модель не подставляется");
    lines.Add((failures==0?"PASS ":"FAIL ")+lines.Count+" assertions");File.WriteAllLines(Path.Combine(folder,"ui7017-results.txt"),lines);return failures==0?0:1;}
   catch(Exception ex){lines.Add("ERROR "+ex);File.WriteAllLines(Path.Combine(folder,"ui7017-results.txt"),lines);return 1;}}
 }
}
