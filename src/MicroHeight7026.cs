using System;using System.Linq;

namespace GearLab {

 // 7.0.26: высота Micro-циклоиды и Micro-планетарного задаётся полем «Micro: высота корпуса» (MicroHeight, мм; 0 — как задано толщиной дисков).
 // Высота набирается толщиной рабочего пакета: дисков циклоиды или ширины шестерён планетарного (оба слоя пакета одинаковые).
 // Остальные слои (плиты, опоры, зазоры, головки) не меняются, поэтому толщина = (H − остальное) / число слоёв, с шагом 0,1 мм вниз.
 // Втулки-ролики (стойки M3×5×L) — ближайшая стандартная длина не короче пакета. Стяжки и болты разъёмного корпуса удлиняются сами.
 public static class MicroHeight {
  public const double Max=150;
  public static readonly double[] RollerLengths={10,12,15,20,25,30,35,40,45,50,55,60,70,80,90,100,110,120,130};
  public static bool Is(Parameters p){return p!=null&&(p.Kind==0||p.Kind==3)&&p.CycloidLayout==1&&p.CycloidStages<=1;}
  static int Layers(Parameters p){return Math.Max(1,p.Discs);}
  // Высота без рабочего пакета (плиты, опоры, зазоры, головки, промежутки между слоями).
  public static double Rest(Parameters p){return MicroPreset.BodyHeight(p)-Layers(p)*Math.Max(p.Thickness,p.BearingWidth);}
  public static double MinThickness(Parameters p){return Math.Max(2,p.BearingWidth);}
  public static double Minimum(Parameters p){return Rest(p)+Layers(p)*MinThickness(p);}
  public static double Packet(Parameters p){return Layers(p)*Math.Max(p.Thickness,p.BearingWidth)+(Layers(p)-1)*p.DiscGap;}
  public static void Apply(Parameters p){if(!Is(p)||p.MicroHeight<=0)return;double h=Math.Min(Max,p.MicroHeight);
   double t=(h-Rest(p))/Layers(p);t=Math.Floor(t*10+1e-6)/10;p.Thickness=Math.Max(MinThickness(p),t);
   double packet=Packet(p),room=packet+2*(p.ModelCaseBearingB+2*p.ModelGap)-.01;double len=RollerLengths.FirstOrDefault(l=>l>=packet-1e-9&&l<=room);p.MicroRollerLength=len>0?len:Math.Ceiling(packet*2)/2;}
  // Втулка стандартной длины, если она помещается между плитами (центрируется на пакете); иначе — отрезать по месту (шаг 0,5 мм).
  public static bool Standard(Parameters p){return RollerLengths.Contains(p.MicroRollerLength);}
  public static void Describe(Result r){var p=r.P;if(!Is(p))return;double h=MicroPreset.BodyHeight(p);if(Drive710.Extra(p)>0)r.Add("Упорный подшипник",F(p.AxialD)+" × "+F(p.AxialOuter)+" × "+F(p.AxialWidth)+" мм","1","Покупная осевая опора, проверить нагрузку");
   r.Metric("Micro: высота корпуса",F(h)+" мм"+(p.MicroHeight>0?" (задано "+F(p.MicroHeight)+"; рабочий пакет "+Layers(p)+" × "+F(p.Thickness)+" мм)":" (поле «высота» = 0 — по толщине дисков; наименьшая "+F(Minimum(p))+" мм)"));
   if(p.MicroHeight>0&&p.MicroHeight<Minimum(p)-.05)r.Notes.Add("Micro: заданная высота "+F(p.MicroHeight)+" мм меньше наименьшей "+F(Minimum(p))+" мм — взята наименьшая.");
   if(h>45)r.Notes.Add("Micro: при высоте "+F(h)+" мм стяжки и болты корпуса длиннее 50 мм. Винты M2–M4 такой длины по ISO 4762 редки — можно поставить резьбовую шпильку той же длины с гайками с двух сторон.");
   if(!Standard(p))r.Notes.Add("Micro: втулки-ролики "+F(p.MicroRollerLength)+" мм — нестандартная длина, отрезать по месту из трубки Ø"+F(p.OutputPin)+" или напечатать.");
   if(p.MicroHeight>Max)r.Notes.Add("Micro: высота ограничена "+F(Max)+" мм.");}
  static string F(double v){return Engine.F(v);}
 }
}
