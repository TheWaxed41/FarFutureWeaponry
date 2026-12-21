# The TB-E Thermal Vent's sound while it lets plasma out (a seamless loop): a steady, roaring jet. Broadband rushing
# noise shaped like a rocket's exhaust (strong in the low mids, a soft hiss on top, nothing sharp), a low rumble under it,
# and a faint electric hum of the plasma. No bubbling: no random bursts or wobbles, only two slow, even swells.
# (It used to play the beam's sizzle slowed down, which has a slime sound in it.) Every period fits the loop a whole
# number of times and the noise's ends are crossfaded, so it loops without a seam.
# Run in Blender (it has the aud module): blender -b --python tools/thermal_vent_sound.py, from the repo root.
import aud, numpy as np
R=44100; S=4.0; n=int(S*R); t=np.arange(n)/R
rng=np.random.default_rng(23)
def lowpass(x,k): return np.convolve(x,np.ones(k)/k,'same')
def looped(f):
    """Noise from f over the loop plus a crossfade's worth, its end blended into its start."""
    x=int(0.4*R); y=f(n+x); y[:x]=y[:x]*np.linspace(0,1,x)+y[n:n+x]*np.linspace(1,0,x); return y[:n]
white=lambda m: rng.standard_normal(m)
roar=looped(lambda m: lowpass(white(m),9)-0.6*lowpass(white(m),60)); roar/=np.abs(roar).max()       # the jet's body
hiss=looped(lambda m: lowpass(white(m),3)); hiss=hiss-lowpass(hiss,6); hiss/=np.abs(hiss).max()       # a soft hiss on top
rumble=looped(lambda m: lowpass(lowpass(white(m),250),250)); rumble/=np.abs(rumble).max()
hum=np.sin(2*np.pi*60*t)*0.6+np.sin(2*np.pi*120*t+0.5)*0.3                                           # (240 and 480 cycles in the loop)
swell=1+0.08*np.sin(2*np.pi*0.5*t)+0.05*np.sin(2*np.pi*0.75*t+1)
x=(roar*1.0+hiss*0.18+rumble*0.7+hum*0.12)*swell
x=np.tanh(x/np.abs(x).max()*1.3)/np.tanh(1.3)*0.8
aud.Sound.buffer(x.astype(np.float32).reshape(-1,1),R).write('assets/Sounds/thermalVent.ogg',R,aud.CHANNELS_MONO,aud.FORMAT_FLOAT32,aud.CONTAINER_OGG,aud.CODEC_VORBIS,128000)
print('thermalVent', round(n/R,2), 's')
