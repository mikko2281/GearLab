using System;using System.Linq;using System.Drawing;using System.Collections.Generic;using System.Windows.Forms;
namespace GearLab {
 public partial class MainForm {
  readonly Dictionary<Label,List<Control>> parameterGroups=new Dictionary<Label,List<Control>>();
  void InitializeParameterGroups(){
   var original=controls.Controls.Cast<Control>().ToArray();var groups=Enumerable.Range(0,8).Select(i=>new List<Control>()).ToArray();
   foreach(Control c in original){string key=boxes.FirstOrDefault(kv=>ReferenceEquals(kv.Value,c)).Key;int group=0;
    if(key!=null)group=ParameterGroup(key);
    else if(c==modelSettings||c==integratedRing||c==universalBase)group=4;
    else if(c==axial750||c==bearings||c==bearingPreset)group=3;
    else if(c==dual)group=1;
    else if(c==exportScope)group=7;
    else if(c is Label&&I18n.Raw(c)=="Состав экспорта STEP / SVG / DXF / CSV")group=7;
    else if(c is Label&&I18n.Raw(c)=="ПАРАМЕТРЫ ПЕРЕДАЧИ"){c.Visible=false;continue;}
    groups[group].Add(c);
   }
   string[] names={"Компоновка и габарит","Зацепление и рабочие детали","Валы и выход","Подшипники и опоры","Корпус и крепёж","Мотор и адаптер","Скорость и нагрузки","Экспорт деталей"};
   controls.SuspendLayout();try{int index=0;for(int g=0;g<groups.Length;g++){var heading=EngineeringUi.Heading(names[g]);heading.AutoSize=false;heading.Height=32;heading.Margin=new Padding(0,g==0?0:16,0,4);heading.AccessibleRole=AccessibleRole.Grouping;controls.Controls.Add(heading);controls.Controls.SetChildIndex(heading,index++);parameterGroups.Add(heading,groups[g]);foreach(var c in groups[g])controls.Controls.SetChildIndex(c,index++);}}finally{controls.ResumeLayout();}
  }
  static int ParameterGroup(string key){
   if(new[]{"Ratio","RatioTolerance","Overall","FixedMember","MicroHeight"}.Contains(key))return 0;
   if(new[]{"Shaft","OutputShaft","OutputPins","OutputPin","OutputRadius","IntermediateShaft","ShaftFlat","ShaftClearance","MicroFrontExtension","MicroJournal"}.Contains(key))return 2;
   if(new[]{"SeatAllowance","Bore","BearingInner","BearingWidth","BallCount","ModelInputBearingD","ModelInputBearingB","ModelCaseInner","ModelCaseOuter","ModelCaseBearingB"}.Contains(key))return 3;
   if(key.StartsWith("Motor")||key=="MicroAdapterHeight")return 5;
   if(new[]{"AxialForce","ThrustMu","InputRpm","SecondInputRpm","InputTorque","Efficiency","LoadTorque","AllowableBendingMPa","ServiceFactor"}.Contains(key))return 6;
   if(key.StartsWith("Model")||new[]{"Wall","Web","MicroCaseBolt","RingBridge","RingTeethStyle","WaveWall","WaveBearingWall"}.Contains(key))return 4;
   return 1;
  }
  void RefreshParameterGroups(){foreach(var pair in parameterGroups)pair.Key.Visible=pair.Value.Any(c=>{var row=c as ReducerParameterRow;if(row!=null){var key=boxes.First(kv=>ReferenceEquals(kv.Value,row)).Key;return VisibleField(key);}return c.Visible;});}
  void ShowInputIssue(string key){var row=boxes[key] as ReducerParameterRow;if(row==null)return;var n=numbers[key];decimal value;row.SetIssue(n.TryRead(out value)?"":"Введите число "+n.Minimum+"…"+n.Maximum+"; знаков после запятой — не более "+n.DecimalPlaces+".");}
  void ShowGeometryIssues(){controls.SuspendLayout();try{foreach(var pair in boxes){var row=pair.Value as ReducerParameterRow;if(row==null)continue;List<string> messages;row.SetIssue(result.BadFields.Contains(pair.Key)?result.FieldErrors.TryGetValue(pair.Key,out messages)?string.Join("\n",messages.Distinct()):"Проверьте размер: подробности во вкладке «Проверки и допущения».":"",true);}}finally{controls.ResumeLayout();}}
 }
}
