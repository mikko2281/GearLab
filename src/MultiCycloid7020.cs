using System;using System.Linq;using System.Collections.Generic;

namespace GearLab {

 // 7.0.20: многоступенчатый (многоэтажный) циклоидальный редуктор в обычной компоновке.
 // Ступени — стандартные циклоидальные с неподвижным кольцом и выходом через пальцы; выход ступени k вращает эксцентриковый
 // вал ступени k+1 на общей оси, все ступени в одном корпусе (CompoundReducer, общий вал). i = i1·i2·…
 public static class MultiCycloid {
  public const int MinStage=5,MaxStage=60,MaxStages=3;
  public static bool Is(Parameters p){return p!=null&&p.Kind==0&&p.CycloidLayout==0&&p.CycloidStages>1;}

  // Целые передаточные числа ступеней: ближайшее произведение, затем самые близкие друг к другу.
  public static int[] Split(double ratio,int stages){int[] best=null;double bestErr=double.MaxValue,bestSpread=double.MaxValue;var cur=new int[stages];
   Action<int,double> walk=null;walk=(k,prod)=>{if(k==stages){double err=Math.Abs(prod-ratio)/ratio,spread=cur.Max()/(double)cur.Min();if(err<bestErr-1e-12||Math.Abs(err-bestErr)<=1e-12&&spread<bestSpread){bestErr=err;bestSpread=spread;best=(int[])cur.Clone();}return;}int from=k==0?MinStage:cur[k-1];for(int a=from;a<=MaxStage;a++){if(prod*a>ratio*3&&a>from)break;cur[k]=a;walk(k+1,prod*a);}};
   walk(0,1);return best.OrderByDescending(x=>x).ToArray();}
  public static int Quick(int key,int stages){if(stages>=3)return key==8?125:key==9?216:key==20?500:key==30?1000:3000;return key==8?50:key==9?100:key==20?200:key==30?400:900;}
  public static double Min(int stages){return Math.Pow(MinStage,stages);}public static double Max(int stages){return Math.Pow(MaxStage,stages);}

  public static TransmissionTrain Train(Parameters p,int[] ratios,List<string> errors){var t=new TransmissionTrain{Name="Циклоидальный "+string.Join(" × ",ratios)+" в одном корпусе",InputRpm=Math.Max(.1,p.InputRpm),InputTorque=p.InputTorque,SharedHousing=new SharedHousingSettings{Enabled=true}};string parent=null;Parameters prev=null;
   for(int k=0;k<ratios.Length;k++){var q=Engine.Clone(p);q.CycloidStages=1;q.Ratio=ratios[k];q.RingOutput=false;q.IntegratedRing=true;q.CycloidLayout=0;
    if(prev!=null){q.Shaft=prev.OutputShaft;q.BearingInner=Math.Max(q.BearingInner,q.Shaft+4);q.ModelInputBearingD=Math.Max(q.ModelInputBearingD,q.Shaft+14);}
    if(q.AutoFit&&q.Overall>0&&!Engine.FitOverall(q))errors.Add("Ступень "+(k+1)+" ("+ratios[k]+":1) не помещается в габарит Ø"+Engine.F(q.Overall)+" мм.");
    var stage=new TrainStage{Id="STAGE"+(k+1),Name="Циклоидальная ступень "+(k+1)+" · "+ratios[k]+":1",Parent=parent,Parameters=q};t.Stages.Add(stage);parent=stage.Id;prev=q;}
   return t;}

  public static Result Calculate(Parameters input){var p=Engine.Clone(input);int n=Math.Max(2,Math.Min(MaxStages,p.CycloidStages));var fail=new Result{P=p};
   if(p.Ratio<Min(n)||p.Ratio>Max(n)){fail.Error(n+" ступени циклоиды: i от "+Engine.F(Min(n))+" до "+Engine.F(Max(n))+" (каждая ступень "+MinStage+"–"+MaxStage+":1).","Ratio","CycloidStages");return fail;}
   var ratios=Split(p.Ratio,n);var errors=new List<string>();var t=Train(p,ratios,errors);if(errors.Count>0){foreach(var e in errors)fail.Error(e,"Overall","Ratio");return fail;}
   TrainSolution s;try{s=TrainSolver.Solve(t,true);}catch(Exception ex){fail.Error("Многоступенчатый циклоидальный: "+ex.Message,"Ratio","CycloidStages");return fail;}
   if(!s.Valid){foreach(var e in s.Errors)fail.Error("Многоступенчатый циклоидальный: "+e,"Ratio","CycloidStages");return fail;}
   var first=s.States[t.Stages[0].Id].Result;var r=first;r.Model=s.Scene.Model;r.Train=s.Scene.Train;foreach(var kv in s.Scene.TrainMotions)r.TrainMotions[kv.Key]=kv.Value;r.InputFrame=s.Scene.InputFrame;r.OutputFrame=s.Scene.OutputFrame;r.Actual=Math.Abs(s.TotalRatio);
   var b=r.Model.Bounds();r.Width=b[1]-b[0];r.Height=b[3]-b[2];r.Depth=b[5]-b[4];r.MultiStages=t.Stages.Select(x=>x.Parameters).ToList();
   r.Metric("Ступени циклоиды",string.Join(" × ",ratios)+" = "+Engine.F(r.Actual)+":1"+(Math.Abs(r.Actual-p.Ratio)>1e-9?" (задано "+Engine.F(p.Ratio)+")":""));for(int k=0;k<t.Stages.Count;k++){var st=s.States[t.Stages[k].Id];r.Metric("Ступень "+(k+1),ratios[k]+":1 · "+Engine.F(st.InputRpm)+" → "+Engine.F(Math.Abs(st.OutputRpm))+" об/мин · момент на выходе "+Engine.F(Math.Abs(st.OutputTorque))+" Н·м");}
   r.Metric("Общий корпус","Ø"+Engine.F(Math.Max(r.Width,r.Height))+" × "+Engine.F(r.Depth)+" мм");
   r.Notes.Insert(0,"Многоступенчатый циклоидальный: "+t.Stages.Count+" ступени на общей оси в одном корпусе. Кольца неподвижны, выход ступени (пальцы) вращает эксцентриковый вал следующей. i = "+string.Join(" × ",ratios)+" = "+Engine.F(r.Actual)+". Чертёж сверху показывает ступень 1; 3D — всю сборку.");foreach(var note in s.Notes)r.Notes.Add(note);
   r.Notes.Add("Момент растёт к выходу: последняя ступень нагружена в "+Engine.F(ratios.Take(ratios.Length-1).Aggregate(1.0,(a,x)=>a*x))+" раз сильнее первой. Прочность ступеней, КПД цепочки и люфт не проверены.");
   return r;}
 }
}
