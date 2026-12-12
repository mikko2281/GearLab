using System;
using System.IO;using System.Collections.Generic;using System.Windows.Media.Media3D;
using System.Linq;
namespace GearLab {
 public static class Drive741 {
  public static void Apply(Parameters p,int preset){
   if(p.Kind==0&&p.CycloidStages<=1){
    double ratio=p.Ratio;
    Drive710.Configure(p,preset==7);p.Ratio=ratio;Engine.FitOverall(p);return;
   }
   bool modular=Modular730.Is(p);
   if(p.Kind==0){p.BearingInner=Math.Max(15,p.BearingInner);p.Bore=Math.Max(32,p.Bore);p.BearingWidth=Math.Max(9,p.BearingWidth);}
   p.ModularMotor741=modular;p.MotorPreset=preset;
   if(p.Kind==3&&p.CycloidLayout==1&&preset==7){p.AxialD=60;p.AxialOuter=85;p.AxialWidth=17;}
   else if(!Drive710.Allowed(p))p.AxialWidth=0;
   p.MotorFrame=56;p.MotorLength=76;p.MotorMount=47.14;p.MotorPilot=38;p.MotorHole=4.4;
   p.Shaft=8;p.ShaftFlat=0;p.ShaftClearance=.15;
   if(p.CycloidLayout==1){
    p.Overall=Math.Max(90,p.Overall);p.MicroJournal=10;p.MicroAdapterHeight=7;
    MicroSize.SetBearing(p,new double[]{45,58,7});p.ModelInputBearingD=19;p.ModelInputBearingB=5;
   }else{
    if(p.Kind<=3&&!modular)p.Overall=Math.Max(120,p.Overall);
    p.ModelInputBearingD=22;p.ModelInputBearingB=7;
    if(p.Kind!=0){p.BearingInner=8;p.Bore=22;p.BearingWidth=7;}
   }
   if((p.Kind==5||p.Kind==10)&&p.Module>0)
    p.WormDiameterFactor=Math.Max(p.WormDiameterFactor,Math.Ceiling(2.5+(p.Shaft+2+(p.Kind==10?2*p.GloboidDepth:0))/p.Module));
   if(p.Kind==1||p.Kind==2||p.Kind==3&&p.CycloidLayout==0)p.ModelShaftExtension=Math.Max(10,p.ModelShaftExtension);
   p.ModelCover=Math.Max(6,p.ModelCover);
  }
  // Work in the input frame, including bevel and worm drives with a tilted axis.
  public static void Mount(CadAssembly a,Parameters p,CadPart motor){
   var frame=motor.Placement;
   double rear=0,tip=-p.ModelShaftExtension;
   CadSection flange=null;
   if(p.Kind>=5){
    rear=motor.Sections[0].Top;
    var shaft=a.Parts.First(q=>q.Id=="T_INPUT_SHAFT").Sections[0];
    tip=shaft.Bottom=Math.Min(shaft.Bottom,rear)-10;
   }else if(p.Kind==4){
    frame=Matrix3D.Identity;
    flange=a.Parts.Where(q=>q.Role=="housing").SelectMany(q=>q.Sections).OrderBy(v=>v.Bottom).First();
    rear=flange.Bottom;
    tip=a.Parts.Where(q=>q.Role=="shaft").SelectMany(q=>q.Sections).Min(v=>v.Bottom);
   }
   double face=tip-21.5;
   foreach(var screw in a.Parts.Where(q=>q.Id.EndsWith("MOTOR_SCREW"))){
    screw.Sections[0].Bottom=face-4;
    screw.Label="Винт крепления NEMA 23 · M4 × "+Engine.F(screw.Sections[0].Top-face+4);
   }
   if(tip>rear-6)throw new Exception("Для муфты NEMA 23 нужен выступ входного вала от 6 мм.");
   var holes=new List<CadLoop>{CadLoop.Round(0,0,20.2)};
   foreach(int i in new[]{-1,1})foreach(int j in new[]{-1,1})
    holes.Add(CadLoop.Round(i*p.MotorMount/2+.07,j*p.MotorMount/2-.07,p.MotorHole/2+.1));
   double side=29;
   if(flange!=null){
    foreach(var h in flange.Holes.Where(h=>h.Circle&&Math.Abs(h.X)+Math.Abs(h.Y)>.01)){
     side=Math.Max(side,Math.Max(Math.Abs(h.X),Math.Abs(h.Y))+h.R+2);
     holes.Add(h);
    }
   }
   TransmissionGeometry.Solid(a,"N23_ADAPTER","Проставка NEMA 23 · сквозные отверстия M4","housing",TransmissionGeometry.Case,TransmissionGeometry.Rect(-side,-side,side,side),face,rear-face,holes,frame);
   var coupling=TransmissionGeometry.Solid(a,"N23_COUPLING","Муфта Ø8 × Ø8 · габарит","shaft",TransmissionGeometry.Steel,CadLoop.Round(0,0,8),tip-10.5,10.5+Math.Min(9,rear-tip-.5),new[]{CadLoop.Round(0,0,4.1)},frame);
   coupling.Reference=true;
   motor.Placement=RobotMath.Translation(0,0,face-motor.Sections[0].Top)*frame;
   Attach(motor);
   a.Notes.Add("NEMA 23 · выход вала 21 мм, осевой разрыв 0,5 мм. Муфта условная, проверьте зажим, длину винтов и крепление проставки.");
  }
  public static void Attach(CadPart motor){
   double z=motor.Sections[0].Top;
   foreach(var section in motor.Sections){section.Bottom-=z;section.Top-=z;}
   motor.Placement=RobotMath.Translation(0,0,z)*motor.Placement;
   motor.MeshOverride=Drive710.Mesh.Value;motor.Label="NEMA 23 · 57BYGH76 · 76 мм";
   motor.Note="Адаптация STEP 57BYGH56, корпус 76 мм, вал Ø8. Размеры сверить с мотором.";
  }
  public static int Test(string path){
   Directory.CreateDirectory(path);int fails=0;
   using(var log=new StreamWriter(Path.Combine(path,"matrix.txt"))){
    for(int i=0;i<=16;i++)try{
     var p=i==13?MicroPlanetPreset.Starter():i==14?MicroPtkPreset.Starter():Engine.Starter(i>14?3:i);
     if(i>14)Engine.SetPreset(p,i-7);
     int kind=p.Kind;double ratio=p.Ratio;Engine.SetPreset(p,6);
     bool fit=Engine.FitOverall(p);var r=Engine.Calculate(p);var m=CadBuilder.Build(r,false);
     bool motor=m.Parts.Any(Drive710.IsMesh);
     bool ok=p.Kind==kind&&p.Ratio==ratio&&r.Valid&&m.Valid&&motor;
     if(!ok)fails++;
     log.WriteLine(i+" "+ok+" fit="+fit+" motor="+motor+" D="+p.Overall+" "+string.Join(" ",r.Errors.Concat(m.Errors)));
    }catch(Exception ex){fails++;log.WriteLine(i+" "+ex.Message);}
   }
   using(var form=new MainForm(new TestDialogs())){
    using(var ui=new StreamWriter(Path.Combine(path,"ui.txt")))fails+=form.Check741(ui,path);
    form.WorkspaceApproveClose();
   }
   return fails;
  }
 }
}

namespace GearLab {
 public partial class MainForm {
  internal int Check741(StreamWriter log,string path){
   int failures=0;
   for(int i=0;i<=16;i++)try{
    var seed=i==13?MicroPlanetPreset.Starter():i==14?MicroPtkPreset.Starter():Engine.Starter(i>14?3:i);
    if(i>14)Engine.SetPreset(seed,i-7);
    Apply(seed,seed.AutoFit);
    foreach(int n in new[]{6,7}){
     if(n==6)preset.SelectedIndex=2;else Legacy750(n);
     var saved=ParseProject(ReleaseSupport.Serialize(p));
     bool ok=p.Kind==seed.Kind&&kind.SelectedIndex==seed.Kind&&p.MotorPreset==n&&p.Ratio==seed.Ratio&&result.Valid&&result.Model.Valid&&result.Model.Parts.Any(Drive710.IsMesh)&&saved.Kind==seed.Kind&&Drive710.Is23(saved)&&Modular730.Is(seed)==Modular730.Is(saved);
     if(!ok)failures++;
     log.WriteLine(i+"/"+n+" "+ok+" kind="+p.Kind+" motor="+p.MotorPreset+" "+string.Join(" ",result.Errors.Concat(result.Model.Errors)));
     if(ok&&n==6&&(i==3||i==4||i==5||i==15))File.WriteAllText(Path.Combine(path,"NEMA23-"+i+".gear.json"),ReleaseSupport.Serialize(p));
     if(n==6&&i==3)StepExport.Write(CadBuilder.Build(result,false),Path.Combine(path,"Planet.step"));
    }
   }catch(Exception ex){log.WriteLine(i+" "+ex);failures++;}
   Apply(Engine.Starter(3),true);preset.SelectedIndex=2;
   foreach(int k in new[]{1,2,4,5,3}){
    kind.SelectedIndex=k;
    bool kept=p.Kind==k&&Drive710.Is23(p)&&result.Valid&&result.Model.Valid;
    log.WriteLine("switch "+k+" "+kept);
    if(!kept)failures++;
   }
   return failures;
  }
 }
}
