"""Original pixel sprites for construction and tools; development only."""
from PIL import Image, ImageDraw
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]/'assets'/'art'
props=Image.open(ROOT/'props.png').convert('RGBA')

def building(kind,stage,season):
    im=Image.new('RGBA',(64,72));d=ImageDraw.Draw(im)
    d.ellipse((8,54,59,68),fill=(29,43,37,65))
    if kind==0:
        # Gravel and timber piles. Foundation matches completed cottages.
        d.polygon([(14,56),(23,49),(58,49),(49,65),(14,65)],fill='#635f53')
        d.polygon([(15,54),(24,47),(57,47),(49,60),(15,60)],fill='#b3a28a')
        for x in range(17,48,6):d.rectangle((x,57,x+3,60),fill='#8d8475')
        d.line((15,53,48,53,57,46),fill='#d5c6a2',width=2)
        for j in range(3):
            y=60+j*2;d.line((5,y,19,y-1),fill='#795039',width=2);d.line((6,y-1,18,y-2),fill='#bf955a');d.point((19,y-1),fill='#e6bd7c')
        if stage>=1:
            if stage==2:
                d.polygon([(15,35),(24,28),(57,28),(57,53),(49,60),(15,60)],fill='#c4ac80')
                d.rectangle((16,36,48,59),fill='#e6d2a5');d.polygon([(49,35),(57,28),(57,53),(49,60)],fill='#9e8766')
                d.rectangle((28,45,35,59),fill='#665143');d.rectangle((19,42,25,49),fill='#55554e');d.rectangle((39,42,45,49),fill='#55554e')
            for x,y in [(15,59),(32,59),(49,59),(57,52)]:
                d.line((x,y,x,y-25),fill='#664637',width=3);d.line((x+1,y,x+1,y-25),fill='#ae8052')
            d.line((15,35,49,35,57,28,24,28,15,35),fill='#80573b',width=3)
            for x in (15,32):d.line((x,36,x+16,56),fill='#926640',width=2)
            d.line((15,35,32,15,49,35),fill='#81583e',width=3);d.line((32,15,41,8,57,28),fill='#916746',width=2);d.line((49,35,57,28),fill='#694b35',width=2)
            if stage==2:
                d.polygon([(15,35),(32,15),(41,8),(24,28)],fill='#a56449');d.polygon([(32,15),(49,35),(57,28),(41,8)],fill='#764d40')
                for y in (19,24,29):d.line((max(16,32-(y-15)),y,35+(y-19)//2,y),fill='#ca8b61')
                d.line((54,42,54,61),fill='#b18a59',width=2);d.line((60,38,60,59),fill='#89623e',width=2)
                for y in range(43,60,5):d.line((54,y,60,y-2),fill='#cba675',width=2)
    else:
        # Ground preparation, beds/fountain base, planted rows or finishing plants.
        d.rectangle((14,38,50,62),fill='#6e5039');d.rectangle((16,40,48,60),fill='#9a7650')
        for x in (14,50):d.line((x,39,x,62),fill='#d1ae76',width=2)
        if stage>=1:
            for y in range(43,60,5):d.line((18,y,46,y),fill='#624731',width=2)
        if stage>=2:
            if kind==1:
                for y in range(43,60,5):
                    for x in range(20,46,6):d.line((x,y,x+1,y-3),fill='#a5b86b',width=2)
            else:
                d.ellipse((25,44,39,57),fill='#8e9385');d.ellipse((27,46,37,55),fill='#659ca5');d.rectangle((31,42,33,51),fill='#c7c4ab')
                for x,y in [(20,45),(44,45),(20,57),(44,57)]:d.ellipse((x-2,y-2,x+2,y+2),fill='#719655')
    if season==3:
        d.line((15,64,48,64),fill='#e2ece4',width=2)
        if kind==0 and stage==2:d.line((15,35,32,15,41,8),fill='#dbe8e5',width=2)
    return im
atlas=Image.new('RGBA',(64*9,72*4))
for s in range(4):
    for k in range(3):
        for stage in range(3):atlas.alpha_composite(building(k,stage,s),((k*3+stage)*64,s*72))
atlas.save(ROOT/'construction.png')

# Each tile is a tiny prop attached to an existing resident sprite, not a new character texture.
# Rows: axe, pickaxe, hoe, hammer, craft, food, logs, stone, crate. 4 frames: 2 right/2 left.
work=Image.new('RGBA',(24*4,24*9))
for kind in range(9):
    for frame in range(2):
        im=Image.new('RGBA',(24,24));d=ImageDraw.Draw(im)
        if kind<5:
            start=(16,13);end=(20,6) if frame==0 else (22,17)
            d.line((*start,*end),fill='#654733',width=2);d.line((*start,*end),fill='#ad8956')
            x,y=end
            if kind==0:d.polygon([(x-2,y-1),(x+2,y-3),(x+3,y+1),(x,y+3)],fill='#b4c3bf');d.point((x+2,y-2),fill='#e3e9d5')
            elif kind==1:d.line((x-3,y+1,x,y-2,x+3,y+1),fill='#c5cfcb',width=2)
            elif kind==2:d.line((x-2,y+1,x+2,y+1),fill='#acb8b2',width=2)
            else:d.rectangle((x-2,y-2,x+2,y),fill='#adb9b6' if kind==3 else '#d2ac70');d.line((x-2,y-2,x+2,y-2),fill='#e4e8cc')
            if frame==1:
                d.point((23,18),fill='#e9cb8d');d.point((21,20),fill='#d6ad70')
        else:
            y=13-(frame==1)
            if kind==6:
                for j in range(3):d.rectangle((14,y+j*2,22,y+1+j*2),fill='#855b3e');d.point((22,y+j*2),fill='#d8b177')
            elif kind==7:
                d.polygon([(14,y+4),(15,y),(19,y-1),(23,y+2),(22,y+5)],fill='#99aaa3');d.line((15,y,19,y-1,23,y+2),fill='#c5d0c5')
            else:
                d.rectangle((14,y+1,22,y+6),fill='#785b3c');d.line((15,y+2,21,y+2),fill='#c59961');d.line((15,y+5,21,y+5),fill='#ad8553')
                if kind==5:
                    for x in (15,18,21):d.ellipse((x-1,y-2,x+1,y+1),fill='#c6bd62')
        work.alpha_composite(im,(frame*24,kind*24));work.alpha_composite(im.transpose(Image.Transpose.FLIP_LEFT_RIGHT),((frame+2)*24,kind*24))
work.save(ROOT/'work.png')
assert all(atlas.crop((i*64,j*72,(i+1)*64,(j+1)*72)).getbbox() for i in range(9) for j in range(4))
assert all(work.crop((i*24,j*24,(i+1)*24,(j+1)*24)).getbbox() for i in range(4) for j in range(9))
print('36 construction and 36 tool/cargo regions generated')
# Resource feedback: cut stumps, young trees, exhausted stone and small boulders.
resources=Image.new('RGBA',(64*4,72*4))
for s in range(4):
    for k in range(4):
        im=Image.new('RGBA',(64,72));d=ImageDraw.Draw(im);d.ellipse((18,57,47,68),fill=(35,50,39,55))
        if k==0:
            d.polygon([(26,61),(27,53),(37,53),(39,61),(34,65),(26,64)],fill='#765139');d.ellipse((26,50,38,56),fill='#bf9764');d.ellipse((29,51,35,54),outline='#9d7049');d.line((25,64,20,66),fill='#705339',width=2);d.line((38,64,43,66),fill='#705339',width=2)
        elif k==1:
            d.rectangle((30,44,33,63),fill='#856242');d.polygon([(32,30),(44,53),(39,53),(46,59),(18,59),(24,53),(20,53)],fill='#42654c');d.polygon([(32,31),(24,50),(32,48),(38,55),(21,57),(32,57),(41,55)],fill='#789661' if s!=3 else '#c4d6c8')
        else:
            for x,y,r in ([(25,62,3),(36,63,4),(40,59,2)] if k==2 else [(23,62,5),(37,59,8),(44,63,4)]):
                d.polygon([(x-r,y),(x-r,y-r),(x,y-r-2),(x+r,y-r//2),(x+r,y),(x,y+2)],fill='#788980');d.line((x-r,y-r,x,y-r-2,x+r,y-r//2),fill='#bdc3ad',width=2)
        if s==3:d.line((24,65,39,65),fill='#e4ece4',width=2)
        resources.alpha_composite(im,(k*64,s*72))
resources.save(ROOT/'resources.png')
print('16 resource-state regions generated')
