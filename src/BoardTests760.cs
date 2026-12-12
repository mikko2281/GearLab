using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Threading;
using System.Text;
namespace GearLab {
 internal sealed partial class Board760 {
  public static int Check(string folder){
   Directory.CreateDirectory(folder);
   using(var log=new StreamWriter(Path.Combine(folder,"checks.txt")){AutoFlush=true})try{
    var p=Engine.Starter(0);Engine.SetPreset(p,6);
    var r=Engine.Calculate(p);var m=CadBuilder.Build(r,false);
    var a=m.Parts.Where(q=>PrintExport.Candidate(q)&&q.PrintWith==null).ToList();
    int k=a.FindIndex(v=>v.Id.EndsWith("CYCLOID_DISC_A"));
    using(var b=new Board760(m,a,k,null)){
     b.ShowInTaskbar=false;b.Opacity=0;b.Show();Application.DoEvents();b.Face();b.Auto();
     b.Add(b.Active.Clone());b.Arrange();b.Set("scale",75);b.UpdateValues();
     if(b.Here.Count()!=2||b.Here.First().X==b.Active.X)throw new Exception("arrange");
     using(var img=new Bitmap(b.Width,b.Height)){b.DrawToBitmap(img,new Rectangle(0,0,img.Width,img.Height));img.Save(Path.Combine(folder,"plate.png"));}
     var data=b.Job.Slice(Path.Combine(folder,"dual"),false,3,CancellationToken.None);
     if(data.Right-data.Left<95)throw new Exception("missing copy");
     log.WriteLine("PASS UI, face, auto, copy, scale, packing, two parts "+data.Layers.Count);
     b.Close();
    }
    var test=new Plate760{Variable=true,Fine=.12,From=.4,To=1.2};
    test.Items.Add(new Body760{Type="box",W=30,H=30,Depth=2});
    test.Items.Add(new Body760{Type="box",W=8,H=8,Depth=2,Mode=1});
    test.Items.Add(new Body760{Type="box",W=27,H=27,Depth=2,Mode=2});
    test.Items.Add(new Body760{Type="svg",Stl=Encoding.UTF8.GetBytes("<svg xmlns='http://www.w3.org/2000/svg'><rect width='10' height='10'/></svg>"),W=10,H=10,Depth=2,X=143,Mode=6});
    test.Items.Add(new Body760{Type="box",W=12,H=12,Depth=2,Mode=5});
    test.Items.Add(new Body760{Type="box",W=10,H=10,Depth=2,Plate=1,X=204});
    var g=test.Slice(Path.Combine(folder,"ops"),false,3,CancellationToken.None);
    if(g.Right>149||g.Right<146||g.Left<114||Math.Abs(g.HeightAt(3)-.12)>.001||!g.Layers.Any(l=>l.Lines.Any(q=>q.Painted)))throw new Exception("operations");
    if(g.Layers.SelectMany(l=>l.Lines).Any(x=>Math.Abs(x.X-128)<3.8&&Math.Abs(x.Y-128)<3.8))throw new Exception("hole");
    log.WriteLine("PASS union intersection subtraction SVG marking variable layers plate isolation");
    test.Items[0].X=-50;test.Items.RemoveRange(1,test.Items.Count-1);
    try{test.Slice(Path.Combine(folder,"outside"),false,3,CancellationToken.None);throw new Exception("accepted outside");}catch(Exception ex){if(!ex.Message.Contains("пластины"))throw;}
    log.WriteLine("PASS print boundary");
    using(var f=new MainForm(new TestDialogs()))f.TestBearing760(log);
    return 0;
   }catch(Exception e){log.WriteLine(e);return 1;}
  }
 }
 public partial class MainForm {
  internal void TestBearing760(StreamWriter log){
   Apply(MicroPreset.Starter(),true);preset.SelectedIndex=2;double d=p.BearingInner;
   bearingPreset.SelectedIndex=BearingCatalog.All.IndexOf(BearingCatalog.Find(5,16,5))+1;
   if(p.BearingInner!=d||!result.Valid||!result.Model.Valid)throw new Exception("625 rollback");
   bearingPreset.SelectedIndex=BearingCatalog.All.IndexOf(BearingCatalog.Find(12,24,6))+1;
   if(p.Bore!=24||!result.Valid||!result.Model.Valid||p.Shaft!=8)throw new Exception("61901 fit");
   log.WriteLine("PASS NEMA 23 incompatible 625 kept model, 61901 applied");
   WorkspaceApproveClose();
  }
 }
}
