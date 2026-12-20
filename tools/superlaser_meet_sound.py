# The superlaser's beams-meeting sound (superlaserMeet.ogg), mixed from its other sounds (themselves from Kenney's CC0
# Sci-Fi Sounds pack): a rising charge-up as the tributaries meet, ending in a deep thump as the main beam fires.
# Run in Blender (it has the aud module): blender -b --python tools/superlaser_meet_sound.py, from the repo root.
import aud, numpy as np
R=44100
def L(n):
    s=aud.Sound('assets/Sounds/'+n+'.ogg').resample(R,True); d=s.data(); d=d.mean(axis=1) if d.ndim>1 else d
    return d.astype(np.float32)
def sweep(x,k0,k1,secs):  # read x at a rate gliding from k0 to k1: a rising pitch
    n=int(secs*R); k=np.linspace(k0,k1,n); t=np.cumsum(k)%(len(x)-1)
    return np.interp(t,np.arange(len(x)),x).astype(np.float32)
def pitch(x,k): n=int(len(x)/k); return np.interp(np.arange(n)*k,np.arange(len(x)),x).astype(np.float32)
loop=L('superlaserLoop'); start=L('superlaserStart'); impact=L('superlaserImpact')
T=3.2; n=int(T*R)
rise=sweep(loop,0.5,2.2,2.2); rise*=np.linspace(0.1,1,len(rise))**2
t=np.arange(int(2.2*R))/R; tone=(np.sin(2*np.pi*np.cumsum(np.linspace(110,660,len(t)))/R)*0.25*np.linspace(0,1,len(t))**3).astype(np.float32)
out=np.zeros(n,np.float32)
out[:len(rise)]+=rise*0.8; out[:len(tone)]+=tone
boom=pitch(start,0.7)[:n-int(2.1*R)]; out[int(2.1*R):int(2.1*R)+len(boom)]+=boom*1.0
thump=pitch(impact,0.6)[:n-int(2.1*R)]; out[int(2.1*R):int(2.1*R)+len(thump)]+=thump*0.7
out[-int(0.5*R):]*=np.linspace(1,0,int(0.5*R))
out=(out/np.abs(out).max()*0.9).astype(np.float32)
aud.Sound.buffer(out.reshape(-1,1),R).write('assets/Sounds/superlaserMeet.ogg',R,aud.CHANNELS_MONO,aud.FORMAT_FLOAT32,aud.CONTAINER_OGG,aud.CODEC_VORBIS,160000)
print('superlaserMeet', T, 's')
