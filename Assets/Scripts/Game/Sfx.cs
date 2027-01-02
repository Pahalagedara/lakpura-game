using System.Collections.Generic;
using Lakpura.Sim;
using UnityEngine;

namespace Lakpura
{
    public enum Sound { Select, Order, Error, Hit, ArrowHit, Shoot, Crash, Done, Ready, Alarm, AgeUp, Ability, Victory, Defeat, Tap, Chop, Mine, Hammer, Harvest, Ghost, Drums }

    /// <summary>Plays the pack's sounds and the two looping tunes.</summary>
    public class Sfx : MonoBehaviour
    {
        class Entry { public AudioClip[] Clips; public float Volume, Gap, Last = -10f; }

        const float MusicVolume = 0.35f, BattleTime = 10f;
        readonly Dictionary<Sound, Entry> entries = new Dictionary<Sound, Entry>();
        AudioSource effects, calm, battle;
        float battleUntil = -1f, mix; // mix: 0 calm, 1 battle

        /// <summary>0 all sound, 1 no music, 2 silent. Remembered between games.</summary>
        public int Mode { get; private set; }
        public string ModeName { get { return Mode == 0 ? "Sound: on" : Mode == 1 ? "Sound: no music" : "Sound: off"; } }

        void Awake()
        {
            Mode = PlayerPrefs.GetInt("sound", 0);
            effects = Source(null);
            calm = Source("Village_Loop");
            battle = Source("Battle_Loop");
            Add(Sound.Select, 0.5f, 0.1f, "Select_Unit");
            Add(Sound.Order, 0.5f, 0.1f, "Order_Move");
            Add(Sound.Error, 0.6f, 0.2f, "UI_Error");
            Add(Sound.Hit, 0.45f, 0.14f, "Sword_1", "Sword_2", "Sword_3");
            Add(Sound.ArrowHit, 0.45f, 0.1f, "Arrow_Hit");
            Add(Sound.Shoot, 0.35f, 0.12f, "Arrow_Shoot");
            Add(Sound.Crash, 0.8f, 0.3f, "Building_Collapse");
            Add(Sound.Done, 0.7f, 0.3f, "Building_Complete");
            Add(Sound.Ready, 0.6f, 0.3f, "Unit_Ready");
            Add(Sound.Alarm, 0.8f, 2f, "Alarm_Attack");
            Add(Sound.AgeUp, 0.9f, 1f, "Age_Up");
            Add(Sound.Ability, 0.8f, 0.5f, "UI_Confirm");
            Add(Sound.Victory, 0.9f, 1f, "Victory");
            Add(Sound.Defeat, 0.9f, 1f, "Defeat");
            Add(Sound.Tap, 0.5f, 0.05f, "UI_Tap");
            Add(Sound.Chop, 0.3f, 0.22f, "Chop_1", "Chop_2", "Chop_3");
            Add(Sound.Mine, 0.3f, 0.25f, "Mine_1", "Mine_2", "Mine_3");
            Add(Sound.Hammer, 0.35f, 0.22f, "Hammer_1", "Hammer_2", "Hammer_3");
            Add(Sound.Harvest, 0.25f, 1.2f, "Harvest");
            Add(Sound.Ghost, 0.35f, 9f, "Ghost_Wail");
            Add(Sound.Drums, 0.8f, 2.58f, "Ceremony_Drums");
        }

        AudioSource Source(string music)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            if (music == null) return s;
            s.clip = Catalog.Get.Sound(music);
            s.loop = true;
            s.volume = 0;
            return s;
        }

        void Add(Sound s, float volume, float gap, params string[] names)
        {
            entries[s] = new Entry { Volume = volume, Gap = gap, Clips = System.Array.ConvertAll(names, n => Catalog.Get.Sound(n)) };
        }

        public void Play(Sound s)
        {
            var e = entries[s];
            if (Mode == 2 || Time.unscaledTime - e.Last < e.Gap) return; // big fights would stack up otherwise
            e.Last = Time.unscaledTime;
            effects.PlayOneShot(e.Clips[Random.Range(0, e.Clips.Length)], e.Volume);
        }

        /// <summary>The sound of one swing of a villager's tool.</summary>
        public void Work(Unit u)
        {
            Play(u.Order == Order.Build ? Sound.Hammer : u.GatherKind == ResKind.Wood ? Sound.Chop : u.GatherKind == ResKind.Gold ? Sound.Mine : Sound.Harvest);
        }

        /// <summary>Call while there is fighting. The battle tune fades out again some time after the last call.</summary>
        public void Fighting() { battleUntil = Time.unscaledTime + BattleTime; }
        public void Calm() { battleUntil = -1f; }

        public void NextMode() { Mode = (Mode + 1) % 3; PlayerPrefs.SetInt("sound", Mode); }

        void Update()
        {
            mix = Mathf.MoveTowards(mix, Time.unscaledTime < battleUntil ? 1f : 0f, Time.unscaledDeltaTime * 0.6f);
            float level = Mode == 0 ? MusicVolume : 0f;
            Fade(calm, level * (1f - mix));
            Fade(battle, level * mix);
        }

        static void Fade(AudioSource s, float volume)
        {
            s.volume = volume;
            if (volume > 0 && !s.isPlaying) s.Play();
            else if (volume <= 0 && s.isPlaying) s.Pause();
        }
    }
}
