"""Illustrative sound mix for staged construction preview; not Godot event recording."""
from pathlib import Path
import numpy as np
import subprocess,sys,wave
root=Path(__file__).resolve().parents[1]/'assets'/'audio';out=Path(sys.argv[1]);sr=24000;n=sr*10

def load(name):
    raw=subprocess.check_output(['ffmpeg','-v','error','-i',str(root/name),'-f','f32le','-ac','2','-ar',str(sr),'-']);return np.frombuffer(raw,dtype='<f4').reshape(-1,2).astype(np.float64)
x=load('valley_theme.ogg')[:n]*.85+load('wind.ogg')[:n]*.32+load('river.ogg')[:n]*.22
for t in np.arange(1.1,7.5,.58):
    clip=load(f'build_{int(t*3)%3}.wav');at=round(t*sr);length=min(n-at,len(clip));x[at:at+length]+=clip[:length]*.38
for t in (0.35,3.2,6.15,8.6):
    clip=load('bird_0.wav' if t<1 else 'step_1.wav');at=round(t*sr);length=min(n-at,len(clip));x[at:at+length]+=clip[:length]*.27
x*=np.interp(np.arange(n)/sr,[0,.3,9.4,10],[0,1,1,0])[:,None];x*=.80/max(np.max(np.abs(x)),.01)
assert np.isfinite(x).all()
with wave.open(str(out/'work_mix.wav'),'wb') as f:f.setnchannels(2);f.setsampwidth(2);f.setframerate(sr);f.writeframes((x*32767).astype('<i2').tobytes())
