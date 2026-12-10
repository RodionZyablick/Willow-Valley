"""Mix audio for the visual harness, not the game's runtime sound engine."""
import sys,subprocess
from pathlib import Path
import numpy as np
from scipy.io.wavfile import read,write
p=Path(sys.argv[1]);out=Path(sys.argv[2]);root=Path(__file__).resolve().parents[1]/'assets/audio';sr=24000;length=10*sr
mix=np.zeros((length,2),np.float32)
for name,gain in [('valley_theme',.65),('wind',.31),('river',.19)]:
    raw=subprocess.check_output(['ffmpeg','-v','error','-i',str(root/(name+'.ogg')),'-f','f32le','-ac','2','-ar',str(sr),'-t','10','-']);a=np.frombuffer(raw,dtype='<f4').reshape(-1,2);mix[:len(a)]+=a*gain
for name,at,vol,pan in [('sheep_0',.85,.48,-.3),('hen_1',1.8,.5,.3),('sheep_2',2.65,.38,.1),('bird_0',3.55,.32,-.5),('fish_1',4.6,.52,.15),('bird_1',5.6,.32,.45),('sheep_1',7.2,.36,-.3),('hen_2',8.1,.30,.2)]:
    rate,a=read(root/(name+'.wav'));assert rate==sr and a.ndim==1;x=a.astype(np.float32)/32768*vol;idx=int(at*sr);n=min(len(x),length-idx);mix[idx:idx+n]+=x[:n,None]*np.array([1-pan*.4,1+pan*.4])
f=int(.35*sr);mix[:f]*=np.linspace(0,1,f)[:,None];mix[-f:]*=np.linspace(1,0,f)[:,None];assert np.isfinite(mix).all()
wav=p/'nature_demo.wav';write(wav,sr,(np.clip(mix,-.97,.97)*32767).astype(np.int16));subprocess.run(['ffmpeg','-v','error','-y','-i',str(p/'nature_silent.mp4'),'-i',str(wav),'-map','0:v','-map','1:a','-c:v','copy','-c:a','aac','-b:a','128k','-movflags','+faststart','-shortest',str(out)],check=True)
