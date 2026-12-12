using System;using System.Linq;using System.IO;using System.Threading;
namespace GearLab {
 public static class PrintTest720 {
  public static int Run(string folder){
   folder=Path.GetFullPath(folder);Directory.CreateDirectory(folder);
   Action<string> log=s=>File.AppendAllText(Path.Combine(folder,"report.txt"),s+Environment.NewLine);
   try{
    var p=Engine.Starter(0);Engine.SetPreset(p,7);var r=Engine.Calculate(p);var m=CadBuilder.Build(r,false);
    if(!r.Valid||!m.Valid)throw new Exception("assembly");
    var excluded=m.Parts.First(x=>x.Reference);
    try{PrintExport.Unit720(m,excluded);throw new Exception("reference accepted");}catch(Exception ex){if(ex.Message=="reference accepted")throw;}
    foreach(bool support in new[]{false,true}){
     var part=m.Parts.First(x=>x.Id.EndsWith("MICRO_FIXED_BASE"));
     var data=Slice720.Run(m,part,Path.Combine(folder,Guid.NewGuid().ToString("N")),support,CancellationToken.None);
     if(!support)using(var ui=new Simulation720(m,part.Id))ui.Verify720(data,folder);
     log(data.FileName+" "+data.Layers.Count+" layers "+data.Time+" "+data.Weight+"g "+data.Warning);
     log(string.Join(" / ",Enumerable.Range(0,8).Select(i=>Slice720.Kinds[i]+" "+Math.Round(data.Layers.Sum(l=>l.Length[i])))));
     if(data.Layers.Count<10||data.Layers.Sum(l=>l.Length[0])<10||data.Layers.Any(l=>l.Length[2]>0)!=support)throw new Exception("extrusion or support");
    }
    for(int i=0;i<Slice720.Profiles.Length;i++){
     var disc=m.Parts.First(x=>x.Id.EndsWith("CYCLOID_DISC_A"));
     var data=Slice720.Run(m,disc,Path.Combine(folder,"disc-"+i),false,CancellationToken.None,i);
     log(Slice720.Profiles[i]+" "+data.Layers.Count+" layers "+data.HeightAt(0)+" / "+data.HeightAt(1));
     if(Math.Abs(data.HeightAt(1)-(.08+i*.04))>.001)throw new Exception("unexpected layer thickness");
    }
    log("PASS");return 0;
   }catch(Exception e){log(e.ToString());return 1;}
  }
 }
}
