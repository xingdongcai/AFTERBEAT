#!/usr/bin/env python3
"""Import the user's sample-zero-aligned calm/battle exports without shifting either timeline.
Requires ffmpeg, numpy, scipy. No independent trimming, resampling offsets or time stretching.
"""
from pathlib import Path
import argparse
import hashlib
import json
import shutil
import subprocess
import tempfile
import uuid
import numpy as np
from scipy.io import wavfile

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT/'Assets/Wuxia/Resources/Wuxia/Audio/Music'
DOCS = ROOT/'Docs/WuxiaAudio'
GAIN_DB = -3.64  # Common gain: measured battle -16.36 -> -20 LUFS; retain their relative balance.


def main():
    parser=argparse.ArgumentParser();parser.add_argument('calm',type=Path);parser.add_argument('battle',type=Path);args=parser.parse_args()
    OUT.mkdir(parents=True,exist_ok=True);(DOCS/'MusicSources').mkdir(parents=True,exist_ok=True)
    tracks=[];rows=[]
    with tempfile.TemporaryDirectory(prefix='wuxia-pair-') as scratch:
        for role,original,source_lufs in [('FadeIn',args.calm,-17.40),('Battle',args.battle,-16.36)]:
            archive=DOCS/'MusicSources'/f'Aligned_{role}_Original.m4a'
            if original.resolve()!=archive.resolve():shutil.copy2(original,archive)
            decoded=Path(scratch)/f'{role}.wav'
            subprocess.run(['ffmpeg','-v','error','-y','-i',str(archive),'-ar','48000','-ac','2','-c:a','pcm_f32le',str(decoded)],check=True)
            sr,x=wavfile.read(decoded);x=x.astype(np.float64)*10**(GAIN_DB/20)
            # Both boundaries get the same tiny envelope, without removing or adding any sample.
            ramp=round(.005*sr);x[:ramp]*=np.linspace(0,1,ramp)[:,None];x[-ramp:]*=np.linspace(1,0,ramp)[:,None]
            assert np.max(np.abs(x))<.9
            tracks.append(x)
            path=OUT/f'WaterCourt_Aligned_{role}.wav'
            wavfile.write(path,sr,np.rint(x*32767).astype(np.int16))
            uid=uuid.uuid5(uuid.NAMESPACE_URL,'afterbeat/'+str(path.relative_to(ROOT))).hex
            meta=Path(str(path)+'.meta')
            if not meta.exists():
                meta.write_text(f'''fileFormatVersion: 2
guid: {uid}
AudioImporter:
  externalObjects: {{}}
  serializedVersion: 8
  defaultSettings:
    serializedVersion: 2
    loadType: 1
    sampleRateSetting: 0
    sampleRateOverride: 48000
    compressionFormat: 1
    quality: 0.9
    conversionMode: 0
    preloadAudioData: 1
  platformSettingOverrides: {{}}
  forceToMono: 0
  normalize: 0
  loadInBackground: 0
  ambisonic: 0
  3D: 1
  userData: User-provided aligned music pair; preserve sample zero and full length
  assetBundleName:
  assetBundleVariant:
''')
            rows.append({'role':role,'user_path':str(original),'archived_original':str(archive.relative_to(ROOT)),
                         'source_sha256':hashlib.sha256(archive.read_bytes()).hexdigest(),
                         'output':str(path.relative_to(ROOT)),'guid':uid,'sample_rate':sr,'channels':2,'frames':len(x),
                         'seconds':len(x)/sr,'source_lufs':source_lufs,'expected_output_lufs':source_lufs+GAIN_DB,
                         'output_peak_dbfs':float(20*np.log10(np.max(np.abs(x))))})
        assert tracks[0].shape==tracks[1].shape,'Aligned exports must have identical decoded sample counts.'
        peaks=[]
        for blend in np.linspace(0,1,11):
            mixed=tracks[0]*np.cos(blend*np.pi/2)+tracks[1]*np.sin(blend*np.pi/2)
            peak=float(np.max(np.abs(mixed)));assert peak<.95
            peaks.append({'battle_blend':float(blend),'peak_dbfs':float(20*np.log10(peak))})
        start=30*sr;length=22*sr;t=np.arange(length)/sr
        blend=np.clip((t-6)/4,0,1)
        preview=tracks[0][start:start+length]*np.cos(blend[:,None]*np.pi/2)+tracks[1][start:start+length]*np.sin(blend[:,None]*np.pi/2)
        preview[:sr//10]*=np.linspace(0,1,sr//10)[:,None];preview[-sr//2:]*=np.linspace(1,0,sr//2)[:,None]
        wavfile.write(DOCS/'Aligned_Music_Preview.wav',sr,np.rint(preview*32767).astype(np.int16))
    report={'result':'PASS','source_alignment':'User states both exports are aligned at their start; decoded sample counts also match.',
            'processing':{'shared_gain_db':GAIN_DB,'boundary_ramp_seconds':.005,'trimmed_samples':0,'padded_samples':0,'pitch_or_tempo_change':False},
            'tracks':rows,'equal_power_mix_peak_checks':peaks,
            'preview':{'source_start_seconds':30,'length_seconds':22,'calm_seconds':6,'fade_seconds':4,'battle_seconds':12},
            'notes':'Keep both clips on the same DSP start time and running while one is muted. Complete mixes crossfade; they are not additive isolated instrument stems.'}
    (DOCS/'MusicSources/AlignedPair_Preparation.json').write_text(json.dumps(report,ensure_ascii=False,indent=2)+'\n')
    print(json.dumps({'frames_each':len(tracks[0]),'seconds_each':len(tracks[0])/sr,'common_gain_db':GAIN_DB,'mix_max_peak_dbfs':max(p['peak_dbfs'] for p in peaks)},indent=2))


if __name__=='__main__':main()
