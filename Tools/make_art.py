"""Original reproducible pixel art. Development tool only; game needs no Python."""
from PIL import Image, ImageDraw
from pathlib import Path
import random, math
OUT=Path(__file__).resolve().parents[1]/'assets'/'art'; OUT.mkdir(parents=True,exist_ok=True)
SEASONS=[('#82a667','#759559','#a3be75'),('#789b58','#638a4d','#92b469'),('#9f9a59','#898447','#bdb16c'),('#c3d3ce','#a7bcb6','#e2e8df')]

def shade(c,k):
    if isinstance(c,str): c=tuple(int(c[i:i+2],16) for i in (1,3,5))
    return tuple(max(0,min(255,int(x*k))) for x in c)
def rect(d,b,c): d.rectangle(b,fill=c)
def poly(d,p,c): d.polygon(p,fill=c)
def shadow(d,x,y,rx,ry):
    d.ellipse((x-rx,y-ry,x+rx,y+ry), fill=(34,52,45,70))
def grass(s,i):
    rng=random.Random(s*100+i); a,b,c=SEASONS[s]; im=Image.new('RGBA',(32,32),a);d=ImageDraw.Draw(im)
    if i==6:
        rect(d,(0,0,31,31),'#528b91');
        for _ in range(30):
            x=rng.randrange(32);y=rng.randrange(32);d.line((x,y,min(31,x+rng.randrange(2,7)),y),fill=rng.choice(['#629fa1','#477c86','#75afb0']))
        return im
    if i==7:
        rect(d,(0,0,31,31),'#966c48');
        for x in range(0,32,6):
            rect(d,(x,3,x+4,28),rng.choice(['#b78b57','#c59a65','#ac8050']));d.line((x,4,x,27),fill='#73583f')
            for y in (5,25):rect(d,(x+2,y,x+2,y),'#63513c')
        rect(d,(0,0,31,2),'#d2b480');rect(d,(0,29,31,31),'#785d41');return im
    if i==5: a,b,c='#c5b58a','#b3a275','#ded0a1'
    elif i==4: a,b,c=shade(a,.88),shade(b,.91),shade(c,.9)
    rect(d,(0,0,31,31),a)
    for _ in range(125):
        x=rng.randrange(32);y=rng.randrange(32);rect(d,(x,y,min(31,x+rng.choice([0,0,1,2])),y),rng.choice([shade(a,.95),shade(a,1.035),shade(a,.91)]))
    for _ in range(7 if i!=5 else 2):
        x=rng.randrange(2,30);y=rng.randrange(3,30);d.line((x-1,y-1,x,y,x+1,y-2),fill=b);rect(d,(x,y,x,y),c)
    if i in (2,3) and s!=3:
        for _ in range(2):
            x=rng.randrange(3,29);y=rng.randrange(3,29);rect(d,(x,y,x,y+2),'#526d45');rect(d,(x-1,y-1,x+1,y),rng.choice(['#e1d494','#ecd5c6','#cc8e77']))
    return im

def pine(s,i):
    rng=random.Random(100+s*7+i);im=Image.new('RGBA',(64,72));d=ImageDraw.Draw(im);x=31;foot=62
    shadow(d,x+4,foot,16,6);rect(d,(x-2,foot-14,x+3,foot),'#76553b');rect(d,(x-2,foot-14,x-1,foot-1),'#ac8456')
    h=[44,51,58][i]; top=foot-h; cols=['#284e43','#386752','#4d825d','#689b69']
    if s==2:cols=['#3a5141','#536d43','#718850','#94a16a']
    if s==3:cols=['#355b53','#48796b','#6d9b88','#a1c4b4']
    for j in range(4):
        # lower boughs first, with irregular stepped edges
        cy=foot-10-j*(h-16)//4; w=16-j*3
        p=[(x,cy-22),(x+w,cy),(x+w-4,cy-1),(x+w-1,cy+4),(x+2,cy+5),(x-w+1,cy+2),(x-w+4,cy-1),(x-w,cy)]
        poly(d,p,cols[0]);poly(d,[(x,cy-22),(x-3,cy-5),(x-w+3,cy+1),(x-1,cy+2),(x+w-6,cy)],cols[1]);poly(d,[(x,cy-21),(x-3,cy-8),(x-w+6,cy-2),(x-4,cy-1),(x+3,cy-4)],cols[2]);
        for _ in range(10):
            a=rng.randrange(-max(2,w//2),max(3,w//2)); b=rng.randrange(-6,2);rect(d,(x+a,cy+b,x+a+1,cy+b),rng.choice(cols[1:]))
        if s==3:poly(d,[(x,cy-20),(x-4,cy-8),(x-8,cy-5),(x-3,cy-4),(x+1,cy-7),(x+5,cy-5)],'#e0e7dd')
    return im

def stone(s):
    im=Image.new('RGBA',(64,72));d=ImageDraw.Draw(im);shadow(d,33,62,16,5)
    for x,y,w,h in [(18,60,12,12),(33,61,16,18),(44,62,9,9)]:
        poly(d,[(x-w//2,y),(x-w//2-2,y-h//2),(x-2,y-h),(x+w//2,y-h+4),(x+w//2+1,y-2),(x+2,y+2)],'#53645d');poly(d,[(x-w//2,y-h//2),(x-2,y-h),(x+w//2,y-h+4),(x+1,y-5)],'#a4b0a0');poly(d,[(x-w//2,y-h//2),(x+1,y-5),(x+2,y+1),(x-w//2,y)],'#78887c');d.line((x-2,y-h,x-6,y-h//2),fill='#d3d3b8')
        if s==3:d.line((x-w//2,y-h//2,x-2,y-h,x+w//2,y-h+4),fill='#e3ece6',width=2)
    return im

def house(s,i):
    rng=random.Random(144+i);im=Image.new('RGBA',(64,72));d=ImageDraw.Draw(im)
    # timber-frame cottage with asymmetric roof planes, chunky shingle pixels, stone plinth.
    hall=i==7;work=i==8; w=23 if hall else 18;x=32;y=61;left=x-w;right=x+w;top=30 if hall else 35;rise=22 if hall else 20;dx=9;dy=-7
    shadow(d,x+5,y,24 if hall else 21,6)
    wall='#e4d0a0'; timber='#62483d';side='#a99778'; roof=['#a85d46','#57768b','#b98a44','#906753','#6d7880'][i-4];rd=shade(roof,.64);rm=shade(roof,.83);rl=shade(roof,1.15)
    poly(d,[(left,top),(left+dx,top+dy),(right+dx,top+dy),(right+dx,y+dy),(right,y),(left,y)],timber)
    poly(d,[(right,top),(right+dx,top+dy),(right+dx,y+dy),(right,y)],side)
    rect(d,(left+1,top+1,right-1,y-2),wall);rect(d,(left,y-4,right,y),'#938e7c');poly(d,[(right,y-4),(right+dx,y+dy-4),(right+dx,y+dy),(right,y)],'#6f786e')
    # timber framing, window, door, plank seams
    for a in [left+2,x,right-2]:rect(d,(a,top,a+1,y-4),timber)
    rect(d,(left,top+3,right,top+5),timber);rect(d,(left,y-8,right,y-6),timber)
    for a,b in [(left+3,x-2),(x+2,right-3)]: d.line((a,top+7,b,y-9),fill=timber,width=2)
    for a in [left+5,right-11]:
        rect(d,(a,top+8,a+6,top+15),'#5b4c42');rect(d,(a+1,top+9,a+5,top+14),'#e7b86d');d.line((a+3,top+9,a+3,top+14),fill='#795d47');d.line((a+1,top+12,a+5,top+12),fill='#795d47');rect(d,(a-1,top+15,a+7,top+16),'#8e7959')
    rect(d,(x-4,y-14,x+4,y-3),'#51423b');rect(d,(x-3,y-13,x+3,y-4),'#916b47');d.line((x,y-13,x,y-4),fill='#74543b');rect(d,(x+2,y-8,x+2,y-7),'#dabb79');rect(d,(x-5,y-2,x+5,y),'#c8b89c')
    for a in [right+2,right+6]:d.line((a,top-1,a,y-6),fill='#77624d')
    # Gable and roof as two polygons. Rear slope dark, front slope textured.
    ridge=(x,top-rise); rear=(x+dx,top-rise+dy);le=(left-3,top+1);re=(right+3,top+1);rr=(right+dx+3,top+dy+1)
    poly(d,[le,ridge,re],rd);poly(d,[le,(x,top-rise+5),re],wall);d.line((left,top,x,top-rise+4,right,top),fill=timber,width=2);d.line((x,top-rise+5,x,top),fill=timber,width=2)
    poly(d,[ridge,re,rr,rear],rd)
    # left roof plane forms sloped visible textured quadrilateral
    backleft=(left+dx-3,top+dy+1);poly(d,[le,ridge,rear,backleft],roof)
    # shade shingles using polygons clipped to roof mask
    mask=Image.new('1',(64,72));md=ImageDraw.Draw(mask);md.polygon([le,ridge,rear,backleft],fill=1)
    sh=Image.new('RGBA',(64,72));sd=ImageDraw.Draw(sh)
    for yy in range(top-rise+dy,top+3,4):
        sd.line((0,yy,63,yy),fill=rm)
        for xx in range(-4,64,5):
            xx+=2 if yy%8 else 0;rect(sd,(xx,yy+1,xx+3,yy+2),rng.choice([roof,rl,rm]));rect(sd,(xx+4,yy+1,xx+4,yy+3),rd)
    im.paste(sh,(0,0),Image.composite(sh.getchannel('A'),Image.new('L',(64,72)),mask));d=ImageDraw.Draw(im)
    # visible far plane shingle strokes
    for j in range(1,6):
        t=j/6;ax=ridge[0]+(re[0]-ridge[0])*t;ay=ridge[1]+(re[1]-ridge[1])*t;d.line((int(ax),int(ay),int(ax+dx),int(ay+dy)),fill=rm)
    d.line((ridge[0],ridge[1],rear[0],rear[1]),fill=rl,width=2);d.line((le[0],le[1],ridge[0],ridge[1],re[0],re[1]),fill=rd,width=2)
    rect(d,(x+5,top-rise-8,x+10,top-rise+7),'#7c6860');rect(d,(x+5,top-rise-8,x+6,top-rise+6),'#ba9181');rect(d,(x+4,top-rise-9,x+11,top-rise-7),'#5e514b');
    if hall:
        d.line((x-3,top-rise,x-3,top-rise-12),fill='#5c493d',width=1);poly(d,[(x-3,top-rise-12),(x+9,top-rise-10),(x-3,top-rise-6)],'#d7b366')
    if work:rect(d,(right+4,y-10,right+9,y-5),'#545754');rect(d,(right+3,y-11,right+10,y-10),'#969a8e')
    # barrel and flowers at the base
    bx=left-1;rect(d,(bx-3,y-9,bx+3,y-2),'#9c7145');rect(d,(bx-2,y-10,bx+2,y-9),'#c39b65');d.line((bx-3,y-7,bx+3,y-7),fill='#5e5749');d.line((bx-3,y-4,bx+3,y-4),fill='#5e5749')
    if s==3:
        d.line((le[0],le[1],ridge[0],ridge[1],rear[0],rear[1]),fill='#dce8df',width=2)
    return im

def farm(s):
    im=Image.new('RGBA',(64,72));d=ImageDraw.Draw(im);shadow(d,32,62,17,4);rect(d,(16,38,47,62),'#79583d');rect(d,(17,39,46,61),'#947047');rng=random.Random(90+s)
    for y in range(41,62,5):
        d.line((18,y+2,45,y+2),fill='#674a37')
        for x in range(20,46,5):
            col=['#7fa451','#9fae59','#cead54','#aebdac'][s];d.line((x,y+1,x,y-2),fill=shade(col,.67));rect(d,(x-1,y-2,x+1,y),col);rect(d,(x,y-2,x,y-2),shade(col,1.25))
    return im

def market(s):
    im=Image.new('RGBA',(64,72));d=ImageDraw.Draw(im);shadow(d,32,62,19,5)
    for x in (15,48):rect(d,(x,34,x+2,62),'#624b37');rect(d,(x+1,34,x+1,61),'#ac8b60')
    rect(d,(17,48,47,59),'#9a704b');rect(d,(16,47,48,49),'#ceac73');
    for x in range(18,46,6):rect(d,(x,43,x+4,47),['#ad8357','#c69c58','#87975f'][x%3])
    for x in range(12,52,5):poly(d,[(x,32),(x+3,25),(x+8,25),(x+5,32),(x+5,38),(x,38)],'#d5ae70' if x%2==0 else '#9d594b')
    d.line((12,38,51,38),fill='#765140');return im

def garden(s):
    im=Image.new('RGBA',(64,72));d=ImageDraw.Draw(im);shadow(d,32,62,19,4);d.ellipse((14,35,50,64),fill='#a3936d');d.ellipse((17,38,47,61),fill=SEASONS[s][0]);d.ellipse((25,43,39,57),fill='#646e63');d.ellipse((27,45,37,54),fill='#75a9ac');rect(d,(31,42,33,50),'#bdc5af');
    for x,y in [(20,45),(43,45),(19,55),(44,55),(32,39),(32,60)]:rect(d,(x-1,y-1,x+1,y+1),'#c9897a' if x%2==0 else '#e6c76f')
    return im

def decor(s,i):
    im=Image.new('RGBA',(64,72));d=ImageDraw.Draw(im);rng=random.Random(s*100+i);shadow(d,32,62,8,3)
    if i==12:
        for x,y,r in [(27,58,5),(35,57,6),(32,53,6)]:d.ellipse((x-r,y-r,x+r,y+r),fill=SEASONS[s][1]);d.ellipse((x-r,y-r,x+r-2,y+r-3),fill=SEASONS[s][2]);
        if s!=3:
            for _ in range(6):x=rng.randrange(26,38);y=rng.randrange(51,59);rect(d,(x,y,x+1,y),'#d5b174')
    else:
        for x in (22,34,43):rect(d,(x,49,x+2,62),'#75563b');rect(d,(x,49,x+2,50),'#bb9566')
        for y in (52,57):rect(d,(22,y,45,y+1),'#9d7950')
    return im

def npc(job,dir,frame):
    im=Image.new('RGBA',(16,24));d=ImageDraw.Draw(im); colors=['#d7aa57','#598165','#8b96a5','#b2735b','#8e76a0','#cf9887'];c=colors[job];edge='#403e38'; skin=['#eac29a','#cf9e76','#b78363'][job%3];hair=['#684d3b','#5c4839','#716459'][job%3];b=1 if frame==1 else 0
    shadow(d,8,21,5,2)
    # 4 directions, 3 frames; all characters share a readable 8px body and 6px head.
    if dir in (0,1):
        rect(d,(5,15-b,10,18-b),edge);rect(d,(5,18-b,6,20-(frame==2)), '#514c44');rect(d,(9,18-b,10,20-(frame==1)), '#514c44');
        rect(d,(4,10-b,11,16-b),shade(c,.75));rect(d,(5,10-b,10,15-b),c);rect(d,(5,10-b,6,14-b),shade(c,1.18));rect(d,(3,11-b,4,14-b),skin);rect(d,(11,11-b,12,14-b),skin)
        rect(d,(5,4-b,10,9-b),hair);rect(d,(4,5-b,11,9-b),skin if dir==0 else hair);rect(d,(5,3-b,10,5-b),hair)
        if dir==0:rect(d,(6,7-b,6,7-b),edge);rect(d,(9,7-b,9,7-b),edge)
        if job==0:rect(d,(3,4-b,12,5-b),'#a57a46');rect(d,(5,2-b,10,4-b),'#e0bc74')
    else:
        rect(d,(5,15-b,10,18-b),edge);rect(d,(5+(frame==1),18-b,6+(frame==1),20),'#514c44');rect(d,(9-(frame==2),18-b,10-(frame==2),20),'#514c44');rect(d,(5,10-b,10,16-b),c);rect(d,(6,11-b,7,14-b),shade(c,1.18));rect(d,(4,11-b,5,14-b),skin);rect(d,(5,4-b,10,9-b),hair);rect(d,(4,5-b,8,9-b),skin);rect(d,(5,3-b,10,5-b),hair);rect(d,(5,7-b,5,7-b),edge)
        if job==0:rect(d,(3,4-b,12,5-b),'#a57a46');rect(d,(5,2-b,10,4-b),'#e0bc74')
        if dir==3:im=im.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
    return im

def main():
    ground=Image.new('RGBA',(8*32,4*32));props=Image.new('RGBA',(14*64,4*72));people=Image.new('RGBA',(12*16,6*24))
    for s in range(4):
        for i in range(8):ground.paste(grass(s,i),(32*i,32*s))
        for i in range(14):
            im=pine(s,i) if i<3 else stone(s) if i==3 else house(s,i) if i<9 else farm(s) if i==9 else market(s) if i==10 else garden(s) if i==11 else decor(s,i)
            props.paste(im,(64*i,72*s))
    for j in range(6):
        for d in range(4):
            for f in range(3):people.paste(npc(j,d,f),(16*(d*3+f),24*j))
    for im,name in [(ground,'ground'),(props,'props'),(people,'people')]:im.save(OUT/(name+'.png'))
if __name__=='__main__':main()
