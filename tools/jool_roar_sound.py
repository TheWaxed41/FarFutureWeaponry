# Mixes joolRoar.ogg, the roar from inside Jool (see assets/Licences/Jool-Roar-Sound.txt for its sources).
# Run in Blender (it has the aud module): blender -b --python tools/jool_roar_sound.py -- <folder with the sources> <out folder>
# The sources: grizzly.mp3, and roar_02, monster_04, monster_06, monster_07, troll_02 (.ogg).
import aud, numpy as np, os, sys
src, out = sys.argv[sys.argv.index('--')+1:][:2]
R=44100; rng=np.random.default_rng(1753)
def L(n):
    d=aud.Sound(os.path.join(src,n)).resample(R,True).data(); d=d.mean(axis=1) if d.ndim>1 else d
    return d.astype(np.float64)
def band(x,lo,hi):                       # (soft-edged)
    F=np.fft.rfft(x); q=np.fft.rfftfreq(len(x),1/R)
    return np.fft.irfft(F/(1+(lo/np.maximum(q,1e-3))**6)**.5/(1+(q/hi)**6)**.5,len(x))
def norm(x,p=1.0): return x/max(1e-9,np.abs(x).max())*p
def pitch(x,k): t=np.arange(int(len(x)/k))*k; return np.interp(t,np.arange(len(x)),x)
def stretch(x,k,g=0.12):                 # longer by k, the same pitch: grains laid over one another, a little out of step
    n=int(g*R); w=np.hanning(n); hop=n//4; m=int(len(x)*k); o=np.zeros(m+2*n)
    x=np.pad(x,(0,n+1))
    for i in range(0,m,hop):
        s=int(i/k+rng.uniform(-.012,.012)*R); s=min(max(s,0),len(x)-n-1); o[i:i+n]+=x[s:s+n]*w
    return o
def fit(x,at,N): o=np.zeros(N); i=int(at*R); m=min(len(x),N-i); o[i:i+m]=x[:m]; return o
T=8.5; N=int(T*R); t=np.arange(N)/R

# the bear's loudest stretch, without the wind: the voice
bear=band(L('grizzly.mp3'),110,5000); c=np.cumsum(bear**2); w=int(1.6*R); m=int((c[w:]-c[:-w]).argmax())+w//2; m=min(max(m,int(.9*R)),len(bear)-int(.9*R)-1)
voice=norm(bear[m-int(.9*R):m+int(.9*R)]*np.hanning(int(1.8*R)))
mix =fit(norm(stretch(pitch(voice,.42),1.25)),.05,N)*.9
mix+=fit(norm(stretch(pitch(voice,.30),.9)),.35,N)*.8
mix+=fit(norm(stretch(pitch(voice,.55),.8)),3.2,N)*.45
# far bigger things under it
for n,k,s,at,g in (('monster_07.ogg',.62,2.2,.15,.9),('monster_06.ogg',.36,1.6,.25,.7),('roar_02.ogg',.70,3.0,.1,.7),('troll_02.ogg',.33,1.4,.7,.55),('monster_04.ogg',.75,2.4,2.6,.5)):
    mix+=fit(norm(stretch(pitch(L(n),k),s)),at,N)*g
# its throat: a rough flutter, slowing as the breath runs out; and a rumble that's felt more than heard
f=np.interp(t,[0,1,3.5,T],[24,31,22,11]); ph=2*np.pi*np.cumsum(f)/R
mix*=.62+.38*np.clip(np.sin(ph)+.5*np.sin(2.03*ph+1),-1,1)
g0=np.interp(t,[0,.9,3,T],[34,52,40,26]); sub=np.sin(2*np.pi*np.cumsum(g0)/R)+.6*np.sin(4*np.pi*np.cumsum(g0)/R+.5)+.35*np.sin(6*np.pi*np.cumsum(g0)/R)
mix+=.22*sub*(.7+.3*np.sin(ph/2))
air=norm(band(rng.standard_normal(N),90,900)); mix+=.35*air*(.5+.5*np.sin(ph))
env=np.interp(t,[0,.12,.5,1.2,2.8,3.5,4.2,6,T],[0,.35,.85,1,.9,.6,.55,.14,0])
# (its low end held down and its voice brought up, so it's a roar on small speakers too, not a hum)
low,mid,high=band(mix,35,140),band(mix,140,900),band(mix,900,6000); r=lambda x: x/np.sqrt((x**2).mean())
mix=.8*r(low)+1.0*r(mid)+.38*r(high)
mix=norm(np.tanh(mix/np.abs(mix).max()*env*3.0))
# from very far down: a long, dark echo
ir=rng.standard_normal(int(3.5*R))*np.exp(-np.arange(int(3.5*R))/R/.9); ir=band(ir,60,1600); ir/=np.sqrt((ir**2).sum())
M=len(mix)+len(ir); wet=np.fft.irfft(np.fft.rfft(mix,M)*np.fft.rfft(ir,M),M)[:N]
y=mix+.55*norm(wet); y*=np.interp(t,[0,T-1.2,T],[1,1,0])
y=norm(np.tanh(norm(y)*1.8),.95).astype(np.float32)
os.makedirs(out,exist_ok=True)
aud.Sound.buffer(y.reshape(-1,1),R).write(os.path.join(out,'joolRoar.ogg'),R,aud.CHANNELS_MONO,aud.FORMAT_FLOAT32,aud.CONTAINER_OGG,aud.CODEC_VORBIS,160000)
# (what it's like, to check by eye)
d=aud.Sound(os.path.join(out,'joolRoar.ogg')).data(); d=d.mean(axis=1) if d.ndim>1 else d
P=np.abs(np.fft.rfft(d))**2; q=np.fft.rfftfreq(len(d),1/R); P/=P.sum()
print('ROAR',round(len(d)/R,2),'s peak',round(float(np.abs(d).max()),2),'bands',{f'{a}-{b}':round(float(P[(q>=a)&(q<b)].sum()),3) for a,b in ((0,60),(60,150),(150,400),(400,1200),(1200,8000))})
print('ROAR rms',[round(float(np.sqrt((x**2).mean())),2) for x in np.array_split(d,17)])
