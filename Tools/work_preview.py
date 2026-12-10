"""Scripted art demo, shared game atlases and v0.2 routes; not Godot gameplay.
Usage: python work_preview.py PATH_TO_V02 OUTPUT_DIR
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
            route=w.path(v.x,v.y,b.x,b.y);prev=(v.x,v.y)
            for dest in route:
                dest=tuple(dest);a=prev;prev=dest
                if w.tiles[a[1]][a[0]]=='bridge' or w.tiles[dest[1]][dest[0]]=='bridge':continue
                edges.add(tuple(sorted((a,dest))));nodes.update((a,dest))
            cx,cy=center(b.x,b.y);idx={'hall':7,'house':4+(v.id+b.x+b.y)%3,'workshop':8,'farm':9,'market':10,'garden':11}.get(b.kind,11);items.append((cy,cx,P[s][idx],32,62))
    for width,color in [(12,'#9a956d'),(8,'#b6bca4' if s==3 else '#c9b98a')]:
        for a,b in edges:d.line([center(*a),center(*b)],fill=color,width=width)
        for a in nodes:
            x,y=center(*a);r=width//2;d.ellipse((x-r,y-r,x+r,y+r),fill=color)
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
w=World('willow-art-11')
for _ in range(72*18+24):w.step()
v=max(w.villages,key=lambda v:sum(w.tiles[y][x]=='forest' for x in range(max(0,v.x-8),min(W,v.x+9)) for y in range(max(0,v.y-6),min(H,v.y+7))))
reserved={(b.x,b.y) for vv in w.villages for b in vv.buildings}
site=min(((x,y) for y in range(max(0,v.y-7),min(H,v.y+8)) for x in range(max(0,v.x-7),min(W,v.x+8)) if w.tiles[y][x]=='grass' and 3<=abs(x-v.x)+abs(y-v.y)<=9 and all(abs(x-bx)>=2 or abs(y-by)>=2 for bx,by in reserved)),key=lambda c:(abs(c[0]-v.x)+abs(c[1]-v.y),abs(c[1]-v.y-2),c[0]))
workers=[p for p in w.people if p.village==v.id and p.job!='child'][:3]
worker_ids={p.id for p in workers};job={'farmer':0,'wood':1,'stone':2,'artisan':3,'merchant':4,'child':5}
construction=Image.open(root/'construction.png').convert('RGBA');work=Image.open(root/'work.png').convert('RGBA')
WID,HEI=512,288;fps=12;steps=120;frames=[];dirs={}
font=ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf',12);small=ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf',10)
video=subprocess.Popen(['ffmpeg','-y','-loglevel','error','-f','rawvideo','-pixel_format','rgb24','-video_size',f'{WID*2}x{HEI*2}','-framerate',str(fps),'-i','-','-c:v','libx264','-crf','19','-pix_fmt','yuv420p','-movflags','+faststart',str(OUT/'work_silent.mp4')],stdin=subprocess.PIPE)
base,static=scenery(w,1);cx,cy=center(*site);vx,vy=center(v.x,v.y)
static=[item for item in static if abs(item[1]-cx)>12 or abs(item[0]-cy)>12]
d=ImageDraw.Draw(base);route=w.path(v.x,v.y,*site);prev=(v.x,v.y)
for pos in route:
    d.line([center(*prev),center(*pos)],fill='#c9b98a',width=8);prev=pos

def resident(row,di,frame,tool=-1,phase=0):
    im=Image.new('RGBA',(24,24));im.alpha_composite(N[row][di*3+frame],(4,0))
    if tool>=0:
        c=phase+(2 if di==2 else 0);im.alpha_composite(work.crop((c*24,tool*24,(c+1)*24,(tool+1)*24)))
    scale=.55 if row==5 else .75
    return im.resize((round(24*scale),round(24*scale)),Image.Resampling.NEAREST),round(12*scale),round(21*scale)
for f in range(steps):
    if f%5==0:w.step()
    t=f/fps;blend=(f%5+1)/5;hour=16.6+4.3*f/(steps-1);tint,lamp=light(1,hour,'clear')
    left=round((cx+vx)/2-WID/2+7*math.sin(t*.25));top=round(cy-HEI/2-34+4*math.cos(t*.22));left=max(0,min(W*32-WID,left));top=max(0,min(H*32-HEI,top));view=base.crop((left,top,left+WID,top+HEI));dynamic=[]
    stage=min(3,f//30);stage_img=construction.crop((stage*64,72,(stage+1)*64,144)) if stage<3 else P[1][4+(v.id+site[0]+site[1])%3]
    dynamic.append((cy,cx,stage_img,32,62))
    for p in w.people:
        if p.id in worker_ids:continue
        dx=p.x-p.prev[0];dy=p.y-p.prev[1];moving=bool(dx or dy)
        if moving:dirs[p.id]=2 if dx<0 else 3 if dx>0 else 1 if dy<0 else 0
        if p.action=='rest' and not p.path:continue
        x=(p.prev[0]+dx*blend)*32+16+(p.id%5-2)*2.5;y=(p.prev[1]+dy*blend)*32+16+((p.id//5)%5-2)*2.2
        frame=1+(int(t*7+p.id)&1) if moving else 0;row=job[p.job];tool=-1
        if not moving and not p.path:tool=2 if p.action=='farm' else 0 if p.action=='gather' and p.job=='wood' else 1 if p.action=='gather' and p.job=='stone' else 4 if p.action=='craft' else -1
        sprite,ox,oy=resident(row,dirs.get(p.id,0),frame,tool,int(t*3+p.id)&1);dynamic.append((round(y),round(x),sprite,ox,oy))
    # Scripted art test: actual shared atlases, two workers and a resource carrier.
    for i in range(3):
        if i==2:
            u=(t*.34)%1;q=u*2 if u<.5 else (1-u)*2;x=vx+(cx+23-vx)*q;y=vy+(cy+9-vy)*q;di=3 if (cx>vx)==(u<.5) else 2;tool=6 if u<.5 and stage<3 else -1;frame=1+f//2%2
        else:
            x=cx+(-22 if i==0 else 22);y=cy+11+i*4;offset=max(0,1-f/12)*22+max(0,(f-100)/20)*35;x+=(-1 if i==0 else 1)*offset;di=3 if i==0 else 2;tool=3 if f>=12 and stage<3 else -1;frame=1+f//2%2 if offset else f//4%2
        sprite,ox,oy=resident(2 if i!=2 else 1,di,frame,tool,(f//4+i)&1);dynamic.append((round(y),round(x),sprite,ox,oy))
    for y,x,im,ox,oy in sorted(static+dynamic,key=lambda item:item[0]):
        xx=x-ox-left;yy=y-oy-top
        if xx>=WID or yy>=HEI or xx+im.width<0 or yy+im.height<0:continue
        view.alpha_composite(im,(xx,yy))
    fx=Image.new('RGBA',view.size);d=ImageDraw.Draw(fx);houses=[]
    for vv in w.villages:
        for b in vv.buildings:
            if b.kind not in ('house','hall','workshop'):continue
            x,y=center(b.x,b.y);x-=left;y-=top
            if x<-80 or x>WID+80 or y<-80 or y>HEI+80:continue
            houses.append((x,y))
            for j in range(3):
                age=(t*.33+j/3)%1;xx=x+8+age*16;yy=y-57-age*22;r=1+age*2;d.ellipse((xx-r,yy-r,xx+r,yy+r),fill=(225,223,206,int((1-age)*65)))
    if stage==3:houses.append((cx-left,cy-top))
    view=Image.alpha_composite(view,fx);arr=np.asarray(view.convert('RGB'),dtype=np.float32)*np.asarray(tint,dtype=np.float32);view=Image.fromarray(np.uint8(np.clip(arr,0,255))).convert('RGBA')
    gl=Image.new('RGBA',view.size)
    for x,y in houses:
        a=lamp*(.82+.1*math.sin(t*.8+x));glow_layer(gl,(x,y-6),(86,68),(255,150,69),a*.27)
        for ox in (-9,10):glow_layer(gl,(x+ox,y-17),(28,28),(255,173,71),a*.72)
    black=Image.new('RGB',view.size);black.paste(gl.convert('RGB'),mask=gl.getchannel('A'));view=ImageChops.add(view.convert('RGB'),black).convert('RGBA');d=ImageDraw.Draw(view)
    labels=['Фундамент','Деревянный каркас','Стены и крыша','Дом готов']
    d.rectangle((0,0,WID-1,22),fill='#20312f');d.text((8,4),'WILLOW VALLEY / BUILDING A HOME',font=font,fill='#eee0c4');d.text((WID-132,5),'ВИЗУАЛЬНЫЙ ТЕСТ',font=small,fill='#abc4b4')
    d.rectangle((0,HEI-24,WID-1,HEI-1),fill='#20312f');d.text((8,HEI-20),labels[stage],font=font,fill='#eee0c4');d.text((WID-96,HEI-20),'Летний вечер',font=small,fill='#abc4b4')
    if stage<3:
        x,y=cx-left,cy-top+24;d.rounded_rectangle((x-32,y,x+32,y+4),radius=2,fill='#35433a');d.rectangle((x-31,y+1,x-31+int(62*f/90),y+3),fill='#d7c28f')
    rgb=view.convert('RGB').resize((WID*2,HEI*2),Image.Resampling.NEAREST);video.stdin.write(rgb.tobytes())
    if f in (15,45,75,105):rgb.save(OUT/f'work_stage_{stage+1}.png')
    if f%2==0:frames.append(view.convert('RGB').quantize(colors=160,method=Image.Quantize.MEDIANCUT))
video.stdin.close();assert video.wait()==0
frames[0].save(OUT/'Willow_Valley_v050_preview.gif',save_all=True,append_images=frames[1:],duration=167,loop=0,optimize=False,disposal=2)
print('Preview frames',len(frames))
