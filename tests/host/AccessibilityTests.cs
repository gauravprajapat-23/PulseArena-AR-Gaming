using NUnit.Framework;
using UnityEngine;

namespace PulseArena.Tests
{
    public sealed partial class OfflineLabTests
    {
        [Test]
        public void LowGraphicsMutesDamageAndKeepsTheUserPreference()
        {
            ReturnHome();
            Tap("Settings");
            Tap("Haptics · Off");
            Tap("Graphics · Standard");
            Expect("Haptics · Muted");
            Tap("Haptics · Muted");
            Open();
            Tap("Options");
            Expect("Haptics · Muted");
            Tap("Back");
            StartMode("Core Guardian");
            Advance(31);
            Assert.Less(ArenaArt.Current.Reactor,100);
            Assert.Zero(Handheld.Vibrations);
            Tap("Pause");
            Tap("End round");
            ReturnHome();
            Tap("Settings");
            Tap("Graphics · Low");
            Expect("Haptics · On");
        }

        [TestCase("Core Guardian",16)]
        [TestCase("Drone Defense",46)]
        public void ImminentStrikeAndDamageRemainReadableWithoutSoundOrVibration(string mode,int steps)
        {
            Tap("Options");
            Tap("Sound · 2/3");
            Tap("Sound · 3/3");
            Expect("Sound · Off");
            Tap("Reduced motion · Off");
            Tap("High contrast · Off");
            Tap("Back");
            StartMode(mode);
            Expect("Strike in");
            Advance(steps);
            Expect("Incoming");
            Assert.Zero(ArenaArt.Current.Strikes);
            Advance(15);
            Assert.AreEqual(1,ArenaArt.Current.Strikes);
            Expect("-"+ArenaArt.Current.LastDamage+" core");
            Assert.Zero(AudioSource.Played.Count);
            Assert.Zero(Handheld.Vibrations);
            Tap("Pause");
            Expect("High contrast · On");
            Expect("Reduced motion · On");
        }

        [Test]
        public void HighContrastTargetLabUsesTextForBothAimStates()
        {
            Tap("High contrast · Off");
            Tap("I’m 18+ and ready");
            Place();
            Expect("Locked · Pulse now");
            HostScene.Aim = new Vector3(1,0,0);
            Advance();
            Expect("Aim or tap the prism");
            Expect("Tracking");
            Assert.GreaterOrEqual(GUI.Labels["Pause"].height,48);
            Assert.GreaterOrEqual(GUI.Labels["Pulse"].height,48);
        }
    }
}
