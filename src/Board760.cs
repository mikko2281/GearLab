using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;
namespace GearLab {
 internal sealed partial class Board760:Form {
  internal Plate760 Job;
  sealed class Surface:Panel{public Surface(){DoubleBuffered=true;Dock=DockStyle.Fill;BackColor=Color.FromArgb(22,32,42);}}
  readonly Surface bed=new Surface();
  readonly ListBox items=new ListBox{Width=240,Height=90,IntegralHeight=false,BorderStyle=BorderStyle.FixedSingle};
  readonly ComboBox plate=List(),source=List(),mode=List(),seam=List();
  readonly Label status=new Label{AutoSize=true,Padding=new Padding(8,9,0,0),ForeColor=Color.FromArgb(33,64,78)};
  readonly FlowLayoutPanel side=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true,Padding=new Padding(8)};
  readonly Dictionary<string,NumericUpDown> numbers=new Dictionary<string,NumericUpDown>();
  readonly CheckBox variable=new CheckBox{Text="Переменная высота слоя",Width=230};
  readonly Stack<Plate760> undo=new Stack<Plate760>();
  int paintMode;bool syncing,drag,measure;float zoom,ox,oy;
  PointF? start,end;PointF delta;
  Body760 Active{get{return items.SelectedItem as Body760;}}
  IEnumerable<Body760> Here{get{return Job.Items.Where(x=>x.Plate==Job.Current);}}
  static ComboBox List(){return new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=240,DropDownWidth=400};}
  static Button Btn(string label,Action act){
   var b=new Button{AutoSize=true,Height=31,Text=label,FlatStyle=FlatStyle.Flat,BackColor=Color.White,ForeColor=Color.FromArgb(32,60,73),Padding=new Padding(5,0,5,0)};
   b.FlatAppearance.BorderColor=Color.FromArgb(194,207,214);b.Click+=(s,e)=>act();return b;
  }
  void Head(string text){side.Controls.Add(new Label{Text=text,AutoSize=true,Font=new Font(Font,FontStyle.Bold),Margin=new Padding(3,10,0,4)});}
  void Field(string name,string title,decimal min,decimal max,decimal step=1){
   var row=new Panel{Width=239,Height=26,Margin=new Padding(3,1,0,1)};
   var n=new NumericUpDown{Minimum=min,Maximum=max,Increment=step,DecimalPlaces=step<1?2:0,Left=128,Width=110,AccessibleName=title};
   numbers.Add(name,n);row.Controls.Add(n);row.Controls.Add(new Label{Text=title,Top=3,Width=125});side.Controls.Add(row);
   n.Enter+=(s,e)=>{if(!syncing)Remember();};n.ValueChanged+=(s,e)=>UpdateValues();
  }
  double N(string name){return (double)numbers[name].Value;}
  void Set(string name,double d){var n=numbers[name];n.Value=Math.Max(n.Minimum,Math.Min(n.Maximum,(decimal)d));}
  void Remember(){if(undo.Count<80)undo.Push(Job.Clone());}
  void UpdateValues(){
   if(syncing)return;
   Job.Walls=(int)N("walls");Job.Infill=(int)N("fill");Job.Seam=seam.SelectedIndex;Job.Variable=variable.Checked;
   Job.From=N("from");Job.To=N("to");Job.Fine=N("fine");
   var p=Active;if(p==null)return;
   p.X=N("x");p.Y=N("y");p.Z=N("z");p.Mode=mode.SelectedIndex;
   bool changed=p.RX!=N("rx")||p.RY!=N("ry")||p.RZ!=N("rz")||p.Scale!=N("scale");
   p.RX=N("rx");p.RY=N("ry");p.RZ=N("rz");
   if(p.Type=="mesh"){
    p.Scale=N("scale");if(changed){p.Bounds();syncing=true;Set("w",p.W);Set("h",p.H);Set("d",p.Depth);syncing=false;}
   }else{
    p.W=N("w");p.H=N("h");p.Depth=N("d");
   }
   p.CutLow=N("low");p.CutHigh=N("high");
   if(p.Mode==4)Job.Supports=true;
   bed.Invalidate();
  }
  void SelectBody(){
   syncing=true;var p=Active;
   foreach(string key in new[]{"x","y","z","rx","ry","rz","scale","w","h","d","low","high"})numbers[key].Enabled=p!=null;
   mode.Enabled=p!=null;
   if(p!=null){
    Set("x",p.X);Set("y",p.Y);Set("z",p.Z);Set("rx",p.RX);Set("ry",p.RY);Set("rz",p.RZ);Set("scale",p.Scale);
    Set("low",p.CutLow);Set("high",p.CutHigh);Set("w",p.W);Set("h",p.H);Set("d",p.Depth);mode.SelectedIndex=p.Mode;
    foreach(var key in new[]{"rx","ry","scale"})numbers[key].Enabled=p.Type=="mesh";
    foreach(var key in new[]{"w","h","d"})numbers[key].Enabled=p.Type!="mesh";
   }
   syncing=false;bed.Invalidate();
  }
  void RefreshList(Body760 focus=null){
   syncing=true;plate.Items.Clear();for(int i=0;i<Job.Count;i++)plate.Items.Add("Пластина "+(i+1));plate.SelectedIndex=Job.Current;
   items.Items.Clear();foreach(var p in Here)items.Items.Add(p);
   if(items.Items.Count>0)items.SelectedIndex=Math.Max(0,focus==null?0:items.Items.IndexOf(focus));
   Set("walls",Job.Walls);Set("fill",Job.Infill);Set("from",Job.From);Set("to",Job.To);Set("fine",Job.Fine);
   seam.SelectedIndex=Job.Seam;variable.Checked=Job.Variable;SelectBody();
  }
  void Tool(FlowLayoutPanel row,string name,Action act,bool selected=false){
   row.Controls.Add(Btn(name,()=>{
    if(selected&&Active==null){status.Text="Выберите объект на пластине.";return;}
    try{Remember();measure=false;paintMode=0;start=end=null;act();bed.Invalidate();}
    catch(Exception ex){if(undo.Count>0)Job=undo.Pop();RefreshList();MessageBox.Show(this,ex.Message,name);}
   }));
  }
  internal Board760(CadAssembly model,List<CadPart> parts,int index,Plate760 job){
   Font=new Font("Segoe UI",9);Text="GearLab   /   Подготовка пластины";Size=new Size(1170,830);MinimumSize=new Size(940,640);StartPosition=FormStartPosition.CenterParent;
   ScreenFit.Apply(this);BackColor=Color.FromArgb(240,245,248);Job=job==null?new Plate760():job.Clone();
   if(job==null&&index>=0)Job.Items.Add(Body760.From(model,parts[index]));
   var grid=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=3,Padding=new Padding(9)};
   grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,285));
   grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));grid.RowStyles.Add(new RowStyle(SizeType.Percent,100));grid.RowStyles.Add(new RowStyle(SizeType.Absolute,46));Controls.Add(grid);
   var row=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,WrapContents=true};grid.Controls.Add(row,0,0);grid.SetColumnSpan(row,2);ScreenFit.WrapToWidth(row,grid);
   grid.Controls.Add(bed,0,1);grid.Controls.Add(side,1,1);
   var bottom=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft};grid.Controls.Add(bottom,0,2);grid.SetColumnSpan(bottom,2);
   var done=Btn("Применить пластину",()=>{
    if(!Here.Any(p=>p.Mode==0||p.Mode==6)){status.Text="Добавьте печатную деталь.";return;}
    if(Job.Variable&&Job.From>=Job.To){status.Text="Конец интервала должен быть выше начала.";return;}
    DialogResult=DialogResult.OK;Close();
   });done.BackColor=Color.FromArgb(0,111,85);done.ForeColor=Color.White;
   bottom.Controls.Add(done);bottom.Controls.Add(Btn("Отмена",()=>Close()));bottom.Controls.Add(status);
   Head("Пластина  ·  256 × 256 мм");side.Controls.Add(plate);plate.SelectedIndexChanged+=(s,e)=>{if(!syncing&&plate.SelectedIndex>=0){Job.Current=plate.SelectedIndex;RefreshList();}};
   foreach(var p in parts)source.Items.Add(p.Label);
   if(parts.Count>0)source.SelectedIndex=Math.Max(0,index);side.Controls.Add(source);
   side.Controls.Add(Btn("＋ Добавить из сборки",()=>{try{if(source.SelectedIndex<0)return;Remember();Add(Body760.From(model,parts[source.SelectedIndex]));}catch(Exception ex){MessageBox.Show(this,ex.Message);}}));
   Head("Объекты  ·  порядок операций");side.Controls.Add(items);items.SelectedIndexChanged+=(s,e)=>{if(!syncing)SelectBody();};
   mode.Items.AddRange(new[]{"Отдельная деталь","Вычесть из предыдущих","Пересечение с предыдущими","Запретить поддержки","Добавить поддержки","Выделить контур цветом","Объединить с предыдущими"});side.Controls.Add(mode);
   Head("Положение и поворот");
   Field("x","Центр X, мм",-256,512,.1m);Field("y","Центр Y, мм",-256,512,.1m);Field("z","Низ Z, мм",0,256,.1m);
   Field("rx","X, °",-360,360,.1m);Field("ry","Y, °",-360,360,.1m);Field("rz","Z, °",-360,360,.1m);Field("scale","Масштаб, %",1,2000,.5m);
   Head("Размеры и срез");
   Field("w","Ширина, мм",.01m,10000,.1m);Field("h","Глубина, мм",.01m,10000,.1m);Field("d","Высота, мм",.01m,10000,.1m);
   Field("low","От Z, мм",0,256,.1m);Field("high","До Z (0 = всё)",0,256,.1m);
   Head("Траектории");Field("walls","Периметры",1,8);Field("fill","Заполнение, %",0,100);
   seam.Items.AddRange(new[]{"Шов сзади","Шов спереди","Шов слева","Шов справа"});side.Controls.Add(seam);
   side.Controls.Add(variable);Field("from","От слоя Z, мм",0,256,.1m);Field("to","До слоя Z, мм",0,256,.1m);Field("fine","Высота, мм",.08m,.28m,.01m);
   mode.SelectedIndexChanged+=(s,e)=>UpdateValues();seam.SelectedIndexChanged+=(s,e)=>UpdateValues();variable.CheckedChanged+=(s,e)=>UpdateValues();
   Tool(row,"＋ STL / SVG",Import);Tool(row,"＋ Пластина",()=>{Job.Current=Job.Count++;RefreshList();});
   Tool(row,"Разместить",Arrange);Tool(row,"Автоповорот",Auto,true);Tool(row,"На грань",Face,true);
   Tool(row,"Центр",()=>{Active.X=Active.Y=128;Active.Z=0;SelectBody();},true);
   Tool(row,"Копия",()=>Add(Active.Clone()),true);Tool(row,"Разрезать",Cut,true);
   Tool(row,"Разделить тела",Split,true);Tool(row,"Текст",TextBody);
   Tool(row,"Область",()=>Add(new Body760{Name="Область",Type="box",W=16,H=16,Depth=10,Mode=3}));
   Tool(row,"Поддержки ＋",()=>PaintMode(4));Tool(row,"Поддержки −",()=>PaintMode(3));Tool(row,"Цвет контура",()=>PaintMode(5));
   Tool(row,"Измерить",()=>{measure=true;status.Text="Нажмите две точки на виде сверху.";});
   Tool(row,"На следующую",()=>{if(Job.Count==1)Job.Count++;Active.Plate=(Job.Current+1)%Job.Count;RefreshList();},true);
   Tool(row,"Удалить",()=>{Job.Items.Remove(Active);RefreshList();},true);
   row.Controls.Add(Btn("↶ Отменить",()=>{if(undo.Count>0){Job=undo.Pop();RefreshList();}}));
   bed.Paint+=PaintBed;bed.MouseDown+=Down;bed.MouseMove+=MoveBody;bed.MouseUp+=(s,e)=>drag=false;
   bed.Resize+=(s,e)=>bed.Invalidate();RefreshList();
  }
  void Add(Body760 p){p.Plate=Job.Current;Job.Items.Add(p);RefreshList(p);status.Text="Перетащите объект или нажмите «Разместить».";}
  void Arrange(){
   double left=4,bottom=30,max=0;
   foreach(var p in Here.Where(x=>x.Mode==0)){
    if(left+p.W>252){left=4;bottom+=max+4;max=0;}
    if(bottom+p.H>252||left+p.W>252)throw new Exception("Недостаточно места. Перенесите часть объектов на другую пластину.");
    p.X=left+p.W/2;p.Y=bottom+p.H/2;left+=p.W+4;max=Math.Max(max,p.H);
   }
   SelectBody();
  }
  void Auto(){
   var p=Active;if(p.Type!="mesh")return;
   double best=double.MaxValue,rx=0,ry=0;
   foreach(var a in new[]{0,90,180,270})foreach(var b in new[]{0,90}){
    p.RX=a;p.RY=b;p.Bounds();if(p.Depth<best){best=p.Depth;rx=a;ry=b;}
   }
   p.RX=rx;p.RY=ry;p.Z=p.CutLow=p.CutHigh=0;p.Bounds();SelectBody();status.Text="Выбрана минимальная высота по главным осям.";
  }
  void Face(){
   var p=Active;if(p.Type!="mesh")return;
   double best=0;var n=new System.Windows.Media.Media3D.Vector3D();
   for(int i=96;i<p.Stl.Length;i+=50){
    Func<int,System.Windows.Media.Media3D.Point3D> pt=k=>new System.Windows.Media.Media3D.Point3D(BitConverter.ToSingle(p.Stl,i+12*k),BitConverter.ToSingle(p.Stl,i+12*k+4),BitConverter.ToSingle(p.Stl,i+12*k+8));
    var v=System.Windows.Media.Media3D.Vector3D.CrossProduct(pt(1)-pt(0),pt(2)-pt(0));
    if(v.LengthSquared>best){best=v.LengthSquared;n=v;}
   }
   if(best==0)throw new Exception("Нет граней.");
   p.RX=Math.Atan2(-n.Y,-n.Z)*180/Math.PI;p.RY=Math.Atan2(n.X,Math.Sqrt(n.Y*n.Y+n.Z*n.Z))*180/Math.PI;
   p.Z=p.CutLow=p.CutHigh=0;p.Bounds();SelectBody();status.Text="Самый большой треугольник уложен на стол.";
  }
  void Cut(){
   var p=Active;double endZ=p.CutHigh>0?p.CutHigh:p.Depth;
   double at=(p.CutLow+endZ)/2;
   using(var dlg=new Form{Text="Горизонтальный разрез, мм",Size=new Size(330,140),StartPosition=FormStartPosition.CenterParent}){
    var z=new NumericUpDown{Left=15,Top=15,Width=145,DecimalPlaces=2,Minimum=(decimal)p.CutLow,Maximum=(decimal)endZ,Value=(decimal)at};
    var apply=Btn("Разрезать",()=>dlg.DialogResult=DialogResult.OK);apply.Location=new Point(174,12);dlg.Controls.Add(z);dlg.Controls.Add(apply);
    if(dlg.ShowDialog(this)!=DialogResult.OK)return;at=(double)z.Value;
   }
   if(at<=p.CutLow||at>=endZ)throw new Exception("Нужен срез внутри детали.");
   var other=p.Clone();other.CutLow=at;p.CutHigh=at;other.Name+=" · верх";p.Name+=" · низ";Add(other);Arrange();
  }
  void Split(){
   var p=Active;if(p.Type!="mesh")throw new Exception("Выберите STL.");
   int n=(p.Stl.Length-84)/50;
   var parent=Enumerable.Range(0,n).ToArray();
   Func<int,int> root=k=>{while(k!=parent[k]){parent[k]=parent[parent[k]];k=parent[k];}return k;};
   var map=new Dictionary<System.Windows.Media.Media3D.Point3D,int>();
   for(int i=0;i<n;i++)for(int j=0;j<3;j++){
    int off=96+50*i+12*j;
    var pt=new System.Windows.Media.Media3D.Point3D(BitConverter.ToSingle(p.Stl,off),BitConverter.ToSingle(p.Stl,off+4),BitConverter.ToSingle(p.Stl,off+8));
    int prev;if(map.TryGetValue(pt,out prev))parent[root(i)]=root(prev);else map.Add(pt,i);
   }
   var groups=Enumerable.Range(0,n).GroupBy(root).ToList();
   if(groups.Count<2||groups.Count>80)throw new Exception("Число связанных оболочек "+groups.Count+". Поддерживается от 2 до 80.");
   Job.Items.Remove(p);int serial=0;
   foreach(var group in groups){
    var b=p.Clone();b.Name+=" · "+(++serial);b.CutLow=b.CutHigh=0;
    using(var m=new MemoryStream()){m.Write(p.Stl,0,80);m.Write(BitConverter.GetBytes(group.Count()),0,4);foreach(int t in group)m.Write(p.Stl,84+t*50,50);b.Stl=m.ToArray();}
    b.Bounds();Job.Items.Add(b);
   }
   RefreshList();Arrange();
  }
  void Import(){
   using(var d=new OpenFileDialog{Filter="STL (двоичный), SVG|*.stl;*.svg",Multiselect=true}){
    if(d.ShowDialog(this)!=DialogResult.OK)return;
    foreach(var path in d.FileNames){
     bool svg=Path.GetExtension(path).ToLowerInvariant()==".svg";
     if(new FileInfo(path).Length>(svg?1500000:120000000))throw new Exception("Файл слишком большой.");
     var b=new Body760{Name=Path.GetFileName(path),Stl=File.ReadAllBytes(path),Type=svg?"svg":"mesh",W=32,H=32,Depth=1};b.Bounds();Add(b);
    }
   }
  }
  void TextBody(){
   using(var dlg=new Form{Text="Рельефный текст",Size=new Size(400,150),StartPosition=FormStartPosition.CenterParent}){
    var entry=new TextBox{Text="GearLab",Left=15,Top=15,Width=350,MaxLength=90};
    var ok=Btn("Добавить",()=>dlg.DialogResult=DialogResult.OK);ok.Location=new Point(15,50);
    dlg.Controls.Add(entry);dlg.Controls.Add(ok);dlg.AcceptButton=ok;
    if(dlg.ShowDialog(this)!=DialogResult.OK||string.IsNullOrWhiteSpace(entry.Text))return;
    using(var path=new GraphicsPath()){
     path.AddString(entry.Text,FontFamily.GenericSansSerif,(int)FontStyle.Bold,60,Point.Empty,StringFormat.GenericDefault);path.Flatten();
     var rect=path.GetBounds();var paths=new List<double[][]>();var pts=new List<double[]>();
     var v=path.PathPoints;var t=path.PathTypes;
     for(int i=0;i<v.Length;i++){pts.Add(new[]{(double)v[i].X,-v[i].Y});if((t[i]&128)!=0){pts.Add(pts[0]);paths.Add(pts.ToArray());pts.Clear();}}
     Add(new Body760{Type="text",Name=entry.Text,Paths=paths.ToArray(),W=Math.Min(190,10*rect.Width/rect.Height),H=10,Depth=1});
    }
   }
  }
  PointF Coord(Point pt){return new PointF((pt.X-ox)/zoom,256-(pt.Y-oy)/zoom);}
  PointF ScreenPt(double x,double y){return new PointF(ox+zoom*(float)x,oy+zoom*(256-(float)y));}
  RectangleF Box(Body760 b){var p=ScreenPt(b.X-b.W/2,b.Y+b.H/2);return new RectangleF(p.X,p.Y,(float)b.W*zoom,(float)b.H*zoom);}
  void PaintMode(int m){paintMode=m;status.Text="Выберите два угла области на столе. Высота меняется справа.";}
  void Down(object sender,MouseEventArgs e){
   if(zoom<=0)return;var pt=Coord(e.Location);
   if(paintMode>0){
    if(!start.HasValue){start=pt;bed.Invalidate();return;}
    var a=start.Value;start=null;
    if(Math.Abs(a.X-pt.X)<.1||Math.Abs(a.Y-pt.Y)<.1)return;
    var obj=new Body760{Type="box",X=(a.X+pt.X)/2,Y=(a.Y+pt.Y)/2,W=Math.Abs(a.X-pt.X),H=Math.Abs(a.Y-pt.Y),
      Mode=paintMode,Depth=Here.Select(o=>o.Depth+o.Z).DefaultIfEmpty(1).Max(),Name=mode.Items[paintMode].ToString()};
    if(paintMode==4)Job.Supports=true;
    paintMode=0;Add(obj);status.Text="Область добавлена. Проверьте результат по слоям.";return;
   }
   if(measure){
    if(!start.HasValue)start=pt;else{end=pt;measure=false;status.Text="По XY   "+Math.Sqrt(Math.Pow(pt.X-start.Value.X,2)+Math.Pow(pt.Y-start.Value.Y,2)).ToString("0.00")+" мм";}
    bed.Invalidate();return;
   }
   var b=Here.Reverse().FirstOrDefault(o=>Box(o).Contains(e.Location));if(b==null)return;
   items.SelectedItem=b;Remember();drag=true;delta=new PointF(pt.X-(float)b.X,pt.Y-(float)b.Y);
  }
  void MoveBody(object sender,MouseEventArgs e){
   if(!drag||Active==null||e.Button!=MouseButtons.Left)return;
   var pt=Coord(e.Location);Active.X=Math.Round(Math.Max(0,Math.Min(256,pt.X-delta.X)),2);Active.Y=Math.Round(Math.Max(0,Math.Min(256,pt.Y-delta.Y)),2);SelectBody();
  }
  void PaintBed(object sender,PaintEventArgs e){
   var g=e.Graphics;zoom=Math.Max(.1f,Math.Min(bed.Width-60,bed.Height-72)/256f);ox=(bed.Width-256*zoom)/2;oy=(bed.Height-256*zoom)/2;
   g.SmoothingMode=SmoothingMode.AntiAlias;
   using(var brush=new SolidBrush(Color.FromArgb(34,49,63)))g.FillRectangle(brush,ox,oy,256*zoom,256*zoom);
   using(var grid=new Pen(Color.FromArgb(56,77,92)))for(int i=0;i<=256;i+=10){g.DrawLine(grid,ScreenPt(i,0),ScreenPt(i,256));g.DrawLine(grid,ScreenPt(0,i),ScreenPt(256,i));}
   g.DrawRectangle(Pens.SlateGray,ox,oy,256*zoom,256*zoom);g.FillRectangle(Brushes.IndianRed,ox,oy+227*zoom,19*zoom,29*zoom);
   int index=0;
   foreach(var b in Here){
    var rect=Box(b);Color c=new[]{Color.MediumTurquoise,Color.Salmon,Color.CornflowerBlue,Color.Orange,Color.Plum,Color.Gold,Color.LightGreen}[b.Mode];
    using(var tint=new SolidBrush(Color.FromArgb(100,c)))g.FillRectangle(tint,rect);
    if(b.Type=="mesh"&&b.Stl!=null){
     var saved=g.Save();g.TranslateTransform(rect.Left+rect.Width/2,rect.Top+rect.Height/2);
     g.ScaleTransform(zoom,-zoom);
     if(b.Projection!=null)using(var fill=new SolidBrush(c)){
      g.SmoothingMode=SmoothingMode.None;
      foreach(var tri in b.Projection)g.FillPolygon(fill,tri);
     }
     g.Restore(saved);
    }
    using(var pen=new Pen(b==Active?Color.White:c,b==Active?2:1))g.DrawRectangle(pen,rect.X,rect.Y,rect.Width,rect.Height);
    g.DrawString((++index)+" · "+b.W.ToString("0.#")+" × "+b.H.ToString("0.#")+" мм",Font,Brushes.White,rect.Left,rect.Top-19);
   }
   if(start.HasValue){var p=ScreenPt(start.Value.X,start.Value.Y);g.FillEllipse(Brushes.Yellow,p.X-3,p.Y-3,6,6);if(end.HasValue)g.DrawLine(Pens.Yellow,p,ScreenPt(end.Value.X,end.Value.Y));}
   g.DrawString("Вид сверху    /    сетка 10 мм    /    габариты объектов",Font,Brushes.LightSteelBlue,12,8);
   g.DrawString("ЛКМ — перемещение    ·    красная область исключена    ·    итоговые контуры после нарезки",Font,Brushes.LightSteelBlue,12,bed.Height-25);
  }
 }
}
