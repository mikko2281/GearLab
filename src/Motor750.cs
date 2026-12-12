using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
namespace GearLab {
 public partial class MainForm {
  readonly CheckBox axial750=new CheckBox{Text="Упорный подшипник выхода",Width=280,Height=30};
  readonly ComboBox module750=new EditorComboBox{Width=280,DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName="Вариант планетарной передачи"};
  void SyncMotor750(){
   preset.SelectedIndex=p.MotorPreset==0?0:Drive710.Is23(p)||p.MotorPreset==4?2:p.MotorFrame>0?1:0;
   axial750.Visible=Drive710.Allowed(p);axial750.Checked=Drive710.Extra(p)>0;
   module750.Visible=p.Kind==3&&p.CycloidLayout==0;
   module750.SelectedIndex=Modular730.Is(p)?(p.Teeth==15?1:2):0;
  }
  void Legacy750(int index){
   if(!ReadControls()){bool was=updating;updating=true;SyncMotor750();updating=was;return;}
   kindState[p.Kind]=Engine.Clone(p);
   if(p.Kind==0)layoutState[p.CycloidLayout]=Engine.Clone(p);
   Engine.SetPreset(p,index);Apply(p,index>0);
   if(p.Kind==0)layoutState[p.CycloidLayout]=Engine.Clone(p);
   if(index>=5&&canvas.View<5)ShowFullModel();
  }
  void MotorControls750(){
   preset=new EditorComboBox{Width=280,DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName="Мотор"};
   preset.Items.AddRange(new[]{"Пользовательские размеры","NEMA 17 · базовый","NEMA 23 · 57BYGH76"});
   preset.SelectedIndex=1;controls.Controls.Add(preset);
   module750.Items.AddRange(new[]{"Обычная планетарная","Модуль 4× · 15/15/45","Модуль 4× · 18/18/54"});
   controls.Controls.Add(module750);controls.Controls.Add(axial750);
   preset.SelectedIndexChanged+=(s,e)=>{
    if(updating)return;int index=preset.SelectedIndex;
    if(!ReadControls()){bool was=updating;updating=true;SyncMotor750();updating=was;return;}
    var old=Engine.Clone(p);
    if(index==0){p.MotorPreset=0;p.ModularMotor741=false;Apply(p,false);return;}
    if(index==2)Engine.SetPreset(p,6);
    else if(p.CycloidLayout==1){
     if(p.Kind==3)MicroPlanetPreset.Configure(p);else if(p.Kind==4)MicroPtkPreset.Configure(p);else MicroPreset.Configure(p);
     p.Ratio=old.Ratio;p.PlanetStages=old.PlanetStages;p.RatioTolerance=old.RatioTolerance;
    }else Engine.SetPreset(p,2);
    if(Drive710.Allowed(p)&&old.AxialWidth>0){
     p.AxialWidth=old.AxialWidth;p.AxialD=old.AxialD;p.AxialOuter=old.AxialOuter;
     p.Overall=Math.Max(p.Overall,p.AxialOuter+2);
    }
    p.AxialForce=old.AxialForce;if(old.ThrustMu>0||old.AxialWidth>0)p.ThrustMu=old.ThrustMu;
    Apply(p,true);if(canvas.View<5)ShowFullModel();
   };
   axial750.CheckedChanged+=(s,e)=>{
    if(updating||!Drive710.Allowed(p))return;
    bool enabled=axial750.Checked;
    if(!ReadControls()){bool was=updating;updating=true;SyncMotor750();updating=was;return;}
    var q=Engine.Clone(p);
    if(enabled){
     double d=Math.Ceiling(q.ModelCaseOuter+1);
     if(q.AxialD<d||q.AxialOuter<=q.AxialD+2){
      q.AxialD=Drive710.Is23(q)?Math.Max(60,d):d;
      q.AxialOuter=q.AxialD+(Drive710.Is23(q)?25:18);
     }
     q.AxialWidth=Drive710.Is23(q)?17:10;q.Overall=Math.Max(q.Overall,q.AxialOuter+2);
    }else q.AxialWidth=0;
    if(q.Overall>MicroSize.Max||!Engine.FitOverall(q)){
     RefreshFields();dialogs.Info(this,"Опора не помещается. Проверьте диаметры в окне «Подшипники».","Упорная опора");return;
    }
    Apply(q,true);
   };
   module750.SelectedIndexChanged+=(s,e)=>{
    if(updating||p.Kind!=3||p.CycloidLayout!=0)return;
    int i=module750.SelectedIndex;bool n23=Drive710.Is23(p);
    if(!ReadControls()){bool was=updating;updating=true;SyncMotor750();updating=was;return;}
    var next=Engine.Starter(3);if(i>0)Engine.SetPreset(next,i+7);
    if(n23)Engine.SetPreset(next,6);
    Apply(next,true);if(canvas.View<5)ShowFullModel();
   };
  }
 }
}
