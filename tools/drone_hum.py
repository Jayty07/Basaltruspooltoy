"""The latex drone's power-up hum for Resonite: a soft open chord as one seamless two-second loop. Resonite fades it in and lifts its pitch while the lights
come up, so the loop itself only has to hold still.   python3 tools/drone_hum.py"""
import os,numpy as np; from scipy.io import wavfile
S=os.path.dirname(os.path.abspath(__file__))+'/../Assets/Basaultus/Sounds/'; sr=48000; T=2.; n=int(sr*T); t=np.arange(n)/sr; out=np.zeros(n); rng=np.random.default_rng(7)
for f,a in ((110,1.),(165,.7),(220,.6),(330,.35),(440,.18)):               # every partial is a whole number of half hertz, so it fits the loop exactly
    for det in (-.5,0,.5):
        for h in range(1,9):
            if f*h<9000: out+=a*(.6 if det else 1.)*np.sin(2*np.pi*(f+det)*h*t+rng.uniform(0,2*np.pi))/h**1.7
out*=1+.12*np.sin(2*np.pi*4*t); out=np.tanh(out/np.abs(out).max()*1.6); out*=.7/np.abs(out).max(); wavfile.write(S+'drone_hum.wav',sr,(out*32767).astype(np.int16))
print(n/sr,'s, step at the seam',round(float(abs(out[0]-out[-1])),3),'largest step',round(float(np.abs(np.diff(out)).max()),3))
