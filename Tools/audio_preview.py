"""Illustrative mix over a previous visual test. Not a Godot gameplay recording."""
from pathlib import Path
import numpy as np
import subprocess, sys
from scipy.io.wavfile import read, write
ROOT=Path(__file__).resolve().parents[1]/'assets'/'audio'; OUT=Path(sys.argv[1]); OUT.mkdir(exist_ok=True)
SR=24000; duration=12; n=SR*duration;t=np.arange(n)/SR

def load(name):
    p=ROOT/name
    if p.suffix=='.ogg':
        raw=subprocess.check_output(['ffmpeg','-v','error','-i',str(p),'-f','f32le','-ac','2','-ar',str(SR),'-']);return np.frombuffer(raw,dtype='<f4').reshape(-1,2).astype(np.float64)
    sr,x=read(p);assert sr==SR
    return x.astype(np.float64)/32768

def ramp(points):return np.interp(t,[p[0] for p in points],[p[1] for p in points])[:,None]
x=load('valley_theme.ogg')[:n]*.88
for name,points in [('wind',[(0,.32),(5,.40),(6.5,.82),(8.5,.45),(10,.56),(12,.40)]),('river',[(0,.63),(3,.54),(6,.40),(9,.14),(12,.10)]),('rain',[(0,0),(5.8,0),(6.5,.85),(8.5,.65),(9.2,0),(12,0)]),('night',[(0,0),(3,0),(4,.65),(5.8,.40),(6.2,0),(12,0)])]:
    x+=load(name+'.ogg')[:n]*ramp(points)
# Hand placed sound cues for audibility, not simulated C# event timestamps.
for name,when,amp,pan in [('bird_0',.35,.55,-.55),('axe_1',1.1,.75,-.35),('step_0',1.68,.42,.25),('axe_0',2.03,.66,-.4),('farm_1',2.48,.60,.45),('build_0',3.58,.76,.38),('craft_2',5.05,.58,-.25),('step_1',6.4,.42,-.25),('step_2',7.1,.38,.25),('stone_1',8.25,.56,-.48),('axe_2',9.65,.59,.30),('step_0',10.5,.34,-.1),('craft_1',10.95,.44,.25)]:
    clip=load(name+'.wav');at=round(when*SR);length=min(len(clip),n-at);clip=clip[:length];x[at:at+length]+=clip[:,None]*np.array([(1-pan)**.5,(1+pan)**.5])*amp
x*=ramp([(0,0),(.35,1),(11.35,1),(12,0)])
x*=.81/max(np.max(np.abs(x)),.01)
assert np.max(np.abs(x))<.9 and np.isfinite(x).all()
write(OUT/'audio_mix.wav',SR,(x*32767).astype(np.int16))
print('Demo peak',round(20*np.log10(np.max(np.abs(x))),2),'dBFS; RMS',round(20*np.log10(np.sqrt(np.mean(x*x))),2),'dBFS')
