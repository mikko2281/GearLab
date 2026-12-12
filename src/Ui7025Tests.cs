using System;using System.IO;using System.Linq;using System.Collections.Generic;
namespace GearLab {
 // 7.0.25: разъёмный корпус Micro из 3 частей на болтах M2…M4.
 public static class Ui7025Tests {
  static readonly List<string> lines=new List<string>();static int failures;static string logFile;
  static void Check(bool ok,string name){lines.Add((ok?"PASS ":"FAIL ")+name);if(!ok)failures++;if(logFile!=null)File.AppendAllText(logFile,lines[lines.Count-1]+"\r\n");}
  static Result Model(Parameters p){var r=Engine.Calculate(Engine.Clone(p));if(r.Valid)r.Model=CadBuilder.Build(r,false);return r;}
  static Parameters Sized(Func<Parameters> make,double size,double bolt){var p=make();p.Overall=size;p.AutoFit=true;p.MicroCaseBolt=bolt;Engine.FitOverall(p);return p;}
  public static int Run(string folder){Directory.CreateDirectory(folder);logFile=Path.Combine(folder,"ui7025-progress.txt");File.WriteAllText(logFile,"");
   try{
    Check(typeof(ReleaseSupport).Assembly.GetName().Version.ToString(3)==ReleaseSupport.Version,"application and assembly versions match");
    var kinds=new List<KeyValuePair<string,Func<Parameters>>>{new KeyValuePair<string,Func<Parameters>>("Micro циклоида",MicroPreset.Starter),new KeyValuePair<string,Func<Parameters>>("Micro планетарный",MicroPlanetPreset.Starter)};
    foreach(var k in kinds){var table=new List<string>();
     foreach(double size in new[]{42.0,56,64,80,100}){var p=Sized(k.Value,size,3);var r=Model(p);bool ok=r.Valid&&r.Model!=null&&r.Model.Valid;Check(ok,k.Key+" "+size+": строится "+(ok?"":string.Join("; ",r.Errors.Concat(r.Model==null?(IEnumerable<string>)new string[0]:r.Model.Errors))));if(!ok)continue;var m=r.Model;
      var lower=m.Parts.FirstOrDefault(q=>q.Id.EndsWith("MICRO_CASE_WALL_LOWER"));var mid=m.Parts.First(q=>q.Id.EndsWith("MICRO_CASE_WALL"));var upper=m.Parts.FirstOrDefault(q=>q.Id.EndsWith("MICRO_CASE_WALL_UPPER"));double seat=p.ModelCaseOuter/2+Fits740.Radial(p);var ring=mid.Sections.Select(x=>x.Holes[0]).First(v=>!v.Circle);double ringMax=ring.Circle?ring.R:ring.Points.Max(v=>Math.Sqrt(v.X*v.X+v.Y*v.Y));bool split=lower!=null;
      Check(split?ringMax>=seat-.05:ringMax<=seat+.01,k.Key+" "+size+": "+(split?"разъёмный корпус — "+(p.Kind==3?"венец":"зацепы")+" R"+Engine.F(ringMax)+" больше посадки опоры R"+Engine.F(seat):"цельный корпус — "+(p.Kind==3?"венец":"зацепы")+" R"+Engine.F(ringMax)+" проходят через посадку R"+Engine.F(seat)));
      if(size>=64&&p.Kind==0)Check(split,k.Key+" "+size+": при большом корпусе зацепы растут вместе с ним (R "+Engine.F(p.Radius)+")");
      if(split){var bolts=m.Parts.Where(q=>q.Id.Contains("CASE_TIE_BOLT_SPLIT")).ToList();var nuts=m.Parts.Where(q=>q.Id.Contains("CASE_NUT_SPLIT")).ToList();int n=MicroSplit.Count(size/2);
       Check(bolts.Count==n&&nuts.Count==n&&bolts.All(q=>q.Label.Contains("M3")),k.Key+" "+size+": "+n+" болтов M3 и гаек — "+bolts[0].Label);
       Check(mid.Sections.Count==1&&lower.Sections.Min(x=>x.Bottom)<mid.Sections[0].Bottom&&upper.Sections.Max(x=>x.Top)>mid.Sections[0].Top&&Math.Abs(lower.Sections.Max(x=>x.Top)-mid.Sections[0].Bottom)<1e-9&&Math.Abs(upper.Sections.Min(x=>x.Bottom)-mid.Sections[0].Top)<1e-9,k.Key+" "+size+": 3 части стыкуются по плоскостям опор");
       double bmin=bolts.Min(q=>q.Sections.Min(x=>x.Bottom)),bmax=bolts.Max(q=>q.Sections.Max(x=>x.Top));Check(bmin>=lower.Sections.Min(x=>x.Bottom)-1e-6&&bmax<=upper.Sections.Max(x=>x.Top)+1e-6,k.Key+" "+size+": болты не выступают за корпус");
       var kindsMotion=new[]{lower,mid,upper,bolts[0],nuts[0]}.Select(q=>PartMotion.Bind(r,q).Kind).Distinct().ToList();Check(kindsMotion.Count==1&&kindsMotion[0]!="fixed",k.Key+" "+size+": части корпуса, болты и гайки вращаются вместе ("+kindsMotion[0]+")");
       var map=ExplodeLayout.Build(m);Check(map[lower]<=map[mid]&&map[mid]<=map[upper],k.Key+" "+size+": разнесённый вид — нижняя < средняя < верхняя");
       var printed=PrintExport.Select(m,null).Parts.Select(q=>q.Id).ToList();Check(printed.Contains(lower.Id)&&printed.Contains(mid.Id)&&printed.Contains(upper.Id),k.Key+" "+size+": все 3 части в печати");}
      var bad=Ui7015Tests.Blocked(m);Check(bad.Count==0,k.Key+" "+size+": опоры надеваются "+string.Join(";",bad));
      int me=0;foreach(var q in m.Parts){try{SceneMesher.Build(q,System.Threading.CancellationToken.None);}catch{me++;}}Check(me==0,k.Key+" "+size+": детали триангулируются");
      table.Add(size+": "+(split?"3 части":"цельный")+", R зацепов/венца "+Engine.F(ringMax)+(p.Kind==3?", m"+Engine.F(p.Module)+" "+r.Z1+"/"+r.Z2:", R "+Engine.F(p.Radius)));
      if(size==64)Ui7014Tests.Dump(r,Path.Combine(folder,"split"+p.Kind+"-64.json"),false);if(size==64)Ui7014Tests.Dump(r,Path.Combine(folder,"split"+p.Kind+"-64x.json"),true);}
     lines.Add("INFO "+k.Key+" — "+string.Join(" | ",table));}
    // Смена болта
    foreach(double b in new[]{2.0,2.5,4}){var p=Sized(MicroPreset.Starter,64,b);var r=Model(p);var bolts=r.Model==null?new List<CadPart>():r.Model.Parts.Where(q=>q.Id.Contains("CASE_TIE_BOLT_SPLIT")).ToList();Check(r.Valid&&r.Model.Valid&&bolts.Count>0&&bolts.All(q=>q.Label.Contains("M"+Engine.F(b))),"болты M"+Engine.F(b)+": "+(bolts.Count>0?bolts[0].Label:"нет")+", R зацепов "+Engine.F(p.Radius));}
    var p5=Sized(MicroPreset.Starter,64,5);var r5=Model(p5);Check(r5.Valid&&r5.Model.Valid&&!r5.Model.Parts.Any(q=>q.Id.Contains("CASE_TIE_BOLT_SPLIT")),"M5: гайка не помещается в нижнюю часть — корпус цельный, зацепы внутри опоры (R "+Engine.F(p5.Radius)+")");
    var p35=MicroPreset.Starter();p35.MicroCaseBolt=3.5;var r35=Model(p35);Check(r35.Model==null||!r35.Model.Valid,"M3,5 (нестандарт) — понятная ошибка");
    var ptk=MicroPtkPreset.Starter();ptk.Overall=64;Engine.FitOverall(ptk);var rp=Model(ptk);Check(rp.Valid&&rp.Model.Valid&&!rp.Model.Parts.Any(q=>q.Id.Contains("CASE_TIE_BOLT_SPLIT")),"ПТК не изменился (у него кольцо и крышка уже отдельные)");
    var old=ReleaseSupport.Parse(ReleaseSupport.Serialize(MicroPreset.Starter()).Replace("\"MicroCaseBolt\":3,",""));Check(old.MicroCaseBolt==3,"старый проект без поля — M3");
    if(!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("GEARLAB_KERNEL_BRIDGE"))){var sp=Sized(MicroPreset.Starter,64,3);var sr=Model(sp);var step=Path.Combine(folder,"split-64.step");StepExport.Write(sr.Model,step);Check(File.Exists(step)&&new FileInfo(step).Length>100000,"STEP разъёмного корпуса записан ("+new FileInfo(step).Length/1024+" КБ)");var zip=Path.Combine(folder,"split-64.zip");PrintExport.Zip(PrintExport.Select(sr.Model,null),zip);using(var z=System.IO.Compression.ZipFile.OpenRead(zip)){var names=z.Entries.Where(e=>e.FullName.EndsWith(".stl")).Select(e=>e.FullName).ToList();lines.Add("INFO zip: "+string.Join(", ",names));Check(names.Count(x=>x.Contains("CASE_WALL"))==3,"ZIP: 3 части корпуса");}}
    lines.Add((failures==0?"PASS ":"FAIL ")+lines.Count+" assertions");File.WriteAllLines(Path.Combine(folder,"ui7025-results.txt"),lines);return failures==0?0:1;}
   catch(Exception ex){lines.Add("ERROR "+ex);File.WriteAllLines(Path.Combine(folder,"ui7025-results.txt"),lines);return 1;}}
 }
}
