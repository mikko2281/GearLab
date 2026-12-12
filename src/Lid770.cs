using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;

namespace GearLab {
 public sealed partial class CadBuilder {
  void BuildLid770(CadPart deck,CadPart front,CadPart shell,double radius,double floor,double rim,double top){
   double gap=Math.Max(.45,p.ModelGap), seat=top+gap, outside=radius+7;
   var rotor=model.Parts.FirstOrDefault(x=>x.Id.EndsWith("MICRO_CASE_WALL_UPPER"))??shell;
   var last=rotor.Sections.OrderByDescending(s=>s.Top).First();
   if(Math.Abs(last.Top-rim)>.001||seat<=rim)throw new Exception("Не найдена полка верхнего кольца.");
   // Extend only the last bearing band, outside the bearing seat and split-ring screws.
   last.Outer=C(0,0,outside);
   var screws=Positions(6,radius+3.7,Math.PI/6);
   rotor.Sections.Add(new CadSection(rim,seat,C(0,0,outside),new[]{C(0,0,radius+.35)}.Concat(At(screws,3.05))));
   foreach(var q in model.Parts.Where(x=>x.Id.Contains("MICRO_CASE_WALL")))
    q.Label=q.Label.Replace("вращающийся корпус","внутренний барабан").Replace("разъёмного корпуса","барабана");
   rotor.Note="Верхний пояс барабана. Шесть отверстий под M3, резьба условная.";
   front.Label="Micro: неподвижная опорная плита под крышкой";
   var wall=Part("STATIC770_WALL","Micro: неподвижный наружный корпус","fixed",Color.FromArgb(190,86,34));
   wall.Sections.Add(new CadSection(floor,seat-gap,C(0,0,radius+11),new[]{C(0,0,outside+gap)}));
   wall.PrintWith=deck.Id;
   wall.Note="Печатать заодно с неподвижным основанием.";
   var lid=Part("LID770_OUTPUT","Micro: вращающаяся верхняя крышка","housing",Color.FromArgb(245,152,48));
   double bore=p.MicroJournal/2+gap, mount=Math.Max(bore+4,radius*.68);
   if(mount+2>radius||gap>2)throw new Exception("Мало места под крепление крышки. Увеличьте габарит или уменьшите зазор.");
   var holes=new[]{C(0,0,bore)}.Concat(At(Positions(6,mount,0),3.4)).ToArray();
   lid.Sections.Add(new CadSection(seat,seat+3,C(0,0,outside),holes.Concat(At(screws,3.4))));
   lid.Sections.Add(new CadSection(seat+3,seat+6,C(0,0,outside),holes.Concat(At(screws,6.1))));
   lid.Note="Крепление нагрузки на окружности Ø"+Engine.F(2*mount)+" мм. Проверить длину крепежа и зазор до внутренней плиты.";
   foreach(var v in screws)MicroFastener("LID770_SCREW","Винт верхней крышки M3×"+Engine.F(seat+3-rim-.25),v.X,v.Y,seat+3,seat+3-rim-.25,3);
   model.Notes.Add("Верхняя крышка вращается с внутренним барабаном. Наружный корпус неподвижен. Ø корпуса "+Engine.F(2*radius+22)+" мм. Проверить жёсткость, резьбу и осевые зазоры до изготовления.");
  }
 }
 internal static class Lid770 {
  public static bool Available(Parameters p){return p.CycloidLayout==1&&(p.Kind==0||p.Kind==3);}
  public static bool Active(Parameters p){return Available(p)&&p.LidOutput;}
  public static int Index(Parameters p){return Available(p)?(p.LidOutput?0:1):(p.RingOutput?1:0);}
  internal static int Test(string dir){
   Directory.CreateDirectory(dir);
   using(var log=new StreamWriter(Path.Combine(dir,"lid.txt")){AutoFlush=true})try{
    using(var f=new MainForm(new TestDialogs()))f.LidCheck(dir,log);
    return 0;
   }catch(Exception e){log.WriteLine(e);return 1;}
  }
 }
 public partial class MainForm {
  internal void LidCheck(string dir,StreamWriter log){
   Opacity=0;ShowInTaskbar=false;Show();animation.Stop();
   foreach(int k in new[]{0,3})foreach(int motor in new[]{6,5,7}){
    var seed=k==0?Engine.Starter(0):MicroPlanetPreset.Starter();
    if(k!=3||motor!=5)Engine.SetPreset(seed,motor);if(k==3&&motor==6)seed.Ratio=49;
    Apply(seed,true);Application.DoEvents();
    if(!scheme.Visible||!scheme.Enabled||p.Kind!=k)throw new Exception("selector "+k+" "+motor);
    scheme.SelectedIndex=0;
    if(!p.LidOutput||!result.Valid||!result.Model.Valid)throw new Exception(banner.Text+" "+string.Join(" ",result.Model.Errors));
    var a=result.Model;
    var lid=a.Parts.Single(x=>x.Id.Contains("LID770_OUTPUT"));
    var wall=a.Parts.Single(x=>x.Id.Contains("STATIC770_WALL"));
    var ring=a.Parts.Single(x=>x.Id.EndsWith("MICRO_CASE_WALL"));
    var rot=PartMotion.Bind(result,lid).At(1.7,0);
    if(rot.IsIdentity||rot!=PartMotion.Bind(result,ring).At(1.7,0)||!PartMotion.Bind(result,wall).At(1.7,0).IsIdentity||a.Parts.Count(x=>x.Id.Contains("LID770_SCREW")&&PartMotion.Bind(result,x).At(1.7,0)==rot)!=6)throw new Exception("motion");
    if(!Engine.Clone(p).LidOutput)throw new Exception("clone");
    log.WriteLine("PASS "+k+" motor "+motor+" ratio "+result.Actual);
    if(motor==6){
     using(var scene=new WpfScene()){scene.SetResult(result,false);if(k==3)scene.SetExploded(true);scene.UpdatePose(1.7);scene.Fit();scene.SavePng(Path.Combine(dir,"gear"+k+".png"),1050,780);}
     var printed=PrintExport.Select(a,null);if(!printed.Parts.Any(x=>x.Id==lid.Id))throw new Exception("lid omitted");PrintExport.Zip(printed,Path.Combine(dir,"gear"+k+".zip"));
     if(Environment.GetEnvironmentVariable("GEARLAB_TEST_STEP")=="1")StepExport.Write(a,Path.Combine(dir,"gear"+k+".step"));
    }
    scheme.SelectedIndex=1;if(p.LidOutput||!result.Model.Valid||result.Model.Parts.Any(x=>x.Id.Contains("LID770")))throw new Exception("restore");
   }
   closingApproved=true;Close();
  }
 }
}
