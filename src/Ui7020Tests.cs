using System;using System.IO;using System.Linq;using System.Collections.Generic;
namespace GearLab {
 // 7.0.20: многоступенчатый циклоидальный и изменение габарита мышью на чертеже.
 public static partial class Ui7020Tests {
  static readonly List<string> lines=new List<string>();static int failures;static string logFile;
  static void Check(bool ok,string name){lines.Add((ok?"PASS ":"FAIL ")+name);if(!ok)failures++;if(logFile!=null)File.AppendAllText(logFile,lines[lines.Count-1]+"\r\n");}
  static Parameters Multi(double ratio,int stages){var p=Engine.Starter(0);p.CycloidStages=stages;p.Ratio=ratio;return p;}
  public static int Run(string folder){Directory.CreateDirectory(folder);logFile=Path.Combine(folder,"ui7020-progress.txt");File.WriteAllText(logFile,"");
   try{
    Check(ReleaseSupport.Version==typeof(MainForm).Assembly.GetName().Version.ToString(3),"release matches assembly");
    Check(MultiCycloid.Split(100,2).SequenceEqual(new[]{10,10})&&MultiCycloid.Split(200,2).Aggregate(1,(a,x)=>a*x)==200&&MultiCycloid.Split(1000,3).SequenceEqual(new[]{10,10,10}),"разбиение: 100 → 10×10, 200 → "+string.Join("×",MultiCycloid.Split(200,2))+", 1000 → 10×10×10");
    var table=new List<string>();
    foreach(var c in new[]{new double[]{100,2},new double[]{50,2},new double[]{300,2},new double[]{1000,3}}){var p=Multi(c[0],(int)c[1]);var r=Engine.Calculate(p);Check(r.Valid&&r.Model!=null&&r.Model.Valid,Engine.F(c[0])+":1, "+c[1]+" ступени: расчёт и сборка "+string.Join("; ",r.Errors.Concat(r.Model==null?(IEnumerable<string>)new string[0]:r.Model.Errors)));if(!r.Valid||r.Model==null)continue;
     Check(Math.Abs(r.Actual-c[0])<1e-9&&r.MultiStages.Count==(int)c[1]&&r.Train!=null,Engine.F(c[0])+":1: фактическое i="+Engine.F(r.Actual)+", ступеней "+r.MultiStages.Count);
     var m=r.Model;int discs=m.Parts.Count(q=>q.Id.Contains("DISC")&&!q.Reference);Check(m.Parts.Count(q=>q.Reference)>=1&&m.Parts.Any(q=>q.Id=="SH_MODULE_1")&&m.Parts.Any(q=>q.Id=="SH_MODULE_"+(int)c[1]),Engine.F(c[0])+":1: общий корпус из "+c[1]+" модулей, один мотор ("+m.Parts.Count+" деталей)");
     var built=CadBuilder.Build(r,false);Check(ReferenceEquals(built,r.Model),Engine.F(c[0])+":1: повторное построение не теряет сборку");
     int moving=0;foreach(var q in m.Parts){var mo=PartMotion.Bind(r,q);if(mo.Kind=="train")moving++;}Check(moving>0,Engine.F(c[0])+":1: анимация цепочки ("+moving+" подвижных деталей)");
     var map=ExplodeLayout.Build(m);Check(map!=null,"разнесённый вид строится");
     table.Add(Engine.F(c[0])+":1 = "+string.Join("×",r.MultiStages.Select(x=>Engine.F(x.Ratio)))+", корпус "+Engine.F(r.Width)+"×"+Engine.F(r.Depth)+" мм, деталей "+m.Parts.Count);}
    var bad=Multi(10,2);var br=Engine.Calculate(bad);Check(!br.Valid&&br.Errors.Any(e=>e.Contains("от 25")),"10:1 на двух ступенях — понятная ошибка: "+string.Join("; ",br.Errors));
    var one=Engine.Starter(0);var or=Engine.Calculate(one);Check(or.Valid&&or.MultiStages.Count==0&&or.Train==null,"одноступенчатый циклоидальный не изменился");
    var saved=ReleaseSupport.Parse(ReleaseSupport.Serialize(Multi(100,2)));Check(saved.CycloidStages==2,"число ступеней сохраняется в проекте");var old=ReleaseSupport.Parse(ReleaseSupport.Serialize(Engine.Starter(0)).Replace("\"CycloidStages\":1,",""));Check(old.CycloidStages==1,"старый проект без поля — 1 ступень");
    foreach(var t in table)lines.Add("INFO "+t);
    var pr=Engine.Calculate(Multi(100,2));if(pr.Valid){var zip=Path.Combine(folder,"multi100-print.zip");PrintExport.Zip(PrintExport.Select(pr.Model,null),zip);using(var z=System.IO.Compression.ZipFile.OpenRead(zip)){int stl=z.Entries.Count(e=>e.FullName.EndsWith(".stl"));lines.Add("INFO печать: "+string.Join(", ",z.Entries.Select(e=>e.FullName)));Check(stl>=8,"ZIP для печати 100:1: "+stl+" STL");}
     if(!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("GEARLAB_KERNEL_BRIDGE"))){var step=Path.Combine(folder,"multi100.step");StepExport.Write(pr.Model,step);Check(File.Exists(step)&&new FileInfo(step).Length>50000,"STEP 100:1 записан ("+new FileInfo(step).Length/1024+" КБ)");}}
    var dr=Engine.Calculate(Multi(100,2));if(dr.Valid){Ui7014Tests.Dump(dr,Path.Combine(folder,"multi100.json"),false);Ui7014Tests.Dump(dr,Path.Combine(folder,"multi100x.json"),true);}
    UiPart(folder);
    lines.Add((failures==0?"PASS ":"FAIL ")+lines.Count+" assertions");File.WriteAllLines(Path.Combine(folder,"ui7020-results.txt"),lines);return failures==0?0:1;}
   catch(Exception ex){lines.Add("ERROR "+ex);File.WriteAllLines(Path.Combine(folder,"ui7020-results.txt"),lines);return 1;}}
  static partial void UiPart(string folder);
 }
}
