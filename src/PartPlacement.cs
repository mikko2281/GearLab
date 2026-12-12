using System;using System.Linq;using System.Collections.Generic;using System.Windows;using System.Windows.Media.Media3D;
namespace GearLab {
 public sealed partial class WpfScene {
  readonly Dictionary<string,Vector3D> offsets=new Dictionary<string,Vector3D>();
  public bool MoveParts;public int MoveAxis=-1;public event Action PlacementChanged;public event Action<string,Vector3D> PlacementCommitted;
  string movingPart;Vector3D dragOffset;Point dragPoint;
  public string SelectedId{get{return selected;}}
  // 7.0.19: сдвиг хранится по узлу (подшипник целиком, деталь с приливами, мотор) — детали узла двигаются вместе.
  Dictionary<string,string> unitCache;List<SceneNode> unitNodes;
  public string UnitOf(string id){if(id==null)return null;if(Result!=null&&Result.Robot!=null)return id;if(unitCache==null||!ReferenceEquals(unitNodes,Nodes)||unitCache.Count!=Nodes.Count){unitNodes=Nodes;unitCache=new Dictionary<string,string>();foreach(var n in Nodes)unitCache[n.Part.Id]=PartUnits.Key(n.Part);}string key;return unitCache.TryGetValue(id,out key)?key:id;}
  public IEnumerable<SceneNode> UnitNodes(string id){string key=UnitOf(id);return Nodes.Where(n=>n.Part.Id==id||key!=null&&UnitOf(n.Part.Id)==key);}
  public Vector3D Offset(string id){Vector3D v;string key=UnitOf(id);return key!=null&&offsets.TryGetValue(key,out v)?v:new Vector3D();}
  public bool SetOffset(string id,Vector3D value){if(!Ready||id==null||!Nodes.Any(n=>n.Part.Id==id)||!Finite(value.X)||!Finite(value.Y)||!Finite(value.Z)||Math.Abs(value.X)>10000||Math.Abs(value.Y)>10000||Math.Abs(value.Z)>10000)return false;string key=UnitOf(id);if(value.LengthSquared<1e-18)offsets.Remove(key);else offsets[key]=value;UpdatePose(Phase);NotifyPlacement();return true;}
  static bool Finite(double v){return !double.IsNaN(v)&&!double.IsInfinity(v);}
  void NotifyPlacement(){if(PlacementChanged!=null)PlacementChanged();}
  public void ResetPlacements(){movingPart=null;offsets.Clear();UpdatePose(Phase);NotifyPlacement();}
  public void SetMoveMode(bool enabled){if(enabled)FinishPresentation();MoveParts=enabled;if(!enabled)EndPartDrag(false);help.Text=enabled?"ЛКМ по детали — переместить · пустое место — камера · Shift+ЛКМ / СКМ — сдвиг камеры · Esc — отменить сдвиг":"ЛКМ — вращение · СКМ / Shift+ЛКМ — сдвиг · колесо — масштаб · F — вписать";}
  internal bool BeginPartDrag(string id,Point point){if(!Ready||id==null||!Nodes.Any(n=>n.Part.Id==id&&Visible(n)))return false;FinishPresentation();movingPart=id;dragOffset=Offset(id);dragPoint=point;return true;}
  internal Vector3D DragDelta(Point from,Point to){double scale=Camera.Width/Math.Max(1,Root.ActualWidth),dx=to.X-from.X,dy=to.Y-from.Y;if(MoveAxis<0)return Camera.Right*(dx*scale)-Camera.Up*(dy*scale);var axis=MoveAxis==0?new Vector3D(1,0,0):MoveAxis==1?new Vector3D(0,1,0):new Vector3D(0,0,1);double a=Vector3D.DotProduct(axis,Camera.Right),b=Vector3D.DotProduct(axis,Camera.Up),denom=a*a+b*b;if(denom<.01)return new Vector3D();return axis*((dx*a-dy*b)*scale/denom);}
  internal void DragPart(Point point){if(movingPart!=null)SetOffset(movingPart,dragOffset+DragDelta(dragPoint,point));}
  internal void EndPartDrag(bool cancel){string id=movingPart;movingPart=null;if(cancel&&id!=null)SetOffset(id,dragOffset);else if(id!=null&&PlacementCommitted!=null){var delta=Offset(id)-dragOffset;if(delta.LengthSquared>1e-12)PlacementCommitted(id,delta);}}
 }
}
