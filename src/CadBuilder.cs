using System;using System.Linq;using System.Drawing;using System.Collections.Generic;

namespace GearLab {

 public sealed partial class CadBuilder {

  CadAssembly model=new CadAssembly();Parameters p;Result r;int serial;Color steel=Color.FromArgb(155,169,184),housing=Color.FromArgb(105,135,158),fixedColor=Color.FromArgb(51,136,116),blue=Color.FromArgb(47,139,199),orange=Color.FromArgb(221,148,58);

  CadBuilder(Result result){r=result;p=result.P;}

  CadPart Part(string code,string label,string role,Color color){var part=new CadPart((++serial).ToString("000")+"_"+code,label,role,color);model.Parts.Add(part);return part;}

  CadPart Extrude(string code,string label,string role,Color color,CadLoop outer,double z,double height,params CadLoop[] holes){if(height<1e-6)throw new Exception("Толщина детали "+label+" должна быть положительной.");var part=Part(code,label,role,color);part.Sections.Add(new CadSection(z,z+height,outer,holes));return part;}

  CadLoop C(double x,double y,double radius){return CadLoop.Round(x,y,radius);}

  CadPart Tube(string code,string label,string role,Color color,double x,double y,double od,double id,double z,double height){return Extrude(code,label,role,color,C(x,y,od/2),z,height,id>0?new[]{C(x,y,id/2)}:new CadLoop[0]);}

  PointF[] Hex(double x,double y,double flat){double radius=flat/Math.Sqrt(3);return Enumerable.Range(0,6).Select(i=>Engine.Polar(radius,Engine.Tau*i/6)).Select(v=>new PointF((float)(v.X+x),(float)(v.Y+y))).ToArray();}

  CadLoop Rectangle(double x0,double y0,double x1,double y1){return CadLoop.Polygon(new[]{new PointF((float)x0,(float)y0),new PointF((float)x1,(float)y0),new PointF((float)x1,(float)y1),new PointF((float)x0,(float)y1)});}

  List<PointF> Positions(int count,double radius,double angle){return Enumerable.Range(0,count).Select(i=>Engine.Polar(radius,Engine.Tau*i/count+angle)).ToList();}

  List<PointF> MotorPositions(){var a=new List<PointF>();if(p.MotorFrame>0&&p.MotorMount>0&&p.MotorHole>0)for(int i=-1;i<=1;i+=2)for(int j=-1;j<=1;j+=2)a.Add(new PointF((float)(i*p.MotorMount/2+(Drive710.Is23(p)?.07:0)),(float)(j*p.MotorMount/2-(Drive710.Is23(p)?.07:0))));return a;}

  CadLoop[] At(IEnumerable<PointF> pos,double diameter){return pos.Select(v=>C(v.X,v.Y,diameter/2)).ToArray();}

  void Bearing(string code,string label,double x,double y,double inner,double outer,double z,double width){var part=Tube(code,label,"bearing",steel,x,y,outer,inner,z,width);if(p.BearingSimulation&&code.StartsWith("ECCENTRIC_BEARING")){part.BearingRequestedBall=p.BallDiameter;part.BearingRequestedCount=p.BallCount;}part.Note="Размеры подшипника d="+Engine.F(inner)+", D="+Engine.F(outer)+", B="+Engine.F(width)+" мм. Марка, дорожки, зазоры и внутреннее устройство не выбраны.";}

  void Bolt(string code,string label,double x,double y,double z,double length,double diameter,bool socket){double head=diameter*.7,af=diameter*1.833333;var part=Part(code,label,"fastener",steel);part.Sections.Add(new CadSection(z-head,z,socket?C(x,y,diameter*.92):CadLoop.Polygon(Hex(x,y,af)),null));part.Sections.Add(new CadSection(z,z+length,C(x,y,diameter/2),null));part.Note="Упрощённый крепёж: гладкий стержень вместо резьбы; длина и тип головки — параметры компоновки.";}

  void Nut(string code,double x,double y,double z,double diameter){Extrude(code,"Гайка Ø"+Engine.F(diameter),"fastener",steel,CadLoop.Polygon(Hex(x,y,diameter*1.833333)),z,diameter*.8,C(x,y,diameter/2));}

  void ReverseBolt(string code,string label,double x,double y,double z,double length,double diameter,double headFactor=.7){var part=Part(code,label,"fastener",steel);part.Sections.Add(new CadSection(z-length,z,C(x,y,diameter/2),null));part.Sections.Add(new CadSection(z,z+diameter*headFactor,C(x,y,diameter*.92),null));part.Note="Упрощённый винт без резьбы, головка со стороны +Z.";}

  void BackPlate(string code,CadLoop outer,double height,List<CadLoop> holes){double diameter=Drive710.Is23(p)?4:p.MotorHole>=4.5?5:3,split=height-diameter*.7;if(split<=0)throw new Exception("Крышка слишком тонкая для головок моторных винтов.");var mounting=MotorPositions();var part=Part(code,"Моторная крышка с цековками","housing",housing);var levels=new[]{0.0,Math.Min(2,height),split,height}.Distinct().OrderBy(v=>v).ToArray();for(int j=0;j<levels.Length-1;j++){var current=holes.ToList();if(levels[j]>=split-1e-7)foreach(var v in mounting){int index=current.FindIndex(h=>h.Circle&&Math.Abs(h.X-v.X)<1e-6&&Math.Abs(h.Y-v.Y)<1e-6);if(index>=0)current[index]=C(v.X,v.Y,diameter*.92+Fit);}if(levels[j]<2&&p.MotorFrame>0){int index=current.FindIndex(h=>h.Circle&&Math.Abs(h.X)<1e-6&&Math.Abs(h.Y)<1e-6);if(index>=0)current[index]=C(0,0,Math.Max(current[index].R,(p.MotorPilot+2*Fit)/2));}part.Sections.Add(new CadSection(levels[j],levels[j+1],outer,current));}foreach(var v in mounting)ReverseBolt("MOTOR_SCREW","Винт крепления мотора",v.X,v.Y,split,split+5,diameter);}

  void Motor(){if(p.MotorFrame<=0||p.MotorLength<=0)return;var part=Part("MOTOR_REFERENCE","Мотор: габарит и монтажный интерфейс","reference",Color.FromArgb(77,88,103));part.Reference=true;var holes=new List<CadLoop>{C(0,0,(p.Shaft+2*p.ModelGap)/2)};holes.AddRange(At(MotorPositions(),Drive710.Is23(p)?4:p.MotorHole>=4.5?5:3));part.Sections.Add(new CadSection(-p.MotorLength,0,Rectangle(-p.MotorFrame/2,-p.MotorFrame/2,p.MotorFrame/2,p.MotorFrame/2),holes));if(p.MotorPilot>p.Shaft+2*p.ModelGap)part.Sections.Add(new CadSection(0,2,C(0,0,p.MotorPilot/2),new[]{holes[0]}));part.Note="Габаритный образец мотора, не модель его внутренних деталей. Бурт принят высотой 2 мм, винты М3/М5 по отверстию; длину/форму вала и крепёж сверить с паспортом.";}

  double Fit {get{return Math.Max(.05,p.Clearance);}}

  void Cycle(){

   double g=p.ModelGap,cover=p.ModelCover,layer=Math.Max(p.Thickness,p.BearingSimulation?p.BearingWidth:p.Thickness),bearingB=p.BearingSimulation?p.BearingWidth:Math.Min(layer,7),bearingd=p.BearingSimulation?p.BearingInner:p.Shaft+2*p.Eccentric+1;

   double coreOuter=p.Radius+p.Roller/2+p.Wall,outer=coreOuter+p.ModelFlange,innerWall=p.Radius+p.Roller/2+p.Clearance;

   var pins=Positions(p.OutputPins,p.OutputRadius,0);var rollers=Positions(r.Pins,p.Radius,0);double pinOuter=p.OutputRadius+p.OutputPin/2;

   double caseInner=p.ModelCaseInner>0?p.ModelCaseInner:Math.Ceiling((2*(pinOuter+1))/5)*5,caseOuter=p.ModelCaseOuter>0?p.ModelCaseOuter:caseInner+15,caseB=p.ModelCaseBearingB;

   if(caseInner<=2*pinOuter||caseOuter<=caseInner||caseOuter/2+3>=outer)throw new Exception("Опоры корпуса не помещаются: нужны d > "+Engine.F(2*pinOuter)+" и D < "+Engine.F(2*(outer-3))+" мм. Измените монтажный пояс или размеры опор 3D.");

   if(!p.IntegratedRing&&p.ModelRollerAxle>=p.Roller)throw new Exception("Ось ролика должна быть меньше наружного Ø ролика.");if(p.ModelBolt+2*Fit>=p.OutputPin)throw new Exception("Для полых пальцев нужен Ø пальца больше Ø стяжки + зазор. Уменьшите крепёж 3D или увеличьте пальцы.");

   double mountingRadius=(Math.Max(innerWall,caseOuter/2)+outer)/2;if(outer-mountingRadius<p.ModelBolt/2+Fit+.5)throw new Exception("Монтажный пояс слишком узкий для болтов корпуса.");var bolts=Positions(p.ModelBoltCount,mountingRadius,Math.PI/p.ModelBoltCount);

   double hubTop=cover+g+2*caseB+g,carrierStart=hubTop,workBase=carrierStart+cover,workStart=workBase+g,packet=p.Discs*layer+(p.Discs-1)*p.DiscGap,wallTop=workStart+packet+g,capTop=wallTop+cover,frontStart=capTop+g,frontThickness=cover+p.ModelInputBearingB,frontTop=frontStart+frontThickness;

   double fixedRadius=Math.Max(caseInner/2+2,p.MotorFrame>0?Math.Sqrt(2)*(p.MotorMount+p.MotorHole)/2+2:0),frontRadius=pinOuter+3;

   var mounting=MotorPositions();var baseHoles=new List<CadLoop>{C(0,0,p.MotorPilot>0?(p.MotorPilot+2*Fit)/2:p.ModelInputBearingD/2)};baseHoles.AddRange(At(pins,p.ModelBolt*2.12+2*Fit));baseHoles.AddRange(At(mounting,Math.Max(p.MotorHole,p.ModelBolt+2*Fit)));

   double motorBolt=Drive710.Is23(p)?4:p.MotorHole>=4.5?5:3;if(cover<p.ModelBolt*.7+motorBolt*.55)throw new Exception("Моторная плита слишком тонкая для головок: задайте крышку 3D не менее "+Engine.F(p.ModelBolt*.7+motorBolt*.55)+" мм.");var topHoles=new List<CadLoop>{C(0,0,p.ModelInputBearingD/2)};topHoles.AddRange(At(pins,p.OutputPin));topHoles.AddRange(At(mounting,motorBolt*1.84+2*Fit));

   var baseplate=Part("FIXED_MOTOR_PLATE","Неподвижная моторная плита","fixed",fixedColor);double pocket=Math.Min(p.ModelBolt*.7,cover*.75);baseplate.Sections.Add(new CadSection(0,pocket,C(0,0,fixedRadius),baseHoles));baseplate.Sections.Add(new CadSection(pocket,cover,C(0,0,fixedRadius),topHoles));

   var hubHoles=new List<CadLoop>{C(0,0,p.ModelInputBearingD/2)};hubHoles.AddRange(At(pins,p.OutputPin));Extrude("FIXED_HUB","Неподвижная ступица опор корпуса","fixed",fixedColor,C(0,0,caseInner/2),cover,hubTop-cover,hubHoles.ToArray());

   Bearing("INPUT_REAR_BEARING","Задняя опора входного вала",0,0,p.Shaft,p.ModelInputBearingD,cover,p.ModelInputBearingB);

   for(int j=0;j<2;j++)Bearing("CASE_BEARING_"+(j+1),"Опора вращающегося корпуса "+(j+1),0,0,caseInner,caseOuter,cover+g+j*(caseB+g),caseB);

   var rearHoles=new List<CadLoop>{C(0,0,caseOuter/2)};rearHoles.AddRange(At(bolts,p.ModelBolt+2*Fit));Extrude("CASE_BEARING_CARRIER","Обойма опор корпуса","housing",housing,C(0,0,outer),cover+g,hubTop-cover-g,rearHoles.ToArray());

   double opening=Math.Max(pinOuter+g,caseInner/2+g);var mountHoles=new List<CadLoop>{C(0,0,opening)};mountHoles.AddRange(At(rollers,p.ModelRollerAxle));mountHoles.AddRange(At(bolts,p.ModelBolt+2*Fit));Extrude("ROLLER_REAR_COVER","Задняя крышка и опора осей роликов","housing",housing,C(0,0,outer),carrierStart,cover,mountHoles.ToArray());

   var wallHoles=new List<CadLoop>{C(0,0,innerWall)};wallHoles.AddRange(At(bolts,p.ModelBolt+2*Fit));Extrude("CASE_WALL","Наружная стенка корпуса","housing",housing,C(0,0,outer),workBase,wallTop-workBase,wallHoles.ToArray());Extrude("ROLLER_FRONT_COVER","Передняя крышка и опора осей роликов","housing",housing,C(0,0,outer),wallTop,cover,mountHoles.ToArray());

   var shaft=Part("ECCENTRIC_SHAFT","Эксцентриковый вал с двумя шейками","shaft",steel);double last=-p.ModelShaftExtension;

   for(int j=0;j<p.Discs;j++){double x=j==0?p.Eccentric:-p.Eccentric,layerStart=workStart+j*(layer+p.DiscGap),discZ=layerStart+(layer-p.Thickness)/2,bearingZ=layerStart+(layer-bearingB)/2;

    if(bearingZ>last)shaft.Sections.Add(new CadSection(last,bearingZ,C(0,0,p.Shaft/2),null));shaft.Sections.Add(new CadSection(bearingZ,bearingZ+bearingB,C(x,0,bearingd/2),null));last=bearingZ+bearingB;

    double angle=j==0?0:-Math.PI/r.Lobes;var profile=CadLoop.Polygon(Engine.Transform(r.Profile,x,0,angle));var discHoles=new List<CadLoop>{C(x,0,p.Bore/2)};discHoles.AddRange(pins.Select(v=>C(v.X+x,v.Y,r.Hole/2)));Extrude("CYCLOID_DISC_"+(j==0?"A":"B"),"Циклоидальный диск "+(j==0?"A":"B"),"gear",j==0?blue:orange,profile,discZ,p.Thickness,discHoles.ToArray());Bearing("ECCENTRIC_BEARING_"+(j+1),"Подшипник диска "+(j+1),x,0,bearingd,p.Bore,bearingZ,bearingB);

   }

   shaft.Sections.Add(new CadSection(last,frontTop+2+p.ModelShaftExtension,C(0,0,p.Shaft/2),null));

   var retention=Positions(3,11.5,Math.PI/3);var frontHoles=new List<CadLoop>{C(0,0,p.ModelInputBearingD/2)};frontHoles.AddRange(At(pins,p.OutputPin));frontHoles.AddRange(At(retention,p.ModelBolt+2*Fit));Extrude("FIXED_FRONT_CARRIER","Передний неподвижный фланец пальцев","fixed",fixedColor,C(0,0,frontRadius),frontStart,frontThickness,frontHoles.ToArray());Bearing("INPUT_FRONT_BEARING","Передняя опора входного вала",0,0,p.Shaft,p.ModelInputBearingD,frontStart+cover,p.ModelInputBearingB);

   var retainerHoles=new List<CadLoop>{C(0,0,(p.Shaft+(p.ModelInputBearingD-p.Shaft)*.65)/2)};retainerHoles.AddRange(At(retention,p.ModelBolt+2*Fit));Extrude("INPUT_BEARING_RETAINER","Прижим передней опоры вала","fixed",fixedColor,C(0,0,15),frontTop,1.5,retainerHoles.ToArray());foreach(var v in retention)ReverseBolt("RETAINER_SCREW","Винт прижима опоры",v.X,v.Y,frontTop+1.5,cover+1.5,p.ModelBolt);

   foreach(var v in pins){Tube("FIXED_HOLLOW_PIN","Полый палец центральной рамы","pin",steel,v.X,v.Y,p.OutputPin,p.ModelBolt+2*Fit,pocket,frontTop-pocket);Bolt("FRAME_TIE_ROD","Стяжка неподвижной рамы",v.X,v.Y,pocket,frontTop-pocket+p.ModelBolt*.8,p.ModelBolt,false);Nut("FRAME_NUT",v.X,v.Y,frontTop,p.ModelBolt);}

   foreach(var v in rollers){Tube("RING_ROLLER","Ролик кольца","roller",orange,v.X,v.Y,p.Roller,p.ModelRollerAxle,workStart,packet);Tube("ROLLER_AXLE","Ось ролика","pin",steel,v.X,v.Y,p.ModelRollerAxle,0,carrierStart,capTop-carrierStart);}

   foreach(var v in bolts){Bolt("CASE_TIE_BOLT","Болт стяжки корпуса",v.X,v.Y,cover+g,capTop-cover-g+p.ModelBolt*.8,p.ModelBolt,false);Nut("CASE_NUT",v.X,v.Y,capTop,p.ModelBolt);}

   foreach(var v in mounting)ReverseBolt("MOTOR_SCREW","Винт крепления мотора",v.X,v.Y,cover-motorBolt*.55,5+cover-motorBolt*.55,motorBolt,.55);

   if(p.RingOutput)model.Notes.Add("Центральные плиты, ступица и полые пальцы неподвижны; наружная обойма, крышки, стенка и ролики относятся к выходному корпусу. Диски показаны при входной фазе 0.");else model.Notes.Add("Кольцо/корпус фиксируются; центральные плиты и пальцы — выход. Моторная плита и выходной фланец требуют раздельной опоры/адаптера в этой схеме; моторная плита показана как компоновочная заготовка.");

   model.Notes.Add("Размеры опор корпуса d/D/B="+Engine.F(caseInner)+"/"+Engine.F(caseOuter)+"/"+Engine.F(caseB)+" мм. Авторазмеры — геометрический выбор, не подтверждённая марка подшипника. Перед заказом подобрать реальную опору и повторить проверку.");

  }

  void StandardCycle(){

   double g=p.ModelGap,cover=p.ModelCover,layer=Math.Max(p.Thickness,p.BearingSimulation?p.BearingWidth:p.Thickness),bb=p.BearingSimulation?p.BearingWidth:Math.Min(layer,7),bd=p.BearingSimulation?p.BearingInner:p.Shaft+2*p.Eccentric+1,outer=p.Radius+p.Roller/2+p.Wall+p.ModelFlange,wallInner=p.Radius+p.Roller/2+p.Clearance;

   double od=p.ModelCaseOuter>0?p.ModelCaseOuter:p.OutputShaft+14,ob=p.ModelCaseBearingB;if(p.ModelCaseInner>0&&Math.Abs(p.ModelCaseInner-p.OutputShaft)>1e-6)throw new Exception("Ø выходной опоры должен совпадать с выходным валом.");if(!p.IntegratedRing&&p.ModelRollerAxle>=p.Roller)throw new Exception("Ось ролика должна быть меньше ролика.");

   var rollers=Positions(r.Pins,p.Radius,0);var pins=Positions(p.OutputPins,p.OutputRadius,0);var bolts=Positions(p.ModelBoltCount,(wallInner+outer)/2,Math.PI/p.ModelBoltCount);double backT=Math.Max(cover,2+2*p.ModelInputBearingB+g),start=backT+g,packet=p.Discs*layer+(p.Discs-1)*p.DiscGap,end=start+packet,carrierStart=end+g,carrierEnd=carrierStart+cover,frontZ=carrierEnd+g,frontT=Math.Max(cover,2*ob+g),frontEnd=frontZ+frontT;

   var holes=new List<CadLoop>{C(0,0,p.ModelInputBearingD/2)};holes.AddRange(At(rollers,p.ModelRollerAxle));holes.AddRange(At(bolts,p.ModelBolt+2*Fit));holes.AddRange(At(MotorPositions(),Math.Max(p.MotorHole,p.ModelBolt+2*Fit)));BackPlate("FIXED_CASE_BACK",C(0,0,outer),backT,holes);

   for(int j=0;j<2;j++)Bearing("INPUT_BEARING_"+(j+1),"Опора эксцентрикового вала",0,0,p.Shaft,p.ModelInputBearingD,2+j*(p.ModelInputBearingB+g),p.ModelInputBearingB);

   var wallHoles=new List<CadLoop>{C(0,0,wallInner)};wallHoles.AddRange(At(bolts,p.ModelBolt+2*Fit));Extrude("FIXED_CASE_WALL","Неподвижная стенка кольца","housing",housing,C(0,0,outer),backT,frontZ-backT,wallHoles.ToArray());var frontHoles=new List<CadLoop>{C(0,0,od/2)};frontHoles.AddRange(At(rollers,p.ModelRollerAxle));frontHoles.AddRange(At(bolts,p.ModelBolt+2*Fit));Extrude("FIXED_CASE_FRONT","Передняя крышка с опорами выхода","housing",housing,C(0,0,outer),frontZ,frontT,frontHoles.ToArray());for(int j=0;j<2;j++)Bearing("OUTPUT_BEARING_"+(j+1),"Опора выходного фланца",0,0,p.OutputShaft,od,frontZ+j*(ob+g),ob);

   var shaft=Part("ECCENTRIC_SHAFT","Входной эксцентриковый вал","shaft",steel);double last=-p.ModelShaftExtension;for(int j=0;j<p.Discs;j++){double x=j==0?p.Eccentric:-p.Eccentric,z=start+j*(layer+p.DiscGap),bz=z+(layer-bb)/2;if(bz>last)shaft.Sections.Add(new CadSection(last,bz,C(0,0,p.Shaft/2),null));shaft.Sections.Add(new CadSection(bz,bz+bb,C(x,0,bd/2),null));last=bz+bb;var discHoles=new List<CadLoop>{C(x,0,p.Bore/2)};discHoles.AddRange(pins.Select(v=>C(v.X+x,v.Y,r.Hole/2)));Extrude("CYCLOID_DISC_"+(j==0?"A":"B"),"Циклоидальный диск "+(j==0?"A":"B"),"gear",j==0?blue:orange,CadLoop.Polygon(Engine.Transform(r.Profile,x,0,j==0?0:-Math.PI/r.Lobes)),z+(layer-p.Thickness)/2,p.Thickness,discHoles.ToArray());Bearing("ECCENTRIC_BEARING","Подшипник диска",x,0,bd,p.Bore,bz,bb);}

   double carrierRadius=p.OutputRadius+p.OutputPin/2+3;if(carrierRadius>=wallInner-g)throw new Exception("Выходной фланец не помещается внутри корпуса. Измените радиус/Ø пальцев.");var output=Part("OUTPUT_CARRIER_SHAFT","Выходной фланец с валом","shaft",fixedColor);output.Sections.Add(new CadSection(carrierStart,carrierEnd,C(0,0,carrierRadius),At(pins,p.OutputPin)));output.Sections.Add(new CadSection(carrierEnd,frontEnd+p.ModelShaftExtension,C(0,0,p.OutputShaft/2),null));foreach(var v in pins)Tube("OUTPUT_PIN","Выходной палец","pin",steel,v.X,v.Y,p.OutputPin,0,start,carrierEnd-start);

   foreach(var v in rollers){Tube("FIXED_RING_ROLLER","Ролик неподвижного кольца","roller",orange,v.X,v.Y,p.Roller,p.ModelRollerAxle,start,packet);Tube("ROLLER_AXLE","Ось ролика","pin",steel,v.X,v.Y,p.ModelRollerAxle,0,backT-cover,frontEnd-backT+cover);}

   foreach(var v in bolts){Bolt("CASE_BOLT","Стяжной болт корпуса",v.X,v.Y,0,frontEnd+p.ModelBolt*.8,p.ModelBolt,false);Nut("CASE_NUT",v.X,v.Y,frontEnd,p.ModelBolt);}model.Notes.Add("Стандартная схема: мотор и наружный корпус неподвижны; передний фланец с валом и пальцами — выход. Эксцентриковый вал заканчивается перед выходным фланцем, их осевые слои разнесены.");

  }

  void CommonBox(){

   double g=p.ModelGap,cover=p.ModelCover,c=p.Kind==1?r.Spacing:p.Center,driveRadius=p.Kind==1?p.Module*(r.Z1+2)/2:p.Pitch*r.Z1/(2*Math.PI),drivenRadius=p.Kind==1?p.Module*(r.Z2+2)/2:p.Pitch*r.Z2/(2*Math.PI);

   double margin=p.Wall+p.ModelFlange,x0=-Math.Max(driveRadius,p.MotorFrame/2)-margin,x1=c+drivenRadius+margin,half=Math.Max(drivenRadius,Math.Max(driveRadius,p.MotorFrame/2))+margin;

   double beltMargin=p.Kind==2?p.ModelBeltThickness/2:0;var outer=Rectangle(x0,-half,x1,half);var inner=Rectangle(-driveRadius-g-beltMargin,-Math.Max(driveRadius,drivenRadius)-g-beltMargin,c+drivenRadius+g+beltMargin,Math.Max(driveRadius,drivenRadius)+g+beltMargin);

   double outputBearingD=p.ModelCaseOuter>0?p.ModelCaseOuter:p.OutputShaft+14,outputBearingB=p.ModelCaseBearingB;if(p.ModelCaseInner>0&&Math.Abs(p.ModelCaseInner-p.OutputShaft)>1e-6)throw new Exception("Внутренний Ø опоры выхода должен совпадать с выходным валом.");double frontT=Math.Max(cover,p.ModelInputBearingB+outputBearingB+g),plateT=frontT+2,gearZ=plateT+g,gearEnd=gearZ+p.Thickness,frontZ=gearEnd+g,frontEnd=frontZ+frontT;

   var boltPos=new[]{new PointF((float)(x0+margin/2),(float)(half-margin/2)),new PointF((float)(x0+margin/2),(float)(-half+margin/2)),new PointF((float)(x1-margin/2),(float)(half-margin/2)),new PointF((float)(x1-margin/2),(float)(-half+margin/2))};var holes=new List<CadLoop>{C(0,0,p.ModelInputBearingD/2),C(c,0,outputBearingD/2)};holes.AddRange(At(boltPos,p.ModelBolt+2*Fit));holes.AddRange(At(MotorPositions(),Math.Max(p.MotorHole,p.ModelBolt+2*Fit)));

   double motorD=Drive710.Is23(p)?4:p.MotorHole>=4.5?5:3,motorHeadStart=plateT-motorD*.7;var back=Part("CASE_BACK","Задняя крышка с разнесёнными опорами","housing",housing);var front=Part("CASE_FRONT","Передняя крышка с разнесёнными опорами","housing",housing);var backLevels=new[]{0.0,2.0,2+outputBearingB,2+outputBearingB+g,motorHeadStart,plateT}.Distinct().OrderBy(z=>z).ToArray();

   for(int j=0;j<backLevels.Length-1;j++){double lo=backLevels[j],hi=backLevels[j+1];var bh=new List<CadLoop>{C(0,0,lo<2&&p.MotorFrame>0?(p.MotorPilot+2*Fit)/2:lo>=2+outputBearingB+g-1e-7?p.ModelInputBearingD/2:(p.Shaft+2*Fit)/2),C(c,0,lo>=2-1e-7&&lo<2+outputBearingB-1e-7?outputBearingD/2:(p.OutputShaft+2*Fit)/2)};bh.AddRange(At(boltPos,p.ModelBolt+2*Fit));bh.AddRange(At(MotorPositions(),lo>=motorHeadStart-1e-7?motorD*1.84+2*Fit:Math.Max(p.MotorHole,motorD+2*Fit)));back.Sections.Add(new CadSection(lo,hi,outer,bh));}

   var frontLevels=new[]{0.0,outputBearingB,outputBearingB+g,frontT}.Distinct().OrderBy(z=>z).ToArray();for(int j=0;j<frontLevels.Length-1;j++){double lo=frontLevels[j],hi=frontLevels[j+1];var fh=new List<CadLoop>{C(0,0,lo>=outputBearingB+g-1e-7?p.ModelInputBearingD/2:(p.Shaft+2*Fit)/2),C(c,0,lo<outputBearingB-1e-7?outputBearingD/2:(p.OutputShaft+2*Fit)/2)};fh.AddRange(At(boltPos,p.ModelBolt+2*Fit));front.Sections.Add(new CadSection(frontZ+lo,frontZ+hi,outer,fh));}

   foreach(var v in MotorPositions())ReverseBolt("MOTOR_SCREW","Винт крепления мотора",v.X,v.Y,motorHeadStart,motorHeadStart+5,motorD);var wallholes=new List<CadLoop>{inner};wallholes.AddRange(At(boltPos,p.ModelBolt+2*Fit));Extrude("CASE_WALL","Стенки корпуса","housing",housing,outer,plateT,frontZ-plateT,wallholes.ToArray());

   for(int j=0;j<2;j++){double z=j==0?2+outputBearingB+g:frontZ+outputBearingB+g;Bearing("INPUT_BEARING_"+(j+1),"Опора входного вала",0,0,p.Shaft,p.ModelInputBearingD,z,p.ModelInputBearingB);z=j==0?2:frontZ;Bearing("OUTPUT_BEARING_"+(j+1),"Опора выходного вала",c,0,p.OutputShaft,outputBearingD,z,outputBearingB);}

   Tube("INPUT_SHAFT","Входной вал","shaft",steel,0,0,p.Shaft,0,-p.ModelShaftExtension,frontEnd+2*p.ModelShaftExtension);Tube("OUTPUT_SHAFT","Выходной вал","shaft",steel,c,0,p.OutputShaft,0,0,frontEnd+p.ModelShaftExtension);

   if(p.Kind==1){Extrude("DRIVE_GEAR","Ведущая шестерня","gear",blue,CadLoop.Polygon(r.Gear1),gearZ,p.Thickness,C(0,0,p.Shaft/2));Extrude("DRIVEN_GEAR","Ведомая шестерня","gear",orange,CadLoop.Polygon(Engine.Transform(r.Gear2,c,0,Math.PI-Math.PI/r.Z2)),gearZ,p.Thickness,C(c,0,p.OutputShaft/2));}

   else{

    double t=p.ModelBeltThickness,ra=driveRadius-t/2-Fit,rb=drivenRadius-t/2-Fit;if(ra<=p.Shaft/2||rb<=p.OutputShaft/2)throw new Exception("Толщина ремня не оставляет места под вал в шкиве.");Tube("DRIVE_PULLEY_REFERENCE","Ведущий шкив: заготовка","reference",blue,0,0,2*ra,p.Shaft,gearZ,p.Thickness);Tube("DRIVEN_PULLEY_REFERENCE","Ведомый шкив: заготовка","reference",orange,c,0,2*rb,p.OutputShaft,gearZ,p.Thickness);

    var loop=CadLoop.Polygon(r.BeltPath);var outside=Offset(loop.Points,t/2);var inside=Offset(loop.Points,-t/2);Extrude("BELT_REFERENCE","Ремень: габаритная лента","reference",Color.FromArgb(80,85,92),CadLoop.Polygon(outside),gearZ,p.Thickness,CadLoop.Polygon(inside));model.Notes.Add("Ременной режим: шкивы и лента — габаритные заготовки. Профиль GT2/HTD, зубья и фланцы нельзя определить по одному шагу. Указана толщина ленты; перед изготовлением нужны каталог ремня и его профиль.");

   }

   foreach(var v in boltPos){Bolt("CASE_BOLT","Болт корпуса",v.X,v.Y,0,frontEnd+p.ModelBolt*.8,p.ModelBolt,false);Nut("CASE_NUT",v.X,v.Y,frontEnd,p.ModelBolt);}

   model.Notes.Add("Шестерни/шкивы установлены на номинальные цилиндрические посадки. Шпонки, шлицы, стопорные кольца, уплотнения и конкретный способ передачи момента требуют назначения; автоматически они не выдумываются.");

   model.Notes.Add("Опоры двух валов разнесены по оси внутри крышек, чтобы их наружные кольца и бурт мотора не пересекались при малом межосевом расстоянии.");

  }

  static PointF[] Offset(PointF[] v,double offset){var result=new PointF[v.Length];for(int j=0;j<v.Length;j++){var a=v[(j+v.Length-1)%v.Length];var b=v[j];var c=v[(j+1)%v.Length];double ax=b.X-a.X,ay=b.Y-a.Y,bx=c.X-b.X,by=c.Y-b.Y,al=Math.Sqrt(ax*ax+ay*ay),bl=Math.Sqrt(bx*bx+by*by),nx=ay/al+by/bl,ny=-ax/al-bx/bl,den=nx*by/bl-ny*bx/bl;if(Math.Abs(den)<1e-8){nx=ay/al;ny=-ax/al;den=1;}result[j]=new PointF((float)(b.X+offset*nx/den),(float)(b.Y+offset*ny/den));}return result;}

  void Planet(){

   var stages=r.Stages.Count>0?r.Stages:new List<Result>{r};double outer=p.Module*(r.Z2+2.5)/2+p.Wall+p.ModelFlange,boltRadius=outer-p.ModelFlange/2;var bolts=Positions(p.ModelBoltCount,boltRadius,Math.PI/p.ModelBoltCount);double g=p.ModelGap,cover=p.ModelCover,outD=p.ModelCaseOuter>0?p.ModelCaseOuter:p.OutputShaft+14,outB=p.ModelCaseBearingB;

   if(p.ModelCaseInner>0&&Math.Abs(p.ModelCaseInner-p.OutputShaft)>1e-6)throw new Exception("Ø опоры конечного выхода должен совпадать с выходным валом.");double backT=Math.Max(cover,p.ModelInputBearingB+2);var bh=new List<CadLoop>{C(0,0,p.ModelInputBearingD/2+Seat740)};bh.AddRange(At(bolts,p.ModelBolt+2*Fit));bh.AddRange(At(MotorPositions(),Math.Max(p.MotorHole,p.ModelBolt+2*Fit)));BackPlate("CASE_BACK",C(0,0,outer),backT,bh);Bearing("INPUT_BEARING","Входная опора",0,0,p.Shaft,p.ModelInputBearingD,backT-p.ModelInputBearingB,p.ModelInputBearingB);

   double cursor=backT;var gearStarts=new List<double>();var carrierStarts=new List<double>();var carrierEnds=new List<double>();var ringEnds=new List<double>();

   for(int i=0;i<stages.Count;i++){double gearStart=cursor+g,gearTop=gearStart+p.Thickness,carrierStart=gearTop+g,carrierEnd=carrierStart+cover,ringEnd=carrierEnd+g;gearStarts.Add(gearStart);carrierStarts.Add(carrierStart);carrierEnds.Add(carrierEnd);ringEnds.Add(ringEnd);var st=stages[i];double holeRadius=p.Module*(st.Z2-2)/2,axesRadius=p.Module*(st.Z1+st.Zp)/2,carrierRadius=axesRadius+p.PlanetPin/2+2;

    if(carrierRadius+g>=holeRadius)throw new Exception("Ступень "+(i+1)+": водило не помещается внутри кольца. Увеличьте модуль или уменьшите оси сателлитов.");

    var rh=new List<CadLoop>{CadLoop.Polygon(Engine.Transform(st.Gear2,0,0,Engine.RingInitial(st)))};rh.AddRange(At(bolts,p.ModelBolt+2*Fit));Extrude("STAGE_"+(i+1)+"_RING","Ступень "+(i+1)+": неподвижное кольцо с корпусом","housing",housing,C(0,0,outer),cursor,ringEnd-cursor,rh.ToArray());

    bool modular=Modular730.Is(p);double shaft=i==0?p.Shaft:p.IntermediateShaft;Extrude("STAGE_"+(i+1)+"_SUN","Ступень "+(i+1)+": солнце","gear",blue,CadLoop.Polygon(st.Gear1),gearStart,p.Thickness,modular?CadLoop.Polygon(Hex(0,0,6.8)):C(0,0,shaft/2));var positions=Positions(p.Planets,axesRadius,0);

    for(int j=0;j<p.Planets;j++){var v=positions[j];double bushD=p.PlanetPin+2*p.ModelBushWall;if(bushD>=p.Module*(st.Zp-2.5))throw new Exception("Втулка сателлита не помещается в ступени "+(i+1)+". Уменьшите стенку втулки 3D либо увеличьте модуль.");Extrude("STAGE_"+(i+1)+"_PLANET_"+(j+1),"Ступень "+(i+1)+": сателлит "+(j+1),"gear",orange,CadLoop.Polygon(Engine.Transform(st.PlanetGear,v.X,v.Y,Engine.PlanetAngle(st,0,j))),gearStart,p.Thickness,C(v.X,v.Y,bushD/2+Seat740));Bearing("PLANET_BUSH","Втулка/опора сателлита",v.X,v.Y,p.PlanetPin,bushD,gearStart,p.Thickness);Tube("PLANET_AXLE","Ось сателлита","pin",steel,v.X,v.Y,p.PlanetPin,0,gearStart,carrierEnd-gearStart);}

    cursor=ringEnd;

    if(i<stages.Count-1){double interD=p.IntermediateShaft+14,interT=Math.Max(p.StageGap,Math.Max(cover,outB));var sh=new List<CadLoop>{C(0,0,interD/2+Seat740)};sh.AddRange(At(bolts,p.ModelBolt+2*Fit));Extrude("STAGE_SEPARATOR","Межступенчатая плита","housing",housing,C(0,0,outer),cursor,interT,sh.ToArray());Bearing("INTERMEDIATE_BEARING","Промежуточная опора",0,0,p.IntermediateShaft,interD,cursor,Math.Min(interT,outB));cursor+=interT;}

   }

   double frontT=Math.Max(cover,outB),frontEnd=cursor+frontT;var fh=new List<CadLoop>{C(0,0,outD/2+Seat740)};fh.AddRange(At(bolts,p.ModelBolt+2*Fit));Extrude("CASE_FRONT","Передняя крышка с выходной опорой","housing",housing,C(0,0,outer),cursor,frontT,fh.ToArray());Bearing("OUTPUT_BEARING","Конечная выходная опора",0,0,p.OutputShaft,outD,cursor,outB);if(Modular730.Is(p)){
    var drive=Part("INPUT_SHAFT","Вал солнца · шестигранник 6,5 мм","shaft",steel);
    var hex=CadLoop.Polygon(Hex(0,0,6.5));
    drive.Sections.Add(new CadSection(-p.ModelShaftExtension,0,Drive710.Is23(p)?C(0,0,4):hex,null));
    drive.Sections.Add(new CadSection(0,backT,C(0,0,4),null));
    drive.Sections.Add(new CadSection(backT,gearStarts[0]+p.Thickness,hex,null));
   }else Tube("INPUT_SHAFT","Входной вал","shaft",steel,0,0,p.Shaft,0,-p.ModelShaftExtension,gearStarts[0]+p.Thickness+p.ModelShaftExtension);

   for(int i=0;i<stages.Count;i++){var st=stages[i];double axesRadius=p.Module*(st.Z1+st.Zp)/2,carrierRadius=axesRadius+p.PlanetPin/2+2,shaft=i==stages.Count-1?p.OutputShaft:p.IntermediateShaft,end=i==stages.Count-1?frontEnd+p.ModelShaftExtension:gearStarts[i+1]+p.Thickness;var carrier=Part("STAGE_"+(i+1)+"_CARRIER_SHAFT","Ступень "+(i+1)+": водило с валом","shaft",fixedColor);carrier.Sections.Add(new CadSection(carrierStarts[i],carrierEnds[i],C(0,0,carrierRadius),At(Positions(p.Planets,axesRadius,0),p.PlanetPin)));if(Modular730.Is(p)){
     double shoulder=i==stages.Count-1?frontEnd:gearStarts[i+1]-g;
     carrier.Sections.Add(new CadSection(carrierEnds[i],shoulder,C(0,0,shaft/2),null));
     carrier.Sections.Add(new CadSection(shoulder,end,CadLoop.Polygon(Hex(0,0,6.5)),null));
    }else carrier.Sections.Add(new CadSection(carrierEnds[i],end,C(0,0,shaft/2),null));}

   foreach(var v in bolts){Bolt("CASE_TIE_BOLT","Стяжной болт пакета",v.X,v.Y,0,frontEnd+p.ModelBolt*.8,p.ModelBolt,false);Nut("CASE_NUT",v.X,v.Y,frontEnd,p.ModelBolt);}

   if(Modular730.Is(p))model.Notes.Add("Сменные модули 4×, шестигранник 6,5 мм, отверстие 6,8 мм. Зазор по грани 0,15 мм. Необходима проверка посадок и осевой фиксации.");else model.Notes.Add("Водило каждой ступени выполнено одной деталью со следующим валом. Опоры и плиты добавлены к прежнему рабочему пакету, поэтому полный CAD длиннее расчётной оценки. Солнце на валу требует выбранного способа передачи момента (шпонка/шлицы/посадка не назначены).");

  }

  void Validate(){foreach(var part in model.Parts){if(part.Sections.Count==0||part.Volume()<=1e-6)model.Errors.Add("Нулевой объём: "+part.Label);foreach(var s in part.Sections){if(s.Top<=s.Bottom)model.Errors.Add("Нулевая толщина: "+part.Label);foreach(var h in s.Holes){var sample=h.Sample(24);if(sample.Any(v=>!s.Outer.Contains(v.X,v.Y)))model.Errors.Add("Отверстие выходит за контур: "+part.Label);}for(int i=0;i<s.Holes.Count;i++)for(int j=i+1;j<s.Holes.Count;j++){var a=s.Holes[i];var b=s.Holes[j];bool overlap=a.Circle&&b.Circle?Math.Sqrt((a.X-b.X)*(a.X-b.X)+(a.Y-b.Y)*(a.Y-b.Y))<a.R+b.R-1e-6:a.Sample(32).Any(v=>b.Contains(v.X,v.Y))||b.Sample(32).Any(v=>a.Contains(v.X,v.Y));if(overlap)model.Errors.Add("Отверстия/вырезы пересекаются: "+part.Label+". Уточните опоры, крепёж или монтажный пояс.");}}}}

  public static CadAssembly Build(Result result,bool detailedBearings=true){if(result.MultiStages.Count>0&&result.Model!=null)return result.Model;/* 7.0.20: многоступенчатый циклоидальный — сборка уже построена */if(result.P.Kind>=5)return BearingDetail.Expand(TransmissionGeometry.Build(result));var build=new CadBuilder(result);try{if(!result.Valid)throw new Exception("Сначала исправьте ошибки передачи.");if(build.p.ModelInputBearingD<=build.p.Shaft||build.p.ModelInputBearingB<=0||build.p.ModelCover<=0||build.p.ModelBolt<=0||build.p.ModelGap<.05||build.p.ModelFlange<2||build.p.ModelBoltCount<3||build.p.ModelBoltCount>16)throw new Exception("Проверьте параметры 3D: крышки, пояс, зазор, крепёж и входную опору.");build.Motor();if(MicroPtkPreset.Is(build.p)){build.MicroPtk();build.Validate();build.MotorFromStep();var micro=build.model.Bounds();result.InputFrame=RobotMath.Translation(0,0,-build.p.ModelShaftExtension);result.OutputFrame=RobotMath.Translation(0,0,micro[5]);if(build.p.UseUniversalBase)TransmissionHousing.Base(result,build.model);return detailedBearings?BearingDetail.Expand(build.model):build.model;}if(build.p.Kind==4){double shift=-Math.Max(3,build.p.ModelCover)-build.p.Clearance-2;foreach(var q in build.model.Parts)q.Placement.Translate(new System.Windows.Media.Media3D.Vector3D(0,0,shift));WaveFastModel.Add(build.model,result);build.MotorFromStep();result.InputFrame=RobotMath.Translation(0,0,-Math.Max(3,build.p.ModelCover)-build.p.Clearance-14);result.OutputFrame=RobotMath.Translation(0,0,build.model.Bounds()[5]);if(build.p.UseUniversalBase)TransmissionHousing.Base(result,build.model);return detailedBearings?BearingDetail.Expand(build.model):build.model;}if(build.p.Kind==0){if(build.p.CycloidLayout==1)build.MicroCycle();else if(build.p.RingOutput)build.Cycle();else build.StandardCycle();}else if(build.p.Kind==3&&build.p.CycloidLayout==1)build.MicroCycle();else if(build.p.Kind==3)build.Planet();else build.CommonBox();IntegratedRing.Apply(build.model,result);build.Validate();build.MotorFromStep();var bounds=build.model.Bounds();double outX=build.p.Kind==1?result.Spacing:build.p.Kind==2?build.p.Center:0;result.InputFrame=RobotMath.Translation(0,0,build.model.Parts.Where(q=>q.Id.Contains("INPUT_SHAFT")||q.Id.Contains("ECCENTRIC_SHAFT")).SelectMany(q=>q.Sections).Select(q=>q.Bottom).DefaultIfEmpty(-build.p.ModelShaftExtension).Min());result.OutputFrame=RobotMath.Translation(outX,0,bounds[5]);if(build.p.UseUniversalBase)TransmissionHousing.Base(result,build.model);build.model.Notes.Add("Круглые посадки и цилиндры экспортируются в STEP аналитически. Зубчатые профили остаются полилинейной аппроксимацией исходного расчёта. Резьбы, стопорные канавки, уплотнения, смазка, допуски и прочность требуют назначения.");build.model.Notes.Add("Мотор — габаритный образец. Подшипники содержат кольца с дорожками, шарики и корончатый сепаратор. Геометрическая сборка не равнозначна проверенному производственному проекту.");}catch(Exception ex){build.model.Errors.Add(ex.Message);}return detailedBearings?BearingDetail.Expand(build.model):build.model;}

 }

}

