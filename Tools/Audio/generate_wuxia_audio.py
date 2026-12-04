#!/usr/bin/env python3
"""Original deterministic sound design. Requires numpy/scipy; writes PCM WAV + Unity bank.

No recordings, model downloads, voices, or third-party sound packs are used.
Run from any directory. Existing profile tuning is preserved unless --write-profile is set.
"""
from pathlib import Path
import argparse
import json
import uuid
import wave
import numpy as np
from scipy.signal import butter, sosfilt

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'Assets/Wuxia/Resources/Wuxia/Audio'
DOCS = ROOT / 'Docs/WuxiaAudio'
SR = 48000
rng = np.random.default_rng(1806)


def clock(seconds):
    return np.arange(round(seconds * SR)) / SR


def noise(t, low=180, high=6000):
    raw = rng.standard_normal(len(t))
    filtered = sosfilt(butter(2, [low, high], fs=SR, btype='bandpass', output='sos'), raw)
    return filtered / max(np.std(filtered), .001) * .24


def thud(t, hz=100, decay=30):
    return np.sin(2*np.pi*(hz*t+hz*.006*(1-np.exp(-t*70))))*np.exp(-t*decay)


def metal(seconds=.7, bright=1, damping=1):
    t = clock(seconds)
    # Inharmonic bending modes with a dry contact transient and a thin steel ring.
    frequencies = np.array([710, 1193, 1927, 3179, 4681, 6533, 8971]) * bright
    y = np.zeros_like(t)
    for i, hz in enumerate(frequencies):
        hz *= rng.uniform(.965, 1.035)
        y += (.27/(1+i*.38))*np.sin(2*np.pi*hz*t+rng.uniform(-.15,.15))*np.exp(-t*(7+i*2)*damping)
    y += noise(t, 1700, 15000)*np.exp(-t*115)*1.35
    y += thud(t, 170, 55)*.25
    return y*(1-np.exp(-t*1900))


def whoosh(seconds=.32, heavy=False):
    t = clock(seconds)
    phase = t/seconds
    env = np.sin(np.pi*phase)**(2.2 if heavy else 3.5)
    y = noise(t, 180 if heavy else 650, 6200)*env
    y += noise(t, 2400, 12500)*env**3*.38
    y += noise(t, 65, 400)*env*(.8 if heavy else .15)
    # Moving blade's thin edge, deliberately below the broadband component.
    y += np.sin(2*np.pi*np.cumsum(1800-1350*phase)/SR)*env*.023
    return y


def impact(seconds=.38, heavy=False):
    t = clock(seconds)
    y = thud(t, 72 if heavy else 125, 19 if heavy else 32)*.65
    y += noise(t, 280, 6800)*np.exp(-t*32)*1.5
    y += noise(t, 2700, 12000)*np.exp(-t*100)*.65
    y += metal(seconds, .65 if heavy else .9, 3)*.18
    return y


def step(water=True, landing=False):
    t = clock(.43 if water else .22)
    y = thud(t, 88, 48)*(.42 if landing else .22)
    y += noise(t, 500, 5500)*np.exp(-t*50)*.4
    if water:
        y += noise(t, 1200, 10000)*(1-np.exp(-t*160))*np.exp(-t*17)*.72
        for _ in range(9):
            delay = rng.uniform(.025,.24)
            local = np.maximum(t-delay, 0)
            hz = rng.uniform(650,2400)
            y += (t>=delay)*np.sin(2*np.pi*(hz*local+55*(1-np.exp(-local*35))))*np.exp(-local*70)*.09
    else:
        y += noise(t, 2300, 11000)*np.exp(-t*105)*.7
    return y


def warning(danger=False):
    t=clock(.82 if danger else .32)
    y=metal(len(t)/SR, .32 if danger else .64, 1.5)*.32
    if danger:
        y += np.sin(2*np.pi*(58*t+40*t*t))*np.sin(np.pi*t/t[-1])**2*.35
        y += noise(t, 100, 900)*np.sin(np.pi*t/t[-1])**2*.25
    return y


def gesture(kind):
    if kind in ('DuelStart', 'Restart'):
        t=clock(.85); y=metal(.85, .54, .8)*.35
        y[:round(.25*SR)] += whoosh(.25)*.65
        y += thud(t, 100, 15)*.35
        return y
    if kind in ('PlayerDeath', 'BossDeath'):
        t=clock(1.3); y=noise(t, 100, 1400)*np.exp(-t*8)*.3
        offset=round(.18*SR); hit=impact(.5, True)*.7
        y[offset:offset+len(hit)] += hit
        ring=metal(.7, .65, 1.6)*.4; offset=round(.46*SR)
        y[offset:offset+len(ring)]+=ring
        return y
    if kind in ('Victory', 'Defeat'):
        t=clock(2.2); y=np.zeros_like(t)
        # Brief nonverbal result motif, separate from the future full background score.
        notes=[196,294,392] if kind=='Victory' else [196,174.6,130.8]
        for j,hz in enumerate(notes):
            local=np.maximum(t-j*.19,0)
            y+=(t>=j*.19)*np.exp(-local*3.2)*(1-np.exp(-local*900))*(
                np.sin(2*np.pi*hz*local)+.32*np.sin(2*np.pi*hz*2.007*local)+.15*np.sin(2*np.pi*hz*3.98*local))*.2
        y += thud(t,65,10)*.16
        return y
    if kind=='LowHealth':
        t=clock(.65); y=thud(t,54,24)*.45
        delay=round(.17*SR); y[delay:]+=thud(t[:-delay],62,35)*.25
        return y
    if kind in ('PauseOpen','PauseClose'):
        t=clock(.4); y=whoosh(.4)*.35+metal(.4,.9,4)*.2
        return y if kind=='PauseOpen' else y[::-1]
    t=clock(.19 if kind=='UiHover' else .32)
    hz={'UiHover':840,'UiConfirm':1240,'UiCancel':560,'GuardRaise':620}[kind]
    y=noise(t,900,6500)*np.exp(-t*55)*.28
    y+=np.sin(2*np.pi*hz*t)*np.exp(-t*35)*.16
    if kind=='GuardRaise': y+=metal(len(t)/SR,.7,4)*.3
    return y


def create(kind):
    if kind in ('SlashLight','EnemySlash'): return whoosh(.31)
    if kind in ('SlashHeavy','EnemyHeavy'): return whoosh(.48, True)
    if kind=='EnemyThrust': return whoosh(.23)
    if kind=='HitLight': return impact()
    if kind in ('HitHeavy','Hurt'): return impact(.52,True)
    if kind=='BladeClash': return metal(.6,.83,1.5)
    if kind=='PerfectParry': return metal(1.05,1.15,.62)
    if kind=='GuardBreak':
        y=metal(.9,.65,1.3); y+=impact(.9,True)*.8
        return y
    if kind=='Dodge': return whoosh(.37,True)*.65
    if kind=='DodgeLand': return step(True,True)
    if kind=='StepWater': return step(True)
    if kind=='StepStone': return step(False)
    if kind in ('AttackWarning','DangerWarning'): return warning(kind=='DangerWarning')
    return gesture(kind)


def finish(y, peak=.78, loop=False):
    y=sosfilt(butter(2, 28, fs=SR, btype='highpass', output='sos'),y,axis=0)
    y-=np.mean(y,axis=0)
    if loop:
        # Equal-power overlap folds the tail into the beginning, without a silent seam.
        n=SR
        x=np.linspace(0,1,n)[:,None]
        y[:n]=y[-n:]*np.cos(x*np.pi/2)+y[:n]*np.sin(x*np.pi/2)
        y=y[:-n]
    else:
        n=min(96,len(y)//4); y[:n]*=np.linspace(0,1,n)
        n=min(960,len(y)//4); y[-n:]*=np.linspace(1,0,n)
    y*=peak/max(np.max(np.abs(y)),.001)
    return y


def write_wav(path,y):
    path.parent.mkdir(parents=True,exist_ok=True)
    with wave.open(str(path),'wb') as f:
        f.setnchannels(1 if y.ndim==1 else y.shape[1]); f.setsampwidth(2); f.setframerate(SR)
        f.writeframes(np.rint(y*32767).astype('<i2').tobytes())


def soften_ambience(kind, y):
    # Filter the periodic signal in its steady state, without re-normalizing the noise back up.
    # Water's former 700–7000 Hz wash masked music and sword detail when combined with wind/leaves.
    cutoff = {'Water': 2600, 'Wind': 750, 'Leaves': 4200}[kind]
    sos = butter(2, cutoff, fs=SR, btype='lowpass', output='sos')
    return sosfilt(sos, np.tile(y, (3, 1)), axis=0)[-len(y):]


def guid(path):
    return uuid.uuid5(uuid.NAMESPACE_URL,'afterbeat-wuxia-audio/'+str(path.relative_to(ROOT))).hex


def meta(path,audio=False):
    p=Path(str(path)+'.meta')
    if p.exists():
        return p.read_text().split('guid: ')[1].splitlines()[0]
    uid=guid(path)
    extra=''
    if audio:
        extra='''AudioImporter:
  externalObjects: {}
  serializedVersion: 8
  defaultSettings:
    serializedVersion: 2
    loadType: 0
    sampleRateSetting: 0
    sampleRateOverride: 48000
    compressionFormat: 0
    quality: 1
    conversionMode: 0
    preloadAudioData: 1
  platformSettingOverrides: {}
  forceToMono: 0
  normalize: 0
  loadInBackground: 0
  ambisonic: 0
  3D: 1
  userData: Original procedural Wuxia audio
  assetBundleName:
  assetBundleVariant:
'''
    p.write_text('fileFormatVersion: 2\nguid: '+uid+'\n'+extra)
    return uid


# Must match the stable C# enum order; the manifest is also the audition inventory.
CUES=[
    ('SlashLight',3,.61,110),('SlashHeavy',3,.71,100),('EnemySlash',3,.62,105),('EnemyThrust',3,.64,105),('EnemyHeavy',3,.73,95),
    ('HitLight',3,.76,85),('HitHeavy',3,.85,75),('GuardRaise',2,.39,145),('BladeClash',4,.80,60),('PerfectParry',4,.88,25),('GuardBreak',3,.88,30),
    ('Dodge',3,.51,120),('DodgeLand',3,.41,140),('StepWater',4,.31,190),('StepStone',4,.26,190),('Hurt',3,.74,65),('LowHealth',1,.28,160),('PlayerDeath',1,.75,25),('BossDeath',1,.75,25),
    ('AttackWarning',2,.39,70),('DangerWarning',2,.64,45),('DuelStart',1,.57,55),('Restart',1,.48,65),('Victory',1,.57,25),('Defeat',1,.52,25),
    ('UiHover',2,.32,160),('UiConfirm',2,.50,70),('UiCancel',2,.43,80),('PauseOpen',1,.45,60),('PauseClose',1,.40,60)
]


def main():
    args=argparse.ArgumentParser(); args.add_argument('--write-profile',action='store_true'); args=args.parse_args()
    OUT.mkdir(parents=True,exist_ok=True); DOCS.mkdir(parents=True,exist_ok=True)
    entries=[]; rows=[]; samples={}
    for index,(kind,count,volume,priority) in enumerate(CUES):
        clips=[]
        for v in range(count):
            y=finish(create(kind)); path=OUT/'SFX'/f'{kind}_{v+1:02d}.wav'
            write_wav(path,y); uid=meta(path,True); clips.append(uid)
            rows.append({'cue':kind,'variant':v+1,'path':str(path.relative_to(ROOT)),'seconds':round(len(y)/SR,3),'peak_dbfs':round(20*np.log10(np.max(np.abs(y))),2)})
            if v==0: samples[kind]=y
        ui=kind.startswith('Ui') or kind.startswith('Pause')
        entries.append(f'  - id: {index}\n    clips:\n'+''.join(f'    - {{fileID: 8300000, guid: {uid}, type: 3}}\n' for uid in clips)+
            f'    volume: {volume}\n    pitchVariation: {0 if ui or count==1 else .045}\n    cooldown: {.12 if kind.startswith("Step") else .045}\n    priority: {priority}\n    ui: {int(ui)}\n')
    loops={}
    for kind,band,peak in [('Water',(700,7000),.38),('Wind',(70,1100),.30),('Leaves',(1600,11000),.23)]:
        t=clock(13)
        y=np.column_stack([noise(t,*band)*(1+.22*np.sin(t*.8+phase)+.12*np.sin(t*2.1+phase)) for phase in (0,1.3)])
        y=soften_ambience(kind,finish(y,peak,True)); path=OUT/'Ambience'/f'{kind}Loop.wav'
        write_wav(path,y); loops[kind]=meta(path,True)
    for name in ('WuxiaAudioProfile','WuxiaAudio'):
        meta(ROOT/f'Assets/Wuxia/{name}.cs')
    script=meta(ROOT/'Assets/Wuxia/WuxiaAudioProfile.cs')
    profile=OUT/'WuxiaAudioProfile.asset'
    if not profile.exists() or args.write_profile:
        profile.write_text('%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n--- !u!114 &11400000\nMonoBehaviour:\n  m_ObjectHideFlags: 0\n  m_CorrespondingSourceObject: {fileID: 0}\n  m_PrefabInstance: {fileID: 0}\n  m_PrefabAsset: {fileID: 0}\n  m_GameObject: {fileID: 0}\n  m_Enabled: 1\n  m_EditorHideFlags: 0\n'+f'  m_Script: {{fileID: 11500000, guid: {script}, type: 3}}\n  m_Name: WuxiaAudioProfile\n  m_EditorClassIdentifier:\n'+
            ''.join(f'  {slot}Music: {{fileID: 0}}\n' for slot in ('title','exploration','battle','victory','defeat'))+
            '  synchronizeExplorationAndBattle: 0\n  musicFadeSeconds: 1.2\n  combatFadeInSeconds: 1.5\n  combatFadeOutSeconds: 3\n  combatExitHoldSeconds: 4\n  masterVolume: 0.8\n  effectsVolume: 0.8\n  musicVolume: 0.4\n  ambienceVolume: 0.12\n  uiVolume: 0.55\n  waterVolume: 0.32\n  windVolume: 0.45\n  leavesVolume: 0.2\n  combatAmbienceMultiplier: 0.55\n  menuAmbienceMultiplier: 0.2\n'+
            ''.join(f'  {kind.lower()}Loop: {{fileID: 8300000, guid: {uid}, type: 3}}\n' for kind,uid in loops.items())+'  cues:\n'+''.join(entries))
        meta(profile)
    montage=[]; timeline=[]; time=0
    for name in ('DuelStart','SlashLight','SlashHeavy','HitLight','HitHeavy','BladeClash','PerfectParry','GuardBreak','Dodge','DodgeLand','StepWater','StepStone','AttackWarning','DangerWarning','Hurt','PlayerDeath','Victory','Defeat','UiHover','UiConfirm','UiCancel','PauseOpen','PauseClose'):
        timeline.append({'seconds':round(time,2),'cue':name})
        y=samples[name]*.7; montage.extend([y,np.zeros(round(.35*SR))]); time+=(len(y)/SR)+.35
    write_wav(DOCS/'Wuxia_SFX_Preview.wav',np.concatenate(montage))
    (DOCS/'audio-manifest.json').write_text(json.dumps({'sample_rate':SR,'format':'16-bit PCM; SFX mono; ambience stereo','origin':'Original deterministic procedural synthesis; no third-party recordings','cues':rows,'preview_timeline':timeline},indent=2)+'\n')
    print(f'Generated {len(rows)} SFX variants, 3 stereo ambience loops, profile and {time:.1f}s preview.')


if __name__=='__main__': main()
