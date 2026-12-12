using System;
using System.IO;
using System.Linq;
using System.IO.Compression;
namespace GearLab {
 public static class Drive710 {
  public static bool Allowed(Parameters p){return p.CycloidLayout==1&&(p.Kind==0&&p.CycloidStages<=1||p.Kind==3);}
  public static double Extra(Parameters p){return Allowed(p)&&p.AxialWidth>0?p.AxialWidth-p.ModelGap:0;}
  public static double Minimum(Parameters p){return Math.Max(Is23(p)?80:42,Extra(p)>0?Math.Min(130,p.AxialOuter+2):0);}
  public static bool Is23(Parameters p){return p.MotorFrame==56&&p.MotorLength==76&&p.Shaft==8&&p.MotorMount==47.14&&p.MotorPilot==38&&p.MotorHole==4.4;}
  public static void Configure(Parameters p,bool support){
   MicroPreset.Configure(p);p.CycloidStages=1;p.MotorPreset=support?7:6;p.Overall=90;p.AutoFit=true;
   p.AutoRoller742=2;p.MotorFrame=56;p.MotorLength=76;p.MotorMount=47.14;p.MotorHole=4.4;p.MotorPilot=38;
   p.Shaft=8;p.ShaftFlat=0;p.ShaftClearance=.15;p.MicroJournal=10;p.ModelInputBearingD=19;p.ModelInputBearingB=5;
   p.ModelCover=6;p.MicroAdapterHeight=7;p.BearingInner=12;p.Bore=21;p.BearingWidth=5;p.Thickness=5;
   p.MicroRollerLength=12;p.MicroHeight=0;p.MicroCaseBolt=3;
   MicroSize.SetBearing(p,new double[]{45,58,7});p.AxialD=60;p.AxialOuter=85;p.AxialWidth=support?17:0;
   Engine.FitOverall(p);
  }
  public static readonly Lazy<SceneMesh> Mesh=new Lazy<SceneMesh>(()=>MotorStepModel.Decode(DriveData710.Mesh));
  public static bool IsMesh(CadPart part){return Mesh.IsValueCreated&&part.MeshOverride==Mesh.Value;}
  public static string Step(){using(var input=new GZipStream(new MemoryStream(Convert.FromBase64String(DriveData710.Step)),CompressionMode.Decompress))using(var r=new StreamReader(input))return r.ReadToEnd();}
  public static int Test(string dir){
   Directory.CreateDirectory(dir);var log=Path.Combine(dir,"drive.txt");File.WriteAllText(log,"");
   Action<string> say=x=>File.AppendAllText(log,x+Environment.NewLine);
   try{foreach(int n in new[]{6,7}){
    var p=Engine.Starter(0);Engine.SetPreset(p,n);var fit=Engine.FitOverall(p);var r=Engine.Calculate(p);
    say("fit="+fit+" "+p.Radius+" "+p.OutputRadius+" "+p.Eccentric+" "+string.Join(" ",r.Errors));
    var m=CadBuilder.Build(r,false);say(string.Join(" ",m.Errors));
    if(!fit||!m.Valid||!r.Valid||!m.Parts.Any(IsMesh)||m.Parts.Any(x=>x.Id.Contains("AXIAL_SUPPORT"))!=(n==7))return 1;
    File.WriteAllText(Path.Combine(dir,"NEMA23-"+n+".gear.json"),ReleaseSupport.Serialize(p));
    if(n==7){
     var q=Engine.Clone(p);q.AxialOuter=96;q.AxialWidth=14;say(BearingCatalog.Apply(q)??"fit");if(q.Overall<98||!BearingCatalog.Valid(q))return 2;
     if(PrintExport.Select(m,null).Parts.Any(x=>x.Reference||x.Id.Contains("AXIAL_SUPPORT")))throw new Exception("Print filter");
     var detailed=CadBuilder.Build(r,true);say("detailed "+detailed.Parts.Count);
     StepExport.Write(m,Path.Combine(dir,"NEMA23.step"));say("STEP ok");
    }
   }using(var form=new MainForm(new TestDialogs())){form.Check710(say);form.WorkspaceApproveClose();}say("PASS");return 0;}catch(Exception ex){say(ex.ToString());return 3;}
  }
 }
}
namespace GearLab {
 public partial class MainForm {
  internal void Check710(Action<string> say){
   preset.SelectedIndex=2;axial750.Checked=true;
   say("UI "+p.MotorPreset+" "+result.Valid+" "+p.MotorMount+" "+p.MotorHole+" "+p.AxialWidth+" "+string.Join(" ",result.Errors));
   if(!VisibleField("SeatAllowance")||!VisibleField("AxialForce")||!VisibleField("ThrustMu")||p.ThrustMu!=.003||p.SeatAllowance!=.15)throw new Exception("UI fits");if(!result.Valid||!Drive710.Is23(p)||p.AxialWidth!=17)throw new Exception("UI preset");
   if(!OpenBearings(d=>{if(d.ApplyRows())d.DialogResult=System.Windows.Forms.DialogResult.OK;})||!Drive710.Is23(p)||!result.Valid)throw new Exception("UI bearings");
   if(!OpenBearings(d=>{d.SetAxial(true,60,96,14);if(d.ApplyRows())d.DialogResult=System.Windows.Forms.DialogResult.OK;})||p.Overall<98||!result.Valid)throw new Exception("UI axial resize");
   var saved=ParseProject(ReleaseSupport.Serialize(p));
   if(saved.SeatAllowance!=.15||saved.ThrustMu!=.003||saved.AxialOuter!=96||saved.AxialWidth!=14||!Drive710.Is23(saved))throw new Exception("Project round trip");
   if(!OpenBearings(d=>{d.SetAxial(false,60,96,14);if(d.ApplyRows())d.DialogResult=System.Windows.Forms.DialogResult.OK;})||p.AxialWidth!=0||!result.Valid)throw new Exception("UI axial off");
   say("UI resize, save, reopen, disable PASS");
  }
 }
}
