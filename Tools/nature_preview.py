"""Nature visual test with legacy NPC routes and a small reference animal animation; not Godot gameplay.
Usage: python nature_preview.py PATH_TO_V02 OUTPUT_DIR
"""
import sys,math,random,re
from pathlib import Path
from PIL import Image,ImageDraw,ImageFont,ImageChops
import numpy as np
import subprocess
sys.path.insert(0,sys.argv[1]);from world import World,W,H
OUT=Path(sys.argv[2]);OUT.mkdir(parents=True,exist_ok=True)
root=Path(__file__).resolve().parents[1]/'assets'/'art'
ground=Image.open(root/'ground.png');props=Image.open(root/'props.png');people=Image.open(root/'people.png')
assert ground.size==(256,128) and props.size==(896,288) and people.size==(192,144)
G=[[ground.crop((i*32,s*32,(i+1)*32,(s+1)*32)) for i in range(8)] for s in range(4)]
foliage=Image.open(root/"foliage.png");F=[[foliage.crop((i*64,s*72,(i+1)*64,(s+1)*72)) for i in range(3)] for s in range(4)]
wardrobe=Image.open(root/"people_weather.png");WCl=[[[wardrobe.crop((i*16,j*24+k*144,(i+1)*16,(j+1)*24+k*144)) for i in range(12)] for j in range(6)] for k in range(2)]
Glow=Image.open(root/"glow.png").getchannel("A")
P=[[props.crop((i*64,s*72,(i+1)*64,(s+1)*72)) for i in range(14)] for s in range(4)]
N=[[people.crop((i*16,j*24,(i+1)*16,(j+1)*24)) for i in range(12)] for j in range(6)]
for row in P+N:
    assert all(p.getbbox() is not None for p in row)

def hash32(x,y,s):
    n=(x*73856093^y*19349663^s*83492791)&0xffffffff;n^=n>>16;n=n*0x7feb352d&0xffffffff;n^=n>>15;n=n*0x846ca68b&0xffffffff;return n^(n>>16)
def center(x,y):return x*32+16,y*32+16

def scenery(w,s):
    im=Image.new('RGBA',(W*32,H*32));d=ImageDraw.Draw(im);items=[];occupied={(b.x,b.y) for v in w.villages for b in v.buildings};edges=set();nodes=set()
    for y,row in enumerate(w.tiles):
        for x,t in enumerate(row):
            h=hash32(x,y,24017);i={'water':6,'bridge':7,'sand':5,'forest':4}.get(t,h%4);im.paste(G[s][i],(x*32,y*32));
            if t=='water':
                if x>0 and row[x-1] in ('sand','grass'):d.rectangle((x*32,y*32,x*32+1,y*32+31),fill='#95b9a2')
                if x<W-1 and row[x+1] in ('sand','grass'):d.rectangle((x*32+30,y*32,x*32+31,y*32+31),fill='#95b9a2')
            if (x,y) in occupied:continue
            n=h%3 if t=='forest' else 3 if t=='rock' else 12 if t=='grass' and h%19==0 else -1
            if n>=0:
                cx,cy=center(x,y);cx+=h%15-7;cy+=(h>>5)%13-6;scale=.65+(h%5)*.10 if t=='rock' else .82+(h%5)*.07 if t=='forest' else 1; spr=(F[s][n] if t=="forest" and (h>>8)%5<2 else P[s][n]).resize((round(64*scale),round(72*scale)),Image.Resampling.NEAREST);items.append((cy,cx,spr,round(32*scale),round(62*scale)))
    for v in w.villages:
        for b in v.buildings:
            cx,cy=center(b.x,b.y);idx={'hall':7,'house':4+(v.id+b.x+b.y)%3,'workshop':8,'farm':9,'market':10,'garden':11}.get(b.kind,11);items.append((cy,cx,P[s][idx],32,62))
            for dx,dy,kind in detail_plan(b):items.append((cy+dy,cx+dx,DETAILS[s][kind],16,34))
    return im,items

# Palette constants and interpolation from Core/Climate.cs. Conditions are staged.
DAWN=[(.98,.85,.83),(1,.77,.81),(1,.78,.59),(.80,.86,1)]
DAY=[(.99,1,.94),(1,.99,.91),(1,.96,.82),(.94,.98,1)]
DUSK=[(1,.78,.78),(1,.61,.75),(1,.70,.41),(.76,.68,.96)]
NIGHT=[(.36,.46,.66),(.37,.42,.63),(.37,.42,.55),(.37,.48,.72)]
RISE=[6,4.8,7,8];SET=[19,21,17.5,16]
def mix(a,b,t):return tuple(x+(y-x)*t for x,y in zip(a,b))
def smooth(t):t=max(0,min(1,t));return t*t*(3-2*t)
def light(s,h,w):
    r,z=RISE[s],SET[s];daylight=smooth((h-r+1.4)/3)*(1-smooth((h-z+1.4)/3))
    c=mix(NIGHT[s],DAWN[s],smooth((h-r+1.5)/1.5)) if h<r else mix(DAWN[s],DAY[s],smooth((h-r)/2)) if h<r+2 else DAY[s] if h<z-2 else mix(DAY[s],DUSK[s],smooth((h-z+2)/2)) if h<z else mix(DUSK[s],NIGHT[s],smooth((h-z)/1.8))
    cloud={'clear':0,'fog':.36,'rain':.40,'snow':.24}[w]
    return mix(c,(.65,.73,.82),cloud*daylight),max(0,min(1,1-daylight+cloud*.28))
def glow_layer(im,xy,size,color,strength):
    if strength<=0:return
    a=Glow.resize(size,Image.Resampling.BILINEAR).point(lambda q:round(q*min(1,strength)))
    c=Image.new('RGBA',size,color);c.putalpha(a)
    im.alpha_composite(c,(round(xy[0]-size[0]/2),round(xy[1]-size[1]/2)))

atlas=Image.open(root/'village_details.png').convert('RGBA')
DETAILS=[[atlas.crop((i*32,s*40,(i+1)*32,(s+1)*40)) for i in range(8)] for s in range(4)]
def detail_plan(b):
    h=(b.x*73856093^b.y*19349663^24017)&0xffffffff;side=1 if h&1==0 else -1
    return {'house':[(-23,13,0),(23,13,0),(side*23,0,7 if h%3==0 else 1)],'hall':[(-26,12,3),(26,10,4),(24,27,2)],'market':[(-24,8,5),(24,10,4)],'workshop':[(-24,10,7),(24,10,5)],'farm':[(-24,13,0),(24,13,0),(22,-12,6)],'garden':[(-23,13,2),(23,13,1),(24,-12,4)]}.get(b.kind,[])
w=World('willow-art-11');plots=[(0,0,'hall'),(-3,-2,'house'),(1,-3,'house'),(-2,3,'house'),(3,2,'house'),(-5,1,'farm'),(5,-1,'farm'),(1,4,'market'),(-2,-5,'workshop')]
for v in w.villages:
    mapping={}
    for b,(x,y,kind) in zip(v.buildings,plots):
        assert b.kind==kind
        for _ in range((24017+v.id)%4):x,y=-y,x
        mapping[(b.x,b.y)]=(v.x+x,v.y+y);b.x,b.y=v.x+x,v.y+y;w.tiles[b.y][b.x]='grass';w.stocks.pop(f'{b.x},{b.y}',None)
    for p in w.people:
        if p.village==v.id:p.x,p.y=mapping[tuple(p.home)];p.home=[p.x,p.y];p.prev=[p.x,p.y]
w._cache.clear()
# Hold initial building layout during the short preview, not a new gameplay rule.
w.build=lambda *args:False
wear={}
def step():
    old={p.id:(p.x,p.y) for p in w.people};w.step()
    for p in w.people:
        a=old.get(p.id);b=(p.x,p.y)
        if a is None or abs(a[0]-b[0])+abs(a[1]-b[1])!=1:continue
        if any(w.tiles[y][x] in ('water','bridge') for x,y in (a,b)):continue
        e=tuple(sorted((a,b)));wear[e]=min(48,wear.get(e,0)+1)
    if w.tick%72==0:
        for e in list(wear):
            wear[e]-=1
            if wear[e]<=0:del wear[e]
def level(n):return 3 if n>=22 else 2 if n>=10 else 1 if n>=3 else 0

def paint_paths(view,left,top):
    d=ImageDraw.Draw(view);nodes={};edges=[]
    for (a,b),n in wear.items():
        l=level(n)
        if not l:continue
        x,y=center(*a);xx,yy=center(*b);pa=(x-left,y-top);pb=(xx-left,yy-top)
        if max(pa[0],pb[0])<-20 or min(pa[0],pb[0])>view.width+20 or max(pa[1],pb[1])<-20 or min(pa[1],pb[1])>view.height+20:continue
        edges.append((pa,pb,l));nodes[pa]=max(l,nodes.get(pa,0));nodes[pb]=max(l,nodes.get(pb,0))
    for border,col in [(4,'#96905f'),(0,'#c3ae7e')]:
        for a,b,l in edges:d.line((a,b),fill=col,width=(0,3,6,10)[l]+border)
        for (x,y),l in nodes.items():
            r=((0,3,6,10)[l]+border)/2;d.ellipse((x-r,y-r,x+r,y+r),fill=col)
    return len(edges)
v=max(w.villages,key=lambda v:sum(w.tiles[y][x]=='forest' for x in range(max(0,v.x-10),min(W,v.x+11)) for y in range(max(0,v.y-7),min(H,v.y+8))))
vx,vy=center(v.x,v.y);WID,HEI=544,320;fps=12;frames=[];dirs={};job={'farmer':0,'wood':1,'stone':2,'artisan':3,'merchant':4,'child':5}
font=ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf',12);small=ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf',10)
fauna=Image.open(root/'animals.png').convert('RGBA');A=[[fauna.crop((i*24,j*20,(i+1)*24,(j+1)*20)) for i in range(10)] for j in range(5)]
trough=Image.open(root/'pasture.png').convert('RGBA');T=[trough.crop((0,i*40,32,(i+1)*40)) for i in range(4)]
nt=Image.open(root/'nature_tools.png').convert('RGBA');occupied={(b.x,b.y) for vv in w.villages for b in vv.buildings}
def dist(a,b):return abs(a[0]-b[0])+abs(a[1]-b[1])
def safe(p):return 0<=p[0]<W and 0<=p[1]<H and w.tiles[p[1]][p[0]] in ('grass','forest','sand') and p not in occupied
home=min(((x,y) for y in range(H) for x in range(W) if safe((x,y)) and w.tiles[y][x]=='grass' and 3<=dist((x,y),(v.x,v.y))<=8),key=lambda q:(dist(q,(v.x,v.y)),q[1],q[0]))
water=min(((x,y) for y in range(H) for x in range(W) if w.tiles[y][x]=='water' and any(safe((x+dx,y+dy)) for dx,dy in ((1,0),(-1,0),(0,1),(0,-1)))),key=lambda q:dist(q,(v.x,v.y)))
shore=min(((water[0]+dx,water[1]+dy) for dx,dy in ((1,0),(-1,0),(0,1),(0,-1)) if safe((water[0]+dx,water[1]+dy))),key=lambda q:dist(q,(v.x,v.y)))
r=random.Random(882);animals=[]
def add(kind,h,i):animals.append(dict(kind=kind,home=h,pos=h,prev=h,id=i,left=False,pose=0))
for i in range(10):add(0 if i<5 else 1,home,i+1)
forest=[(x,y) for y in range(H) for x in range(W) if safe((x,y)) and w.tiles[y][x]=='forest' and dist((x,y),shore)<=7]
if not forest:forest=[(x,y) for y in range(H) for x in range(W) if safe((x,y)) and dist((x,y),shore)<=6]
for i in range(12):add([2,3,4][i%3],r.choice(forest),i+11)
def animalstep(winter):
    for a in animals:
        p=a['pos'];a['prev']=p;h=a['home'];k=a['kind'];opts=[(p[0]+dx,p[1]+dy) for dx,dy in ((1,0),(-1,0),(0,1),(0,-1)) if safe((p[0]+dx,p[1]+dy)) and dist((p[0]+dx,p[1]+dy),h)<=(4 if k<2 else 5)]
        if winter:opts=[q for q in opts if dist(q,h)<dist(p,h)];a['pose']=4
        else:a['pose']=3 if r.random()<.58 else 0
        if opts and (winter or a['pose']==0) and r.random()<.78:
            q=r.choice(opts);a['pos']=q;a['left']=q[0]<p[0] if q[0]!=p[0] else a['left'];a['pose']=1
for _ in range(6):animalstep(False)
video=subprocess.Popen(['ffmpeg','-y','-loglevel','error','-f','rawvideo','-pixel_format','rgb24','-video_size',f'{WID*2}x{HEI*2}','-framerate',str(fps),'-i','-','-c:v','libx264','-crf','19','-pix_fmt','yuv420p','-movflags','+faststart',str(OUT/'nature_silent.mp4')],stdin=subprocess.PIPE)
for stage,target in enumerate((2*72+28,5*72+35,9*72+40)):
    season=[1,1,3][stage];base,static=scenery(w,season)
    hx,hy=center(*home);static.append((hy,hx+12,T[season],16,34))
    cx,cy=center(*shore) if stage==1 else ((vx+hx)/2,(vy+hy)/2)
    while w.tick<target:step()
    for f in range(40):
        if f%4==0:step()
        if f%8==0:animalstep(stage==2)
        t=(stage*40+f)/fps;blend=(f%4+1)/4;hour=[14.5,19.2,16.3][stage]+.35*f/39;tint,lamp=light(season,hour,'snow' if stage==2 else 'clear')
        left=max(0,min(W*32-WID,round(cx-WID/2+8*math.sin(t*.35))));top=max(0,min(H*32-HEI,round(cy-HEI/2-22+5*math.cos(t*.25))))
        view=base.crop((left,top,left+WID,top+HEI));paint_paths(view,left,top);dynamic=[]
        for p in w.people:
            if p.action=='rest' and not p.path:continue
            dx=p.x-p.prev[0];dy=p.y-p.prev[1];moving=bool(dx or dy)
            if moving:dirs[p.id]=2 if dx<0 else 3 if dx>0 else 1 if dy<0 else 0
            x=(p.prev[0]+dx*blend)*32+16+(p.id%5-2)*2.5;y=(p.prev[1]+dy*blend)*32+16+((p.id//5)%5-2)*2.2;row=job[p.job];frame=1+(int(t*7+p.id)&1) if moving else 0;scale=.55 if row==5 else .75
            sheet=WCl[0] if stage==2 else N;im=sheet[row][dirs.get(p.id,0)*3+frame].resize((round(16*scale),round(24*scale)),Image.Resampling.NEAREST);dynamic.append((round(y),round(x),im,round(8*scale),round(21*scale)))
        for a in animals:
            if stage==2 and a['kind']==4:continue
            p,q=a['prev'],a['pos'];mix_a=(f%8+1)/8
            x=(p[0]+(q[0]-p[0])*mix_a)*32+16+(a['id']%5-2)*3.5;y=(p[1]+(q[1]-p[1])*mix_a)*32+16+((a['id']//5)%5-2)*3
            pose=1+(int(t*5+a['id'])%2) if p!=q else a['pose'];scale=.88 if a['kind'] in (0,2) else .78
            im=A[a['kind']][(5 if a['left'] else 0)+pose].resize((round(24*scale),round(20*scale)),Image.Resampling.NEAREST);dynamic.append((round(y),round(x),im,round(12*scale),round(16*scale)))
        if stage in (1,2):
            # Staged work pose, not a C# simulation result.
            x,y=center(*(shore if stage==1 else home));direction=2 if stage==1 and water[0]<shore[0] else 3;row=1 if stage==1 else 0;phase=int(t*3)&1;sheet=WCl[0] if stage==2 else N
            npc=sheet[0][direction*3+phase].resize((12,18),Image.Resampling.NEAREST);col=phase+(2 if direction==2 else 0);tool=nt.crop((col*24,row*24,(col+1)*24,(row+1)*24)).resize((18,18),Image.Resampling.NEAREST)
            dynamic.append((y,x,npc,6,16));dynamic.append((y+1,x,tool,9,16))
        for y,x,im,ox,oy in sorted(static+dynamic,key=lambda item:item[0]):
            xx=x-ox-left;yy=y-oy-top
            if xx>=WID or yy>=HEI or xx+im.width<0 or yy+im.height<0:continue
            view.alpha_composite(im,(xx,yy))
        fx=Image.new('RGBA',view.size);d=ImageDraw.Draw(fx);houses=[];lamps=[]
        for vv in w.villages:
            for b in vv.buildings:
                x,y=center(b.x,b.y);x-=left;y-=top
                if x<-80 or x>WID+80 or y<-80 or y>HEI+80:continue
                lamps.extend((x+dx,y+dy) for dx,dy,kind in detail_plan(b) if kind==4)
                if b.kind not in ('house','hall','workshop'):continue
                houses.append((x,y))
                for j in range(3):
                    age=(t*.33+j/3)%1;xx=x+8+age*16;yy=y-57-age*22;rr=1+age*2;d.ellipse((xx-rr,yy-rr,xx+rr,yy+rr),fill=(225,223,206,int((1-age)*65)))
        if stage==2:
            for i in range(75):d.point((int((i*103+t*7)%WID),int((i*67+t*(12+i%7))%HEI)),fill=(240,247,251,140+i%90))
        if stage==1:
            for i in range(12):
                wx,wy=center(*water);xx=wx-left+((i*9+t*5)%24)-12;yy=wy-top+((i*5+t*9)%28)-14;d.line((xx,yy,xx+4,yy),fill=(210,233,220,100))
        view=Image.alpha_composite(view,fx);arr=np.asarray(view.convert('RGB'),dtype=np.float32)*np.asarray(tint,dtype=np.float32);view=Image.fromarray(np.uint8(np.clip(arr,0,255))).convert('RGBA');gl=Image.new('RGBA',view.size)
        for x,y in houses:
            a=lamp*(.82+.10*math.sin(t*.8+x));glow_layer(gl,(x,y-6),(86,68),(255,150,69),a*.27)
            for ox in (-9,10):glow_layer(gl,(x+ox,y-17),(28,28),(255,173,71),a*.72)
        for x,y in lamps:
            glow_layer(gl,(x,y-20),(44,44),(255,173,76),lamp*.55);glow_layer(gl,(x,y),(60,44),(255,145,69),lamp*.15)
        black=Image.new('RGB',view.size);black.paste(gl.convert('RGB'),mask=gl.getchannel('A'));view=ImageChops.add(view.convert('RGB'),black).convert('RGBA');d=ImageDraw.Draw(view)
        d.rectangle((0,0,WID-1,22),fill='#20312f');d.text((8,4),'WILLOW VALLEY / LIVING NATURE',font=font,fill='#eee0c4');d.text((WID-138,5),'ВИЗУАЛЬНЫЙ ТЕСТ',font=small,fill='#abc4b4')
        d.rectangle((0,HEI-24,WID-1,HEI-1),fill='#20312f');d.text((8,HEI-20),['Летний выпас','Лес и рыбалка','Зимний уход за стадом'][stage],font=font,fill='#eee0c4');d.text((WID-130,HEI-20),['Лето · день','Лето · закат','Зима · снег'][stage],font=small,fill='#abc4b4')
        rgb=view.convert('RGB').resize((WID*2,HEI*2),Image.Resampling.NEAREST);video.stdin.write(rgb.tobytes())
        if f==24:rgb.save(OUT/f'nature_stage_{stage+1}.png')
        if f%2==0:frames.append(view.convert('RGB').quantize(colors=160,method=Image.Quantize.MEDIANCUT))
video.stdin.close();assert video.wait()==0
frames[0].save(OUT/'Willow_Valley_v060_preview.gif',save_all=True,append_images=frames[1:],duration=167,loop=0,optimize=False,disposal=2)
print('Visual harness: 22 local fauna sprites; winter hides songbirds; NPC movement from v0.2; staged fishing and feeding.')
