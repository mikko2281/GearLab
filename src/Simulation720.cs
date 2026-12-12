using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
namespace GearLab {
 internal sealed class Simulation720:Form {
  readonly CadAssembly model;
  Plate760 plate760;
  readonly Button prepare760=Btn("Пластина и инструменты");
  readonly List<CadPart> parts;
  readonly ComboBox height=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Dock=DockStyle.Fill};
  readonly ComboBox choice=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Dock=DockStyle.Fill,DropDownWidth=600};
  readonly CheckBox supports=new CheckBox{Text="Поддержки",AutoSize=true,Anchor=AnchorStyles.Left};
  readonly Button slice=Btn("Нарезать пластину"),save=Btn("Экспорт G-кода…"),play=Btn("▶ Пуск"),top=Btn("Вид сверху");
  readonly TrackBar layer=new TrackBar{Dock=DockStyle.Fill,TickStyle=TickStyle.None,Minimum=0};
  readonly TrackBar move=new TrackBar{Dock=DockStyle.Fill,TickStyle=TickStyle.None,Minimum=0};
  readonly Label status=TextLabel(""),position=TextLabel(""),detail=TextLabel(""),warning=TextLabel("");
  readonly ListBox risks=new ListBox{Dock=DockStyle.Fill,IntegralHeight=false,BorderStyle=BorderStyle.None};
  readonly Toolpath720 view=new Toolpath720();
  readonly ComboBox speed=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=75};
  readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer{Interval=33};
  readonly List<int> jumps=new List<int>();
  readonly string dir=Path.Combine(Path.GetTempPath(),"GearLab-"+Guid.NewGuid().ToString("N"));
  CancellationTokenSource cancel;bool closing,changing;double budget;
  static Button Btn(string s){return new Button{Text=s,AutoSize=true,Height=32,MinimumSize=new Size(85,32),FlatStyle=FlatStyle.Flat,BackColor=Color.White,ForeColor=Color.FromArgb(31,59,72)};}
  static Label TextLabel(string s){return new Label{Text=s,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true,ForeColor=Color.FromArgb(37,54,71)};}
  static TableLayoutPanel Grid(params float[] rows){
   var t=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=rows.Length,Margin=Padding.Empty};
   foreach(float n in rows)t.RowStyles.Add(new RowStyle(n<0?SizeType.Percent:SizeType.Absolute,n<0?100:n));return t;
  }
  internal Simulation720(CadAssembly m,string selected){
   model=m;parts=m.Parts.Where(q=>PrintExport.Candidate(q)&&q.PrintWith==null).ToList();
   Text="Эмуляция печати  ·  GearLab 7.7.0";Font=new Font("Segoe UI",9.5f);StartPosition=FormStartPosition.CenterParent;
   MinimumSize=new Size(900,610);Size=new Size(1160,790);BackColor=Color.FromArgb(241,245,248);
   var screen=Screen.FromPoint(Cursor.Position).WorkingArea;Size=new Size(Math.Min(Width,screen.Width),Math.Min(Height,screen.Height));
   var grid=Grid(42,36,-1,38,38,44);slice.BackColor=Color.FromArgb(0,113,86);slice.ForeColor=Color.White;slice.FlatAppearance.BorderSize=0;
   grid.Padding=new Padding(12);Controls.Add(grid);
   var bar=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=5,RowCount=1};
   bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));foreach(int n in new[]{156,115,166,177})bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,n));
   height.DropDownWidth=195;height.Items.AddRange(new[]{"0,08 мм · точный","0,12 мм · тонкий","0,16 мм · оптимум","0,20 мм · стандарт","0,24 мм · эскиз","0,28 мм · быстрый"});height.SelectedIndex=3;
   bar.Controls.Add(choice);bar.Controls.Add(height);bar.Controls.Add(supports);bar.Controls.Add(slice);bar.Controls.Add(save);grid.Controls.Add(bar,0,0);
   var toolbar=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty};
   toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,205));toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
   prepare760.Margin=Padding.Empty;prepare760.Dock=DockStyle.Fill;toolbar.Controls.Add(prepare760);toolbar.Controls.Add(status);grid.Controls.Add(toolbar,0,1);
   prepare760.Click+=(s,e)=>{
    if(cancel!=null)return;Pause();
    try{using(var edit=new Board760(model,parts,choice.SelectedIndex,plate760)){
     if(edit.ShowDialog(this)==DialogResult.OK){plate760=edit.Job;supports.Checked=plate760.Supports||supports.Checked;Clear();}
    }}catch(Exception ex){MessageBox.Show(this,ex.Message,"Пластина");}
   };
   var mid=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1};mid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));mid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,292));grid.Controls.Add(mid,0,2);mid.Controls.Add(view);
   var side=Grid(30,71,-1,72,94);side.Padding=new Padding(9,0,0,0);mid.Controls.Add(side);
   var title=TextLabel("Проверить по слоям");title.Font=new Font(Font,FontStyle.Bold);side.Controls.Add(title,0,0);side.Controls.Add(warning,0,1);
   warning.ForeColor=Color.FromArgb(151,64,12);side.Controls.Add(risks,0,2);side.Controls.Add(detail,0,3);
   var legend=new FlowLayoutPanel{Dock=DockStyle.Fill};
   foreach(int i in new[]{0,1,2,3,4,5,6,7})legend.Controls.Add(new Label{AutoSize=true,Text=Slice720.Kinds[i],BackColor=Slice720.Colors[i],ForeColor=Color.FromArgb(12,24,40),Padding=new Padding(3,2,3,2),Margin=new Padding(2)});
   side.Controls.Add(legend,0,4);
   var lbar=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1};lbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,350));lbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));lbar.Controls.Add(position);lbar.Controls.Add(layer);grid.Controls.Add(lbar,0,3);
   var mbar=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1};mbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,350));mbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));mbar.Controls.Add(TextLabel("Ход печати текущего слоя"));mbar.Controls.Add(move);grid.Controls.Add(mbar,0,4);
   var actions=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false};grid.Controls.Add(actions,0,5);
   var full=Btn("Вся деталь");full.Click+=(s,e)=>{if(view.Data!=null){Pause();view.TopView=false;top.Text="Вид сверху";view.Fit();Seek(layer.Maximum,int.MaxValue);}};
   var restart=Btn("С начала");var fit=Btn("Вписать");var close=Btn("Закрыть");
   speed.Items.AddRange(new[]{"1×","5×","20×","100×","500×"});speed.SelectedIndex=2;
   actions.Controls.AddRange(new Control[]{play,restart,speed,full,top,fit,close});
   foreach(var part in parts)choice.Items.Add(part.Label+"  ·  "+part.Id);
   var hit=m.Parts.FirstOrDefault(x=>x.Id==selected);
   int idx=parts.FindIndex(x=>x.Id==(hit==null?selected:hit.PrintWith??hit.Id));
   if(parts.Count>0)choice.SelectedIndex=string.IsNullOrEmpty(selected)?0:idx;
   if(idx>=0)Shown+=async(s,e)=>{if(Opacity>0&&cancel==null&&view.Data==null)await Generate();};
   height.SelectedIndexChanged+=(s,e)=>Clear();choice.SelectedIndexChanged+=(s,e)=>{plate760=null;Clear();};supports.CheckedChanged+=(s,e)=>Clear();
   slice.Click+=async(s,e)=>{if(cancel!=null){cancel.Cancel();return;}if(choice.SelectedIndex>=0||plate760!=null)await Generate();};
   save.Click+=(s,e)=>SaveCode();close.Click+=(s,e)=>Close();
   play.Click+=(s,e)=>{if(timer.Enabled)Pause();else Start();};
   restart.Click+=(s,e)=>{if(view.Data!=null){Pause();Seek(0,0);}};
   top.Click+=(s,e)=>{view.TopView=!view.TopView;top.Text=view.TopView?"Объёмный вид":"Вид сверху";view.Fit();};fit.Click+=(s,e)=>view.Fit();
   layer.ValueChanged+=(s,e)=>{if(!changing&&view.Data!=null){Pause();Seek(layer.Value,int.MaxValue);}};
   move.ValueChanged+=(s,e)=>{if(!changing&&view.Data!=null){Pause();Seek(layer.Value,move.Value);}};
   risks.SelectedIndexChanged+=(s,e)=>{if(risks.SelectedIndex>=0&&view.Data!=null){Pause();view.TopView=true;top.Text="Объёмный вид";view.Fit();Seek(jumps[risks.SelectedIndex],int.MaxValue);}};
   view.OnOrbit=()=>top.Text="Вид сверху";timer.Tick+=(s,e)=>TickPrint();
   FormClosing+=(s,e)=>{if(cancel!=null){closing=true;cancel.Cancel();e.Cancel=true;}else Pause();};
   Clear();
  }
  string Profile {get{return "GearLab  ·  PETG  ·  сопло 0,4 мм  ·  слой "+height.Text.Split(' ')[0]+" мм  ·  траектории без запуска и нагрева";}}
  void Clear(){
   Pause();view.Data=null;view.Fit();risks.Items.Clear();jumps.Clear();status.Text=Profile;
   position.Text="Слой —";detail.Text="Цвета показывают тип линии. Выберите слой из списка для просмотра сверху.";
   warning.Text="Мосты и нависания определяются по срезам. Перед печатью нужен профиль запуска принтера.";
   save.Enabled=play.Enabled=layer.Enabled=move.Enabled=false;slice.Enabled=choice.SelectedIndex>=0||plate760!=null;
   if(plate760!=null)status.Text="Пластина "+(plate760.Current+1)+" · "+plate760.Items.Count(x=>x.Plate==plate760.Current)+" объектов · "+Profile;else if(choice.SelectedIndex<0)status.Text="Выбранный компонент не печатается. Выберите деталь из списка.";
   if(parts.Count==0&&plate760==null)status.Text="Нет печатных деталей в этой сборке.";
  }
  internal async Task Generate(){
   Clear();int profile=height.SelectedIndex;prepare760.Enabled=height.Enabled=choice.Enabled=supports.Enabled=false;cancel=new CancellationTokenSource();slice.Text="Отменить";
   var part=choice.SelectedIndex<0?null:parts[choice.SelectedIndex];bool use=supports.Checked;var token=cancel.Token;
   status.Text="GearLab нарезает пластину локально…";
   try{
    var data=await Task.Run(()=>(plate760??Plate760.Single(model,part)).Slice(Path.Combine(dir,Guid.NewGuid().ToString("N")),use,profile,token));
    token.ThrowIfCancellationRequested();ShowData(data);
   }catch(OperationCanceledException){status.Text="Нарезка отменена.";}
   catch(Exception ex){status.Text="Не удалось подготовить G-код.";warning.Text=ex.Message;MessageBox.Show(this,ex.Message,"Эмуляция печати");}
   finally{cancel.Dispose();cancel=null;prepare760.Enabled=height.Enabled=choice.Enabled=supports.Enabled=true;slice.Text="Нарезать пластину";if(closing)Close();}
  }
  internal void ShowData(Slice720 data){
   view.Data=data;view.Fit();layer.Maximum=data.Layers.Count-1;save.Enabled=play.Enabled=layer.Enabled=move.Enabled=true;
   status.Text=(plate760==null?"":"Пластина "+(plate760.Current+1)+" · ")+Profile+"    |    "+data.Time+"    ·    "+data.Weight+" г";
   risks.BeginUpdate();for(int i=0;i<data.Layers.Count;i++){
    var lengths=data.Layers[i].Length;
    var tags=new List<string>();if(lengths[5]>0)tags.Add("без опоры");if(lengths[4]>0)tags.Add("нависание");if(lengths[3]>0)tags.Add("мост");
    if(tags.Count>0){jumps.Add(i);risks.Items.Add((i+1)+"   "+string.Join(" · ",tags));}
   }risks.EndUpdate();
   warning.Text=!string.IsNullOrWhiteSpace(data.Warning)?data.Warning:
    (jumps.Count==0?"Слайсер не отметил мостов и нависаний.":"Слоёв для проверки — "+jumps.Count+". Нажмите строку, чтобы увидеть участок сверху.");
   Seek(0,0);Start();
  }
  void Seek(int index,int count){
   changing=true;var l=view.Data.Layers[index];count=Math.Min(count,l.Lines.Count);
   view.Layer=layer.Value=index;move.Maximum=l.Lines.Count;view.Count=move.Value=count;
   position.Text="Слой "+(index+1)+" / "+view.Data.Layers.Count+"    ·    Z "+l.Z.ToString("0.00")+" мм    ·    толщина "+view.Data.HeightAt(index).ToString("0.00")+" мм";
   detail.Text="Длина линий на слое, мм\nМосты "+l.Length[3].ToString("0.0")+"  ·  нависания "+l.Length[4].ToString("0.0")+"\nБез опоры "+l.Length[5].ToString("0.0")+"  ·  поддержки "+l.Length[2].ToString("0.0");
   changing=false;view.Invalidate();
  }
  void Pause(){timer.Stop();play.Text="▶ Пуск";}
  void Start(){if(view.Data==null)return;if(layer.Value==layer.Maximum&&move.Value==move.Maximum)Seek(0,0);budget=0;play.Text="Пауза";timer.Start();}
  void TickPrint(){
   int i=view.Layer,n=view.Count;var data=view.Data;
   budget+=.033*new[]{1,5,20,100,500}[speed.SelectedIndex];
   while(i<data.Layers.Count){
    var lines=data.Layers[i].Lines;
    if(n==lines.Count){if(i==data.Layers.Count-1){Pause();break;}i++;n=0;continue;}
    if(budget<lines[n].Seconds)break;budget-=lines[n++].Seconds;
   }
   Seek(i,n);
  }
  internal void Verify720(Slice720 data,string folder){
   ShowInTaskbar=false;Opacity=0;Show();Application.DoEvents();ShowData(data);Pause();
   if(risks.Items.Count==0||!save.Enabled)throw new Exception("missing diagnostics");
   Seek(data.Layers.Count/2,int.MaxValue);Application.DoEvents();
   using(var b=new Bitmap(Width,Height)){DrawToBitmap(b,new Rectangle(0,0,Width,Height));b.Save(Path.Combine(folder,"view.png"));}
   risks.SelectedIndex=0;Application.DoEvents();
   if(!view.TopView||view.Layer!=jumps[0]||!parts[choice.SelectedIndex].Id.EndsWith("MICRO_FIXED_BASE"))throw new Exception("jump");
   using(var b=new Bitmap(Width,Height)){DrawToBitmap(b,new Rectangle(0,0,Width,Height));b.Save(Path.Combine(folder,"risk.png"));}
   view.Orbit(65,-175);Seek(layer.Maximum,int.MaxValue);Application.DoEvents();
   if(view.TopView)throw new Exception("orbit");
   using(var b=new Bitmap(Width,Height)){DrawToBitmap(b,new Rectangle(0,0,Width,Height));b.Save(Path.Combine(folder,"orbit.png"));}
   height.SelectedIndex=0;if(save.Enabled||view.Data!=null)throw new Exception("stale height");
   ShowData(data);Pause();supports.Checked=!supports.Checked;if(save.Enabled||view.Data!=null)throw new Exception("stale G-code");Close();
  }
  void SaveCode(){
   if(view.Data==null)return;Pause();
   if(MessageBox.Show(this,"Это траектории G-кода с относительной экструзией. Нет парковки, калибровки, прогрева и завершения для вашего принтера. Не запускайте этот файл напрямую. Сохранить для проверки?","Экспорт траекторий",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)!=DialogResult.Yes)return;
   using(var dlg=new SaveFileDialog{Filter="G-код (*.gcode)|*.gcode",FileName="GearLab_TOOLPATH_"+System.Text.RegularExpressions.Regex.Replace(plate760!=null?"plate"+(plate760.Current+1):parts[choice.SelectedIndex].Id,@"[^A-Za-z0-9_-]","_")+(supports.Checked?"_supports":"")+".gcode",DefaultExt="gcode",OverwritePrompt=true}){
    if(dlg.ShowDialog(this)!=DialogResult.OK)return;
    try{string tmp=Path.Combine(Path.GetDirectoryName(dlg.FileName),".gearlab-"+Guid.NewGuid().ToString("N")+".tmp");
    try{File.Copy(view.Data.FileName,tmp);if(File.Exists(dlg.FileName))File.Replace(tmp,dlg.FileName,null);else File.Move(tmp,dlg.FileName);}
    finally{if(File.Exists(tmp))File.Delete(tmp);}status.Text="Сохранено "+dlg.FileName;}
    catch(Exception ex){MessageBox.Show(this,ex.Message,"Не удалось сохранить G-код");}
   }
  }
  protected override void Dispose(bool disposing){
   if(disposing){timer.Dispose();if(cancel==null&&Directory.Exists(dir))try{Directory.Delete(dir,true);}catch(IOException){}catch(UnauthorizedAccessException){}}
   base.Dispose(disposing);
  }
 }
 public partial class MainForm {
  void Simulate720(){
   if(printExportBusy||waveExportBusy||!ReadControls())return;
   string selected=canvas.Viewer.Scene.SelectedId;Recalculate();
   if(!result.Valid||result.Model==null||!result.Model.Valid){dialogs.Info(this,"Исправьте ошибки сборки перед нарезкой.","Печать");return;}
   bool playing=canvas.ShowMotion;canvas.ShowMotion=false;
   try{using(var f=new Simulation720(result.Model,selected))f.ShowDialog(this);}finally{canvas.ShowMotion=playing;}
  }
 }
}
