#!/usr/bin/env python3
"""Prepare the user's title/exploration score, retaining its original musical structure.
Requires ffmpeg, numpy and scipy. Does not modify the user's source or the Unity profile.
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
OUT = ROOT / 'Assets/Wuxia/Resources/Wuxia/Audio/Music'
DOCS = ROOT / 'Docs/WuxiaAudio/MusicSources'


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('source', type=Path)
    args = parser.parse_args()
    OUT.mkdir(parents=True, exist_ok=True); DOCS.mkdir(parents=True, exist_ok=True)
    original = DOCS / 'MistCourtyardDuel_Original.m4a'
    if args.source.resolve() != original.resolve(): shutil.copy2(args.source, original)
    path = OUT / 'MistCourtyard_Title_Exploration.wav'
    with tempfile.TemporaryDirectory(prefix='wuxia-score-') as scratch:
        decoded = Path(scratch) / 'decoded.wav'
        rendered = Path(scratch) / 'loop.wav'
        subprocess.run(['ffmpeg', '-v', 'error', '-y', '-i', str(original), '-ar', '48000', '-ac', '2',
                        '-c:a', 'pcm_f32le', str(decoded)], check=True)
        sr, data = wavfile.read(decoded)
        original_frames = len(data)
        # Preserve the existing dynamics: source measured -16.60 LUFS / -3.50 dBTP.
        data = data.astype(np.float64) * 10**(-3.4/20)
        # Remove only near-silent codec padding, leaving 50 ms on either side.
        active = np.flatnonzero(np.max(np.abs(data), axis=1) > 10**(-65/20))
        first = max(0, active[0] - sr//20); last = min(len(data), active[-1] + sr//20)
        data = data[first:last]
        # The score has a composed ending and opening. Fold their quiet tails together;
        # this is a click-safe full-song loop, not a claim of bar/phase-aligned stems.
        overlap = sr//2
        phase = np.linspace(0, np.pi/2, overlap)[:, None]
        data[:overlap] = data[-overlap:] * np.cos(phase) + data[:overlap] * np.sin(phase)
        data = data[:-overlap]
        peak = float(np.max(np.abs(data)))
        assert peak < .9
        wavfile.write(rendered, sr, np.round(data*32767).astype(np.int16))
        # Keep lossless PCM as the import source; Unity compresses the streaming build asset.
        shutil.copyfile(rendered, path)
        report = {
            'source': str(args.source), 'archived_original': str(original.relative_to(ROOT)),
            'source_sha256': hashlib.sha256(original.read_bytes()).hexdigest(),
            'source_role': 'User supplied title and ordinary-movement BGM; not a battle variation',
            'source_duration_seconds': original_frames/sr, 'source_lufs': -16.6, 'source_true_peak_dbfs': -3.5,
            'processing': {'linear_gain_db': -3.4, 'trim_start_seconds': first/sr,
                           'trim_end_seconds': (original_frames-last)/sr, 'circular_overlap_seconds': .5,
                           'tempo_or_pitch_changed': False},
            'output': str(path.relative_to(ROOT)), 'output_seconds': len(data)/sr,
            'output_pcm_peak_dbfs': float(20*np.log10(peak)),
            'output_sample_rate': sr, 'output_channels': 2,
            'loop_seam_sample_delta': float(np.max(np.abs(data[0]-data[-1]))),
            'battle_variation': 'Not yet provided. Keep original score playing on engagement until a separate battle asset is assigned.'
        }
    meta = Path(str(path)+'.meta')
    if not meta.exists():
        guid = uuid.uuid5(uuid.NAMESPACE_URL, 'afterbeat/'+str(path.relative_to(ROOT))).hex
        meta.write_text(f'''fileFormatVersion: 2
guid: {guid}
AudioImporter:
  externalObjects: {{}}
  serializedVersion: 8
  defaultSettings:
    serializedVersion: 2
    loadType: 2
    sampleRateSetting: 0
    sampleRateOverride: 48000
    compressionFormat: 1
    quality: 0.85
    conversionMode: 0
    preloadAudioData: 0
  platformSettingOverrides: {{}}
  forceToMono: 0
  normalize: 0
  loadInBackground: 1
  ambisonic: 0
  3D: 1
  userData: User-supplied title and exploration score
  assetBundleName:
  assetBundleVariant:
''')
    (DOCS/'MistCourtyard_Preparation.json').write_text(json.dumps(report, indent=2, ensure_ascii=False)+'\n')
    print(json.dumps(report, indent=2, ensure_ascii=False))


if __name__ == '__main__': main()
