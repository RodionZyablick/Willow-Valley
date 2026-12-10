"""Social art preview; legacy routes and scripted pair. Not an engine capture.
Usage: python social_preview.py LEGACY_SOURCE OUTPUT_DIR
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
def forest(v):return sum(w.tiles[y][x]=='forest' for x in range(max(0,v.x-8),min(W,v.x+9)) for y in range(max(0,v.y-6),min(H,v.y+7)))
v=max(w.villages,key=forest);print('legacy day',w.day,'people',len(w.people),'camera',v.name)
WID,HEI=640,360;fps=12;per=60;frames=[];dirs={};job={'farmer':0,'wood':1,'stone':2,'artisan':3,'merchant':4,'child':5}
font=ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf',12);small=ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf',10)
video=subprocess.Popen(['ffmpeg','-y','-loglevel','error','-f','rawvideo','-pixel_format','rgb24','-video_size',f'{WID*2}x{HEI*2}','-framerate',str(fps),'-i','-','-c:v','libx264','-crf','19','-pix_fmt','yuv420p','-movflags','+faststart',str(OUT/'social_silent.mp4')],stdin=subprocess.PIPE)
catalog=(root.parent.parent/'Core'/'SocialLife.cs').read_text()
def exchange(topic):
    m=re.search(r'\[TalkTopic\.'+topic+r'\]=new\[\]\{\("([^"\n]+)","([^"\n]+)"\)',catalog)
    assert m,topic
    return m.groups()
scenes=[(1,'clear',18.8,20.3,'Лето / знакомство','Greeting','ЗНАКОМСТВО'),(2,'rain',14,15.8,'Осень / дождь','Rain','ДОЖДЬ'),(3,'snow',15.5,17.3,'Зима / холода','Cold','ХОЛОДА')]
reserved={(b.x,b.y) for b in v.buildings}
cell=next((x,y) for x,y in [(v.x,v.y+1),(v.x+1,v.y+1),(v.x-1,v.y+1),(v.x+1,v.y)] if (x,y) not in reserved and w.tiles[y][x]=='grass')
pair=[p for p in w.people if p.village==v.id and p.job!='child'][:2]
assert len(pair)==2
pair_ids={p.id for p in pair}
heading=ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf',11)
body=ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf',11)
seen=set();moves=0
for scene_index,(s,weather,h0,h1,label,topic,topic_label) in enumerate(scenes):
    line,reply=exchange(topic)
    base,static=scenery(w,s)
    for f in range(per):
        if f%5==0:w.step()
        t=(scene_index*per+f)/fps;blend=(f%5+1)/5;hour=h0+(h1-h0)*f/(per-1);tint,lamp=light(s,hour,weather)
        vx,vy=center(v.x,v.y);left=round(vx-WID/2-20+12*math.sin(t*.22));top=round(vy-HEI/2-26+10*math.cos(t*.18));left=max(0,min(W*32-WID,left));top=max(0,min(H*32-HEI,top))
        view=base.crop((left,top,left+WID,top+HEI));dynamic=[]
        if weather=='rain':
            fx=Image.new('RGBA',view.size);d=ImageDraw.Draw(fx)
            for i in range(24):
                h=hash32(i,v.id,24017);cx=v.x+h%15-7;cy=v.y+(h>>8)%15-7
                if not(0<=cx<W and 0<=cy<H) or w.tiles[cy][cx]!='grass':continue
                x,y=center(cx,cy);x+=(h>>16)%19-9-left;y+=(h>>22)%19-9-top
                d.ellipse((x-9,y-3,x+9,y+4),fill=(79,122,135,110));d.line((x-5,y-1,x+6,y-1),fill=(194,219,225,100));r=1+int(((t*.9+i*.21)%1)*5);d.ellipse((x-r,y-r//2,x+r,y+r//2),outline=(198,220,229,95))
            view=Image.alpha_composite(view,fx)
        for p in w.people:
            if p.id in pair_ids:continue
            dx=p.x-p.prev[0];dy=p.y-p.prev[1];moving=bool(dx or dy)
            if moving:dirs[p.id]=2 if dx<0 else 3 if dx>0 else 1 if dy<0 else 0
            if p.action=='rest' and not p.path:continue
            x=(p.prev[0]+dx*blend)*32+16+(p.id%5-2)*2.5;y=(p.prev[1]+dy*blend)*32+16+((p.id//5)%5-2)*2.2
            f0=1+(int(t*7+p.id)&1) if moving else int(t*3+p.id)&1 if p.action in ('farm','gather') else 0
            atlas=WCl[0] if s==3 else WCl[1] if weather=='rain' else N
            sprite=atlas[job[p.job]][dirs.get(p.id,0)*3+f0];scale=.55 if p.job=='child' else .75
            sprite=sprite.resize((round(16*scale),round(24*scale)),Image.Resampling.NEAREST);dynamic.append((int(y),int(x),sprite,round(8*scale),round(21*scale)))
            if left<x<left+WID and top<y<top+HEI:seen.add(p.id);moves+=int(moving)
        # Scripted approach and conversation; other characters use legacy routes.
        mx,my=center(*cell);my+=6
        approach=max(0,1-f/11);depart=max(0,(f-51)/8)
        atlas=WCl[0] if s==3 else WCl[1] if weather=='rain' else N
        for i,p in enumerate(pair):
            sign=-1 if i==0 else 1;x=mx+sign*(11+24*approach+20*depart);y=my
            direction=(3 if sign<0 else 2) if depart==0 else (2 if sign<0 else 3)
            frame=1+(f//2%2) if approach>0 or depart>0 else 0
            spr=atlas[job[p.job]][direction*3+frame].resize((12,18),Image.Resampling.NEAREST)
            dynamic.append((round(y),round(x),spr,6,16))
        for y,x,im,ox,oy in sorted(static+dynamic,key=lambda item:item[0]):
            xx=x-ox-left;yy=y-oy-top
            if xx>=WID or yy>=HEI or xx+im.width<0 or yy+im.height<0:continue
            view.alpha_composite(im,(xx,yy))
        fx=Image.new('RGBA',view.size);d=ImageDraw.Draw(fx);wind={'fog':.06,'clear':.3,'rain':.55,'snow':.4}[weather];houses=[]
        for vv in w.villages:
            for b in vv.buildings:
                if b.kind not in ('house','workshop','hall'):continue
                x,y=center(b.x,b.y);x-=left;y-=top
                if x<-90 or x>WID+90 or y<-80 or y>HEI+90:continue
                houses.append((x,y))
                if b.kind=='hall':continue
                for j in range(3):
                    age=(t*.33+j/3)%1;xx=x+8+age*(7+wind*24);yy=y-57-age*22;r=1+age*2;d.ellipse((xx-r,yy-r,xx+r,yy+r),fill=(225,223,206,int((1-age)*75)))
        view=Image.alpha_composite(view,fx);arr=np.asarray(view.convert('RGB'),dtype=np.float32)*np.asarray(tint,dtype=np.float32);view=Image.fromarray(np.uint8(np.clip(arr,0,255))).convert('RGBA')
        gl=Image.new('RGBA',view.size)
        for x,y in houses:
            a=lamp*(.82+.1*math.sin(t*.8+x));glow_layer(gl,(x,y-6),(86,68),(255,150,69),a*.27)
            for ox in (-9,10):glow_layer(gl,(x+ox,y-17),(28,28),(255,173,71),a*.72)
        black=Image.new('RGB',view.size);black.paste(gl.convert('RGB'),mask=gl.getchannel('A'));view=ImageChops.add(view.convert('RGB'),black).convert('RGBA')
        fx=Image.new('RGBA',view.size);d=ImageDraw.Draw(fx)
        if weather=='fog':
            for i in range(5):
                x=WID*(i*.25-.2)+math.sin(t*.19+i)*WID*.15;y=HEI*(.12+i*.19)+math.sin(t*.12+i)*HEI*.08
                glow_layer(fx,(x+WID*.425,y+HEI*.3),(round(WID*.85),round(HEI*.6)),(211,229,229),.16)
        for i in range(260):
            h=hash32(i,24017,107);rx=h%65521/65521;ry=(h>>16)%65521/65521
            if weather=='rain' and i<165:
                x=(rx*WID+t*(35+wind*110))%WID;y=(ry*HEI+t*300)%HEI;d.line((x,y,x+7,y+16),fill=(196,227,255,84),width=1)
            if weather=='snow' and i<125:
                x=(rx*WID+t*(8+wind*20)+12*(1+math.sin(t*.8+i)))%WID;y=(ry*HEI+t*(14+rx*16))%HEI;r=1.4 if rx>.7 else .7;d.ellipse((x-r,y-r,x+r,y+r),fill=(248,252,255,160))
        if s==2:
            for i in range(32):
                h=hash32(i,24017,203);x=(h%8192/8192*WID+t*(12+wind*45))%WID;y=((h>>13)%8192/8192*HEI+t*15+math.sin(t*1.1+i)*6)%HEI;d.rectangle((x,y,x+2,y+1),fill=(232,140,61,162))
        if s==1 and lamp>.6:
            for i in range(24):
                h=hash32(i,24017,305);x=h%8192/8192*WID+math.sin(t*.47+i)*10;y=(h>>13)%8192/8192*HEI+math.cos(t*.51+i)*7;a=round(45+120*max(0,math.sin(t*1.5+i*1.71))**2);d.ellipse((x-1,y-1,x+1,y+1),fill=(248,255,143,a))
        view=Image.alpha_composite(view,fx);d=ImageDraw.Draw(view)
        if 11<=f<=51:
            ax=mx-left;ay=my-top
            texts=[pair[0].name+": "+line,pair[1].name+": "+reply]
            def wrap(text,max_width=278):
                result=[];current=''
                for word in text.split():
                    candidate=(current+' '+word).strip()
                    if current and d.textlength(candidate,font=body)>max_width:result.append(current);current=word
                    else:current=candidate
                if current:result.append(current)
                return result
            wraps=[wrap(text) for text in texts];bw=300;bh=28+15*sum(len(group) for group in wraps)+6
            bx=round(max(10,min(WID-bw-10,ax-bw/2)));by=round(max(28,ay-bh-24))
            d.rounded_rectangle((bx+2,by+3,bx+bw+2,by+bh+3),radius=8,fill='#24312b')
            d.rounded_rectangle((bx,by,bx+bw,by+bh),radius=8,fill='#20342f',outline='#b9c5a3',width=1)
            d.polygon([(ax-5,by+bh-1),(ax+5,by+bh-1),(ax,by+bh+7)],fill='#20342f');d.text((bx+11,by+6),topic_label,font=heading,fill='#d7c48f')
            yy=by+24
            for j,group in enumerate(wraps):
                for text in group:d.text((bx+11,yy),text,font=body,fill='#f8ecd6' if j==0 else '#b7d7ca');yy+=15
        d.rectangle((0,0,WID-1,22),fill='#20312f');d.text((8,4),'WILLOW VALLEY / LIVING STORIES',font=font,fill='#eee0c4');d.text((WID-172,5),'ВИЗУАЛЬНЫЙ ТЕСТ · СЦЕНКА',font=small,fill='#abc4b4')
        d.rectangle((0,HEI-24,WID-1,HEI-1),fill='#20312f');d.text((8,HEI-20),label,font=font,fill='#eee0c4');d.text((WID-162,HEI-20),'Демонстрация реплик',font=small,fill='#abc4b4')
        rgb=view.convert('RGB').resize((WID*2,HEI*2),Image.Resampling.NEAREST);video.stdin.write(rgb.tobytes())
        if f==per//2:rgb.save(OUT/f'Willow_Valley_v040_scene_{scene_index+1}.png')
        if f%2==0:frames.append(view.convert('RGB').quantize(colors=160,method=Image.Quantize.MEDIANCUT))
video.stdin.close();assert video.wait()==0
frames[0].save(OUT/'Willow_Valley_v040_preview.gif',save_all=True,append_images=frames[1:],duration=167,loop=0,optimize=False,disposal=2)
assert seen and moves>0;print('visible residents',len(seen),'movement observations',moves,'frames',len(frames))
