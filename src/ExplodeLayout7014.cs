using System;using System.Linq;using System.Collections.Generic;using System.Runtime.CompilerServices;
namespace GearLab {
 // 7.0.14: разнесённый вид по порядку сборки вдоль оси, а не по номеру детали в списке.
 // Узлы (деталь + её шарики/кольца подшипника + приливы, печатаемые с ней) раскладываются по высоте нижней грани:
 // что ставится раньше — ниже. Винты выходят над тем ярусом, где у них головка, гайки — под ярусом своей детали.
 // Опорные модели (мотор) не двигаются.
 public static class ExplodeLayout {
  static readonly ConditionalWeakTable<CadAssembly,Dictionary<CadPart,double>> cache=new ConditionalWeakTable<CadAssembly,Dictionary<CadPart,double>>();
  public static double Of(CadAssembly model,CadPart part){if(model==null||part==null)return 0;var map=cache.GetValue(model,Build);double v;return map.TryGetValue(part,out v)?v:0;}
  static double[] Z(CadPart p){var a=new CadAssembly();a.Parts.Add(p);var b=a.Bounds();return new[]{b[4],b[5]};}
  public static Dictionary<CadPart,double> Build(CadAssembly model){var result=new Dictionary<CadPart,double>();var byId=new Dictionary<string,CadPart>();foreach(var p in model.Parts)if(!byId.ContainsKey(p.Id))byId[p.Id]=p;
   Func<CadPart,CadPart> owner=p=>{var q=p;for(int i=0;i<4;i++){if(q.BearingSource!=null){q=q.BearingSource;continue;}CadPart h;if(q.PrintWith!=null&&byId.TryGetValue(q.PrintWith,out h)){q=h;continue;}break;}return q;};
   var units=model.Parts.Select(owner).Distinct().Where(p=>!p.Reference&&p.Role!="fastener"&&(p.Sections.Count>0||p.MeshOverride!=null)).ToList();if(units.Count==0)return result;
   var z=units.ToDictionary(p=>p,Z);double lo=z.Values.Min(v=>v[0]),hi=z.Values.Max(v=>v[1]),gap=Math.Max(4,Math.Min(25,.22*(hi-lo)));
   var levels=new List<double>();foreach(double b in units.Select(p=>z[p][0]).OrderBy(v=>v)){if(levels.Count==0||b-levels[levels.Count-1]>.5)levels.Add(b);}
   Func<double,int> rank=b=>{int r=0;for(int i=0;i<levels.Count;i++)if(levels[i]<=b+.5)r=i;return r;};
   var unitOffset=units.ToDictionary(p=>p,p=>rank(z[p][0])*gap);
   foreach(var p in model.Parts){var o=owner(p);if(o.Reference||p.Reference){result[p]=0;continue;}double v;
    if(o.Role=="fastener"){var zz=Z(o);bool nut=o.Id.Contains("NUT")||o.Label.StartsWith("Гайка");
     if(nut){var c=o.Sections.Count>0?o.Sections[0].Outer.Center():new System.Drawing.PointF();double mid=(zz[0]+zz[1])/2;var host=units.Where(u=>z[u][0]<=zz[0]+.5&&z[u][1]>=zz[1]-.5&&u.Sections.Any(s=>s.Bottom<=mid&&s.Top>=mid&&s.Outer.Contains(c.X,c.Y))).OrderBy(u=>z[u][1]-z[u][0]).FirstOrDefault();result[p]=(host==null?0:unitOffset[host])-.8*gap;}
     else result[p]=(rank(zz[1]-1)+.8)*gap;continue;}
    result[p]=unitOffset.TryGetValue(o,out v)?v:0;}
   return result;}
 }
}
