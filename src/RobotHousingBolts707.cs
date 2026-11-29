using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Windows.Media.Media3D;

namespace GearLab {

 // 7.0.7: размер крепежа корпуса выбирается для всего робота (M2…M5). Меняются отверстия и винты корпуса,
 // стяжки и гайки редукторов, фланцы основания и инструмента. Крепление мотора не меняется: у NEMA 17 резьба только M3.
 public static partial class RobotCad {
  public static readonly double[] HousingBoltSizes={2,2.5,3,4,5};
  public static double HousingHole(double bolt){return bolt+.4;}
  public static string BoltName(double bolt){return "M"+Engine.F(bolt);}

  public static void ApplyHousingBolt(RobotDocument doc,double bolt){
   if(!HousingBoltSizes.Contains(bolt))throw new Exception("Крепёж корпуса: допустимы M2, M2,5, M3, M4, M5.");
   // 7.0.10: средние болты редукторов меняются вместе с корпусом, только если для них не задан свой размер.
   if(doc.ReducerBolt<=0)SetReducerBolts(doc,bolt);doc.HousingBolt=bolt;foreach(var j in doc.Ordered())j.BoltDiameter=bolt;
  }
  // 7.0.10: свой размер средних болтов (стяжек) редукторов; 0 — как крепёж корпуса. Винты мотора не меняются.
  public static void ApplyReducerBolt(RobotDocument doc,double bolt){
   if(bolt!=0&&!Fasteners.Standard(bolt))throw new Exception("Средние болты редукторов: стандартный размер "+Fasteners.List()+".");
   SetReducerBolts(doc,bolt>0?bolt:doc.HousingBolt);doc.ReducerBolt=bolt;
  }
  // Проверяет все редукторы с новым размером и только затем применяет (иначе ничего не меняется).
  static void SetReducerBolts(RobotDocument doc,double bolt){
   var errors=new List<string>();var ready=new List<KeyValuePair<RobotJoint,Parameters>>();
   foreach(var j in doc.Ordered()){if(j.ReducerSettings==null||j.ReducerSettings.Kind>=5||j.TrainSettings!=null)continue;var p=Engine.Clone(j.ReducerSettings);p.ModelBolt=bolt;
    try{if(p.AutoFit&&p.Kind==0&&p.CycloidLayout==1&&!Engine.FitOverall(p))throw new Exception("автоподбор не нашёл размеры");if(!MicroPreset.FitTieBolt(p))throw new Exception("гайки и втулки не помещаются между центральной и крупной опорой");var check=Engine.Calculate(Engine.Clone(p));check.Model=CadBuilder.Build(check);if(!check.Valid||!check.Model.Valid)throw new Exception(string.Join("; ",check.Errors.Concat(check.Model.Errors).Take(2)));ready.Add(new KeyValuePair<RobotJoint,Parameters>(j,p));}
    catch(Exception ex){errors.Add(j.Name+": редуктор не принимает "+BoltName(bolt)+MaxBolt(j.ReducerSettings,bolt)+" — "+ex.GetBaseException().Message);}}
   if(errors.Count>0)throw new Exception(string.Join("\n",errors.Take(6)));
   foreach(var pair in ready){RobotReducerKit.ApplyParameters(pair.Key,pair.Value);if(Math.Abs(pair.Key.ReducerSettings.ModelBolt-bolt)>1e-9)throw new Exception(pair.Key.Name+": размер "+BoltName(bolt)+" не принят");}
  }

  // Наибольший стандартный размер меньше запрошенного, который принимает этот редуктор.
  static string MaxBolt(Parameters original,double bolt){foreach(double d in Fasteners.Sizes.Where(x=>x<bolt).OrderByDescending(x=>x)){var p=Engine.Clone(original);p.ModelBolt=d;try{if(!MicroPreset.FitTieBolt(p))continue;var r=Engine.Calculate(p);r.Model=CadBuilder.Build(r);if(r.Valid&&r.Model.Valid)return " (максимум "+BoltName(d)+")";}catch{}}return "";}

  // Винт корпуса: стержень + головка, ось винта вдоль z локальной системы.
  static void HousingScrew(RobotBuild b,RobotJoint j,string key,Matrix3D local,double x,double y,double seat,double length,double bolt,bool input,string label){
   var shaft=Round(label,bolt,length,0,seat-length);shaft.X=x;shaft.Y=y;Add(b,j,key,shaft,local,input,"Крепёж",false,7850);
   var head=Round("Головка винта "+BoltName(bolt),bolt*1.8,bolt*.7,0,seat);head.X=x;head.Y=y;Add(b,j,key+"_head",head,local,input,"Крепёж",false,7850);}
 }

 public sealed partial class RobotDesignerForm {
  ToolStripDropDownButton housingBoltButton;
  void InitializeHousingBolts(ToolStrip top){
   housingBoltButton=new ToolStripDropDownButton("Крепёж корпуса"){Padding=new Padding(6),ToolTipText="Размер винтов корпуса и, отдельно, средних болтов редукторов. Винты мотора остаются M3."};
   housingBoltButton.DropDownItems.Add(new ToolStripLabel("Корпус"){Font=new Font("Segoe UI Semibold",9)});
   foreach(double size in RobotCad.HousingBoltSizes){double d=size;var item=new ToolStripMenuItem(RobotCad.BoltName(d)){Tag="h"};item.Click+=(s,e)=>SetHousingBolt(d);housingBoltButton.DropDownItems.Add(item);}
   housingBoltButton.DropDownItems.Add(new ToolStripSeparator());
   // 7.0.10: средние болты (стяжки) редукторов — отдельно.
   var middle=new ToolStripMenuItem("Средние болты редукторов"){ToolTipText="Болты через центральные втулки редуктора и их гайки. Винты мотора не меняются."};
   var same=new ToolStripMenuItem("Как корпус"){Tag=0.0};same.Click+=(s,e)=>SetReducerBolt(0);middle.DropDownItems.Add(same);
   foreach(double size in Fasteners.Sizes){double d=size;var item=new ToolStripMenuItem(Fasteners.Name(d)){Tag=d};item.Click+=(s,e)=>SetReducerBolt(d);middle.DropDownItems.Add(item);}
   middle.DropDownOpening+=(s,e)=>{foreach(ToolStripMenuItem item in middle.DropDownItems)item.Checked=Math.Abs((double)item.Tag-Document.ReducerBolt)<1e-9;};
   housingBoltButton.DropDownItems.Add(middle);
   housingBoltButton.DropDownOpening+=(s,e)=>{foreach(var item in housingBoltButton.DropDownItems.OfType<ToolStripMenuItem>().Where(i=>"h".Equals(i.Tag)))item.Checked=item.Text==RobotCad.BoltName(Document.HousingBolt);};
   top.Items.Add(housingBoltButton);
  }
  internal bool SetReducerBolt(double bolt){Stop();return Mutate(()=>RobotCad.ApplyReducerBolt(Document,bolt));}
  internal bool SetHousingBolt(double bolt){Stop();bool ok=Mutate(()=>RobotCad.ApplyHousingBolt(Document,bolt));return ok;}
 }
}
