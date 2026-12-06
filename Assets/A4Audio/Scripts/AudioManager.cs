using System.Collections;
using UnityEngine;
using UnityEngine.Audio;

namespace A4Audio
{
    public enum MixerChannel { SFX, Ambience, Dialogue, UI }

    /// <summary>
    /// Central audio system for Assignment 4.
    ///  - Music: two 2D sources, equal-power crossfade or stinger transition (Req 5)
    ///  - Dialogue: one 2D source on the Dialogue group; the mixer's Duck Volume
    ///    effect lowers Music automatically while it plays (Req 6)
    ///  - SFX: pooled voices with per-sound voice limits, random clip/pitch/volume (Req 2, 4)
    ///  - Reverb: mixer snapshot transitions per room (Req 3)
    ///  - Nothing is ever stopped abruptly; stops fade out.
    ///
    /// NOTE: FPS Microgame has its own Unity.FPS.Game.AudioManager. This one lives in the
    /// A4Audio namespace so they don't clash. From Microgame scripts, write A4Audio.AudioManager.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    [DisallowMultipleComponent]
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        [Header("Mixer")]
        [SerializeField] AudioMixer mixer;
        [SerializeField] AudioMixerGroup musicGroup;
        [SerializeField] AudioMixerGroup sfxGroup;
        [SerializeField] AudioMixerGroup ambienceGroup;
        [SerializeField] AudioMixerGroup dialogueGroup;
        [SerializeField] AudioMixerGroup uiGroup;
        [Tooltip("Snapshot applied when the scene starts (your first room's reverb).")]
        [SerializeField] AudioMixerSnapshot startingSnapshot;

        [Header("Music")]
        [SerializeField] AudioClip startingMusic;
        [SerializeField, Range(0f, 1f)] float musicVolume = 0.8f;
        [SerializeField, Min(0f)] float defaultMusicFade = 2f;
        [SerializeField, Range(0f, 1f)] float stingerVolume = 1f;

        [Header("SFX voices")]
        [SerializeField, Min(4)] int poolSize = 24;
        [Tooltip("Fade used whenever a sound is stopped early, so nothing cuts off abruptly.")]
        [SerializeField, Min(0f)] float defaultStopFade = 0.15f;

        [Header("Options")]
        [SerializeField] bool persistAcrossScenes = false;
        [SerializeField] bool debugLog = true;

        AudioSource musicA, musicB, activeMusic, stingerSource, dialogueSource;
        AudioSource[] pool;
        SoundDef[] owners;
        Transform[] follows;
        bool[] hasFollow;
        bool[] reserved;      // voice is fading out; don't reuse yet
        float[] startTimes;
        Coroutine musicRoutine, dialogueRoutine;
        AudioMixerSnapshot currentSnapshot;

        public AudioMixer Mixer => mixer;
        public bool IsDialoguePlaying => dialogueSource != null && dialogueSource.isPlaying;
        public AudioClip CurrentMusic => activeMusic != null ? activeMusic.clip : null;

        // ---------------------------------------------------------------- lifecycle

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;

            if (persistAcrossScenes)
            {
                transform.SetParent(null);
                DontDestroyOnLoad(gameObject);
            }

            if (sfxGroup == null || musicGroup == null || dialogueGroup == null)
                Debug.LogWarning("[A4Audio] AudioManager: assign the Music, SFX and Dialogue mixer groups.", this);

            BuildSources();
        }

        void Start()
        {
            if (startingSnapshot != null) TransitionToSnapshot(startingSnapshot, 0f);
            if (startingMusic != null) PlayMusic(startingMusic, 1f);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void BuildSources()
        {
            musicA = CreateSource("Music A", musicGroup, true);
            musicB = CreateSource("Music B", musicGroup, true);
            foreach (var m in new[] { musicA, musicB })
            {
                m.loop = true;
                m.priority = 0;
                m.volume = 0f;
            }

            stingerSource = CreateSource("Stinger", musicGroup, true);
            stingerSource.priority = 0;

            dialogueSource = CreateSource("Dialogue", dialogueGroup, true);
            dialogueSource.priority = 0;

            pool = new AudioSource[poolSize];
            owners = new SoundDef[poolSize];
            follows = new Transform[poolSize];
            hasFollow = new bool[poolSize];
            reserved = new bool[poolSize];
            startTimes = new float[poolSize];
            for (int i = 0; i < poolSize; i++)
                pool[i] = CreateSource($"SFX Voice {i:00}", sfxGroup, false);
        }

        AudioSource CreateSource(string sourceName, AudioMixerGroup group, bool is2D)
        {
            var go = new GameObject(sourceName);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.outputAudioMixerGroup = group;
            s.spatialBlend = is2D ? 0f : 1f;
            s.dopplerLevel = 0f;
            s.bypassReverbZones = is2D;   // music/narration stay dry; room reverb comes from the mixer
            return s;
        }

        void LateUpdate()
        {
            for (int i = 0; i < pool.Length; i++)
            {
                if (owners[i] == null) continue;
                var s = pool[i];

                if (!s.isPlaying && !reserved[i]) { Release(i); continue; }

                if (follows[i] != null)
                {
                    s.transform.position = follows[i].position;
                }
                else if (hasFollow[i] && s.loop && !reserved[i])
                {
                    // the object we were attached to was destroyed: fade the loop out
                    StartCoroutine(StopVoiceRoutine(i, defaultStopFade));
                }
            }
        }

        // ---------------------------------------------------------------- music (Req 5)

        AudioClip roomMusic;       // what the current room wants
        AudioClip overrideMusic;   // e.g. combat music from AlarmController; wins while set

        /// <summary>Set the room/background music (crossfade, optional stinger).
        /// If an override (combat music) is active, it's remembered and plays when the override ends.</summary>
        public void PlayMusic(AudioClip clip, float fadeTime = -1f, AudioClip stinger = null)
        {
            if (clip == null) return;
            roomMusic = clip;
            if (overrideMusic != null) return;
            CrossfadeTo(clip, fadeTime, stinger);
        }

        /// <summary>Temporarily replace the room music (e.g. combat music while the alarm is on).</summary>
        public void SetMusicOverride(AudioClip clip, float fadeTime = -1f, AudioClip stinger = null)
        {
            if (clip == null) return;
            overrideMusic = clip;
            CrossfadeTo(clip, fadeTime, stinger);
        }

        /// <summary>End the override and fade back to whatever the current room wants.</summary>
        public void ClearMusicOverride(float fadeTime = -1f)
        {
            if (overrideMusic == null) return;
            overrideMusic = null;
            if (roomMusic != null) CrossfadeTo(roomMusic, fadeTime, null);
            else StopMusic(fadeTime);
        }

        void CrossfadeTo(AudioClip clip, float fadeTime, AudioClip stinger)
        {
            if (activeMusic != null && activeMusic.clip == clip && activeMusic.isPlaying) return;
            if (fadeTime < 0f) fadeTime = defaultMusicFade;

            if (debugLog) Debug.Log($"[A4Audio] Music -> {clip.name} (fade {fadeTime:0.0}s{(stinger ? ", stinger " + stinger.name : "")})");

            if (musicRoutine != null) StopCoroutine(musicRoutine);
            musicRoutine = StartCoroutine(CrossfadeRoutine(clip, fadeTime, stinger));
        }

        public void StopMusic(float fadeTime = -1f)
        {
            if (fadeTime < 0f) fadeTime = defaultMusicFade;
            if (musicRoutine != null) StopCoroutine(musicRoutine);
            musicRoutine = StartCoroutine(CrossfadeRoutine(null, fadeTime, null));
        }

        public void SetMusicVolume(float v)
        {
            musicVolume = Mathf.Clamp01(v);
            if (activeMusic != null && musicRoutine == null) activeMusic.volume = musicVolume;
        }

        IEnumerator CrossfadeRoutine(AudioClip next, float fade, AudioClip stinger)
        {
            // Fade into whichever source is quieter; the other one fades out.
            AudioSource to = musicA.volume <= musicB.volume ? musicA : musicB;
            AudioSource from = to == musicA ? musicB : musicA;

            // If "to" is still audible from an interrupted fade, fade it quickly rather than cutting it.
            if (to.isPlaying && to.volume > 0.001f) yield return FadeVolume(to, 0f, 0.1f);
            to.Stop();
            activeMusic = next != null ? to : null;

            if (stinger != null)
            {
                // Stinger transition: old music fades under the stinger, new music enters near its end.
                stingerSource.PlayOneShot(stinger, stingerVolume);
                float outTime = Mathf.Max(0.05f, Mathf.Min(fade, stinger.length));
                yield return FadeVolume(from, 0f, outTime);
                from.Stop();

                float wait = stinger.length * 0.75f - outTime;
                if (wait > 0f) yield return new WaitForSecondsRealtime(wait);

                if (next != null)
                {
                    to.clip = next;
                    to.volume = 0f;
                    to.Play();
                    yield return FadeVolume(to, musicVolume, fade);
                }
            }
            else
            {
                // Equal-power crossfade (no dip in loudness halfway through).
                if (next != null)
                {
                    to.clip = next;
                    to.volume = 0f;
                    to.Play();
                }

                float fromStart = from.volume;
                float t = 0f;
                while (t < fade)
                {
                    t += Time.unscaledDeltaTime;
                    float k = Mathf.Clamp01(t / fade);
                    if (next != null) to.volume = musicVolume * Mathf.Sin(k * Mathf.PI * 0.5f);
                    from.volume = fromStart * Mathf.Cos(k * Mathf.PI * 0.5f);
                    yield return null;
                }

                if (next != null) to.volume = musicVolume;
                from.volume = 0f;
                from.Stop();
            }

            musicRoutine = null;
        }

        // ---------------------------------------------------------------- dialogue (Req 1, 6)

        /// <summary>Plays a narration/dialogue line (2D). Returns its length in seconds.
        /// Ducking is done by the mixer: Dialogue group has a Send into Music's Duck Volume.</summary>
        public float PlayDialogue(AudioClip clip, bool interrupt = true)
        {
            if (clip == null) return 0f;
            if (dialogueSource.isPlaying && !interrupt) return 0f;

            if (debugLog) Debug.Log($"[A4Audio] Dialogue -> {clip.name}");

            if (dialogueRoutine != null) StopCoroutine(dialogueRoutine);
            dialogueRoutine = StartCoroutine(DialogueRoutine(clip));
            return clip.length;
        }

        public void StopDialogue(float fadeTime = -1f)
        {
            if (fadeTime < 0f) fadeTime = defaultStopFade;
            if (dialogueRoutine != null) StopCoroutine(dialogueRoutine);
            dialogueRoutine = StartCoroutine(FadeAndStop(dialogueSource, fadeTime));
        }

        IEnumerator DialogueRoutine(AudioClip clip)
        {
            if (dialogueSource.isPlaying)
            {
                yield return FadeVolume(dialogueSource, 0f, defaultStopFade);
                dialogueSource.Stop();
            }
            dialogueSource.clip = clip;
            dialogueSource.volume = 1f;
            dialogueSource.Play();
            dialogueRoutine = null;
        }

        // ---------------------------------------------------------------- reverb snapshots (Req 3)

        public void TransitionToSnapshot(AudioMixerSnapshot snapshot, float time)
        {
            if (snapshot == null || snapshot == currentSnapshot) return;
            if (debugLog) Debug.Log($"[A4Audio] Snapshot -> {snapshot.name} ({time:0.0}s)");
            snapshot.TransitionTo(time);
            currentSnapshot = snapshot;
        }

        // ---------------------------------------------------------------- SFX (Req 2, 4)

        /// <summary>Play a sound at a world position (3D according to the SoundDef).</summary>
        public AudioSource Play(SoundDef def, Vector3 position) => PlayInternal(def, position, null, false);

        /// <summary>Play a sound that follows a transform (e.g. a moving enemy, a looping hum).</summary>
        public AudioSource PlayAttached(SoundDef def, Transform target) =>
            target != null ? PlayInternal(def, target.position, target, false) : null;

        /// <summary>Play a sound in 2D regardless of the SoundDef's spatial blend (UI, etc.).</summary>
        public AudioSource Play2D(SoundDef def) => PlayInternal(def, Vector3.zero, null, true);

        /// <summary>Fade out and stop a voice returned by Play/PlayAttached (use for loops).</summary>
        public void Stop(AudioSource voice, float fadeTime = -1f)
        {
            int i = System.Array.IndexOf(pool, voice);
            if (i < 0 || reserved[i] || !voice.isPlaying) return;
            if (fadeTime < 0f) fadeTime = defaultStopFade;
            StartCoroutine(StopVoiceRoutine(i, fadeTime));
        }

        /// <summary>Null-safe static shortcut, handy for one-line hooks in Microgame scripts.</summary>
        public static AudioSource PlaySfx(SoundDef def, Vector3 position) =>
            Instance != null ? Instance.Play(def, position) : null;

        AudioSource PlayInternal(SoundDef def, Vector3 pos, Transform follow, bool force2D)
        {
            if (def == null) return null;
            if (CountPlaying(def) >= def.maxSimultaneous) return null;

            AudioClip clip = def.PickClip();
            if (clip == null) return null;

            int i = GetVoice();
            if (i < 0) return null;

            var s = pool[i];
            s.transform.position = pos;
            s.clip = clip;
            s.outputAudioMixerGroup = GroupFor(def.channel);
            s.volume = def.RandomVolume();
            s.pitch = def.RandomPitch();
            s.spatialBlend = force2D ? 0f : def.spatialBlend;
            s.rolloffMode = def.rolloff;
            s.minDistance = def.minDistance;
            s.maxDistance = def.maxDistance;
            s.loop = def.loop;
            s.priority = def.priority;

            owners[i] = def;
            follows[i] = follow;
            hasFollow[i] = follow != null;
            reserved[i] = false;
            startTimes[i] = Time.time;

            s.Play();
            return s;
        }

        int CountPlaying(SoundDef def)
        {
            int n = 0;
            for (int i = 0; i < pool.Length; i++)
                if (owners[i] == def && pool[i].isPlaying && !reserved[i]) n++;
            return n;
        }

        int GetVoice()
        {
            int oldest = -1;
            float oldestTime = float.MaxValue;
            for (int i = 0; i < pool.Length; i++)
            {
                if (reserved[i]) continue;
                if (!pool[i].isPlaying) return i;
                if (!pool[i].loop && startTimes[i] < oldestTime)
                {
                    oldest = i;
                    oldestTime = startTimes[i];
                }
            }
            // All voices busy: steal the oldest one-shot (rare with a pool of 24).
            if (oldest >= 0) pool[oldest].Stop();
            return oldest;
        }

        void Release(int i)
        {
            owners[i] = null;
            follows[i] = null;
            hasFollow[i] = false;
            reserved[i] = false;
            pool[i].loop = false;
        }

        IEnumerator StopVoiceRoutine(int i, float time)
        {
            reserved[i] = true;
            yield return FadeVolume(pool[i], 0f, time);
            pool[i].Stop();
            Release(i);
        }

        AudioMixerGroup GroupFor(MixerChannel c)
        {
            switch (c)
            {
                case MixerChannel.Ambience: return ambienceGroup != null ? ambienceGroup : sfxGroup;
                case MixerChannel.Dialogue: return dialogueGroup;
                case MixerChannel.UI: return uiGroup != null ? uiGroup : sfxGroup;
                default: return sfxGroup;
            }
        }

        // ---------------------------------------------------------------- helpers

        IEnumerator FadeVolume(AudioSource s, float target, float time)
        {
            float start = s.volume;
            float t = 0f;
            while (t < time)
            {
                t += Time.unscaledDeltaTime;
                s.volume = Mathf.Lerp(start, target, t / time);
                yield return null;
            }
            s.volume = target;
        }

        IEnumerator FadeAndStop(AudioSource s, float time)
        {
            yield return FadeVolume(s, 0f, time);
            s.Stop();
        }
    }
}
