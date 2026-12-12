using System;using System.IO;using System.Linq;using System.Collections.Generic;using System.Windows;using System.Windows.Media.Media3D;using F=System.Windows.Forms;
namespace GearLab {
 // 7.0.19: подшипник — один объект в дереве/выделении/перемещении; правая панель 3D держит ширину; куб вида.
 public static class Ui7019Tests {
  static readonly List<string> lines=new List<string>();static int failures;static string logFile;
  static void Check(bool ok,string name){lines.Add((ok?"PASS ":"FAIL ")+name);if(!ok)failures++;if(logFile!=null)File.AppendAllText(logFile,lines[lines.Count-1]+"\r\n");}
  static bool Near(Vector3D a,Vector3D b,double tol=1e-6){return (a-b).Length<tol;}
  public static int Run(string folder){Directory.CreateDirectory(folder);logFile=Path.Combine(folder,"ui7019-progress.txt");
   try{
    Check(ReleaseSupport.Version==typeof(MainForm).Assembly.GetName().Version.ToString(3),"release matches assembly");
    var p=MicroPtkPreset.Starter();var r=Engine.Calculate(p);r.Model=CadBuilder.Build(r);Check(r.Valid&&r.Model.Valid,"Micro ПТК с подробными подшипниками строится");
    var parts=r.Model.Parts;var units=parts.GroupBy(PartUnits.Key).ToList();int bearingParts=parts.Count(q=>q.BearingSource!=null),bearingUnits=parts.Where(q=>q.BearingSource!=null).Select(q=>q.BearingSource.Id).Distinct().Count();
    Check(bearingUnits==3&&bearingParts>bearingUnits*3,"3 подшипника из "+bearingParts+" тел → 3 узла");
    Check(units.Count==parts.Count-bearingParts+bearingUnits-parts.Count(q=>!string.IsNullOrEmpty(q.PrintWith))-(parts.Count(q=>q.Reference)-1),"узлов "+units.Count+" из "+parts.Count+" деталей (подшипники, перемычки с выходом, мотор — по одному)");
    var outUnit=units.First(u=>u.Key=="wave_output");Check(outUnit.Count()==1+(int)p.Ratio,"выход и "+(int)p.Ratio+" перемычек — один узел");
    var motorUnit=units.First(u=>u.Any(q=>q.Reference));Check(motorUnit.Count()==parts.Count(q=>q.Reference)&&PartUnits.Label(motorUnit).StartsWith("Мотор"),"все тела мотора — один узел: "+PartUnits.Label(motorUnit));
    var bearing=units.First(u=>u.First().BearingSource!=null&&u.First().BearingSource.Label.Contains("опора выхода"));Check(PartUnits.Label(bearing).Contains("подшипник целиком"),"подпись: "+PartUnits.Label(bearing));

    using(var host=new F.Form{Opacity=0,ShowInTaskbar=false,Width=1000,Height=800})using(var viewer=new GearViewerControl()){host.Controls.Add(viewer);host.Show();F.Application.DoEvents();viewer.SetResult(r,false);F.Application.DoEvents();
     var tree=VisibilityTests.Controls(viewer).OfType<F.TreeView>().Single();var leaves=tree.Nodes.Cast<F.TreeNode>().SelectMany(n=>n.Nodes.Cast<F.TreeNode>()).ToList();
     Check(leaves.Count==units.Count,"в дереве "+leaves.Count+" пунктов вместо "+parts.Count);
     Check(!leaves.Any(n=>n.Text.StartsWith("Перемычка")||n.Text.StartsWith("Наружное кольцо")||n.Text.StartsWith("Внутреннее кольцо")||n.Text.StartsWith("Корончатый")||n.Text.StartsWith("Шарик подшипника")),"в дереве нет отдельных колец, шариков, сепараторов и перемычек");
     var bnode=leaves.First(n=>n.Text.Contains("опора выхода"));var scene=viewer.Scene;var members=bearing.Select(q=>q.Id).ToList();
     bnode.Checked=false;F.Application.DoEvents();Check(members.All(scene.Hidden.Contains),"флажок подшипника скрывает все его "+members.Count+" тел");bnode.Checked=true;F.Application.DoEvents();Check(!members.Any(scene.Hidden.Contains),"и показывает обратно");
     tree.SelectedNode=bnode;F.Application.DoEvents();var hl=scene.Nodes.Where(n=>members.Contains(n.Part.Id)).ToList();var other=scene.Nodes.First(n=>n.Part.Id=="wave_input");Check(hl.All(n=>n.Surface.Material!=n.Material)&&other.Surface.Material==other.Material,"выделение подсвечивает весь подшипник");
     var v=new Vector3D(10,-4,25);Check(scene.SetOffset(members[1],v),"сдвиг одного кольца");Check(members.All(id=>Near(scene.Offset(id),v)),"двигается весь подшипник");scene.UpdatePose(scene.Phase);var poses=hl.Select(n=>n.Pose.OffsetZ-n.Part.Placement.OffsetZ).ToList();Check(poses.All(z=>Math.Abs(z-poses[0])<1e-6),"кольца, шарики и сепаратор остаются вместе");
     scene.ResetPlacements();scene.Select("wave_output_web3");Check(scene.Nodes.Where(n=>n.Part.Id.StartsWith("wave_output")&&n.Part.Id!="wave_output_bearing").All(n=>n.Surface.Material!=n.Material),"щелчок по перемычке выделяет выход целиком");
    }
    // Ширина правой панели. В Wine форма с ElementHost (WPF) зависает при изменении размера, поэтому логика проверяется на том же SplitContainer без 3D.
    Func<bool,int[]> resize=keep=>{var res=new List<int>();using(var host=new F.Form{Opacity=0,ShowInTaskbar=false,Width=220,Height=300}){var split=new F.SplitContainer{Size=new System.Drawing.Size(850,600),SplitterDistance=600,Dock=F.DockStyle.Fill,FixedPanel=F.FixedPanel.Panel2,Panel1MinSize=100,Panel2MinSize=210,SplitterWidth=5};host.Controls.Add(split);if(keep)new SidePanelKeeper(split,245);host.Show();F.Application.DoEvents();foreach(int w in new[]{1600,1000,1700,760,1400}){host.Width=w;F.Application.DoEvents();res.Add(split.Width-split.SplitterDistance-split.SplitterWidth);}}return res.ToArray();};
    var before=resize(false);var after=resize(true);lines.Add("INFO без поправки (как в 7.0.18): правая панель "+string.Join("/",before)+" px при окне 1600/1000/1700/760/1400");
    Check(after.All(w=>Math.Abs(w-245)<=3),"с поправкой: правая панель "+string.Join("/",after)+" px — ширина держится, модель забирает остальное");

    // Куб вида
    using(var scene=new WpfScene()){scene.Root.Measure(new Size(900,650));scene.Root.Arrange(new Rect(0,0,900,650));scene.SetResult(r,false);var cube=scene.Cube;Check(cube!=null&&scene.Root.Children.Contains(cube.Panel),"куб вида в углу 3D-окна");
     Check(ViewCube.Region(new Point3D(1,0,0))==new Vector3D(1,0,0)&&ViewCube.Region(new Point3D(.2,-.3,1))==new Vector3D(0,0,1)&&ViewCube.Region(new Point3D(1,-.8,.1))==new Vector3D(1,-1,0)&&ViewCube.Region(new Point3D(-.9,-.9,1))==new Vector3D(-1,-1,1),"области куба: грань, ребро, угол");
     int n=0,good=0;for(int x=-1;x<=1;x++)for(int y=-1;y<=1;y++)for(int z=-1;z<=1;z++){if(x==0&&y==0&&z==0)continue;n++;var d=new Vector3D(x,y,z);cube.Jump(d);var dir=scene.Camera.Direction;d.Normalize();if(Near(dir,d,2e-3)&&!double.IsNaN(scene.Camera.Up.X))good++;}
     Check(n==26&&good==26,"26 направлений куба: камера смотрит с нужной стороны ("+good+"/26)");
     cube.Jump(new Vector3D(0,0,1));Check(Near(scene.Camera.Up,new Vector3D(0,1,0),1e-3)&&Near(scene.Camera.Right,new Vector3D(1,0,0),1e-3),"сверху: X вправо, Y вверх");cube.Jump(new Vector3D(0,-1,0));Check(Near(scene.Camera.Up,new Vector3D(0,0,1),1e-6)&&Near(scene.Camera.Right,new Vector3D(1,0,0),1e-6),"спереди: X вправо, Z вверх");
     cube.Jump(new Vector3D(1,0,0));double yaw=scene.Camera.Yaw;cube.Jump(new Vector3D(-1,-1,0));Check(Math.Abs(scene.Camera.Yaw-yaw)<=Math.PI+1e-9,"поворот к виду идёт кратчайшим путём");
     scene.Camera.Preset("Изометрия");var lookCube=cube.Viewport.Camera as System.Windows.Media.Media3D.ProjectionCamera;Check(Near(lookCube.LookDirection,-scene.Camera.Direction,1e-9),"куб поворачивается вместе с камерой");
     cube.Panel.Measure(new Size(200,200));cube.Panel.Arrange(new Rect(0,0,ViewCube.Size,ViewCube.Size+26));cube.Viewport.UpdateLayout();var centre=cube.HitAt(new Point(ViewCube.Size/2,ViewCube.Size/2));Check(centre.HasValue&&centre.Value==new Vector3D(1,-1,1),"щелчок в центр куба при изометрии — угол СПРАВА-СПЕРЕДИ-СВЕРХУ ("+(centre.HasValue?centre.Value.ToString():"нет")+")");
     cube.Jump(new Vector3D(0,-1,0));var f=cube.HitAt(new Point(ViewCube.Size/2,ViewCube.Size/2));Check(f.HasValue&&f.Value==new Vector3D(0,-1,0),"вид спереди: центр куба — грань СПЕРЕДИ");Check(cube.HitAt(new Point(2,2))==null,"угол окошка мимо куба — щелчок уходит в сцену");
     cube.Go(new Vector3D(1,0,0));Check(cube.Turning,"щелчок запускает плавный поворот");cube.Stop();}
    lines.Add((failures==0?"PASS ":"FAIL ")+lines.Count+" assertions");File.WriteAllLines(Path.Combine(folder,"ui7019-results.txt"),lines);return failures==0?0:1;}
   catch(Exception ex){lines.Add("ERROR "+ex);File.WriteAllLines(Path.Combine(folder,"ui7019-results.txt"),lines);return 1;}}
 }
}
