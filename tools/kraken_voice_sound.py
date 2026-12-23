# Mixes krakenCall1-3.ogg (its long low calls) and krakenStroke.ogg (the rush of a stroke), from whales and water (see
# assets/Licences/Kraken-Voice-Sounds.txt for the sources). Run in Blender (it has the aud module), given the folder with
# song.ogg, moo.ogg, breath.ogg and water.ogg, and where to write:
# blender -b --python tools/kraken_voice_sound.py -- sources assets/Sounds
import aud, numpy as np, os, sys
src,out=sys.argv[sys.argv.index('--')+1:][:2]
R=44100; rng=np.random.default_rng(7)
def load(n):
    s=aud.Sound(os.path.join(src,n+'.ogg')).resample(R,aud.RESAMPLE_HIGH if hasattr(aud,'RESAMPLE_HIGH') else True); d=s.data(); return d.mean(axis=1).astype(float)
def band(x,lo,hi,p=3):
    F=np.fft.rfft(x); q=np.fft.rfftfreq(len(x),1/R); return np.fft.irfft(F/(1+(lo/np.maximum(q,1e-3))**(2*p))**.5/(1+(q/hi)**(2*p))**.5,len(x))
def norm(x,p=1.0): return x/max(1e-9,np.abs(x).max())*p
def slow(x,k): i=np.arange(0,len(x)-1,1/k); return np.interp(i,np.arange(len(x)),x)      # (lower, and longer)
# the sea's own noise taken out: each pitch's usual level, off
def clean(x,k=2.2,n=4096,h=1024):
    w=np.hanning(n); p=np.pad(x,(n,n)); m=(len(p)-n)//h; F=np.stack([np.fft.rfft(p[i*h:i*h+n]*w) for i in range(m)]); A=np.abs(F); fl=np.percentile(A,45,axis=0)
    g=np.clip(1-(k*fl/np.maximum(A,1e-9))**2,0,1); g=(g+np.roll(g,1,0)+np.roll(g,-1,0))/3; y=np.zeros(len(p))
    for i in range(m): y[i*h:i*h+n]+=np.fft.irfft(F[i]*g[i],n)*w
    return y[n:n+len(x)]/1.5
song,moo,breath,water=(load(n) for n in ('song','moo','breath','water')); song[:int(.15*R)]=0
song,moo,breath=clean(song),clean(moo),clean(breath)
# (evened out: these die away fast, and it should hold)
def even(y):
    w=int(.25*R); e=np.sqrt(np.convolve(y**2,np.hanning(w)/np.hanning(w).sum(),'same')); return y/(e+.06*e.max())**.75
def cut(x,a,b):
    y=even(x[int(a*R):int(b*R)]); f=int(.08*R); y[:f]*=np.linspace(0,1,f); y[-f:]*=np.linspace(1,0,f); return norm(y)
def put(y,x,at,g=1.0):
    i=int(at*R); n=min(len(x),len(y)-i); y[i:i+n]+=g*x[:n]
def hall(y,secs,wet):
    n=int(secs*2.2*R); ir=band(rng.standard_normal(n)*np.exp(-np.arange(n)/R/(secs/2.5)),50,1500); ir/=np.sqrt((ir**2).sum()); M=len(y)+n
    return y+wet*norm(np.fft.irfft(np.fft.rfft(y,M)*np.fft.rfft(ir,M),M)[:len(y)])*np.abs(y).max()
def save(y,name):
    f=os.path.join(out,name+'.ogg'); aud.Sound.buffer(y.astype(np.float32).reshape(-1,1),R).write(f,R,aud.CHANNELS_MONO,aud.FORMAT_FLOAT32,aud.CONTAINER_OGG,aud.CODEC_VORBIS,160000)
    d=aud.Sound(f).data(); d=d.mean(axis=1); F=np.abs(np.fft.rfft(d))**2; q=np.fft.rfftfreq(len(d),1/R); print('VOICE',name,round(len(d)/R,2),'s peak',round(float(np.abs(d).max()),2),'rms',[round(float(np.sqrt((x**2).mean())),2) for x in np.array_split(d,14)],'bands',[round(float(F[(q>=a)&(q<b)].sum()/F.sum()),2) for a,b in ((0,60),(60,150),(150,400),(400,1000),(1000,20000))])
# a call: a phrase of the song slowed right down, the same an octave under it, a moan beneath, the sea's hall round it
T=7.0; N=int(T*R)
for i,(a,b,k,(m0,m1),click) in enumerate(((0.4,3.2,2.3,(0.5,2.2),0),(21.0,23.2,3.1,(8.0,9.4),1),(28.0,30.1,3.3,(24.0,26.0),0))):
    y=np.zeros(N); x=cut(song,a,b)
    put(y,band(slow(x,k),60,1600),.1,1); put(y,band(slow(cut(song,a,a+(b-a)*.6),k*2),35,500),.35,1.0); put(y,band(slow(cut(moo,m0,m1),1.9),35,500),.0,.6)
    if click: put(y,band(slow(cut(breath,57.4,59.2),1.6),80,2500),3.4,.35)
    y=hall(norm(y),3.2,.6); t=np.arange(N)/R; y*=np.interp(t,[0,.12,T-2.2,T],[0,1,.8,0]); save(norm(np.tanh(1.6*norm(y)),.92),'krakenCall%d'%(i+1))
# a stroke: deep water rushing by, up fast and slowly away, darkening as it goes
T=2.6; N=int(T*R); t=np.arange(N)/R; w=slow(np.tile(water,3),1.7)[:N]; up=np.clip(t/.38,0,1)**2*np.exp(-np.maximum(t-.38,0)/.62)
y=norm(band(w,45,260))*up+.55*norm(band(w,200,900))*up**1.8+.35*np.sin(2*np.pi*np.cumsum(34+26*up)/R)*up
y=hall(y,1.4,.35)*np.interp(t,[0,.02,T-.6,T],[0,1,1,0]); save(norm(np.tanh(1.3*norm(y)),.9),'krakenStroke')
