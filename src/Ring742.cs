using System;
using System.IO;
using System.Linq;
namespace GearLab {
 public static class Ring742 {
  public static bool Auto(Parameters p){
   return p.Kind==0&&Drive710.Allowed(p)&&Drive710.Is23(p)&&p.IntegratedRing&&IntegratedRing.Solid(p)
    &&(p.MotorPreset==6||p.MotorPreset==7)&&Math.Abs(p.Roller-(p.AutoRoller742>0?p.AutoRoller742:2))<.00001;
  }
  public static double Target(Parameters p){
   double pitch=2*Math.Max(0,p.Overall/2-p.Wall-6)*Math.Sin(Math.PI/Math.Max(3,Engine.PinCount(p)));
   return Math.Max(2,Math.Min(8,Math.Floor(10*Math.Min(p.Overall/21,.55*pitch))/10));
  }
  static double Sweep(Result r){
   var p=r.P;double min=double.MaxValue,step=Engine.Tau/r.Pins;
   for(int i=0;i<360;i++)for(int j=0;j<p.Discs;j++){
    double phase=i*Engine.Tau/360,ring=Engine.RingAngle(p,phase),spin=Engine.DiscAngle(p,phase)-j*Math.PI/r.Lobes-ring;
    double x=p.Eccentric*Math.Cos(phase+j*Math.PI-ring),y=p.Eccentric*Math.Sin(phase+j*Math.PI-ring),c=Math.Cos(spin),s=Math.Sin(spin);
    foreach(var v in r.Profile){
     double a=x+c*v.X-s*v.Y,b=y+s*v.X+c*v.Y,t=step*Math.Round(Math.Atan2(b,a)/step);
     double dx=a-p.Radius*Math.Cos(t),dy=b-p.Radius*Math.Sin(t);
     min=Math.Min(min,Math.Sqrt(dx*dx+dy*dy)-p.Roller/2);
    }
   }
   return min;
  }
  public static int Test(string dir){
   Directory.CreateDirectory(dir);
   using(var log=new StreamWriter(Path.Combine(dir,"ring.txt")){AutoFlush=true})try{
    foreach(int n in new[]{5,6,7})foreach(int ratio in n==6?new[]{20,8,9,30,60}:new[]{20}){
     var p=Engine.Starter(0);Engine.SetPreset(p,n);p.Ratio=ratio;
     bool fit=Engine.FitOverall(p);var r=Engine.Calculate(p);r.Model=CadBuilder.Build(r);
     log.WriteLine(n+" / "+ratio+" fit "+fit+" "+string.Join(" ",r.Errors.Concat(r.Model.Errors)));
     if(!fit||!r.Valid||!r.Model.Valid)return 1;
     double root=IntegratedRing.RootRadius(r),neck=IntegratedRing.ToothNeck(p,root),gap=Sweep(r);
     log.WriteLine("D="+p.Roller+" R="+p.Radius+" e="+p.Eccentric+" neck="+neck+" gap="+gap);
     if(gap<-.002||neck<p.Roller*.98||!IntegratedRing.UsesSolid(r))return 2;
     if(ratio==20){
      File.WriteAllText(Path.Combine(dir,"Micro-"+n+".gear.json"),ReleaseSupport.Serialize(p));
      if(n==6)StepExport.Write(CadBuilder.Build(r,false),Path.Combine(dir,"Micro-23.step"));
     }
    }
    using(var kernel=new CADKernel())foreach(int n in new[]{5,7}){
     var p=Engine.Starter(0);Engine.SetPreset(p,n);Engine.FitOverall(p);
     var r=Engine.Calculate(p);r.Model=CadBuilder.Build(r);
     log.WriteLine("audit "+n);
     var a=TransmissionNativeAudit.Run(r,0,kernel);
     log.WriteLine("pairs "+a.TestedPairs+" complete "+a.Complete+" positive "+a.Pairs.Count);
     foreach(var v in a.Pairs)log.WriteLine(v.First+" / "+v.Second+" "+v.Volume);
     if(a.TestedPairs==0)return 3;
    }
    return 0;
   }catch(Exception ex){log.WriteLine(ex);return 4;}
  }
 }
}
