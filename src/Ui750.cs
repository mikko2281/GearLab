using System;using System.IO;using System.Linq;using System.Drawing;using System.Windows.Forms;
namespace GearLab {
 public partial class MainForm {
  [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool PrintWindow(IntPtr handle,IntPtr dc,int flags);
  public static int Test750(string dir){
   Directory.CreateDirectory(dir);
   using(var log=new StreamWriter(Path.Combine(dir,"ui750.txt")){AutoFlush=true})try{
    using(var f=new MainForm(new TestDialogs())){f.Run750(dir,log);f.WorkspaceApproveClose();}return 0;
   }catch(Exception ex){log.WriteLine(ex);return 1;}
  }
  void Run750(string dir,StreamWriter log){
   Opacity=0;ShowInTaskbar=false;Show();animation.Stop();
   Action<string> check=label=>{
    Application.DoEvents();
    log.WriteLine(label+" kind="+p.Kind+" ratio="+result.Actual+" D="+p.Overall+" axial="+p.AxialWidth+" "+string.Join(" ",result.Errors.Concat(result.Model.Errors)));
    if(!result.Valid||!result.Model.Valid||preset.Items.Count!=3)throw new Exception(label);
   };
   Apply(Engine.Starter(3),true);cycleLayout.SelectedIndex=1;preset.SelectedIndex=2;
   numbers["Ratio"].Text="49";calculate.PerformClick();check("planet Micro");
   if(p.Kind!=3||!Drive710.Is23(p)||result.Actual!=49||!axial750.Visible)throw new Exception("49:1");
   axial750.Checked=true;check("support on");
   if(!OpenBearings(d=>{if(d.ApplyRows())d.DialogResult=DialogResult.OK;}))throw new Exception("bearing dialog");
   check("bearing dialog");
   if(!result.Model.Parts.Any(q=>q.Id.Contains("AXIAL_SUPPORT"))||p.AxialWidth<=0)throw new Exception("support gone");
   File.WriteAllText(Path.Combine(dir,"NEMA23-49.gear.json"),ReleaseSupport.Serialize(p));
   foreach(var size in new[]{new Size(1280,720),new Size(1600,900)}){
    Size=size;Application.DoEvents();ShowFullModel();VisibilityTests.Ready(canvas.Viewer.Scene);Application.DoEvents();canvas.Viewer.Scene.Fit();
    log.WriteLine("viewer "+canvas.Viewer.Size+" canvas "+canvas.Size+" panel "+canvas.Viewer.Controls[0].Size);log.WriteLine("size "+size+" controls "+controls.ClientSize+" motor "+preset.Bounds+" scene "+canvas.Viewer.Scene.Root.ActualWidth+" x "+canvas.Viewer.Scene.Root.ActualHeight);
    if(preset.Right>controls.ClientSize.Width||canvas.Viewer.Scene.Root.ActualHeight<110)throw new Exception("layout");
    using(var image=new Bitmap(Width,Height)){DrawToBitmap(image,new Rectangle(0,0,Width,Height));
     using(var g=Graphics.FromImage(image)){
      var dc=g.GetHdc();try{PrintWindow(Handle,dc,2);}finally{g.ReleaseHdc(dc);}
      foreach(Control c in new Control[]{preset,axial750,calculate}){
       if(!c.Visible)throw new Exception("control hidden "+c.Text);
       using(var child=new Bitmap(c.Width,c.Height)){
        c.DrawToBitmap(child,new Rectangle(0,0,c.Width,c.Height));
        if(child.Width<5)throw new Exception("control width");
       }
      }
     }image.Save(Path.Combine(dir,"ui"+size.Width+".png"));}
   }
   axial750.Checked=false;check("off");if(p.AxialWidth!=0)throw new Exception("off");
   Apply(MicroPreset.Starter(),true);preset.SelectedIndex=2;axial750.Checked=true;check("cycloid support");
   if(!result.Model.Parts.Any(q=>q.Id.Contains("AXIAL_SUPPORT")))throw new Exception("support missing");
   log.WriteLine("PASS");
  }
 }
}
