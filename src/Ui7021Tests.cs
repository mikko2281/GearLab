using System;using System.IO;using System.Linq;using System.Collections.Generic;using System.Drawing;using System.Windows.Forms;
namespace GearLab {
 // 7.0.21: Micro-компоновки меняют размер (квадрат от 42 мм), в том числе мышью на чертеже.
 static class ParamExt7021{public static Parameters With(this Parameters p,double size){p.Overall=size;p.AutoFit=true;return p;}}
 public static class Ui7021Tests {

  static readonly List<string> lines=new List<string>();static int failures;static string logFile;
  static void Check(bool ok,string name){lines.Add((ok?"PASS ":"FAIL ")+name);if(!ok)failures++;if(logFile!=null)File.AppendAllText(logFile,lines[lines.Count-1]+"\r\n");}
  static double[] Box(CadAssembly m){var a=new CadAssembly();a.Parts.AddRange(m.Parts.Where(q=>!q.Reference));return a.Bounds();}
  public static int Run(string folder){Directory.CreateDirectory(folder);logFile=Path.Combine(folder,"ui7021-progress.txt");File.WriteAllText(logFile,"");
   try{
    Check(ReleaseSupport.Version==typeof(MainForm).Assembly.GetName().Version.ToString(3),"release matches assembly");
    var kinds=new List<KeyValuePair<string,Func<Parameters>>>{new KeyValuePair<string,Func<Parameters>>("Micro циклоида 20:1",MicroPreset.Starter),new KeyValuePair<string,Func<Parameters>>("Micro планетарный 4:1",MicroPlanetPreset.Starter),new KeyValuePair<string,Func<Parameters>>("Micro ПТК 15:1",MicroPtkPreset.Starter),new KeyValuePair<string,Func<Parameters>>("Micro планетарный 12:1 (2 ступени)",()=>{var q=MicroPlanetPreset.Starter();q.PlanetStages=2;q.Ratio=12;Engine.FitOverall(q);return q;})};
    foreach(var k in kinds){var row=new List<string>();double prevBearing=0;
     foreach(double size in new[]{42.0,46,50,56,64,80,100}){var p=k.Value();p.Overall=size;p.AutoFit=true;bool fit=Engine.FitOverall(p);var r=Engine.Calculate(Engine.Clone(p));if(r.Valid)r.Model=CadBuilder.Build(r,false);bool ok=fit&&r.Valid&&r.Model!=null&&r.Model.Valid;
      Check(ok,k.Key+", квадрат "+size+": строится "+(ok?"":string.Join("; ",r.Errors.Concat(r.Model==null?(IEnumerable<string>)new string[0]:r.Model.Errors))));if(!ok){row.Add(size+": нет");{string dg="INFO diag "+k.Key+" "+size+": "+MicroSize.Diagnose(k.Value().With(size));lines.Add(dg);File.AppendAllText(logFile,dg+"\r\n");}continue;}
      var b=Box(r.Model);double side=Math.Max(b[1]-b[0],b[3]-b[2]);Check(Math.Abs(side-size)<.6,k.Key+", "+size+": корпус "+Engine.F(b[1]-b[0])+"×"+Engine.F(b[3]-b[2])+" мм");
      var adapters=r.Model.Parts.Where(q=>!q.Reference&&q.Role=="fixed").SelectMany(q=>q.Sections.Where(x=>x.Top<=1e-9).Select(x=>x.Outer.Bounds())).ToList();Check(adapters.Count>0&&adapters.All(o=>o[0]>=-21.01&&o[1]<=21.01&&o[2]>=-21.01&&o[3]<=21.01),k.Key+", "+size+": крепление к NEMA 17 (адаптер под плитой) осталось 42×42 мм");
      Check(p.ModelCaseOuter>=prevBearing-1e-9,k.Key+", "+size+": опора "+Engine.F(p.ModelCaseInner)+"×"+Engine.F(p.ModelCaseOuter)+"×"+Engine.F(p.ModelCaseBearingB)+" не меньше, чем у меньшего корпуса");prevBearing=p.ModelCaseOuter;
      var bad=Ui7015Tests.Blocked(r.Model);Check(bad.Count==0,k.Key+", "+size+": опоры надеваются "+string.Join("; ",bad));
      int meshErr=0;string meshMsg="";foreach(var q in r.Model.Parts){try{SceneMesher.Build(q,System.Threading.CancellationToken.None);}catch(Exception ex){meshErr++;if(meshMsg.Length<300)meshMsg+=q.Label+": "+ex.Message+"; ";}}Check(meshErr==0,k.Key+", "+size+": детали триангулируются "+meshMsg);
      row.Add(size+": опора "+Engine.F(p.ModelCaseInner)+"×"+Engine.F(p.ModelCaseOuter)+(p.Kind==4?", шарик Ø"+Engine.F(p.BallDiameter)+", R"+Engine.F(p.Radius)+(MicroPtkPreset.Corner(p)?", угловые винты":", винты мотора"):p.Kind==3?", m"+Engine.F(p.Module)+" "+r.Z1+"/"+r.Z2:", R"+Engine.F(p.Radius)+" e"+Engine.F(p.Eccentric))+", высота "+Engine.F(r.Depth));
      if(size==64){Ui7014Tests.Dump(r,Path.Combine(folder,"micro"+p.Kind+(p.PlanetStages>1?"multi":"")+"-64.json"),false);}}
     lines.Add("INFO "+k.Key+" — "+string.Join(" | ",row));}
    var ptk=MicroPtkPreset.Starter();ptk.Overall=64;MicroSize.SetBearing(ptk,new double[]{45,55,6});/* 7.0.23: опора задаётся явно — сама она больше не меняется */Engine.FitOverall(ptk);File.WriteAllText(Path.Combine(folder,"micro-ptk-64.gear.json"),ReleaseSupport.Serialize(ptk),new System.Text.UTF8Encoding(true));var pr=Engine.Calculate(ptk);pr.Model=CadBuilder.Build(pr,false);var bolts=pr.Model.Parts.Where(q=>q.Id.Contains("HOUSING_BOLT")).ToList();var nuts=pr.Model.Parts.Where(q=>q.Id.Contains("HOUSING_NUT")).ToList();var ms=pr.Model.Parts.Where(q=>q.Id.Contains("MOTOR_SCREW")).ToList();var h=MicroPtkPreset.Heights(ptk);
    Check(MicroPtkPreset.Corner(ptk)&&bolts.Count==4&&nuts.Count==4&&ms.Count==4&&MicroPtkPreset.ScrewLengths.Contains((int)h.ScrewLength)&&MicroPtkPreset.ScrewLengths.Contains((int)h.MotorLength),"ПТК 64 мм: 4 угловых винта M3×"+Engine.F(h.ScrewLength)+" с гайками, мотор — 4 винта M3×"+Engine.F(h.MotorLength)+" (в резьбе "+Engine.F(h.MotorLength-ptk.MicroAdapterHeight-h.MotorSeat)+" мм)");
    if(!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("GEARLAB_KERNEL_BRIDGE"))){var step=Path.Combine(folder,"micro-ptk-64.step");StepExport.Write(pr.Model,step);Check(File.Exists(step)&&new FileInfo(step).Length>100000,"ПТК 64 мм: STEP записан ("+new FileInfo(step).Length/1024+" КБ)");var zip=Path.Combine(folder,"micro-ptk-64.zip");PrintExport.Zip(PrintExport.Select(pr.Model,null),zip);using(var z=System.IO.Compression.ZipFile.OpenRead(zip))Check(z.Entries.Count(e=>e.FullName.EndsWith(".stl"))==5,"ПТК 64 мм: ZIP для печати — 5 STL");}
    Check(ms.All(q=>q.Sections.Max(x=>x.Top)<=h.Base+1e-6),"ПТК 64 мм: головки винтов мотора утоплены в основании (под кольцом)");
    var small=MicroPtkPreset.Starter();Check(!MicroPtkPreset.Corner(small)&&MicroPtkPreset.Size(small)==42,"ПТК 42 мм: прежняя схема — длинные винты мотора");
    var old=ReleaseSupport.Parse(ReleaseSupport.Serialize(MicroPtkPreset.Starter()).Replace("\"Overall\":42,","\"Overall\":0,"));var orr=Engine.Calculate(old);Check(orr.Valid&&MicroPtkPreset.Size(old)==42,"старый проект ПТК с габаритом 0 открывается как 42 мм");
    if(Environment.GetEnvironmentVariable("GL_SKIPUI")==null)using(var form=new MainForm(new TestDialogs()))form.Ui7021Drive(folder,Check);
    lines.Add((failures==0?"PASS ":"FAIL ")+lines.Count+" assertions");File.WriteAllLines(Path.Combine(folder,"ui7021-results.txt"),lines);return failures==0?0:1;}
   catch(Exception ex){lines.Add("ERROR "+ex);File.WriteAllLines(Path.Combine(folder,"ui7021-results.txt"),lines);return 1;}}
 }
 public partial class MainForm {
  internal void Ui7021Drive(string folder,Action<bool,string> check){Opacity=0;ShowInTaskbar=false;Width=1400;Height=900;Show();animation.Stop();/* в Wine первый DoEvents сразу после Show с Micro-проектом зависает (причина не выяснена; программа с Micro-проектом в Wine открывается) — сначала обычный циклоидальный */var warm=Engine.Starter(0);Engine.SetPreset(warm,2);Apply(warm,true);Application.DoEvents();
   foreach(var start in new Func<Parameters>[]{MicroPreset.Starter,MicroPtkPreset.Starter}){Apply(start(),true);Application.DoEvents();if(!canvas.ResizeMode)resizeButton.PerformClick();Application.DoEvents();
    using(var bmp=new Bitmap(canvas.Width,canvas.Height)){canvas.DrawToBitmap(bmp,new Rectangle(0,0,canvas.Width,canvas.Height));}
    string name=p.Kind==4?"ptk":"cycloid";double before=canvas.CurrentDiameter;var hnd=Point.Round(canvas.Handles()[0]);check(before==42&&canvas.BeginResize(hnd),"Micro "+name+": квадрат 42 мм, ручку можно схватить");
    canvas.DragResize(new Point(hnd.X+(int)(11*canvas.ScreenScale),hnd.Y+(int)(30*canvas.ScreenScale)));check(Math.Abs(canvas.DragDiameter-64)<=1.01,"тянем ручку вправо на 11 мм — сторона "+Engine.F(canvas.DragDiameter)+" (квадрат меряется по оси, а не по радиусу)");
    using(var bmp=new Bitmap(canvas.Width,canvas.Height)){canvas.DrawToBitmap(bmp,new Rectangle(0,0,canvas.Width,canvas.Height));bmp.Save(Path.Combine(folder,"micro-"+name+"-drag.png"));}
    canvas.EndResize(false);Application.DoEvents();check(result.Valid&&Math.Abs(p.Overall-64)<1.01&&p.ModelCaseOuter==37,"Micro "+name+": отпустили — корпус "+Engine.F(p.Overall)+" мм, опора осталась "+Engine.F(p.ModelCaseInner)+"×"+Engine.F(p.ModelCaseOuter)+" (с 7.0.23 подшипник сам не меняется), расчёт верный");
    using(var bmp=new Bitmap(canvas.Width,canvas.Height)){canvas.DrawToBitmap(bmp,new Rectangle(0,0,canvas.Width,canvas.Height));bmp.Save(Path.Combine(folder,"micro-"+name+"-64.png"));}
    var h2=Point.Round(canvas.Handles()[2]);canvas.BeginResize(h2);canvas.DragResize(Point.Round(canvas.Origin));canvas.EndResize(false);Application.DoEvents();check(Math.Abs(p.Overall-42)<1e-9&&result.Valid,"Micro "+name+": меньше 42 мм не сжимается — "+Engine.F(p.Overall)+" мм, снова строится");}
   resizeButton.PerformClick();Hide();}
 }
}
