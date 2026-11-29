using System;using System.Linq;using System.Drawing;using System.Collections.Generic;using System.Windows.Forms;

namespace GearLab {

 // 7.0.23: окно «Подшипники»: для каждого места — покупной подшипник из каталога (ГОСТ/ISO) или свой размер d×D×B.
 // «Подобрать по ГОСТ» ставит покупные подшипники под текущий габарит. «Применить» — модель подстраивается под подшипники.
 public sealed class BearingDialog:Form {
  public readonly Parameters Work;public readonly List<string> Log=new List<string>();
  readonly List<Row> rows=new List<Row>();readonly Label status=new Label{Dock=DockStyle.Bottom,Height=64,Padding=new Padding(10,6,10,6),Font=new Font("Segoe UI",9)};
  sealed class Row{public BearingSlot Slot;public ComboBox Box;public NumericUpDown[] N=new NumericUpDown[3];public Label Info;bool sync;
   public double[] Value{get{return N.Select(x=>(double)x.Value).ToArray();}}
   public void Show(double[] v){sync=true;try{for(int i=0;i<3;i++)N[i].Value=Math.Max(N[i].Minimum,Math.Min(N[i].Maximum,(decimal)v[i]));var s=BearingCatalog.Find(v[0],v[1],v[2]);Box.SelectedIndex=s==null?0:BearingCatalog.All.IndexOf(s)+1;Info.Text=BearingCatalog.Describe(v);Info.ForeColor=s==null?Color.Firebrick:s.Gost!=null?Color.SeaGreen:Color.DarkGoldenrod;}finally{sync=false;}}
   public bool Syncing{get{return sync;}}}

  public BearingDialog(Parameters p){Work=Engine.Clone(p);Text="Подшипники редуктора";Font=new Font("Segoe UI",9);Size=new Size(760,520);MinimumSize=new Size(640,360);StartPosition=FormStartPosition.CenterParent;
   var list=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true,Padding=new Padding(10)};
   var slots=BearingCatalog.Slots(Work);if(slots.Count==0)list.Controls.Add(new Label{Text="Для этой компоновки места подшипников пока не настраиваются здесь.",AutoSize=true});
   foreach(var slot in slots){var row=new Row{Slot=slot};var box=new GroupBox{Text=slot.Title+" — "+slot.Where+(slot.Count>1?" ("+slot.Count+" шт.)":""),Width=700,Height=118};
    row.Box=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Left=12,Top=24,Width=420,AccessibleName="Подшипник: "+slot.Title};row.Box.Items.Add("Свой размер (ввести d×D×B)");foreach(var s in BearingCatalog.All)row.Box.Items.Add(s.Title);box.Controls.Add(row.Box);
    string[] caps={"d, мм","D, мм","B, мм"};for(int i=0;i<3;i++){box.Controls.Add(new Label{Text=caps[i],Left=446+i*84,Top=6,Width=70});var n=new NumericUpDown{Left=446+i*84,Top=24,Width=76,DecimalPlaces=2,Increment=.5m,Minimum=1,Maximum=200,AccessibleName=slot.Title+" "+caps[i]};row.N[i]=n;box.Controls.Add(n);}
    row.Info=new Label{Left=12,Top=58,Width=670,Height=44};box.Controls.Add(row.Info);
    row.Box.SelectedIndexChanged+=(a,b)=>{if(row.Syncing||row.Box.SelectedIndex<=0)return;var s=BearingCatalog.All[row.Box.SelectedIndex-1];row.Show(new[]{s.d,s.D,s.B});};
    foreach(var n in row.N)n.ValueChanged+=(a,b)=>{if(!row.Syncing)row.Show(row.Value);};
    row.Show(slot.Get(Work));rows.Add(row);list.Controls.Add(box);}
   var buttons=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=44,FlowDirection=FlowDirection.RightToLeft,Padding=new Padding(6)};
   var ok=new Button{Text="Применить",Width=120,Height=30};ok.Click+=(a,b)=>{if(ApplyRows())DialogResult=DialogResult.OK;};var cancel=new Button{Text="Отмена",Width=100,Height=30,DialogResult=DialogResult.Cancel};var pick=new Button{Text="Подобрать по ГОСТ",Width=160,Height=30};pick.Click+=(a,b)=>PickGost();
   buttons.Controls.Add(ok);buttons.Controls.Add(cancel);buttons.Controls.Add(pick);Controls.Add(list);Controls.Add(status);Controls.Add(buttons);CancelButton=cancel;
   status.Text="Подшипники не меняются при изменении размера. «Подобрать по ГОСТ» ставит покупные подшипники под текущий габарит; можно выбрать из каталога или ввести свой размер — после «Применить» редуктор подстроится.";}

  internal int Count{get{return rows.Count;}}
  internal void Set(string key,double d,double D,double B){var row=rows.First(r=>r.Slot.Key==key);row.Show(new[]{d,D,B});}
  internal double[] Get(string key){return rows.First(r=>r.Slot.Key==key).Value;}
  internal string InfoText(string key){return rows.First(r=>r.Slot.Key==key).Info.Text;}
  internal void PickGost(){Cursor=Cursors.WaitCursor;try{foreach(var r in rows)r.Slot.Set(Work,r.Value);Log.Clear();Log.AddRange(BearingCatalog.Pick(Work));foreach(var r in rows)r.Show(r.Slot.Get(Work));status.Text=string.Join("\n",Log);}finally{Cursor=Cursors.Default;}}
  internal bool ApplyRows(){foreach(var r in rows){var v=r.Value;if(v[0]>=v[1]-.5||v[2]<=0){status.Text=r.Slot.Title+": наружный диаметр должен быть больше внутреннего.";return false;}r.Slot.Set(Work,v);}
   Cursor=Cursors.WaitCursor;try{string msg=BearingCatalog.Apply(Work);if(msg!=null&&msg.StartsWith("С этими")){status.Text=msg;return false;}Log.Add(msg??"Редуктор перестроен под выбранные подшипники, габарит прежний.");return true;}finally{Cursor=Cursors.Default;}}
 }
}
