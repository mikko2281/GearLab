using System;
using System.Collections.Generic;
using System.Linq;
namespace GearLab {
 public static partial class BearingDetail {
  static List<CadPart> Thrust740(CadPart source){
   var s=source.Sections[0];
   double ri=s.Holes[0].R,ro=s.Outer.R,span=ro-ri,w=s.Top-s.Bottom;
   double pitch=(ri+ro)/2,mid=(s.Bottom+s.Top)/2,br=Math.Min(span*.315,w*.275);
   double groove=br*1.015,lip=br*.73,face=mid-Math.Sqrt(groove*groove-lip*lip),edge=br*.09;
   var profile=new List<double[]>();
   Action<double,double> add=(r,z)=>profile.Add(new[]{r,z});
   add(ri+edge,s.Bottom);add(ro-edge,s.Bottom);add(ro,s.Bottom+edge);
   add(ro,face-edge);add(ro-edge,face);
   for(int i=0;i<=24;i++){
    double x=lip*(1-i/12.0);
    add(pitch+x,mid-Math.Sqrt(groove*groove-x*x));
   }
   add(ri+edge,face);add(ri,face-edge);add(ri,s.Bottom+edge);
   var upper=profile.Select(v=>new[]{v[0],2*mid-v[1]}).Reverse().ToArray();
   var parts=new List<CadPart>{
    Race(source.Id+"_LOWER","Вращающаяся шайба · "+source.Label,profile.ToArray(),source.Placement),
    Race(source.Id+"_UPPER","Неподвижная шайба · "+source.Label,upper,source.Placement)};
   int count=Math.Min(64,(int)Math.Floor(Engine.Tau*pitch/(2.76*br)));
   var holes=new List<CadLoop>{CadLoop.Round(0,0,pitch-1.35*br)};
   for(int i=0;i<count;i++){
    double a=Engine.Tau*i/count,x=pitch*Math.Cos(a),y=pitch*Math.Sin(a);
    var q=Ball(source.Id+"_BALL"+i,"Шарик "+(i+1)+" · "+source.Label,x,y,mid,br);
    q.Placement=source.Placement;parts.Add(q);holes.Add(CadLoop.Round(x,y,1.05*br));
   }
   var cage=new CadPart(source.Id+"_CAGE","Сепаратор · "+source.Label,"bearing",Cage){Placement=source.Placement};
   cage.Sections.Add(new CadSection(mid-br*.25,mid+br*.25,CadLoop.Round(0,0,pitch+1.35*br),holes));
   parts.Add(cage);
   foreach(var q in parts){
    q.BearingSource=source;q.BearingElement=q==parts[0]?1:q==parts[1]?0:2;
    q.BearingPitch=pitch;q.BearingBall=2*br;
    q.Note="Упорная опора, две шайбы с дорожками и сепаратор. Внутренняя геометрия условная, сверить с каталогом.";
   }
   return parts;
  }
 }
 public sealed partial class CadBuilder {
  double Seat740 {get{return Fits740.Radial(p);}}
 }
 public static class Fits740 {
  public static double Radial(Parameters p){return Drive710.Allowed(p)||Modular730.Is(p)?p.SeatAllowance/2:0;}
  public static void Check(Result r){
   var p=r.P;
   if(p.MotorPreset==7&&!Drive710.Allowed(p))r.Notes.Add("Установлен 57BYGH76. Дополнительная упорная опора доступна в циклоидальном и планетарном Micro.");
   if(!Drive710.Allowed(p)&&!Modular730.Is(p))return;
   if(!(p.SeatAllowance>=0&&p.SeatAllowance<=.4)){
    r.Error("Допуск гнезда по диаметру от 0 до 0,40 мм.","SeatAllowance");return;
   }
   r.Metric("Прибавка к Ø гнёзд",Engine.F(p.SeatAllowance)+" мм");
   if(p.SeatAllowance>0)r.Notes.Add("Пробная свободная посадка. Проверьте размер на образце и предусмотрите удержание наружных колец от проворота.");
   if(Drive710.Extra(p)>0&&!(p.ThrustMu>=0&&p.ThrustMu<=1&&p.AxialForce>=0&&p.AxialForce<=50000))
    r.Error("Проверьте осевую силу и коэффициент сопротивления.","ThrustMu","AxialForce");
  }
  public static void Loss(Result r,TransmissionEngineering e){
   var p=r.P;
   if(Drive710.Extra(p)<=0)return;
   double m=p.ThrustMu*p.AxialForce*(p.AxialD+p.AxialOuter)/4000;
   double watts=m*Math.Abs(e.OutputRpm)*Math.PI/30;
   r.Metric("Трение упорной опоры",m.ToString("0.#####")+" Н·м");
   r.Metric("Потери при заданных оборотах",watts.ToString("0.####")+" Вт");
   r.Notes.Add("Момент трения оценён по μ × F × средний радиус дорожки. Задавайте КПД остальных узлов без этой опоры. Учитывайте преднатяг в осевой силе.");
   if(p.AxialForce==0||p.ThrustMu==0)r.Notes.Add("Трение опоры отключено. Задайте осевую силу и эквивалентный коэффициент трения.");
   else if(m>=e.OutputTorque)r.Notes.Add("Момента недостаточно для преодоления трения. Обороты только кинематические.");
   e.OutputTorque=Math.Max(0,e.OutputTorque-m);e.OutputPower=Math.Max(0,e.OutputPower-watts);
   if(e.InputPower>0)e.Efficiency=e.OutputPower/e.InputPower;
   r.Metric("После трения опоры",e.OutputTorque.ToString("0.####")+" Н·м · "+e.OutputPower.ToString("0.###")+" Вт");
  }
 }
}
