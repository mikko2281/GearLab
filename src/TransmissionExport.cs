using System;using System.IO;using System.Linq;using System.Collections.Generic;using System.Threading.Tasks;using System.Windows.Forms;
namespace GearLab {
 public static class TransmissionExport {
  static object Loop(CadLoop l){return l.Circle?(object)new Dictionary<string,object>{{"Circle",new[]{l.X,l.Y,l.R}}}:new Dictionary<string,object>{{"Points",l.Points.Select(p=>new[]{(double)p.X,(double)p.Y}).ToArray()}};}
  public static object Spec(CadAssembly model){if(!model.Valid)throw new Exception("Некорректная сборка.");return model.Parts.Where(q=>!MotorStepShaft.IsShaft(q)).Select(q=>new Dictionary<string,object>{{"Id",q.Id},{"Label",q.Label},{"Material",q.MaterialName},{"Density",q.MaterialDensity},{"MaterialSource",q.MaterialSource},{"Transform",CADNativeBridge.Transform(q.Placement)},{"Drive23",Drive710.IsMesh(q)},{"Native",q.NativeStep??(q.Pipe==null?MeshNative(q):null)},{"Pipe",q.Pipe==null?null:new Dictionary<string,object>{{"Outer",q.Pipe[0]},{"Inner",q.Pipe[1]},{"Fillet",q.Pipe[2]},{"Points",Enumerable.Range(0,(q.Pipe.Length-3)/3).Select(i=>new[]{q.Pipe[3+3*i],q.Pipe[4+3*i],q.Pipe[5+3*i]}).ToArray()}}},{"Analytic",q.Analytic},{"Sections",q.Loft==null?q.Sections.Select(s=>(object)new Dictionary<string,object>{{"Z0",s.Bottom},{"Z1",s.Top},{"Outer",Loop(s.Outer)},{"Holes",s.Holes.Select(Loop).ToArray()}}).ToArray():null},{"Loft",q.Loft==null?null:q.Loft.Levels.Select(l=>new Dictionary<string,object>{{"Z",l.Z},{"Outer",Loop(l.Outer)},{"Holes",l.Holes.Select(Loop).ToArray()}}).ToArray()}}).ToArray();}
  // 7.0.6: деталь-сетка в STEP: мотор из STEP пользователя — его точные тела; прочие сетки — гранёное тело.
  static string MeshNative(CadPart q){if(q.MeshOverride==null||q.Loft!=null||q.Analytic!=null||q.SectionUnion)return null;if(Drive710.IsMesh(q))return Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(Drive710.Step()));int motor=MotorStepModel.Index(q);if(motor>=0)return MotorStepModel.Native(motor);return StepExport.MeshBase64(q);}
  public static void Write(CadAssembly model,string path,CADKernel kernel){
   var parts=(Dictionary<string,object>[])Spec(model);
   foreach(var part in parts){
    var native=part["Native"] as string;
    if(native==null||native.Length<512*1024)continue;
    var data=Convert.FromBase64String(native);
    using(var buffer=new MemoryStream()){
     using(var zip=new System.IO.Compression.GZipStream(buffer,System.IO.Compression.CompressionLevel.Fastest,true))zip.Write(data,0,data.Length);
     part["Native"]="gz:"+Convert.ToBase64String(buffer.ToArray());
    }
   }
   kernel.Run(new CADDocument(),"assembly_parametric",path,null,null,new Dictionary<string,object>{{"Spec",parts}});
  }
  public static void Write(CadAssembly model,string path){using(var k=new CADKernel())Write(model,path,k);}
 }
 public partial class MainForm {
  async void ExportTransmissionStep(IEnumerable<string> ids=null,string chosenPath=null){if(waveExportBusy||!ReadControls())return;Recalculate();if(!result.Valid||!result.Model.Valid)return;string path=chosenPath??dialogs.Save(this,"step","Редуктор_"+kinds[p.Kind]+".step");if(path==null)return;var snapshot=new CadAssembly();snapshot.Parts.AddRange((ids==null?ReducerExportSelection.ForScope(result.Model,p.ExportScope).Parts:result.Model.Parts.Where(q=>ids.Contains(q.Id))));waveExportBusy=true;string temp=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path)),".gearlab-"+Guid.NewGuid().ToString("N")+".step");try{if(waveCancel==null){waveCancel=new Button{Text="Отменить STEP",Width=130,Height=32};waveCancel.Click+=(s,e)=>waveExportKernel.Cancel();step.Parent.Controls.Add(waveCancel);}waveCancel.Visible=true;footer.Text="Построение B-rep из параметрических сечений…";await Task.Factory.StartNew(()=>TransmissionExport.Write(snapshot,temp,waveExportKernel));if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);footer.Text="STEP сохранён: "+path;}catch(Exception ex){if(!IsDisposed)footer.Text="STEP не сохранён: "+ex.GetBaseException().Message;}finally{if(File.Exists(temp))File.Delete(temp);waveExportBusy=false;if(!IsDisposed&&waveCancel!=null)waveCancel.Visible=false;}}
 }
}
