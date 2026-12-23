# Makes the Kraken's jump: krakenWindUp.ogg (3.8 s of space being drawn in, then held till it goes: the game cuts it there) and
# krakenJump.ogg (from the instant it's gone: a bell-like chime, a crack, a deep boom rolling away); and krakenDrone.ogg, a low
# choir humming, a loop without a seam. All of it worked out here, nothing recorded. Run in Blender (it has the aud module):
# blender -b --python tools/kraken_jump_sound.py -- assets/Sounds
import aud, numpy as np, os, sys
out=sys.argv[sys.argv.index('--')+1]
R=44100; rng=np.random.default_rng(2000)
def band(x,lo,hi):
    F=np.fft.rfft(x); q=np.fft.rfftfreq(len(x),1/R); return np.fft.irfft(F/(1+(lo/np.maximum(q,1e-3))**6)**.5/(1+(q/hi)**6)**.5,len(x))
def norm(x,p=1.0): return x/max(1e-9,np.abs(x).max())*p
def hall(y,wet=.4):
    ir=band(rng.standard_normal(int(3*R))*np.exp(-np.arange(int(3*R))/R/.8),60,1800); ir/=np.sqrt((ir**2).sum()); M=len(y)+len(ir)
    return y+wet*norm(np.fft.irfft(np.fft.rfft(y,M)*np.fft.rfft(ir,M),M)[:len(y)])
def save(y,name):
    y=y.reshape(len(y),-1).astype(np.float32); f=os.path.join(out,name+'.ogg'); two=y.shape[1]==2
    aud.Sound.buffer(y,R).write(f,R,aud.CHANNELS_STEREO if two else aud.CHANNELS_MONO,aud.FORMAT_FLOAT32,aud.CONTAINER_OGG,aud.CODEC_VORBIS,160000)
    d=aud.Sound(f).data(); print('JUMP',name,len(d)-len(y),'samples off;',round(len(d)/R,2),'s peak',round(float(np.abs(d).max()),2),'loudest at',round(float(np.abs(d).max(axis=1).argmax())/R,3),'rms',[round(float(np.sqrt((x**2).mean())),2) for x in np.array_split(d,14)])
    return d
# drawn in: tones sliding up and together, breath rising through it, a throb quickening; then held, trembling
S=3.8; T=7.0; N=int(T*R); t=np.arange(N)/R; k=np.clip(t/S,0,1); rise=np.zeros(N)
for a,b,g in ((38,92,1),(57,139,.6),(83,277,.35),(121,415,.22),(190,833,.10)):
    rise+=g*np.sin(2*np.pi*np.cumsum(a*(b/a)**(k**1.7))/R+rng.uniform(0,6))
rise*=.65+.35*np.sin(2*np.pi*np.cumsum(3+15*k**2)/R)
w=rng.standard_normal(N); dark,light=norm(band(w,120,700)),norm(band(w,900,5000))
y=(norm(rise)+.7*dark*k+.8*light*k**4)*(.05+.95*k**1.6)
y=hall(np.tanh(1.2*norm(y)))*np.interp(t,[0,.25,T-1.2,T],[0,1,1,0]); save(norm(y,.9),'krakenWindUp')
# gone: a chime and a crack at once, a boom sliding down, thunder rolling off
T=6.5; N=int(T*R); t=np.arange(N)/R; hit=np.clip(t/.002,0,1)
chime=sum(g*np.sin(2*np.pi*f*t+p)*np.exp(-t/d) for f,g,d,p in ((523,1,2.2,0),(526,.5,2.0,1),(784,.8,1.7,1),(1187,.7,1.2,2),(1661,.5,.8,3),(2490,.3,.4,1)))*hit
crack=norm(band(rng.standard_normal(N),700,7000))*np.exp(-t/.05)*hit
boom=np.sin(2*np.pi*np.cumsum(24+70*np.exp(-t/.22))/R)*np.exp(-t/1.3)
roll=norm(band(rng.standard_normal(N),35,260))*np.exp(-t/1.7)*np.clip(t/.05,0,1)*(.75+.25*np.sin(2*np.pi*2.3*t))
y=np.tanh(1.5*(.55*norm(chime)+.65*crack+.9*boom+.8*roll)); y=hall(y)*np.interp(t,[0,T-1.5,T],[1,1,0]); save(norm(np.tanh(norm(y)*1.5),.95),'krakenJump')
# a choir: each note's overtones, each spread as many singers never quite together spread it, shaped by the mouth (oo, opening
# towards ah and closing again); any set of whole cycles in the loop's length joins up with itself
T=24.0; N=int(T*R); t=np.arange(N)/R; q=np.fft.rfftfreq(N,1/R)
mouths=(((310,70,1),(780,90,.28),(2300,160,.03)),((470,90,1),(980,110,.45),(2500,180,.06)))
def sing(note,mouth):
    A=np.zeros(len(q))
    for h in range(1,60):
        f=note*h
        if f>4000: break
        g=h**-1.1*sum(a/(1+((f-c)/b)**2) for c,b,a in mouth)+(.10/h**1.5); s=f*.011+.35      # (about 19 cents either way)
        lo,hi=np.searchsorted(q,(f-5*s,f+5*s)); A[lo:hi]+=g*np.exp(-.5*((q[lo:hi]-f)/s)**2)/np.sqrt(s)
    return np.fft.irfft(A*np.exp(1j*rng.uniform(0,2*np.pi,len(q))),N)
D=np.zeros((N,2))
for note,g,turn in ((73.42,1,1),(110.0,.75,2),(146.83,.55,3),(174.61,.22,1),(220.0,.16,2)):       # (D, A, D, F, A)
    for c in (0,1):
        p=rng.uniform(0,2*np.pi); swell=.78+.22*np.sin(2*np.pi*turn*t/T+p); ah=.5+.5*np.sin(2*np.pi*t/T+note)
        a,b=(norm(sing(note,m)) for m in mouths); D[:,c]+=g*swell*(a*(1-ah)+.8*b*ah)
D*=.85/np.abs(D).max(); d=save(D,'krakenDrone'); print('JUMP seam',round(float(np.abs(d[0]-d[-1]).max()),4),'usual step',round(float(np.abs(np.diff(d,axis=0)).max()),4))
