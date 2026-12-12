using System;
using System.IO;
using System.Linq;
namespace GearLab {
 public static class Test740 {
  public static int Run(string dir){
   Directory.CreateDirectory(dir);
   string log=Path.Combine(dir,"check.txt");File.WriteAllText(log,"");
   Action<bool,string> check=(ok,label)=>{if(!ok)throw new Exception(label);File.AppendAllText(log,label+Environment.NewLine);};
   try{
    var p=Engine.Starter(0);Engine.SetPreset(p,7);
    p.InputRpm=600;p.InputTorque=.35;p.Efficiency=.8;p.AxialForce=100;p.ThrustMu=.003;
    var r=Engine.Calculate(p);var m=CadBuilder.Build(r,true);r.Model=m;
    check(r.Valid&&m.Valid,"model "+string.Join(" ",r.Errors.Concat(m.Errors)));
    var a=new CadAssembly();a.Parts.AddRange(m.Parts.Where(q=>q.Id.Contains("AXIAL_SUPPORT")));
    check(a.Parts.Count==23&&a.Parts.Select(PartUnits.Key).Distinct().Count()==1,"20 balls, cage and two washers grouped");
    StepExport.Write(a,Path.Combine(dir,"Thrust-60x85x17.step"));
    foreach(var q in a.Parts){
     var tr=PartMotion.Bind(r,q).At(1,0);
     double angle=Engine.RingAngle(p,1)*(q.BearingElement==0?0:q.BearingElement==1?1:.5);
     if(Math.Abs(tr.M12-Math.Sin(angle))>1e-7)throw new Exception("rotation "+q.Id+" "+tr.M12+" "+angle);
    }
    check(!PrintExport.Select(m,null).Parts.Any(q=>q.Id.Contains("AXIAL_SUPPORT")),"motion and print filter");
    check(Math.Abs(r.Loads.OutputTorque-(.35*r.Actual*.8-.010875))<1e-7&&Math.Abs(r.Loads.OutputPower-r.Loads.OutputTorque*Math.Abs(r.Loads.OutputRpm)*Math.PI/30)<1e-6,"torque and power");
    File.WriteAllText(Path.Combine(dir,"NEMA23-740.gear.json"),ReleaseSupport.Serialize(p));
    foreach(double size in new[]{0,.15,.4}){
     p.SeatAllowance=size;r=Engine.Calculate(p);m=CadBuilder.Build(r,false);
     check(r.Valid&&m.Valid&&m.Parts.First(q=>q.Id.Contains("MICRO_FIXED_FRONT")).Sections[0].Holes[0].R==(19+size)/2&&m.Parts.First(q=>q.Id.Contains("INPUT_FRONT_BEARING")).Sections[0].Outer.R==9.5,"diameter +"+size);
    }
    p.AxialForce=50000;p.ThrustMu=1;r=Engine.Calculate(p);
    check(r.Loads.OutputPower==0&&r.Loads.OutputTorque==0,"stall");
    p.SeatAllowance=.41;check(!Engine.Calculate(p).Valid,"reject oversized allowance");
    return 0;
   }catch(Exception ex){File.AppendAllText(log,ex.ToString());return 1;}
  }
 }
}
