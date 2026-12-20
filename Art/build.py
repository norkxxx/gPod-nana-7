# Blender 4.3 / Linux. From gPod/: blender -b -t 5 -P Art/build.py
# Millimetres in scene coordinates. The exported runtime mesh and glTF use metres.
import bpy as b, math, mathutils as mu, os, struct, random
from math import sin,cos,pi
out=os.path.abspath('Assets')
b.ops.wm.read_factory_settings(use_empty=True)
S=b.context.scene; S.render.engine='CYCLES'; S.cycles.samples=48
S.cycles.use_denoising=False; S.cycles.max_bounces=4
S.render.image_settings.file_format='PNG'; S.render.image_settings.color_mode='RGBA'
S.render.film_transparent=True; S.view_settings.view_transform='AgX'
S.view_settings.look='AgX - Medium High Contrast'
S.world=b.data.worlds.new("Softbox"); S.world.use_nodes=True
S.world.node_tree.nodes.get('Background').inputs[0].default_value=(.48,.55,.68,1)
S.world.node_tree.nodes.get('Background').inputs[1].default_value=.60
mats={}
def mat(name,c,m=0,r=.36,glow=0):
    v=b.data.materials.new(name); v.use_nodes=True
    rgb=tuple((int(c[i:i+2],16)/255)**2.2 for i in [0,2,4])
    bs=v.node_tree.nodes.get("Principled BSDF")
    bs.inputs['Base Color'].default_value=(*rgb,1)
    bs.inputs['Roughness'].default_value=r;bs.inputs['Metallic'].default_value=m
    if glow:
        bs.inputs['Emission Color'].default_value=(*rgb,1);bs.inputs['Emission Strength'].default_value=glow
    v.diffuse_color=(*rgb,1);mats[v]=(bytes.fromhex(c),m,r,glow)
    return v
teal=mat("Arctic petrol","198499",.68,.29);rim=mat("Diamond cut","7cd1d9",.83,.21)
edge=mat("Seam","0a2635",.48,.3);steel=mat("Steel","adcad0",.82,.17)
snow=mat("Porcelain","ecf1f0",.12,.24); ink=mat("Ink","174758",.32,.37)
glass=mat("Black glass","0e1b25",.15,.16);lcd=mat("LCD","112d3b",.1,.42,.18)
aqua=mat("Seafoam","43e2c9",.1,.32,.6);gold=mat("Sunset","ff9942",.02,.37,.87)
key=mat("Key","c8d8dc",.25,.25);white=mat("Type","f1fffe",.1,.32,.42)
boot=[];parts=[]
def add(obj,name,pos,v,rot=(0,0,0),screen=False):
    obj.name=name;obj.location=pos;obj.rotation_euler=rot;obj.data.materials.append(v)
    parts.append(obj)
    if screen:boot.append(obj)
    return obj
def solid(name,verts,faces,pos,v,rot=(0,0,0),screen=False):
    mesh=b.data.meshes.new(name);mesh.from_pydata(verts,[],faces);mesh.update()
    obj=b.data.objects.new(name,mesh); S.collection.objects.link(obj)
    return add(obj,name,pos,v,rot,screen)
def panel(name,pos,whd,rad,v,bevel=0,rot=(0,0,0),n=8,screen=False):
    w,h,d=whd;rad=min(rad,w*.4999,h*.4999)
    bevel=min(bevel,d*.49,rad*.94)
    rings=[(0,-d/2),(0,d/2)]
    if bevel:
        rings=[(bevel*(1-cos(a)),sgn*(d/2-bevel+bevel*sin(a))) for sgn in [-1,1] for a in ((pi/2,pi/4,0) if sgn==-1 else (0,pi/4,pi/2))]
    verts=[];faces=[];k=4*(n+1)
    for offset,z in rings:
        for i,(sx,sy) in enumerate([(1,1),(-1,1),(-1,-1),(1,-1)]):
            for j in range(n+1):
                a=(i+j/n)*pi/2
                verts.append((sx*(w/2-rad)+(rad-offset)*cos(a),sy*(h/2-rad)+(rad-offset)*sin(a),z))
    for j in range(len(rings)-1):
        for i in range(k):
            a=j*k+i;c=j*k+(i+1)%k
            faces.append((a,c,c+k,a+k))
    faces+=[tuple(reversed(range(k))),tuple(range(len(verts)-k,len(verts)))]
    ob=solid(name,verts,faces,pos,v,rot,screen)
    for f in ob.data.polygons[:-2]:f.use_smooth=bool(bevel)
    return ob
def disc(name,pos,r,d,v,bevel=.02,rot=(0,0,0),screen=False):
    return panel(name,pos,(2*r,2*r,d),r,v,bevel,rot,12,screen)
def face(name,x,y,w,h,rad,v,z=2.80):
    return panel(name,(x,y,z),(w,h,.026),rad,v,n=3,screen=True)
fonts=[b.data.fonts.load('/usr/share/fonts/truetype/dejavu/DejaVuSans'+s+'.ttf') for s in ('','-Bold')]
def txt(s,y,size,z,v=white,x=0,bold=True,back=False):
    b.ops.object.text_add();o=b.context.object;o.data.body=s;o.data.align_x='CENTER';o.data.align_y='CENTER'
    o.data.size=size;o.data.font=fonts[int(bold)];o.data.resolution_u=3
    add(o,s,(x,y,z),v,(0,pi if back else 0,0),not back)
    b.ops.object.convert(target='MESH')
# 3D shell, controls and ports
panel('Machined body',(0,0,-.28),(39.6,76.5,4.92),5.65,teal,1.28,n=12)
panel('Chamfer',(0,0,1.97),(38.85,75.8,.60),5.1,rim,.24,n=10)
panel('Seal',(0,0,2.24),(37.98,74.9,.26),4.8,edge,.10)
panel('Glass fascia',(0,0,2.39),(37.72,74.62,.49),4.68,snow,.21,n=12)
panel('Flush bezel',(0,4.47,2.637),(31.64,55.55,.085),1.01,glass,.037)
panel('Display',(0,4.47,2.69),(30.42,54.44,.05),.48,lcd,.017,screen=True)
for r,z,v in [(5.47,2.626,ink),(5.32,2.673,steel),(4.97,2.71,key),(4.77,2.746,snow),(2.21,2.777,teal),(1.88,2.803,snow)]:
    disc("Home",(0,-30.04,z),r,.065,v)
for y,h in [(18,7.8),(10.7,5.4),(3.4,7.8)]:
    for x,w,v in [(-19.72,2.5,edge),(-19.96,2.08,rim)]:
        panel('Rocker',(x,y,-.4),(w,h,.54),.93,v,.20,(0,-pi/2,0),5)
panel('Sleep',(9.7,38.32,-.4),(9.7,2.2,.72),1.05,rim,.22,(-pi/2,0,0),6)
port=(pi/2,0,0)
for y,r,v in [(-38.24,2.15,steel),(-38.33,1.79,glass)]:
    disc('Audio jack',(-12.2,y,-.30),r,.15,v,.05,port)
for y,w,h,v in [(-38.21,9.3,2.56,steel),(-38.32,8.7,2.12,glass),(-38.4,6.6,.47,ink)]:
    panel('Data port',(1.2,y,-.35),(w,h,.17),1,v,.055,port,5)
for i in range(5):disc('Grille',(9+i*1.35,-38.24,-.34),.39,.06,edge,0,port)
panel('Radio window',(0,31.9,-2.723),(32.4,7.9,.19),3.7,edge,.075)
txt('gPod',3.7,9.6,-2.766,ink,back=True)
txt('n a n a   7',-2.2,3.8,-2.767,ink,back=True)
txt('16 GB    /    GP–07',-27.8,2.6,-2.769,ink,back=True)
for i in range(7):
    h=[2,5,8,4,6,3,1.5][i]
    panel('Wave emblem',((i-3)*1.41,15.2,-2.76),(.94,h,.05),.47,ink,n=4)
# Original idle screen for inspect and world mesh
txt('gPod',27.7,3.45,2.81,x=-9.56)
txt('07',27.7,3.4,2.81,gold,x=11.15)
random.seed(95)
for i in range(25):
    h=(.46+.54*abs(sin(i*.49)))*(4+13*sin((i+.5)*pi/25)**1.1)*random.uniform(.58,1)
    face('Wave',(i-12)*.97,13.55,.63,h,.3,aqua if i<16 else gold)
txt('nana 7',1.73,6,2.83)
face('Time',0,-3.12,23,.32,.14,ink)
face('Elapsed',-5.0,-3.12,13,.4,.19,aqua,2.84)
disc('Play',(0,-12.5,2.81),4.65,.05,gold,screen=True)
def triangle(x,y,r,sign,v):
    solid("Play icon",[(x+sign*dx*r,y+dy*r,2.87) for dx,dy in [(-.55,-.84),(.96,0),(-.55,.84)]],[(0,1,2) if sign==1 else (0,2,1)],(0,0,0),v,screen=True)
triangle(0,-12.5,2.36,1,glass)
for sign in [1,-1]:
    triangle(sign*9,-12.5,1.57,sign,white)
    face('Skip',sign*10.65,-12.5,.49,2.75,.15,white)
b.context.view_layer.update()
for o in parts:o.select_set(True)
b.ops.object.select_all(action='DESELECT')
for o in parts:o.select_set(True)
# Runtime binary: material table, interleaved position/normal, per-material triangles.
def export():
    vtx=[]; buf={m:[] for m in mats}; lookup={}
    for o in parts:
        d=o.data;d.calc_loop_triangles(); M=o.matrix_world
        for tri in d.loop_triangles:
            for li in reversed(tri.loops):
                p=M@d.vertices[d.loops[li].vertex_index].co;n=M.to_3x3()@d.corner_normals[li].vector
                a=(p.x*.001,p.y*.001,-p.z*.001,n.x,n.y,-n.z)
                if a not in lookup:lookup[a]=len(vtx);vtx.append(a)
                buf[d.materials[0]].append(lookup[a])
    with open(out+'/nana7.mesh','wb') as f:
        f.write(b'GP07'+struct.pack('<ii',len(vtx),len(mats)))
        for v in vtx:f.write(struct.pack('<6f',*v))
        for m,(c,metal,rough,glow) in mats.items():
            idx=buf[m];f.write(c+struct.pack('<fffi',metal,rough,glow,len(idx))+struct.pack('<%di'%len(idx),*idx))
    print("Runtime mesh",len(vtx),sum(map(len,buf.values()))//3)
export()
S.unit_settings.system='METRIC';S.unit_settings.scale_length=.001
b.ops.wm.save_as_mainfile(filepath=os.path.abspath('Art/gPod-nana-7.blend'),compress=True)
for o in parts:o.scale*=.001;o.location*=.001
b.context.view_layer.update()
b.ops.export_scene.gltf(filepath=os.path.abspath('Art/gPod-nana-7.glb'),export_format='GLB',use_selection=True)
for o in parts:o.scale*=1000;o.location*=1000
def aim(o,p):o.rotation_euler=(mu.Vector(p)-o.location).to_track_quat('-Z','Y').to_euler()
def lamp(p,energy,size,color):
    b.ops.object.light_add(type='AREA',location=p);a=b.context.object;a.data.energy=energy;a.data.shape='DISK';a.data.size=size;a.data.color=color;aim(a,(0,0,0))
lamp((-70,55,120),195000,105,(1,.91,.80)); lamp((69,29,53),82000,57,(.58,.85,1));lamp((-60,-70,-25),132000,85,(.6,.86,1))
lamp((28,27,-92),133000,88,(1,.96,.85))
b.ops.object.camera_add(location=(0,0,200));cam=S.camera=b.context.object;cam.data.type='ORTHO';cam.data.clip_end=1600
def render(name,w,h,scale,pos):
    cam.location=pos;aim(cam,(0,0,0));cam.data.ortho_scale=scale;S.render.resolution_x=w;S.render.resolution_y=h;S.render.resolution_percentage=100
    S.render.filepath=out+'/'+name+'.png'; b.ops.render.render(write_still=True)
for o in boot:o.hide_render=True
render('face',504,960,80,(0,0,200))
for o in boot:o.hide_render=False
render('icon',256,256,86,(-54,-52,180))
a=b.data.objects.new('Front',None);b.context.collection.objects.link(a)
z=b.data.objects.new('Reverse',None);b.context.collection.objects.link(z)
for o in parts:
    o.parent=a;v=o.copy();b.context.collection.objects.link(v);v.parent=z
a.location=(-25,0,12);a.rotation_euler=(.12,.34,-.16)
z.location=(25,0,7);z.rotation_euler=(.12,pi-.39,.14)
S.render.film_transparent=False
floor=mat("Midnight","182630",.06,.53)
panel('Backdrop',(0,0,-14),(420,300,1),2,floor)
S.cycles.samples=144
render('preview',1350,1080,133,(0,-24,225))
