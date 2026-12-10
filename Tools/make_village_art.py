"""Original seasonal 32x40 props, indexed by Core/DetailKind. Development only."""
from PIL import Image, ImageDraw
from pathlib import Path
root=Path(__file__).resolve().parents[1]/'assets'/'art'
atlas=Image.new('RGBA',(8*32,4*40))
for s in range(4):
    for k in range(8):
        im=Image.new('RGBA',(32,40));d=ImageDraw.Draw(im)
        snow=s==3;leaf=['#80a96a','#719653','#b59252','#98ad9f'][s]
        d.ellipse((4,31,28,37),fill=(26,44,35,52))
        if k==0: # short split-rail fence, with opening at the center of the plot
            for y in (23,28):
                d.polygon([(5,y),(27,y-1),(27,y+2),(5,y+3)],fill='#80583c');d.line((5,y,27,y-1),fill='#c39b62')
            for x in (5,25):
                d.polygon([(x-2,34),(x-2,18),(x,16),(x+2,18),(x+2,34)],fill='#654735');d.line((x-1,19,x-1,33),fill='#b78d57');d.point((x,17),fill='#e4c18b')
            if snow:d.line((5,23,27,22),fill='#e0edf2',width=2)
        elif k==1: # flower box
            d.polygon([(4,29),(24,29),(28,26),(27,34),(6,36)],fill='#79503a');d.rectangle((6,30,25,33),fill='#ab7746');d.line((6,31,25,31),fill='#d4a76d')
            for i,x in enumerate((8,12,17,21,25)):
                y=23+(i%3);d.line((x,29,x,y),fill='#436c45',width=2);d.point((x-1,27),fill=leaf)
                if not snow:
                    c=['#f3b0b8','#f0cf75','#b9b2df'][ (i+s)%3 ];d.rectangle((x-1,y-1,x+1,y+1),fill=c);d.point((x,y),fill='#fff0bb')
                else:d.point((x,y),fill='#c3d8d7')
            if snow:d.line((6,30,24,30),fill='#e6eff1',width=2)
        elif k==2: # bench
            for x in (7,24):d.rectangle((x,27,x+2,35),fill='#664937')
            d.polygon([(4,28),(25,28),(29,24),(8,24)],fill='#bd955f');d.line((5,28,25,28),fill='#e0bc82');d.line((6,31,25,31),fill='#825937',width=2)
            d.line((8,16,8,25),fill='#775139',width=2);d.line((27,16,27,25),fill='#775139',width=2)
            d.rectangle((7,17,28,22),fill='#a67949');d.line((7,17,28,17),fill='#dcba81');d.line((8,20,28,20),fill='#795638')
            if snow:d.line((7,17,28,17),fill='#e6eff1',width=2);d.line((8,24,27,24),fill='#e6eff1',width=2)
        elif k==3: # stone well with timber shingle roof
            d.ellipse((5,22,26,35),fill='#6c756c');d.rectangle((5,23,26,29),fill='#849083');d.ellipse((5,17,26,29),fill='#bbc2a9');d.ellipse((9,20,22,26),fill='#406b76');d.line((10,22,20,22),fill='#76a0ac')
            for x in (9,21):d.line((x,23,x,10),fill='#805b39',width=2);d.line((x,23,x,10),fill='#b9905a')
            d.line((6,30,25,30),fill='#b3bca5');d.line((13,30,13,33),fill='#596960');d.line((20,29,20,32),fill='#596960')
            d.polygon([(2,13),(12,3),(23,3),(30,12),(20,15)],fill='#69483d');d.polygon([(2,13),(12,3),(23,3),(15,13)],fill='#aa7354');d.polygon([(15,13),(23,3),(30,12),(20,15)],fill='#87543f');d.line((4,10,21,10),fill='#c78e62');d.line((8,6,24,6),fill='#c78e62')
            d.line((16,14,16,22),fill='#dbc18c');d.rectangle((14,22,18,25),fill='#9b7952')
            if snow:d.line((3,12,12,3,23,3,29,12),fill='#e7eff0',width=2)
        elif k==4: # lantern, glow rendered separately
            d.rectangle((13,16,17,34),fill='#624a37');d.line((14,18,14,32),fill='#9d7c4f');d.rectangle((11,33,19,35),fill='#777b65')
            d.rectangle((11,9,19,18),fill='#4c5149');d.rectangle((12,10,18,16),fill='#e4ad5c');d.rectangle((14,11,17,15),fill='#ffe8a1');d.line((15,9,15,17),fill='#ae824b');d.polygon([(10,9),(15,5),(20,9)],fill='#53594c');d.line((11,9,19,9),fill='#a39a71')
            if snow:d.line((11,8,15,5,19,8),fill='#e2edf0')
        elif k==5: # market crates and produce
            for x,y in [(5,22),(17,27)]:
                d.rectangle((x,y,x+11,y+8),fill='#745039');d.line((x+1,y+2,x+10,y+2),fill='#c7975c',width=2);d.line((x+1,y+6,x+10,y+6),fill='#aa784a');d.line((x+2,y+1,x+2,y+7),fill='#cfad79')
                d.polygon([(x,y),(x+3,y-3),(x+13,y-3),(x+11,y)],fill='#a4794a')
                if not snow:
                    for j in range(3):d.ellipse((x+2+j*3,y-4,x+4+j*3,y-2),fill=('#c58944' if s==2 else '#9bae6a'))
                else:d.line((x+3,y-3,x+12,y-3),fill='#dce8e9')
        elif k==6: # scarecrow
            d.line((16,12,16,34),fill='#8d693f',width=2);d.line((8,18,24,18),fill='#bfa36d',width=2)
            d.polygon([(11,16),(21,16),(23,25),(9,25)],fill='#9a7951');d.line((15,18,16,24),fill='#c6a577');d.rectangle((13,9,19,15),fill='#d5b47a');d.point((14,12),fill='#6f503a');d.point((18,12),fill='#6f503a');d.rectangle((9,8,23,10),fill='#ac8951');d.rectangle((13,5,19,8),fill='#cdad6c')
            if snow:d.line((10,8,22,8),fill='#ddebee')
        elif k==7: # firewood pile
            for row in range(3):
                for x in range(6+row*3,25-row*2,6):
                    y=31-row*5;d.rectangle((x,y-3,x+7,y+1),fill='#775139');d.line((x,y-3,x+6,y-3),fill='#a77b4e');d.ellipse((x+4,y-3,x+8,y+2),fill='#cba575');d.point((x+6,y-1),fill='#86603d')
            if snow:d.line((12,17,22,17),fill='#e3edf0',width=2)
        atlas.alpha_composite(im,(k*32,s*40))
atlas.save(root/'village_details.png')
assert all(atlas.crop((x*32,y*40,(x+1)*32,(y+1)*40)).getbbox() for x in range(8) for y in range(4))
print('32 seasonal prop regions')
