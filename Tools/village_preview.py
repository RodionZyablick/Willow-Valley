"""Village art test using recorded v0.2 movement, not Godot gameplay.
Usage: python village_preview.py PATH_TO_V02 OUTPUT_DIR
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
video=subprocess.Popen(['ffmpeg','-y','-loglevel','error','-f','rawvideo','-pixel_format','rgb24','-video_size',f'{WID*2}x{HEI*2}','-framerate',str(fps),'-i','-','-c:v','libx264','-crf','19','-pix_fmt','yuv420p','-movflags','+faststart',str(OUT/'village_silent.mp4')],stdin=subprocess.PIPE)
base,static=scenery(w,1);counts=[]
for stage,target in enumerate((0,4*72+28,9*72+38)):
    while w.tick<target:step()
    for f in range(40):
        if f%4==0:step()
        t=(stage*40+f)/fps;blend=(f%4+1)/4;hour=[14.5,18.5,21.0][stage]+.5*f/39;tint,lamp=light(1,hour,'clear')
        left=max(0,min(W*32-WID,round(vx-WID/2+8*math.sin(t*.35))));top=max(0,min(H*32-HEI,round(vy-HEI/2-22+5*math.cos(t*.25))))
        view=base.crop((left,top,left+WID,top+HEI));count=paint_paths(view,left,top);dynamic=[]
        for p in w.people:
            if p.action=='rest' and not p.path:continue
            dx=p.x-p.prev[0];dy=p.y-p.prev[1];moving=bool(dx or dy)
            if moving:dirs[p.id]=2 if dx<0 else 3 if dx>0 else 1 if dy<0 else 0
            x=(p.prev[0]+dx*blend)*32+16+(p.id%5-2)*2.5;y=(p.prev[1]+dy*blend)*32+16+((p.id//5)%5-2)*2.2;row=job[p.job];frame=1+(int(t*7+p.id)&1) if moving else 0;scale=.55 if row==5 else .75
            im=N[row][dirs.get(p.id,0)*3+frame].resize((round(16*scale),round(24*scale)),Image.Resampling.NEAREST);dynamic.append((round(y),round(x),im,round(8*scale),round(21*scale)))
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
                    age=(t*.33+j/3)%1;xx=x+8+age*16;yy=y-57-age*22;r=1+age*2;d.ellipse((xx-r,yy-r,xx+r,yy+r),fill=(225,223,206,int((1-age)*65)))
        view=Image.alpha_composite(view,fx);arr=np.asarray(view.convert('RGB'),dtype=np.float32)*np.asarray(tint,dtype=np.float32);view=Image.fromarray(np.uint8(np.clip(arr,0,255))).convert('RGBA');gl=Image.new('RGBA',view.size)
        for x,y in houses:
            a=lamp*(.82+.10*math.sin(t*.8+x));glow_layer(gl,(x,y-6),(86,68),(255,150,69),a*.27)
            for ox in (-9,10):glow_layer(gl,(x+ox,y-17),(28,28),(255,173,71),a*.72)
        for x,y in lamps:
            glow_layer(gl,(x,y-20),(44,44),(255,173,76),lamp*.55);glow_layer(gl,(x,y),(60,44),(255,145,69),lamp*.15)
        black=Image.new('RGB',view.size);black.paste(gl.convert('RGB'),mask=gl.getchannel('A'));view=ImageChops.add(view.convert('RGB'),black).convert('RGBA');d=ImageDraw.Draw(view)
        d.rectangle((0,0,WID-1,22),fill='#20312f');d.text((8,4),'WILLOW VALLEY / VILLAGE TRAILS',font=font,fill='#eee0c4');d.text((WID-138,5),'ВИЗУАЛЬНЫЙ ТЕСТ',font=small,fill='#abc4b4')
        d.rectangle((0,HEI-24,WID-1,HEI-1),fill='#20312f');d.text((8,HEI-20),['Первые тропы','Дорожки становятся шире','Фонари освещают деревню'][stage],font=font,fill='#eee0c4');d.text((WID-150,HEI-20),f'День {w.day} · тропы: {count}',font=small,fill='#abc4b4')
        rgb=view.convert('RGB').resize((WID*2,HEI*2),Image.Resampling.NEAREST);video.stdin.write(rgb.tobytes())
        if f==30:rgb.save(OUT/f'village_stage_{stage+1}.png')
        if f%2==0:frames.append(view.convert('RGB').quantize(colors=160,method=Image.Quantize.MEDIANCUT))
    counts.append((w.day,count,sum(level(n)>0 for n in wear.values())))
video.stdin.close();assert video.wait()==0
frames[0].save(OUT/'Willow_Valley_v051_preview.gif',save_all=True,append_images=frames[1:],duration=167,loop=0,optimize=False,disposal=2)
print('Actual old-model trail counts (day, camera, world):',counts)
assert counts[-1][2]>counts[0][2]
