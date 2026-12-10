"""Original low-resolution fauna atlas: 5 species, 5 poses, 2 directions."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageOps
ROOT=Path(__file__).resolve().parents[1]/'assets/art'

def animal(kind,pose):
    im=Image.new('RGBA',(24,20));d=ImageDraw.Draw(im)
    low=pose==4;headlow=pose==3;step=pose in (1,2);stride=1 if pose==1 else -1 if pose==2 else 0
    d.ellipse((3,14,21,18),fill=(35,42,36,85))
    if kind==0: # Sheep: layered wool and dark hooves.
        dy=2 if low else 0
        for x in (7,15):
            d.rectangle((x,12+dy,x+1,16 if low else 16+stride*(1 if x==7 else -1)),fill='#514a43')
        d.polygon([(3,8+dy),(5,5+dy),(8,4+dy),(11,5+dy),(14,4+dy),(18,6+dy),(19,11+dy),(16,14+dy),(5,13+dy),(3,11+dy)],fill='#a39d8c')
        d.polygon([(4,8+dy),(6,5+dy),(11,5+dy),(15,5+dy),(17,8+dy),(16,11+dy),(7,11+dy),(4,10+dy)],fill='#e5e2cd')
        d.line((6,6+dy,9,5+dy,12,6+dy),fill='#fff4dc');d.rectangle((10,8+dy,13,9+dy),fill='#c6c3b0')
        y=12 if headlow else 10 if low else 7
        d.rectangle((17,y,21,y+4),fill='#665b52');d.rectangle((17,y-1,18,y+1),fill='#9b8c77');d.point((20,y+1),fill='#272d29');d.point((19,y+4),fill='#9b8c77')
    elif kind==1: # Hen: little white body, rust comb, yellow beak.
        dy=2 if low else 0;y=13 if headlow else 9+dy
        d.line((11,13,11+stride,16),fill='#b58a51');d.line((14,13,14-stride,16),fill='#b58a51')
        d.polygon([(4,8+dy),(8,10+dy),(10,7+dy),(15,7+dy),(18,10+dy),(16,14+dy),(9,14+dy),(6,12+dy)],fill='#c3b9a4')
        d.ellipse((7,8+dy,16,13+dy),fill='#f3e5c8');d.line((8,10+dy,11,11+dy,13,10+dy),fill='#d3c2a0')
        d.rectangle((15,y-3,18,y+1),fill='#f0d8ac');d.rectangle((15,y-5,17,y-4),fill='#b65340');d.point((17,y-2),fill='#292d2c');d.line((19,y,20,y),fill='#dbad55')
    elif kind==2: # Deer, warm chestnut coat, tiny antlers.
        dy=3 if low else 0
        for x in (6,9,15,17):d.line((x,10+dy,x+stride*(1 if x%2 else -1),16 if not low else 16),fill='#644c39',width=1)
        d.polygon([(4,8+dy),(7,6+dy),(16,7+dy),(18,9+dy),(15,12+dy),(7,12+dy),(5,10+dy)],fill='#a77a53');d.line((7,7+dy,14,7+dy),fill='#d1a16b');d.line((4,8+dy,2,7+dy),fill='#c2ac84')
        y=12 if headlow else 8 if low else 4
        d.line((16,9+dy,18,y),fill='#b18960',width=3);d.rectangle((17,y,21,y+3),fill='#bc956b');d.point((20,y+1),fill='#302d2b');d.line((18,y,17,y-3),fill='#78563f');d.line((18,y-2,18,y-4,16,y-5),fill='#927154');d.line((19,y-1,21,y-3,21,y-4),fill='#927154')
    elif kind==3: # Hare: tiny body and two unmistakable ears.
        y=11 if low else 9;dy=1 if step and pose==1 else 0
        d.ellipse((6,9-dy,16,15-dy),fill='#9b8a70');d.ellipse((8,9-dy,14,13-dy),fill='#bda58a');d.rectangle((5,11-dy,7,13-dy),fill='#e1ceb0')
        d.ellipse((14,y-2,19,y+3),fill='#b7a083');d.line((15,y-2,15,y-6),fill='#9b8a70',width=2);d.line((17,y-2,18,y-7),fill='#b7a083',width=2);d.point((16,y-5),fill='#cba99b');d.point((18,y),fill='#342f29')
        d.line((10,15-dy,12+stride,15),fill='#665748')
    else: # Songbird: little blue-and-gold silhouette, hopping, foraging, resting.
        y=11 if headlow or low else 9;d.line((12,13,12+stride,16),fill='#9e805d')
        d.polygon([(5,y+3),(9,y+1),(10,y-1),(15,y-1),(18,y+1),(16,y+5),(11,y+5)],fill='#587a8a')
        d.polygon([(10,y+2),(14,y+1),(16,y+2),(15,y+5),(12,y+5)],fill='#d9b26d');d.rectangle((15,y-3,18,y),fill='#87a2a9');d.point((17,y-2),fill='#263333');d.point((19,y),fill='#ddae63')
        if step:d.line((10,y+1,8,y-2 if pose==1 else y+3),fill='#a0b9b4',width=2)
    return im
atlas=Image.new('RGBA',(240,100))
for kind in range(5):
    for pose in range(5):
        im=animal(kind,pose);atlas.alpha_composite(im,(24*pose,20*kind));atlas.alpha_composite(ImageOps.mirror(im),(24*(pose+5),20*kind))
atlas.save(ROOT/'animals.png')
# A trough marks a permanent feeding point; no large animal textures.
trough=Image.new('RGBA',(32,40*4))
for season in range(4):
    im=Image.new('RGBA',(32,40));d=ImageDraw.Draw(im);d.ellipse((3,30,29,38),fill=(38,42,30,90));d.rectangle((6,24,8,34),fill='#78553e');d.rectangle((24,23,26,33),fill='#78553e');d.polygon([(4,22),(26,19),(30,25),(8,28)],fill='#b58b58');d.polygon([(6,23),(25,20),(27,24),(8,26)],fill='#644d38');d.line((9,24,14,22,17,24,22,22),fill='#c5b66c',width=2);d.polygon([(8,28),(30,25),(28,31),(9,34)],fill='#8d6849');d.line((9,29,28,26),fill='#cf9e63');d.line((13,28,13,32),fill='#684c36');d.line((22,27,22,31),fill='#684c36')
    if season==3:d.line((4,22,26,19,30,25),fill='#e4eee9',width=2)
    trough.alpha_composite(im,(0,40*season))
trough.save(ROOT/'pasture.png')
tools=Image.new('RGBA',(96,48))
for kind in range(2):
    for phase in range(2):
        im=Image.new('RGBA',(24,24));d=ImageDraw.Draw(im)
        if kind==0: # feed basket and scattered grains
            d.arc((14,8,21,16),180,360,fill='#ad8c58',width=1);d.rectangle((13,13,21,18),fill='#967249');d.line((14,13,20,13),fill='#d8bb77');d.line((14,16,20,16),fill='#b28e5b');
            if phase: d.point((22,19),fill='#d9c17f');d.point((19,21),fill='#d9c17f')
        else:
            d.line((15,13,19,5,23,3+phase),fill='#c4a46d',width=1);d.line((23,3+phase,23,15+phase),fill='#d5ddd0');d.point((23,16+phase),fill='#bd745d')
        tools.alpha_composite(im,(phase*24,kind*24));tools.alpha_composite(ImageOps.mirror(im),((phase+2)*24,kind*24))
tools.save(ROOT/'nature_tools.png')
for name,size in [('animals.png',(240,100)),('pasture.png',(32,160)),('nature_tools.png',(96,48))]:
    assert Image.open(ROOT/name).size==size
print('50 animal poses, 4 troughs, 8 work overlays')
