import sys, math, json, struct, os, re
from pathlib import Path
sys.path.insert(0,str(Path(__file__).parent/'slice_lib'))
import numpy as np
import shapely as sh
from shapely.geometry import Polygon, LineString, MultiLineString, box
from shapely.affinity import rotate,translate,scale

EMPTY=Polygon()
def clean(g):
    if g.is_empty: return EMPTY
    return sh.set_precision(g if g.is_valid else g.buffer(0),.001)

def load_stl(path):
    data=Path(path).read_bytes()
    if len(data)<84 or len(data)>120000000: raise ValueError('Размер STL вне диапазона.')
    n=struct.unpack_from('<I',data,80)[0]
    if 84+50*n==len(data):
        raw=np.ndarray((n,3,3),dtype='<f4',buffer=data,offset=96,strides=(50,12,4)).astype(float)
    else:
        raw=np.array([list(map(float,line.split()[1:4])) for line in data.decode('ascii').splitlines() if line.strip().startswith('vertex ')]).reshape(-1,3,3)
    if not len(raw) or not np.isfinite(raw).all() or np.abs(raw).max()>1e6: raise ValueError('Некорректный STL.')
    return raw

def svg_shape(path):
    from svgelements import SVG, Shape, Path as Curve
    import io
    text=Path(path).read_text(encoding='utf-8-sig')
    if len(text)>1500000 or re.search(r'<!DOCTYPE|<!ENTITY|href\s*=|<image|<script|<use\b',text,re.I):
        raise ValueError('Поддерживаются автономные SVG без ссылок и скриптов.')
    svg=SVG.parse(io.StringIO(text))
    faces=[]
    for obj in svg.elements():
        if not isinstance(obj,Shape):continue
        for sub in Curve(obj).as_subpaths():
            c=Curve(sub)
            if not c.length():continue
            n=min(4096,max(50,int(c.length()*3)))
            pts=[(p.x,-p.y) for p in (c.point(i/n) for i in range(n+1))]
            if math.dist(pts[0],pts[-1])<.001:faces.append(LineString(pts+[pts[0]]))
    if not faces:raise ValueError('В SVG нет замкнутых контуров.')
    return sh.build_area(sh.union_all(faces))

def object_data(item):
    if item['Type']=='mesh':
        a=load_stl(item['File'])
        a-=a.reshape(-1,3).mean(axis=0)
        for axis,angle in enumerate((item['RX'],item['RY'],item['RZ'])):
            c,s=math.cos(math.radians(angle)),math.sin(math.radians(angle))
            i,j=(axis+1)%3,(axis+2)%3
            a[:,:,[i,j]]=a[:,:,[i,j]]@np.array([[c,s],[-s,c]])
        a*=item['Scale']/100
        lo=a.min(axis=(0,1));hi=a.max(axis=(0,1))
        a-=np.array([(lo[0]+hi[0])/2-item['X'],(lo[1]+hi[1])/2-item['Y'],lo[2]])
        size=hi-lo
        low,high=a[:,:,2].min(1),a[:,:,2].max(1)
        def section(z):
            t=a[(low<=z)&(high>z)]
            if not len(t):return EMPTY
            u=np.roll(t,-1,axis=1)
            mask=(t[:,:,2]<=z)!=(u[:,:,2]<=z)
            b,e=t[mask],u[mask]
            points=b[:,:2]+(e[:,:2]-b[:,:2])*((z-b[:,2])/(e[:,2]-b[:,2]))[:,None]
            segs=points.round(5).reshape(-1,2,2)
            segs=segs[np.any(segs[:,0]!=segs[:,1],axis=1)]
            if not len(segs):return EMPTY
            lines=sh.linestrings(segs)
            g=sh.build_area(sh.multilinestrings(lines))
            if g.is_empty:raise ValueError('Незамкнутый срез STL на высоте %.3f мм.'%z)
            return clean(g.simplify(.003))
        height=size[2]
    else:
        if item['Type']=='svg':g=svg_shape(item['File'])
        elif item['Type']=='text':g=sh.build_area(MultiLineString(item['Paths']))
        else:g=box(0,0,item['W'],item['H'])
        if g.is_empty:raise ValueError('Пустой контур.')
        x,y,u,v=g.bounds
        g=translate(g,-(x+u)/2,-(y+v)/2)
        g=scale(g,item['W']/(u-x),item['H']/(v-y),origin=(0,0))
        g=clean(translate(rotate(g,item['RZ'],origin=(0,0)),item['X'],item['Y']))
        height=item['Depth']
        def section(z):return g
    bottom=item['CutLow']
    top=min(height,item['CutHigh'] or height)
    if top<=bottom:raise ValueError('Плоскость разреза вне детали.')
    return item,top-bottom+item['Z'],lambda z:section(z-item['Z']+bottom) if item['Z']<=z<top-bottom+item['Z'] else EMPTY

def parts(g):
    if g.is_empty:return
    if g.geom_type in ('Polygon','LineString','LinearRing'):yield g
    elif hasattr(g,'geoms'):
        for v in g.geoms:yield from parts(v)

def lines(g,step,axis):
    if g.is_empty:return
    a,b,c,d=g.bounds
    if axis:
        segs=[[(x,b-1),(x,d+1)] for x in np.arange(a+step/2,c,step)]
    else:
        segs=[[(a-1,y),(c+1,y)] for y in np.arange(b+step/2,d,step)]
    if not segs:return
    for i,l in enumerate(parts(g.intersection(MultiLineString(segs)))):
        if l.length>.08 and l.geom_type=='LineString':yield list(l.coords)[::(-1 if i%2 else 1)]

def emit(cfg):
    items=[object_data(p) for p in cfg['Items']]
    if not items:raise ValueError('Пустая пластина.')
    height=max(m[1] for m in items)
    if height>256.0001 or height<.07:raise ValueError('Высота детали вне диапазона 0,07–256 мм.')
    width=.42
    bed=box(2,2,254,254).difference(box(0,0,19,29))
    layers=[];z=0
    while z<height-.0001:
        dh=.2 if not layers else cfg['Height']
        if layers and cfg['Variable'] and cfg['From']<=z<cfg['To']:dh=cfg['Fine']
        if height-z<dh+.045:dh=height-z
        mid=z+.5*dh+.00000037;z+=dh
        model=EMPTY;extra=EMPTY;block=EMPTY;colour=EMPTY
        for item,top,fn in items:
            g=fn(mid)
            op=item['Mode']
            if g.is_empty and op!=2:continue
            if op==1:model=model.difference(g)
            elif op==2:model=model.intersection(g)
            elif op==3:block=block.union(g)
            elif op==4:extra=extra.union(g)
            elif op==5:colour=colour.union(g)
            else:
                if op==0 and not model.is_empty and model.intersection(g).area>.002:raise ValueError('Детали пересекаются. Разместите их отдельно либо выберите объединение.')
                model=model.union(g)
        model=clean(model)
        if not model.is_empty and not bed.covers(model):raise ValueError('Контур вне пластины или в зоне исключения.')
        layers.append(dict(z=z,h=dh,g=model,block=block,extra=extra,colour=colour,sup=EMPTY))
    while layers and layers[-1]['g'].is_empty:layers.pop()
    if not layers or layers[0]['g'].is_empty:raise ValueError('Нет контакта с пластиной. Опустите модель на стол.')
    need=EMPTY;pending=EMPTY
    for i in reversed(range(len(layers))):
        rec=layers[i];g=rec['g'];prev=layers[i-1]['g'] if i else g
        over=clean(g.difference(prev.buffer(rec['h']+.025))).buffer(0)
        rec['over']=over
        if cfg['Supports']:
            need=clean(need.union(rec['extra']).difference(g.buffer(.32)).difference(rec['block']).intersection(bed))
            rec['sup']=need
            need=clean(need.union(pending));pending=over
    output=open('plate_1.gcode','w',encoding='ascii',newline='\n')
    write=lambda v:output.write(v+'\n')
    write('; GearLab offline toolpaths 7.7.0 | NOT machine-ready | no start/end or thermal sequence')
    write('; total layer number: '+str(len(layers)))
    write('; layer_height = %.3f'%cfg['Height'])
    write('; filament_type = PETG')
    write('; nozzle_diameter = 0.4')
    write('G21\nG90\nM83')
    total=seconds=0;last=None;kind=None;risks=0
    for i,rec in enumerate(layers):
        z,h,g=rec['z'],rec['h'],rec['g']
        write('; CHANGE_LAYER\n; Z_HEIGHT: %.5f\n; LINE_WIDTH: 0.42'%z)
        write('G0 Z%.4f F600'%z)
        def path(coords,feature,speed):
            nonlocal last,kind,total,seconds
            if len(coords)<2:return
            if feature!=kind:write('; FEATURE: '+feature);kind=feature
            x,y=coords[0]
            if last is not None:seconds+=math.dist(last,(x,y))/100
            write('G0 X%.4f Y%.4f F6000'%(x,y));last=(x,y)
            for pt in coords[1:]:
                length=math.dist(last,pt)
                if length<.0001:continue
                amount=length*h*(width-h*(1-math.pi/4))/(math.pi*.875**2)
                total+=amount;seconds+=length/speed
                write('G1 X%.4f Y%.4f E%.6f F%d'%(pt[0],pt[1],amount,60*speed))
                last=pt
        for pts in lines(rec['sup'],1.4,i%2):path(pts,'Support',26)
        unsupported=rec['over']
        if i>1 and cfg['Supports']:unsupported=unsupported.difference(layers[i-2]['sup'].buffer(.5))
        if unsupported.area>.2:risks+=1
        for wall in range(cfg['Walls']):
            region=g.buffer(-width*(wall+.5),quad_segs=3)
            for poly in parts(region):
                if poly.geom_type!='Polygon':continue
                for ring in [poly.exterior,*poly.interiors]:
                    pts=list(ring.coords)[:-1]
                    if len(pts)<3:continue
                    side=cfg['Seam']
                    k=min(range(len(pts)),key=lambda n: (pts[n][1] if side==1 else -pts[n][1]) if side<2 else pts[n][0] if side==2 else -pts[n][0])
                    pts=pts[k:]+pts[:k]+[pts[k]]
                    feature='Outer wall' if not wall else 'Inner wall'
                    if not unsupported.is_empty and ring.intersects(unsupported):feature='Floating wall'
                    elif not rec['over'].is_empty and ring.intersects(rec['over']):feature='Overhang wall'
                    paint=not rec['colour'].is_empty and ring.intersects(rec['colour'])
                    if paint:write('; PAINT: on')
                    path(pts,feature,18 if not i or 'wall' not in feature.lower() else 32)
                    if paint:write('; PAINT: off')
        core=g.buffer(-width*cfg['Walls']+.04,quad_segs=3)
        if g.area>0 and g.buffer(-width*.5).is_empty:raise ValueError('На слое %d стенки тоньше дорожки.'%(i+1))
        sparse=core
        for offset in (-3,-2,-1,1,2,3):
            if i+offset<0 or i+offset>=len(layers):sparse=EMPTY;break
            sparse=sparse.intersection(layers[i+offset]['g'])
        skin=core.difference(sparse)
        for pts in lines(skin,width,i%2):
            path(pts,'Bridge' if not unsupported.is_empty and unsupported.intersects(LineString(pts)) else 'Surface',20 if not i else 32)
        if cfg['Infill']:
            for pts in lines(sparse,width*100/cfg['Infill'],i%2):path(pts,'Sparse infill',42)
    if total<=0:raise ValueError('Пустая траектория.')
    write('; total estimated time: ~%d min'%max(1,round(seconds/60)))
    write('; total filament weight [g]: %.2f'%(total*math.pi*.875**2*.00127))
    write('; GearLab end')
    output.close()
    return {'layers':len(layers),'risk':risks}
if __name__=='__main__':
    try:
        result=emit(json.loads(Path('plate.json').read_text('utf-8-sig')))
    except Exception as exc:
        result={'error':str(exc)}
    Path('result760.json').write_text(json.dumps(result,ensure_ascii=False),encoding='utf-8')
    sys.exit(1 if 'error' in result else 0)

