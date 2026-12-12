using System;using System.IO;using System.Linq;using System.Text;using System.Collections.Generic;using System.Windows.Forms;using System.Windows.Media.Media3D;
namespace GearLab {
 // 7.0.3/7.0.4: компоновка «компактный привод»: бочки привода, полые звенья зигзагом с оранжевыми накладками.
 public static class Ui703Tests {
  static readonly List<string> lines=new List<string>();static int failures;
  static void Check(bool ok,string name){lines.Add((ok?"PASS ":"FAIL ")+name);if(!ok)failures++;}
  static IEnumerable<ToolStripItem> Items(ToolStripItemCollection items){foreach(ToolStripItem i in items){yield return i;var d=i as ToolStripDropDownItem;if(d!=null)foreach(var c in Items(d.DropDownItems))yield return c;}}
  static IEnumerable<Control> All(Control root){foreach(Control c in root.Controls){yield return c;foreach(var d in All(c))yield return d;}}

  // Тот же робот, что в examples/Robot1_480mm.robot.json: 6 тонких циклоид Ø42 (30:1 на плече и локте, 20:1 остальные).
  public static RobotDocument Example(){return Example(181,171);}
  public static RobotDocument Example(double L2,double L3){
   var d=new RobotDocument{Name="РОБОТ1 · компактный",ReferenceGripper=true,GripperOpening=20};
   var spec=new[]{new object[]{"J1 · Основание Z",RobotJointMode.Вращение_Z,false,20.0,new Vector3D(0,0,60)},new object[]{"J2 · Плечо −Y",RobotJointMode.Вращение_Y,true,30.0,new Vector3D(0,0,L2)},new object[]{"J3 · Локоть +Y",RobotJointMode.Вращение_Y,false,30.0,new Vector3D(0,0,L3)},
    new object[]{"J4 · Кисть −Y",RobotJointMode.Вращение_Y,true,20.0,new Vector3D(0,0,40)},new object[]{"J5 · Поворот кисти Z",RobotJointMode.Вращение_Z,false,20.0,new Vector3D(0,0,40)},new object[]{"J6 · Инструмент +Y",RobotJointMode.Вращение_Y,false,20.0,new Vector3D(0,20,0)}};
   string parent=null;foreach(var s in spec){var j=d.Add(parent);j.Name=(string)s[0];j.Mode=(RobotJointMode)s[1];j.AxisReversed=(bool)s[2];var e=(Vector3D)s[4];j.EndX=e.X;j.EndY=e.Y;j.EndZ=e.Z;j.Minimum=-100;j.Maximum=100;j.Speed=8;
    j.MotorTemplate=RobotMotorTemplate.STEPPERONLINE_по_вашему_STEP;j.ApplyMotorTemplate();j.MotorTorque=.35;j.MotorMass=.28;j.MotorMaxRpm=400;j.Efficiency=.7;j.Density=1250;j.BodyGenerator=null;j.BodyStyle=RobotBodyStyle.Компактный_привод;j.Appearance=RobotAppearance.Чёрный_оранжевый;
    RobotReducerKit.ApplyParameters(j,Robot1Design.Reducer(-2,(double)s[3],42));parent=j.Id;}
   d.Ordered().Last().Payload=.3;RobotCad.CompactLayout(d);return d;}

  public static int Run(string folder){Directory.CreateDirectory(folder);var old=AppSettings.Current;var messages=new List<string>();var oldSink=UiMessage.TestSink;
   try{AppSettings.Current=new AppSettings{AutoSave=false};UiMessage.TestSink=m=>messages.Add(m);
    Check(ReleaseSupport.Version==typeof(MainForm).Assembly.GetName().Version.ToString(3),"release matches assembly");
    // Геометрия тонкого редуктора: выход — наружное кольцо, звено держится хомутом; гнездо — по квадратному основанию.
    var probe=new RobotJoint();probe.MotorTemplate=RobotMotorTemplate.STEPPERONLINE_по_вашему_STEP;probe.ApplyMotorTemplate();RobotReducerKit.ApplyParameters(probe,Robot1Design.Reducer(-2,30,42));var g=RobotCad.CompactGeometry(probe);
    Check(g.Collar,"micro drive: link clamps the rotating ring (collar mode)");Check(Math.Abs(g.OutR-21)<.5,"ring radius 21 mm ("+Engine.F(g.OutR)+")");Check(!g.Base.Circle,"socket follows the square NEMA base");
    Check(g.CollarLo>=g.OutLo&&g.CollarHi<=g.OutHi,"collar band lies on the ring ("+Engine.F(g.CollarLo)+".."+Engine.F(g.CollarHi)+")");Check(g.Thickness>=8,"socket plate ≥ 8 mm ("+Engine.F(g.Thickness)+")");
    // Пример: строится без ошибок, лёгкий, моментов хватает.
    var doc=Example();Check(doc.Validate().Count==0,"example validates: "+string.Join("|",doc.Validate().Take(2)));
    var build=RobotCad.Build(doc);Check(build.Model.Errors.Count==0,"example builds: "+string.Join("|",build.Model.Errors.Take(2)));
    double housing=build.Entries.Values.Where(e=>!e.Guide&&e.Category=="Корпус").Sum(e=>build.Mass(e));Check(housing<1.2,"printed housing under 1.2 kg ("+Engine.F(housing)+" kg)");
    Check(build.Entries.Keys.Any(k=>k.EndsWith("_pedestal"))&&build.Entries.Keys.Count(k=>k.EndsWith("_socket"))==6&&build.Entries.Keys.Count(k=>k.EndsWith("_collar"))==6&&build.Entries.Keys.Count(k=>k.EndsWith("_tube"))==5&&build.Entries.Keys.Count(k=>k.EndsWith("_barrel"))==2,"tube body: base, 6 sockets, 6 collars, 5 tubes, 2 T-barrels");
    var bent=build.Entries.Values.Where(e=>e.Id.EndsWith("_tube")&&e.Part.MeshOverride!=null).ToList();Check(bent.Count==3,"three bent tubes (upper arm, forearm, wrist)");
    Check(bent.All(e=>{var m=e.Part.MeshOverride;double v=m.SignedVolume();double len=0;var pts=m.Points;double r=RobotCad.TubeGeometry(build.Document.Find(e.JointId)).R;double area=Math.PI*r*r;var bb=new CadAssembly();bb.Parts.Add(e.Part);var bd=bb.Bounds();len=(bd[1]-bd[0])+(bd[3]-bd[2])+(bd[5]-bd[4]);return v>0&&v<.25*area*len;}),"bent tubes are hollow, closed and outward-facing");
    Check(build.Entries.Values.Where(e=>e.Category=="Корпус").All(e=>e.Part.Volume()>0),"all printed parts have volume");
    var range=RobotSolver.CheckRange(build,48);Check(range.Valid,"range check runs");var loads=string.Join(", ",range.Joints.Select(l=>Engine.F(l.Required)+"/"+Engine.F(l.Available)));Check(range.Joints.Skip(3).All(l=>l.Enough),"wrist joints have enough torque: "+loads);Check(range.Joints.All(l=>l.Enough||l.Message.Contains("недостаточно")),"shortfall is reported, not hidden: "+loads);
    Check(range.PotentialCollisions==0,"no potential collisions");Check(range.TotalMass<5,"robot under 5 kg ("+Engine.F(range.TotalMass)+")");
    var j2=doc.Ordered()[1];var j3=doc.Ordered()[2];var e2=new Vector3D(j2.EndX,j2.EndY,j2.EndZ);Check(Vector3D.DotProduct(j2.Axis,j3.Axis)<-.99,"neighbouring axes alternate (zigzag)");var t2=RobotCad.TubeGeometry(j2);var t3=RobotCad.TubeGeometry(j3);Check(Math.Abs(Vector3D.DotProduct(e2,j2.Axis)-(t2.Seam+t2.Rotating-t3.Fixed+t3.Seam))<1e-6,"elbow barrel: fixed half long enough for motor, seams line up (axial "+Engine.F(Vector3D.DotProduct(e2,j2.Axis))+" mm)");Check(t3.Fixed>=t3.Seam-RobotCad.CompactGeometry(j3).CapEnd+t3.R,"motor stays out of the bend");
    // Раскладка идемпотентна.
    var before=doc.Serialize();RobotCad.CompactLayout(doc);Check(doc.Serialize()==before,"layout is idempotent");
    // Замена редуктора: другой тип на плече — робот перестраивается и остаётся валидным.
    RobotReducerKit.ApplyParameters(j2,Robot1Design.Reducer(-1,40,70));RobotCad.CompactLayout(doc);var swapped=RobotCad.Build(doc);Check(doc.Validate().Count==0&&swapped.Model.Errors.Count==0,"reducer swap keeps the robot buildable: "+string.Join("|",swapped.Model.Errors.Take(2)));
    var gs=RobotCad.CompactGeometry(j2);Check(!gs.Collar,"centre-output reducer uses the face flange");var j1=doc.Ordered()[0];var e1=new Vector3D(j1.EndX,j1.EndY,j1.EndZ);var ts=RobotCad.TubeGeometry(j2);Check(Math.Abs(Vector3D.DotProduct(e1,j2.Axis)-(40-ts.Seam))<1e-6,"layout follows the new reducer (J2 seam 40 mm from the T stem)");
    var swapRange=RobotSolver.CheckRange(swapped,24);Check(swapRange.PotentialCollisions==0,"no collisions after swap");
    // Старые стили не затронуты.
    var legacy=new RobotDocument{Name="l"};var lj=legacy.Add(null);lj.BodyGenerator=null;lj.BodyStyle=RobotBodyStyle.Открытая_рама;Check(RobotCad.Build(legacy).Model.Errors.Count==0&&!RobotCad.Build(legacy).Entries.Keys.Any(k=>k.EndsWith("_pedestal")),"other body styles unchanged");
    // Меню: новый РОБОТ1.
    var empty=Path.Combine(folder,"empty.robot.json");File.WriteAllText(empty,new RobotDocument{Name="e"}.Serialize(),Encoding.UTF8);
    using(var robot=new RobotDesignerForm(empty)){var texts=All(robot).OfType<ToolStrip>().SelectMany(s=>Items(s.Items)).Select(i=>i.Text).ToList();Check(texts.Contains("РОБОТ1 · NEMA 17 · трубчатый · вылет 520 мм"),"tubular ROBOT1 in the project menu");}
    Check(messages.Count==0,"no error messages: "+string.Join(" | ",messages.Take(3)));
    lines.Add((failures==0?"PASS ":"FAIL ")+lines.Count+" assertions");File.WriteAllLines(Path.Combine(folder,"ui703-results.txt"),lines);return failures==0?0:1;}
   catch(Exception ex){lines.Add("ERROR "+ex);File.WriteAllLines(Path.Combine(folder,"ui703-results.txt"),lines);return 1;}
   finally{AppSettings.Current=old;UiMessage.TestSink=oldSink;}}
 }
}
