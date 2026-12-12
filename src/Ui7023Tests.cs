using System;using System.IO;using System.Linq;using System.Collections.Generic;using System.Windows.Forms;
namespace GearLab {
 // 7.0.23: круглая плита под круглым корпусом; подшипники меняются только кнопкой; каталог ГОСТ/ISO; места подшипников; модель подстраивается.
 public static class Ui7023Tests {
  static readonly List<string> lines=new List<string>();static int failures;static string logFile;
  static void Check(bool ok,string name){lines.Add((ok?"PASS ":"FAIL ")+name);if(!ok)failures++;if(logFile!=null)File.AppendAllText(logFile,lines[lines.Count-1]+"\r\n");}
  static CadAssembly Build(Parameters p){var r=Engine.Calculate(Engine.Clone(p));return r.Valid?CadBuilder.Build(r,false):null;}
  public static int Run(string folder){Directory.CreateDirectory(folder);logFile=Path.Combine(folder,"ui7023-progress.txt");File.WriteAllText(logFile,"");
   try{
    Check(typeof(ReleaseSupport).Assembly.GetName().Version.ToString(3)==ReleaseSupport.Version,"application and assembly versions match");
    Check(BearingCatalog.Describe(new double[]{30,42,7}).Contains("61806")&&BearingCatalog.Describe(new double[]{30,42,7}).Contains("ГОСТ 1000806"),"каталог: 30×42×7 = 61806 / ГОСТ 1000806");
    Check(BearingCatalog.Describe(new double[]{30,37,4}).Contains("6706")&&BearingCatalog.Describe(new double[]{30,37,4}).Contains("по ГОСТ аналога нет"),"каталог: 30×37×4 = 6706 (ISO), без ГОСТ — так и написано");
    Check(BearingCatalog.Describe(new double[]{31,38,4}).Contains("нестандартный"),"свой размер 31×38×4 помечен как нестандартный");
    var kinds=new List<KeyValuePair<string,Func<Parameters>>>{new KeyValuePair<string,Func<Parameters>>("Micro циклоида",MicroPreset.Starter),new KeyValuePair<string,Func<Parameters>>("Micro планетарный",MicroPlanetPreset.Starter),new KeyValuePair<string,Func<Parameters>>("Micro ПТК",MicroPtkPreset.Starter)};
    foreach(var k in kinds){var p=k.Value();var before=BearingCatalog.Slots(p).Select(s=>string.Join("x",s.Get(p))).ToList();
     foreach(double size in new[]{56.0,64,80}){var q=Engine.Clone(p);q.Overall=size;q.AutoFit=true;bool fit=Engine.FitOverall(q);var m=fit?Build(q):null;var after=BearingCatalog.Slots(q).Select(s=>string.Join("x",s.Get(q))).ToList();
      Check(fit&&m!=null&&m.Valid&&after.SequenceEqual(before),k.Key+", "+size+" мм: строится, подшипники не изменились ("+string.Join(", ",after)+")");
      if(m!=null&&p.Kind!=4&&size>=57){var plate=m.Parts.First(x=>x.Role=="fixed"&&x.Id.Contains("MICRO_FIXED_BASE")||x.Id.Contains("MICRO_STACK_BASE")).Sections.First(x=>x.Bottom>=-1e-9).Outer;var b=plate.Bounds();Check(plate.Circle&&b[1]<=size/2+1e-6&&b[1]>=28.2-1e-6,k.Key+", "+size+": плита под круглым корпусом — круг Ø"+Engine.F(b[1]-b[0])+" мм, а не квадрат "+size);}}
     var slots=BearingCatalog.Slots(p);Check(slots.Count>=2&&slots.Any(s=>s.Key=="input")&&slots.Any(s=>s.Key=="case")&&(p.Kind!=0||slots.Any(s=>s.Key=="disc")),k.Key+": места подшипников — "+string.Join("; ",slots.Select(s=>s.Title+" ("+s.Where+", "+s.Count+" шт.)")));
     var g=k.Value();g.Overall=64;g.AutoFit=true;Engine.FitOverall(g);var log=BearingCatalog.Pick(g);var gm=Build(g);var caseSpec=BearingCatalog.Find(g.ModelCaseInner,g.ModelCaseOuter,g.ModelCaseBearingB);
     Check(gm!=null&&gm.Valid&&caseSpec!=null&&caseSpec.Gost!=null&&g.ModelCaseOuter>37&&Math.Abs(g.Overall-64)<1e-9,k.Key+", 64 мм, «Подобрать по ГОСТ»: "+string.Join(" | ",log));
     lines.Add("INFO "+k.Key+" ГОСТ 64: "+string.Join(" | ",log));}
    // Свой подшипник → модель подстраивается
    var c=MicroPreset.Starter();var slot=BearingCatalog.Slots(c).First(s=>s.Key=="case");slot.Set(c,new double[]{40,52,7});string msg=BearingCatalog.Apply(c);var cm=Build(c);Check(cm!=null&&cm.Valid&&c.Overall>42&&c.ModelCaseOuter==52&&msg!=null&&msg.Contains("увеличен"),"циклоида 42 мм + опора 61808 40×52×7 не помещается → габарит увеличен до "+Engine.F(c.Overall)+" мм: "+msg);
    var c2=MicroPreset.Starter();c2.Overall=64;Engine.FitOverall(c2);var s2=BearingCatalog.Slots(c2).First(s=>s.Key=="case");s2.Set(c2,new double[]{33,41,5});string m2=BearingCatalog.Apply(c2);Check(m2==null&&Build(c2)!=null&&c2.ModelCaseInner==33&&Math.Abs(c2.Overall-64)<1e-9,"свой размер 33×41×5 в корпусе 64: габарит прежний, модель перестроена (R "+Engine.F(c2.Radius)+") "+m2+" | "+MicroSize.Diagnose(c2));
    var d0=MicroPreset.Starter();var ds=BearingCatalog.Slots(d0).First(s=>s.Key=="disc");ds.Set(d0,new double[]{8,14,4});string m3=BearingCatalog.Apply(d0);var dm=Build(d0);Check(dm!=null&&dm.Valid&&d0.Bore==14,"подшипник дисков свой 8×14×4 вместо 8×12×3,5: "+(m3??"габарит прежний")+" (R "+Engine.F(d0.Radius)+", e "+Engine.F(d0.Eccentric)+")");
    // Окно
    using(var form=new MainForm(new TestDialogs()))form.Ui7023Drive(folder,Check);
    lines.Add((failures==0?"PASS ":"FAIL ")+lines.Count+" assertions");File.WriteAllLines(Path.Combine(folder,"ui7023-results.txt"),lines);return failures==0?0:1;}
   catch(Exception ex){lines.Add("ERROR "+ex);File.WriteAllLines(Path.Combine(folder,"ui7023-results.txt"),lines);return 1;}}
 }
 public partial class MainForm {
  internal void Ui7023Drive(string folder,Action<bool,string> check){Opacity=0;ShowInTaskbar=false;Width=1400;Height=900;Show();animation.Stop();var warm=Engine.Starter(0);Engine.SetPreset(warm,2);Apply(warm,true);Application.DoEvents();
   Apply(MicroPtkPreset.Starter(),true);Application.DoEvents();check(bearingsButton!=null&&bearingsButton.Visible,"кнопка «Подшипники…» на панели");
   ApplyOverall(64,true);Application.DoEvents();check(result.Valid&&p.ModelCaseOuter==37,"ПТК: тянем до 64 мм — подшипник выхода остался 30×37");
   bool done=OpenBearings(d=>{check(d.Count==2,"окно: 2 места у ПТК (вход, выход)");check(d.InfoText("case").Contains("6706"),"окно показывает текущий 6706 (ISO)");d.PickGost();check(d.Log.Count==2,"«Подобрать по ГОСТ»: "+string.Join(" | ",d.Log));if(d.ApplyRows())d.DialogResult=DialogResult.OK;});
   var spec=BearingCatalog.Find(p.ModelCaseInner,p.ModelCaseOuter,p.ModelCaseBearingB);check(done&&result.Valid&&spec!=null&&spec.Gost!=null&&Math.Abs(p.Overall-64)<1e-9,"после «Применить»: выход "+(spec==null?"?":spec.Title)+", габарит 64, расчёт верный; "+footer.Text);
   done=OpenBearings(d=>{d.Set("case",60,78,10);if(d.ApplyRows())d.DialogResult=DialogResult.OK;});check(done&&result.Valid&&p.ModelCaseOuter==78&&p.Overall>64,"выбрали 61812 60×78×10 — габарит вырос до "+Engine.F(p.Overall)+" мм: "+footer.Text);
   done=OpenBearings(d=>{d.Set("case",30,37,4);d.DialogResult=DialogResult.Cancel;});check(!done&&p.ModelCaseOuter==78,"«Отмена» ничего не меняет");
   Hide();}
 }
}
