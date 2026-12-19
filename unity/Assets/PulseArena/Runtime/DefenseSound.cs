using System;
using UnityEngine;

namespace PulseArena
{
    internal enum Cue { Hit, Guard, Alarm, Damage, Clear }

    // Five short single-voice cues. No streaming, microphone, mixer asset or external sample.
    internal sealed class DefenseSound : IDisposable
    {
        readonly AudioSource source;
        readonly AudioClip[] notes = new AudioClip[5];

        public DefenseSound(GameObject owner)
        {
            source = owner.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0;
            int[] tones = { 740, 510, 370, 170, 880 };
            for (int i=0; i<tones.Length; i++)
            {
                const int rate = 22050;
                var data = new float[rate / 5];
                for (int j=0; j<data.Length; j++)
                {
                    double t = (double)j / rate;
                    double envelope = Math.Min(1,t * 180) * Math.Exp(-23*t) * (1-5*t);
                    data[j] = (float)(envelope * Math.Sin(2*Math.PI*tones[i]*t));
                }
                notes[i] = AudioClip.Create("Pulse " + (Cue)i,data.Length,1,rate,false);
                notes[i].SetData(data,0);
            }
        }

        public void Play(Cue cue, int volume, bool vibrate)
        {
            if (volume > 0) source.PlayOneShot(notes[(int)cue],volume * .12f);
#if UNITY_ANDROID && !UNITY_EDITOR
            if (cue == Cue.Damage && vibrate) Handheld.Vibrate();
#endif
        }

        public void Stop() { if (source) source.Stop(); }
        public void Dispose()
        {
            foreach (var note in notes) UnityEngine.Object.Destroy(note);
            if (source) UnityEngine.Object.Destroy(source);
        }
    }
}
