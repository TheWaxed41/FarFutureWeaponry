# The superlaser's firing sounds, mixed from its other sounds (themselves from Kenney's CC0 Sci-Fi Sounds pack):
#  - superlaserMeet.ogg: the charge-up as the tributaries meet, a crescendo over Convergence.ChargeSeconds (1.05 s) that
#    swells to its loudest and cuts off right as the main beam fires (no boom of its own);
#  - superlaserFire.ogg: the main beam firing, a hard hit at its very first sample (a crack, the impact and start
#    sounds trimmed to their peaks, a sub-bass drop) decaying into a long rumble;
#  - superlaserCrack.ogg: a short sharp snap, for the impact frames' swap;
#  - superlaserFlash.ogg: a deep whoomp and a rushing tail, for the white flash and the chromatic aberration after it.
# The impact frames play the last three at the frames they belong to (ScreenFx), so they line up at any frame rate.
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
def from_peak(x):  # cut everything before its loudest moment (with a 3 ms fade in): it hits at once
    win=int(0.005*R); env=np.array([np.abs(x[i:i+win]).max() for i in range(0,len(x)-win,win)])
    i=int(np.argmax(env))*win; y=x[i:].copy(); f=int(0.003*R); y[:f]*=np.linspace(0,1,f); return y
def lowpass(x,n): k=np.ones(n,np.float32)/n; return np.convolve(x,k,'same').astype(np.float32)
def norm(x,peak=0.97): return (x/np.abs(x).max()*peak).astype(np.float32)
def soft(x,drive): x=x/np.abs(x).max(); return (np.tanh(x*drive)/np.tanh(drive)).astype(np.float32)
def write(x,name):
    aud.Sound.buffer(x.reshape(-1,1),R).write('assets/Sounds/'+name+'.ogg',R,aud.CHANNELS_MONO,aud.FORMAT_FLOAT32,aud.CONTAINER_OGG,aud.CODEC_VORBIS,160000)
    print(name, round(len(x)/R,2), 's')
rng=np.random.default_rng(7)
loop=L('superlaserLoop'); start=L('superlaserStart'); impact=L('superlaserImpact')

# the charge-up: quiet to loud, rising in pitch, pulses quickening, a noise swell into the cut
C=1.05; n=int(C*R); t=np.arange(n)/R; u=t/C
rise=sweep(loop,0.6,3.2,C)[:n]
tone=np.sin(2*np.pi*np.cumsum(np.linspace(160,1100,n))/R)+0.7*np.sin(2*np.pi*np.cumsum(np.linspace(80,550,n))/R)
rate=np.linspace(6,45,n); pulse=(0.5+0.5*np.sin(2*np.pi*np.cumsum(rate)/R))**3
swell=lowpass(rng.standard_normal(n).astype(np.float32),6)*np.clip((u-0.55)/0.45,0,1)**3
meet=(rise*0.8+tone*0.3*(0.5+0.5*pulse))*(0.12+0.88*u**2.2)+swell*0.9
meet=soft(meet,1.6); meet[-int(0.012*R):]*=np.linspace(1,0,int(0.012*R))
write(norm(meet),'superlaserMeet')

# the firing boom: everything hits at sample 0, then decays (loud for its first half second, rumbling on for 4 s)
F=4.0; nf=int(F*R); t=np.arange(nf)/R; fire=np.zeros(nf,np.float32)
crack=rng.standard_normal(nf).astype(np.float32)*np.exp(-t/0.015); fire+=crack*1.2
for src,k,g in ((impact,0.45,1.0),(start,0.5,0.9),(impact,0.8,0.6)):
    y=from_peak(pitch(src,k))[:nf]; fire[:len(y)]+=y*g
sub=np.sin(2*np.pi*np.cumsum(np.linspace(58,22,nf))/R)*np.exp(-t*1.1); fire+=sub*1.4
rumble=lowpass(rng.standard_normal(nf).astype(np.float32),300); fire+=rumble/np.abs(rumble).max()*np.exp(-t*0.8)*0.7
fire*=np.exp(-np.maximum(t-0.35,0)*0.9)            # (the body falls away after its first moments)
fire[-int(1.0*R):]*=np.linspace(1,0,int(1.0*R))
write(norm(soft(fire,2.5)),'superlaserFire')

# the swap's snap: short and bright
S=0.35; ns=int(S*R); t=np.arange(ns)/R
snap=rng.standard_normal(ns).astype(np.float32)*np.exp(-t/0.02)
y=from_peak(pitch(impact,1.5))[:ns]; snap[:len(y)]+=y*0.8*np.exp(-t[:len(y)]/0.08)
snap[-int(0.05*R):]*=np.linspace(1,0,int(0.05*R))
write(norm(soft(snap,2)),'superlaserCrack')

# the flash: a deep whoomp, and air rushing back as the colours settle
Fl=1.0; nl=int(Fl*R); t=np.arange(nl)/R
whoomp=np.sin(2*np.pi*np.cumsum(np.linspace(90,32,nl))/R)*np.exp(-t*4.5)
rush=lowpass(rng.standard_normal(nl).astype(np.float32),12); rush=rush/np.abs(rush).max()*np.exp(-t*2.6)*np.clip(t/0.03,0,1)
flash=whoomp*1.0+rush*0.55
flash[-int(0.15*R):]*=np.linspace(1,0,int(0.15*R))
write(norm(soft(flash,1.8),0.9),'superlaserFlash')
