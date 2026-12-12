using System;using System.Linq;
namespace GearLab {
 // 7.0.10: размеры стандартного крепежа для печатных корпусов. Гайки — ISO 4032 (под ключ). Головки винтов для M3 и крупнее
 // остаются прежними (Ø1,84d × 0,7d, низкая головка DIN 7984), для M1,6…M2,5 — DIN 912 (у них головка крупнее формулы).
 public static class Fasteners {
  public static readonly double[] Sizes={1.6,2,2.5,3,4,5,6};
  static readonly double[] NutFlats={3.2,4,5,5.5,7,8,10};
  static readonly double[] SmallHeadD={3,3.8,4.5},SmallHeadH={1.6,2,2.5};
  static int Index(double d){for(int i=0;i<Sizes.Length;i++)if(Math.Abs(Sizes[i]-d)<1e-6)return i;return -1;}
  public static bool Standard(double d){return Index(d)>=0;}
  public static string Name(double d){return "M"+Engine.F(d);}
  public static string List(){return string.Join(", ",Sizes.Select(Name));}
  public static double NutAF(double d){int i=Index(d);return i<0?d*1.833333:NutFlats[i];}
  public static double NutHeight(double d){return .8*d;}
  public static double HeadDiameter(double d){int i=Index(d);return i>=0&&i<3?SmallHeadD[i]:1.84*d;}
  public static double HeadHeight(double d){int i=Index(d);return i>=0&&i<3?SmallHeadH[i]:.7*d;}
 }
 public static partial class MicroPreset {
  // Радиус пальцев (средних болтов) Micro, при котором гнёзда гаек не режут центральную опору, а втулки остаются внутри ступицы.
  // Гнёзда гаек повёрнуты гранью к оси, поэтому по радиусу гайка занимает половину размера под ключ.
  public static double TieBoltMinRadius(Parameters p){double fit=Math.Max(.05,p.Clearance);return p.ModelInputBearingD/2+Fits740.Radial(p)+p.Web+Fasteners.NutAF(p.ModelBolt)/2+fit;}
  public static double TieBoltMaxRadius(Parameters p){double fit=Math.Max(.05,p.Clearance),hub=(p.ModelCaseInner>0?p.ModelCaseInner:30)/2;return hub-p.OutputPin/2-fit-p.Web;}
  // Сдвигает радиус пальцев в допустимое окно, только если он из него вышел (для M3 прежняя геометрия не меняется).
  public static bool FitTieBolt(Parameters p){if(p.Kind!=0||p.CycloidLayout!=1)return true;double lo=TieBoltMinRadius(p),hi=TieBoltMaxRadius(p);if(lo>hi+1e-9)return false;
   if(p.OutputRadius<lo-1e-9)p.OutputRadius=Math.Ceiling(lo*100-1e-6)/100;else if(p.OutputRadius>hi+1e-9)p.OutputRadius=Math.Floor(hi*100+1e-6)/100;return p.OutputRadius>=lo-1e-9&&p.OutputRadius<=hi+1e-9;}
 }
}
