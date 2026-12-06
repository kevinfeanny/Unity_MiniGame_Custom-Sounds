using UnityEngine;

namespace A4Audio
{
    /// <summary>
    /// A reusable sound definition: one or more clips plus randomization and 3D settings.
    /// Create via Assets > Create > A4 Audio > Sound Def.
    /// Requirement 4 (randomization) lives here: random clip, pitch and volume every play.
    /// </summary>
    [CreateAssetMenu(menuName = "A4 Audio/Sound Def", fileName = "NewSound")]
    public class SoundDef : ScriptableObject
    {
        [Header("Clips (one is picked at random each play)")]
        public AudioClip[] clips;
        [Tooltip("Never pick the same clip twice in a row (when there are 2+ clips).")]
        public bool avoidRepeat = true;

        [Header("Routing")]
        public MixerChannel channel = MixerChannel.SFX;

        [Header("Level & randomization")]
        [Range(0f, 1f)] public float volume = 1f;
        [Range(0f, 0.5f)] public float volumeVariance = 0.05f;
        [Range(0.1f, 3f)] public float pitchMin = 0.95f;
        [Range(0.1f, 3f)] public float pitchMax = 1.05f;

        [Header("Spatial (0 = 2D, 1 = full 3D)")]
        [Range(0f, 1f)] public float spatialBlend = 1f;
        public AudioRolloffMode rolloff = AudioRolloffMode.Logarithmic;
        [Min(0.01f)] public float minDistance = 1f;
        [Min(0.1f)] public float maxDistance = 30f;

        [Header("Playback")]
        public bool loop = false;
        [Tooltip("Max copies of this sound playing at once. Extra requests are skipped (keeps the mix clean).")]
        [Min(1)] public int maxSimultaneous = 4;
        [Tooltip("0 = most important, 256 = least. Dialogue/music use 0.")]
        [Range(0, 256)] public int priority = 128;

        [System.NonSerialized] int lastIndex = -1;

        public AudioClip PickClip()
        {
            if (clips == null || clips.Length == 0) return null;
            if (clips.Length == 1) return clips[0];

            int i = Random.Range(0, clips.Length);
            if (avoidRepeat && i == lastIndex)
                i = (i + Random.Range(1, clips.Length)) % clips.Length;
            lastIndex = i;
            return clips[i];
        }

        public float RandomPitch() => Random.Range(pitchMin, pitchMax);

        public float RandomVolume() =>
            Mathf.Clamp01(volume + Random.Range(-volumeVariance, volumeVariance));

        void OnValidate()
        {
            if (pitchMax < pitchMin) pitchMax = pitchMin;
            if (maxDistance < minDistance) maxDistance = minDistance;
        }
    }
}
