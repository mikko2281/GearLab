using System;using System.IO;using System.Linq;using System.Text;using System.Collections.Generic;using System.Windows.Forms;using System.Windows.Media.Media3D;
namespace GearLab {
 // 7.0.1: исправления — габарит и плоскость выхода редуктора, сообщение проверки диапазона, группы деталей «Просмотра», только РОБОТ1 в меню.
 public static class Ui701Tests {
  static readonly List<string> lines=new List<string>();static int failures;
  static void Check(bool ok,string name){lines.Add((ok?"PASS ":"FAIL ")+name);if(!ok)failures++;}
  static IEnumerable<ToolStripItem> Items(ToolStripItemCollection items){foreach(ToolStripItem i in items){yield return i;var d=i as ToolStripDropDownItem;if(d!=null)foreach(var c in Items(d.DropDownItems))yield return c;}}
  static IEnumerable<Control> All(Control root){foreach(Control c in root.Controls){yield return c;foreach(var d in All(c))yield return d;}}
  public static int Run(string folder){Directory.CreateDirectory(folder);var old=AppSettings.Current;var messages=new List<string>();var oldSink=UiMessage.TestSink;
   try{AppSettings.Current=new AppSettings{AutoSave=false};UiMessage.TestSink=m=>messages.Add(m);
    Check(ReleaseSupport.Version==typeof(MainForm).Assembly.GetName().Version.ToString(3),"release matches assembly");
    // Редуктор с центральным выходом: ни одна деталь не выходит за плоскость выходного фланца (z=0 сустава), длина габарита записана в сустав.
    var doc=new RobotDocument{Name="t"};var j=doc.Add(null);j.Mode=RobotJointMode.Вращение_Z;j.EndZ=150;j.OffsetZ=100;var p=Robot1Design.Reducer(-1,30,60);RobotReducerKit.ApplyParameters(j,p);var r=Engine.Calculate(Engine.Clone(p));r.Model=CadBuilder.Build(r);var env=RobotReducerKit.Envelope(r,p.Kind);
    Check(Math.Abs(j.GearboxLength-env[1])<1e-6&&env[1]>40,"gearbox length follows the reducer ("+Engine.F(env[1])+" mm)");Check(j.GearboxDiameter>=env[0]-1e-6,"gearbox diameter covers the reducer");Check(!r.Model.Parts.Where(q=>!q.Id.Contains("MOTOR_REFERENCE")).Any(q=>{var a=new CadAssembly();a.Parts.Add(q);var b=a.Bounds();return Math.Sqrt(Math.Max(b[0]*b[0],b[1]*b[1])+Math.Max(b[2]*b[2],b[3]*b[3]))>env[0]/2*Math.Sqrt(2)+1e-6;}),"envelope radius bounds every reducer part");
    // 7.0.2: маленький редуктор в связанном корпусе не должен делать сустав невалидным (D >= мотор+12, D >= подшипник+12).
    var micro=new RobotDocument{Name="m"};var mj=micro.Add(null);mj.Mode=RobotJointMode.Вращение_Y;mj.EndX=100;mj.OffsetZ=100;mj.BodyGenerator=new ProceduralBodySettings{Enabled=true,Connected=true};RobotReducerKit.ApplyParameters(mj,Robot1Design.Reducer(-2,20,42));Check(mj.GearboxDiameter>=mj.MotorFrame+12-1e-6&&mj.GearboxDiameter>=mj.BearingOuter+12-1e-6,"micro reducer keeps a valid gearbox size ("+Engine.F(mj.GearboxDiameter)+" mm)");Check(!micro.Validate().Any(e=>e.Contains("размеры корпуса")),"micro reducer joint validates: "+string.Join("|",micro.Validate().Take(2)));
    var build=RobotCad.Build(doc);Check(build.Model.Errors.Count==0,"robot with reducer builds: "+string.Join("|",build.Model.Errors.Take(2)));
    var axis=RobotMath.Frame(j.Axis);var inverse=axis;inverse.Invert();double maxZ=double.MinValue;foreach(var e in build.Entries.Values.Where(e=>e.Id.Contains("_transmission_"))){var a=new CadAssembly();var part=e.Part;var saved=part.Placement;part.Placement=e.NativeBasePlacement*e.Local*inverse;a.Parts.Add(part);maxZ=Math.Max(maxZ,a.Bounds()[5]);part.Placement=saved;}Check(maxZ<=1e-6,"no reducer part crosses the output plane (max z "+Engine.F(maxZ)+")");
    // Проверка диапазона: при нехватке момента сообщение не говорит «проходит».
    var heavy=new RobotDocument{Name="h"};var a1=heavy.Add(null);a1.Mode=RobotJointMode.Вращение_Y;a1.EndX=400;a1.OffsetZ=100;a1.Minimum=-90;a1.Maximum=90;a1.Payload=5;a1.Reduction=5;var hb=RobotCad.Build(heavy);var range=RobotSolver.CheckRange(hb,32);var hl=range.Joints[0];Check(!hl.Enough&&!hl.Message.Contains("Проходит"),"range check reports insufficient torque in the message ("+hl.Message+")");
    // «Просмотр»: детали одного подшипника — одна группа.
    var rb=RobotCad.Build(RobotDocument.DefaultReference());var bearingParts=rb.Entries.Values.Where(e=>e.Part.BearingSource!=null||e.Id.Contains("_BALL")).ToList();Check(bearingParts.Count>0,"reference robot has detailed bearings");var groups=bearingParts.GroupBy(RobotDesignerForm.InspectGroup).ToList();Check(groups.All(g=>g.Key.StartsWith("bearing:")),"bearing parts are grouped");Check(groups.Count<bearingParts.Count/5,"each bearing moves as one unit ("+groups.Count+" groups for "+bearingParts.Count+" parts)");
    var motors=rb.Entries.Values.Where(e=>e.Category=="Мотор").GroupBy(RobotDesignerForm.InspectGroup).ToList();Check(motors.All(g=>g.Key.StartsWith("motor:")),"motor parts move with their motor");
    // Меню проекта: только РОБОТ1 и «Новый с нуля».
    string empty=Path.Combine(folder,"empty.robot.json");File.WriteAllText(empty,new RobotDocument{Name="Пусто"}.Serialize(),Encoding.UTF8);
    using(var robot=new RobotDesignerForm(empty)){var strips=All(robot).OfType<ToolStrip>().ToList();var texts=strips.SelectMany(s=>Items(s.Items)).Select(i=>i.Text).ToList();Check(texts.Contains("РОБОТ1 · NEMA 17 · трубчатый · вылет 520 мм"),"РОБОТ1 stays in the project menu");foreach(var gone in new[]{"По твоему дизайну · новая компоновка…","Архивная компоновка 6.6…","Кассетный корпус · другой вариант","Процедурный пример · NEMA 17 / 180 мм","Варианты корпусов…","Трубчатый корпус → всем"})Check(!texts.Contains(gone),"removed from menus: "+gone);}
    Check(messages.Count==0,"no error messages: "+string.Join(" | ",messages.Take(3)));
    lines.Add((failures==0?"PASS ":"FAIL ")+lines.Count+" assertions");File.WriteAllLines(Path.Combine(folder,"ui701-results.txt"),lines);return failures==0?0:1;}
   catch(Exception ex){lines.Add("ERROR "+ex);File.WriteAllLines(Path.Combine(folder,"ui701-results.txt"),lines);return 1;}
   finally{AppSettings.Current=old;UiMessage.TestSink=oldSink;}}
 }
}
