"""The Resonite Vinyl Voice: the kit's own short voice creaks (voice_creak_1..6.wav) strung into one seamless loop. Resonite turns its volume up and down
with his voice, so it only has to keep squeaking.   python3 tools/voice_loop.py"""
import os,numpy as np; from scipy.io import wavfile; from scipy.signal import resample
S=os.path.dirname(os.path.abspath(__file__))+'/../Assets/Basaultus/Sounds/'; rng=np.random.default_rng(11); src=[]
for k in range(1,7):
    sr,a=wavfile.read(S+f'voice_creak_{k}.wav'); a=a.astype(float); a=a if a.ndim==1 else a.mean(1); src.append(a/np.abs(a).max())
n=int(5.2*sr); out=np.zeros(n); t=0; last=-1
while t<n-int(.05*sr):
    k=int(rng.integers(6)); k=(k+1)%6 if k==last else k; last=k; a=resample(src[k],int(len(src[k])/rng.uniform(.82,1.22)))*rng.uniform(.65,1)
    out[(t+np.arange(len(a)))%n]+=a; t+=int(rng.uniform(.075,.15)*sr)          # what runs over the end carries on at the start
w=int(.12*sr); env=np.sqrt(np.convolve(np.r_[out[-w:],out,out[:w]]**2,np.ones(2*w+1)/(2*w+1),'valid')); out/=env+.15*env.mean(); out=np.tanh(out/np.abs(out).max()*2.2); out*=.89/np.abs(out).max()
wavfile.write(S+'voice_loop.wav',sr,(out*32767).astype(np.int16)); j=np.abs(np.diff(np.r_[out[-3:],out[:3]])).max(); print(sr,n/sr,'s, step at the seam',round(j,3),'largest step',round(np.abs(np.diff(out)).max(),3))
