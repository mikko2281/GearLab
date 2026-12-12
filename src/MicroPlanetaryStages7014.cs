using System;using System.Linq;using System.Drawing;using System.Collections.Generic;
namespace GearLab {
 // 7.0.14: многоступенчатый Micro-планетарный. Под выходной ступенью (водило неподвижно, выход — корпус) ставятся 1–2 ступени
 // с неподвижным венцом в кольце корпуса и вращающимся водилом: солнце 1 — на валу мотора, водило k несёт солнце k+1,
 // водило последней нижней ступени несёт вал солнца выходной ступени. Кольца нижних ступеней стянуты с основанием 4 винтами M2,5;
 // бывшее основание выходной ступени становится круглой «палубой» над ними.
 // 7.0.20: кольца ступеней, палуба и основание — квадрат 42 мм; их стягивают 4 длинных винта мотора M3 насквозь в резьбу мотора
 // (вместо M2,5 на тонкой стенке с гайками, замурованными в основании). Блок ступеней поднят: вал мотора 24 мм не упирается в водило.
 // Оси сателлитов нижних ступеней печатаются заодно с нижней половиной водила (стальные штифты не нужны).
 public sealed partial class CadBuilder {
  // Добавляет отверстие loop в детали part на высотах [z0, z1] (сечения при необходимости делятся).
  static void HoleRange(CadPart part,CadLoop loop,double z0,double z1){foreach(double z in new[]{z0,z1})Split(part,z);foreach(var s in part.Sections)if(s.Bottom>=z0-1e-9&&s.Top<=z1+1e-9)s.Holes.Add(loop);}
  static void Split(CadPart part,double z){for(int i=0;i<part.Sections.Count;i++){var s=part.Sections[i];if(z>s.Bottom+1e-7&&z<s.Top-1e-7){var a=new CadSection(s.Bottom,z,s.Outer,s.Holes);var b=new CadSection(z,s.Top,s.Outer,s.Holes);part.Sections[i]=a;part.Sections.Insert(i+1,b);return;}}}
  static void Shift(CadPart part,double dz){foreach(var s in part.Sections){s.Bottom+=dz;s.Top+=dz;}}
  // Возвращает сдвиг выходной ступени вверх (высоту основания и нижних ступеней).
  double MicroLowerStages(CadPart basePart,CadPart topPart,CadPart shaft,Color plastic,Color steel,double t,double nutH){
   var stages=r.MicroStages;double g=p.ModelGap,hs=MicroPlanetPreset.LowerHeight(p),Rb=MicroPlanetPreset.LowerBore,Rc=MicroPlanetPreset.LowerPlate,outer=MicroPlanetPreset.Outer(p);
   // 7.0.20: блок ступеней поднят на lift (вал мотора не упирается в водило, винт мотора — стандартной длины), стянут 4 винтами мотора насквозь.
   var stack=MicroPlanetPreset.StackScrew(p,stages.Count);double lift=stack[0],seat=stack[1],screwL=stack[2],zD=t+lift+stages.Count*hs;var square=MicroSquare(2*outer);
   double bolt=MicroPlanetPreset.StackBolt(p),headH=Fasteners.HeadHeight(bolt),headD=Fasteners.HeadDiameter(bolt),hole=Math.Max(p.MotorHole,bolt+2*Fit),lnutH=Fasteners.NutHeight(bolt),lnutAF=Fasteners.NutAF(bolt),bz=-p.MicroAdapterHeight;
   var motorAt=MotorPositions();bool motor=motorAt.Count>0;double half=(p.MotorMount>0?p.MotorMount:31)/2;
   var stackBolts=motor?motorAt:new List<PointF>{new PointF((float)-half,(float)-half),new PointF((float)-half,(float)half),new PointF((float)half,(float)-half),new PointF((float)half,(float)half)};
   Predicate<CadLoop> oldBolt=h=>h.Circle&&stackBolts.Any(v=>Math.Abs(v.X-h.X)<.001&&Math.Abs(v.Y-h.Y)<.001);
   Func<List<CadLoop>> boltHoles=()=>stackBolts.Select(v=>C(v.X,v.Y,hole/2)).ToList();
   // 1. Выходная ступень поднимается на zD; мотор и адаптер остаются на месте. Короткие винты мотора заменяются длинными (шаг 5).
   var original=basePart.Sections.Select(s=>new CadSection(s.Bottom,s.Top,s.Outer,s.Holes.ToList())).ToList();
   model.Parts.RemoveAll(q=>q.Id.Contains("MOTOR_SCREW"));foreach(var q in model.Parts.ToList()){if(q.Reference)continue;Shift(q,zD);}
   // 2. Бывшее основание → палуба: без адаптера, квадратная, с цековками головок винтов мотора.
   basePart.Sections.RemoveAll(s=>s.Bottom<zD-1e-9);foreach(var s in basePart.Sections){if(s.Top<=zD+t+1e-9)s.Outer=Lid770.Active(p)?C(0,0,outer+11):square;s.Holes.RemoveAll(oldBolt);}
   foreach(var v in stackBolts){HoleRange(basePart,C(v.X,v.Y,hole/2),zD,seat);HoleRange(basePart,C(v.X,v.Y,headD/2+Fit),seat,zD+t);}
   basePart.Label="Micro: палуба выходной ступени (основание корпуса, гнёзда гаек стяжек, опора входа, головки винтов мотора)";
   // 3. Новое квадратное основание на моторе: адаптер прежний, плита — с отверстием под вал мотора и сквозными отверстиями винтов мотора.
   var newBase=Part("MICRO_STACK_BASE","Micro: квадратное основание мотора под ступени","fixed",plastic);
   foreach(var s in original.Where(x=>x.Bottom<-1e-9))newBase.Sections.Add(new CadSection(s.Bottom,s.Top,s.Outer,s.Holes.Where(h=>!oldBolt(h)).Concat(boltHoles())));
   foreach(var s in original.Where(x=>x.Bottom>=-1e-9&&x.Top<=t+1e-9)){var holes=new List<CadLoop>{C(0,0,p.Shaft/2+1)};holes.AddRange(boltHoles());newBase.Sections.Add(new CadSection(s.Bottom,s.Top,Lid770.Active(p)?square:s.Outer,holes));}
   if(!motor){double nb=newBase.Sections.Min(s=>s.Bottom);bz=nb;foreach(var v in stackBolts)HoleRange(newBase,CadLoop.Polygon(RadialHex(v.X,v.Y,lnutAF+2*Fit)),nb,nb+lnutH);}
   newBase.Note=motor?"Основание многоступенчатого Micro: адаптер мотора и сквозные отверстия 4 винтов мотора — винты проходят через палубу, кольца ступеней и основание в резьбу мотора.":"Основание многоступенчатого Micro без мотора: 4 гнезда гаек M"+Engine.F(bolt)+" снизу.";
   // 4. Нижние ступени.
   var sunPrev=(CadPart)null;double tb=Math.Tan(p.HelixAngle*Math.PI/180);var pinSizes=new List<double>();
   for(int i=0;i<stages.Count;i++){var st=stages[i];double m=st.P.Module,z0=t+lift+i*hs,pl0=z0+g,pl1=pl0+MicroPlanetPreset.LowerPlateT,gz0=pl1+g,gz1=gz0+MicroPlanetPreset.LowerGear,ph0=gz1+g,ph1=ph0+MicroPlanetPreset.LowerPlateT,zm=(gz0+gz1)/2;
    double a=m*(st.Z1+st.Zp)/2,sunTip=m*(st.Z1+2)/2,sunRoot=m*(st.Z1-2.5)/2;string n=(i+1).ToString();var pos=Positions(3,a,0);
    double pin=MicroPlanetPreset.LowerPinFor(st.Z1,st.Zp,st.Z2,m);pinSizes.Add(pin);
    // кольцо корпуса с неподвижным венцом; кольцо ступени 1 доходит до основания (проставка на высоту подъёма)
    var ring=CadLoop.Polygon(Engine.Transform(st.Gear2,0,0,Engine.RingInitial(st)));
    var housing=Part("STACK_RING_"+n,"Micro: кольцо ступени "+n+" с неподвижным венцом z="+st.Z2,"fixed",plastic);
    housing.Sections.Add(new CadSection(i==0?t:z0,gz0,square,new[]{C(0,0,Rb)}.Concat(boltHoles())));housing.Sections.Add(new CadSection(gz0,gz1,square,new[]{ring}.Concat(boltHoles())));housing.Sections.Add(new CadSection(gz1,z0+hs,square,new[]{C(0,0,Rb)}.Concat(boltHoles())));
    housing.Note="Квадрат "+Engine.F(2*outer)+" мм; 4 сквозных отверстия Ø"+Engine.F(hole)+" под винты мотора в углах (стенка ≥ "+Engine.F(Math.Min(outer-half,Math.Sqrt(2)*half-Rb)-hole/2)+" мм)."+(i==0&&lift>1e-6?" Нижний пояс высотой "+Engine.F(lift)+" мм — проставка: в ней помещается конец вала мотора.":"");
    // солнце 1 — на валу мотора (D-отверстие)
    if(i==0){var sun=Part("STACK_SUN_1","Micro: солнце ступени 1 z="+st.Z1+" на валу мотора","gear",Color.FromArgb(240,240,240));sun.Sections.Add(new CadSection(t+g,gz0,C(0,0,Math.Max(sunRoot-.05,p.Shaft/2+1.2)),new[]{C(0,0,p.Shaft/2)}));sun.Sections.Add(new CadSection(gz0,gz1,CadLoop.Polygon(st.Gear1),new[]{C(0,0,p.Shaft/2)}));MicroShaftBore(sun);sunPrev=sun;}
    // водило: нижняя половина (диск + сегменты + напечатанные оси сателлитов), верхняя половина (диск с гнёздами осей + солнце следующей ступени / вал выходного солнца)
    var pinHoles=pos.Select(v=>C(v.X,v.Y,pin/2+MicroPlanetPreset.PinSocket)).ToList();
    var low=Part("STACK_CARRIER_LOW_"+n,"Micro: водило ступени "+n+", нижняя половина с осями сателлитов","gear",plastic);low.Sections.Add(new CadSection(pl0,pl1,C(0,0,Rc),new[]{C(0,0,sunTip+.3)}));
    CadPart high;var nextSunAt=i+1<stages.Count?stages[i+1]:null;
    if(nextSunAt!=null){var ns=nextSunAt;double nm=ns.P.Module,nz0=z0+hs,ngz0=nz0+g+MicroPlanetPreset.LowerPlateT+g,ngz1=ngz0+MicroPlanetPreset.LowerGear,nroot=nm*(ns.Z1-2.5)/2;
     high=Part("STACK_CARRIER_HIGH_"+n,"Micro: водило ступени "+n+", верхняя половина с солнцем ступени "+(i+2)+" z="+ns.Z1,"gear",plastic);high.Sections.Add(new CadSection(ph0,ph1,C(0,0,Rc),pinHoles));high.Sections.Add(new CadSection(ph1,ngz0,C(0,0,nroot-.05),null));high.Sections.Add(new CadSection(ngz0,ngz1,CadLoop.Polygon(ns.Gear1),null));}
    else{// 7.0.15: верхняя половина последнего нижнего водила — отдельная деталь; вал выходного солнца входит в неё шестигранником.
     // Так на шейку вала снизу надевается опора 7×13×4 палубы: шестигранник вписан в шейку, ступеньки нет.
     double journal=p.MicroJournal/2,hexAF=Math.Floor((journal-.05)*Math.Sqrt(3)*10)/10;
     high=Part("STACK_CARRIER_HIGH_"+n,"Micro: водило ступени "+n+", верхняя половина (шестигранное гнездо вала выходного солнца)","gear",plastic);high.Sections.Add(new CadSection(ph0,ph1,C(0,0,Rc),new[]{CadLoop.Polygon(Hex(0,0,hexAF+2*Fit))}.Concat(pinHoles)));
     foreach(var s in shaft.Sections)s.Holes=s.Holes.Where(h=>!(Math.Abs(h.X)<1e-6&&Math.Abs(h.Y)<1e-6)).ToList();
     shaft.Sections.RemoveAll(s=>s.Top<=ph1+1e-9);if(shaft.Sections.Count>0&&shaft.Sections[0].Bottom<ph1)shaft.Sections[0].Bottom=ph1;
     shaft.Sections.Insert(0,new CadSection(ph0,ph1,CadLoop.Polygon(Hex(0,0,hexAF)),null));shaft.Label="Micro: вал солнца выходной ступени (шестигранник "+Engine.F(hexAF)+" под ключ в водило ступени "+n+")";shaft.Note="Вращается с водилом ступени "+n+". Шестигранник вписан в шейку Ø"+Engine.F(p.MicroJournal)+": опора "+BearingCatalog.Describe(new[]{p.MicroJournal,p.ModelInputBearingD,p.ModelInputBearingB})+" надевается на вал снизу до установки в водило.";}
    double rho=m*(st.Zp+2)/2+MicroPlanetPreset.SegmentGap,rin=sunTip+MicroPlanetPreset.SegmentGap,rout=m*(st.Z2-2)/2-MicroPlanetPreset.SegmentGap;
    for(int k=0;k<3;k++){double theta=Engine.Tau*(k+.5)/3;var poly=CadLoop.Polygon(MicroPlanetPreset.CarrierSegment(a,rho,rin,rout,theta,Engine.Tau/3));
     var sl=Part("STACK_SEG_LOW_"+n+"_"+(k+1),"Micro: сегмент водила ступени "+n+" (с нижней половиной)","gear",plastic);sl.Sections.Add(new CadSection(pl1,zm,poly,null));sl.PrintWith=low.Id;
     var sh=Part("STACK_SEG_HIGH_"+n+"_"+(k+1),"Micro: сегмент водила ступени "+n+" (с верхней половиной)","gear",plastic);sh.Sections.Add(new CadSection(zm,ph0,poly,null));sh.PrintWith=high.Id;}
    for(int j=0;j<3;j++){var v=pos[j];Extrude("STACK_PLANET_"+n+"_"+(j+1),"Micro: сателлит ступени "+n+" z="+st.Zp+" на печатной оси Ø"+Engine.F(pin),"gear",Color.FromArgb(222,226,232),CadLoop.Polygon(Engine.Transform(st.PlanetGear,v.X,v.Y,Engine.PlanetAngle(st,0,j))),gz0,gz1-gz0,C(v.X,v.Y,pin/2+MicroPlanetPreset.PinGap));
     // 7.0.20: ось сателлита печатается заодно с нижней половиной водила и входит в гнездо верхней половины (вместо стального штифта).
     var axle=Part("STACK_PIN_"+n+"_"+(j+1),"Micro: печатная ось сателлита Ø"+Engine.F(pin)+" (заодно с нижней половиной водила)","gear",plastic);axle.Sections.Add(new CadSection(pl1,ph1,C(v.X,v.Y,pin/2),null));axle.PrintWith=low.Id;
     axle.Note="Печатается вертикально вместе с нижней половиной водила. Сателлит вращается на ней с зазором "+Engine.F(MicroPlanetPreset.PinGap)+" мм на сторону; в гнездо верхней половины входит с зазором "+Engine.F(MicroPlanetPreset.PinSocket)+" мм — если болтается, капля клея в гнездо.";}
    // косой зуб нижней ступени: солнце +, сателлиты и венец −
    if(tb>0){double rs=m*st.Z1/2,rp=m*st.Zp/2,rr=m*st.Z2/2;var ringLoop=ring;housing.MeshOverride=SceneMesher.BuildTwisted(housing,l=>l==ringLoop?-tb/rr:0,0,0,zm);
     foreach(var pl in model.Parts.Where(q=>q.Id.Contains("STACK_PLANET_"+n+"_"))){var o=pl.Sections[0].Outer;var c=pl.Sections[0].Holes[0];pl.MeshOverride=SceneMesher.BuildTwisted(pl,l=>l==o?-tb/rp:0,c.X,c.Y,zm);}
     var sunPart=i==0?sunPrev:model.Parts.First(q=>q.Id.Contains("STACK_CARRIER_HIGH_"+i));var sunLoop=sunPart.Sections.Select(q=>q.Outer).First(o=>!o.Circle);var sunPartFinal=sunPart;sunPart.MeshOverride=SceneMesher.BuildTwisted(sunPart,l=>l==sunLoop?tb/rs:0,0,0,zm);}}
   // 5. 7.0.20: 4 винта мотора насквозь — головка в цековке палубы, резьба в моторе (без мотора — гайка в основании).
   foreach(var v in stackBolts){MicroFastener("MOTOR_SCREW","Micro: винт M"+Engine.F(bolt)+"×"+Engine.F(screwL)+" (DIN 912) — насквозь через палубу, "+stages.Count+" кольц"+(stages.Count==1?"о":"а")+" ступеней и основание "+(motor?"в резьбу мотора":"в гайку"),v.X,v.Y,seat,screwL,bolt);if(!motor)Extrude("STACK_NUT","Гайка M"+Engine.F(bolt)+" (ISO 4032)","fastener",steel,CadLoop.Polygon(RadialHex(v.X,v.Y,lnutAF)),bz,lnutH,C(v.X,v.Y,bolt/2));}
   double engage=screwL-(seat-bz);
   model.Notes.Add("Многоступенчатый Micro: "+stages.Count+" ступ. с неподвижным венцом в кольце корпуса (выход — водило) под выходной ступенью. Водила — две печатные половины с сегментами между сателлитами; оси сателлитов Ø"+string.Join("/",pinSizes.Select(x=>Engine.F(x)))+" мм напечатаны заодно с нижней половиной и входят в гнёзда верхней (стальные штифты не нужны); водило и солнце следующей ступени — одна деталь. Опоры водил — центрирование по сателлитам (плавающее солнце), отдельных подшипников нет.");
   model.Notes.Add("Крепление ступеней (7.0.20): палуба, "+stages.Count+" кольц"+(stages.Count==1?"о":"а")+" ступеней и основание — квадрат "+Engine.F(2*outer)+" мм, стянуты 4 винтами M"+Engine.F(bolt)+"×"+Engine.F(screwL)+" "+(motor?"насквозь в резьбу мотора (в резьбе "+Engine.F(engage)+" мм)":"в гайки основания")+". Блок ступеней поднят на "+Engine.F(lift)+" мм: конец вала мотора ("+Engine.F(Drive710.Is23(p)?21:MotorStepModel.NemaShaftLength)+" мм) остаётся внутри солнца ступени 1 и не упирается в водило.");
   return zD;}
 }
}
