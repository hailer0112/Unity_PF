using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Storybook
{
    // Folder names under Resources/Audio/Sfx. A folder may hold several clips; one is picked at random.
    // A missing or empty folder is silent, so sounds can be added or swapped without code changes.
    public enum Sfx
    {
        Swing, SwingHeavy, Dash, BasicHit, SkillHit,
        AzureSlash, StormBurst, CloneSlashCast, CloneSlashStrike, AfterimageBurst,
        Windstep, WindPressure, WindBlessing, TyphoonCast, TyphoonLoop, TyphoonBurst, ManaLack,
        PlayerHurt, PlayerDeath, MonsterDeath, MonsterWindup, ArcherShot, TurtleCharge,
        PufferInflate, PufferExplode, ExecutionerSlam, ExecutionerDive, ExecutionerSlash,
        KingTrident, KingGeyser, KingWave, KingRoar, Purification, ChapterClear,
        RoomClear, GateLock, GateOpen, SpawnWarning, ChestOpen,
        FragmentPickup, HpPickup, MpPickup, RelicPickup, Purchase, Fountain, Portal, FastTravel,
        UiOpen, UiClose, UiSelect, UiConfirm, MapOpen, MapClose, AltarStart, UpgradeChosen,
        Count
    }

    // Folder names under Resources/Audio/Bgm.
    public enum Bgm { None, Title, Archive, Explore, Combat, Trial, Boss }

    // All game audio is 2D: the quarter-view camera keeps every room on screen, so distance falloff
    // would only make sounds quieter at random. Created on first use and kept across scenes.
    public sealed class GameAudio : MonoBehaviour
    {
        const string SfxVolumeKey = "settings.sfxVolume", BgmVolumeKey = "settings.bgmVolume";
        const int VoiceCount = 24;
        const float MusicLevel = .5f, CrossfadeSeconds = 1.2f;

        struct Profile
        {
            public float Volume, Pitch, Interval;
            public int Voices;
            public Profile(float volume, float pitch = .06f, float interval = .04f, int voices = 3)
            {
                Volume = volume;
                Pitch = pitch;
                Interval = interval;
                Voices = voices;
            }
        }

        static GameAudio instance;
        static bool quitting;

        readonly AudioClip[][] clips = new AudioClip[(int)Sfx.Count][];
        readonly float[] lastPlayed = new float[(int)Sfx.Count];
        readonly AudioSource[] voices = new AudioSource[VoiceCount];
        readonly Sfx[] voiceSound = new Sfx[VoiceCount];
        readonly Dictionary<Bgm, AudioClip> music = new();
        AudioSource musicA, musicB;
        AudioListener fallbackListener;
        Bgm currentMusic = Bgm.None;
        float fade = 1f;
        PalaceDungeon dungeon;
        PlayerHealth player;
        float nextSceneSearch;

        public static float SfxVolume { get; private set; } = 1f;
        public static float BgmVolume { get; private set; } = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            instance = null;
            quitting = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() => EnsureInstance();

        static GameAudio EnsureInstance()
        {
            if (instance != null || quitting) return instance;
            var root = new GameObject("Game audio");
            DontDestroyOnLoad(root);
            instance = root.AddComponent<GameAudio>();
            return instance;
        }

        public static void Play(Sfx sound, float volume = 1f)
        {
            var audio = EnsureInstance();
            if (audio != null) audio.PlayInternal(sound, volume);
        }

        // A looping sound owned by host: it stops when host is destroyed. Starts silent; the caller
        // drives volume up to LoopVolume so it can fade in and out with the effect.
        public static AudioSource AttachLoop(GameObject host, Sfx sound)
        {
            var audio = EnsureInstance();
            if (audio == null || host == null) return null;
            var set = audio.ClipsOf(sound);
            if (set.Length == 0) return null;
            var source = host.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
            source.volume = 0f;
            source.clip = set[Random.Range(0, set.Length)];
            source.Play();
            return source;
        }

        public static float LoopVolume(Sfx sound) => ProfileOf(sound).Volume * SfxVolume;

        AudioClip[] ClipsOf(Sfx sound) => clips[(int)sound] ??= Resources.LoadAll<AudioClip>("Audio/Sfx/" + sound);

        internal static void SetSfxVolume(float value)
        {
            SfxVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(SfxVolumeKey, SfxVolume);
            PlayerPrefs.Save();
        }

        internal static void SetBgmVolume(float value)
        {
            BgmVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(BgmVolumeKey, BgmVolume);
            PlayerPrefs.Save();
        }

        void Awake()
        {
            SfxVolume = PlayerPrefs.GetFloat(SfxVolumeKey, 1f);
            BgmVolume = PlayerPrefs.GetFloat(BgmVolumeKey, 1f);
            for (int i = 0; i < VoiceCount; i++) voices[i] = CreateSource(false);
            musicA = CreateSource(true);
            musicB = CreateSource(true);
            for (int i = 0; i < lastPlayed.Length; i++) lastPlayed[i] = float.NegativeInfinity;
            fallbackListener = gameObject.AddComponent<AudioListener>();
            fallbackListener.enabled = false;
            SceneManager.sceneLoaded += OnSceneLoaded;
            OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        AudioSource CreateSource(bool loop)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0f;
            source.ignoreListenerPause = true;
            return source;
        }

        void OnApplicationQuit() => quitting = true;

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (instance == this) instance = null;
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            dungeon = null;
            player = null;
            nextSceneSearch = 0f;
            RefreshListener();
        }

        // Title and character select have no camera listener; the archive and palace do.
        void RefreshListener()
        {
            bool other = false;
            foreach (var listener in FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude))
                if (listener != fallbackListener && listener.enabled) other = true;
            fallbackListener.enabled = !other;
        }

        void PlayInternal(Sfx sound, float volume)
        {
            int id = (int)sound;
            if (id < 0 || id >= (int)Sfx.Count || SfxVolume <= 0f) return;
            var set = ClipsOf(sound);
            if (set.Length == 0) return;

            Profile profile = ProfileOf(sound);
            float now = Time.unscaledTime;
            if (now - lastPlayed[id] < profile.Interval) return;

            int playing = 0, free = -1, oldest = -1;
            float oldestTime = float.PositiveInfinity;
            for (int i = 0; i < VoiceCount; i++)
            {
                var voice = voices[i];
                if (!voice.isPlaying)
                {
                    if (free < 0) free = i;
                    continue;
                }
                if (voiceSound[i] == sound && ++playing >= profile.Voices) return;
                float started = voice.time;
                if (-started < oldestTime)
                {
                    oldestTime = -started;
                    oldest = i;
                }
            }
            int slot = free >= 0 ? free : oldest;
            if (slot < 0) return;

            lastPlayed[id] = now;
            var source = voices[slot];
            source.Stop();
            source.clip = set[Random.Range(0, set.Length)];
            source.volume = Mathf.Clamp01(profile.Volume * volume * SfxVolume);
            source.pitch = 1f + Random.Range(-profile.Pitch, profile.Pitch);
            voiceSound[slot] = sound;
            source.Play();
        }

        static Profile ProfileOf(Sfx sound) => sound switch
        {
            Sfx.Swing or Sfx.SwingHeavy => new Profile(.55f, .07f, .05f, 2),
            Sfx.Dash => new Profile(.5f, .06f, .1f, 1),
            Sfx.BasicHit => new Profile(.6f, .08f, .05f, 2),
            Sfx.SkillHit => new Profile(.45f, .08f, .07f, 2),
            Sfx.CloneSlashStrike => new Profile(.4f, .08f, .06f, 2),
            Sfx.CloneSlashCast => new Profile(.5f, .04f),
            Sfx.TyphoonLoop => new Profile(.45f),
            Sfx.Fountain => new Profile(.6f, 0f, .5f, 1),
            Sfx.MonsterDeath => new Profile(.45f, .1f, .06f, 2),
            Sfx.MonsterWindup => new Profile(.3f, .1f, .15f, 2),
            Sfx.TurtleCharge => new Profile(.45f, .06f, .2f, 1),
            Sfx.ArcherShot => new Profile(.3f, .08f, .1f, 2),
            Sfx.PlayerHurt => new Profile(.75f, .05f, .12f, 1),
            Sfx.ManaLack => new Profile(.45f, 0f, .25f, 1),
            Sfx.TyphoonBurst or Sfx.KingTrident or Sfx.ExecutionerSlam => new Profile(.75f, .04f, .1f, 2),
            Sfx.SpawnWarning => new Profile(.4f, .04f, .2f, 1),
            Sfx.FragmentPickup => new Profile(.5f, .06f, .05f, 2),
            Sfx.UiOpen or Sfx.UiClose or Sfx.UiSelect or Sfx.UiConfirm or Sfx.MapOpen or Sfx.MapClose =>
                new Profile(.5f, .02f, .05f, 2),
            Sfx.ChapterClear or Sfx.Purification => new Profile(.75f, 0f, .5f, 1),
            _ => new Profile(.65f)
        };

        void Update()
        {
            if (Time.unscaledTime >= nextSceneSearch)
            {
                nextSceneSearch = Time.unscaledTime + 1f;
                if (dungeon == null) dungeon = FindAnyObjectByType<PalaceDungeon>();
                if (player == null) player = FindAnyObjectByType<PlayerHealth>();
                if (!fallbackListener.enabled) RefreshListener();
            }

            if (!StorybookTransition.IsBusy) SwitchMusic(DesiredMusic());
            fade = Mathf.MoveTowards(fade, 1f, Time.unscaledDeltaTime / CrossfadeSeconds);
            float level = MusicLevel * BgmVolume;
            musicA.volume = level * fade;
            musicB.volume = level * (1f - fade);
            if (fade >= 1f && musicB.isPlaying) musicB.Stop();
        }

        Bgm DesiredMusic()
        {
            if (player != null && player.IsDead) return Bgm.None;
            if (dungeon != null)
            {
                var room = dungeon.Current;
                if (room == null) return Bgm.Explore;
                if (room.Layout.Type == PalaceRoomType.Boss) return room.Cleared ? Bgm.None : Bgm.Boss;
                if (room.InCombat) return room.Layout.Type == PalaceRoomType.Trial ? Bgm.Trial : Bgm.Combat;
                return Bgm.Explore;
            }
            return SceneManager.GetActiveScene().name switch
            {
                "TitleScene" or "CharacterSelectScene" => Bgm.Title,
                "StorybookArchive" => Bgm.Archive,
                _ => currentMusic
            };
        }

        void SwitchMusic(Bgm next)
        {
            if (next == currentMusic) return;
            currentMusic = next;
            AudioClip clip = null;
            if (next != Bgm.None && !music.TryGetValue(next, out clip))
            {
                var found = Resources.LoadAll<AudioClip>("Audio/Bgm/" + next);
                clip = found.Length > 0 ? found[0] : null;
                music[next] = clip;
            }
            if (clip != null && musicA.clip == clip && musicA.isPlaying) return;

            // The outgoing track fades on B while the new one rises on A.
            (musicA, musicB) = (musicB, musicA);
            fade = 1f - fade;
            musicA.Stop();
            musicA.clip = clip;
            if (clip != null) musicA.Play();
        }
    }
}
