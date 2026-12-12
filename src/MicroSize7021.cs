using System;using System.Linq;using System.Collections.Generic;

namespace GearLab {

 // 7.0.21 (7.0.23: опора больше не подбирается сама — см. BearingCatalog): Micro-компоновки (циклоида, планетарный, ПТК) можно увеличивать: «Габарит рабочего узла» — сторона квадратного корпуса
 // (не меньше 42 мм — фланец NEMA 17). Крупная опора корпуса/выхода выбирается из тонкостенного ряда 67xx под размер квадрата:
 // берётся самая крупная, при которой расчёт и 3D-сборка проходят проверки. При 42 мм — прежняя 6706 (30×37×4).
 public static class MicroSize {
  public const double Base=42,Max=130;
  // d × D × B, мм (ряд 67xx).
  public static readonly double[][] Series={new double[]{30,37,4},new double[]{35,44,5},new double[]{40,50,6},new double[]{45,55,6},new double[]{50,62,6},new double[]{55,68,7},new double[]{60,75,7},new double[]{65,80,7},new double[]{70,90,10},new double[]{75,95,10},new double[]{80,100,10},new double[]{85,110,13},new double[]{90,115,13},new double[]{95,120,13},new double[]{100,125,13}};
  public static bool Is(Parameters p){return p!=null&&(p.Kind==0||p.Kind==3||p.Kind==4)&&p.CycloidLayout==1;}
  public static double Size(Parameters p){return Math.Max(Drive710.Minimum(p),Math.Min(Max,p.Overall>0?p.Overall:Base));}
  public static IEnumerable<double[]> Candidates(double size){return Series.Where(b=>b[1]<=size-4.9).Reverse();}
  public static void SetBearing(Parameters p,double[] b){p.ModelCaseInner=b[0];p.ModelCaseOuter=b[1];p.ModelCaseBearingB=b[2];}
  public static string Diagnose(Parameters p){var log=new List<string>();double size=Size(p);inside=true;try{foreach(var b in Candidates(size)){var q=Engine.Clone(p);q.Overall=size;SetBearing(q,b);if(q.Kind==3)q.Radius=(size-q.Roller-2*q.Wall)/2;bool f=Engine.FitOverall(q);var r=Engine.Calculate(q);string m="";if(r.Valid){var a=CadBuilder.Build(r,false);m=string.Join(";",a.Errors);}log.Add(b[1]+": fit="+f+" R="+q.Radius+" calc="+string.Join(";",r.Errors)+" model="+m);}}finally{inside=false;}return string.Join(" || ",log);}
  [ThreadStatic] static bool inside;
  public static bool Inside{get{return inside;}}
  // Подбор опоры и рабочих размеров под квадрат. fitOne — прежний автоподбор этой компоновки.
  // 7.0.23: подшипники при изменении размера НЕ меняются — только кнопкой «Подшипники…» (каталог ГОСТ/ISO) или вручную.
  // 7.0.25: сначала с разъёмным корпусом (зацепы/венец крупнее), если не строится — цельный корпус.
  public static bool Fit(Parameters p,Func<Parameters,bool> fitOne){if(inside)return fitOne(p);
   if(Ring742.Auto(p)){
    var q=Engine.Clone(p);
    double target=Ring742.Target(q);
    for(double d=target;d>=1.999;d-=.2){
     q.Roller=q.AutoRoller742=Math.Round(d,2);
     if(FitHousing(q,fitOne)){
      foreach(var prop in typeof(Parameters).GetProperties().Where(x=>x.CanWrite))prop.SetValue(p,prop.GetValue(q,null),null);
      return true;
     }
    }
   }
   return FitHousing(p,fitOne);
  }
  static bool FitHousing(Parameters p,Func<Parameters,bool> fitOne){if(FitOnce(p,fitOne))return true;if(MicroSplit.Forbid)return false;MicroSplit.Forbid=true;try{return FitOnce(p,fitOne);}finally{MicroSplit.Forbid=false;}}
  static bool FitOnce(Parameters p,Func<Parameters,bool> fitOne){double size=Size(p);inside=true;try{
    var q=Engine.Clone(p);q.Overall=size;if(q.Kind==3)q.Radius=(size-q.Roller-2*q.Wall)/2;if(!fitOne(q))return false;var r=Engine.Calculate(q);if(!r.Valid)return false;var m=CadBuilder.Build(r,false);if(!m.Valid)return false;
    foreach(var prop in typeof(Parameters).GetProperties().Where(x=>x.CanWrite))prop.SetValue(p,prop.GetValue(q,null),null);return true;}finally{inside=false;}}
 }
}
