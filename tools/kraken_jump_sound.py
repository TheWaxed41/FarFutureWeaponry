# Makes krakenJump.ogg: 2.6 s of space being drawn in, then a deep crack and boom rolling away as the Kraken goes. All of it
# worked out here, nothing recorded. Run in Blender (it has the aud module):
# blender -b --python tools/kraken_jump_sound.py -- assets/Sounds
import aud, numpy as np, os, sys
out=sys.argv[sys.argv.index('--')+1]
R=44100; rng=np.random.default_rng(2000); T=9.0; N=int(T*R); t=np.arange(N)/R; S=2.6
def band(x,lo,hi):
    F=np.fft.rfft(x); q=np.fft.rfftfreq(len(x),1/R); return np.fft.irfft(F/(1+(lo/np.maximum(q,1e-3))**6)**.5/(1+(q/hi)**6)**.5,len(x))
def norm(x,p=1.0): return x/max(1e-9,np.abs(x).max())*p
k=np.clip(t/S,0,1); after=np.maximum(t-S,0); on=t>=S
# drawn in: tones sliding up and together, breath rising through it, a throb quickening
rise=np.zeros(N)
for a,b,g in ((38,92,1),(57,139,.6),(83,277,.35),(121,415,.22),(190,833,.10)):
    rise+=g*np.sin(2*np.pi*np.cumsum(a*(b/a)**(k**1.7))/R+rng.uniform(0,6))
rise*=.65+.35*np.sin(2*np.pi*np.cumsum(3+15*k**2)/R)
w=rng.standard_normal(N); dark,light=norm(band(w,120,700)),norm(band(w,900,5000)); rise=norm(rise)+.7*dark*k+.8*light*k**4
rise*=k**1.8*(~on)*np.clip((S-t)/.012,0,1)
# gone: a crack, a boom sliding down, thunder rolling off, a shiver of glass
crack=norm(band(rng.standard_normal(N),700,7000))*np.exp(-after/.05)*on
boom=np.sin(2*np.pi*np.cumsum(24+70*np.exp(-after/.22))/R)*np.exp(-after/1.3)*on
roll=norm(band(rng.standard_normal(N),35,260))*np.exp(-after/1.7)*on*np.clip(after/.05,0,1)*(.75+.25*np.sin(2*np.pi*2.3*t))
glass=sum(np.sin(2*np.pi*f*t+p)*np.exp(-after/d) for f,p,d in ((523,0,.9),(784,1,.7),(1187,2,.5),(1661,3,.35)))*on*.05
y=np.tanh(1.5*(.62*norm(rise)+.8*crack+1.0*boom+.95*roll+glass))
ir=band(rng.standard_normal(int(3*R))*np.exp(-np.arange(int(3*R))/R/.8),60,1800); ir/=np.sqrt((ir**2).sum()); M=N+len(ir)
y=y+.4*norm(np.fft.irfft(np.fft.rfft(y,M)*np.fft.rfft(ir,M),M)[:N]); y*=np.interp(t,[0,.05,T-1.5,T],[0,1,1,0]); y=norm(np.tanh(norm(y)*1.5),.95).astype(np.float32)
f=os.path.join(out,'krakenJump.ogg'); aud.Sound.buffer(y.reshape(-1,1),R).write(f,R,aud.CHANNELS_MONO,aud.FORMAT_FLOAT32,aud.CONTAINER_OGG,aud.CODEC_VORBIS,160000)
d=aud.Sound(f).data(); d=d.mean(axis=1) if d.ndim>1 else d
print('JUMP',round(len(d)/R,2),'s peak',round(float(np.abs(d).max()),2),'loudest at',round(float(np.abs(d).argmax())/R,2)); print('JUMP rms',[round(float(np.sqrt((x**2).mean())),2) for x in np.array_split(d,18)])
