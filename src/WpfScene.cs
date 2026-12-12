using System;using System.IO;using System.Linq;using System.Collections.Generic;using System.Diagnostics;using System.Threading;using System.Threading.Tasks;using System.Windows;using System.Windows.Controls;using System.Windows.Input;using System.Windows.Media;using System.Windows.Media.Media3D;using System.Windows.Media.Imaging;

namespace GearLab {

 public sealed class SceneNode {

  public CadPart Part;public SceneMesh WaveOriginal;public double WavePhase=double.NaN;public SceneMesh Source,Marker;public MeshGeometry3D Frozen,MarkerFrozen;public PartMotion Motion;public Model3DGroup Group;public GeometryModel3D Surface,Cap,Mark;public MatrixTransform3D Transform;

  public Matrix3D Pose=Matrix3D.Identity,LastClipPose;public int LastAxis=-99;public double LastCoordinate=double.NaN;public bool LastPositive;public int Index;public bool HasClip,InScene,Staged,DisplayDirty=true;public Material Material;public string Parent;

 }

 public sealed partial class WpfScene:IDisposable {

  public Grid Root=new Grid();public Viewport3D Viewport=new Viewport3D();public OrbitCamera Camera=new OrbitCamera();public List<SceneNode> Nodes=new List<SceneNode>();public HashSet<string> Hidden=new HashSet<string>();public event Action Loaded;public event Action ViewChanged;public event Action<string> Picked;public event Action<string,int> TrianglePicked;public Point3D LastPickPoint;public bool Ready,Exploded,HideHousing,ShowMarkers=true;public int Axis=-1;public double Coordinate;public bool Positive;public double Phase;public int MeshBuildCount;public double BuildMilliseconds,LastPoseMilliseconds;public int TriangleCount;public string Error;public Result Result;

  readonly BeltMotion belt=new BeltMotion();readonly Model3DGroup models=new Model3DGroup();readonly ModelVisual3D visual=new ModelVisual3D();readonly Dictionary<int,Material> materials=new Dictionary<int,Material>();readonly TextBlock status=new TextBlock(),help=new TextBlock();CancellationTokenSource cancellation;int generation;bool disposed;Point previous,start;bool dragging,panning;bool fitPending;string selected;static readonly object buildLock=new object();

  public WpfScene(){

   Camera.Changed+=()=>{UpdateEnvironment();if(ViewChanged!=null)ViewChanged();};Root.Background=new SolidColorBrush(Color.FromRgb(246,249,252));Root.Focusable=true;Viewport.Camera=Camera.Camera;Viewport.IsHitTestVisible=false;Root.Children.Add(Viewport);visual.Content=models;Viewport.Children.Add(visual);status.Foreground=Brushes.SlateGray;status.Margin=new Thickness(12);status.IsHitTestVisible=false;status.VerticalAlignment=VerticalAlignment.Top;Root.Children.Add(status);help.Text="ЛКМ — вращение · СКМ / Shift+ЛКМ — сдвиг · колесо — масштаб · F — вписать";help.Foreground=Brushes.SlateGray;help.FontSize=11;help.Margin=new Thickness(12);help.VerticalAlignment=VerticalAlignment.Bottom;help.IsHitTestVisible=false;Root.Children.Add(help);

   Root.MouseDown+=(s,e)=>{if(e.ChangedButton!=MouseButton.Left&&e.ChangedButton!=MouseButton.Middle)return;CancelCameraTween();Root.Focus();if(e.ClickCount==2&&!MoveParts){Fit();e.Handled=true;return;}previous=start=e.GetPosition(Root);dragging=true;panning=e.ChangedButton==MouseButton.Middle||(Keyboard.Modifiers&ModifierKeys.Shift)!=0;if(MoveParts&&!panning){Pick(start);BeginPartDrag(selected,start);}Root.CaptureMouse();Root.Cursor=panning||movingPart!=null?Cursors.SizeAll:Cursors.Hand;e.Handled=true;};

   Root.MouseMove+=(s,e)=>{if(!dragging)return;var point=e.GetPosition(Root);if(movingPart!=null)DragPart(point);else if(panning){manual750=true;Camera.Pan(point.X-previous.X,point.Y-previous.Y,Root.ActualWidth);}else Camera.Orbit(point.X-previous.X,point.Y-previous.Y);previous=point;e.Handled=true;};

   Root.MouseUp+=(s,e)=>{if(!dragging)return;var end=e.GetPosition(Root);bool click=!panning&&movingPart==null&&(end-start).Length<4;EndPartDrag(false);dragging=false;Root.ReleaseMouseCapture();Root.Cursor=Cursors.Arrow;if(click)Pick(end);e.Handled=true;};Root.LostMouseCapture+=(s,e)=>{EndPartDrag(false);dragging=false;Root.Cursor=Cursors.Arrow;};

   Root.MouseWheel+=(s,e)=>{manual750=true;CancelCameraTween();var point=e.GetPosition(Root);Camera.Zoom(e.Delta,point.X,point.Y,Root.ActualWidth,Root.ActualHeight);e.Handled=true;};Root.KeyDown+=(s,e)=>{CancelCameraTween();if(e.Key==Key.Escape&&movingPart!=null){EndPartDrag(true);dragging=false;Root.ReleaseMouseCapture();e.Handled=true;}else if(e.Key==Key.F||e.Key==Key.Home){Fit();e.Handled=true;}else if(e.Key==Key.Left||e.Key==Key.Right){Camera.Orbit(e.Key==Key.Left?-8:8,0);e.Handled=true;}else if(e.Key==Key.Up||e.Key==Key.Down){Camera.Orbit(0,e.Key==Key.Up?-8:8);e.Handled=true;}};

   Root.SizeChanged+=(s,e)=>{if((fitPending||!manual750)&&Ready&&Root.ActualWidth>1&&Root.ActualHeight>1){fitPending=false;Fit();}else Camera.Update();};Lights();InitializeWorkspace();appliedQuality=AppSettings.Current.Quality;ApplyAppearance();AppSettings.Changed+=SettingsChanged;

  }

  void Lights(){models.Children.Clear();models.Children.Add(new AmbientLight(Color.FromRgb(110,110,110)));models.Children.Add(new DirectionalLight(Color.FromRgb(180,180,180),new Vector3D(-.3,.5,-1)));models.Children.Add(new DirectionalLight(Color.FromRgb(90,90,90),new Vector3D(.7,-.3,.2)));}

  Material GetMaterial(System.Drawing.Color c){int key=c.ToArgb();Material m;if(materials.TryGetValue(key,out m))return m;var b=new SolidColorBrush(Color.FromRgb(c.R,c.G,c.B));b.Freeze();m=new DiffuseMaterial(b);m.Freeze();materials[key]=m;return m;}

  public void SetResult(Result result,bool asynchronous){if(result!=null&&ReferenceEquals(Result==null?null:Result.Model,result.Model)){Result=result;return;}EndPartDrag(false);StopMotion();offsets.Clear();selected=null;Result=result;NotifyPlacement();int ticket=++generation;if(cancellation!=null)cancellation.Cancel();cancellation=new CancellationTokenSource();var token=cancellation.Token;Ready=false;Error=null;Nodes.Clear();Lights();status.Text="Подготовка 3D-сборки…";

   if(result==null||(result.Model!=null&&result.Model.Parts.Count==0&&result.Model.Errors.Count==0)){Ready=true;status.Text="3D-сцена · миллиметры · сетка 10 мм";Fit();if(Loaded!=null)Loaded();return;}if(result.Model==null||!result.Model.Valid){status.Text="3D-сборка недоступна. "+(result!=null&&result.Model!=null?string.Join(";",result.Model.Errors):"Рассчитайте передачу.");return;}

   var input=result;Action<List<SceneNode>,double> complete=(nodes,ms)=>{if(disposed||ticket!=generation)return;Nodes=nodes;BuildMilliseconds=ms;TriangleCount=Nodes.Sum(n=>n.Source.Triangles);MeshBuildCount=nodes.Count;foreach(var node in Nodes){node.Group=new Model3DGroup();node.Surface=new GeometryModel3D();node.Cap=new GeometryModel3D();node.Mark=new GeometryModel3D();node.Transform=new MatrixTransform3D();node.Material=PartMaterial(node.Part);node.Surface.Material=node.Material;node.Surface.Geometry=node.Frozen;node.Mark.Geometry=ShowMarkers?node.MarkerFrozen:null;node.Mark.Material=GetMaterial(System.Drawing.Color.FromArgb(248,192,68));node.Cap.Material=GetMaterial(System.Drawing.Color.FromArgb(232,150,53));node.Group.Children.Add(node.Surface);node.Group.Children.Add(node.Cap);node.Group.Children.Add(node.Mark);node.Group.Transform=node.Transform;}belt.Build(input,GetMaterial(System.Drawing.Color.FromArgb(248,192,68)));Ready=true;RefreshVisibility();UpdatePose(Phase,true);Fit();fitPending=Root.ActualWidth<2;status.Text="";Select(selected);NotifyPlacement();BeginAssembly();if(Loaded!=null)Loaded();};

   if(!asynchronous){var watch=Stopwatch.StartNew();var nodes=BuildNodes(input,token);complete(nodes,watch.Elapsed.TotalMilliseconds);return;}

   Task.Factory.StartNew(()=>{var watch=Stopwatch.StartNew();var nodes=BuildNodes(input,token);return new Tuple<List<SceneNode>,double>(nodes,watch.Elapsed.TotalMilliseconds);},token).ContinueWith(task=>{if(disposed||ticket!=generation)return;Root.Dispatcher.BeginInvoke(new Action(()=>{if(disposed||ticket!=generation)return;if(task.IsCanceled)return;if(task.IsFaulted){Error=task.Exception.GetBaseException().Message;status.Text="Не удалось подготовить 3D: "+Error;return;}complete(task.Result.Item1,task.Result.Item2);}));});

  }

  static List<SceneNode> BuildNodes(Result result,CancellationToken token){lock(buildLock){token.ThrowIfCancellationRequested();// Детали одного подшипника (кольца, шарики, сепаратор) получают общий номер: в разнесённом виде подшипник остаётся целым.
   var list=new List<SceneNode>();int index=0;var bearingIndex=new Dictionary<CadPart,int>();foreach(var part in result.Model.Parts){token.ThrowIfCancellationRequested();var mesh=SceneMesher.Build(part,token);int own;if(part.BearingSource==null)own=index++;else if(!bearingIndex.TryGetValue(part.BearingSource,out own)){own=index++;bearingIndex[part.BearingSource]=own;}var node=new SceneNode{Part=part,Source=mesh,Frozen=mesh.Geometry(),Motion=PartMotion.Bind(result,part),Index=own};if(part.Role=="shaft")node.Marker=MakeMarker(part);else if(result.P.CycloidLayout==1&&part.Id.EndsWith("_CASE_WALL"))node.Marker=CaseMarker(part);if(node.Marker!=null)node.MarkerFrozen=node.Marker.Geometry();list.Add(node);}return list;}}

  static SceneMesh CaseMarker(CadPart part){var s=part.Sections[0];if(!s.Outer.Circle)return null;double r=s.Outer.R+.03,a=-Math.PI/4-.035,b=a+.07,lo=part.Sections.Min(q=>q.Bottom),hi=part.Sections.Max(q=>q.Top),z0=lo+(hi-lo)*.2,z1=lo+(hi-lo)*.8;return new SceneMesh{Points=new[]{new Point3D(r*Math.Cos(a),r*Math.Sin(a),z0),new Point3D(r*Math.Cos(b),r*Math.Sin(b),z0),new Point3D(r*Math.Cos(b),r*Math.Sin(b),z1),new Point3D(r*Math.Cos(a),r*Math.Sin(a),z1)},Normals=new[]{new Vector3D(Math.Cos(a),Math.Sin(a),0),new Vector3D(Math.Cos(b),Math.Sin(b),0),new Vector3D(Math.Cos(b),Math.Sin(b),0),new Vector3D(Math.Cos(a),Math.Sin(a),0)},Indices=new[]{0,1,2,0,2,3}};}

  static SceneMesh MakeMarker(CadPart part){var section=part.Sections.Last();if(!section.Outer.Circle||section.Outer.R<.1)return null;var l=section.Outer;double z=section.Top+.025,r=l.R*.85,inner=section.Holes.Where(h=>h.Circle&&Math.Abs(h.X-l.X)<1e-5&&Math.Abs(h.Y-l.Y)<1e-5).Select(h=>h.R).DefaultIfEmpty(0).Max();if(inner>=r)r=l.R*.97;if(inner>=r)return null;Point3D[] points;if(inner>0){inner+=Math.Min(.03,(r-inner)/4);points=new[]{new Point3D(l.X+inner,l.Y,z),new Point3D(l.X+r,l.Y,z),new Point3D(l.X+r*Math.Cos(.45),l.Y+r*Math.Sin(.45),z),new Point3D(l.X+inner*Math.Cos(.45),l.Y+inner*Math.Sin(.45),z)};}else points=new[]{new Point3D(l.X,l.Y,z),new Point3D(l.X+r,l.Y,z),new Point3D(l.X+r*Math.Cos(.45),l.Y+r*Math.Sin(.45),z)};return new SceneMesh{Points=points,Normals=Enumerable.Repeat(new Vector3D(0,0,1),points.Length).ToArray(),Indices=points.Length==4?new[]{0,1,2,0,2,3}:new[]{0,1,2}};}



  public bool Visible(SceneNode n){return !Hidden.Contains(n.Part.Id)&&!(HideHousing&&n.Part.Role=="housing");}

  public void RefreshVisibility(){if(!Ready)return;
   int index=3;
   foreach(var node in Nodes){
    bool visible=Visible(node);
    if(visible!=node.InScene){
     node.DisplayDirty=true;
     if(visible)models.Children.Insert(index,node.Group);
     else models.Children.Remove(node.Group);
     node.InScene=visible;
    }
    if(visible)index++;
   }
   if(loadGroup.Children.Count>0&&!models.Children.Contains(loadGroup))models.Children.Insert(index,loadGroup);
   if(loadGroup.Children.Count==0)models.Children.Remove(loadGroup);
   if(Axis<0&&belt.PartId!=null&&!Hidden.Contains(belt.PartId)){if(!models.Children.Contains(belt.Group))models.Children.Add(belt.Group);}
   else models.Children.Remove(belt.Group);
   UpdatePose(Phase);}

  public void Select(string id){selected=id;var unit=new HashSet<string>(id==null?new string[0]:UnitNodes(id).Select(n=>n.Part.Id));foreach(var node in Nodes)node.Surface.Material=unit.Contains(node.Part.Id)?GetMaterial(System.Drawing.Color.FromArgb(246,189,70)):node.Material;NotifyPlacement();}

  public void UpdatePose(double phase,bool force=false){Phase=phase;if(!Ready)return;var watch=Stopwatch.StartNew();foreach(var node in Nodes){if(Result.Wave!=null&&node.Motion.Kind=="waveFlex"&&node.WavePhase!=phase){if(node.WaveOriginal==null)node.WaveOriginal=node.Source;node.Source=WaveMotion.Deform(node.WaveOriginal,Result.Wave,phase);node.Frozen=node.Source.Geometry();node.WavePhase=phase;node.DisplayDirty=true;}double explosion=ExplosionOf(node);var offset=Offset(node.Part.Id);Matrix3D pose=node.Part.Placement*node.Motion.At(phase,explosion);pose.Translate(offset);bool changed=pose!=node.Pose;node.Pose=pose;if(!Visible(node)){node.DisplayDirty=true;continue;}bool refresh=force||node.DisplayDirty;node.DisplayDirty=false;

    if(Axis<0){if(refresh||node.HasClip||!ReferenceEquals(node.Surface.Geometry,node.Frozen)){node.Surface.Geometry=node.Frozen;node.Cap.Geometry=null;node.Mark.Geometry=ShowMarkers?node.MarkerFrozen:null;node.Mark.Transform=Transform3D.Identity;node.Group.Transform=node.Transform;node.HasClip=false;}if(assembling){node.Transform.Matrix=AssemblyPose(node,pose);node.Staged=true;}else if(changed||refresh||node.Staged){node.Transform.Matrix=pose;node.Staged=false;}continue;}

    bool local=Axis==2;double coordinate=local?Coordinate-explosion-offset.Z:Coordinate;bool clipChanged=refresh||node.LastAxis!=Axis||node.LastCoordinate!=coordinate||node.LastPositive!=Positive||(!local&&pose!=node.LastClipPose);

    if(clipChanged){var transform=local?Matrix3D.Identity:pose;var result=MeshSection.Clip(node.Source,transform,Axis,coordinate,Positive,Math.Max(1e-7,Camera.Span*1e-8));node.Surface.Geometry=result.Body.Indices.Length>0?result.Body.Geometry():null;node.Cap.Geometry=result.Cap.Indices.Length>0?result.Cap.Geometry():null;if(node.Marker!=null&&ShowMarkers){var marker=MeshSection.Clip(node.Marker,transform,Axis,coordinate,Positive,Math.Max(1e-7,Camera.Span*1e-8));node.Mark.Geometry=marker.Body.Indices.Length>0?marker.Body.Geometry():null;}else node.Mark.Geometry=null;node.LastAxis=Axis;node.LastCoordinate=coordinate;node.LastPositive=Positive;node.LastClipPose=pose;node.HasClip=true;}

    node.Group.Transform=local?node.Transform:Transform3D.Identity;if(local&&(changed||refresh))node.Transform.Matrix=pose;

   }if(Axis<0&&belt.PartId!=null){var node=Nodes.First(n=>n.Part.Id==belt.PartId);belt.Update(phase,ExplosionOf(node));var beltOffset=Offset(node.Part.Id);if(assembling){double beltLocal=(assembleSeconds-node.Index*assembleStep)/AssemblePartSeconds;beltOffset.Z+=beltLocal<=0?assembleDrop*40:(1-SceneAnimation.EaseOut(beltLocal))*assembleDrop;}belt.Group.Transform=new TranslateTransform3D(beltOffset);}LastPoseMilliseconds=watch.Elapsed.TotalMilliseconds;

  }

  public void ConfigureSection(int axis,double coordinate,bool positive){if(axis>=0)FinishPresentation();Axis=axis;Coordinate=coordinate;Positive=positive;RefreshVisibility();UpdatePose(Phase,true);}

  public void SetExploded(bool enabled){if(Exploded==enabled)return;if(CanAnimate){BeginExplode(enabled);return;}exploding=false;Exploded=enabled;UpdatePose(Phase,true);Fit();}

  public Rect3D Bounds(bool visibleOnly){Rect3D bounds=Rect3D.Empty;if(!Ready)return bounds;foreach(var n in Nodes){if(visibleOnly&&!Visible(n))continue;var transformed=new MatrixTransform3D(n.Pose).TransformBounds(n.Frozen.Bounds);bounds.Union(transformed);}return bounds;}

  bool manual750; public void Fit(){manual750=false;CancelCameraTween();var bounds=Bounds(true);if(bounds.IsEmpty)bounds=Bounds(false);if(HasConstruction)bounds.Union(constructionMesh.Geometry().Bounds);if(bounds.IsEmpty)bounds=new Rect3D(-50,-50,0,100,100,20);Camera.Fit(bounds,Math.Max(.1,Root.ActualWidth/Math.Max(1,Root.ActualHeight)));environmentWidth=-1;UpdateEnvironment();}

  public void FocusPart(string id){var unit=UnitNodes(id).ToList();if(unit.Count==0)return;var box=Rect3D.Empty;foreach(var node in unit)box.Union(new MatrixTransform3D(node.Pose).TransformBounds(node.Frozen.Bounds));Camera.Fit(box,Math.Max(.1,Root.ActualWidth/Math.Max(1,Root.ActualHeight)));}

  internal void Pick(Point point){if(!Ready)return;var origin=Camera.ScreenPoint(point.X,point.Y,Math.Max(1,Root.ActualWidth),Math.Max(1,Root.ActualHeight))+Camera.Direction*Math.Max(Camera.Span*3,10);double closest=double.MaxValue;string id=null;int pickedVertex=-1;VisualTreeHelper.HitTest(visual,null,hit=>{var ray=hit as RayMeshGeometry3DHitTestResult;if(ray!=null&&ray.DistanceToRayOrigin<closest){var node=Nodes.FirstOrDefault(n=>ReferenceEquals(n.Surface,ray.ModelHit)||ReferenceEquals(n.Cap,ray.ModelHit)||ReferenceEquals(n.Mark,ray.ModelHit));if(node!=null){closest=ray.DistanceToRayOrigin;id=node.Part.Id;pickedVertex=ray.VertexIndex1;LastPickPoint=ray.PointHit;}}return HitTestResultBehavior.Continue;},new RayHitTestParameters(origin,-Camera.Direction));Select(id);if(Picked!=null)Picked(id);if(TrianglePicked!=null)TrianglePicked(id,pickedVertex);}

  public void SavePng(string file,int width,int height){FinishPresentation();Root.Measure(new Size(width,height));Root.Arrange(new Rect(0,0,width,height));Root.UpdateLayout();Camera.Update();var bitmap=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);bitmap.Render(Viewport);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using(var stream=File.Create(file))encoder.Save(stream);}

  public void Dispose(){if(disposed)return;AppSettings.Changed-=SettingsChanged;disposed=true;StopMotion();generation++;if(cancellation!=null){cancellation.Cancel();cancellation.Dispose();}Nodes.Clear();models.Children.Clear();}

 }

}



