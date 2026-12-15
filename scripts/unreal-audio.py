"""Original deterministic mono PCM study assets, generated without third-party samples."""
import array
import math
from pathlib import Path
import random
import sys
import wave

RATE=24000
TAU=2*math.pi

def write(path, samples):
    values=array.array("h",(round(max(-.85,min(.85,v))*32767) for v in samples))
    if sys.byteorder!="little":
        values.byteswap()
    with wave.open(str(path),"wb") as target:
        target.setnchannels(1)
        target.setsampwidth(2)
        target.setframerate(RATE)
        target.writeframes(values.tobytes())

def step(seed):
    rng=random.Random(seed)
    n=round(RATE*.25)
    low=0.
    for i in range(n):
        t=i/RATE
        low=.78*low+.22*rng.uniform(-1,1)
        envelope=math.sin(math.pi*i/(n-1))**2*math.exp(-13*t)
        yield envelope*(.42*low+.35*math.sin(TAU*(68+seed%11)*t)+.12*math.sin(TAU*153*t))

def bed(seed, kind):
    rng=random.Random(seed)
    # Integer cycles in the four-second loop make the endpoints continuous.
    count=RATE*4
    bands={"Water":(18,27,42,61,83,121),"Wind":(5,9,13,19,23,37),"Market":(11,17,29,43,59,71)}[kind]
    phases=[rng.uniform(0,TAU) for _ in bands]
    weights=[1/(1+i*.7) for i in range(len(bands))]
    # Periodic non-vocal rustle. No copyrighted sample or speech.
    for i in range(count):
        a=TAU*i/count
        carrier=sum(w*math.sin(a*b+phase) for b,phase,w in zip(bands,phases,weights))
        texture=math.sin(a*401+phases[0])*math.sin(a*137+phases[1])
        modulation=.65+.22*math.sin(a*3+phases[2])
        yield (.085*carrier+.025*texture)*modulation

def murmur(seed):
    # Abstract conversation-like ambience; no recorded voice, words or player microphone.
    rng=random.Random(seed)
    length=RATE*3//2
    base=103+seed%31
    phase=0.
    low=0.
    for i in range(length):
        t=i/RATE
        phase+=TAU*(base+9*math.sin(TAU*.81*t)+4*math.sin(TAU*2.7*t))/RATE
        low=.86*low+.14*rng.uniform(-1,1)
        phrase=(.35+.65*max(0.,math.sin(TAU*2.2*t+.45))**2)
        env=math.sin(math.pi*i/(length-1))**2
        texture=.05*math.sin(phase)+.035*math.sin(2*phase)+.022*math.sin(4*phase)+.06*low
        yield texture*phrase*env

def cue(kind):
    duration={"CueThreat":.24,"CueGain":.42,"CueLoss":.38,"CueSwing":.28}[kind]
    count=round(RATE*duration)
    rng=random.Random(920)
    low=0.
    for i in range(count):
        t=i/RATE;p=i/(count-1)
        env=math.sin(math.pi*p)**2
        if kind=="CueSwing":
            low=.65*low+.35*rng.uniform(-1,1)
            sound=.50*low+.10*math.sin(TAU*(240*t+480*t*t))
        elif kind=="CueThreat":
            sound=.20*math.sin(TAU*(150*t+80*t*t))+.09*math.sin(TAU*310*t)
        elif kind=="CueGain":
            sound=.13*math.sin(TAU*392*t)+.12*math.sin(TAU*523.25*t)*p+.07*math.sin(TAU*659.25*t)*p
        else:
            sound=.17*math.sin(TAU*(240*t-110*t*t))+.08*math.sin(TAU*145*t)
        yield sound*env

def generate(directory):
    directory=Path(directory)
    directory.mkdir(parents=True,exist_ok=True)
    files={}
    for i in range(3):
        name=f"Step{i}"
        path=directory/(name+".wav")
        write(path,step(431+i*19))
        files[name]=path
    for i in range(3):
        name=f"Talk{i}"
        path=directory/(name+".wav")
        write(path,murmur(1703+i*37))
        files[name]=path
    for name in ("CueThreat","CueGain","CueLoss","CueSwing"):
        path=directory/(name+".wav");write(path,cue(name));files[name]=path
    for i,name in enumerate(("Water","Wind","Market")):
        path=directory/(name+".wav")
        write(path,bed(812+i*13,name))
        files[name]=path
    return files

if __name__=="__main__":
    if len(sys.argv)!=2:
        raise SystemExit("Usage: unreal-audio.py <output-directory>")
    generate(Path(sys.argv[1]))
