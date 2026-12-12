using System;using System.IO;using System.Linq;using System.Drawing;using System.Windows.Forms;
namespace GearLab {
 public static partial class Ui7020Tests {
  static partial void UiPart(string folder){using(var form=new MainForm(new TestDialogs()))form.Ui7020Drive(folder,Check);}
 }
 public partial class MainForm {
  internal void Ui7020Drive(string folder,Action<bool,string> check){Opacity=0;ShowInTaskbar=false;Width=1400;Height=900;Show();animation.Stop();var start=Engine.Starter(0);Engine.SetPreset(start,2);Apply(start,true);Application.DoEvents();view.SelectedItem=view.Items.Cast<ViewOption>().First(v=>v.Id==0);Application.DoEvents();
   Func<string,Bitmap> shot=name=>{var bmp=new Bitmap(canvas.Width,canvas.Height);canvas.DrawToBitmap(bmp,new Rectangle(0,0,canvas.Width,canvas.Height));bmp.Save(Path.Combine(folder,name+".png"));return bmp;};
   check(result.Valid&&canvas.View<3,"циклоидальный открыт на чертеже сверху (вид "+canvas.View+", расчёт "+result.Valid+", "+canvas.Width+"×"+canvas.Height+")");double before=canvas.CurrentDiameter,width0=result.Width,radius0=p.Radius;
   resizeButton.PerformClick();Application.DoEvents();check(canvas.ResizeMode&&resizeButton.Text=="Готово","кнопка «Изменить размеры» включает режим");shot("resize-0").Dispose();
   var h=canvas.Handles();check(h.Length==4&&canvas.ScreenScale>0,"4 ручки на круге Ø"+Engine.F(before)+" мм");
   var grab=Point.Round(h[0]);check(canvas.BeginResize(grab),"ручку можно схватить");float step=(float)(15*canvas.ScreenScale);canvas.DragResize(new Point(grab.X+(int)step,grab.Y));Application.DoEvents();check(Math.Abs(canvas.DragDiameter-(before+30))<=1.01,"тянем ручку на 15 мм — Ø "+Engine.F(canvas.DragDiameter)+" (было "+Engine.F(before)+")");shot("resize-drag").Dispose();canvas.EndResize(false);Application.DoEvents();
   check(Math.Abs(p.Overall-canvas.DragDiameter)<.06&&p.AutoFit&&result.Valid,"отпустили — габарит "+Engine.F(p.Overall)+" мм, автоподбор включён, расчёт верный");check(p.Radius>radius0+1&&result.Width>width0+5,"редуктор подстроился: R "+Engine.F(radius0)+" → "+Engine.F(p.Radius)+" мм, ширина "+Engine.F(width0)+" → "+Engine.F(result.Width)+" мм");shot("resize-1").Dispose();
   var ring=canvas.Handles();var top=Point.Round(ring[1]);check(canvas.BeginResize(new Point(top.X+30,top.Y+2))||canvas.BeginResize(top),"круг можно тянуть не только за ручки");canvas.DragResize(new Point(top.X,top.Y+(int)(30*canvas.ScreenScale)));canvas.EndResize(true);Application.DoEvents();check(Math.Abs(p.Overall-canvas.CurrentDiameter)<.06&&result.Valid,"Esc/отмена возвращает прежний габарит");
   var tiny=Point.Round(canvas.Handles()[2]);canvas.BeginResize(tiny);var c=canvas.Origin;canvas.DragResize(new Point((int)c.X-(int)(9*canvas.ScreenScale),(int)c.Y));canvas.EndResize(false);Application.DoEvents();check(!result.Valid&&p.Overall<=20,"слишком маленький Ø "+Engine.F(p.Overall)+" — ошибка, а не сломанная модель");ApplyOverall(before,true);Application.DoEvents();check(result.Valid&&Math.Abs(p.Overall-before)<.06,"вернули Ø "+Engine.F(before)+" — снова строится");
   // Многоступенчатый
   cycloidStages.SelectedIndex=1;Application.DoEvents();check(p.CycloidStages==2&&!p.RingOutput&&result.Valid&&result.MultiStages.Count==2&&title.Text.Contains("Ступеней: 2"),"выбор «Две ступени»: i="+Engine.F(result.Actual)+", "+title.Text);
   ratioButtons[20].PerformClick();Application.DoEvents();check(result.Valid&&Math.Abs(result.Actual-200)<1e-9,"быстрая кнопка в двухступенчатом: 200:1 = "+string.Join("×",result.MultiStages.Select(x=>Engine.F(x.Ratio))));
   double d2=canvas.CurrentDiameter;var g2=Point.Round(canvas.Handles()[0]);canvas.BeginResize(g2);canvas.DragResize(new Point(g2.X+(int)(10*canvas.ScreenScale),g2.Y));canvas.EndResize(false);Application.DoEvents();check(result.Valid&&p.Overall>d2+15&&result.MultiStages.All(x=>Math.Abs(x.Overall-p.Overall)<.06),"двухступенчатый тоже меняет габарит мышью: Ø "+Engine.F(d2)+" → "+Engine.F(p.Overall)+" мм, обе ступени подобраны");shot("resize-multi").Dispose();
   cycloidStages.SelectedIndex=2;Application.DoEvents();check(result.Valid&&result.MultiStages.Count==3&&Math.Abs(result.Actual-200)<1e-9,"три ступени: i=200 сохраняется = "+string.Join("×",result.MultiStages.Select(x=>Engine.F(x.Ratio))));
   cycloidStages.SelectedIndex=0;Application.DoEvents();check(result.Valid&&result.MultiStages.Count==0&&p.Ratio<=120,"обратно одна ступень: i="+Engine.F(p.Ratio));
   // Micro: габарит фиксирован
   Apply(MicroPreset.Starter(),true);Application.DoEvents();if(!canvas.ResizeMode)resizeButton.PerformClick();shot("resize-micro").Dispose();check(canvas.ResizeMode&&!canvas.BeginResize(Point.Round(canvas.Origin))&&Canvas.Resizable(p),"Micro: щелчок в центр не хватает квадрат (с 7.0.21 Micro тоже меняет размер — см. ui7021)");
   resizeButton.PerformClick();check(!canvas.ResizeMode,"«Готово» выключает режим");Hide();}
 }
}
