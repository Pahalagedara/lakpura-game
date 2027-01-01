using System;
using UnityEngine;

namespace Lakpura
{
    public enum Sound { Select, Order, Error, Hit, Crash, Done, Ready, Alarm, Fanfare }

    /// <summary>Placeholder sounds made in code. Swap in real clips by filling the clips array.</summary>
    public class Sfx : MonoBehaviour
    {
        const int Rate = 22050;
        AudioSource source;
        AudioClip[] clips;
        readonly float[] last = new float[9];

        void Awake()
        {
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            clips = new AudioClip[9];
            clips[(int)Sound.Select] = Tone(0.07f, 0.25f, 620);
            clips[(int)Sound.Order] = Tone(0.06f, 0.25f, 440, 560);
            clips[(int)Sound.Error] = Tone(0.1f, 0.25f, 210, 170);
            clips[(int)Sound.Hit] = Noise(0.06f, 0.16f);
            clips[(int)Sound.Crash] = Noise(0.6f, 0.4f);
            clips[(int)Sound.Done] = Tone(0.09f, 0.25f, 520, 660, 780);
            clips[(int)Sound.Ready] = Tone(0.08f, 0.2f, 660, 880);
            clips[(int)Sound.Alarm] = Tone(0.16f, 0.35f, 330, 262, 330, 262);
            clips[(int)Sound.Fanfare] = Tone(0.16f, 0.35f, 392, 523, 659, 784);
        }

        public void Play(Sound s)
        {
            int i = (int)s;
            if (Time.unscaledTime - last[i] < 0.07f) return; // big fights would stack up otherwise
            last[i] = Time.unscaledTime;
            source.PlayOneShot(clips[i]);
        }

        static AudioClip Tone(float noteLength, float volume, params float[] notes)
        {
            int per = (int)(noteLength * Rate);
            var data = new float[per * notes.Length];
            for (int i = 0; i < data.Length; i++)
            {
                float t = (i % per) / (float)Rate, fade = 1f - (i % per) / (float)per, attack = Mathf.Min(1f, (i % per) / 60f);
                float w = t * notes[i / per] * Mathf.PI * 2f;
                data[i] = (Mathf.Sin(w) + 0.3f * Mathf.Sin(w * 2f)) * fade * attack * volume;
            }
            return Make("tone", data);
        }

        static AudioClip Noise(float length, float volume)
        {
            var rng = new System.Random(3);
            var data = new float[(int)(length * Rate)];
            float low = 0;
            for (int i = 0; i < data.Length; i++)
            {
                low += ((float)rng.NextDouble() * 2f - 1f - low) * 0.25f;
                float fade = 1f - i / (float)data.Length;
                data[i] = low * fade * fade * volume * 2f;
            }
            return Make("noise", data);
        }

        static AudioClip Make(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
