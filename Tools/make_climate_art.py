from PIL import Image, ImageDraw
from pathlib import Path
import math,random
OUT=Path(__file__).resolve().parents[1]/'assets'/'art'
PALETTES=[('#524b3e','#4b694b','#72945b','#a4bc76','#d0a4a4'),('#4f4033','#365942','#507c49','#82a760','#a3bf76'),('#554237','#7c573d','#b17742','#d2a153','#ebc47c'),('#604b42','#68776d','#a1b6b1','#d3dfdc','#edf2e8')]
img=Image.new('RGBA',(192,288))
for s in range(4):
    for i in range(3):
        rng=random.Random(21+i);im=Image.new('RGBA',(64,72));d=ImageDraw.Draw(im);b,a,c,e,f=PALETTES[s]
        d.ellipse((13,56,52,67),fill=(30,44,34,55));d.polygon([(28,62),(29,33),(25,23),(31,27),(35,20),(34,47),(37,62)],fill=b)
        d.line((30,59,31,34),fill='#9c7e5b',width=2)
        for k,(x,y,r) in enumerate([(23,35,13),(40,33,13),(30,21,16),(17,22,9),(43,18,10),(32,37,15)]):
            x+=i-1;y-=i*3;r+=i
            d.ellipse((x-r,y-r,x+r,y+r),fill=a)
            d.ellipse((x-r+1,y-r+1,x+r-3,y+r-4),fill=c)
            d.ellipse((x-r+3,y-r+2,x+r-6,y+r-8),fill=e)
            for _ in range(34):
                xx=rng.randrange(x-r+2,x+r-1);yy=rng.randrange(y-r+1,y+r-1)
                if (xx-x)**2+(yy-y)**2<(r-2)**2:
                    d.rectangle((xx,yy,xx+rng.choice([0,1,2]),yy),fill=rng.choice([a,c,e,f if s!=1 else e]))
        img.paste(im,(i*64,s*72))
img.save(OUT/'foliage.png')
size=96;im=Image.new('RGBA',(size,size));px=im.load()
for y in range(size):
    for x in range(size):
        r=math.hypot((x+.5-size/2)/(size/2),(y+.5-size/2)/(size/2));a=int(255*max(0,1-r*r)**3)
        px[x,y]=(255,255,255,a)
im.save(OUT/'glow.png')
# Two weather wardrobes, preserving the existing 16x24 walking atlas and anchors.
base=Image.open(OUT/'people.png').convert('RGBA');clothes=Image.new('RGBA',(192,288))
for wet in range(2):
    for j in range(6):
        for direction in range(4):
            for frame in range(3):
                x=(direction*3+frame)*16;y=j*24;im=base.crop((x,y,x+16,y+24));d=ImageDraw.Draw(im);b=1 if frame==1 else 0
                hood=['#bc8754','#658176','#74879c','#a6715b','#897496','#bc8f80'][j]
                edge=tuple(int(hood[k:k+2],16)*2//3 for k in (1,3,5))
                d.rectangle((4,4-b,11,5-b),fill=edge);d.rectangle((5,3-b,10,4-b),fill=hood)
                d.rectangle((4,6-b,4,9-b),fill=hood);d.rectangle((11,6-b,11,9-b),fill=edge)
                if direction==1:d.rectangle((5,5-b,10,9-b),fill=hood)
                if wet==0:
                    d.rectangle((4,9-b,11,10-b),fill='#d5c8ad');d.rectangle((9,10-b,10,13-b),fill='#d5c8ad')
                else:
                    d.rectangle((4,10-b,11,11-b),fill=hood);d.rectangle((4,12-b,4,16-b),fill=edge);d.rectangle((11,12-b,11,16-b),fill=edge)
                clothes.paste(im,(x,y+wet*144))
clothes.save(OUT/'people_weather.png')
