using System;using System.Linq;using System.Drawing;using System.Collections.Generic;

namespace GearLab {

 // 7.0.16: Micro-компоновка ПТК (шариковый волновой редуктор с одной волной) в квадратном корпусе NEMA 17.
 // Кинематика прежняя (WaveFastModel): кольцо с Z+1 впадинами неподвижно, эксцентрик на валу мотора, выход — сепаратор с Z шариками, i = Z, обратное направление.
 public static class MicroPtkPreset {

  public const double Base=42,Lip=4,SlotGap=.15,MinWebRadial=.8,MinWebTangential=1.2;
  public static readonly double[] Balls={4,3.5,3,2.5,2};
  public static readonly int[] ScrewLengths={6,8,10,12,16,20,25,30,35,40,45,50};

  public static bool Is(Parameters p){return p!=null&&p.Kind==4&&p.CycloidLayout==1;}
  // 7.0.21: сторона квадратного корпуса — «Габарит рабочего узла», не меньше 42 мм (фланец NEMA 17).
  public static double Size(Parameters p){return Math.Max(Base,p.Overall);}
  // Пока опора выхода помещается между винтами мотора (±15,5 мм), корпус стягивают 4 длинных винта мотора (как в 7.0.16).
  // Для большей опоры корпус стягивают 4 угловых винта M3 с гайками снизу, а мотор крепится к основанию короткими винтами.
  public static bool ClassicFits(Parameters p){double corner=p.MotorMount/2*Math.Sqrt(2);return corner-Math.Max(p.MotorHole,3.2)/2-LargeOD(p)/2>=.8&&p.MotorMount/2+Fasteners.HeadDiameter(3)/2+.1<=Size(p)/2;}
  public static bool Corner(Parameters p){return !ClassicFits(p);}
  public static double CornerPitch(Parameters p){return Size(p)/2-4.5;}

  public static void Configure(Parameters p){MicroPreset.Configure(p);p.Kind=4;p.WaveScheme=1;p.CycloidLayout=1;p.Ratio=15;p.Clearance=.1;p.Wall=4;p.Overall=Base;p.OutputShaft=8;p.InputRpm=Math.Max(p.InputRpm,.1);Ball(p,3);p.Radius=MaxRadius(p);}

  public static Parameters Starter(){var p=new Parameters();Configure(p);p.AutoFit=true;Fit(p);return p;}

  // Быстрые кнопки (8, 9, 20, 30, 60) — значения, которые помещаются в 42 мм.
  public static int Quick(int key){return key==8?8:key==9?10:key==20?12:key==30?15:20;}

  static void Ball(Parameters p,double d){p.BallDiameter=d;p.Eccentric=Math.Round(.2*d*100)/100;p.Thickness=d+.5;}

  // Наружное кольцо опоры выхода 30×37×4 стоит на уступе кольца ПТК: отверстие уступа больше профиля впадин, но меньше наружного кольца опоры.
  public static double LargeD(Parameters p){return p.ModelCaseInner>0?p.ModelCaseInner:30;}
  public static double LargeOD(Parameters p){return p.ModelCaseOuter>0?p.ModelCaseOuter:LargeD(p)+7;}
  public static double MaxRadius(Parameters p){return Math.Floor((LargeOD(p)/2-.7-.1-p.Clearance)*100)/100;}
  public static double TrackMax(Parameters p){return WaveFastModel.Track(p).Max(v=>Math.Sqrt(v.X*v.X+v.Y*v.Y));}
  public static double Ledge(Parameters p){return Math.Max(TrackMax(p)+.05,LargeD(p)/2+1.6);}
  public static double WebInner(Parameters p){return p.Radius-p.BallDiameter+p.ModelGap;}
  public static double WebOuter(Parameters p){return p.Radius-2*p.Eccentric-p.ModelGap;}
  public static double SlotHalf(Parameters p){return p.BallDiameter/2+SlotGap;}
  public static double WebTangential(Parameters p){double r=WebInner(p),w=SlotHalf(p);if(w>=r)return 0;return r*(Engine.Tau/Math.Round(p.Ratio)-2*Math.Asin(w/r));}

  public static string Problems(Parameters p){if(!Is(p))return null;
   if(p.MotorFrame<=0||p.MotorMount<=0||p.MotorHole<=0)return "Micro ПТК: корпус крепится длинными винтами мотора — нужен мотор (рамка, монтаж, отверстия).";
   if(p.Ratio!=Math.Round(p.Ratio)||p.Ratio<6||p.Ratio>120)return null;
   if(p.Radius>MaxRadius(p)+1e-9)return "Micro ПТК: радиус впадин не больше "+Engine.F(MaxRadius(p))+" мм — иначе профиль заходит под наружное кольцо опоры "+Engine.F(LargeD(p))+"×"+Engine.F(LargeOD(p))+" и ей не на что опереться.";
   if(Ledge(p)>LargeOD(p)/2-.7+1e-9)return "Micro ПТК: профиль кольца слишком велик для опоры "+Engine.F(LargeD(p))+"×"+Engine.F(LargeOD(p))+".";
   if(WebOuter(p)-WebInner(p)<MinWebRadial-1e-9)return "Micro ПТК: перемычкам сепаратора не хватает места по радиусу ("+Engine.F(WebOuter(p)-WebInner(p))+" < "+Engine.F(MinWebRadial)+" мм). Уменьшите эксцентриситет или увеличьте шарики.";
   if(WebTangential(p)<MinWebTangential-1e-9)return "Micro ПТК: перемычки сепаратора между окнами тоньше "+Engine.F(MinWebTangential)+" мм. Уменьшите шарики или передаточное число.";
   double cam=p.Radius-p.Eccentric-p.BallDiameter;if(cam-p.Eccentric<p.MicroJournal/2+1)return "Micro ПТК: эксцентрик не охватывает шейку Ø"+Engine.F(p.MicroJournal)+".";
   if(Corner(p)){double c=CornerPitch(p),nut=Fasteners.NutAF(3)/Math.Sqrt(3),m=p.MotorMount/2,dm=Math.Sqrt(2)*(c-m);if(Math.Sqrt(2)*c-1.65-LargeOD(p)/2<.8||dm<nut+Math.Max(p.MotorHole,3.2)/2+.4||c+nut>Size(p)/2-.8||c-nut<Base/2+.4)return "Micro ПТК: в квадрате "+Engine.F(Size(p))+" мм угловые винты с гайками не помещаются между опорой "+Engine.F(LargeD(p))+"×"+Engine.F(LargeOD(p))+", винтами мотора, адаптером мотора и краем. Увеличьте габарит.";}
   if(p.ModelInputBearingD<=p.MicroJournal||p.MicroJournal<=p.Shaft+2*p.Web)return "Micro ПТК: проверьте шейку входа Ø"+Engine.F(p.MicroJournal)+" и опору "+Engine.F(p.MicroJournal)+"×"+Engine.F(p.ModelInputBearingD)+".";
   return null;}

  // Наибольший шарик из ряда, при котором все проверки проходят (радиус — наибольший для опоры 30×37).
  public static bool Fit(Parameters p){if(!Is(p))return false;p.Ratio=Math.Max(6,Math.Min(120,Math.Round(p.Ratio)));p.Overall=Size(p);
   foreach(double d in Balls){var q=Engine.Clone(p);Ball(q,d);q.Radius=MaxRadius(q);if(q.Radius<WaveFastModel.MinimumRadius(q)+.01)continue;if(Problems(q)!=null)continue;var w=Engine.Clone(q);w.Overall=0;if(!WaveFastModel.Calculate(w).Valid)continue;Ball(p,d);p.Radius=q.Radius;return true;}
   return false;}

  public static int MaxRatio(Parameters p){var q=Engine.Clone(p);int best=0;for(int z=6;z<=120;z++){q.Ratio=z;if(Fit(q))best=z;else if(best>0)break;}return best;}

  // Высоты сборки (от торца основания над адаптером, z=0).
  public sealed class Levels {public double Base,Work,Web,Disc,Shoulder,Bearing,Seat,Top,HubTop,ScrewLength,MotorSeat,MotorLength;public bool Corner;}
  public static Levels Heights(Parameters p){var h=new Levels();double g=p.ModelGap,b=p.ModelInputBearingB,head=Fasteners.HeadHeight(3),a=p.MotorFrame>0?p.MicroAdapterHeight:0;
   h.Base=Math.Max(p.ModelCover,b+1);h.Work=h.Base+p.Thickness;h.Disc=h.Work+g;h.Shoulder=h.Disc+2;h.Bearing=h.Shoulder+.5;
   double seatMin=h.Bearing+p.ModelCaseBearingB;h.Corner=Corner(p);
   if(!h.Corner){int length=ScrewLengths.FirstOrDefault(l=>l>=seatMin+a+3);if(length==0)length=(int)Math.Ceiling(seatMin+a+3);h.ScrewLength=length;h.Seat=Math.Max(seatMin,length-a-4.5);h.Top=h.Seat+head;}
   else{/* угловой винт насквозь до гайки в низу плиты основания (снаружи адаптера 42 мм) */int length=ScrewLengths.FirstOrDefault(l=>l>=seatMin);if(length==0)length=(int)Math.Ceiling(seatMin);h.ScrewLength=length;h.Seat=length;h.Top=h.Seat+head;
    h.MotorSeat=Math.Max(.5,h.Base-(Drive710.Is23(p)?Fasteners.HeadHeight(4):head));int ml=ScrewLengths.FirstOrDefault(l=>l>=h.MotorSeat+a+3);if(ml==0)ml=(int)Math.Ceiling(h.MotorSeat+a+3);h.MotorLength=ml;}
   double shaftEnd=p.MotorFrame>0?-a+(Drive710.Is23(p)?21:MotorStepModel.NemaShaftLength):0;h.HubTop=Math.Max(h.Top+1,shaftEnd+.5);return h;}

  public static void Decorate(Result r){var p=r.P;string why=Problems(p);if(why!=null){r.Error(why,"Radius","BallDiameter","Eccentric","Ratio");return;}if(!r.Valid)return;var h=Heights(p);r.Width=r.Height=Size(p);r.Depth=h.HubTop+(p.MotorFrame>0?p.MicroAdapterHeight:0);
   r.Metric("Micro ПТК: габарит без мотора",Engine.F(Size(p))+" × "+Engine.F(Size(p))+" × "+Engine.F(r.Depth)+" мм");r.Metric("Micro ПТК: перемычки сепаратора",Engine.F(WebOuter(p)-WebInner(p))+" мм по радиусу, "+Engine.F(WebTangential(p))+" мм между окнами");
   r.Notes.Add("Micro ПТК: самостоятельная компоновка в квадрате "+Engine.F(Size(p))+" мм на фланце "+(Drive710.Is23(p)?"NEMA 23":"NEMA 17")+(h.Corner?" (корпус стягивают 4 угловых винта M3 с гайками, мотор — 4 коротких винта M"+(Drive710.Is23(p)?4:3)+"×"+Engine.F(h.MotorLength)+")":"")+". Кольцо с "+r.Z2+" впадинами неподвижно, эксцентрик на валу мотора, выход — сепаратор с "+r.Z1+" шариками Ø"+Engine.F(p.BallDiameter)+" на опоре "+Engine.F(LargeD(p))+"×"+Engine.F(LargeOD(p))+"×"+Engine.F(p.ModelCaseBearingB)+". Наибольшее передаточное число для этих размеров — "+MaxRatio(p)+":1.");}
 }

 public sealed partial class CadBuilder {

  void MicroPtk(){
   string why=MicroPtkPreset.Problems(p);if(why!=null)throw new Exception(why);
   var h=MicroPtkPreset.Heights(p);double g=p.ModelGap,a=p.MicroAdapterHeight,tb=h.Base,T=p.Thickness,e=p.Eccentric,D=p.BallDiameter,J=p.MicroJournal/2,smallR=p.ModelInputBearingD/2,smallB=p.ModelInputBearingB,largeR=MicroPtkPreset.LargeD(p)/2,largeOR=MicroPtkPreset.LargeOD(p)/2,largeB=p.ModelCaseBearingB,ledge=MicroPtkPreset.Ledge(p),lipHole=largeOR-1,raceLip=smallR-1.3,cam=p.Radius-e-D,disc=ledge-.4,shoulder=largeR+.8;
   Color plastic=Color.FromArgb(221,103,39),ringColor=Color.FromArgb(105,135,158),outColor=Color.FromArgb(234,139,42),camColor=Color.FromArgb(47,139,199);var square=MicroSquare(MicroPtkPreset.Size(p));var adapterSquare=MicroSquare(Math.Min(MicroPtkPreset.Size(p),Drive710.Is23(p)?57:MicroPtkPreset.Base));/* 7.0.22: адаптер NEMA 17 остаётся 42 мм */var motor=MotorPositions();int motorBolt=Drive710.Is23(p)?4:3;double motorHole=Math.Max(p.MotorHole,motorBolt+2*Fit),head=Fasteners.HeadDiameter(motorBolt)+2*Fit;
   // 7.0.21: при большой опоре — угловые винты корпуса; мотор крепится к основанию короткими винтами с головками в основании.
   bool corner=h.Corner;double cp=MicroPtkPreset.CornerPitch(p),nutAF=Fasteners.NutAF(3),nutH=Fasteners.NutHeight(3);var corners=new List<PointF>();if(corner)for(int i=-1;i<=1;i+=2)for(int j=-1;j<=1;j+=2)corners.Add(new PointF((float)(i*cp),(float)(j*cp)));
   Func<IEnumerable<CadLoop>,double,List<CadLoop>> withMotor=(list,d)=>{var l=list.ToList();if(corner)l.AddRange(At(corners,d));else l.AddRange(At(motor,d));return l;};

   var basePart=Part("MICRO_PTK_BASE","Micro ПТК: квадратное основание мотора с гнездом задней опоры","fixed",plastic);
   if(!corner){if(a>0)basePart.Sections.Add(new CadSection(-a,0,adapterSquare,withMotor(new[]{C(0,0,Math.Max(p.MotorPilot/2+g,smallR+.5))},motorHole)));
    basePart.Sections.Add(new CadSection(0,smallB,square,withMotor(new[]{C(0,0,smallR)},motorHole)));basePart.Sections.Add(new CadSection(smallB,tb,square,withMotor(new[]{C(0,0,raceLip)},motorHole)));}
   else{double bottom=a>0?-a:0,nutTop=nutH;var levels=new[]{bottom,0,nutTop,h.MotorSeat,smallB,tb}.Where(z=>z>=bottom-1e-9&&z<=tb+1e-9).Distinct().OrderBy(z=>z).ToArray();
    for(int j=0;j<levels.Length-1;j++){double z0=levels[j],z1=levels[j+1];if(z1-z0<1e-7)continue;var holes=new List<CadLoop>{C(0,0,z0<-1e-9?Math.Max(p.MotorPilot/2+g,smallR+.5):z0<smallB-1e-9?smallR:raceLip)};holes.AddRange(At(motor,z0>=h.MotorSeat-1e-9?head:motorHole));if(z0>=-1e-9)foreach(var v in corners)holes.Add(z0<nutTop-1e-9?CadLoop.Polygon(RadialHex(v.X,v.Y,nutAF+2*Fit)):C(v.X,v.Y,(motorBolt+2*Fit)/2));basePart.Sections.Add(new CadSection(z0,z1,z0<-1e-9?adapterSquare:square,holes));}}
   basePart.Note="Задняя опора "+BearingCatalog.Describe(new[]{p.MicroJournal,p.ModelInputBearingD,p.ModelInputBearingB})+" вставляется в гнездо снизу и упирается в буртик; под буртиком проходит адаптер к фланцу мотора.";

   var ring=Part("MICRO_PTK_RING","Micro ПТК: неподвижное кольцо с "+r.Z2+" впадинами","housing",ringColor);
   ring.Sections.Add(new CadSection(tb,h.Work,square,withMotor(new[]{CadLoop.Polygon(r.Gear2)},motorHole)));ring.Sections.Add(new CadSection(h.Work,h.Bearing,square,withMotor(new[]{C(0,0,ledge)},motorHole)));
   ring.Note="Профиль впадин — нормальная огибающая движения шарика (WaveFastModel), зазор "+Engine.F(p.Clearance)+" мм по нормали. На верхний уступ (отверстие Ø"+Engine.F(2*ledge)+") ложится наружное кольцо опоры выхода.";

   var cap=Part("MICRO_PTK_CAP","Micro ПТК: крышка — гнездо опоры выхода и упор","housing",plastic);
   var capLevels=new[]{h.Bearing,h.Bearing+largeB,h.Seat,h.Top}.Distinct().OrderBy(z=>z).ToArray();for(int j=0;j<capLevels.Length-1;j++){double z0=capLevels[j],z1=capLevels[j+1];if(z1-z0<1e-7)continue;cap.Sections.Add(new CadSection(z0,z1,square,withMotor(new[]{C(0,0,z0<h.Bearing+largeB-1e-7?largeOR:lipHole)},z0>=h.Seat-1e-7?head:motorHole)));}
   cap.Note="Крышка надевается сверху на опору "+Engine.F(2*largeR)+"×"+Engine.F(2*largeOR)+"×"+Engine.F(largeB)+", буртик Ø"+Engine.F(2*lipHole)+" держит наружное кольцо. "+(corner?"Основание, кольцо и крышку стягивают 4 угловых винта M3 с гайками в основании.":"Основание, кольцо и крышка стягиваются четырьмя винтами мотора M3.");

   Bearing("INPUT_REAR_BEARING","Micro ПТК: задняя опора входа "+BearingCatalog.Describe(new[]{p.MicroJournal,p.ModelInputBearingD,p.ModelInputBearingB})+"",0,0,2*J,2*smallR,0,smallB);

   // Вход: шейка Ø7 в задней опоре, эксцентрик (генератор волны), шейка передней опоры. Печатается, надевается на вал мотора с лыской.
   var input=new CadPart("wave_input","Micro ПТК: входной вал с эксцентриком e="+Engine.F(e)+" мм","gear",camColor);model.Parts.Add(input);double ext=p.ModelShaftExtension;
   input.Sections.Add(new CadSection(-ext,tb+g,C(0,0,J),new[]{C(0,0,p.Shaft/2)}));input.Sections.Add(new CadSection(tb+g,h.Work,C(0,e,cam),new[]{C(0,0,p.Shaft/2)}));input.Sections.Add(new CadSection(h.Work,h.Disc+smallB,C(0,0,J),new[]{C(0,0,p.Shaft/2)}));MicroShaftBore(input);
   input.Note="Эксцентрик R"+Engine.F(cam)+" со смещением "+Engine.F(e)+" мм катит шарики по впадинам кольца. Отверстие под вал мотора Ø"+Engine.F(p.Shaft+2*p.ShaftClearance)+" с лыской "+Engine.F(p.ShaftFlat+p.ShaftClearance)+" мм от оси.";

   double zBall=tb+T/2;for(int i=0;i<(int)r.Z1;i++){var c=WaveFastModel.BallCentre(p,i,0);model.Parts.Add(BearingDetail.Ball("wave_ball"+i,"Micro ПТК: рабочий шарик Ø"+Engine.F(D)+" №"+(i+1),c.X,c.Y,zBall,D/2));}

   // Выход: диск над кольцом, уступ под внутреннее кольцо опоры, ступица Ø30 с 6 отверстиями; перемычки сепаратора печатаются заодно с диском.
   var output=new CadPart("wave_output","Micro ПТК: выходной сепаратор со ступицей","gear",outColor);model.Parts.Add(output);double holeR=1.25,holePitch=p.OutputRadius>0?p.OutputRadius:10.75;var mount=Positions(6,holePitch,Math.PI/6);double holeZ=h.HubTop-5;
   var outLevels=new[]{h.Disc,h.Shoulder,h.Bearing,h.Disc+smallB,holeZ,h.HubTop}.Distinct().OrderBy(z=>z).ToArray();
   for(int j=0;j<outLevels.Length-1;j++){double z0=outLevels[j],z1=outLevels[j+1];if(z1-z0<1e-7)continue;var holes=new List<CadLoop>{C(0,0,z0<h.Disc+smallB-1e-7?smallR:raceLip)};if(z0>=holeZ-1e-7)holes.AddRange(mount.Select(v=>C(v.X,v.Y,holeR)));output.Sections.Add(new CadSection(z0,z1,C(0,0,z0<h.Shoulder-1e-7?disc:z0<h.Bearing-1e-7?shoulder:largeR),holes));}
   output.Note="Сепаратор вращается в обратную сторону со скоростью n/"+r.Z1+". Снизу в ступице гнездо передней опоры "+BearingCatalog.Describe(new[]{p.MicroJournal,p.ModelInputBearingD,p.ModelInputBearingB})+" (входной вал), сверху 6 отверстий Ø"+Engine.F(2*holeR)+" на Ø"+Engine.F(2*holePitch)+" под нагрузку (нарезать M3 или саморез). Центральное отверстие пропускает вал мотора.";
   double rin=MicroPtkPreset.WebInner(p),rout=MicroPtkPreset.WebOuter(p),w=MicroPtkPreset.SlotHalf(p);int nz=(int)r.Z1;
   for(int k=0;k<nz;k++){double a0=Math.PI/2-Engine.Tau*k/nz,a1=a0-Engine.Tau/nz;/* окно k — на луче a0, окно k+1 — на a1 (по часовой) */double o0=a0-Math.Asin(w/rout),o1=a1+Math.Asin(w/rout),i0=a0-Math.Asin(w/rin),i1=a1+Math.Asin(w/rin);var pts=new List<PointF>();for(int s=0;s<=8;s++)pts.Add(Engine.Polar(rout,o0+(o1-o0)*s/8));for(int s=8;s>=0;s--)pts.Add(Engine.Polar(rin,i0+(i1-i0)*s/8));
    var web=new CadPart("wave_output_web"+(k+1),"Micro ПТК: перемычка сепаратора "+(k+1)+" (печатается с выходом)","gear",outColor){PrintWith=output.Id};web.Sections.Add(new CadSection(tb+g,h.Disc,CadLoop.Polygon(pts.ToArray()),null));model.Parts.Add(web);}

   Bearing("INPUT_FRONT_BEARING","Micro ПТК: передняя опора входа "+BearingCatalog.Describe(new[]{p.MicroJournal,p.ModelInputBearingD,p.ModelInputBearingB})+"",0,0,2*J,2*smallR,h.Disc,smallB);Bearing("OUTPUT_BEARING","Micro ПТК: опора выхода "+Engine.F(2*largeR)+"×"+Engine.F(2*largeOR)+"×"+Engine.F(largeB),0,0,2*largeR,2*largeOR,h.Bearing,largeB);

   if(!corner)foreach(var v in motor)MicroFastener("MOTOR_SCREW","Micro ПТК: винт M"+motorBolt+"×"+Engine.F(h.ScrewLength)+" (DIN 912) — стягивает крышку, кольцо и основание с мотором",v.X,v.Y,h.Seat,h.ScrewLength,motorBolt);
   else{foreach(var v in motor)MicroFastener("MOTOR_SCREW","Micro ПТК: винт мотора M"+motorBolt+"×"+Engine.F(h.MotorLength)+" (DIN 912) — основание к мотору",v.X,v.Y,h.MotorSeat,h.MotorLength,motorBolt);
    foreach(var v in corners){MicroFastener("HOUSING_BOLT","Micro ПТК: угловой винт M"+motorBolt+"×"+Engine.F(h.ScrewLength)+" (DIN 912) — стягивает крышку, кольцо и основание",v.X,v.Y,h.Seat,h.ScrewLength,motorBolt);Extrude("HOUSING_NUT","Гайка M3 (ISO 4032, "+Engine.F(nutAF)+" под ключ)","fastener",steel,CadLoop.Polygon(RadialHex(v.X,v.Y,nutAF)),0,nutH,C(v.X,v.Y,1.5));}}

   foreach(var part in model.Parts.Where(q=>q.Reference))foreach(var s in part.Sections){s.Bottom-=a;s.Top-=a;}

   model.Notes.Add("Micro ПТК — самостоятельная компоновка в квадрате "+Engine.F(MicroPtkPreset.Size(p))+" мм. Порядок сборки: "+(corner?"основание на мотор (4 винта M3×"+Engine.F(h.MotorLength)+", головки в основании) → гайки углов в гнёзда снизу плиты (снаружи адаптера) → ":"")+"задняя опора в основание снизу → входной вал → кольцо на основание → шарики во впадины → выход с передней опорой → опора "+Engine.F(2*largeR)+"×"+Engine.F(2*largeOR)+"×"+Engine.F(largeB)+" на ступицу сверху → крышка → "+(corner?"4 угловых винта M3×"+Engine.F(h.ScrewLength)+" в гайки.":"4 винта M3×"+Engine.F(h.ScrewLength)+" в мотор (в резьбе мотора "+Engine.F(h.ScrewLength-a-h.Seat)+" мм)."));
   model.Notes.Add("Шарики Ø"+Engine.F(D)+" лежат между эксцентриком и впадинами кольца, по оси — между основанием и диском выхода (зазор "+Engine.F(T-D)+" мм на пару). Нагрузочная способность, износ впадин, люфт и КПД не рассчитаны; профиль и посадки нужно проверить печатью.");
  }
 }
}
