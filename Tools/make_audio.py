"""Original procedural sound library. Offline authoring only; not a game dependency."""
from pathlib import Path
import numpy as np
from scipy.signal import butter, sosfilt, fftconvolve
from scipy.io.wavfile import write
import subprocess

OUT=Path(__file__).resolve().parents[1]/'assets'/'audio'; OUT.mkdir(exist_ok=True)
SR=24000
rng=np.random.default_rng(1842)
def times(d): return np.arange(round(d*SR))/SR
def noise(d,lo,hi):
    x=rng.normal(0,1,len(times(d)))
    x=sosfilt(butter(2,[lo,hi],btype='bandpass',fs=SR,output='sos'),x)
    return x/(np.std(x)+1e-8)
def fade(x,d=.035):
    n=min(int(d*SR),len(x)//2)
    if n: x[:n]*=np.linspace(0,1,n);x[-n:]*=np.linspace(1,0,n)
    return x
def wav(name,x):
    assert np.isfinite(x).all()
    write(OUT/(name+'.wav'),SR,(np.clip(x,-.98,.98)*32767).astype(np.int16))
def ogg(name,x):
    wav(name,x)
    subprocess.run(['ffmpeg','-hide_banner','-loglevel','error','-y','-i',str(OUT/(name+'.wav')),'-c:a','libvorbis','-q:a','4',str(OUT/(name+'.ogg'))],check=True)
    (OUT/(name+'.wav')).unlink()
def periodic_noise(d,lo,hi):
    n=len(times(d));f=np.fft.rfftfreq(n,1/SR);spec=np.fft.rfft(rng.normal(0,1,n));spec*=((f/(lo+1))**2/(1+(f/(lo+1))**2))/(1+(f/(hi+1))**4);x=np.fft.irfft(spec,n);return x/(np.std(x)+1e-9)
def bed(name,d,lo,hi,level,mod):
    t=times(d);x=periodic_noise(d,lo,hi)*level*(.76+.16*np.sin(2*np.pi*mod*t/d)+.08*np.sin(2*np.pi*(mod+3)*t/d));ogg(name,np.column_stack([x, .80*x+.22*periodic_noise(d,lo,hi)*level]))
bed('river',24,180,2400,.055,5)
bed('wind',24,65,750,.053,3)
bed('rain',24,350,7800,.065,4)
# Quiet insects, no birds in winter or during storms; a periodic natural night bed.
t=times(24);x=np.zeros_like(t)
for k in range(5):
    phase=(t*(3+k/24)+k*.19)%1;env=np.maximum(0,np.sin(2*np.pi*phase))**7
    x+=.008*env*np.sin(2*np.pi*(2950+97*k)*t+.7*np.sin(2*np.pi*9*t))
x+=periodic_noise(24,150,1200)*.008
ogg('night',np.column_stack([x,np.roll(x,170)]))
# Impact textures are layered resonances, not samples taken from a recording.
def impact(d,low,hi,f,dec,amount):
    t=times(d);attack=np.minimum(1,t/.0025);env=np.exp(-t*dec)*attack
    return amount*(.55*noise(d,low,hi)*env+.45*np.sin(2*np.pi*f*t)*np.exp(-t*(dec*.7))*attack)
def add(buf,clip,sec):
    i=round(sec*SR);n=min(len(clip),len(buf)-i)
    if n>0:buf[i:i+n]+=clip[:n]
for v in range(3):
    x=impact(.55,160,3200,112+v*16,15,.48);x+=impact(.55,800,5000,270,43,.12);wav(f'axe_{v}',fade(x,.008))
    x=impact(.48,600,6000,530+v*83,26,.32);x+=impact(.48,130,1700,140,19,.16);wav(f'stone_{v}',fade(x,.006))
    x=np.zeros(len(times(.83)))
    for sec in (0,.22,.43):add(x,impact(.25,220,2900,185+v*12,25,.34),sec)
    wav(f'build_{v}',fade(x,.006))
    t=times(.75);x=impact(.75,1000,7600,900+v*90,33,.25)
    for f in (784,1175,1810):x+=.07*np.sin(2*np.pi*f*t)*np.exp(-t*8)*np.minimum(1,t/.003)
    wav(f'craft_{v}',fade(x,.006))
    t=times(.26);x=noise(.26,100,1100)*.14*np.exp(-t*22)*np.minimum(1,t/.005);wav(f'step_{v}',fade(x,.008))
    x=noise(.36,400,4600)*.10*np.sin(np.pi*times(.36)/.36)**2;wav(f'farm_{v}',fade(x,.012))
    x=np.zeros(len(times(1.5)))
    for j in range(3):
        d=.15+.025*j;t=times(d);f=1750+v*250+350*j;chirp=np.sin(2*np.pi*(f*t+1700*t*t+70*np.sin(t*24)*t))*np.sin(np.pi*t/d)**2*.095;add(x,chirp,.08+j*.24)
    wav(f'bird_{v}',fade(x))
# Original, non-lyrical 48-second music loop. Gentle plucked/piano timbres,
# slow broken seventh chords, spacious stereo, no hard beat.
D=48;N=round(D*SR);song=np.zeros((N,2));t=times(D)
def note(midi,d,amp,pan,kind):
    t=times(d);f=440*2**((midi-69)/12);attack=1-np.exp(-t*(44 if kind=='keys' else 8));env=attack*np.exp(-t*(1.8 if kind=='keys' else .55));y=np.zeros_like(t)
    for i,w in enumerate((1,.26,.10,.045),1):y+=w*np.sin(2*np.pi*f*i*(1+.00025*i)*t)*np.exp(-t*(i-1)*.35)
    y*=amp*env;return np.column_stack([y*np.sqrt((1-pan)/2),y*np.sqrt((1+pan)/2)])
def loopadd(buf,clip,sec):
    idx=(np.arange(len(clip))+round(sec*SR))%N
    np.add.at(buf,idx,clip)
chords=[[48,55,59,64],[45,52,55,60],[41,48,52,57],[43,50,57,60],[48,55,59,64],[45,52,55,62],[41,48,55,60],[43,50,55,59]]
melody=[[72,76,74],[72,69,67],[69,72,76],[74,72,67],[76,79,74],[72,76,69],[72,69,67],[71,74,67]]
for j,c in enumerate(chords):
    start=j*6
    for k,m in enumerate(c):loopadd(song,note(m,7,.036 if k else .050,-.18+k*.12,'pad'),start+k*.06)
    for k,m in enumerate([c[1]+12,c[2]+12,c[3]+12,c[2]+12]):loopadd(song,note(m,2.9,.052,.12 if k%2 else -.24,'keys'),start+.18+k*1.3)
    for k,m in enumerate(melody[j]):loopadd(song,note(m,3.7,.056,.22,'keys'),start+.9+k*1.8)
# Circular room reflections preserve continuity across the seam.
dry=song.copy()
for offset,gain in ((.085,.17),(.17,.10),(.29,.08),(.47,.055),(.73,.035)):
    song+=np.roll(dry[:,::-1],round(offset*SR),axis=0)*gain
song*=.82/(max(np.max(np.abs(song)),.82))
ogg('valley_theme',song)
print('Created',len(list(OUT.glob('*'))),'original sound assets')
