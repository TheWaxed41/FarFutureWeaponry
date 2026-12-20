# Mixes the superlaser sounds from Kenney's CC0 Sci-Fi Sounds pack (see assets/Licences/Superlaser-Sounds.txt).
# Run in Blender (it has the aud module): blender -b --python tools/superlaser_sounds.py, from a folder holding the
# unzipped pack as sci-fi-sounds/. Writes out/superlaser*.ogg, to copy into assets/Sounds/.
import aud, numpy as np, os
D='sci-fi-sounds/Audio/' if os.path.isdir('sci-fi-sounds/Audio') else 'sci-fi-sounds/'
import glob
def L(n):
    f=glob.glob('sci-fi-sounds/**/'+n+'.ogg',recursive=True)[0]
    s=aud.Sound(f).resample(44100,True)
    d=s.data(); d=d.mean(axis=1) if d.ndim>1 else d
    return d.astype(np.float32)
R=44100
def pitch(x,k):  # resample: k<1 lower and longer
    n=int(len(x)/k); t=np.arange(n)*k; return np.interp(t,np.arange(len(x)),x).astype(np.float32)
def pad(x,n): return np.pad(x,(0,max(0,n-len(x))))
def mix(*xs):
    n=max(len(x) for x,_ in xs); return sum(pad(x,n)*g for x,g in xs)
def fade(x,a=0.0,b=0.0):
    x=x.copy(); na=int(a*R); nb=int(b*R)
    if na: x[:na]*=np.linspace(0,1,na)
    if nb: x[-nb:]*=np.linspace(1,0,nb)
    return x
def loop(x,xf=0.6):  # seamless: crossfade the tail into the head
    n=int(xf*R); head=x[:n]; tail=x[-n:]; w=np.linspace(0,1,n)
    body=x[n:-n] if len(x)>2*n else x[n:]
    return np.concatenate([tail*(1-w)+head*w, body]).astype(np.float32)
def norm(x,peak=0.9): return (x/max(1e-6,np.abs(x).max())*peak).astype(np.float32)
def W(name,x):
    s=aud.Sound.buffer(x.reshape(-1,1),R)
    s.write('out/'+name+'.ogg',R,aud.CHANNELS_MONO,aud.FORMAT_FLOAT32,aud.CONTAINER_OGG,aud.CODEC_VORBIS,160000)
    print(name, round(len(x)/R,2),'s')
W('superlaserStart', norm(fade(mix((L('lowFrequency_explosion_000'),1.0),(pitch(L('laserLarge_002'),0.55),0.8),(pitch(L('forceField_001'),0.6),0.5)),0,0.3)))
W('superlaserLoop', norm(loop(mix((L('spaceEngineLarge_000'),0.7),(pitch(L('engineCircular_002'),0.8)[:5*R],0.6),(pitch(L('computerNoise_001'),0.5)[:5*R],0.15))[:int(4.9*R)]),0.8))
W('superlaserStop', norm(fade(mix((pitch(L('forceField_000'),0.45),1.0),(pitch(L('doorOpen_001'),0.5),0.4)),0,0.4)))
W('superlaserImpact', norm(fade(mix((L('lowFrequency_explosion_001'),1.0),(pitch(L('explosionCrunch_001'),0.8),0.8)),0,0.3)))
W('superlaserSizzle', norm(loop(mix((L('thrusterFire_003'),1.0),(pitch(L('slime_001'),1.6)[:5*R],0.4))[:int(4.9*R)]),0.7))
W('superlaserShatter', norm(fade(mix((pitch(L('impactMetal_001'),1.5),1.0),(pitch(L('explosionCrunch_000'),1.4),0.7),(pitch(L('impactMetal_003'),1.8),0.6)),0,0.2)))
W('superlaserOverheat', norm(fade(mix((L('thrusterFire_001')[:int(2.5*R)],1.0),(pitch(L('forceField_002'),0.35),0.5)),0.05,1.2),0.8))
