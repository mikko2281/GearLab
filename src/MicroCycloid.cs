using System;using System.Linq;using System.Drawing;using System.Collections.Generic;

namespace GearLab {

 public static partial class MicroPreset {

  public const string Source="https://www.sweepdynamics.com/products/7960572428322";

  public static Parameters Starter(){var p=new Parameters();Configure(p);p.AutoFit=true;Engine.FitOverall(p);return p;}

  public static void Configure(Parameters p){p.SeatAllowance=.15;p.ThrustMu=.003;p.AxialForce=0;p.Kind=0;p.CycloidLayout=1;p.MotorPreset=5;p.RingOutput=true;p.IntegratedRing=true;p.RingBridge=0;p.Ratio=20;p.Overall=42;p.Wall=3;p.Radius=17;p.Roller=2;p.Eccentric=.4;p.Clearance=.06;p.Web=.8;p.Discs=2;p.Thickness=3.5;p.DiscGap=.3;p.OutputPins=6;p.OutputPin=5;p.OutputRadius=10.76;p.BearingSimulation=true;p.BearingInner=8;p.Bore=12;p.BearingWidth=3.5;p.BallDiameter=1.2;p.BallCount=9;p.MotorFrame=42.3;p.MotorMount=31;p.MotorPilot=22;p.MotorHole=3.3;p.MotorLength=39;p.Shaft=5;p.ShaftFlat=MotorStepModel.NemaFlat;p.ShaftClearance=MotorStepModel.PrintClearance;p.ModelCover=4;p.ModelFlange=2;p.ModelGap=.15;p.ModelBolt=3;p.ModelBoltCount=6;p.ModelShaftExtension=2;p.ModelInputBearingD=13;p.ModelInputBearingB=4;p.ModelCaseInner=30;p.ModelCaseOuter=37;p.ModelCaseBearingB=4;p.ModelRollerAxle=1;p.MicroFrontExtension=.5;p.MicroJournal=7;p.MicroRollerLength=10;p.MicroAdapterHeight=5;}

  public static double BodyHeight(Parameters p){return Drive710.Extra(p)+2*p.ModelCover+2*p.ModelCaseBearingB+p.Discs*Math.Max(p.Thickness,p.BearingWidth)+(p.Discs-1)*p.DiscGap+4*p.ModelGap+Fasteners.HeadHeight(p.ModelBolt);}

 }

 public sealed partial class CadBuilder {

  CadLoop MicroSquare(double size){double h=size/2,chamfer=Math.Min(2.5,size*.06);return CadLoop.Polygon(new[]{new PointF((float)(-h+chamfer),(float)-h),new PointF((float)(h-chamfer),(float)-h),new PointF((float)h,(float)(-h+chamfer)),new PointF((float)h,(float)(h-chamfer)),new PointF((float)(h-chamfer),(float)h),new PointF((float)(-h+chamfer),(float)h),new PointF((float)-h,(float)(h-chamfer)),new PointF((float)-h,(float)(-h+chamfer))});}

  void MicroFastener(string code,string label,double x,double y,double seat,double length,double diameter){var bolt=Part(code,label,"fastener",Color.FromArgb(54,64,75));bolt.Sections.Add(new CadSection(seat-length,seat,C(x,y,diameter/2),null));double headR=Fasteners.HeadDiameter(diameter)/2,headH=Fasteners.HeadHeight(diameter);bolt.Sections.Add(new CadSection(seat,seat+.5,C(x,y,headR),null));bolt.Sections.Add(new CadSection(seat+.5,seat+headH,C(x,y,headR),new[]{CadLoop.Polygon(Hex(x,y,diameter*2/3))}));bolt.Note="Условный винт с шестигранным гнездом, без резьбы. Головка утоплена заподлицо; длина рассчитана для этой компоновки.";}

  // 7.0.7: отверстие эксцентрикового вала под вал мотора — с зазором для печати и лыской по валу NEMA 17 из STEP.
  // Начало лыски на валу мотора: MotorStepModel.FlatStart от торца; ниже вал круглый, поэтому и отверстие там круглое.
  public static CadLoop ShaftBoreLoop(double radius,double flat){if(flat<=0||flat>=radius)return CadLoop.Round(0,0,radius);double a=Math.Acos(flat/radius);var pts=new List<PointF>();int n=48;for(int i=0;i<=n;i++){double t=a+(2*Math.PI-2*a)*i/n;pts.Add(new PointF((float)(radius*Math.Cos(t)),(float)(radius*Math.Sin(t))));}return CadLoop.Polygon(pts.ToArray());}
  void MicroShaftBore(CadPart shaft){double r=p.Shaft/2+Math.Max(0,p.ShaftClearance);var round=C(0,0,r);if(p.ShaftFlat<=0){foreach(var s in shaft.Sections)s.Holes=s.Holes.Select(h=>h.Circle&&Math.Abs(h.X)<1e-9&&Math.Abs(h.Y)<1e-9&&Math.Abs(h.R-p.Shaft/2)<1e-9?round:h).ToList();return;}
   double split=-p.MicroAdapterHeight+MotorStepModel.NemaFlatStart;var d=ShaftBoreLoop(r,p.ShaftFlat+Math.Max(0,p.ShaftClearance));var list=new List<CadSection>();
   foreach(var s in shaft.Sections){Func<double,double,CadLoop,CadSection> make=(lo,hi,bore)=>new CadSection(lo,hi,s.Outer,s.Holes.Select(h=>h.Circle&&Math.Abs(h.X)<1e-9&&Math.Abs(h.Y)<1e-9&&Math.Abs(h.R-p.Shaft/2)<1e-9?bore:h));
    if(s.Top<=split+1e-9)list.Add(make(s.Bottom,s.Top,round));else if(s.Bottom>=split-1e-9)list.Add(make(s.Bottom,s.Top,d));else{list.Add(make(s.Bottom,split,round));list.Add(make(split,s.Top,d));}}
   shaft.Sections.Clear();shaft.Sections.AddRange(list);}
  // 7.0.10: шестигранник, повёрнутый гранью к оси редуктора (для гнёзд гаек средних болтов).
  PointF[] RadialHex(double x,double y,double flat){double radius=flat/Math.Sqrt(3),turn=Math.Atan2(y,x)+Math.PI/6;return Enumerable.Range(0,6).Select(i=>Engine.Polar(radius,turn+Engine.Tau*i/6)).Select(v=>new PointF((float)(v.X+x),(float)(v.Y+y))).ToArray();}
  void MicroCycle(){

   bool planet=p.Kind==3;if(!Fasteners.Standard(MicroSplit.Bolt(p)))throw new Exception("Micro: болты разъёмного корпуса — стандартный размер M2/M2,5/M3/M4, задано M"+Engine.F(MicroSplit.Bolt(p))+".");/* 7.0.12: Micro планетарный — тот же каркас, в рабочем поясе солнце, 3 сателлита и венец */
   if(planet&&(p.Planets!=3||p.OutputPins!=6||!p.BearingSimulation))throw new Exception("Micro планетарный: 3 сателлита, 6 стяжек и размеры подшипников.");if(!planet&&(!p.RingOutput||p.Discs!=2||!p.BearingSimulation))throw new Exception("Micro: нужны два диска, выход наружного кольца и размеры подшипников.");

   double g=p.ModelGap,t=p.ModelCover,layer=Math.Max(p.Thickness,p.BearingWidth),packet=2*layer+p.DiscGap,outer=Math.Max(p.Radius+p.Roller/2+p.Wall,p.Overall/2)/* 7.0.21: квадрат = габарит */,largeD=p.ModelCaseInner>0?p.ModelCaseInner:30,largeOD=p.ModelCaseOuter>0?p.ModelCaseOuter:largeD+7,largeB=p.ModelCaseBearingB,hubR=largeD/2;

   double rear=t+g,rearEnd=rear+largeB,work=rearEnd+g,end=work+packet,front=end+g,frontEnd=front+largeB,shellTop=frontEnd+g+Fasteners.HeadHeight(p.ModelBolt)-g,topZ=shellTop+g+Drive710.Extra(p),top=topZ+t,rollerBottom=work+(packet-p.MicroRollerLength)/2,rollerTop=rollerBottom+p.MicroRollerLength,boltHead=Fasteners.HeadHeight(p.ModelBolt),nutH=Fasteners.NutHeight(p.ModelBolt),motorBolt=Drive710.Is23(p)?4:p.MotorHole>=4.5?5:3,motorHead=Drive710.Is23(p)?Fasteners.HeadHeight(4):.7*motorBolt,nutAF=Fasteners.NutAF(p.ModelBolt);if(!Fasteners.Standard(p.ModelBolt))throw new Exception("Micro: средние болты (стяжки) — стандартный размер: "+Fasteners.List()+". Задано M"+Engine.F(p.ModelBolt)+".");

   if(p.MicroJournal<=p.Shaft+2*p.Web||!planet&&p.MicroJournal+2*p.Eccentric>=p.BearingInner||p.ModelInputBearingD<=p.MicroJournal)throw new Exception("Micro: проверьте Ø шейки входа, моторного вала и эксцентрика. Шейка должна помещаться в опоре и внутри смещённой шейки диска.");

   if(p.ModelInputBearingB>t+largeB||p.ModelInputBearingB>largeB||!planet&&p.Bore<=p.BearingInner)throw new Exception("Micro: входные опоры не помещаются по оси либо неверны размеры подшипника диска.");

   if(largeOD<=largeD||largeOD/2+Seat740+p.Web>=outer||hubR<=p.OutputRadius+p.OutputPin/2+Fit+p.Web)throw new Exception("Micro: крупная опора/ступица не вмещает втулки средних болтов. Радиус пальцев не больше "+Engine.F(MicroPreset.TieBoltMaxRadius(p))+" мм.");

   if(p.OutputRadius-nutAF/2-Fit<p.ModelInputBearingD/2+Seat740+p.Web-1e-9)throw new Exception("Micro: гнёзда гаек M"+Engine.F(p.ModelBolt)+" пересекают центральную опору. Радиус пальцев не меньше "+Engine.F(Math.Ceiling(MicroPreset.TieBoltMinRadius(p)*100-1e-6)/100)+" мм (включите автоподбор).");

   if(p.MicroRollerLength<packet||rollerBottom<t||rollerTop>topZ||p.OutputPin<=p.ModelBolt+2*Fit)throw new Exception("Micro: длина втулок должна перекрывать оба диска и помещаться между плитами; Ø втулки должен быть больше болта.");

   if(t<=Math.Max(nutH,boltHead)+g||hubR+g>=p.Radius-p.Roller/2)throw new Exception("Micro: увеличьте толщину плит либо уменьшите ступицу крупной опоры относительно кольца зацепов.");

   if(p.MotorFrame>0&&p.MicroAdapterHeight<2+p.ModelShaftExtension+g)throw new Exception("Micro: для моторного бурта и выступа входа нужна высота адаптера не менее "+Engine.F(2+p.ModelShaftExtension+g)+" мм. Без мотора можно задать 0.");

   if(p.MotorFrame>0&&p.MotorMount+p.MotorHole+2*p.Web>2*outer)throw new Exception("Micro: отверстия NEMA не помещаются на квадратном основании.");

   if(!planet&&p.IntegratedRing&&IntegratedRing.Solid(p)){string why=IntegratedRing.SolidProblem(r);if(why!=null)model.Notes.Add("Сплошные зацепы для этой геометрии невозможны, использованы зацепы на перемычках: "+why);}if(!planet&&p.IntegratedRing&&!IntegratedRing.ClearsBridges(r,72))throw new Exception("Micro: диск задевает связки зацепов. Уменьшите ширину связки или эксцентриситет.");

   Color plastic=Color.FromArgb(221,103,39);var pins=Positions(p.OutputPins,p.OutputRadius,0);var ringPins=Positions(r.Pins,p.Radius,0);var motor=MotorPositions();var square=MicroSquare(2*outer);var adapterSquare=MicroSquare(Math.Min(2*outer,Drive710.Is23(p)?57:MicroSize.Base));/* 7.0.23: под круглым вращающимся корпусом плита основания — круг по опоре, а не квадрат во весь габарит */double plateR=Math.Min(outer,Math.Max(Drive710.Is23(p)?39.8:28.2,largeOD/2+2));var plateLoop=Lid770.Active(p)?C(0,0,outer+11):2*outer<=MicroSize.Base+1e-6||outer<28.2?square:C(0,0,plateR);/* 7.0.22: крепление к NEMA 17 (адаптер) всегда 42 мм, растёт только блок редуктора */var basePart=Part("MICRO_FIXED_BASE","Micro: основание и ступица мотора","fixed",plastic);

   double motorSeat=t-motorHead;var levels=new[]{-p.MicroAdapterHeight,Drive710.Is23(p)?-p.MicroAdapterHeight+.65:0.0,0.0,Math.Min(nutH,motorSeat),Math.Max(nutH,motorSeat),t,rollerBottom,rearEnd}.Distinct().OrderBy(z=>z).ToArray();

   for(int j=0;j<levels.Length-1;j++){double a=levels[j],b=levels[j+1];if(b-a<1e-7)continue;bool adapter=a<0,plate=a<t;var holes=new List<CadLoop>{C(0,0,adapter?(Drive710.Is23(p)&&a< -p.MicroAdapterHeight+.64?20+g:Math.Max(Math.Min(hubR,15),p.MotorPilot/2+g)):p.ModelInputBearingD/2+Seat740)};/* 7.0.21: при крупной опоре адаптер не шире прежнего (винты мотора ±15,5) */

    if(!adapter){foreach(var v in pins){if(a<nutH-1e-7)holes.Add(CadLoop.Polygon(RadialHex(v.X,v.Y,nutAF+2*Fit)));else holes.Add(C(v.X,v.Y,a>=rollerBottom-1e-7?p.OutputPin/2+Fit:(p.ModelBolt+2*Fit)/2));}}

    if(plate)holes.AddRange(At(motor,!adapter&&a>=motorSeat-1e-7?motorBolt*1.84+2*Fit:Math.Max(p.MotorHole,motorBolt+2*Fit)));

    basePart.Sections.Add(new CadSection(a,b,adapter?adapterSquare:plate?plateLoop:C(0,0,hubR),holes));

   }

   basePart.Note="Самостоятельная параметрическая компоновка. Квадратное основание с фасками, карманы гаек, моторный адаптер; нижний габарит задаёт высота адаптера.";

   var topPart=Part("MICRO_FIXED_FRONT","Micro: круглая неподвижная торцевая плита","fixed",plastic);double bore=p.ModelInputBearingD/2+Seat740;double lipZ=frontEnd+Math.Max(g,.25);var frontLevels=new[]{front,rollerTop,frontEnd+g,lipZ,Drive710.Extra(p)>0?shellTop+.25:topZ,topZ,top-boltHead,top}.Distinct().OrderBy(z=>z).ToArray();for(int j=0;j<frontLevels.Length-1;j++){double a=frontLevels[j],b=frontLevels[j+1];var holes=new List<CadLoop>{C(0,0,a>=frontEnd+g-1e-7?(p.MicroJournal+2*Fit)/2:bore)};holes.AddRange(At(pins,a<rollerTop-1e-7?p.OutputPin+2*Fit:a>=top-boltHead-1e-7?Fasteners.HeadDiameter(p.ModelBolt)+2*Fit:p.ModelBolt+2*Fit));topPart.Sections.Add(new CadSection(a,b,C(0,0,a>=topZ-1e-7?outer-.5:Drive710.Extra(p)>0&&a>=shellTop+.25-1e-7?p.AxialD/2-Math.Max(.1,Seat740):a>=lipZ-1e-7?largeOD/2-g:hubR),holes));}

   var shell=Part("MICRO_CASE_WALL",planet?"Micro: вращающийся корпус с внутренним венцом z="+r.Z2:"Micro: вращающийся корпус "+(p.IntegratedRing?"со встроенными зацепами":"с отдельными роликами"),"housing",plastic);var pinHoles=At(ringPins,p.ModelRollerAxle);Action<double,double,CadLoop,bool> section=(a,b,hole,axles)=>shell.Sections.Add(new CadSection(a,b,C(0,0,outer),new[]{hole}.Concat(axles?pinHoles:new CadLoop[0])));

   // 7.0.8 (по распечатке пользователя): у вращающегося корпуса нет буртиков 0,15 мм у дисков и верхней губы над опорой —
   // они перекрывали неподвижные внутренние кольца опор и запирали верхнюю опору и диски (собрать было нельзя).
   // Посадка верхней опоры идёт до верхнего торца; осевой упор опоры даёт губа неподвижной торцевой плиты.
   section(rear,rearEnd,C(0,0,largeOD/2+Seat740),false);if(planet)section(rearEnd,front,CadLoop.Polygon(Engine.Transform(r.Gear2,0,0,Engine.RingInitial(r))),false);else if(p.IntegratedRing)section(rearEnd,front,IntegratedRing.Opening(r),false);else{section(rearEnd,work,C(0,0,hubR+g),true);section(work,end,C(0,0,p.Radius+p.Roller/2+p.Clearance),false);section(end,front,C(0,0,hubR+g),true);}section(front,shellTop,C(0,0,largeOD/2+Seat740),false);bool splitCase=MicroSplitCase(shell,rear,rearEnd,front,shellTop,outer,largeOD/2+Seat740,plastic,steel);/* 7.0.25 */

   if(Drive710.Extra(p)>0){
    if(p.AxialD<largeOD+.2||p.AxialOuter<=p.AxialD+2||p.AxialWidth<1||p.AxialOuter>2*outer-2)
     throw new Exception("Упорная опора: d должен превышать наружный диаметр радиальной опоры на 0,2 мм, D — меньше габарита минимум на 2 мм.");
    Bearing("AXIAL_SUPPORT","Упорный подшипник "+Engine.F(p.AxialD)+"×"+Engine.F(p.AxialOuter)+"×"+Engine.F(p.AxialWidth),0,0,p.AxialD,p.AxialOuter,shellTop,p.AxialWidth);
    model.Notes.Add("Упорная опора между выходным корпусом и неподвижной плитой. Параметрическая модель, центрирование по торцевой плите, фиксация и нагрузка требуют проверки.");
   }
   if(Lid770.Active(p))BuildLid770(basePart,topPart,shell,outer,t,shellTop,top);else shell.Note="Выход — корпус; крупные опоры стоят по краям рабочего пакета. Зацепы объединены только со средним осевым поясом, посадки опор сохранены круглыми.";

   Bearing("INPUT_REAR_BEARING","Micro: задняя опора входа",0,0,p.MicroJournal,p.ModelInputBearingD,0,p.ModelInputBearingB);Bearing("INPUT_FRONT_BEARING","Micro: передняя опора входа",0,0,p.MicroJournal,p.ModelInputBearingD,front,p.ModelInputBearingB);

   Bearing("CASE_BEARING_1","Micro: нижняя опора корпуса",0,0,largeD,largeOD,rear,largeB);Bearing("CASE_BEARING_2","Micro: верхняя опора корпуса",0,0,largeD,largeOD,front,largeB);

   CadPart shaft;double last=-p.ModelShaftExtension;if(planet){shaft=Part("SUN_SHAFT","Micro: входной вал с солнцем z="+r.Z1,"shaft",steel);double sunRoot=p.Module*(r.Z1-2.5)/2,neck=Math.Min(p.MicroJournal/2,sunRoot)-.05;bool needNeck=sunRoot<p.MicroJournal/2;/* шейка-переход: контуры шейки и солнца должны быть вложены */shaft.Sections.Add(new CadSection(last,needNeck?work-g:work,C(0,0,p.MicroJournal/2),new[]{C(0,0,p.Shaft/2)}));if(needNeck)shaft.Sections.Add(new CadSection(work-g,work,C(0,0,neck),new[]{C(0,0,p.Shaft/2)}));shaft.Sections.Add(new CadSection(work,end,CadLoop.Polygon(r.Gear1),new[]{C(0,0,p.Shaft/2)}));last=end;if(needNeck){shaft.Sections.Add(new CadSection(end,end+g,C(0,0,neck),new[]{C(0,0,p.Shaft/2)}));last=end+g;}
    var pp=Positions(p.Planets,p.OutputRadius,0);for(int j=0;j<p.Planets;j++){var v=pp[j];Extrude("MICRO_PLANET_"+(j+1),"Micro: сателлит "+(j+1)+" z="+r.Zp+" на ролике Ø"+Engine.F(p.OutputPin),"gear",j%2==0?Color.FromArgb(186,194,204):Color.FromArgb(142,155,170),CadLoop.Polygon(Engine.Transform(r.PlanetGear,v.X,v.Y,Engine.PlanetAngle(r,0,j))),work,packet,C(v.X,v.Y,p.OutputPin/2+Fit));}}
   else{shaft=Part("ECCENTRIC_SHAFT","Micro: полый эксцентриковый входной вал","shaft",steel);
for(int j=0;j<2;j++){double x=j==0?p.Eccentric:-p.Eccentric,z=work+j*(layer+p.DiscGap),bearingZ=z+(layer-p.BearingWidth)/2;if(bearingZ>last)shaft.Sections.Add(new CadSection(last,bearingZ,C(0,0,p.MicroJournal/2),new[]{C(0,0,p.Shaft/2)}));shaft.Sections.Add(new CadSection(bearingZ,bearingZ+p.BearingWidth,C(x,0,p.BearingInner/2),new[]{C(0,0,p.Shaft/2)}));last=bearingZ+p.BearingWidth;var holes=new List<CadLoop>{C(x,0,p.Bore/2+Seat740)};holes.AddRange(pins.Select(v=>C(v.X+x,v.Y,r.Hole/2)));Extrude("CYCLOID_DISC_"+(j==0?"A":"B"),"Micro: циклоидальный диск "+(j==0?"A":"B"),"gear",j==0?Color.FromArgb(186,194,204):Color.FromArgb(142,155,170),CadLoop.Polygon(Engine.Transform(r.Profile,x,0,j==0?0:-Math.PI/r.Lobes)),z+(layer-p.Thickness)/2,p.Thickness,holes.ToArray());Bearing("ECCENTRIC_BEARING_"+(j+1),"Micro: опора диска",x,0,p.BearingInner,p.Bore,bearingZ,p.BearingWidth);}}

   shaft.Sections.Add(new CadSection(last,top+p.MicroFrontExtension,C(0,0,p.MicroJournal/2),new[]{C(0,0,p.Shaft/2)}));MicroShaftBore(shaft);shaft.Note=p.ShaftFlat>0?"Печатный эксцентриковый вал надевается на вал мотора: отверстие Ø"+Engine.F(p.Shaft+2*p.ShaftClearance)+" с лыской "+Engine.F(p.ShaftFlat+p.ShaftClearance)+" мм от оси (зазор "+Engine.F(p.ShaftClearance)+" мм на сторону): лыска вала мотора упирается в лыску отверстия и вращает вал. Первые "+Engine.F(MotorStepModel.NemaFlatStart)+" мм от торца мотора отверстие круглое — там у вала NEMA 17 лыски нет.":"Внешняя шейка опор отличается от Ø моторного вала. Полость под вал мотора; способ фиксации и реальная длина зацепления не назначены.";

   double tieLength=Math.Ceiling((top-boltHead+.1)/5)*5;{/* 7.0.23: длина стяжки — стандартная из ряда, которая проходит гайку и не заходит в зону бурта мотора; иначе — целая, по месту */double need=top-boltHead+.1,room=top-boltHead+p.MicroAdapterHeight-2-g;var std=new[]{8.0,10,12,14,16,18,20,22,25,28,30,35,40,45,50,55,60};double fitStd=std.FirstOrDefault(l=>l>=need&&(p.MotorFrame<=0||l<=room));tieLength=fitStd>0?fitStd:Math.Max(Math.Ceiling(need),tieLength>room&&p.MotorFrame>0?Math.Ceiling(need):tieLength);}if(p.MotorFrame>0&&p.OutputRadius-p.ModelBolt/2<p.MotorPilot/2&&top-boltHead-tieLength<-p.MicroAdapterHeight+2+g)throw new Exception("Micro: стяжки заходят в зону моторного бурта. Увеличьте адаптер или толщину плит; длину реального крепежа уточнить отдельно.");for(int k=0;k<pins.Count;k++){var v=pins[k];if(!planet)Tube("FIXED_HOLLOW_PIN","Micro: центральная втулка на M"+Engine.F(p.ModelBolt),"pin",steel,v.X,v.Y,p.OutputPin,p.ModelBolt,rollerBottom,p.MicroRollerLength);else if(k%2==0)Tube("PLANET_ROLLER","Micro: алюминиевый ролик M"+Engine.F(p.ModelBolt)+"×"+Engine.F(p.OutputPin)+"×"+Engine.F(p.MicroRollerLength)+" — ось сателлита","pin",Color.FromArgb(200,204,210),v.X,v.Y,p.OutputPin,p.ModelBolt,rollerBottom,p.MicroRollerLength);/* 7.0.13: вместо круглых стоек — сегменты водила, напечатанные заодно с основанием и плитой (см. ниже) */MicroFastener("FRAME_TIE_ROD","Micro: стяжной винт M"+Engine.F(p.ModelBolt)+"×"+Engine.F(tieLength),v.X,v.Y,top-boltHead,tieLength,p.ModelBolt);Extrude("FRAME_NUT","Гайка M"+Engine.F(p.ModelBolt)+" (ISO 4032, "+Engine.F(nutAF)+" под ключ)","fastener",steel,CadLoop.Polygon(RadialHex(v.X,v.Y,nutAF)),0,nutH,C(v.X,v.Y,p.ModelBolt/2));}

   foreach(var v in motor){double length=Math.Ceiling((p.MicroAdapterHeight+motorSeat+3)/2)*2;MicroFastener("MOTOR_SCREW","Micro: винт мотора M"+Engine.F(motorBolt)+"×"+Engine.F(length)+" · не зависит от крепежа корпуса",v.X,v.Y,motorSeat,length,motorBolt);}

   if(!planet&&!p.IntegratedRing)foreach(var v in ringPins){Tube("RING_ROLLER","Micro: отдельный ролик кольца","roller",steel,v.X,v.Y,p.Roller,p.ModelRollerAxle,work,packet);Tube("ROLLER_AXLE","Micro: ось ролика кольца","pin",steel,v.X,v.Y,p.ModelRollerAxle,0,rearEnd,front-rearEnd);}

   foreach(var part in model.Parts.Where(q=>q.Reference))foreach(var s in part.Sections){s.Bottom-=p.MicroAdapterHeight;s.Top-=p.MicroAdapterHeight;}

   if(planet){double zm=(work+end)/2,rs=p.Module*r.Z1/2,rp=p.Module*r.Zp/2,rr=p.Module*r.Z2/2,tb=Math.Tan(p.HelixAngle*Math.PI/180);
    // 7.0.13: сегменты неподвижного водила между сателлитами — нижние печатаются заодно с основанием, верхние — с торцевой плитой.
    double rho=p.Module*(r.Zp+2)/2+MicroPlanetPreset.SegmentGap,rin=p.Module*(r.Z1+2)/2+MicroPlanetPreset.SegmentGap,rout=Math.Min(p.Module*(r.Z2-2)/2-MicroPlanetPreset.SegmentGap,hubR);var low=new List<CadPart>();var high=new List<CadPart>();
    for(int k=0;k<p.Planets;k++){double theta=Engine.Tau*(k+.5)/p.Planets;var poly=CadLoop.Polygon(MicroPlanetPreset.CarrierSegment(p.OutputRadius,rho,rin,rout,theta,Engine.Tau/p.Planets));var hole=C(p.OutputRadius*Math.Cos(theta),p.OutputRadius*Math.Sin(theta),p.ModelBolt/2+Fit);
     var lo=Part("CARRIER_SEGMENT_LOW_"+(k+1),"Micro: нижний сегмент водила "+(k+1)+" (печатается с основанием)","fixed",plastic);lo.Sections.Add(new CadSection(rearEnd,zm,poly,new[]{hole}));lo.PrintWith=basePart.Id;low.Add(lo);var hi=Part("CARRIER_SEGMENT_HIGH_"+(k+1),"Micro: верхний сегмент водила "+(k+1)+" (печатается с плитой)","fixed",plastic);hi.Sections.Add(new CadSection(zm,front,poly,new[]{hole}));hi.PrintWith=topPart.Id;high.Add(hi);}
    basePart.Note="Нижняя половина неподвижного водила: 3 сегмента между сателлитами напечатаны заодно с основанием; стыкуются с верхними сегментами плиты на Z "+Engine.F(zm)+" и стягиваются средними болтами.";topPart.Note="Верхняя половина неподвижного водила: 3 сегмента заодно с плитой.";
    double zLift=r.MicroStages.Count>0?MicroLowerStages(basePart,topPart,shaft,plastic,steel,t,nutH):0;zm+=zLift;/* 7.0.14: нижние ступени */
    // 7.0.13: косой зуб — солнце правого наклона, сателлиты и венец левого; каждое сечение — то же зацепление со сдвигом по дуге (z − zm)·tg β.
    if(tb>0){var sunLoop=shaft.Sections.First(q=>!q.Outer.Circle&&q.Outer.Points.Length>12).Outer;shaft.MeshOverride=SceneMesher.BuildTwisted(shaft,l=>l==sunLoop?tb/rs:0,0,0,zm);
     foreach(var pl in model.Parts.Where(q=>q.Id.Contains("MICRO_PLANET_"))){var o=pl.Sections[0].Outer;var c=pl.Sections[0].Holes[0];pl.MeshOverride=SceneMesher.BuildTwisted(pl,l=>l==o?-tb/rp:0,c.X,c.Y,zm);}
     var ringLoop=shell.Sections.Select(q=>q.Holes[0]).First(h=>!h.Circle);shell.MeshOverride=SceneMesher.BuildTwisted(shell,l=>l==ringLoop?-tb/rr:0,0,0,zm);}
    model.Notes.Add("Зуб: "+(tb>0?"косой β="+Engine.F(p.HelixAngle)+"° (солнце правое, сателлиты и венец левые; сателлиты вкручиваются при сборке; профиль — торцевой, нормальный модуль "+Engine.F(p.Module*Math.Cos(p.HelixAngle*Math.PI/180))+")":"прямой")+". Водило: 3 сегмента между сателлитами, половины напечатаны заодно с основанием и плитой и стягиваются средними болтами.");
    model.Notes.Add("Micro планетарный — самостоятельная компоновка по открытому описанию и BOM "+MicroPlanetPreset.Source+". Файлы оригинала не использовались; совпадение внутренних размеров не заявляется.");model.Notes.Add("Водило неподвижно: сателлиты z="+r.Zp+" вращаются на роликах, надетых на 3 стяжки; 3 другие стяжки проходят через сегменты водила между сателлитами. Солнце z="+r.Z1+" напечатано на входном валу, венец z="+r.Z2+" — в стенке вращающегося корпуса (выход), i="+Engine.F(r.Actual)+":1, обратное направление. Зубья прямые (у референса — косые).");return;}
   model.Notes.Add("Micro — самостоятельная компоновка по общедоступному референсу "+MicroPreset.Source+". Закрытые STEP/STL оригинала не использовались; совпадение внутренних размеров не заявляется.");

   if(!Lid770.Active(p))model.Notes.Add("Референс публикует 20:1 и 42×42×26 мм; наш номинальный пакет без адаптера/мотора и выступа снизу: "+Engine.F(2*outer)+" × "+Engine.F(2*outer)+" × "+Engine.F(top)+" мм. Полный размер с адаптером, валом и мотором показан отдельно.");

   if(!Lid770.Active(p))model.Notes.Add("По прежнему ТЗ и интерпретации фото принята схема с вращающимся корпусом; авторский чертёж референса не доступен. Основание, верхняя плита и центральные втулки закреплены. Вращается корпус; два диска имеют противоположные эксцентрики. Размеры опор по открытому BOM; шарики/дорожки не воспроизводятся.");

   model.Notes.Add("Длины винтов рассчитаны для этой компоновки: стяжки M"+Engine.F(p.ModelBolt)+"×"+Engine.F(tieLength)+"; крепление мотора зависит от высоты адаптера. Они могут отличаться от M3×20 / M3×8 референса. Не переносить заявленные оригиналом момент, КПД или люфт на эту модель.");

  }

 }

}

