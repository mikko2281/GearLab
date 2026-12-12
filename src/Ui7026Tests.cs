using System;using System.IO;using System.Linq;using System.Collections.Generic;
namespace GearLab {
 // 7.0.26: высота Micro-редуктора (поле MicroHeight).
 public static class Ui7026Tests {
  static readonly List<string> lines=new List<string>();static int failures;static string logFile;
  static void Check(bool ok,string name){lines.Add((ok?"PASS ":"FAIL ")+name);if(!ok)failures++;if(logFile!=null)File.AppendAllText(logFile,lines[lines.Count-1]+"\r\n");}
  static double Span(CadAssembly m,string id,bool top){var q=m.Parts.FirstOrDefault(x=>x.Id.EndsWith(id));if(q==null)return double.NaN;return top?q.Sections.Max(s=>s.Top):q.Sections.Min(s=>s.Bottom);}
  public static int Run(string folder){Directory.CreateDirectory(folder);logFile=Path.Combine(folder,"ui7026-progress.txt");File.WriteAllText(logFile,"");
   try{
    Check(new Version(ReleaseSupport.Version)>=new Version("7.0.26"),"version >= 7.0.26");
    var kinds=new List<KeyValuePair<string,Func<Parameters>>>{new KeyValuePair<string,Func<Parameters>>("Micro циклоида",MicroPreset.Starter),new KeyValuePair<string,Func<Parameters>>("Micro планетарный",MicroPlanetPreset.Starter)};
    foreach(var k in kinds)foreach(double size in new[]{42.0,64}){var table=new List<string>();double prevH=0;
     var p0=k.Value();p0.Overall=size;p0.AutoFit=true;Engine.FitOverall(p0);var r0=Engine.Calculate(Engine.Clone(p0));double hmin=MicroHeight.Minimum(r0.P),h0=MicroPreset.BodyHeight(r0.P);
     Check(Math.Abs(h0-hmin)<.01&&p0.MicroHeight==0,k.Key+" "+size+": без поля высоты — прежняя (наименьшая) высота "+Engine.F(h0)+" мм");
     foreach(double h in new[]{0,30,45,60,80,100}){var p=k.Value();p.Overall=size;p.AutoFit=true;p.MicroHeight=h;bool fit=Engine.FitOverall(p);var r=Engine.Calculate(Engine.Clone(p));if(r.Valid)r.Model=CadBuilder.Build(r,false);bool ok=fit&&r.Valid&&r.Model!=null&&r.Model.Valid;
      string tag=k.Key+" "+size+" мм, высота "+(h==0?"0 (как было)":Engine.F(h));Check(ok,tag+": строится "+(ok?"":string.Join("; ",r.Errors.Concat(r.Model==null?(IEnumerable<string>)new string[0]:r.Model.Errors))));if(!ok){table.Add(h+": нет");continue;}
      var q=r.P;var m=r.Model;double body=MicroPreset.BodyHeight(q),want=h==0?hmin:Math.Max(h,hmin);
      Check(body<=want+.01&&body>=want-q.Discs*.1-.01,tag+": высота корпуса "+Engine.F(body)+" мм (диски/шестерни "+Engine.F(q.Thickness)+" мм)");
      double real=Span(m,"MICRO_FIXED_FRONT",true)-Span(m,"MICRO_FIXED_BASE",false);Check(real>prevH,tag+": 3D-модель выше предыдущей ("+Engine.F(real)+" мм от низа плиты до верха крышки)");prevH=real;
      double packet=MicroHeight.Packet(q);Check(q.MicroRollerLength>=packet-1e-9,tag+": втулки "+Engine.F(q.MicroRollerLength)+" мм "+(MicroHeight.Standard(q)?"из стандартного ряда":"— отрезать по месту")+", пакет "+Engine.F(packet));
      Check(r.Metrics.Any(x=>x[0]=="Micro: высота корпуса"),tag+": высота показана в результатах");
      var ties=m.Parts.Where(x=>x.Id.Contains("FRAME_TIE_ROD")).ToList();Check(ties.Count>0&&ties.All(t=>t.Sections.Max(s=>s.Top)<=Span(m,"MICRO_FIXED_FRONT",true)+1e-6),tag+": стяжки удлинились ("+string.Join(", ",ties.Select(t=>t.Label).Distinct())+")");
      var bad=Ui7015Tests.Blocked(m);Check(bad.Count==0,tag+": опоры надеваются "+string.Join(";",bad));
      int me=0;foreach(var part in m.Parts){try{SceneMesher.Build(part,System.Threading.CancellationToken.None);}catch{me++;}}Check(me==0,tag+": детали триангулируются");
      table.Add((h==0?"0":Engine.F(h))+"→"+Engine.F(body)+" (t "+Engine.F(q.Thickness)+", втулки "+Engine.F(q.MicroRollerLength)+(m.Parts.Any(x=>x.Id.Contains("CASE_TIE_BOLT_SPLIT"))?", 3 части":"")+")");
      if(size==64&&h==80)Ui7014Tests.Dump(r,Path.Combine(folder,"tall"+q.Kind+"-64-80.json"),false);}
     lines.Add("INFO "+k.Key+" "+size+" — "+string.Join(" | ",table));}
    var low=MicroPreset.Starter();low.MicroHeight=5;var rl=Engine.Calculate(low);Check(rl.Valid&&Math.Abs(MicroPreset.BodyHeight(rl.P)-MicroHeight.Minimum(rl.P))<.01&&rl.Notes.Any(n=>n.Contains("меньше наименьшей")),"высота меньше наименьшей — берётся наименьшая и пишется пояснение");
    var ptk=MicroPtkPreset.Starter();ptk.MicroHeight=80;Check(!MicroHeight.Is(ptk),"ПТК поле не использует");
    var old=ReleaseSupport.Parse(ReleaseSupport.Serialize(MicroPreset.Starter()).Replace("\"MicroHeight\":0,",""));Check(old.MicroHeight==0,"старый проект без поля — высота 0 (как было)");
    var saved=MicroPreset.Starter();saved.MicroHeight=60;var back=ReleaseSupport.Parse(ReleaseSupport.Serialize(saved));Check(back.MicroHeight==60,"высота сохраняется в проекте");
    if(!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("GEARLAB_KERNEL_BRIDGE"))){var sp=MicroPreset.Starter();sp.Overall=64;sp.AutoFit=true;sp.MicroHeight=80;Engine.FitOverall(sp);var sr=Engine.Calculate(Engine.Clone(sp));sr.Model=CadBuilder.Build(sr,false);var step=Path.Combine(folder,"tall-64-80.step");StepExport.Write(sr.Model,step);Check(File.Exists(step)&&new FileInfo(step).Length>100000,"STEP высокого редуктора записан ("+new FileInfo(step).Length/1024+" КБ)");var zip=Path.Combine(folder,"tall-64-80.zip");PrintExport.Zip(PrintExport.Select(sr.Model,null),zip);using(var z=System.IO.Compression.ZipFile.OpenRead(zip))Check(z.Entries.Count(e=>e.FullName.EndsWith(".stl"))>=5,"ZIP печати высокого редуктора");}
    lines.Add((failures==0?"PASS ":"FAIL ")+lines.Count+" assertions");File.WriteAllLines(Path.Combine(folder,"ui7026-results.txt"),lines);return failures==0?0:1;}
   catch(Exception ex){lines.Add("ERROR "+ex);File.WriteAllLines(Path.Combine(folder,"ui7026-results.txt"),lines);return 1;}}
 }
}
