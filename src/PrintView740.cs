using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Windows.Forms;
using System.Runtime.InteropServices;
namespace GearLab {
 internal sealed class Toolpath720:Control {
  internal Slice720 Data;
  internal int Layer,Count;
  internal bool TopView;
  internal Action OnOrbit;
  float zoom=1,dx,dy,scale,cx,cy,ox,oy,ca,sa,ce,se;
  double yaw=-.72,elevation=.58;
  Point down;bool dragging;
  int[] pixels,basePixels;
  float[] depth,baseDepth;
  int built;
  Bitmap frame;
  public Toolpath720(){
   DoubleBuffered=true;Dock=DockStyle.Fill;BackColor=Color.FromArgb(21,32,44);
   MouseDown+=(s,e)=>{Focus();down=e.Location;};
   MouseUp+=(s,e)=>{if(dragging){dragging=false;ResetCache();}};
   MouseCaptureChanged+=(s,e)=>{if(!Capture&&dragging){dragging=false;ResetCache();}};
   MouseMove+=(s,e)=>{
    if(e.Button!=MouseButtons.None)dragging=true;
    if(e.Button==MouseButtons.Left)Orbit(e.X-down.X,e.Y-down.Y);
    else if(e.Button==MouseButtons.Right||e.Button==MouseButtons.Middle){dx+=e.X-down.X;dy+=e.Y-down.Y;ResetCache();}
    down=e.Location;
   };
   MouseWheel+=(s,e)=>{float next=Math.Max(.35f,Math.Min(24,zoom*(e.Delta>0?1.15f:1/1.15f)));float k=next/zoom;
    dx=(e.X-Width/2f)*(1-k)+dx*k;dy=(e.Y-Height/2f)*(1-k)+dy*k;zoom=next;ResetCache();};
   Resize+=(s,e)=>ResetCache();DoubleClick+=(s,e)=>Fit();
  }
  internal void Orbit(int x,int y){
   if(TopView){TopView=false;yaw=0;elevation=Math.PI/2;if(OnOrbit!=null)OnOrbit();}
   yaw+=x*.012;elevation=Math.Max(-Math.PI/2,Math.Min(Math.PI/2,elevation+y*.012));ResetCache();
  }
  internal void Fit(){zoom=1;dx=dy=0;yaw=-.72;elevation=.58;ResetCache();}
  void ResetCache(){built=0;Invalidate();}
  protected override void Dispose(bool disposing){if(disposing&&frame!=null)frame.Dispose();base.Dispose(disposing);}
  PointF Map(float x,float y,float z,out float d){
   float a=x-cx,b=y-cy,f=sa*a+ca*b;
   d=(-ce*f+se*z)*scale;
   return new PointF(ox+(ca*a-sa*b)*scale,oy-(se*f+ce*z)*scale);
  }
  // Orthographic depth test for each deposited bead. Rasterize along its major axis.
  void DrawLayer(int index,int count,bool past){
   var layer=Data.Layers[index];float h=(float)Data.HeightAt(index),z=(float)layer.Z-h*.5f;
   int width=Width,height=Height;
   for(int i=0;i<Math.Min(count,layer.Lines.Count);i++){
    var l=layer.Lines[i];float d0,d1;
    var a=Map(l.X,l.Y,z,out d0);var b=Map(l.U,l.V,z,out d1);
    float vx=b.X-a.X,vy=b.Y-a.Y,len=vx*vx+vy*vy;
    float cross=len<.0001f?1:ce*ce*vx*vx/len;
    float radius=Math.Max(.66f,.5f*scale*(float)Math.Sqrt(l.Width*l.Width*(1-cross)+h*h*cross));
    bool swap=Math.Abs(vy)>Math.Abs(vx);
    float x0=swap?a.Y:a.X,y0=swap?a.X:a.Y,u=swap?vy:vx,v=swap?vx:vy;
    float slope=Math.Abs(u)<.001f?0:v/u;
    int maxX=swap?height:width,maxY=swap?width:height;
    int first=Math.Max(0,(int)(x0+Math.Min(0,u)-radius)),last=Math.Min(maxX-1,(int)(x0+Math.Max(0,u)+radius));
    var c=l.Painted&&l.Kind<3?Color.Gold:Slice720.Colors[l.Kind];float light=(past?.82f:1f)*(.84f+.16f*se*se);
    for(int x=first;x<=last;x++){
     float line=y0+slope*(x-x0);
     int end=Math.Min(maxY-1,(int)(line+1.5f*radius));
     for(int y=Math.Max(0,(int)(line-1.5f*radius));y<=end;y++){
      float t=len<.0001f?(d1>d0?1:0):Math.Max(0,Math.Min(1,((x-x0)*u+(y-y0)*v)/len));
      float ex=x-x0-t*u,ey=y-y0-t*v,q=(ex*ex+ey*ey)/(radius*radius);
      if(q>1)continue;
      int at=swap?x*width+y:y*width+x;
      float d=d0+(d1-d0)*t+radius*(1-q)*.45f;
      if(depth[at]>d)continue;
      depth[at]=d;
      float k=Math.Min(1,light*(1-.28f*q-.12f*(swap?ex:ey)/radius));
      pixels[at]=unchecked((int)0xff000000)|((int)(c.R*k)<<16)|((int)(c.G*k)<<8)|(int)(c.B*k);
     }
    }
   }
  }
  protected override void OnPaint(PaintEventArgs e){
   var g=e.Graphics;g.Clear(BackColor);
   if(Data==null){TextRenderer.DrawText(g,"Выберите деталь и нажмите «Эмуляция печати»",Font,ClientRectangle,Color.LightSteelBlue,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);return;}
   if(Width<10||Height<10)return;
   float w=Data.Right-Data.Left,h=Data.High-Data.Low,z=(float)Data.Layers.Last().Z;
   cx=(Data.Left+Data.Right)/2;cy=(Data.Low+Data.High)/2;
   ca=TopView?1:(float)Math.Cos(yaw);sa=TopView?0:(float)Math.Sin(yaw);
   ce=TopView?0:(float)Math.Cos(elevation);se=TopView?1:(float)Math.Sin(elevation);
   float span=(float)Math.Sqrt(w*w+h*h+z*z);
   scale=Math.Max(.01f,Math.Min((Width-40)/Math.Max(1,TopView?w:span),(Height-54)/Math.Max(1,TopView?h:Math.Max(span*.72f,Math.Abs(se)*(Math.Abs(sa)*w+Math.Abs(ca)*h)+ce*z))))*zoom;
   ox=Width/2f+dx;oy=Height/2f+dy+z*.5f*ce*scale-8;
   if(!TopView&&se>0)using(var pen=new Pen(Color.FromArgb(43,61,78))){
    float d;int n=(int)Math.Ceiling(span/20)+1;
    for(int i=-n;i<=n;i++){
     g.DrawLine(pen,Map(cx+i*10,cy-n*10,0,out d),Map(cx+i*10,cy+n*10,0,out d));
     g.DrawLine(pen,Map(cx-n*10,cy+i*10,0,out d),Map(cx+n*10,cy+i*10,0,out d));
    }
   }
   int size=Width*Height;
   if(frame==null||frame.Width!=Width||frame.Height!=Height){
    if(frame!=null)frame.Dispose();frame=new Bitmap(Width,Height,PixelFormat.Format32bppArgb);
    basePixels=new int[size];baseDepth=new float[size];pixels=new int[size];depth=new float[size];built=0;
   }
   if(built>Layer)built=0;
   if(built==0){Array.Clear(basePixels,0,size);for(int i=0;i<size;i++)baseDepth[i]=float.MinValue;}
   Array.Copy(basePixels,pixels,size);Array.Copy(baseDepth,depth,size);
   if(!TopView&&built<Layer){
    int jump=dragging?Math.Max(1,Layer/22):1;
    while(built<Layer){DrawLayer(built,int.MaxValue,true);built=Math.Min(Layer,built+jump);}
    Array.Copy(pixels,basePixels,size);Array.Copy(depth,baseDepth,size);
   }
   DrawLayer(Layer,Count,false);
   var info=frame.LockBits(ClientRectangle,ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);
   try{Marshal.Copy(pixels,0,info.Scan0,size);}finally{frame.UnlockBits(info);}
   g.DrawImageUnscaled(frame,0,0);
   var current=Data.Layers[Layer];
   if(Count>0&&Count<current.Lines.Count){
    var last=current.Lines[Count-1];float d;var p=Map(last.U,last.V,(float)current.Z,out d);
    g.FillEllipse(Brushes.White,p.X-4,p.Y-4,8,8);g.DrawEllipse(Pens.Black,p.X-4,p.Y-4,8,8);
   }
   TextRenderer.DrawText(g,TopView?"Один слой   ·   вид сверху":dragging?"Быстрый просмотр":se>0?"Объём   ·   сетка 10 мм":"Объём   ·   вид снизу",Font,new Point(12,10),Color.LightSteelBlue);
   TextRenderer.DrawText(g,"ЛКМ  вращение     ПКМ  сдвиг     Колесо  масштаб",Font,new Point(12,Height-26),Color.LightSteelBlue);
  }
 }
}
