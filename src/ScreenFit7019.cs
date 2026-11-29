using System;using System.Drawing;using System.Windows.Forms;

namespace GearLab {
 // 7.0.19: окно помещается на экран. Раньше главное окно открывалось 1660×1050 и не сжималось меньше 1180×760:
 // на ноутбуке 1366×768 или при масштабе 125–150 % низ и правый край (кнопки, панель параметров) уходили за экран.
 // Теперь наименьший размер не больше рабочей области экрана, а слишком большое окно открывается развёрнутым.
 public static class ScreenFit {
  public const int MinWidth=900,MinHeight=560;
  public static Rectangle Area(){try{return Screen.FromPoint(Cursor.Position).WorkingArea;}catch{return Screen.PrimaryScreen.WorkingArea;}}
  public static void Apply(Form form){Apply(form,Area());}
  public static void Apply(Form form,Rectangle area){if(area.Width<=0||area.Height<=0)return;
   form.MinimumSize=new Size(Math.Min(Math.Min(form.MinimumSize.Width,MinWidth),area.Width),Math.Min(Math.Min(form.MinimumSize.Height,MinHeight),area.Height));
   if(form.Width>area.Width||form.Height>area.Height){form.Size=new Size(Math.Min(form.Width,area.Width),Math.Min(form.Height,area.Height));if(form.TopLevel)form.WindowState=FormWindowState.Maximized;}}
  // Ряд кнопок с AutoSize не переносится сам: без ограничения ширины он растёт вправо за край окна. Ограничиваем ширину по хозяину.
  public static void WrapToWidth(FlowLayoutPanel row,Control host){Action fit=()=>{int w=Math.Max(120,host.ClientSize.Width-host.Padding.Horizontal-row.Margin.Horizontal);if(row.MaximumSize.Width!=w)row.MaximumSize=new Size(w,0);};host.SizeChanged+=(s,e)=>fit();fit();}
  // Ширина закреплённой панели параметров: не больше 40 % окна, когда окно узкое (иначе 3D/чертёж становится щелью).
  public static int DockWidth(int wanted,int available){return Math.Max(280,Math.Min(wanted,Math.Max(available*2/5,available-640)));}
 }
}
