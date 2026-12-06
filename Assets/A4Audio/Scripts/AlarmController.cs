using System.Collections.Generic;
using UnityEngine;

namespace A4Audio
{
    /// <summary>
    /// Facility alarm driven by game state (Req 7):
    ///  - Starts a looping alarm when any enemy detects the player
    ///  - Alarm pitch rises a little for each extra enemy that's alerted
    ///  - Optional combat music override (with stinger) while the alarm is on
    ///  - Fades out (never cuts) a few seconds after the last enemy loses the player or dies
    ///
    /// Hook from EnemyController.cs (see README):
    ///     A4Audio.AlarmController.Raise(this);   // when the enemy detects the player
    ///     A4Audio.AlarmController.Lower(this);   // when it loses the player
    /// Dead/destroyed enemies are removed automatically.
    /// </summary>
    public class AlarmController : MonoBehaviour
    {
        public static AlarmController Instance { get; private set; }

        [Header("Alarm sound (use a LOOPING SoundDef)")]
        [SerializeField] SoundDef alarmLoop;
        [Tooltip("3D speakers the alarm plays from. Leave empty for a 2D alarm.")]
        [SerializeField] Transform[] speakers;
        [SerializeField, Min(0f)] float fadeOutTime = 1.5f;

        [Header("Intensity")]
        [Tooltip("Extra pitch per additional alerted enemy.")]
        [SerializeField, Range(0f, 0.2f)] float pitchPerExtraEnemy = 0.05f;
        [SerializeField, Range(1f, 2f)] float maxPitch = 1.25f;

        [Header("Combat music (optional)")]
        [SerializeField] AudioClip combatMusic;
        [SerializeField] AudioClip combatStinger;
        [SerializeField, Min(0f)] float musicFadeIn = 1f;
        [SerializeField, Min(0f)] float musicFadeOut = 3f;

        [Header("Timing")]
        [Tooltip("Seconds after the last enemy calms down before the alarm stops.")]
        [SerializeField, Min(0f)] float calmDownDelay = 3f;

        [Header("Debug")]
        [SerializeField] bool debugLog = true;

        readonly HashSet<Object> alerted = new HashSet<Object>();
        readonly List<AudioSource> voices = new List<AudioSource>();
        bool alarmOn;
        float calmTimer;
        float basePitch = 1f;

        public bool IsAlarmOn => alarmOn;
        public int AlertedCount => alerted.Count;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // ------------------------------------------------ static hooks (null-safe)

        public static void Raise(Object source)
        {
            if (Instance != null && source != null) Instance.RaiseInternal(source);
        }

        public static void Lower(Object source)
        {
            if (Instance != null && source != null) Instance.LowerInternal(source);
        }

        // ------------------------------------------------ logic

        void RaiseInternal(Object source)
        {
            if (!alerted.Add(source)) return;
            calmTimer = 0f;
            if (!alarmOn) StartAlarm();
            UpdateIntensity();
        }

        void LowerInternal(Object source)
        {
            if (alerted.Remove(source)) UpdateIntensity();
        }

        void Update()
        {
            if (!alarmOn) return;

            // enemies that were destroyed (killed) count as calmed down
            int before = alerted.Count;
            alerted.RemoveWhere(o => o == null);
            if (alerted.Count != before) UpdateIntensity();

            if (alerted.Count == 0)
            {
                calmTimer += Time.deltaTime;
                if (calmTimer >= calmDownDelay) StopAlarm();
            }
        }

        void StartAlarm()
        {
            var am = AudioManager.Instance;
            if (am == null) return;
            alarmOn = true;
            if (debugLog) Debug.Log("[A4Audio] Alarm ON");

            voices.Clear();
            if (alarmLoop != null)
            {
                if (speakers != null && speakers.Length > 0)
                {
                    foreach (var s in speakers)
                    {
                        if (s == null) continue;
                        var v = am.PlayAttached(alarmLoop, s);
                        if (v != null) voices.Add(v);
                    }
                }
                else
                {
                    var v = am.Play2D(alarmLoop);
                    if (v != null) voices.Add(v);
                }
                if (voices.Count > 0) basePitch = voices[0].pitch;
            }

            if (combatMusic != null) am.SetMusicOverride(combatMusic, musicFadeIn, combatStinger);
        }

        void StopAlarm()
        {
            alarmOn = false;
            alerted.Clear();
            if (debugLog) Debug.Log("[A4Audio] Alarm OFF");

            var am = AudioManager.Instance;
            if (am == null) return;
            foreach (var v in voices) am.Stop(v, fadeOutTime);
            voices.Clear();
            am.ClearMusicOverride(musicFadeOut);
        }

        void UpdateIntensity()
        {
            int extra = Mathf.Max(0, alerted.Count - 1);
            float p = Mathf.Min(maxPitch, basePitch + extra * pitchPerExtraEnemy);
            foreach (var v in voices)
                if (v != null && v.isPlaying) v.pitch = p;

            if (debugLog && alarmOn) Debug.Log($"[A4Audio] Alarm intensity: {alerted.Count} enemy(s) alerted, pitch {p:0.00}");
        }
        [ContextMenu("TEST: Raise alarm")]
        void TestRaise() => RaiseInternal(this);

        [ContextMenu("TEST: Lower alarm")]
        void TestLower() => LowerInternal(this);
    }
}
