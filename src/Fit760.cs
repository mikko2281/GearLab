using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
namespace GearLab {
 public static class Fit760 {
  public static bool Blocked(Parameters p,string key,double d){
   if(key=="input")return d<=p.Shaft+2*p.Web;
   if(key=="disc")return d<=(MicroSize.Is(p)?p.MicroJournal:p.Shaft)+.2;
   return false;
  }
  static string Reject(string reason){return "С этими размерами сборка невозможна. "+reason;}
  public static string Resolve(Parameters target,Parameters original){
   var p=Engine.Clone(target);
   bool micro=MicroSize.Is(p);
   if(micro&&Blocked(p,"input",p.MicroJournal))return Reject("Вал Ø"+Engine.F(p.Shaft)+" мм. Для стенки шейки нужно отверстие больше "+Engine.F(p.Shaft+2*p.Web)+" мм.");
   if(p.Kind==0&&p.BearingSimulation){
    double j=micro?p.MicroJournal:p.Shaft;
    if(Blocked(p,"disc",p.BearingInner)){
     var example=BearingCatalog.All.Where(b=>b.d>j+.2).OrderBy(b=>b.D).FirstOrDefault();
     return Reject("Ø"+Engine.F(p.BearingInner)+" мм слишком мал для шейки Ø"+Engine.F(j)+" мм и эксцентрика. "+(example!=null?"Попробуйте "+example.Title+".":"Увеличьте отверстие."));
    }
    p.BallDiameter=Math.Min(p.BallDiameter,Math.Min(p.BearingWidth*.7,(p.Bore-p.BearingInner)*.33));
    if(micro&&p.Bore>MicroSize.Max-2*p.Wall-2*(p.OutputPin+2*p.Web))return Reject("Диск не помещается в предельный корпус.");
   }
   if(!micro){
    if(p.Kind==0&&p.Bore>=p.Overall&&p.Overall>0)p.Overall=Math.Ceiling(p.Bore+2*(p.OutputPin+p.Wall+2*p.Web)+6);
    string msg=BearingCatalog.LegacyFit(p);if(msg!=null&&msg.StartsWith("С этими"))return msg;
    Copy(p,target);return msg;
   }
   if(Drive710.Extra(p)>0&&p.AxialD<p.ModelCaseOuter+.2)return Reject("Увеличьте d упорной опоры минимум до "+Engine.F(p.ModelCaseOuter+.2)+" мм.");
   bool keepCase=original==null||p.ModelCaseInner!=original.ModelCaseInner||p.ModelCaseOuter!=original.ModelCaseOuter||p.ModelCaseBearingB!=original.ModelCaseBearingB;
   var choices=new List<double[]>{new[]{p.ModelCaseInner,p.ModelCaseOuter,p.ModelCaseBearingB}};
   if(!keepCase&&p.Kind==0)choices.AddRange(BearingCatalog.All.Where(b=>b.d>=p.ModelCaseInner&&b.B>=p.ModelInputBearingB&&b.D>p.ModelCaseOuter&&b.D<MicroSize.Max-4&&(Drive710.Extra(p)<=0||b.D+.2<=p.AxialD)).OrderBy(b=>b.D).Select(b=>new[]{b.d,b.D,b.B}));
   foreach(var dims in choices){
    if(p.Kind!=4&&(dims[2]<p.ModelInputBearingB||dims[0]<=Math.Max(p.ModelInputBearingD,p.Kind==0?p.Bore:0)+2*(p.OutputPin+p.Web)))continue;
    if(MicroPtkPreset.Is(p)&&p.ModelInputBearingD+2*p.Web>=dims[0])continue;
    var q=Engine.Clone(p);q.AutoFit=true;MicroSize.SetBearing(q,dims);
    if(q.Kind!=4){
     double packet=2*Math.Max(q.Thickness,q.BearingWidth)+q.DiscGap;
     if(q.MicroRollerLength<packet)q.MicroRollerLength=MicroHeight.RollerLengths.FirstOrDefault(x=>x>=packet);
    }
    double start=Math.Max(Math.Max(q.Overall,Drive710.Minimum(q)),Math.Ceiling(dims[1]+2*q.Web+q.SeatAllowance+.1));
    for(double size=start;size<=MicroSize.Max;size=Math.Min(MicroSize.Max+1,size+(size<start+3?1:4))){
     var t=Engine.Clone(q);t.Overall=size;
     if(!Engine.FitOverall(t)||!BearingCatalog.Valid(t)){
      // У ПТК шейка и дорожка зависят от опор. Рост квадрата меняет только запас у угловых винтов.
      if(MicroPtkPreset.Is(t)&&MicroPtkPreset.ClassicFits(t))break;
      continue;
     }
     var changes=new List<string>();
     if(t.Overall!=target.Overall)changes.Add("габарит увеличен до "+Engine.F(t.Overall)+" мм");
     if(t.ModelCaseOuter!=target.ModelCaseOuter)changes.Add("опора корпуса "+BearingCatalog.Describe(dims));
     if(t.MicroRollerLength!=target.MicroRollerLength)changes.Add("втулка "+Engine.F(t.MicroRollerLength)+" мм");
     Copy(t,target);return changes.Count==0?null:"Подобраны "+string.Join(", ",changes)+".";
    }
   }
   return Reject("Проверьте ширину входной и корпусной опор, размер ступицы и расстояние до крепежа. Изменения не применены.");
  }
  static void Copy(Parameters from,Parameters to){foreach(var prop in typeof(Parameters).GetProperties().Where(x=>x.CanWrite))prop.SetValue(to,prop.GetValue(from,null),null);}
  public static int Test(string dir){
   Directory.CreateDirectory(dir);int ok=0,reject=0;
   using(var w=new StreamWriter(Path.Combine(dir,"catalog.csv"),false,Encoding.UTF8){AutoFlush=true})try{
    w.WriteLine("preset;slot;iso;gost;result;details");
    foreach(int n in new[]{6,5,7,13,14}){
     var only=Environment.GetEnvironmentVariable("GEARLAB_TEST_PRESET");
     if(!string.IsNullOrEmpty(only)&&only!=n.ToString())continue;
     var p=n==13?MicroPlanetPreset.Starter():n==14?MicroPtkPreset.Starter():Engine.Starter(0);
     if(n<=7)Engine.SetPreset(p,n);else Engine.SetPreset(p,6);
     if(n==13)p.Ratio=49;
     if(!Engine.FitOverall(p)||!BearingCatalog.Valid(p))throw new Exception("seed "+n);
     foreach(var slot in BearingCatalog.Slots(p))foreach(var b in BearingCatalog.All){
      var q=Engine.Clone(p);var v=new[]{b.d,b.D,b.B};slot.Set(q,v);
      string msg=Resolve(q,p)??"";bool fail=msg.StartsWith("С этими");
      if(!fail){
       if(!slot.Get(q).SequenceEqual(v)||q.Shaft!=p.Shaft||q.Kind!=p.Kind||!BearingCatalog.Valid(q))throw new Exception("changed bearing "+b.Iso);
       ok++;
      }else reject++;
      w.WriteLine(n+";"+slot.Key+";"+b.Iso+";"+b.Gost+";"+(fail?"rejected":"valid")+";"+msg);
     }
    }
    w.WriteLine("PASS valid "+ok+" rejected "+reject);return 0;
   }catch(Exception ex){w.WriteLine(ex);return 1;}
  }
 }
 public partial class MainForm {
  void ChangeBearing760(){
   if(updating||bearingPreset.SelectedIndex<1)return;
   var b=BearingCatalog.All[bearingPreset.SelectedIndex-1];
   if(!ReadControls()){updating=true;bearingPreset.SelectedIndex=BearingCatalog.All.IndexOf(BearingCatalog.Find(p.BearingInner,p.Bore,p.BearingWidth))+1;updating=false;return;}
   var q=Engine.Clone(p);q.BearingInner=b.d;q.Bore=b.D;q.BearingWidth=b.B;
   string msg=Fit760.Resolve(q,p);
   if(msg!=null&&msg.StartsWith("С этими")){RefreshFields();footer.Text=msg;dialogs.Info(this,msg,"Подшипник "+b.Iso+" не применён");return;}
   Apply(q,true);footer.Text="Подшипник "+b.Title+". "+msg;
  }
 }
}
