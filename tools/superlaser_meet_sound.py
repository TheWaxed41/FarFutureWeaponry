# The superlaser's beams-meeting sound (superlaserMeet.ogg), mixed from its other sounds (themselves from Kenney's CC0
# Sci-Fi Sounds pack): a rising charge-up as the tributaries meet, ending in a deep thump as the main beam fires.
# Also superlaserFire.ogg: the main beam firing, a deep boom played as the beam fires, heard wherever the camera is.
# Both are compressed hard (a tanh drive) so they're loud for their peak.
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
C=1.05                          # the charge-up: the beams meeting to the main beam firing (Convergence.ChargeSeconds)
T=C+1.6; n=int(T*R)
# the rise: the hum swept up hard over the charge, a tone gliding up with it, and pulses quickening to the boom
rise=sweep(loop,0.6,3.0,C+0.05); rise*=np.linspace(0.25,1,len(rise))**1.5
t=np.arange(int(C*R))/R; tone=(np.sin(2*np.pi*np.cumsum(np.linspace(160,990,len(t)))/R)*0.3*np.linspace(0.2,1,len(t))**2).astype(np.float32)
tone2=(np.sin(2*np.pi*np.cumsum(np.linspace(80,495,len(t)))/R)*0.25*np.linspace(0.3,1,len(t))).astype(np.float32)
rate=np.linspace(6,40,len(t)); pulse=(0.5+0.5*np.sin(2*np.pi*np.cumsum(rate)/R))**3
out=np.zeros(n,np.float32)
out[:len(rise)]+=rise*0.8; out[:len(tone)]+=(tone+tone2)*(0.6+0.4*pulse).astype(np.float32)
b0=int(C*R)
boom=pitch(start,0.7)[:n-b0]; out[b0:b0+len(boom)]+=boom*1.2
thump=pitch(impact,0.6)[:n-b0]; out[b0:b0+len(thump)]+=thump*0.9
out[-int(0.5*R):]*=np.linspace(1,0,int(0.5*R))
def loud(x,drive):  # normalise, then drive into a tanh: much louder for the same peak
    x=x/np.abs(x).max(); return (np.tanh(x*drive)/np.tanh(drive)*0.97).astype(np.float32)
def write(x,name):
    aud.Sound.buffer(x.reshape(-1,1),R).write('assets/Sounds/'+name+'.ogg',R,aud.CHANNELS_MONO,aud.FORMAT_FLOAT32,aud.CONTAINER_OGG,aud.CODEC_VORBIS,160000)
    print(name, round(len(x)/R,2), 's, rms', round(float(np.sqrt((x**2).mean())),3))
write(loud(out,4.5),'superlaserMeet')
# the firing boom: the start sound and the impact pitched way down, a sub-bass drop and a crack on top
F=4.5; nf=int(F*R); fire=np.zeros(nf,np.float32)
b1=pitch(start,0.5)[:nf]; fire[:len(b1)]+=b1*1.1
b2=pitch(impact,0.4)[:nf]; fire[:len(b2)]+=b2
b3=pitch(impact,0.75)[:nf]; fire[:len(b3)]+=b3*0.6
b4=pitch(impact,1.3)[:nf]; fire[:len(b4)]+=b4*0.35        # the crack on top
t=np.arange(nf)/R; sub=(np.sin(2*np.pi*np.cumsum(np.linspace(62,24,nf))/R)*np.exp(-t*1.0)).astype(np.float32); fire+=sub*1.3
noise=np.random.default_rng(7).standard_normal(nf).astype(np.float32); k=np.ones(400,np.float32)/400
rumble=np.convolve(noise,k,'same')*np.exp(-t*0.8).astype(np.float32); fire+=rumble/np.abs(rumble).max()*0.6
fire[-int(1.2*R):]*=np.linspace(1,0,int(1.2*R))
write(loud(fire,8.0),'superlaserFire')
