using System;using System.Linq;using System.Drawing;using System.Collections.Generic;

namespace GearLab {

 // 7.0.25: разъёмный вращающийся корпус Micro (циклоида и планетарный). Когда зацепы/венец больше посадки крупной опоры,
 // их нельзя вставить через неё — корпус делится на 3 части по плоскостям опор: нижняя (гнездо нижней опоры, гнёзда гаек),
 // средняя (зацепы или венец), верхняя (гнездо верхней опоры, зенковки головок). Части стягивают болты M2…M4 (MicroCaseBolt).
 public static class MicroSplit {
  [ThreadStatic] public static bool Forbid;
  public static double Bolt(Parameters p){return p.MicroCaseBolt>0?p.MicroCaseBolt:3;}
  public static double NutR(double b){return Fasteners.NutAF(b)/Math.Sqrt(3);}
  public static bool Allowed(Parameters p){return !Forbid&&MicroSize.Is(p)&&(p.Kind==3||p.Kind==0&&p.IntegratedRing)&&Fasteners.Standard(Bolt(p));}
  public static double BoltRadius(Parameters p,double outer){double b=Bolt(p);return outer-Math.Max(NutR(b),Fasteners.HeadDiameter(b)/2+.06)-.8;}
  // Наибольший радиус зацепов/венца, при котором между ними и болтами остаётся 0,6 мм.
  public static double RingLimit(Parameters p){double outer=Math.Max(p.Overall,MicroSize.Base)/2,b=Bolt(p);return BoltRadius(p,outer)-(b+2*Math.Max(.05,p.Clearance))/2-.6;}
  public static int Count(double outer){return outer>40?8:6;}
 }

 public sealed partial class CadBuilder {
  // shell — средняя часть (сохраняет ид MICRO_CASE_WALL, вращение и косой зуб); возвращает true, если корпус разделён.
  bool MicroSplitCase(CadPart shell,double rear,double rearEnd,double front,double top,double outer,double seat,Color plastic,Color steel){
   if(shell.Sections.Count!=3)return false;var mid=shell.Sections[1];var ring=mid.Holes[0];double ringMax=ring.Circle?ring.R:ring.Points.Max(v=>Math.Sqrt(v.X*v.X+v.Y*v.Y));
   if(ringMax<seat-.05)return false;
   double b=MicroSplit.Bolt(p);if(!Fasteners.Standard(b))throw new Exception("Micro: болты разъёмного корпуса — стандартный размер M2/M2,5/M3/M4, задано M"+Engine.F(b)+".");
   double nutAF=Fasteners.NutAF(b),nutH=Fasteners.NutHeight(b),headH=Fasteners.HeadHeight(b),headD=Fasteners.HeadDiameter(b),hole=(b+2*Fit)/2,lowerH=rearEnd-rear,upperH=top-front;
   if(nutH>lowerH-.6)throw new Exception("Micro: гайка M"+Engine.F(b)+" (высота "+Engine.F(nutH)+" мм) не помещается в нижнюю часть корпуса высотой "+Engine.F(lowerH)+" мм. Возьмите болт меньше.");
   if(headH>upperH-1)throw new Exception("Micro: головка M"+Engine.F(b)+" не помещается в верхнюю часть корпуса ("+Engine.F(upperH)+" мм). Возьмите болт меньше.");
   double boltR=MicroSplit.BoltRadius(p,outer);if(boltR-hole-.6<ringMax-1e-6)throw new Exception("Micro: между зацепами/венцом (R"+Engine.F(ringMax)+") и краем корпуса нет места для болтов M"+Engine.F(b)+". Увеличьте габарит или возьмите болт меньше.");
   int n=MicroSplit.Count(outer);var pos=Positions(n,boltR,Math.PI/n);var seatHole=C(0,0,seat);
   var lower=Part("MICRO_CASE_WALL_LOWER","Micro: нижняя часть разъёмного корпуса (гнездо опоры, гайки M"+Engine.F(b)+")","housing",plastic);
   lower.Sections.Add(new CadSection(rear,rear+nutH,C(0,0,outer),new[]{seatHole}.Concat(pos.Select(v=>CadLoop.Polygon(RadialHex(v.X,v.Y,nutAF+2*Fit))))));lower.Sections.Add(new CadSection(rear+nutH,rearEnd,C(0,0,outer),new[]{seatHole}.Concat(At(pos,2*hole))));
   var upper=Part("MICRO_CASE_WALL_UPPER","Micro: верхняя часть разъёмного корпуса (гнездо опоры, головки M"+Engine.F(b)+")","housing",plastic);
   upper.Sections.Add(new CadSection(front,top-headH,C(0,0,outer),new[]{seatHole}.Concat(At(pos,2*hole))));upper.Sections.Add(new CadSection(top-headH,top,C(0,0,outer),new[]{seatHole}.Concat(At(pos,headD+2*Fit))));
   shell.Sections.Clear();shell.Sections.Add(new CadSection(mid.Bottom,mid.Top,mid.Outer,mid.Holes.Concat(At(pos,2*hole))));shell.Label=shell.Label.Replace("вращающийся корпус","средняя часть разъёмного корпуса");
   double length=top-headH-rear;var std=new[]{10.0,12,14,16,18,20,22,25,28,30,35,40,45,50};double s=std.LastOrDefault(l=>l<=length+.05&&l>=length-nutH+.5);string len=s>0?Engine.F(s):Engine.F(Math.Round(length*2)/2)+" (по месту)";double L=s>0?s:Math.Round(length*2)/2;
   foreach(var v in pos){MicroFastener("CASE_TIE_BOLT_SPLIT","Micro: болт разъёмного корпуса M"+Engine.F(b)+"×"+len,v.X,v.Y,top-headH,L,b);Extrude("CASE_NUT_SPLIT","Гайка M"+Engine.F(b)+" (ISO 4032, "+Engine.F(nutAF)+" под ключ) — разъёмный корпус","fastener",steel,CadLoop.Polygon(RadialHex(v.X,v.Y,nutAF)),rear,nutH,C(v.X,v.Y,b/2));}
   model.Notes.Add("Разъёмный корпус: зацепы/венец (R"+Engine.F(ringMax)+") больше посадки опоры (R"+Engine.F(seat)+"), поэтому корпус — 3 части: нижняя с гнездом опоры, средняя с "+(p.Kind==3?"венцом":"зацепами")+", верхняя с гнездом опоры. "+n+" болтов M"+Engine.F(b)+"×"+len+" на R"+Engine.F(boltR)+", гайки в нижней части. Сборка: нижняя часть на нижнюю опору → средняя часть → "+(p.Kind==3?"сателлиты":"диски")+" внутрь → верхняя часть с верхней опорой → болты. Размер болта — поле «Micro: болты разъёмного корпуса».");
   return true;}
 }
}
