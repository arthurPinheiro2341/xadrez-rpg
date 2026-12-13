using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using XadrezRpg.Pieces;

namespace XadrezRpg.Combat
{
    public sealed partial class HallMenu
    {
        private sealed class Voice
        {
            public AudioSource source;
            public bool demo, paused;
            public float gain;
        }

        private readonly List<Voice> voices = new();
        private readonly Dictionary<HallCue,int> previousTake = new();
        private readonly bool[] warned = new bool[2];
        private float hoverReady;
        private int demoGeneration;

        internal float Lead(HallCue cue)
        {
            if (Art.cues != null)
                foreach (var entry in Art.cues)
                    if (entry.cue == cue && entry.takes?.Length > 0) return entry.takes[0].contact / 48000f;
            return 0;
        }

        private AudioTake Take(HallCue cue)
        {
            if (Art.cues == null) return default;
            foreach (var group in Art.cues)
            {
                if (group.cue != cue || group.takes == null || group.takes.Length == 0) continue;
                int index = previousTake.TryGetValue(cue, out int last) ? (last + 1) % group.takes.Length : 0;
                previousTake[cue] = index;
                return group.takes[index];
            }
            return default;
        }

        internal void InterfaceSound(HallCue cue)
        {
            if (!sounds || leaving) return;
            if (cue == HallCue.UI_Hover)
            {
                if (Time.unscaledTime < hoverReady || sounds.isPlaying) return;
                hoverReady = Time.unscaledTime + .065f;
            }
            var clip = Take(cue).clip;
            if (!clip) return;
            sounds.clip = clip;
            sounds.Play();
        }

        private Voice AvailableVoice()
        {
            foreach (var voice in voices)
                if (!voice.paused && !voice.source.isPlaying) return voice;
            if (voices.Count >= 12) return null;
            var obj = new GameObject("Efeito da partida");
            obj.transform.SetParent(transform, false);
            var created = new Voice {source = obj.AddComponent<AudioSource>()};
            created.source.playOnAwake = false;
            voices.Add(created);
            return created;
        }

        // contactIn is measured on the animation timeline, not the wall clock.
        // If the lead-in is longer than the animation, trim only the excess before contact.
        internal void Sound(HallCue cue, float contactIn = 0, float gain = 1, bool demo = false)
        {
            if (leaving) return;
            var take = Take(cue);
            if (!take.clip) return;
            StartCoroutine(PlayTake(take, contactIn, gain, demo, demoGeneration));
        }

        private IEnumerator PlayTake(AudioTake take, float contactIn, float gain, bool demo, int generation)
        {
            float Now() => demo ? Time.unscaledTime : Time.time;
            float due = Now() + contactIn - take.contact / 48000f;
            while (Now() < due || (!demo && !Playing && !ShowingResult))
            {
                if (leaving || (demo && generation != demoGeneration) || (!demo && ShowingResult)) yield break;
                yield return null;
            }
            if (leaving || (demo && generation != demoGeneration)) yield break;
            var voice = AvailableVoice();
            if (voice == null) yield break;
            voice.demo = demo;
            var player = voice.source;
            player.clip = take.clip;
            voice.gain = gain;
            player.volume = master * effects * Art.effectsGain * gain;
            player.timeSamples = Mathf.Clamp(Mathf.RoundToInt((Now()-due)*take.clip.frequency),0,take.clip.samples-1);
            player.Play();
        }

        private void PauseVoices(bool pause)
        {
            foreach (var voice in voices)
            {
                if (voice.demo || voice.paused == pause) continue;
                if (pause && voice.source.isPlaying) { voice.source.Pause(); voice.paused = true; }
                if (!pause) { voice.source.UnPause(); voice.paused = false; }
            }
        }

        private void StopDemoSound()
        {
            demoGeneration++;
            foreach (var voice in voices) if (voice.demo) voice.source.Stop();
        }

        private void ApplyVolumes()
        {
            float trackLevel = master * music * Art.musicGain;
            menuTrack.volume = trackLevel * menuFade;
            gameTrack.volume = trackLevel * gameFade;
            float effectLevel = master * effects * Art.effectsGain;
            sounds.volume = effectLevel;
            foreach (var voice in voices) voice.source.volume = effectLevel * voice.gain;
        }

        private void CheckWarning()
        {
            if (!Playing || Clock == null || !Clock.Running) return;
            int index = (int)Clock.Active;
            if (warned[index] || Clock.Remaining(Clock.Active) > lowSeconds) return;
            warned[index] = true;
            Sound(HallCue.Tempo_Baixo);
        }
    }
}
