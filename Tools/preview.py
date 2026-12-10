"""Art validation: shared Godot PNG atlases + actual v0.2 simulation snapshots.
Not a Godot recording or a C# runtime test. Usage: python preview.py PATH_TO_V02_SOURCE OUTPUT_DIR
"""
import sys,math,random
from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
import subprocess
sys.path.insert(0,sys.argv[1]);from world import World,W,H
OUT=Path(sys.argv[2]);OUT.mkdir(parents=True,exist_ok=True)
root=Path(__file__).resolve().parents[1]/'assets'/'art'
ground=Image.open(root/'ground.png');props=Image.open(root/'props.png');people=Image.open(root/'people.png')
assert ground.size==(256,128) and props.size==(896,288) and people.size==(192,144)
G=[[ground.crop((i*32,s*32,(i+1)*32,(s+1)*32)) for i in range(8)] for s in range(4)]
P=[[props.crop((i*64,s*72,(i+1)*64,(s+1)*72)) for i in range(14)] for s in range(4)]
N=[[people.crop((i*16,j*24,(i+1)*16,(j+1)*24)) for i in range(12)] for j in range(6)]
for row in P+N:
    assert all(p.getbbox() is not None for p in row)

def hash32(x,y,s):
    n=(x*73856093^y*19349663^s*83492791)&0xffffffff;n^=n>>16;n=n*0x7feb352d&0xffffffff;n^=n>>15;n=n*0x846ca68b&0xffffffff;return n^(n>>16)
def center(x,y):return x*32+16,y*32+16

def scenery(w):
    s=w.season;im=Image.new('RGBA',(W*32,H*32));d=ImageDraw.Draw(im);items=[];occupied={(b.x,b.y) for v in w.villages for b in v.buildings};edges=set();nodes=set()
    for y,row in enumerate(w.tiles):
        for x,t in enumerate(row):
            h=hash32(x,y,24017);i={'water':6,'bridge':7,'sand':5,'forest':4}.get(t,h%4);im.paste(G[s][i],(x*32,y*32));
            if t=='water':
                if x>0 and row[x-1] in ('sand','grass'):d.rectangle((x*32,y*32,x*32+1,y*32+31),fill='#95b9a2')
                if x<W-1 and row[x+1] in ('sand','grass'):d.rectangle((x*32+30,y*32,x*32+31,y*32+31),fill='#95b9a2')
            if (x,y) in occupied:continue
            n=h%3 if t=='forest' else 3 if t=='rock' else 12 if t=='grass' and h%19==0 else -1
            if n>=0:
                cx,cy=center(x,y);cx+=h%15-7;cy+=(h>>5)%13-6;scale=.65+(h%5)*.10 if t=='rock' else .82+(h%5)*.07 if t=='forest' else 1; spr=P[s][n].resize((round(64*scale),round(72*scale)),Image.Resampling.NEAREST);items.append((cy,cx,spr,round(32*scale),round(62*scale)))
    for v in w.villages:
        for b in v.buildings:
            route=w.path(v.x,v.y,b.x,b.y);prev=(v.x,v.y)
            for dest in route:
                dest=tuple(dest);a=prev;prev=dest
                if w.tiles[a[1]][a[0]]=='bridge' or w.tiles[dest[1]][dest[0]]=='bridge':continue
                edges.add(tuple(sorted((a,dest))));nodes.update((a,dest))
            cx,cy=center(b.x,b.y);idx={'hall':7,'house':4+(v.id+b.x+b.y)%3,'workshop':8,'farm':9,'market':10,'garden':11}.get(b.kind,11);items.append((cy,cx,P[s][idx],32,62))
    for width,color in [(12,'#9a956d'),(8,'#c9b98a')]:
        for a,b in edges:d.line([center(*a),center(*b)],fill=color,width=width)
        for a in nodes:
            x,y=center(*a);r=width//2;d.ellipse((x-r,y-r,x+r,y+r),fill=color)
    return im,items

# Run the previous actual deterministic simulation to a populated summer morning.
w=World('willow-art-11');initial=len(w.people)
for _ in range(72*18+24):w.step()
print('preview legacy day',w.day,'people',len(w.people),'buildings',sum(len(v.buildings) for v in w.villages))
# Choose settlement with the densest nearby forest, for a representative screenshot.
def forest(v):return sum(w.tiles[y][x]=='forest' for x in range(max(0,v.x-8),min(W,v.x+9)) for y in range(max(0,v.y-6),min(H,v.y+7)))
v=max(w.villages,key=forest);base,static=scenery(w)
WID,HEI=576,320;fps=12;steps=96;dirs={};job={'farmer':0,'wood':1,'stone':2,'artisan':3,'merchant':4,'child':5};frames=[]
font=ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf',12); small=ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf',9)
video=subprocess.Popen(['ffmpeg','-y','-loglevel','error','-f','rawvideo','-pixel_format','rgb24','-video_size',f'{WID*2}x{HEI*2}','-framerate',str(fps),'-i','-','-c:v','libx264','-crf','20','-pix_fmt','yuv420p','-movflags','+faststart',str(OUT/'Willow_Valley_v031_preview.mp4')],stdin=subprocess.PIPE)
seen=set();moving_count=0
for frame in range(steps):
    if frame%6==0:w.step()
    t=frame/fps;blend=(frame%6+1)/6
    vx,vy=center(v.x,v.y);left=round(vx-WID/2+22*math.sin(t*.26));top=round(vy-HEI/2-22+10*math.cos(t*.22));left=max(0,min(W*32-WID,left));top=max(0,min(H*32-HEI,top))
    view=base.crop((left,top,left+WID,top+HEI));dynamic=[]
    for p in w.people:
        dx=p.x-p.prev[0];dy=p.y-p.prev[1];moving=bool(dx or dy)
        if moving:dirs[p.id]=2 if dx<0 else 3 if dx>0 else 1 if dy<0 else 0
        if p.action=='rest' and not p.path:continue
        x=(p.prev[0]+dx*blend)*32+16+(p.id%5-2)*2.5;y=(p.prev[1]+dy*blend)*32+16+((p.id//5)%5-2)*2.2
        f=1+(int(t*7+p.id)&1) if moving else 0;sprite=N[job[p.job]][dirs.get(p.id,0)*3+f]
        scale=.55 if p.job=='child' else .75
        sprite=sprite.resize((round(16*scale),round(24*scale)),Image.Resampling.NEAREST);ox,oy=round(8*scale),round(21*scale)
        dynamic.append((int(y),int(x),sprite,ox,oy))
        if left<x<left+WID and top<y<top+HEI:seen.add(p.id);moving_count+=int(moving)
    for y,x,im,ox,oy in sorted(static+dynamic,key=lambda item:item[0]):
        xx=x-ox-left;yy=y-oy-top
        if xx>=WID or yy>=HEI or xx+im.width<0 or yy+im.height<0:continue
        view.alpha_composite(im,(xx,yy))
    # The same subtle animated environmental effects as the game layer; no invented gameplay claims.
    fx=Image.new('RGBA',view.size);d=ImageDraw.Draw(fx)
    for vv in w.villages:
        for b in vv.buildings:
            if b.kind not in ('house','workshop'):continue
            x,y=center(b.x,b.y);x-=left;y-=top
            for j in range(3):
                age=(t*.33+j/3)%1;xx=x+8+age*10;yy=y-57-age*18;r=1+age*2;d.ellipse((xx-r,yy-r,xx+r,yy+r),fill=(225,223,206,int((1-age)*65)))
    for j in range(9):
        x=(j*83+t*14)%WID;y=24+j*21+math.sin(j+t*.9)*8
        if j%3==0:d.line((x-2,y+1,x,y,x+2,y+1),fill=(57,83,68,180),width=1)
    view=Image.alpha_composite(view,fx)
    # Short understated label explicitly distinguishes this from an engine capture.
    d=ImageDraw.Draw(view);d.rectangle((0,0,WID-1,20),fill='#243d36');d.text((8,3),'WILLOW VALLEY  /  PIXEL ART TEST',font=font,fill='#f2e4c8');d.text((WID-163,5),'v0.2 simulation  |  v0.3.1 art',font=small,fill='#c2d1bd')
    d.rectangle((0,HEI-19,WID-1,HEI-1),fill='#243d36');d.text((8,HEI-16),f'{v.name}    /    Day {w.day}  {int(w.hour):02d}:{int((w.hour%1)*60):02d}    /    Valley residents: {len(w.people)}',font=font,fill='#f2e4c8')
    rgb=view.convert('RGB').resize((WID*2,HEI*2),Image.Resampling.NEAREST);video.stdin.write(rgb.tobytes())
    if frame==24:rgb.save(OUT/'Willow_Valley_v031_preview.png')
    if frame%2==0:frames.append(view.convert('RGB').quantize(colors=128,method=Image.Quantize.MEDIANCUT))
video.stdin.close();assert video.wait()==0
frames[0].save(OUT/'Willow_Valley_v031_preview.gif',save_all=True,append_images=frames[1:],duration=167,loop=0,optimize=False,disposal=2)
assert moving_count>0 and len(seen)>0
print('Preview complete: unique visible NPCs',len(seen),'moving NPC frame observations',moving_count,'frames',steps)
