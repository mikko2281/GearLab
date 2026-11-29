using System;using System.Linq;using System.Drawing;using System.Drawing.Drawing2D;using System.Windows.Forms;

namespace GearLab {

 // 7.0.20: «Изменить размеры» на чертеже сверху. Вокруг редуктора — круг габарита с четырьмя ручками; тянешь ручку или сам круг —
 // меняется «Габарит рабочего узла», автоподбор перестраивает редуктор под новый диаметр. Пока тянешь, масштаб чертежа заморожен.
 public partial class Canvas {
  public bool ResizeMode{get{return resizeMode;}set{if(resizeMode==value)return;resizeMode=value;if(!value)EndResize(true);Invalidate();}}
  bool resizeMode,resizeFrozen,resizing;float frozenScale,lastScale,originX,originY;double frozenMx,frozenMy,lastMx,lastMy,dragDiameter,startDiameter;
  public const float Handle=7,Grab=9;public const double MinDiameter=10,MaxDiameter=2000;
  // Живое изменение (тянем) и окончательное (отпустили).
  public event Action<double> OverallChanging,OverallChanged;
  readonly Timer resizeTick=new Timer{Interval=180};double pendingDiameter=-1;

  void RememberTransform(float scale,double mx,double my,float ox,float oy){lastScale=scale;lastMx=mx;lastMy=my;originX=ox;originY=oy;}
  internal float ScreenScale{get{return lastScale;}}internal PointF Origin{get{return new PointF(originX,originY);}}

  // Можно ли менять габарит мышью: Micro-компоновки и ПТК Micro имеют корпус под фланец NEMA 17 (42 мм).
  public static bool Resizable(Parameters p){return p!=null;}/* 7.0.21: Micro тоже — квадрат от 42 мм */
  bool Square{get{var q=Owner??(Result==null?null:Result.P);return MicroSize.Is(q);}}
  double MinSize{get{return Square?MicroSize.Base:MinDiameter;}}double MaxSize{get{return Square?MicroSize.Max:MaxDiameter;}}
  public double CurrentDiameter{get{var r=Result;if(r==null)return 0;var p=r.P;if(MultiCycloid.Is(p))return p.Overall;if(MicroSize.Is(Owner??p))return MicroSize.Size(Owner??p);double d=Owner!=null&&Owner.Overall>0?Owner.Overall:p.Overall;return d>0?d:Math.Max(r.Width,r.Height);}}
  // Параметры, которые редактирует пользователь (у многоступенчатого результата P — первая ступень).
  public Parameters Owner;
  public double ShownDiameter{get{return resizing?dragDiameter:CurrentDiameter;}}
  bool Active{get{return resizeMode&&View<3&&Result!=null&&lastScale>0;}}
  bool Editable{get{return Owner!=null?Resizable(Owner):Result!=null&&Resizable(Result.P);}}

  internal double DiameterAt(Point pt){double dx=pt.X-originX,dy=pt.Y-originY;return 2*(Square?Math.Max(Math.Abs(dx),Math.Abs(dy)):Math.Sqrt(dx*dx+dy*dy))/Math.Max(1e-6,lastScale);}
  internal bool OnRing(Point pt){if(!Active||!Editable)return false;double rScreen=ShownDiameter/2*lastScale,dx=pt.X-originX,dy=pt.Y-originY,d=Square?Math.Max(Math.Abs(dx),Math.Abs(dy)):Math.Sqrt(dx*dx+dy*dy);return Math.Abs(d-rScreen)<=Grab;}
  internal PointF[] Handles(){float r=(float)(ShownDiameter/2*lastScale);return new[]{new PointF(originX+r,originY),new PointF(originX,originY-r),new PointF(originX-r,originY),new PointF(originX,originY+r)};}

  internal bool BeginResize(Point pt){if(!OnRing(pt))return false;resizing=true;resizeFrozen=true;frozenScale=lastScale;frozenMx=lastMx;frozenMy=lastMy;startDiameter=dragDiameter=CurrentDiameter;Capture=true;return true;}
  internal void DragResize(Point pt){if(!resizing)return;double d=Math.Round(DiameterAt(pt)*2)/2;dragDiameter=Math.Max(MinSize,Math.Min(MaxSize,d));pendingDiameter=dragDiameter;if(!resizeTick.Enabled)resizeTick.Start();Invalidate();}
  internal void EndResize(bool cancel){if(!resizing){resizeFrozen=false;return;}resizing=false;Capture=false;resizeTick.Stop();pendingDiameter=-1;double d=cancel?startDiameter:dragDiameter;resizeFrozen=false;if(!cancel&&Math.Abs(d-startDiameter)>1e-9&&OverallChanged!=null)OverallChanged(d);else if(cancel&&OverallChanged!=null&&Math.Abs(d-CurrentDiameter)>1e-9)OverallChanged(d);Invalidate();}
  internal bool Resizing{get{return resizing;}}internal double DragDiameter{get{return dragDiameter;}}

  protected override void OnMouseDown(MouseEventArgs e){if(e.Button==MouseButtons.Left&&BeginResize(e.Location))return;base.OnMouseDown(e);}
  protected override void OnMouseMove(MouseEventArgs e){if(resizing){DragResize(e.Location);return;}if(Active)Cursor=OnRing(e.Location)?Cursors.SizeAll:Cursors.Default;base.OnMouseMove(e);}
  protected override void OnMouseUp(MouseEventArgs e){if(resizing){EndResize(false);return;}base.OnMouseUp(e);}
  protected override bool ProcessCmdKey(ref Message msg,Keys keyData){if(keyData==Keys.Escape&&resizing){EndResize(true);return true;}return base.ProcessCmdKey(ref msg,keyData);}

  void InitResize(){resizeTick.Tick+=(s,e)=>{resizeTick.Stop();if(pendingDiameter>0&&resizing&&OverallChanging!=null)OverallChanging(pendingDiameter);};Disposed+=(s,e)=>resizeTick.Dispose();}

  void DrawResizeOverlay(Graphics g){if(!resizeMode||View>=3||Result==null)return;g.ResetTransform();g.SmoothingMode=SmoothingMode.AntiAlias;
   using(var f=new Font("Segoe UI",9.5f,FontStyle.Bold))using(var small=new Font("Segoe UI",8.5f)){

    if(lastScale<=0)return;float r=(float)(ShownDiameter/2*lastScale);var accent=Color.FromArgb(37,128,224);
    Action<Pen,float> shape=(pen,rr)=>{if(Square)g.DrawRectangle(pen,originX-rr,originY-rr,2*rr,2*rr);else g.DrawEllipse(pen,originX-rr,originY-rr,2*rr,2*rr);};
    using(var halo=new Pen(Color.FromArgb(70,accent),10))shape(halo,r);
    using(var pen=new Pen(accent,2){DashStyle=DashStyle.Dash})shape(pen,r);
    if(resizing&&Math.Abs(startDiameter-dragDiameter)>1e-9){float r0=(float)(startDiameter/2*lastScale);using(var pen=new Pen(Color.FromArgb(150,120,130,145),1){DashStyle=DashStyle.Dot})shape(pen,r0);}
    using(var fill=new SolidBrush(Color.White))using(var edge=new Pen(accent,2))foreach(var h in Handles()){g.FillEllipse(fill,h.X-Handle,h.Y-Handle,2*Handle,2*Handle);g.DrawEllipse(edge,h.X-Handle,h.Y-Handle,2*Handle,2*Handle);}
    using(var dim=new Pen(accent,1.2f){EndCap=LineCap.ArrowAnchor,StartCap=LineCap.ArrowAnchor})g.DrawLine(dim,originX-r+Handle+2,originY,originX+r-Handle-2,originY);
    string label=(Square?"□ ":"Ø ")+Engine.F(ShownDiameter)+" мм";var size=g.MeasureString(label,f);/* подпись у правой ручки, не выходит за край окна */float lx=Math.Max(8,Math.Min(Width-size.Width-14,originX+r*.71f+10)),ly=Math.Max(74,Math.Min(Height-size.Height-30,originY-r*.71f-size.Height-4));using(var b=new SolidBrush(Color.FromArgb(230,accent)))g.FillRectangle(b,lx-6,ly-2,size.Width+12,size.Height+4);g.DrawString(label,f,Brushes.White,lx,ly);
    string hint=resizing?(Result.Valid?"Отпустите — редуктор подстроится под "+(Square?"квадрат ":"Ø ")+Engine.F(dragDiameter)+" мм. Esc — отмена.":"В "+(Square?"квадрат ":"Ø ")+Engine.F(dragDiameter)+" мм редуктор не помещается — тяните больше или отпустите и смотрите ошибки."):(Square?"Тяните синий квадрат или ручки — сторона корпуса от 42 мм (фланец NEMA 17); опора и детали подбираются автоматически.":"Тяните синий круг или ручки — меняется габарит, редуктор подбирается автоматически.");
    using(var b=new SolidBrush(Color.FromArgb(225,24,34,48)))g.FillRectangle(b,16,40,Math.Min(Width-32,560),26);g.DrawString(I18n.T(hint),small,Brushes.White,22,45);}}
 }
}
