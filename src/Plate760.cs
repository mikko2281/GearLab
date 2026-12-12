using System;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Globalization;
namespace GearLab {
 internal sealed class Body760 {
  public string Type="mesh",File="",Name;
  public double X=128,Y=128,Z,RX,RY,RZ,Scale=100,CutLow,CutHigh,Depth,W,H;
  public int Mode,Plate;
  public double[][][] Paths;
  [ScriptIgnore]public byte[] Stl;
  [ScriptIgnore]public double[] Original;
  [ScriptIgnore]public System.Drawing.PointF[][] Projection;
  public Body760 Clone(){return (Body760)MemberwiseClone();}
  public override string ToString(){return Name;}
  public void Bounds(){
   if(Type!="mesh")return;
   if(Stl==null||Stl.Length<134||84L+50L*BitConverter.ToUInt32(Stl,80)!=Stl.Length)throw new Exception("Нужен двоичный STL с треугольниками.");
   var lo=new[]{double.MaxValue,double.MaxValue,double.MaxValue};var hi=new[]{double.MinValue,double.MinValue,double.MinValue};
   double[] c=new double[3],s=new double[3],v=new double[3];int k=0;
   foreach(double a in new[]{RX,RY,RZ}){c[k]=Math.Cos(a*Math.PI/180);s[k++]=Math.Sin(a*Math.PI/180);}
   int stride=Math.Max(1,Stl.Length/1000000);
   var projected=new List<System.Drawing.PointF[]>();
   for(int i=96;i<Stl.Length;i+=50)for(int j=0;j<3;j++){
    for(int t=0;t<3;t++)v[t]=BitConverter.ToSingle(Stl,i+j*12+t*4);
    for(int t=0;t<3;t++){
     int u=(t+1)%3,w=(t+2)%3;double a=v[u]*c[t]-v[w]*s[t];v[w]=v[w]*c[t]+v[u]*s[t];v[u]=a;
    }
    if(((i-96)/50)%stride==0){
     if(j==0)projected.Add(new System.Drawing.PointF[3]);
     projected[projected.Count-1][j]=new System.Drawing.PointF((float)v[0],(float)v[1]);
    }
    for(int t=0;t<3;t++){lo[t]=Math.Min(lo[t],v[t]);hi[t]=Math.Max(hi[t],v[t]);}
   }
   Original=Enumerable.Range(0,3).Select(t=>(hi[t]-lo[t])*Scale/100).ToArray();
   if(Original.Any(d=>!(d>0&&d<100000)))throw new Exception("Неверный объём STL.");
   Projection=projected.ToArray();
   foreach(var tri in Projection)for(int j=0;j<3;j++)
    tri[j]=new System.Drawing.PointF((float)((tri[j].X-(lo[0]+hi[0])/2)*Scale/100),(float)((tri[j].Y-(lo[1]+hi[1])/2)*Scale/100));
   W=Original[0];H=Original[1];Depth=Original[2];
  }
  public static Body760 From(CadAssembly a,CadPart p){
   using(var m=new MemoryStream()){
    PrintExport.Stl(PrintExport.Unit720(a,p),m);
    var body=new Body760{Name=p.Label,Stl=m.ToArray()};body.Bounds();return body;
   }
  }
 }
 internal sealed class Plate760 {
  public List<Body760> Items=new List<Body760>();
  public int Walls=2,Infill=20,Seam,Current,Count=1;
  public bool Variable,Supports;
  public double Height=.2,From=1,To=3,Fine=.12;
  public Plate760 Clone(){var p=(Plate760)MemberwiseClone();p.Items=Items.Select(x=>x.Clone()).ToList();return p;}
  public static Plate760 Single(CadAssembly a,CadPart p){var plate=new Plate760();plate.Items.Add(Body760.From(a,p));return plate;}
  internal static string Resource(string name){
   var root=AppDomain.CurrentDomain.BaseDirectory;
   foreach(var d in new[]{root,Path.GetDirectoryName(root.TrimEnd(Path.DirectorySeparatorChar))}){
    string f=Path.Combine(d,name);if(System.IO.File.Exists(f))return f;
   }
   throw new Exception("Не найден компонент GearLab "+name+". Распакуйте программу целиком.");
  }
  internal Slice720 Slice(string dir,bool support,int profile,CancellationToken token){
   dir=Path.GetFullPath(dir);Directory.CreateDirectory(dir);var job=Clone();job.Items.RemoveAll(p=>p.Plate!=Current);
   job.Height=double.Parse(Slice720.Profiles[profile],CultureInfo.InvariantCulture);job.Supports=support;
   int i=0;
   foreach(var part in job.Items){
    token.ThrowIfCancellationRequested();
    if(part.Type=="mesh"||part.Type=="svg"){
     part.File="part"+(i==0?"":i.ToString())+(part.Type=="mesh"?".stl":".svg");
     File.WriteAllBytes(Path.Combine(dir,part.File),part.Stl);
    }
    i++;
   }
   var js=new JavaScriptSerializer{MaxJsonLength=16000000};
   File.WriteAllText(Path.Combine(dir,"plate.json"),js.Serialize(job),new UTF8Encoding(false));
   var psi=new ProcessStartInfo(Resource("runtime/python.exe"),"-I -B -X utf8 \""+Resource("kernel/slice760.py")+"\""){UseShellExecute=false,WorkingDirectory=dir,CreateNoWindow=true,RedirectStandardError=true,StandardErrorEncoding=Encoding.UTF8};
   using(var proc=Process.Start(psi)){
    var errors=proc.StandardError.ReadToEndAsync();var timer=Stopwatch.StartNew();
    while(!proc.WaitForExit(100)){
     if(token.IsCancellationRequested||timer.Elapsed.TotalMinutes>10){
      if(!proc.HasExited)proc.Kill();proc.WaitForExit();token.ThrowIfCancellationRequested();throw new Exception("Превышено время нарезки.");
     }
    }
    token.ThrowIfCancellationRequested();
    var res=Path.Combine(dir,"result760.json");
    if(!File.Exists(res))throw new Exception("Слайсер GearLab не запустился. "+errors.Result);
    var answer=js.Deserialize<Dictionary<string,object>>(File.ReadAllText(res));
    if(answer.ContainsKey("error"))throw new Exception(answer["error"].ToString());
    var data=Slice720.Read(Path.Combine(dir,"plate_1.gcode"),token);
    if(Convert.ToInt32(answer["layers"])!=data.Layers.Count)throw new Exception("Нарезка неполная.");
    if(Convert.ToInt32(answer["risk"])>0)data.Warning="Выступы без достаточной опоры на "+answer["risk"]+" слоях. Проверьте ориентацию и поддержки.";
    return data;
   }
  }
 }
}
