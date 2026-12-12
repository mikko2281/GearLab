using System;using System.Linq;using System.Collections.Generic;
namespace GearLab {
 // 7.0.12: Micro-планетарный редуктор по открытому описанию Sweep Dynamics «4:1 Micro Planetary Drive»: тот же каркас, что у Micro
 // циклоиды (квадратное основание NEMA 17, вращающийся корпус на двух опорах 30×37×4, вход на 7×13×4, шесть стяжек M3 с гайками).
 // Водило неподвижно: 3 сателлита вращаются на алюминиевых роликах M3×5×10, надетых на 3 из 6 стяжек; остальные 3 стяжки проходят
 // через печатные стойки водила между сателлитами (по видео сборки референса). Солнце напечатано на входном валу. Внутренний венец — в стенке вращающегося корпуса (выход), i = Zr/Zs.
 public static class MicroPlanetPreset {
  public const string Source="https://www.sweepdynamics.com/products/8015757410338";
  public static bool Is(Parameters p){return p.Kind==3&&p.CycloidLayout==1;}
  // 7.0.14: быстрые кнопки передаточного числа для Micro-планетарного (1, 2 и 3 ступени).
  public static int Quick(int key){return key==8?3:key==9?4:key==20?12:key==30?16:key==60?50:key;}
  public static Parameters Starter(){var p=new Parameters();Configure(p);p.AutoFit=true;Fit(p);return p;}
  public static void Configure(Parameters p){MicroPreset.Configure(p);p.Kind=3;p.CycloidLayout=1;p.Ratio=4;p.Planets=3;p.PlanetStages=0;p.RatioTolerance=3;p.IntegratedRing=false;p.Teeth=12;p.Module=.7;p.PressureAngle=20;p.PlanetPin=p.OutputPin;p.OutputRadius=10.5;p.HelixAngle=20;}
  public static double Outer(Parameters p){return p.Radius+p.Roller/2+p.Wall;}
  public static double Axes(Parameters p,int zs,int zp){return p.Module*(zs+zp)/2;}
  // Геометрические проблемы набора зубьев и модуля в каркасе Micro (пустой список — подходит).
  public static List<string> Problems(Parameters p,int zs,int zp,int zr){var e=new List<string>();double m=p.Module,a=m*(zs+zp)/2,fit=Math.Max(.05,p.Clearance),pin=p.OutputPin/2,hub=(p.ModelCaseInner>0?p.ModelCaseInner:30)/2;
   double lo=MicroPreset.TieBoltMinRadius(p),hi=MicroPreset.TieBoltMaxRadius(p);
   if(m<.5-1e-9)e.Add("модуль "+Engine.F(m)+" < 0,5 — зубья не печатаются соплом 0,4");
   if(a<lo-1e-9)e.Add("оси сателлитов R"+Engine.F(a)+" ближе к центру, чем допускают гнёзда гаек (R"+Engine.F(lo)+")");
   if(a>hi-1e-6)e.Add("оси сателлитов R"+Engine.F(a)+" дальше, чем допускает ступица опоры (R"+Engine.F(hi)+")");
   if(m*(zs-2.5)/2-(p.Shaft/2+Math.Max(0,p.ShaftClearance))<.6-1e-9)e.Add("стенка солнца над валом мотора тоньше 0,6 мм");
   if(m*(zp-2.5)/2-(pin+fit)<1-1e-9)e.Add("стенка сателлита над роликом Ø"+Engine.F(p.OutputPin)+" тоньше 1 мм");
   if(a-m*(zp+2)/2-pin<.5-1e-9)e.Add("между сателлитами не помещается стойка водила со стяжкой");
   if(a-pin-m*(zs+2)/2<.5-1e-9)e.Add("стойки водила задевают солнце");
   if(m*(zr-2)/2-a-pin<.5-1e-9)e.Add("стойки и ролики задевают венец");
   if(Outer(p)-m*(zr+2.5)/2<1.5-1e-9)e.Add("стенка корпуса за венцом тоньше 1,5 мм");
   double seat=(p.ModelCaseOuter>0?p.ModelCaseOuter:37)/2;double rr=m*(zr+2.5)/2;if(rr>seat-.2+1e-9&&MicroSplit.Allowed(p)){if(rr>MicroSplit.RingLimit(p)+1e-9)e.Add("венец не помещается внутри болтов разъёмного корпуса M"+Engine.F(MicroSplit.Bolt(p)));}else if(rr>seat-.2+1e-9)e.Add("впадины венца выходят за посадку крупной опоры R"+Engine.F(seat)+" (венец должен вставляться через неё)");
   if(m*(zr-2)/2<hub+1.05-1e-6)e.Add("вершины венца заходят на торец неподвижного внутреннего кольца опоры");
   if((zs+zp)*Math.Sin(Math.PI/3)<=zp+2)e.Add("соседние сателлиты пересекаются");
   if(zs<12||zp<12)e.Add("меньше 12 зубьев у солнца или сателлита — подрез ножки зуба");
   return e;}
  // Радиус стоек водила между сателлитами: наибольший с зазором 0,5 мм до вершин сателлитов, солнца и венца (не больше 3,5).
  public static double PostRadius(Parameters p,int zs,int zp,int zr){double m=p.Module,a=m*(zs+zp)/2;return Math.Min(3.5,Math.Min(a-m*(zp+2)/2,Math.Min(a-m*(zs+2)/2,m*(zr-2)/2-a))-.5);}
  // 7.0.13: сегмент неподвижного водила между сателлитами (по снимку плиты референса): кольцевой сектор от солнца до венца,
  // обрезанный окружностями зазора вокруг соседних сателлитов. theta — середина сектора, a — радиус осей, rho — радиус выреза под сателлит.
  public static System.Drawing.PointF[] CarrierSegment(double a,double rho,double rin,double rout,double theta,double span){var pts=new List<System.Drawing.PointF>();Func<double,double> d=R=>Math.Acos(Math.Max(-1,Math.Min(1,(R*R+a*a-rho*rho)/(2*R*a))));
   double f1=theta-span/2,f2=theta+span/2,o1=f1+d(rout),o2=f2-d(rout),i1=f1+d(rin),i2=f2-d(rin);if(o2<=o1||i2<=i1)throw new Exception("Micro планетарный: между сателлитами нет места для сегмента водила.");
   double mx=(rin+rout)/2*Math.Cos(theta),my=(rin+rout)/2*Math.Sin(theta);
   Action<double,double,double,double,double,int> arc=(cx,cy,r,t0,t1,n)=>{for(int k=0;k<=n;k++){double t=t0+(t1-t0)*k/n;pts.Add(new System.Drawing.PointF((float)(cx+r*Math.Cos(t)),(float)(cy+r*Math.Sin(t))));}};
   // дуга окружности выреза (центр cx,cy) от точки (x0,y0) к (x1,y1) — та из двух, середина которой ближе к середине сегмента
   Action<double,double,double,double,double,double> cut=(cx,cy,x0,y0,x1,y1)=>{double t0=Math.Atan2(y0-cy,x0-cx),t1=Math.Atan2(y1-cy,x1-cx);double dt=t1-t0;while(dt<=-Math.PI)dt+=2*Math.PI;while(dt>Math.PI)dt-=2*Math.PI;double alt=dt>0?dt-2*Math.PI:dt+2*Math.PI;Func<double,double> dist=q=>{double t=t0+q/2;double x=cx+rho*Math.Cos(t)-mx,y=cy+rho*Math.Sin(t)-my;return x*x+y*y;};arc(cx,cy,rho,t0,t0+(dist(dt)<=dist(alt)?dt:alt),32);};
   arc(0,0,rout,o1,o2,48);
   cut(a*Math.Cos(f2),a*Math.Sin(f2),rout*Math.Cos(o2),rout*Math.Sin(o2),rin*Math.Cos(i2),rin*Math.Sin(i2));
   arc(0,0,rin,i2,i1,24);
   cut(a*Math.Cos(f1),a*Math.Sin(f1),rin*Math.Cos(i1),rin*Math.Sin(i1),rout*Math.Cos(o1),rout*Math.Sin(o1));
   var clean=new List<System.Drawing.PointF>();foreach(var v in pts)if(clean.Count==0||Math.Abs(v.X-clean[clean.Count-1].X)+Math.Abs(v.Y-clean[clean.Count-1].Y)>1e-5)clean.Add(v);if(clean.Count>2&&Math.Abs(clean[0].X-clean[clean.Count-1].X)+Math.Abs(clean[0].Y-clean[clean.Count-1].Y)<1e-5)clean.RemoveAt(clean.Count-1);return clean.ToArray();}
  // Удаление сегмента водила от вершин сателлитов, солнца и венца.
  public const double SegmentGap=.5;
  // Подбор зубьев: Zr−Zs чётное, (Zr+Zs) кратно 3 (равномерные сателлиты). Возвращает Zr или 0.
  public static int Ring(int zs,double ratio){int best=0;double err=double.MaxValue;for(int zr=zs*2;zr<=zs*12;zr++){if((zr-zs)%2!=0||(zr+zs)%3!=0||(zr-zs)/2<8)continue;double x=Math.Abs((double)zr/zs-ratio);if(x<err-1e-12){err=x;best=zr;}}return best;}
  // 7.0.14: варианты выходной ступени (водило неподвижно, выход — корпус): для каждой пары Zs/Zr — наибольший модуль (шаг 0,01).
  public struct Option{public int Zs,Zr;public double M,Ratio;}
  static readonly Dictionary<string,List<Option>> optionCache=new Dictionary<string,List<Option>>();
  static string Key(Parameters p,string kind){return kind+"|"+string.Join("|",new double[]{p.Shaft,p.ShaftClearance,p.Clearance,p.ModelBolt,p.Web,p.ModelInputBearingD,p.ModelCaseInner,p.ModelCaseOuter,p.OutputPin,p.Radius,p.Roller,p.Wall,p.Overall,p.MicroCaseBolt,MicroSplit.Forbid?1:0}.Select(v=>v.ToString("R",System.Globalization.CultureInfo.InvariantCulture)));}
  static List<Option> Cached(Parameters p,string kind,Func<List<Option>> make){string k=Key(p,kind);List<Option> v;lock(optionCache){if(optionCache.TryGetValue(k,out v))return v;}v=make();lock(optionCache){if(optionCache.Count>64)optionCache.Clear();optionCache[k]=v;}return v;}
  public static List<Option> FinalOptions(Parameters p){return Cached(p,"final",()=>FinalOptionsRaw(p));}
  static List<Option> FinalOptionsRaw(Parameters p){var list=new List<Option>();var q=Engine.Clone(p);for(int zs=12;zs<=40;zs++)for(int zr=zs+24;zr<=80;zr++){if((zr-zs)%2!=0||(zr+zs)%3!=0)continue;int zp=(zr-zs)/2;for(int k=200;k>=50;k--){q.Module=k/100.0;if(Problems(q,zs,zp,zr).Count==0){list.Add(new Option{Zs=zs,Zr=zr,M=q.Module,Ratio=(double)zr/zs});break;}}}return list;}
  // 7.0.14: нижние ступени многоступенчатого Micro — венец неподвижен (в кольце корпуса), выход — водило, i = 1 + Zr/Zs.
  public const double LowerBore=16.05,LowerPlate=15.7,LowerPin=3,LowerBoltRadius=18.3,LowerBolt=2.5,LowerGear=6,LowerPlateT=2;
  public static double LowerHeight(Parameters p){return 4*p.ModelGap+2*LowerPlateT+LowerGear;}
  // 7.0.20: оси сателлитов нижних ступеней печатаются заодно с нижней половиной водила: зазор сателлита на печатной оси PinGap на сторону,
  // гнездо в верхней половине — PinSocket на сторону. Диаметр оси — наибольший, что помещается (от LowerPin до 5 мм).
  // (LowerBoltRadius/LowerBolt — прежние стяжки M2,5 до 7.0.20; LowerBore по-прежнему задаёт наибольший венец.)
  public const double PinGap=.2,PinSocket=.05,HeadRecess=.3;
  public static double LowerPinFor(int zs,int zp,int zr,double m){double a=m*(zs+zp)/2,root=m*(zp-2.5)/2,sunTip=m*(zs+2)/2;double d=Math.Min(5,Math.Min(2*(root-1-PinGap),Math.Min(2*(LowerPlate-.8-a),2*(a-sunTip-1.1))));return Math.Max(LowerPin,Math.Floor(d*10+1e-6)/10);}
  // 7.0.20: блок нижних ступеней стягивают 4 винта мотора насквозь (палуба → кольца → основание → резьба мотора).
  public static double StackBolt(Parameters p){return Drive710.Is23(p)?4:p.MotorHole>=4.5?5:3;}
  public static bool HasMotor(Parameters p){return p.MotorFrame>0&&p.MotorMount>0&&p.MotorHole>0;}
  // Конец вала мотора над нижней гранью основания (торец мотора — z = −высота адаптера).
  public static double MotorTip(Parameters p){return -p.MicroAdapterHeight+(Drive710.Is23(p)?21:Math.Max(MotorStepModel.NemaShaftLength,MotorStepModel.ShaftLength));}
  // {подъём блока ступеней, Z опоры головки винта, длина винта}. Подъём — наименьший, при котором вал мотора кончается не выше 0,5 мм
  // под водилом ступени 1 и стандартный винт входит в резьбу мотора на 3…4 мм (глубина резьбы NEMA 17 обычно 4,5) (без мотора — доходит до низа гайки в основании).
  public static double[] StackScrew(Parameters p,int lower){double t=p.ModelCover,g=p.ModelGap,A=p.MicroAdapterHeight,head=Fasteners.HeadHeight(StackBolt(p));bool motor=HasMotor(p);
   double liftMin=motor?Math.Max(0,MotorTip(p)+.5-(t+3*g+LowerPlateT+LowerGear)):0;liftMin=Math.Ceiling(liftMin*100-1e-6)/100;
   double seatMin=t+liftMin+lower*LowerHeight(p)+t-head-HeadRecess,endHi=motor?-A-3:-A+.5,endLo=motor?-A-4:-A;
   int L=MicroPtkPreset.ScrewLengths.FirstOrDefault(l=>l>=seatMin-endHi-1e-9);double len=L>0?L:Math.Ceiling(seatMin-endHi),seat=Math.Max(seatMin,len+endLo);
   return new[]{liftMin+seat-seatMin,seat,len};}
  public static List<string> LowerProblems(Parameters p,int zs,int zp,int zr,double m,bool motorSun){var e=new List<string>();double fit=Math.Max(.05,p.Clearance),a=m*(zs+zp)/2,sunTip=m*(zs+2)/2,pTip=m*(zp+2)/2,rTip=m*(zr-2)/2;
   if(m<.5-1e-9)e.Add("модуль < 0,5");if(zs<12||zp<12)e.Add("меньше 12 зубьев");if((zs+zp)*Math.Sin(Math.PI/3)<=zp+2)e.Add("сателлиты пересекаются");
   if(m*(zr+2.5)/2>LowerBore-.2+1e-9)e.Add("венец не помещается в кольце корпуса (впадины глубже R"+Engine.F(LowerBore-.2)+")");
   if(m*(zs-2.5)/2<(motorSun?p.Shaft/2+Math.Max(0,p.ShaftClearance)+.6:1.6)-1e-9)e.Add(motorSun?"стенка солнца над валом мотора тоньше 0,6 мм":"солнце слишком мелкое");
   if(m*(zp-2.5)/2-(LowerPin/2+PinGap)<1-1e-9)e.Add("стенка сателлита над печатной осью Ø"+Engine.F(LowerPin)+" тоньше 1 мм");
   if(a+LowerPin/2+.8>LowerPlate+1e-9)e.Add("штифты не помещаются в диске водила");
   if(sunTip+.3+.8>a-LowerPin/2-fit+1e-9)e.Add("отверстие под солнце в диске водила задевает штифты");
   if(e.Count>0)return e;double rho=pTip+SegmentGap,rin=sunTip+SegmentGap,rout=rTip-SegmentGap;try{var seg=CarrierSegment(a,rho,rin,rout,Math.PI/3,2*Math.PI/3);double d=Math.Acos(Math.Max(-1,Math.Min(1,1-rho*rho/(2*a*a))));if(a*(2*Math.PI/3-2*d)<2-1e-9)e.Add("сегмент водила между сателлитами уже 2 мм");}catch{e.Add("между сателлитами нет места для сегмента водила");}
   return e;}
  public static List<Option> LowerOptions(Parameters p,bool motorSun){return Cached(p,motorSun?"low1":"low2",()=>LowerOptionsRaw(p,motorSun));}
  static List<Option> LowerOptionsRaw(Parameters p,bool motorSun){var list=new List<Option>();for(int zs=12;zs<=40;zs++)for(int zr=zs+24;zr<=70;zr++){if((zr-zs)%2!=0||(zr+zs)%3!=0)continue;int zp=(zr-zs)/2;for(int k=130;k>=50;k--){double m=k/100.0;if(LowerProblems(p,zs,zp,zr,m,motorSun).Count==0){list.Add(new Option{Zs=zs,Zr=zr,M=m,Ratio=1+(double)zr/zs});break;}}}return list;}
  public static int Stages(Parameters p){return 1+(p.PlanetLowZs1>0?1:0)+(p.PlanetLowZs2>0?1:0);}
  // Автоподбор: ступени (авто 1–3 или заданное число), зубья и наибольшие модули; наименьшая ошибка отношения, затем наибольший наименьший модуль.
  public static bool Fit(Parameters p){if(!Is(p))return true;p.Planets=3;p.PlanetPin=p.OutputPin;var F=FinalOptions(p);if(F.Count==0)return false;
   int[] counts=p.PlanetStages>=1&&p.PlanetStages<=3?new[]{p.PlanetStages}:new[]{1,2,3};List<Option> L1=null,L2=null;
   foreach(int n in counts){Option bf=new Option(),b1=new Option(),b2=new Option();double bestErr=double.MaxValue,bestM=0;bool found=false;
    if(n>=2&&L1==null)L1=LowerOptions(p,true);if(n>=3&&L2==null)L2=LowerOptions(p,false);
    Action<Option,Option,Option,double> consider=(f,o1,o2,ratio)=>{double err=Math.Abs(ratio/p.Ratio-1);if(err*100>p.RatioTolerance+1e-9)return;double mm=Math.Min(f.M,Math.Min(o1.M==0?9:o1.M,o2.M==0?9:o2.M));if(err<bestErr-1e-9||Math.Abs(err-bestErr)<1e-9&&mm>bestM+1e-9){bestErr=err;bestM=mm;bf=f;b1=o1;b2=o2;found=true;}};
    if(n==1)foreach(var f in F)consider(f,new Option(),new Option(),f.Ratio);
    else if(n==2){foreach(var o1 in L1)foreach(var f in F)consider(f,o1,new Option(),o1.Ratio*f.Ratio);}
    else foreach(var o1 in L1)foreach(var o2 in L2){double r12=o1.Ratio*o2.Ratio;if(Math.Abs(r12*F[0].Ratio/p.Ratio)>50&&r12>p.Ratio)continue;foreach(var f in F)consider(f,o1,o2,r12*f.Ratio);}
    if(!found)continue;
    p.Teeth=bf.Zs;p.PlanetFinalZr=bf.Zr;p.Module=bf.M;p.OutputRadius=Math.Round(bf.M*(bf.Zs+(bf.Zr-bf.Zs)/2)/2,6);
    p.PlanetLowZs1=b1.Zs;p.PlanetLowZr1=b1.Zr;p.PlanetLowM1=b1.M;p.PlanetLowZs2=b2.Zs;p.PlanetLowZr2=b2.Zr;p.PlanetLowM2=b2.M;return true;}
   return false;}
  // Отношения, достижимые при данном числе ступеней (для подсказки): наименьшее и наибольшее.
  public static double[] Range(Parameters p,int n){var F=FinalOptions(p);if(F.Count==0)return null;double lo=F.Min(f=>f.Ratio),hi=F.Max(f=>f.Ratio);if(n>=2){var L1=LowerOptions(p,true);if(L1.Count==0)return null;lo*=L1.Min(o=>o.Ratio);hi*=L1.Max(o=>o.Ratio);}if(n>=3){var L2=LowerOptions(p,false);if(L2.Count==0)return null;lo*=L2.Min(o=>o.Ratio);hi*=L2.Max(o=>o.Ratio);}return new[]{lo,hi};}
 }
 public static partial class Engine {
  static void MicroPlanetary(Result r){var p=r.P;
   if(p.Planets!=3){r.Error("Micro планетарный: ровно 3 сателлита (на 3 из 6 стяжек).","Planets");return;}
   if(p.OutputPins!=6){r.Error("Micro планетарный: 6 стяжек.","OutputPins");return;}
   if(p.Ratio<2||p.Ratio>500){r.Error("Micro планетарный: i от 2 до 500.","Ratio");return;}
   int stages=MicroPlanetPreset.Stages(p);double lower=1;
   for(int k=0;k<stages-1;k++){int zs=k==0?p.PlanetLowZs1:p.PlanetLowZs2,zr=k==0?p.PlanetLowZr1:p.PlanetLowZr2;double m=k==0?p.PlanetLowM1:p.PlanetLowM2;
    var sp=Clone(p);sp.Module=m;var st=new Result{P=sp};st.Z1=zs;st.Z2=zr;st.Zp=(zr-zs)/2;st.Actual=1+(double)zr/zs;st.Envelope=m*zr;st.Gear1=Involute(st.Z1,m,false);st.Gear2=Involute(st.Z2,m,true);st.PlanetGear=Involute(st.Zp,m,false);r.MicroStages.Add(st);lower*=st.Actual;
    if((zr-zs)%2!=0||(zr+zs)%3!=0)r.Error("Ступень "+(k+1)+": неравномерные сателлиты (Zs="+zs+", Zr="+zr+"). Включите автоподбор.","Ratio");
    foreach(string e in MicroPlanetPreset.LowerProblems(p,zs,st.Zp,zr,m,k==0))r.Error("Micro планетарный, ступень "+(k+1)+": "+e+".","Ratio","PlanetStages");}
   if(p.PlanetStages>=1&&p.PlanetStages<=3&&p.PlanetStages!=stages){var probe=Clone(p);if(MicroPlanetPreset.Fit(probe)){r.Error("Число ступеней изменено — включите автоподбор, чтобы подобрать зубья.","PlanetStages");return;}}
   r.Z1=p.Teeth;int zrOut=p.PlanetFinalZr>0?p.PlanetFinalZr:MicroPlanetPreset.Ring(r.Z1,p.Ratio/lower);if(zrOut==0){r.Error("Для Zs="+r.Z1+" нет венца с равномерными 3 сателлитами.","Teeth","Ratio");return;}
   r.Z2=zrOut;r.Zp=(zrOut-r.Z1)/2;r.Actual=lower*r.Z2/r.Z1;r.Envelope=p.Module*r.Z2;if((zrOut-r.Z1)%2!=0||(zrOut+r.Z1)%3!=0)r.Error("Выходная ступень: неравномерные сателлиты. Включите автоподбор.","Ratio");
   if(Math.Abs(r.Actual/p.Ratio-1)*100>p.RatioTolerance+1e-8&&p.AutoFit){var parts=new List<string>();for(int n=1;n<=3;n++){var rg=MicroPlanetPreset.Range(p,n);if(rg!=null)parts.Add(n+" ступ.: "+F(rg[0])+"…"+F(rg[1]));}r.Error("Micro планетарный: i="+F(p.Ratio)+" не подбирается в каркасе "+F(p.Overall)+" мм"+(p.PlanetStages>=1?" при "+p.PlanetStages+" ступ.":"")+" (допуск "+F(p.RatioTolerance)+" %). Достижимо примерно: "+string.Join("; ",parts)+". Внутри диапазона доступны не все значения — увеличьте допуск или число ступеней.","Ratio","PlanetStages","RatioTolerance");return;}
   if(Math.Abs(r.Actual/p.Ratio-1)*100>p.RatioTolerance+1e-8)r.Error("Отношение "+F(r.Actual)+" отличается от "+F(p.Ratio)+" больше допуска "+F(p.RatioTolerance)+" %.","Ratio","RatioTolerance","Teeth");
   double a=p.Module*(r.Z1+r.Zp)/2;if(Math.Abs(a-p.OutputRadius)>1e-4)r.Error("Оси сателлитов (R"+F(a)+") должны совпадать с радиусом стяжек (R"+F(p.OutputRadius)+"): ролики сателлитов надеты на стяжки. Включите автоподбор.","OutputRadius","Module","Teeth");
   foreach(string e in MicroPlanetPreset.Problems(p,r.Z1,r.Zp,r.Z2))r.Error("Micro планетарный: "+e+".","Module","Teeth","Ratio");
   r.Metric("Фактическое отношение",F(r.Actual)+":1 (выход вращается в обратную сторону)");r.Metric("Отклонение от запроса",F((r.Actual/p.Ratio-1)*100)+" %");
   for(int k=0;k<r.MicroStages.Count;k++){var st=r.MicroStages[k];r.Metric("Ступень "+(k+1)+" (венец неподвижен, выход — водило)",st.Z1+" / "+st.Zp+" / "+st.Z2+", m="+F(st.P.Module)+", i="+F(st.Actual));}r.Metric((r.MicroStages.Count>0?"Выходная ступень ":"")+"Солнце / сателлит / венец",r.Z1+" / "+r.Zp+" / "+r.Z2+", m="+F(p.Module)+", i="+F((double)r.Z2/r.Z1));r.Metric("Схема",(r.MicroStages.Count>0?r.MicroStages.Count+" ступ. с неподвижным венцом (выход — водило) → ":"")+"выходная ступень: водило неподвижно, вход — солнце, выход — корпус с венцом");
   r.Metric("Радиус осей сателлитов = радиус стяжек",F(a)+" мм");r.Metric("Делительный Ø венца",F(r.Envelope)+" мм");
   if(r.MicroStages.Count>0){var sc=MicroPlanetPreset.StackScrew(p,r.MicroStages.Count);double bolt=MicroPlanetPreset.StackBolt(p);bool motor=MicroPlanetPreset.HasMotor(p);r.Metric("Крепление ступеней","4 винта M"+F(bolt)+"×"+F(sc[2])+" насквозь "+(motor?"в резьбу мотора":"в гайки основания")+"; блок поднят на "+F(sc[0])+" мм под вал мотора");
    r.Metric("Оси сателлитов нижних ступеней","печатные, Ø"+string.Join(" / ",r.MicroStages.Select(st=>F(MicroPlanetPreset.LowerPinFor(st.Z1,st.Zp,st.Z2,st.P.Module))))+" мм, заодно с нижней половиной водила");
    r.Add("Винт M"+F(bolt)+" DIN 912 — стягивает ступени "+(motor?"с мотором":"с основанием"),"M"+F(bolt)+"×"+F(sc[2]),"4","По геометрии");}
   r.Add("Солнце на входном валу (печать)","z="+r.Z1+", m="+F(p.Module),"1","По геометрии");r.Add("Сателлит (печать)","z="+r.Zp+", m="+F(p.Module)+", отверстие под ролик Ø"+F(p.OutputPin),"3","По геометрии");
   r.Add("Венец в стенке корпуса (печать)","z="+r.Z2+", m="+F(p.Module),"1","По геометрии");r.Add("Алюминиевый ролик M"+F(p.ModelBolt)+"×"+F(p.OutputPin)+"×"+F(p.MicroRollerLength)+" (ось сателлита"+(MicroHeight.Standard(p)?")":"; отрезать по месту)"),"Ø"+F(p.OutputPin)+" × "+F(p.MicroRollerLength)+" на стяжке M"+F(p.ModelBolt),"3",p.MicroRollerLength==10?"BOM референса":"По геометрии");/* 7.0.26: длина ролика следует за высотой */
   r.Add("Опоры корпуса",BearingCatalog.Describe(new[]{p.ModelCaseInner,p.ModelCaseOuter,p.ModelCaseBearingB}),"2","По геометрии");r.Add("Опоры входа",BearingCatalog.Describe(new[]{p.MicroJournal,p.ModelInputBearingD,p.ModelInputBearingB}),"2","По геометрии");
   r.Notes.Add("Micro планетарный: эвольвентные колёса, "+(p.HelixAngle>0?"косой зуб β="+F(p.HelixAngle)+"°":"прямой зуб")+". Прочность зубьев, КПД и люфт не рассчитаны — заявленные референсом 93 %, 1–2 Н·м и ±35′ к этой модели не переносятся.");
  }
  public static bool MicroPlanetFit(Parameters p){return MicroPlanetPreset.Fit(p);}
 }
}
