using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Diagnostics;
using System.Threading;
using System.Web.Script.Serialization;
using System.Drawing;
using System.Windows.Forms;
namespace GearLab {
 internal struct Stroke720 {
  internal float X,Y,U,V,Width,Seconds;
  internal int Kind;internal bool Painted;
 }
 internal sealed class Layer720 {
  internal double Z;
  internal List<Stroke720> Lines=new List<Stroke720>();
  internal double[] Length=new double[8];
 }
 internal sealed class Slice720 {
  internal double HeightAt(int i){return Layers[i].Z-(i==0?0:Layers[i-1].Z);}
  internal readonly List<Layer720> Layers=new List<Layer720>();
  internal string Time="",Weight="",Warning="",FileName;
  internal float Left=float.MaxValue,Right=float.MinValue,Low=float.MaxValue,High=float.MinValue;
  internal static readonly string[] Kinds={"Стенки","Заполнение","Поддержки","Мост","Нависание","Без опоры","Зазор","Поверхность"};
  internal static readonly Color[] Colors={Color.FromArgb(74,207,191),Color.FromArgb(104,148,191),Color.FromArgb(163,131,238),Color.FromArgb(255,185,65),Color.FromArgb(254,116,60),Color.FromArgb(255,65,98),Color.FromArgb(242,215,92),Color.FromArgb(138,215,234)};
  static int Feature(string s){
   s=s.ToLowerInvariant();
   if(s.Contains("support"))return 2;
   if(s.Contains("floating"))return 5;
   if(s.Contains("bridge"))return 3;
   if(s.Contains("overhang"))return 4;
   if(s.Contains("gap infill"))return 6;
   if(s.Contains("surface"))return 7;
   return s.Contains("infill")?1:0;
  }
  static float Num(string s){return float.Parse(s,NumberStyles.Float,CultureInfo.InvariantCulture);}
  internal static Slice720 Read(string path,CancellationToken token){
   var data=new Slice720{FileName=path};Layer720 layer=null;
   int kind=0,expected=0;bool painted=false,relative=false,absolute=true,printer=false,petg=false,nozzle=false,ended=false;
   float x=float.NaN,y=float.NaN,e=0,width=.42f,feed=3000;
   foreach(string raw in File.ReadLines(path)){
    token.ThrowIfCancellationRequested();
    string s=raw.Trim();
    if(s.StartsWith(";")){
     if(s.StartsWith("; total layer number:"))expected=int.Parse(s.Split(':')[1]);
     if(s.Contains("total estimated time:"))data.Time=s.Substring(s.IndexOf("total estimated time:")+21).Trim();
     if(s.StartsWith("; total filament weight [g]"))data.Weight=s.Split(':').Last().Trim();
     if(s.StartsWith("; GearLab offline toolpaths "))printer=true;
     if(s=="; filament_type = PETG")petg=true;
     if(s=="; nozzle_diameter = 0.4")nozzle=true;
     if(s=="; CHANGE_LAYER"){layer=new Layer720();data.Layers.Add(layer);kind=0;}
     if(s.StartsWith("; Z_HEIGHT:")&&layer!=null)layer.Z=Num(s.Split(':')[1]);
     if(s.StartsWith("; LINE_WIDTH:"))width=Num(s.Split(':')[1]);
     if(s.StartsWith("; FEATURE:"))kind=Feature(s);if(s.StartsWith("; PAINT:"))painted=s.EndsWith("on");
     if(s.StartsWith("; GearLab end")&&layer!=null){ended=true;break;}
     continue;
    }
    s=s.Split(';')[0].Trim();
    if(s=="M83")relative=true;if(s=="M82")relative=false;
    if(s=="G90")absolute=true;if(s=="G91")absolute=false;
    if(layer==null)continue;
    if(!(s.StartsWith("G1 ")||s.StartsWith("G0 ")||s.StartsWith("G92 ")||s.StartsWith("G2 ")||s.StartsWith("G3 ")))continue;
    float u=x,v=y,delta=0,ci=0,cj=0;bool reset=s.StartsWith("G92 ");
    foreach(string word in s.Split(' ')){
     if(word.Length<2)continue;
     switch(word[0]){
      case 'X':u=Num(word.Substring(1))+(absolute||reset?0:x);break;
      case 'Y':v=Num(word.Substring(1))+(absolute||reset?0:y);break;
      case 'I':ci=Num(word.Substring(1));break;case 'J':cj=Num(word.Substring(1));break;case 'F':feed=Num(word.Substring(1));break;
      case 'E':float value=Num(word.Substring(1));delta=relative?value:value-e;e=reset||!relative?value:e+value;break;
     }
    }
    if(!reset&&delta>0&&!float.IsNaN(x+y+u+v)){
     if(s.StartsWith("G2 ")||s.StartsWith("G3 ")){
      double radius=Math.Sqrt(ci*ci+cj*cj),cx=x+ci,cy=y+cj;
      if(radius<.0001||Math.Abs(Math.Sqrt((u-cx)*(u-cx)+(v-cy)*(v-cy))-radius)>.15)
       throw new Exception("Проверьте центр дуги I/J в G-коде.");
      double start=Math.Atan2(-cj,-ci),sweep=Math.Atan2(v-cy,u-cx)-start;
      if(s.StartsWith("G2 ")){if(sweep>=0)sweep-=Engine.Tau;}else if(sweep<=0)sweep+=Engine.Tau;
      int steps=Math.Max(2,(int)Math.Ceiling(Math.Abs(sweep)/Math.Min(.15,Math.Sqrt(.08/radius))));
      if(steps>10000)throw new Exception("Слишком большая дуга в G-коде.");
      for(int k=1;k<=steps;k++){
       double angle=start+sweep*k/steps;
       float nx=k==steps?u:(float)(cx+radius*Math.Cos(angle)),ny=k==steps?v:(float)(cy+radius*Math.Sin(angle));
       Segment(data,layer,x,y,nx,ny,kind,width,feed,painted);x=nx;y=ny;
      }
     }else if(x!=u||y!=v)Segment(data,layer,x,y,u,v,kind,width,feed,painted);
    }
    x=u;y=v;
   }
   if(!printer||!petg||!nozzle||!ended||expected!=data.Layers.Count||expected==0||data.Layers.Any(l=>l.Z<=0)||data.Right<=data.Left)
    throw new Exception("Неверная структура траекторий GearLab. Экспорт остановлен.");
   if(data.Left<0||data.Low<0||data.Right>256||data.High>256||data.Layers.Last().Z>256||data.Layers.Any(l=>l.Lines.Any(a=>Math.Min(a.X,a.U)<18&&Math.Min(a.Y,a.V)<28)))throw new Exception("Траектория выходит за рабочую область стола.");
   return data;
  }
  static void Segment(Slice720 data,Layer720 layer,float x,float y,float u,float v,int kind,float width,float feed,bool painted){
     float length=(float)Math.Sqrt((x-u)*(x-u)+(y-v)*(y-v));
     data.Left=Math.Min(data.Left,Math.Min(x,u));data.Right=Math.Max(data.Right,Math.Max(x,u));
     data.Low=Math.Min(data.Low,Math.Min(y,v));data.High=Math.Max(data.High,Math.Max(y,v));
     layer.Lines.Add(new Stroke720{X=x,Y=y,U=u,V=v,Kind=kind,Painted=painted,Width=width,Seconds=length*60/Math.Max(1,feed)});
     layer.Length[kind]+=length;
  }
  internal static readonly string[] Profiles={"0.08","0.12","0.16","0.20","0.24","0.28"};
  internal static Slice720 Run(CadAssembly model,CadPart part,string dir,bool supports,CancellationToken token,int profile=3){
   return Plate760.Single(model,part).Slice(dir,supports,profile,token);
  }
 }
}

