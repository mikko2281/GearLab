using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Diagnostics;
using System.Threading;
using System.Web.Script.Serialization;
using System.Drawing;
using System.Windows.Forms;
namespace GearLab {
 internal struct Stroke720 {
  internal float X,Y,U,V,Width,Seconds;
  internal int Kind;
 }
 internal sealed class Layer720 {
  internal double Z;
  internal List<Stroke720> Lines=new List<Stroke720>();
  internal double[] Length=new double[8];
 }
 internal sealed class Slice720 {
  internal double HeightAt(int i){return Layers[i].Z-(i==0?0:Layers[i-1].Z);}
  internal readonly List<Layer720> Layers=new List<Layer720>();
  internal string Time="",Weight="",Warning="",FileName;
  internal float Left=float.MaxValue,Right=float.MinValue,Low=float.MaxValue,High=float.MinValue;
  internal static readonly string[] Kinds={"Стенки","Заполнение","Поддержки","Мост","Нависание","Без опоры","Зазор","Поверхность"};
  internal static readonly Color[] Colors={Color.FromArgb(74,207,191),Color.FromArgb(104,148,191),Color.FromArgb(163,131,238),Color.FromArgb(255,185,65),Color.FromArgb(254,116,60),Color.FromArgb(255,65,98),Color.FromArgb(242,215,92),Color.FromArgb(138,215,234)};
  static int Feature(string s){
   s=s.ToLowerInvariant();
   if(s.Contains("support"))return 2;
   if(s.Contains("floating"))return 5;
   if(s.Contains("bridge"))return 3;
   if(s.Contains("overhang"))return 4;
   if(s.Contains("gap infill"))return 6;
   if(s.Contains("surface"))return 7;
   return s.Contains("infill")?1:0;
  }
  static float Num(string s){return float.Parse(s,NumberStyles.Float,CultureInfo.InvariantCulture);}
  internal static Slice720 Read(string path,CancellationToken token){
   var data=new Slice720{FileName=path};Layer720 layer=null;
   int kind=0,expected=0;bool relative=false,absolute=true,printer=false,petg=false,nozzle=false,ended=false;
   float x=float.NaN,y=float.NaN,e=0,width=.42f,feed=3000;
   foreach(string raw in File.ReadLines(path)){
    token.ThrowIfCancellationRequested();
    string s=raw.Trim();
    if(s.StartsWith(";")){
     if(s.StartsWith("; total layer number:"))expected=int.Parse(s.Split(':')[1]);
     if(s.Contains("total estimated time:"))data.Time=s.Substring(s.IndexOf("total estimated time:")+21).Trim();
     if(s.StartsWith("; total filament weight [g]"))data.Weight=s.Split(':').Last().Trim();
     if(s=="; printer_model = Bambu Lab P1S")printer=true;
     if(s=="; filament_type = PETG")petg=true;
     if(s=="; nozzle_diameter = 0.4")nozzle=true;
     if(s=="; CHANGE_LAYER"){layer=new Layer720();data.Layers.Add(layer);kind=0;}
     if(s.StartsWith("; Z_HEIGHT:")&&layer!=null)layer.Z=Num(s.Split(':')[1]);
     if(s.StartsWith("; LINE_WIDTH:"))width=Num(s.Split(':')[1]);
     if(s.StartsWith("; FEATURE:"))kind=Feature(s);
     if(s.StartsWith("; filament end gcode")&&layer!=null){ended=true;break;}
     continue;
    }
    s=s.Split(';')[0].Trim();
    if(s=="M83")relative=true;if(s=="M82")relative=false;
    if(s=="G90")absolute=true;if(s=="G91")absolute=false;
    if(layer==null)continue;
    if(!(s.StartsWith("G1 ")||s.StartsWith("G0 ")||s.StartsWith("G92 ")||s.StartsWith("G2 ")||s.StartsWith("G3 ")))continue;
    float u=x,v=y,delta=0,ci=0,cj=0;bool reset=s.StartsWith("G92 ");
    foreach(string word in s.Split(' ')){
     if(word.Length<2)continue;
     switch(word[0]){
      case 'X':u=Num(word.Substring(1))+(absolute||reset?0:x);break;
      case 'Y':v=Num(word.Substring(1))+(absolute||reset?0:y);break;
      case 'I':ci=Num(word.Substring(1));break;case 'J':cj=Num(word.Substring(1));break;case 'F':feed=Num(word.Substring(1));break;
      case 'E':float value=Num(word.Substring(1));delta=relative?value:value-e;e=reset||!relative?value:e+value;break;
     }
    }
    if(!reset&&delta>0&&!float.IsNaN(x+y+u+v)){
     if(s.StartsWith("G2 ")||s.StartsWith("G3 ")){
      double radius=Math.Sqrt(ci*ci+cj*cj),cx=x+ci,cy=y+cj;
      if(radius<.0001||Math.Abs(Math.Sqrt((u-cx)*(u-cx)+(v-cy)*(v-cy))-radius)>.15)
       throw new Exception("Проверьте центр дуги I/J в G-коде.");
      double start=Math.Atan2(-cj,-ci),sweep=Math.Atan2(v-cy,u-cx)-start;
      if(s.StartsWith("G2 ")){if(sweep>=0)sweep-=Engine.Tau;}else if(sweep<=0)sweep+=Engine.Tau;
      int steps=Math.Max(2,(int)Math.Ceiling(Math.Abs(sweep)/Math.Min(.15,Math.Sqrt(.08/radius))));
      if(steps>10000)throw new Exception("Слишком большая дуга в G-коде.");
      for(int k=1;k<=steps;k++){
       double angle=start+sweep*k/steps;
       float nx=k==steps?u:(float)(cx+radius*Math.Cos(angle)),ny=k==steps?v:(float)(cy+radius*Math.Sin(angle));
       Segment(data,layer,x,y,nx,ny,kind,width,feed);x=nx;y=ny;
      }
     }else if(x!=u||y!=v)Segment(data,layer,x,y,u,v,kind,width,feed);
    }
    x=u;y=v;
   }
   if(!printer||!petg||!nozzle||!ended||expected!=data.Layers.Count||expected==0||data.Layers.Any(l=>l.Z<=0)||data.Right<=data.Left)
    throw new Exception("Профиль или структура G-кода не совпадает с ожидаемой для P1S, PETG и сопла 0,4 мм. Экспорт остановлен.");
   if(data.Left<0||data.Low<0||data.Right>256||data.High>256||data.Layers.Last().Z>256||data.Layers.Any(l=>l.Lines.Any(a=>Math.Min(a.X,a.U)<18&&Math.Min(a.Y,a.V)<28)))throw new Exception("Траектория выходит за рабочую область P1S.");
   return data;
  }
  static void Segment(Slice720 data,Layer720 layer,float x,float y,float u,float v,int kind,float width,float feed){
     float length=(float)Math.Sqrt((x-u)*(x-u)+(y-v)*(y-v));
     data.Left=Math.Min(data.Left,Math.Min(x,u));data.Right=Math.Max(data.Right,Math.Max(x,u));
     data.Low=Math.Min(data.Low,Math.Min(y,v));data.High=Math.Max(data.High,Math.Max(y,v));
     layer.Lines.Add(new Stroke720{X=x,Y=y,U=u,V=v,Kind=kind,Width=width,Seconds=length*60/Math.Max(1,feed)});
     layer.Length[kind]+=length;
  }
  static readonly string machine="Bambu Lab P1S 0.4 nozzle";
  static Dictionary<string,object> Load(string root,string name,int depth){
   if(depth>15||Path.GetFileName(name)!=name)throw new Exception("Ошибка наследования профиля Bambu Studio.");
   var j=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(File.ReadAllText(Path.Combine(root,name+".json")));
   var a=j.ContainsKey("inherits")?Load(root,(string)j["inherits"],depth+1):new Dictionary<string,object>();
   if(j.ContainsKey("include"))foreach(string t in (System.Collections.IEnumerable)j["include"])foreach(var kv in Load(root,t,depth+1))a[kv.Key]=kv.Value;
   foreach(var kv in j)if(kv.Key!="include"&&kv.Key!="inherits")a[kv.Key]=kv.Value;
   return a;
  }
  internal static readonly string[] Profiles={"0.08mm Extra Fine","0.12mm Fine","0.16mm Optimal","0.20mm Standard","0.24mm Draft","0.28mm Extra Draft"};
  internal static Slice720 Run(CadAssembly model,CadPart part,string dir,bool supports,CancellationToken token,int profile=3){
   string exe=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Bambu Studio","bambu-studio.exe");
   if(!File.Exists(exe))throw new Exception("Не найден Bambu Studio в Program Files. Установите его с профилями BBL.");
   Directory.CreateDirectory(dir);
   string root=Path.Combine(Path.GetDirectoryName(exe),"resources","profiles","BBL");
   var js=new JavaScriptSerializer();
   var names=new Dictionary<string,string>{{"machine",machine},{"process",Profiles[profile]+" @BBL X1C"},{"filament","Generic PETG"}};
   foreach(var pair in names){
    var cfg=Load(Path.Combine(root,pair.Key),pair.Value,0);
    if(pair.Key=="process"){cfg["enable_arc_fitting"]="0";cfg["curr_bed_type"]="Textured PEI Plate";cfg["enable_support"]=supports?"1":"0";}
    File.WriteAllText(Path.Combine(dir,pair.Key+".json"),js.Serialize(cfg),new System.Text.UTF8Encoding(false));
   }
   token.ThrowIfCancellationRequested();
   using(var stream=File.Create(Path.Combine(dir,"part.stl")))PrintExport.Stl(PrintExport.Unit720(model,part),stream);
   token.ThrowIfCancellationRequested();
   var start=new ProcessStartInfo(exe,"--debug 2 --load-settings \"machine.json;process.json\" --load-filaments filament.json --arrange 1 --slice 1 --outputdir . part.stl"){WorkingDirectory=dir,UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden};
   using(var proc=Process.Start(start)){
    var clock=Stopwatch.StartNew();
    while(!proc.WaitForExit(150)){
     if(token.IsCancellationRequested||clock.Elapsed.TotalMinutes>5){
      if(!proc.HasExited)proc.Kill();proc.WaitForExit();token.ThrowIfCancellationRequested();throw new Exception("Нарезка заняла более пяти минут.");
     }
    }
    string report=Path.Combine(dir,"result.json");
    if(!File.Exists(report))throw new Exception("Bambu Studio не вернул отчёт. Код "+proc.ExitCode);
    var result=js.Deserialize<Dictionary<string,object>>(File.ReadAllText(report));
    if(proc.ExitCode!=0||Convert.ToInt32(result["return_code"])!=0)throw new Exception("Bambu Studio — "+result["error_string"]);
    var data=Read(Path.Combine(dir,"plate_1.gcode"),token);
    double target=Num(Profiles[profile].Substring(0,4));
    if(!File.ReadLines(data.FileName).Any(line=>line.StartsWith("; layer_height = ")&&Math.Abs(Num(line.Split('=')[1].Trim())-target)<.0001))throw new Exception("Высота слоя в G-коде не совпала с профилем.");
    foreach(Dictionary<string,object> plate in (System.Collections.IEnumerable)result["sliced_plates"])if(plate.ContainsKey("warning_message"))data.Warning+=plate["warning_message"];
    return data;
   }
  }
 }
}

