"""Original procedural score and foley for Xadrez RPG (Python + NumPy).

No samples, recordings, downloaded music or external generation service.
Run from the repository root. Outputs 44.1 kHz / 16-bit WAV.
"""
from pathlib import Path
import argparse
import json
import wave
import numpy as np

SR = 44100
ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'Game/Assets/_Game/Audio'
RNG = np.random.default_rng(2341)


def hz(note):
    return 440 * 2 ** ((note - 69) / 12)


def pluck(note, duration=1.4, soft=False):
    t = np.arange(round(duration * SR)) / SR
    f = hz(note)
    signal = np.zeros(len(t))
    for h in range(1, 10):
        decay = (2.3 if soft else 3.8) + h * .72
        signal += np.sin(2 * np.pi * f * h * t) * np.exp(-t * decay) / h ** 1.55
    return signal * (1 - np.exp(-t * 900))


def flute(note, duration):
    t = np.arange(round(duration * SR)) / SR
    f = hz(note)
    phase = 2 * np.pi * f * t + .035 * np.sin(2 * np.pi * 4.7 * t)
    tone = np.sin(phase) + .16 * np.sin(2 * phase) + .045 * np.sin(3 * phase)
    env = np.minimum(t / .065, 1) * np.minimum(np.maximum(duration - t, 0) / .13, 1)
    return tone * env * (.92 + .08 * np.sin(2 * np.pi * 1.4 * t))


def add(buf, sound, when, gain, pan=0, wrap=False):
    start = round(when * SR)
    stereo = sound[:, None] * np.array([np.sqrt((1 - pan) / 2), np.sqrt((1 + pan) / 2)]) * gain
    if wrap:
        indices = (np.arange(len(sound)) + start) % len(buf)
        np.add.at(buf, indices, stereo)
    elif start < len(buf):
        length = min(len(sound), len(buf) - start)
        buf[start:start + length] += stereo[:length]


def save(relative, samples, peak=.8):
    path = OUT / relative
    path.parent.mkdir(parents=True, exist_ok=True)
    samples = np.nan_to_num(samples)
    samples -= samples.mean(axis=0)
    maximum = np.max(np.abs(samples))
    samples *= peak / max(maximum, 1e-9)
    # Micro-fade effects only; music is rendered with circular tails for looping.
    if relative.startswith('SFX'):
        fade = min(441, len(samples) // 8)
        samples[:fade] *= np.linspace(0, 1, fade)
        samples[-fade:] *= np.linspace(1, 0, fade)
    with wave.open(str(path), 'wb') as stream:
        stream.setnchannels(1 if samples.ndim == 1 else samples.shape[1])
        stream.setsampwidth(2)
        stream.setframerate(SR)
        stream.writeframes(np.round(samples * 32767).astype('<i2').tobytes())
    return {'file': relative, 'seconds': round(len(samples) / SR, 3),
            'channels': 1 if samples.ndim == 1 else samples.shape[1],
            'peak': round(float(np.max(np.abs(samples))), 4)}


def score():
    beat = 60 / 88
    bar = 4 * beat
    music = np.zeros((round(32 * bar * SR), 2), dtype=np.float64)
    # G major: G, D/F#, Em, C, G/B, Am, D, G. Original two-part melody.
    chords = [(43, [55, 59, 62]), (42, [54, 57, 62]),
              (40, [55, 59, 64]), (36, [55, 60, 64]),
              (35, [55, 59, 62]), (33, [57, 60, 64]),
              (38, [54, 57, 62]), (43, [55, 59, 62])]
    phrases = [
        [(0, 71, 1), (1, 74, 1), (2, 79, 1.5), (3.5, 78, .5)],
        [(0, 76, 1), (1, 74, 1.5), (2.5, 69, .5), (3, 74, .8)],
        [(0, 71, 1), (1, 76, 1), (2, 74, 1), (3, 71, .8)],
        [(0, 72, 1.5), (1.5, 71, .5), (2, 69, 1.7)],
        [(0, 67, 1), (1, 71, 1), (2, 74, 1), (3, 79, .8)],
        [(0, 76, 1.5), (1.5, 74, .5), (2, 72, 1), (3, 71, .8)],
        [(0, 69, 1), (1, 66, 1), (2, 69, 1), (3, 74, .8)],
        [(0, 71, 1), (1, 69, .8), (2, 67, 1.75)],
    ]
    for b in range(32):
        bass, chord = chords[b % 8]
        when = b * bar
        add(music, pluck(bass, 2.2, True), when, .20, -.05, True)
        add(music, pluck(bass + 12, 1.4, True), when + 2 * beat, .095, .1, True)
        pattern = [0, 1, 2, 1, 0, 2, 1, 2]
        for i, pos in enumerate(pattern):
            velocity = .105 * (1 if i % 2 == 0 else .74)
            add(music, pluck(chord[pos] + 12, 1.45),
                when + i * beat / 2, velocity, -.4, True)
        # Sparse upper harp answers, lighter than the lead.
        if b % 2 == 1:
            for i, note in enumerate(reversed(chord)):
                add(music, pluck(note + 24, 1.8, True),
                    when + (2.5 + i * .5) * beat, .035, .48, True)
        phrase = phrases[b % 8]
        if 16 <= b < 24:
            phrase = [(p, n + (12 if n < 72 else 0), d) for p, n, d in phrase]
        for p, note, duration in phrase:
            add(music, flute(note, duration * beat), when + p * beat,
                .092 if b < 16 else .102, .22, True)
    # Small circular room reflections: same energy at both loop boundaries.
    dry = music.copy()
    for delay, gain in [(.071, .10), (.127, .075), (.213, .045)]:
        music += np.roll(dry[:, ::-1], round(delay * SR), axis=0) * gain
    return music


def wood(seed, attack=False):
    rng = np.random.default_rng(seed)
    duration = .52 if attack else .28
    t = np.arange(round(duration * SR)) / SR
    noise = rng.standard_normal(len(t))
    # Resonant wooden body plus a soft, short contact transient.
    result = np.zeros(len(t))
    base = (165 if attack else 310) * rng.uniform(.95, 1.05)
    for ratio, amount in [(1, 1), (1.57, .55), (2.39, .28), (3.82, .12)]:
        result += amount * np.sin(2 * np.pi * base * ratio * t) * np.exp(-t * (22 if attack else 38) * ratio ** .35)
    filtered = np.convolve(noise, np.ones(5) / 5, mode='same')
    result += filtered * np.exp(-t * 130) * (.65 if attack else .35)
    result *= 1 - np.exp(-t * 2400)
    if attack:
        # Short air movement before the solid hit; no voices or metal blast.
        lead = round(.055 * SR)
        result = np.pad(result, (lead, 0))
        air = rng.standard_normal(lead)
        air = np.convolve(air, np.ones(17) / 17, mode='same')
        result[:lead] += air * np.sin(np.linspace(0, np.pi, lead)) * .24
    return result


def bowed(note, duration):
    """Short bowed-string ensemble approximation, softer than a brass lead."""
    t = np.arange(round(duration * SR)) / SR
    tone = np.zeros(len(t))
    for detune in [-.002, .0015]:
        phase = 2 * np.pi * hz(note) * (1 + detune) * t
        for h in range(1, 9):
            tone += np.sin(h * phase) / h ** 1.6
    envelope = np.minimum(t / .035, 1) * np.minimum((duration - t) / .085, 1)
    return tone * envelope * .5


def drum(kind, seed):
    rng = np.random.default_rng(seed)
    duration = .46 if kind == 'low' else .16
    t = np.arange(round(duration * SR)) / SR
    noise = rng.standard_normal(len(t))
    if kind == 'low':
        phase = 2 * np.pi * (81 * t + 1.8 * (1 - np.exp(-t * 22)))
        body = np.sin(phase) * np.exp(-t * 14)
        body += .32 * np.sin(2 * np.pi * 151 * t) * np.exp(-t * 22)
        body += .12 * np.convolve(noise, np.ones(7) / 7, mode='same') * np.exp(-t * 70)
    elif kind == 'rim':
        body = (.6 * np.sin(2 * np.pi * 720 * t) + .3 * np.sin(2 * np.pi * 1130 * t)) * np.exp(-t * 62)
        body += .32 * noise * np.exp(-t * 85)
    else:
        body = (noise - np.roll(noise, 1)) * np.exp(-t * 43) * .15
    return body * (1 - np.exp(-t * 1600))


def gameplay_score():
    """112 BPM, 32 bars; circular tails and no intro/outro silence."""
    beat = 60 / 112
    bar = 4 * beat
    music = np.zeros((round(32 * bar * SR), 2))
    chords = [(40, [55, 59, 64]), (36, [55, 60, 64]),
              (43, [55, 59, 62]), (38, [54, 57, 62]),
              (40, [55, 59, 64]), (33, [57, 60, 64]),
              (38, [54, 57, 62]), (35, [54, 59, 63])]
    # Original lively answering phrases, linked harmonically to the menu.
    phrases = [
        [(0, 76, .7), (.75, 79, .45), (1.5, 78, .45), (2, 76, .7), (3, 74, .45), (3.5, 71, .4)],
        [(0, 72, .7), (1, 76, .7), (2, 79, .45), (2.5, 76, .45), (3, 74, .8)],
        [(0, 74, .45), (.5, 71, .45), (1, 67, .7), (2, 71, .45), (2.5, 74, .45), (3, 79, .8)],
        [(0, 78, .7), (1, 76, .45), (1.5, 74, .45), (2, 69, .7), (3, 74, .8)],
        [(0, 76, .45), (.5, 78, .45), (1, 79, .8), (2, 83, .7), (3, 79, .8)],
        [(0, 81, .7), (1, 79, .45), (1.5, 76, .45), (2, 72, .7), (3, 76, .8)],
        [(0, 78, .45), (.5, 76, .45), (1, 74, .7), (2, 69, .45), (2.5, 74, .45), (3, 78, .8)],
        [(0, 75, .7), (1, 78, .7), (2, 75, .45), (2.5, 71, .45), (3, 75, .8)],
    ]
    low, rim, shake = drum('low', 7), drum('rim', 8), drum('shake', 9)
    for b in range(32):
        when = b * bar
        bass, chord = chords[b % 8]
        for p in [0, 1.5, 2, 3.5]:
            add(music, pluck(bass, 1, True), when + p * beat, .17 if p % 2 == 0 else .095, -.08, True)
        for i, index in enumerate([0, 2, 1, 2, 0, 1, 2, 1]):
            add(music, pluck(chord[index] + 12, .9), when + i * beat / 2,
                .115 if i % 2 == 0 else .09, -.4, True)
        for p in [.5, 1.5, 2.5, 3.5]:
            for note in chord:
                add(music, bowed(note, .38), when + p * beat, .035, .42, True)
        for p in [0, 2, 2.75]:
            add(music, low, when + p * beat, .16 if p != 2.75 else .07, -.12, True)
        for p in [1, 3]:
            add(music, rim, when + p * beat, .055, .2, True)
        for i in range(8):
            add(music, shake, when + i * beat / 2, .065 if i % 2 == 0 else .04, .55, True)
        # Fills remain short to keep the groove continuous at the loop seam.
        if b % 4 == 3:
            for i in range(3):
                add(music, rim, when + (3.25 + i * .25) * beat, .025 + .008 * i, .1, True)
        phrase = phrases[b % 8]
        for p, note, d in phrase:
            add(music, flute(note, d * beat), when + p * beat, .105, .08, True)
        if 16 <= b < 24:
            for p, note, d in phrase:
                add(music, pluck(note - 12, .8), when + p * beat, .045, -.25, True)
    dry = music.copy()
    for delay, gain in [(.061, .09), (.113, .065), (.187, .04)]:
        music += np.roll(dry[:, ::-1], round(delay * SR), axis=0) * gain
    return music


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--gameplay-only', action='store_true', help='Preserve existing menu music and effects.')
    args = parser.parse_args()
    manifest = OUT / 'audio_manifest.json'
    records = json.loads(manifest.read_text(encoding='utf-8')) if args.gameplay_only and manifest.exists() else []
    if not args.gameplay_only:
        records.append(save('Music/Salao_Alegre_Loop.wav', score(), .72))
        for i in range(1, 4):
            records.append(save(f'SFX/Peca_Movimento_0{i}.wav', wood(100 + i), .53))
            records.append(save(f'SFX/Ataque_Impacto_0{i}.wav', wood(200 + i, True), .78))
    gameplay = save('Music/Partida_Aventura_Loop.wav', gameplay_score(), .78)
    records = [r for r in records if r['file'] != gameplay['file']] + [gameplay]
    manifest.write_text(json.dumps(records, indent=2), encoding='utf-8')
    print(json.dumps(records, indent=2))


if __name__ == '__main__':
    main()
