using System;
using System.IO;
using System.Linq;
using System.Windows.Media.Media3D;
namespace GearLab {
 public static class Modular730 {
  public static bool Is(Parameters p){return p!=null&&p.Kind==3&&p.CycloidLayout==0&&(p.MotorPreset==8||p.MotorPreset==9||p.ModularMotor741&&(p.MotorPreset==6||p.MotorPreset==7));}
  public static void Configure(Parameters p,int preset){
   var q=new Parameters{Kind=3,MotorPreset=preset,Teeth=preset==8?15:18,Planets=3,PlanetStages=1,
    SeatAllowance=.15,PlanetBacklash=.16,Module=1.5,Ratio=4,RatioTolerance=0,Overall=96,AutoFit=true,Thickness=8,Wall=3,ModelFlange=8,
    ModelGap=.3,ModelCover=5,StageGap=7,ModelShaftExtension=12,ModelBushWall=1.5,
    MotorFrame=0,MotorLength=0,MotorPilot=0,MotorHole=0,MotorMount=0,
    Shaft=8,IntermediateShaft=8,OutputShaft=8,BearingInner=8,Bore=22,BearingWidth=7,
    ModelInputBearingD=22,ModelInputBearingB=7,ModelCaseInner=8,ModelCaseOuter=22,ModelCaseBearingB=7,
    BearingSimulation=true,InputRpm=15};
   Engine.FitOverall(q);
   foreach(var prop in typeof(Parameters).GetProperties().Where(x=>x.CanWrite))prop.SetValue(p,prop.GetValue(q,null),null);
  }
  public static double Rpm(Parameters p,Result r){
   return Is(p)&&p.CarrierDriveDemo&&r!=null&&r.Valid?p.InputRpm*r.Actual:TransmissionSizing.MotionRpm(p);
  }
  public static string Summary(Result r){
   var p=r.P;return (p.CarrierDriveDemo?"Ускоритель · водило → солнце · ×":"Редуктор · солнце → водило · ÷")+Engine.F(r.Actual)+
    "   "+Engine.F(p.InputRpm)+" → "+Engine.F(p.InputRpm*(p.CarrierDriveDemo?r.Actual:1/r.Actual))+" об/мин"+
    "\nЗубья "+r.Z1+" / "+r.Zp+" / "+r.Z2+" · модуль "+Engine.F(p.Module)+" мм"+(r.Z1<17?" · проверить подрезание":"");
  }
  public static void Describe(Result r){
   var p=r.P;int n=p.PlanetStages;
   if(n<1||n>3||p.Planets!=3||(p.ModularMotor741?p.Teeth!=15&&p.Teeth!=18:p.Teeth!=(p.MotorPreset==8?15:18))||Math.Abs(p.Ratio-Math.Pow(4,n))>.00001||r.Z2!=3*p.Teeth||r.Zp!=p.Teeth||r.Stages.Any(x=>x.Z2!=3*p.Teeth))
    r.Error("Для набора 4× выберите 1–3 ступени, три сателлита и исходное число зубьев. Для свободного подбора выберите пользовательские размеры.","Ratio","Teeth","Planets");
   if(p.Shaft!=8||p.OutputShaft!=8||p.IntermediateShaft!=8||p.ModelShaftExtension<=0||p.ModelInputBearingD!=22||p.ModelInputBearingB!=7||p.ModelCaseBearingB!=7||p.ModelCaseOuter!=22||(!Drive710.Is23(p)&&(p.MotorFrame!=0||p.MotorMount!=0)))
    r.Error("Модуль 4× рассчитан на шейки Ø8, опоры 8×22×7 и внешний привод. Восстановите набор размеров.","Shaft","OutputShaft","IntermediateShaft");
   if(p.Module*(p.Teeth-2.5)<6.8*2/Math.Sqrt(3)+2*p.Web)r.Error("Слишком тонкая стенка солнца вокруг шестигранника.","Module");
   r.Depth=Math.Max(9,p.ModelCover)+n*(p.Thickness+3*p.ModelGap+p.ModelCover)+(n-1)*Math.Max(p.StageGap,Math.Max(7,p.ModelCover))+Math.Max(7,p.ModelCover);
   r.Metric("Боковой зазор пары",Engine.F(p.PlanetBacklash)+" мм");r.Items.Clear();
   r.Add("Солнце",p.Teeth+" зубьев, гнездо 6,8 мм",n.ToString(),"Печать");
   r.Add("Сателлит",p.Teeth+" зубьев",(3*n).ToString(),"Печать");
   r.Add("Венец с корпусом",r.Z2+" зубьев",n.ToString(),"Неподвижный");
   r.Add("Водило","Шейка Ø8, привод 6,5 мм",n.ToString(),"Печать");
   r.Add("Вал солнца","Шестигранник 6,5 мм","1","Печать");
   r.Add("Опоры валов","8 × 22 × 7 мм",(n+1).ToString(),"Проверить нагрузку");
   r.Add("Оси сателлитов","Ø"+Engine.F(p.PlanetPin),(3*n).ToString(),"С фиксацией по месту");
   r.Add("Опоры сателлитов",Engine.F(p.PlanetPin)+" × "+Engine.F(p.PlanetPin+2*p.ModelBushWall)+" × "+Engine.F(p.Thickness),(3*n).ToString(),"Размерная модель");
   r.Add("Крышки и разделители","Две крайние плиты и "+(n-1)+" промежуточных",(n+1).ToString(),"Печать");
   r.Add("Стяжки с гайками","M"+Engine.F(p.ModelBolt),p.ModelBoltCount.ToString(),"Длина по пакету");
   for(int i=1;i<=n;i++)r.Metric("После модуля "+i+(p.CarrierDriveDemo?" от водила":" от солнца"),Engine.F(p.InputRpm*Math.Pow(4,p.CarrierDriveDemo?i:-i))+" об/мин");
   r.Notes.Add("Скорости рассчитаны кинематически. Обратный привод требует проверки трения, допустимых оборотов и осевого удержания. Передача момента и ресурс не подтверждены.");
  }
  static bool Inside(System.Drawing.PointF[] loop,System.Drawing.PointF p){
   bool hit=false;
   for(int i=0,j=loop.Length-1;i<loop.Length;j=i++){
    var a=loop[i];var b=loop[j];
    if((a.Y>p.Y)!=(b.Y>p.Y)&&p.X<(b.X-a.X)*(p.Y-a.Y)/(b.Y-a.Y)+a.X)hit=!hit;
   }return hit;
  }
  static void Sweep(Result r){
   var ring=Engine.Transform(r.Gear2,0,0,Engine.RingInitial(r));
   for(int k=0;k<=100;k++){
    double phase=Engine.Tau*4*k/(3*r.Z1*100),c=phase/4,a=r.P.Module*r.Z1;
    var sun=Engine.Transform(r.Gear1,0,0,phase);
    var planet=Engine.Transform(r.PlanetGear,a*Math.Cos(c),a*Math.Sin(c),Engine.PlanetAngle(r,phase,0));
    if(planet.Any(pt=>Inside(sun,pt)||!Inside(ring,pt))||sun.Any(pt=>Inside(planet,pt))||ring.Any(pt=>Inside(planet,pt)))
     throw new Exception("tooth interference at sample "+k);
   }
  }
  public static int Test(string dir){
   Directory.CreateDirectory(dir);string path=Path.Combine(dir,"results.txt");File.WriteAllText(path,"");
   Action<string> log=x=>File.AppendAllText(path,x+Environment.NewLine);
   try{
    foreach(int preset in new[]{8,9})foreach(int n in new[]{1,2,3}){
     var p=Engine.Starter(0);Configure(p,preset);p.PlanetStages=n;p.Ratio=Math.Pow(4,n);
     bool fit=Engine.FitOverall(p);var r=Engine.Calculate(p);var m=CadBuilder.Build(r,false);r.Model=m;
     log(preset+" x"+n+" m="+p.Module+" i="+r.Actual+" fit="+fit+" "+string.Join(" ",r.Errors.Concat(m.Errors)));
     if(!fit||!r.Valid||!m.Valid||Math.Abs(r.Actual-p.Ratio)>1e-7||m.Parts.Count(x=>x.Id.EndsWith("_SUN"))!=n)throw new Exception("assembly");
     var end=m.Parts.First(x=>x.Id.EndsWith("STAGE_"+n+"_CARRIER_SHAFT"));
     var motion=PartMotion.Bind(r,end);var v=motion.At(1,0).Transform(new Point3D(1,0,0));
     if(Math.Abs(v.Y-Math.Sin(1/r.Actual))>1e-6)throw new Exception("carrier speed");
     p.CarrierDriveDemo=true;var rev=Engine.Calculate(p);
     if(Math.Abs(rev.Loads.OutputRpm-15*r.Actual)>1e-6||Math.Abs(rev.Loads.OutputTorque-p.InputTorque*p.Efficiency/r.Actual)>1e-6)throw new Exception("reverse loads");
     if(Math.Abs(Rpm(p,r)-15*r.Actual)>1e-6)throw new Exception("reverse speed");p.CarrierDriveDemo=false;
     string file=Path.Combine(dir,"Planet-"+p.Teeth+"-"+n);
     File.WriteAllText(file+".gear.json",ReleaseSupport.Serialize(p));
     if(n==1)Sweep(r);{StepExport.Write(m,file+".step");PrintExport.Zip(PrintExport.Select(m,null),file+".zip");}
    }
    using(var form=new MainForm(new TestDialogs())){form.Check730();form.WorkspaceApproveClose();}
    log("PASS");return 0;
   }catch(Exception ex){log(ex.ToString());return 1;}
  }
 }
 public partial class MainForm {
  internal void Check730(){
   kind.SelectedIndex=3;module750.SelectedIndex=2;stageMode.SelectedIndex=3;reverse730.Checked=true;
   if(!p.CarrierDriveDemo||result.Loads.OutputRpm!=960||!result.Valid||!result.Model.Valid||result.Actual!=64||p.Ratio!=64||!ParseProject(ReleaseSupport.Serialize(p)).CarrierDriveDemo)throw new Exception("UI "+p.Ratio+" "+string.Join(" ",result.Errors));
  }
 }
}
