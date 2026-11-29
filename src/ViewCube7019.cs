using System;using System.Linq;using System.Collections.Generic;using System.Windows;using System.Windows.Controls;using System.Windows.Input;using System.Windows.Media;using System.Windows.Media.Imaging;using System.Windows.Media.Media3D;using System.Windows.Threading;

namespace GearLab {

 // 7.0.19: куб вида в углу 3D-окна (как ViewCube во Fusion 360).
 // Щелчок по грани — вид с этой стороны, по ребру или углу — промежуточный вид (всего 26 направлений).
 // Перетаскивание по кубу вращает камеру; кнопка «⌂» — изометрия и вписать. Куб поворачивается вместе с камерой.
 public sealed class ViewCube {
  public const double Size=112;
  public static readonly string[] Labels={"СПРАВА","СЛЕВА","СЗАДИ","СПЕРЕДИ","СВЕРХУ","СНИЗУ"};
  // Нормали граней: +X, −X, +Y, −Y, +Z, −Z. «Спереди» — вид с −Y, как в пресете камеры.
  static readonly Vector3D[] Normals={new Vector3D(1,0,0),new Vector3D(-1,0,0),new Vector3D(0,1,0),new Vector3D(0,-1,0),new Vector3D(0,0,1),new Vector3D(0,0,-1)};
  // Направление «вправо» на грани — как у камеры, смотрящей на эту грань (текст читается без зеркала).
  static readonly Vector3D[] Rights={new Vector3D(0,1,0),new Vector3D(0,-1,0),new Vector3D(-1,0,0),new Vector3D(1,0,0),new Vector3D(1,0,0),new Vector3D(1,0,0)};
  static readonly Vector3D[] Ups={new Vector3D(0,0,1),new Vector3D(0,0,1),new Vector3D(0,0,1),new Vector3D(0,0,1),new Vector3D(0,1,0),new Vector3D(0,-1,0)};
  public readonly Grid Panel=new Grid{Width=Size,Height=Size+26,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,8,10,0)};
  public readonly Viewport3D Viewport=new Viewport3D{Width=Size,Height=Size,VerticalAlignment=VerticalAlignment.Top};
  readonly OrthographicCamera camera=new OrthographicCamera{Width=3.7,NearPlaneDistance=.1,FarPlaneDistance=20};
  readonly GeometryModel3D[] faces=new GeometryModel3D[6];readonly Material[] normal=new Material[6],hover=new Material[6];
  readonly OrbitCamera orbit;readonly Action fit;readonly Action cancel;
  Point start,last;bool down,moved;int hot=-1;
  DispatcherTimer timer;double fromYaw,fromPitch,toYaw,toPitch;DateTime tweenStart;public const double TweenSeconds=.35;
  public event Action<Vector3D> Navigated;

  public ViewCube(OrbitCamera orbit,Action fit,Action cancel){this.orbit=orbit;this.fit=fit;this.cancel=cancel;
   var group=new Model3DGroup();group.Children.Add(new AmbientLight(Colors.White));
   for(int i=0;i<6;i++){normal[i]=FaceMaterial(Labels[i],false);hover[i]=FaceMaterial(Labels[i],true);var mesh=new MeshGeometry3D();Point3D c=(Point3D)Normals[i];var r=Rights[i];var u=Ups[i];
    mesh.Positions=new Point3DCollection{c-r-u,c+r-u,c+r+u,c-r+u};mesh.TextureCoordinates=new PointCollection{new Point(0,1),new Point(1,1),new Point(1,0),new Point(0,0)};mesh.TriangleIndices=new Int32Collection{0,1,2,0,2,3};
    faces[i]=new GeometryModel3D(mesh,normal[i]);group.Children.Add(faces[i]);}
   group.Children.Add(Edges());
   Viewport.Camera=camera;Viewport.Children.Add(new ModelVisual3D{Content=group});Viewport.Cursor=Cursors.Hand;Viewport.ToolTip="Куб вида: грань, ребро или угол — вид с этой стороны; перетаскивание — вращение";
   Panel.Children.Add(Viewport);var home=new Button{Content="⌂ ISO",Padding=new Thickness(6,1,6,1),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Bottom,ToolTip="Изометрия и вписать модель"};home.Click+=(s,e)=>{Stop();orbit.Preset("Изометрия");fit();};Panel.Children.Add(home);
   Viewport.MouseLeftButtonDown+=(s,e)=>{if(cancel!=null)cancel();Stop();down=true;moved=false;start=last=e.GetPosition(Viewport);Viewport.CaptureMouse();e.Handled=true;};
   Viewport.MouseMove+=(s,e)=>{var p=e.GetPosition(Viewport);if(down){if(!moved&&(p-start).Length>3)moved=true;if(moved)orbit.Orbit(p.X-last.X,p.Y-last.Y);last=p;e.Handled=true;return;}Hover(Hit(p));};
   Viewport.MouseLeave+=(s,e)=>{if(!down)Hover(null);};
   Viewport.MouseLeftButtonUp+=(s,e)=>{if(!down)return;down=false;Viewport.ReleaseMouseCapture();if(!moved){var d=Hit(e.GetPosition(Viewport));if(d.HasValue)Go(d.Value);}e.Handled=true;};
   Viewport.MouseDown+=(s,e)=>{if(e.ChangedButton!=MouseButton.Left)e.Handled=true;};
   Sync();}

  static Material FaceMaterial(string text,bool hot){const int px=128;var border=new Border{Width=px,Height=px,Background=new SolidColorBrush(hot?Color.FromRgb(120,178,236):Color.FromRgb(226,232,240)),BorderBrush=new SolidColorBrush(Color.FromRgb(96,110,128)),BorderThickness=new Thickness(3),Child=new TextBlock{Text=text,FontFamily=new FontFamily("Segoe UI"),FontWeight=FontWeights.Bold,FontSize=text.Length>6?19:22,Foreground=new SolidColorBrush(Color.FromRgb(36,48,64)),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center}};
   border.Measure(new Size(px,px));border.Arrange(new Rect(0,0,px,px));border.UpdateLayout();var bmp=new RenderTargetBitmap(px,px,96,96,PixelFormats.Pbgra32);bmp.Render(border);bmp.Freeze();var brush=new ImageBrush(bmp);brush.Freeze();var m=new DiffuseMaterial(brush);m.Freeze();return m;}

  static GeometryModel3D Edges(){var w=new MeshWriter();double e=1.002;var corners=new List<Point3D>();for(int i=0;i<8;i++)corners.Add(new Point3D((i&1)==0?-e:e,(i&2)==0?-e:e,(i&4)==0?-e:e));for(int a=0;a<8;a++)for(int b=a+1;b<8;b++){int diff=a^b;if(diff==1||diff==2||diff==4)WpfScene.Segment(w,corners[a],corners[b],.035);}var brush=new SolidColorBrush(Color.FromRgb(70,82,98));brush.Freeze();var m=new DiffuseMaterial(brush);return new GeometryModel3D(w.Finish().Geometry(),m){BackMaterial=m};}

  // Направление вида по точке на кубе: ось грани — её знак; две другие оси — знак, если точка у края (|t|>0,55), иначе 0.
  public static Vector3D Region(Point3D p){double[] v={p.X,p.Y,p.Z};int face=0;for(int i=1;i<3;i++)if(Math.Abs(v[i])>Math.Abs(v[face]))face=i;var d=new double[3];for(int i=0;i<3;i++)d[i]=i==face?Math.Sign(v[i]):Math.Abs(v[i])>.55?Math.Sign(v[i]):0;return new Vector3D(d[0],d[1],d[2]);}

  public Vector3D? HitAt(Point p){return Hit(p);}
  Vector3D? Hit(Point p){Vector3D? found=null;VisualTreeHelper.HitTest(Viewport,null,r=>{var ray=r as RayMeshGeometry3DHitTestResult;if(ray!=null&&faces.Contains(ray.ModelHit)){found=Region(ray.PointHit);return HitTestResultBehavior.Stop;}return HitTestResultBehavior.Continue;},new PointHitTestParameters(p));return found;}

  void Hover(Vector3D? d){int face=-1;if(d.HasValue){var v=d.Value;for(int i=0;i<6;i++)if(Vector3D.DotProduct(v,Normals[i])>.5&&Math.Abs(v.X)+Math.Abs(v.Y)+Math.Abs(v.Z)==1)face=i;}if(face==hot)return;if(hot>=0)faces[hot].Material=normal[hot];hot=face;if(hot>=0)faces[hot].Material=hover[hot];}

  // Углы камеры для направления: рыскание по XY, наклон по Z. Сверху/снизу — «перед» модели внизу экрана, как в пресете «Сверху».
  public static void Angles(Vector3D d,double currentYaw,out double yaw,out double pitch){d.Normalize();double h=Math.Sqrt(d.X*d.X+d.Y*d.Y);pitch=Math.Atan2(d.Z,h);if(pitch>Math.PI/2-1e-3)pitch=Math.PI/2-1e-6;if(pitch<-Math.PI/2+1e-3)pitch=-Math.PI/2+1e-6;yaw=h<1e-9?-Math.PI/2:Math.Atan2(d.Y,d.X);double delta=yaw-currentYaw;while(delta>Math.PI)delta-=2*Math.PI;while(delta<-Math.PI)delta+=2*Math.PI;yaw=currentYaw+delta;}

  public void Go(Vector3D d){Angles(d,orbit.Yaw,out toYaw,out toPitch);fromYaw=orbit.Yaw;fromPitch=orbit.Pitch;tweenStart=DateTime.Now;if(timer==null){timer=new DispatcherTimer(DispatcherPriority.Render){Interval=TimeSpan.FromMilliseconds(15)};timer.Tick+=(s,e)=>Step();}timer.Start();if(Navigated!=null)Navigated(d);}
  // Без анимации (для тестов и программного вызова).
  public void Jump(Vector3D d){Stop();Angles(d,orbit.Yaw,out toYaw,out toPitch);orbit.Yaw=toYaw;orbit.Pitch=toPitch;orbit.Update();}
  void Step(){double k=Math.Min(1,(DateTime.Now-tweenStart).TotalSeconds/TweenSeconds);double e=SceneAnimation.EaseInOut(k);orbit.Yaw=fromYaw+(toYaw-fromYaw)*e;orbit.Pitch=fromPitch+(toPitch-fromPitch)*e;orbit.Update();if(k>=1)Stop();}
  public void Stop(){if(timer!=null)timer.Stop();}
  public bool Turning{get{return timer!=null&&timer.IsEnabled;}}

  // Куб повторяет поворот основной камеры.
  public void Sync(){var d=orbit.Direction;camera.Position=new Point3D(d.X*6,d.Y*6,d.Z*6);camera.LookDirection=-d;camera.UpDirection=orbit.Up;}
 }

 public sealed partial class WpfScene {
  public ViewCube Cube;
  void InitializeViewCube(){Cube=new ViewCube(Camera,()=>Fit(),()=>CancelCameraTween());Root.Children.Add(Cube.Panel);Camera.Changed+=()=>Cube.Sync();}
 }
}
