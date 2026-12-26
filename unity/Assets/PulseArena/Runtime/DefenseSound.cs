using System;
using UnityEngine;

namespace PulseArena
{
    internal enum Cue { Hit, Guard, Alarm, Damage, Clear }

    // Match cues, equipment confirmation and gun effects are generated once
    // at first use, with a short attack and a taper to silence at both boundaries.
    internal sealed class DefenseSound : IDisposable
    {
        const int Rate = 22050;
        const int Equip = 5;
        readonly AudioSource source;
        readonly AudioClip[] notes = new AudioClip[Equip+1+DefenseRound.GunCount];

        static float[] Synthesize(int index)
        {
            var data = new float[Rate/5];
            for (int j=0;j<data.Length;j++)
            {
                double t = (double)j/Rate, phase = 2*Math.PI*t;
                double attack = Math.Min(1,t*180);
                double envelope = attack*Math.Exp(-12*t)*(1-5*t);
                double signal;
                switch (index)
                {
                    case (int)Cue.Hit:
                        signal = Math.Sin(phase*(990-1350*t))*.73 + Math.Sin(phase*1485)*.27;
                        break;
                    case (int)Cue.Guard:
                        signal = Math.Sin(phase*440)*.65 + Math.Sin(phase*660)*.35;
                        break;
                    case (int)Cue.Alarm:
                        signal = Math.Sin(phase*370)*(.65+.35*Math.Cos(phase*10));
                        break;
                    case (int)Cue.Damage:
                        signal = Math.Sin(phase*(220-360*t)+.35*Math.Sin(phase*95));
                        break;
                    case (int)Cue.Clear:
                        signal = Math.Sin(phase*(660+1250*t))*.6 + Math.Sin(phase*1320)*.4;
                        break;
                    case Equip:
                        signal = Math.Sin(phase*587)*.65 + Math.Sin(phase*880)*.35;
                        break;
                    default:
                        // Short descending electronic transients, one timbre per gun.
                        int gun = index - Equip - 1;
                        double peak = gun == 4 ? 300 : 1450 - gun*234;
                        signal = .72*Math.Sin(phase*peak*(1-2.2*t)) +
                            .28*Math.Sin(phase*peak*1.67 + 2*Math.Sin(phase*(40+gun*19)));
                        break;
                }
                data[j] = (float)(signal*envelope);
            }
            return data;
        }

        public DefenseSound(GameObject owner)
        {
            source = owner.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0;
            for (int i=0;i<notes.Length;i++)
            {
                var data = Synthesize(i);
                string label = i > Equip ? ((Emitter)(i-Equip-1)).ToString() : i == Equip ? "Equip" : ((Cue)i).ToString();
                notes[i] = AudioClip.Create("Pulse " + label,data.Length,1,Rate,false);
                notes[i].SetData(data,0);
            }
        }

        public void PlayGun(Emitter gun, int volume)
        {
            if (volume > 0) source.PlayOneShot(notes[Equip+1+(int)gun],volume*.075f);
        }

        public void PlayEquip(int volume)
        {
            if (volume > 0) source.PlayOneShot(notes[Equip],volume*.12f);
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
