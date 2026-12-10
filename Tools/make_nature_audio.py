"""Original short synthetic animal and fishing effects (no samples)."""
from pathlib import Path
import numpy as np
from scipy.signal import butter,sosfilt
from scipy.io.wavfile import write
OUT=Path(__file__).resolve().parents[1]/'assets/audio';sr=24000;rng=np.random.default_rng(824)
for kind in ('sheep','hen','fish'):
    for i in range(3):
        dur={'sheep':.86,'hen':.54,'fish':.43}[kind]+i*.03;t=np.arange(round(sr*dur))/sr
        if kind=='sheep':
            f=200+i*13+34*np.sin(2*np.pi*3.1*t)-55*t;phase=2*np.pi*np.cumsum(f)/sr
            x=(np.sin(phase)+.34*np.sin(phase*2)+.17*np.sin(phase*3)+.08*np.sin(phase*5))*(.77+.23*np.sin(2*np.pi*10*t))
            env=np.minimum(1,t/.065)*np.minimum(1,(dur-t)/.19)
        elif kind=='hen':
            x=np.zeros_like(t)
            for k in range(3):
                q=t-(.05+k*.125);mask=(q>=0)&(q<.095);u=q[mask];x[mask]+=np.sin(2*np.pi*((760+i*45+120*k)*u-1000*u*u)) * np.sin(np.pi*u/.095)**1.4
                x[mask]+=.22*rng.normal(size=len(u))*np.sin(np.pi*u/.095)**2
            env=np.ones_like(t)
        else:
            noise=sosfilt(butter(2,[220,4300],fs=sr,btype='bandpass',output='sos'),rng.normal(size=len(t)))
            x=noise*np.exp(-t*14)*.8+.35*np.sin(2*np.pi*(270*t+420*t*t))*np.exp(-t*22);env=np.minimum(1,t/.008)*np.minimum(1,(dur-t)/.05)
        x*=env;x*=.20/max(1e-8,np.max(np.abs(x)));write(OUT/f'{kind}_{i}.wav',sr,(x*32767).astype(np.int16))
print('9 original sounds')
