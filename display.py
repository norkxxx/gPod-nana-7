# Blender 4.3. Orthographic assembly for the inventory player.
# blender -b -t 6 -P Art/display.py
# The physical face and localized Home engravings share one coordinate system.
import bpy as b, os, math
from math import sin,cos,pi
b.ops.wm.read_factory_settings(use_empty=True)
s=b.context.scene
s.render.engine='CYCLES'
s.render.film_transparent=True
s.cycles.samples=10
s.cycles.max_bounces=0
s.cycles.use_denoising=False
s.cycles.use_adaptive_sampling=False
s.render.image_settings.file_format='PNG'
s.render.image_settings.color_mode='RGBA'
s.view_settings.view_transform='Standard'
s.render.dither_intensity=0
s.render.resolution_percentage=100
s.render.image_settings.compression=75
s.cycles.pixel_filter_type='BLACKMAN_HARRIS'
s.cycles.filter_width=1.35
root=os.path.abspath(os.environ.get("GPOD_OUT","Assets"))
os.makedirs(root,exist_ok=True)
b.ops.object.camera_add(location=(0,0,3500))
cam=s.camera=b.context.object
cam.data.type="ORTHO"
cam.data.clip_end=5000
def render(name,size,span):
    cam.data.ortho_scale=span
    s.render.resolution_x,s.render.resolution_y=size
    s.render.filepath=os.path.join(root,name+'.png')
    b.ops.render.render(write_still=True)

def color(code):
    return (*(pow(((int(code[i:i+2],16)/255)+.055)/1.055,2.4) for i in [0,2,4]),1)
def surface(name,base=None,pattern=None):
    m=b.data.materials.new(name)
    m.use_nodes=True
    nodes=m.node_tree.nodes; new=nodes.new; link=m.node_tree.links.new
    nodes.clear()
    out=new('ShaderNodeOutputMaterial')
    shader=new('ShaderNodeEmission')
    link(shader.outputs[0],out.inputs[0])
    if pattern:
        tex=new('ShaderNodeTexCoord')
        if pattern=='Fascia':
            img=new('ShaderNodeTexImage')
            img.image=b.data.images.load(os.path.abspath("Art/fascia-material.png"),check_existing=True)
            img.interpolation='Cubic'
            img.extension='EXTEND'
            link(tex.outputs['Window'],img.inputs[0])
            link(img.outputs['Color'],shader.inputs['Color'])
        else:
            sep=new('ShaderNodeSeparateXYZ')
            link(tex.outputs['Generated'],sep.inputs[0])
            ramp=new('ShaderNodeValToRGB')
            r=ramp.color_ramp
            r.elements.remove(r.elements[1])
            r.elements[0].color=color(pattern[0][1])
            for v,c in pattern[1:]: r.elements.new(v).color=color(c)
            link(sep.outputs[1 if name!='Power' else 0],ramp.inputs[0])
            link(ramp.outputs[0],shader.inputs[0])
    else: shader.inputs[0].default_value=color(base)
    return m

def plate(name,x,y,w,h,r,z,m,depth=1,bevel=.12):
    pts=[]
    for i,(sx,sy) in enumerate([(1,1),(-1,1),(-1,-1),(1,-1)]):
        for j in range(49):
            a=(i+j/48)*pi/2
            pts.append((sx*(w/2-r)+r*cos(a),sy*(h/2-r)+r*sin(a)))
    n=len(pts)
    v=[(u,t,d) for d in (-depth,0) for u,t in pts]
    f=[(j,(j+1)%n,n+(j+1)%n,n+j) for j in range(n)]
    f.extend([tuple(reversed(range(n))),tuple(range(n,n*2))])
    data=b.data.meshes.new(name)
    data.from_pydata(v,[],f)
    data.materials.append(m)
    obj=b.data.objects.new(name,data)
    s.collection.objects.link(obj)
    obj.location=(x-443.5,887-y,z)
    if bevel:
        mod=obj.modifiers.new('Precision cut','BEVEL')
        mod.width=bevel;mod.segments=3
    return obj

titanium=[(0,'203337'),(.025,'b2d1d6'),(.052,'fcffff'),(.14,'c6d1d8'),(.48,'8395a0'),(.61,'ecf8ff'),(.72,'ffffff'),(.92,'bbcfd7'),(.975,'eaf8ff'),(1,'26495a')]
anodized=[(0,'004659'),(.025,'39dbe7'),(.07,'069eb3'),(.27,'007a90'),(.54,'00cbd6'),(.65,'61eef5'),(.83,'00879e'),(.951,'00d4dd'),(.98,'26f7ff'),(1,'008999')]
edge=surface('Precision blue',pattern=anodized)
key=surface('Steel',pattern=titanium)
sleep=surface('Power',pattern=titanium)
seal=surface('O-ring','0b232f')
front=surface('Printed under glass',pattern='Fascia')
# Controls behind the faceplate. All edges follow geometry, independent of bitmap alpha.
for y,h in [(476,162),(637,123),(791,153)]:
    plate('Underlay',19,y,26,h,12,-2,seal,3)
    plate('Volume',18,y,22,h-5,10,0,key,2)
    plate('Polished edge',9.4,y,2,h-18,.9,1,edge)
plate('Gasket',668.5,36,202,26,12,-2,seal)
plate('Sleep',668.5,36,197,22,10,0,sleep,2)
plate('Case',443.5,875.5,854,1681,138,3,edge,16,2)
plate('Cut',443.5,875.5,845,1672,135,4,key,1)
plate('Faceplate',443.5,875.5,839,1667,133,6,front,2)
# Inlaid hairlines on brushed metal. Placed individually to avoid screen content.
bright=surface('Polish','f2faff')
dark=surface('Etch','8899a6')
for x,y,l,a in [(53,583,9,65),(32,1039,4,43),(751,63,8,-14),(594,63,7,10),(71,1689,4,24),(851,794,4,-43),(850,796,2,-44),(846,1214,2,58),(400,1688,9,22),(408,1691,3,24)]:
    for d,material in [(0,dark),(.47,bright)]:
        o=plate('Hairline',x,y+d,l,.46,.18,7,material,.05,0)
        o.rotation_euler.z=math.radians(a)
size=int(os.getenv("GPOD_FACE_HEIGHT","4096"))
render('face',(size//2,size),1774)
for o in tuple(s.objects):
    if o!=cam:o.hide_render=True
# Laser-filled characters, centered one by one on the metal crescent of the key.
font=b.data.fonts.load(os.environ.get('GPOD_FONT','/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf'))
rim=surface('Bright cut','ffffff')
enamel=surface('Blue-black enamel','194355')
dot=surface('Turquoise inlay','008894')
for lang,word,step in [('ru','ЗАКРЫТЬ',.403),('en','CLOSE',.469)]:
    for idx,letter in enumerate(word):
        a=(idx-(len(word)-1)/2)*step
        for z,offset,material in [(1,1.7,rim),(3,0,enamel)]:
            b.ops.object.text_add(location=(82*sin(a),82*cos(a)-offset,z),rotation=(0,0,-a))
            obj=b.context.object
            f=obj.data; f.body=letter; f.font=font; f.align_x='CENTER'; f.align_y='CENTER'
            f.size=42 if lang=='ru' else 45
            f.resolution_u=16; f.extrude=.15; f.bevel_depth=.28
            f.materials.append(material)
    for sign in (-1,1):
        a=sign*((len(word)-1)*step/2+.343)
        plate('Index',443.5+82*sin(a),887-82*cos(a),8.6,8.6,4.29,1,dot)
    render('home-'+lang,(576,576),1774*90/640)
    for o in tuple(s.objects):
        if o!=cam:o.hide_render=True
