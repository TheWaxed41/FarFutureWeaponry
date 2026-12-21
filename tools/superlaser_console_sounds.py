# The superlaser firing console's sounds, quiet and short, made from scratch (no source sounds):
#  - consoleSwitch.ogg: a toggle switch thrown (a sharp clack and its spring);
#  - consoleButton.ogg: the fire button pushed in (a heavy click and a low thunk);
#  - consoleTick.ogg: a fader's detent (a tiny tick);
#  - consoleDenied.ogg: something that can't be done now (a dull, short double knock).
# Run in Blender (it has the aud module): blender -b --python tools/superlaser_console_sounds.py, from the repo root.
import aud, numpy as np
R=44100
rng=np.random.default_rng(11)
def env(n,tau): return np.exp(-np.arange(n)/R/tau)
def tone(n,f,tau,ph=0): return np.sin(2*np.pi*f*np.arange(n)/R+ph)*env(n,tau)
def click(n,tau,bright=1):
    x=rng.standard_normal(n)*env(n,tau)
    if bright<1: k=max(1,int(1/bright)); x=np.convolve(x,np.ones(k)/k,'same')
    return x
def place(out,x,at): i=int(at*R); out[i:i+len(x)]+=x[:len(out)-i]
def write(x,name,peak):
    x=x/np.abs(x).max()*peak; f=int(0.004*R); x[-f:]*=np.linspace(1,0,f)
    aud.Sound.buffer(x.astype(np.float32).reshape(-1,1),R).write('assets/Sounds/'+name+'.ogg',R,aud.CHANNELS_MONO,aud.FORMAT_FLOAT32,aud.CONTAINER_OGG,aud.CODEC_VORBIS,128000)
    print(name, round(len(x)/R,3), 's')

n=int(0.16*R); x=np.zeros(n)
place(x,click(int(0.01*R),0.0012)*1.0,0)                 # the lever snapping over
place(x,tone(int(0.06*R),2300,0.01)*0.35+tone(int(0.06*R),3400,0.006)*0.2,0)  # its metal ringing
place(x,click(int(0.02*R),0.002,0.5)*0.6,0.012)          # landing
place(x,tone(int(0.12*R),180,0.025)*0.5,0.012)           # the panel's body
write(x,'consoleSwitch',0.7)

n=int(0.3*R); x=np.zeros(n)
place(x,click(int(0.012*R),0.0015,0.5)*0.8,0)            # the click going in
place(x,tone(int(0.25*R),95,0.06)*1.0+tone(int(0.25*R),150,0.03)*0.5,0.004)   # the thunk
place(x,click(int(0.01*R),0.001,0.34)*0.35,0.09)         # coming back up
write(x,'consoleButton',0.75)

n=int(0.05*R); x=np.zeros(n)
place(x,click(int(0.006*R),0.0006)*1.0+tone(int(0.006*R),4200,0.0015)[:int(0.006*R)]*0.4,0)
place(x,tone(int(0.03*R),900,0.004)*0.3,0.001)
write(x,'consoleTick',0.45)

n=int(0.2*R); x=np.zeros(n)
for at in (0,0.07):
    place(x,tone(int(0.08*R),140,0.018),at); place(x,click(int(0.01*R),0.0015,0.34)*0.3,at)
write(x,'consoleDenied',0.5)
