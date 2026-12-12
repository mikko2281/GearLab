using System;using System.Linq;using System.Collections.Generic;

namespace GearLab {

 // 7.0.23: каталог покупных радиальных шарикоподшипников и «места» подшипников в редукторе.
 // Обозначения ГОСТ 8338/ГОСТ 520 даны только для серий с известным соответствием: 618xx ↔ 10008xx, 619xx ↔ 10009xx, 60xx ↔ 10x, 62xx ↔ 20x, 6xx ↔ xx.
 // Ряд 67xx (6706 = 61706) продаётся как ISO, обозначения по ГОСТ для него в каталоге нет.
 public sealed class BearingSpec {
  public string Iso,Gost;public double d,D,B;
  public BearingSpec(string iso,string gost,double d,double D,double b){Iso=iso;Gost=gost;this.d=d;this.D=D;B=b;}
  public string Size{get{return Engine.F(d)+"×"+Engine.F(D)+"×"+Engine.F(B);}}
  public string Title{get{return Iso+" · "+Size+(Gost!=null?" · ГОСТ "+Gost:" · ISO, ГОСТ не указан");}}
 }

 public sealed class BearingSlot {
  public string Key,Title,Where;public int Count;public Func<Parameters,double[]> Get;public Action<Parameters,double[]> Set;
 }

 public static class BearingCatalog {
  public static readonly List<BearingSpec> All=Build();
  static List<BearingSpec> Build(){var l=new List<BearingSpec>();
   Action<string,string,double,double,double> a=(iso,gost,d,D,B)=>l.Add(new BearingSpec(iso,gost,d,D,B));
   a("625","25",5,16,5);a("626","26",6,19,6);a("627","27",7,22,7);a("608","18",8,22,7);
   a("61900","1000900",10,22,6);a("61901","1000901",12,24,6);a("61902","1000902",15,28,7);a("61903","1000903",17,30,7);a("61904","1000904",20,37,9);a("61905","1000905",25,42,9);a("61906","1000906",30,47,9);a("61907","1000907",35,55,10);a("61908","1000908",40,62,12);
   a("61800",null,10,19,5);a("61801",null,12,21,5);a("61802",null,15,24,5);a("61803",null,17,26,5);
   a("61804","1000804",20,32,7);a("61805","1000805",25,37,7);a("61806","1000806",30,42,7);a("61807","1000807",35,47,7);a("61808","1000808",40,52,7);a("61809","1000809",45,58,7);a("61810","1000810",50,65,7);a("61811","1000811",55,72,9);a("61812","1000812",60,78,10);a("61813","1000813",65,85,10);a("61814","1000814",70,90,10);a("61815","1000815",75,95,10);a("61816","1000816",80,100,10);a("61817","1000817",85,110,13);a("61818","1000818",90,115,13);
   a("6000","100",10,26,8);a("6001","101",12,28,8);a("6002","102",15,32,9);a("6003","103",17,35,10);a("6004","104",20,42,12);a("6005","105",25,47,12);a("6006","106",30,55,13);
   a("6200","200",10,30,9);a("6201","201",12,32,10);a("6202","202",15,35,11);a("6203","203",17,40,12);
   foreach(var s in MicroSize.Series)a(s[0]==30?"6706 (61706)":"67"+((int)s[0]/5).ToString("00"),null,s[0],s[1],s[2]);
   return l;}
  public static BearingSpec Find(double d,double D,double B){return All.FirstOrDefault(s=>Math.Abs(s.d-d)<1e-6&&Math.Abs(s.D-D)<1e-6&&Math.Abs(s.B-B)<1e-6);}
  public static string Describe(double[] v){var s=Find(v[0],v[1],v[2]);return s!=null?s.Title:Engine.F(v[0])+"×"+Engine.F(v[1])+"×"+Engine.F(v[2])+" · нестандартный: в каталоге нет, на заказ или точить";}

  // Места подшипников в текущей компоновке (что задаёт каждое место — поля Parameters).
  public static List<BearingSlot> Slots(Parameters p){var l=new List<BearingSlot>();if(p==null)return l;bool micro=MicroSize.Is(p);
   if(micro){
    l.Add(new BearingSlot{Key="input",Title="Входной вал",Where=p.Kind==4?"задняя опора в основании и передняя в ступице выхода":"задняя опора в основании и передняя в торцевой плите",Count=2,Get=q=>new[]{q.MicroJournal,q.ModelInputBearingD,q.ModelInputBearingB},Set=(q,v)=>{q.MicroJournal=v[0];q.ModelInputBearingD=v[1];q.ModelInputBearingB=v[2];}});
    l.Add(new BearingSlot{Key="case",Title=p.Kind==4?"Выход (сепаратор)":"Корпус (выход)",Where=p.Kind==4?"на ступице выхода, под крышкой":"нижняя и верхняя опоры вращающегося корпуса",Count=p.Kind==4?1:2,Get=q=>new[]{q.ModelCaseInner>0?q.ModelCaseInner:30,q.ModelCaseOuter>0?q.ModelCaseOuter:37,q.ModelCaseBearingB},Set=(q,v)=>{q.ModelCaseInner=v[0];q.ModelCaseOuter=v[1];q.ModelCaseBearingB=v[2];}});}
   if(p.Kind==0&&p.BearingSimulation)l.Add(new BearingSlot{Key="disc",Title="Диски на эксцентрике",Where="в центре каждого циклоидального диска",Count=Math.Max(1,p.Discs),Get=q=>new[]{q.BearingInner,q.Bore,q.BearingWidth},Set=(q,v)=>{q.BearingInner=v[0];q.Bore=v[1];q.BearingWidth=v[2];}});
   return l;}

  // Модель подстраивается под выбранные подшипники: тот же габарит, а если не помещается — габарит растёт.
  public static string Apply(Parameters p){return Fit760.Resolve(p,null);} internal static string LegacyFit(Parameters p){double size=p.Overall;var q=Engine.Clone(q0(p));q.AutoFit=true;if(Engine.FitOverall(q)&&Valid(q)){Copy(q,p);return p.Overall>size?"Габарит увеличен до "+Engine.F(p.Overall)+" мм под выбранную опору.":null;}
   double step=MicroSize.Is(p)?1:2,max=MicroSize.Is(p)?MicroSize.Max:2000;for(double s=Math.Max(size,MicroSize.Is(p)?MicroSize.Base:10)+step;s<=max;s+=step){var t=Engine.Clone(p);t.Overall=s;t.AutoFit=true;if(Engine.FitOverall(t)&&Valid(t)){Copy(t,p);return "Габарит увеличен с "+Engine.F(size)+" до "+Engine.F(s)+" мм, чтобы поместились подшипники.";}}
   return "С этими подшипниками редуктор не строится ни в одном габарите до "+Engine.F(max)+" мм.";}
  static Parameters q0(Parameters p){return p;}
  public static bool Valid(Parameters p){var r=Engine.Calculate(Engine.Clone(p));if(!r.Valid)return false;var m=CadBuilder.Build(r,false);return m.Valid;}
  static void Copy(Parameters from,Parameters to){foreach(var prop in typeof(Parameters).GetProperties().Where(x=>x.CanWrite))prop.SetValue(to,prop.GetValue(from,null),null);}

  // «Подобрать по ГОСТ»: для каждого места — покупной подшипник (сначала ГОСТ, затем ISO), габарит не меняется.
  // Вход и диски — самый компактный подходящий; корпус/выход — самый крупный, который помещается.
  public static List<string> Pick(Parameters p){var log=new List<string>();foreach(var slot in Slots(p)){var current=slot.Get(p);var cands=Candidates(p,slot,current).ToList();BearingSpec chosen=null;
    foreach(bool gostOnly in new[]{true,false}){foreach(var c in cands.Where(x=>!gostOnly||x.Gost!=null)){var t=Engine.Clone(p);slot.Set(t,new[]{c.d,c.D,c.B});t.AutoFit=true;if(!Engine.FitOverall(t)||!Valid(t))continue;chosen=c;Copy(t,p);break;}if(chosen!=null)break;}
    log.Add(slot.Title+": "+(chosen!=null?chosen.Title:"покупного подходящего нет — оставлен "+Describe(current)));}
   return log;}
  static IEnumerable<BearingSpec> Candidates(Parameters p,BearingSlot slot,double[] cur){
   if(slot.Key=="case"){double size=MicroSize.Size(p);return All.Where(s=>s.D<=size-4.9&&s.d>=20).OrderByDescending(s=>s.D).ThenByDescending(s=>s.d);}
   if(slot.Key=="input")return All.Where(s=>s.d>p.Shaft+2*p.Web&&s.d<=12&&s.D<=24).OrderBy(s=>s.D).ThenBy(s=>s.d);
   return All.Where(s=>s.d>=cur[0]-2&&s.D<=cur[1]+12).OrderBy(s=>s.D);}
 }
}
