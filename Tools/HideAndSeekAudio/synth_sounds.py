"""Synthesises Hide and Seek's shop taunt sounds and the Midnight clock bell (original sounds, CC0).

Usage (needs numpy and ffmpeg):
    python3 Tools/HideAndSeekAudio/synth_sounds.py Assets/Universes/UniverseData/hide_and_seek/Audio
Each sound is drawn from simple oscillators, filtered noise and a small comb reverb, peak-normalised and
written as Ogg Vorbis. The noise is seeded, so a rerun gives the same sounds.
"""
import numpy as np, wave, sys, os
SR = 44100
rng = np.random.default_rng(7)

def t_(sec): return np.arange(int(SR * sec)) / SR

def env(n, a=0.01, r=0.08):
    e = np.ones(n); na, nr = min(n, int(SR*a)), min(n // 2, int(SR*r))
    if na: e[:na] = np.linspace(0, 1, na)
    if nr: e[-nr:] *= np.linspace(1, 0, nr)
    return e

def osc(freq, wave_='sine'):
    """freq: array of instantaneous Hz."""
    ph = 2*np.pi*np.cumsum(freq)/SR
    if wave_ == 'sine': return np.sin(ph)
    if wave_ == 'saw':  # band-limited-ish saw via few harmonics
        return sum(np.sin(k*ph)/k for k in range(1, 12)) * 0.6
    if wave_ == 'tri': return sum(((-1)**((k-1)//2))*np.sin(k*ph)/k**2 for k in range(1, 12, 2))*0.8
    if wave_ == 'square': return sum(np.sin(k*ph)/k for k in range(1, 14, 2))*0.8

def lowpass(x, cutoff):
    a = np.exp(-2*np.pi*cutoff/SR); y = np.zeros_like(x); s = 0.0
    for i, v in enumerate(x): s = (1-a)*v + a*s; y[i] = s
    return y

def reverb(x, mix=0.25, decay=0.45):
    out = np.concatenate([x, np.zeros(int(SR*0.8))]); dry = out.copy()
    for d, g in ((0.031, 0.7), (0.047, 0.6), (0.071, 0.5), (0.113, 0.4), (0.167, 0.3)):
        n = int(SR*d); tmp = np.zeros_like(out)
        for rep in range(1, 6):
            k = n*rep
            if k >= len(out): break
            tmp[k:] += dry[:-k] * (g*decay**(rep-1))
        out += tmp*mix/2.5
    return out

def cat(*parts): return np.concatenate(parts)
def sil(sec): return np.zeros(int(SR*sec))

def note(f, sec, wave_='sine', vib=0.0, vibhz=5.5, a=0.01, r=0.08, glide=None):
    t = t_(sec); fr = np.full_like(t, f) if glide is None else np.linspace(f, glide, len(t))
    if vib: fr = fr * (1 + vib*np.sin(2*np.pi*vibhz*t))
    return osc(fr, wave_) * env(len(t), a, r)

def cuckoo():
    def call(): return cat(note(784, 0.22, 'tri', a=0.02, r=0.12), sil(0.06), note(659, 0.38, 'tri', a=0.02, r=0.25))
    return reverb(cat(call(), sil(0.25), call()), 0.35)

def owl():
    def hoo(sec, f=392):
        t = t_(sec); fr = f*(1 + 0.04*np.sin(np.pi*t/sec)) * (1 - 0.06*t/sec)
        tone = osc(fr) + 0.25*osc(fr*2)
        breath = lowpass(rng.standard_normal(len(t)), 900)*0.25
        return (tone + breath) * env(len(t), 0.06, sec*0.5)
    return reverb(cat(hoo(0.45), sil(0.18), hoo(0.22, 370), sil(0.06), hoo(0.5, 350)), 0.45)

def squeak():
    def sq(sec, f0, f1):
        t = t_(sec); fr = np.linspace(f0, f1, len(t)) * (1 + 0.03*np.sin(2*np.pi*30*t))
        x = osc(fr, 'saw'); x = lowpass(x, 3500)
        return x * env(len(t), 0.005, 0.05)
    return reverb(cat(sq(0.16, 900, 1700), sil(0.05), sq(0.22, 1700, 800), sil(0.12), sq(0.12, 1000, 1800)), 0.15)

def ghost():
    sec = 1.9; t = t_(sec)
    shape = 300 + 220*np.sin(np.pi*np.clip(t/sec*1.15, 0, 1))**1.5
    fr = shape*(1 + 0.025*np.sin(2*np.pi*5*t))
    x = osc(fr) + 0.35*osc(fr*2.01) + 0.15*osc(fr*3)
    x += lowpass(rng.standard_normal(len(t)), 1200)*0.12
    return reverb(x*env(len(t), 0.25, 0.7), 0.6, 0.6)

def kazoo():
    # The playground "na na na-na na": G G E A G E
    seq = [(392, .22), (392, .22), (330, .3), (440, .22), (392, .22), (330, .42)]
    out = []
    for f, d in seq:
        x = note(f, d, 'saw', vib=0.012, vibhz=6, a=0.015, r=0.05)
        x += lowpass(rng.standard_normal(len(x)), 2500)*0.08*env(len(x), 0.01, 0.05)  # buzz
        out += [lowpass(x, 2800), sil(0.035)]
    return reverb(cat(*out), 0.2)

def whistle():
    t1 = t_(0.32); f1 = 900 + 1500*(t1/0.32)**0.7
    t2 = t_(0.7); f2 = 2400 - 1500*(t2/0.7)**1.2 + 120*np.sin(np.pi*t2/0.7)
    a = osc(f1)*env(len(t1), 0.04, 0.06); b = osc(f2)*env(len(t2), 0.02, 0.3)
    br = lambda n: lowpass(rng.standard_normal(n), 4000)*0.05
    return reverb(cat(a+br(len(a)), sil(0.12), b+br(len(b))), 0.25)

def organ():
    # Toccata-style mordent and a D minor chord on a reedy organ.
    def org(fs, sec, r=0.1):
        t = t_(sec); x = sum(osc(np.full_like(t, f)) + 0.5*osc(np.full_like(t, f*2)) + 0.3*osc(np.full_like(t, f*3)) + 0.2*osc(np.full_like(t, f*0.5)) for f in fs)
        return x/len(fs)*env(len(t), 0.01, r)
    A5, G5, D5 = 880, 784, 587
    x = cat(org([A5], .12), org([G5], .1), org([A5], .5, .1), sil(.12),
            org([G5], .09), org([622.25], .09), org([D5], .09), org([554.37], .3), org([293.66, 349.23, 440, 587.33], 1.1, .6))
    return reverb(x, 0.5, 0.6)

def bell():
    """A clock bell: three strikes of inharmonic partials (Midnight)."""
    def strike(f=196, sec=2.6):
        t = t_(sec); x = np.zeros_like(t)
        for ratio, amp, dec in ((0.5, .5, 1.2), (1, 1, 1.0), (1.19, .45, .9), (1.5, .4, .7), (2.0, .55, .55), (2.52, .3, .4), (3.0, .25, .3), (4.07, .15, .2)):
            x += amp*np.sin(2*np.pi*f*ratio*t)*np.exp(-t/(dec*sec*0.45))
        x[:int(SR*0.004)] *= np.linspace(0, 1, int(SR*0.004))
        click = lowpass(rng.standard_normal(int(SR*0.03)), 3000)*np.linspace(1, 0, int(SR*0.03))*0.6
        x[:len(click)] += click
        return x
    s = strike(); gap = int(SR*0.95); out = np.zeros(gap*2 + len(s))
    for i in range(3): out[i*gap:i*gap+len(s)] += s
    return reverb(out, 0.3, 0.5)

def save(name, x, out, peak=0.89):
    x = x / (np.max(np.abs(x)) + 1e-9) * peak
    # trim trailing silence below -60 dB
    idx = np.where(np.abs(x) > 0.001)[0]; x = x[:idx[-1] + int(SR*0.05)] if len(idx) else x
    path = os.path.join(out, name + '.wav')
    with wave.open(path, 'wb') as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((x*32767).astype(np.int16).tobytes())
    os.system(f'ffmpeg -loglevel error -y -i "{path}" -c:a libvorbis -q:a 5 "{os.path.join(out, name + ".ogg")}" && rm "{path}"')

if __name__ == '__main__':
    out = sys.argv[1]; os.makedirs(out, exist_ok=True)
    for name, fn in (('taunt_cuckoo', cuckoo), ('taunt_owl', owl), ('taunt_squeak', squeak), ('taunt_ghost', ghost),
                     ('taunt_kazoo', kazoo), ('taunt_whistle', whistle), ('taunt_organ', organ), ('midnight_bell', bell)):
        save(name, fn(), out); print(name)
