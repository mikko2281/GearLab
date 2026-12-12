using System;using System.IO;using System.Linq;using System.Collections.Generic;using System.Drawing;
namespace GearLab {
 // 7.0.16: Micro-компоновка ПТК (шариковый волновой) в корпусе NEMA 17.
 public static class Ui7016Tests {
  static readonly List<string> lines=new List<string>();static int failures;
  static void Check(bool ok,string name){lines.Add((ok?"PASS ":"FAIL ")+name);if(!ok)failures++;}
  static Result Model(Parameters p){var r=Engine.Calculate(Engine.Clone(p));if(r.Valid)r.Model=CadBuilder.Build(r,false);return r;}
  static PointF Rot(PointF v,double a){double c=Math.Cos(a),s=Math.Sin(a);return new PointF((float)(v.X*c-v.Y*s),(float)(v.X*s+v.Y*c));}
  static double Seg(PointF a,PointF b,double x,double y){double dx=b.X-a.X,dy=b.Y-a.Y,l=dx*dx+dy*dy,t=l<1e-12?0:Math.Max(0,Math.Min(1,((x-a.X)*dx+(y-a.Y)*dy)/l));double px=a.X+t*dx-x,py=a.Y+t*dy-y;return Math.Sqrt(px*px+py*py);}
  static double Dist(PointF[] poly,double x,double y){double best=1e9;for(int i=0;i<poly.Length;i++)best=Math.Min(best,Seg(poly[i],poly[(i+1)%poly.Length],x,y));return best;}
  static bool InPoly(PointF[] poly,double x,double y){bool inside=false;for(int i=0,j=poly.Length-1;i<poly.Length;j=i++)if((poly[i].Y>y)!=(poly[j].Y>y)&&x<(poly[j].X-poly[i].X)*(y-poly[i].Y)/(poly[j].Y-poly[i].Y)+poly[i].X)inside=!inside;return inside;}
  static CadPart Find(CadAssembly m,string code){return m.Parts.FirstOrDefault(q=>q.Id==code||q.Id.EndsWith("_"+code));}

  static void Geometry(string name,Parameters start){var r=Model(start);var p=r.P;Check(r.Valid&&r.Model!=null&&r.Model.Valid,name+": расчёт и 3D-сборка без ошибок "+string.Join("; ",r.Errors.Concat(r.Model==null?(IEnumerable<string>)new string[0]:r.Model.Errors)));if(r.Model==null||!r.Model.Valid)return;var m=r.Model;int z=(int)p.Ratio;var h=MicroPtkPreset.Heights(p);
   var real=m.Parts.Where(q=>!q.Reference).ToList();var b=new CadAssembly();b.Parts.AddRange(real);var bounds=b.Bounds();Check(bounds[0]>=-21.01&&bounds[1]<=21.01&&bounds[2]>=-21.01&&bounds[3]<=21.01,name+": корпус в квадрате 42 мм ("+Engine.F(bounds[1]-bounds[0])+" × "+Engine.F(bounds[3]-bounds[2])+")");
   var balls=m.Parts.Where(q=>q.Id.StartsWith("wave_ball")).ToList();var webs=m.Parts.Where(q=>q.Id.StartsWith("wave_output_web")).ToList();var output=m.Parts.First(q=>q.Id=="wave_output");var input=m.Parts.First(q=>q.Id=="wave_input");var ring=Find(m,"MICRO_PTK_RING");var cap=Find(m,"MICRO_PTK_CAP");var basePart=Find(m,"MICRO_PTK_BASE");
   Check(balls.Count==z&&webs.Count==z&&ring!=null&&cap!=null&&basePart!=null,name+": "+z+" шариков, "+z+" перемычек, основание, кольцо, крышка");if(ring==null||cap==null||basePart==null)return;
   Check(webs.All(w=>w.PrintWith==output.Id),name+": перемычки печатаются с выходом");
   var track=ring.Sections[0].Holes.First(q=>!q.Circle).Points;double D=p.BallDiameter,e=p.Eccentric,cam=p.Radius-e-D,c=p.Radius-e-D/2;var camSec=input.Sections.First(s=>s.Outer.Circle&&Math.Abs(s.Outer.Y-e)<1e-9);
   double minTrack=1e9,maxCam=0,minWeb=1e9,minWebCam=1e9,maxTrackGap=0;
   for(int k=0;k<96;k++){double phase=Engine.Tau*k/96*3.7;var cc=Rot(new PointF(0,(float)e),phase);var webPolys=webs.Select(w=>w.Sections[0].Outer.Points.Select(v=>Rot(v,-phase/z)).ToArray()).ToList();
    foreach(var wp in webPolys)foreach(var v in wp)minWebCam=Math.Min(minWebCam,Math.Sqrt((v.X-cc.X)*(v.X-cc.X)+(v.Y-cc.Y)*(v.Y-cc.Y))-cam);
    for(int i=0;i<z;i++){var bc=WaveFastModel.BallCentre(p,i,phase);double dt=Dist(track,bc.X,bc.Y);minTrack=Math.Min(minTrack,dt-D/2);bool inside=InPoly(track,bc.X,bc.Y);if(!inside)minTrack=-1;double dc=Math.Sqrt((bc.X-cc.X)*(bc.X-cc.X)+(bc.Y-cc.Y)*(bc.Y-cc.Y));maxCam=Math.Max(maxCam,Math.Abs(dc-c));foreach(var wp in webPolys)minWeb=Math.Min(minWeb,InPoly(wp,bc.X,bc.Y)?-1:Dist(wp,bc.X,bc.Y)-D/2);}}
   Check(minTrack>=-1e-3&&minTrack<=p.Clearance+.05,name+": шарик не врезается во впадины кольца при любом угле (зазор "+Engine.F(minTrack)+" мм, допуск "+Engine.F(p.Clearance)+")");
   Check(maxCam<1e-4,name+": шарик всё время касается эксцентрика (отклонение "+maxCam.ToString("0.000000")+")");
   Check(minWeb>=MicroPtkPreset.SlotGap-.02,name+": шарик не задевает перемычки сепаратора (зазор "+Engine.F(minWeb)+" мм)");
   Check(minWebCam>=p.ModelGap-.02,name+": эксцентрик не задевает перемычки (зазор "+Engine.F(minWebCam)+" мм)");
   double trackMin=track.Min(v=>Math.Sqrt(v.X*v.X+v.Y*v.Y));double webMax=webs.SelectMany(w=>w.Sections[0].Outer.Points).Max(v=>Math.Sqrt(v.X*v.X+v.Y*v.Y));Check(webMax<=trackMin-p.ModelGap+.02,name+": перемычки внутри впадин кольца ("+Engine.F(webMax)+" < "+Engine.F(trackMin)+")");
   double ballLo=h.Base+p.Thickness/2-D/2,ballHi=h.Base+p.Thickness/2+D/2;Check(balls.All(q=>Math.Abs(q.Sections[0].Bottom-ballLo)<1e-6)&&ballLo>=h.Base&&ballHi<=h.Disc&&camSec.Bottom<=ballLo+D/2&&camSec.Top>=ballLo+D/2&&ring.Sections[0].Bottom<=ballLo&&ring.Sections[0].Top>=ballHi,name+": по оси шарик между основанием и диском выхода, экватор в поясе эксцентрика и кольца");
   var ob=Find(m,"OUTPUT_BEARING");var os=ob.Sections[0];double pitch=(os.Outer.R+os.Holes[0].R)/2,span=os.Outer.R-os.Holes[0].R,lip=Math.Min(span*.56,(os.Top-os.Bottom)*.64)/2*.63;var ledge=ring.Sections[1].Holes[0];var capLip=cap.Sections.Last().Holes[0];var shoulder=output.Sections.First(s=>s.Bottom>=h.Shoulder-1e-6).Outer;
   Check(Math.Abs(ring.Sections.Last().Top-os.Bottom)<1e-6&&ledge.R<os.Outer.R-.3&&ledge.R>pitch+lip,name+": наружное кольцо опоры выхода лежит на уступе кольца (Ø"+Engine.F(2*ledge.R)+"), внутреннее не касается");
   Check(capLip.R<os.Outer.R-.3&&capLip.R>pitch+lip&&cap.Sections[0].Bottom==os.Bottom&&Math.Abs(cap.Sections[0].Holes[0].R-os.Outer.R)<1e-6,name+": крышка — гнездо и упор только по наружному кольцу");
   Check(shoulder.R<pitch-lip&&shoulder.R>os.Holes[0].R,name+": уступ выхода упирается только во внутреннее кольцо");
   var bad=Ui7015Tests.Blocked(m);Check(bad.Count==0,name+": каждую опору можно надеть с одного конца "+string.Join("; ",bad));
   Check(input.Sections.Any(s=>s.Holes.Any(q=>!q.Circle)),name+": во входном валу отверстие с лыской под вал мотора");
   var screws=m.Parts.Where(q=>q.Id.Contains("MOTOR_SCREW")).ToList();double engage=h.ScrewLength-p.MicroAdapterHeight-h.Seat;Check(screws.Count==4&&MicroPtkPreset.ScrewLengths.Contains((int)h.ScrewLength)&&engage>=3-1e-6&&engage<=4.5+1e-6&&screws.All(q=>Math.Abs(q.Sections[0].Bottom+p.MicroAdapterHeight+engage)<1e-6),name+": 4 винта M3×"+Engine.F(h.ScrewLength)+" стандартной длины, в резьбе мотора "+Engine.F(engage)+" мм");
   double shaftEnd=-p.MicroAdapterHeight+MotorStepModel.NemaShaftLength,hubTop=output.Sections.Max(s=>s.Top),caseTop=cap.Sections.Max(s=>s.Top);Check(hubTop>=shaftEnd+.4&&hubTop>caseTop,name+": вал мотора не выходит из ступицы ("+Engine.F(shaftEnd)+" < "+Engine.F(hubTop)+"), ступица выше крышки");
   int meshErrors=0;foreach(var q in m.Parts){try{var mesh=SceneMesher.Build(q,System.Threading.CancellationToken.None);if(mesh.Points.Count()==0)meshErrors++;}catch{meshErrors++;}}Check(meshErrors==0,name+": все детали триангулируются ("+m.Parts.Count+")");
   var kinds=m.Parts.ToDictionary(q=>q,q=>PartMotion.Bind(r,q).Kind);Check(kinds[input]=="input"&&kinds[output]=="waveOutput"&&webs.All(w=>kinds[w]=="waveOutput")&&balls.All(q=>kinds[q]=="ptkBall")&&kinds[ring]=="fixed"&&kinds[cap]=="fixed"&&kinds[basePart]=="fixed",name+": анимация — вход вращается, выход с перемычками, шарики катятся, корпус неподвижен");
   var map=ExplodeLayout.Build(m);Check(webs.All(w=>Math.Abs(map[w]-map[output])<1e-9)&&map[basePart]<=map[ring]&&map[ring]<=map[output]&&map[output]<=map[cap]&&m.Parts.Where(q=>q.Reference).All(q=>Math.Abs(map[q])<1e-9),name+": разнесённый вид — основание < кольцо < выход < крышка, перемычки с выходом, мотор на месте");
  }

  public static int Run(string folder){Directory.CreateDirectory(folder);
   try{
    Check(ReleaseSupport.Version==typeof(MainForm).Assembly.GetName().Version.ToString(3),"release matches assembly");
    var s=MicroPtkPreset.Starter();var sr=Model(s);Check(MicroPtkPreset.Is(s)&&s.Kind==4&&s.WaveScheme==1&&s.Ratio==15&&Math.Abs(s.BallDiameter-3)<1e-9&&sr.Valid,"стартовый Micro ПТК: 15:1, шарики Ø3, e="+Engine.F(s.Eccentric)+", R="+Engine.F(s.Radius));
    Check(Math.Abs(sr.Width-42)<1e-9&&sr.Metrics.Any(q=>q[0].StartsWith("Micro ПТК")),"габарит 42 мм и метрики Micro ПТК");
    Check(ReducerFieldPolicy.Derived(s,"BallDiameter")&&ReducerFieldPolicy.Derived(s,"Radius"),"при автоподборе шарики и радиус подбираются");
    int max=MicroPtkPreset.MaxRatio(s);Check(max>=20&&max<=30,"наибольшее передаточное число в 42 мм: "+max+":1");
    var table=new List<string>();foreach(int z in new[]{6,8,10,12,15,20,max}){var q=Engine.Clone(s);q.Ratio=z;bool ok=Engine.FitOverall(q);var rq=Model(q);Check(ok&&rq.Valid&&rq.Model!=null&&rq.Model.Valid,z+":1 подбирается и строится");if(ok)table.Add(z+":1 — шарики Ø"+Engine.F(q.BallDiameter)+", e="+Engine.F(q.Eccentric)+", R="+Engine.F(q.Radius)+", перемычки "+Engine.F(MicroPtkPreset.WebOuter(q)-MicroPtkPreset.WebInner(q))+"×"+Engine.F(MicroPtkPreset.WebTangential(q))+", высота "+Engine.F(rq.Depth));}
    var big=Engine.Clone(s);big.Ratio=max+1;Check(!Engine.FitOverall(big),(max+1)+":1 не подбирается");var tooBig=Engine.Clone(s);tooBig.AutoFit=false;tooBig.Radius=MicroPtkPreset.MaxRadius(s)+.5;var tb=Engine.Calculate(tooBig);Check(!tb.Valid&&tb.Errors.Any(x=>x.Contains("не больше")),"слишком большой радиус впадин — понятная ошибка");
    var bigBall=Engine.Clone(s);bigBall.AutoFit=false;bigBall.Ratio=20;Check(!Engine.Calculate(bigBall).Valid,"20:1 с шариками Ø3 не помещается — ошибка, а не кривая модель");
    foreach(int z in new[]{15,8,max}){var q=Engine.Clone(s);q.Ratio=z;Engine.FitOverall(q);Geometry("Micro ПТК "+z+":1",q);}
    var plain=Engine.Starter(4);var pr=Model(plain);Check(!MicroPtkPreset.Is(plain)&&pr.Valid&&pr.Model.Valid&&pr.Model.Parts.Any(q=>q.Id=="wave_ring"),"обычный ПТК не изменился");
    var zip=Path.Combine(folder,"micro-ptk.zip");PrintExport.Zip(PrintExport.Select(Model(s).Model,null),zip);using(var zf=System.IO.Compression.ZipFile.OpenRead(zip)){var stl=zf.Entries.Where(x=>x.FullName.EndsWith(".stl")).Select(x=>x.FullName).ToList();lines.Add("INFO zip: "+string.Join(", ",stl));Check(stl.Count==5&&!stl.Any(x=>x.Contains("web")),"ZIP для печати: основание, кольцо, крышка, вход, выход (перемычки влиты в выход) — "+stl.Count+" STL");}
    var json=Engine.Clone(s);var restored=ReleaseSupport.Parse(ReleaseSupport.Serialize(json));Check(MicroPtkPreset.Is(restored)&&Model(restored).Valid,"проект сохраняется и открывается как Micro ПТК");
    if(!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("GEARLAB_KERNEL_BRIDGE"))){var step=Path.Combine(folder,"micro-ptk-15.step");StepExport.Write(Model(s).Model,step);Check(File.Exists(step)&&new FileInfo(step).Length>10000,"STEP через CAD-ядро записан ("+new FileInfo(step).Length/1024+" КБ)");}else lines.Add("INFO STEP не проверялся (нет CAD-ядра)");
    foreach(var t in table)lines.Add("INFO "+t);
    var dr=Model(s);Ui7014Tests.Dump(dr,Path.Combine(folder,"ptk15.json"),false);Ui7014Tests.Dump(dr,Path.Combine(folder,"ptk15x.json"),true);
    lines.Add((failures==0?"PASS ":"FAIL ")+lines.Count+" assertions");File.WriteAllLines(Path.Combine(folder,"ui7016-results.txt"),lines);return failures==0?0:1;}
   catch(Exception ex){lines.Add("ERROR "+ex);File.WriteAllLines(Path.Combine(folder,"ui7016-results.txt"),lines);return 1;}}
 }
}
