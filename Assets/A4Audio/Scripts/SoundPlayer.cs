using UnityEngine;

namespace A4Audio
{
    /// <summary>
    /// General-purpose emitter. Two main uses:
    ///  1. Weapon shots: put on the weapon prefab, set Emit Point to the muzzle,
    ///     and call Play() from WeaponController (one-line hook, see README).
    ///  2. 3D ambient loop (Req 2): e.g. a generator hum with a looping, spatialBlend = 1
    ///     SoundDef, Follow This Object + Play On Start ticked.
    /// </summary>
    public class SoundPlayer : MonoBehaviour
    {
        [SerializeField] SoundDef sound;
        [Tooltip("Where the sound comes from (defaults to this object).")]
        [SerializeField] Transform emitPoint;
        [Tooltip("Sound moves with the object (use for loops and moving sources).")]
        [SerializeField] bool followThisObject = false;
        [SerializeField] bool playOnStart = false;

        AudioSource loopVoice;

        Transform Point => emitPoint != null ? emitPoint : transform;

        void Start()
        {
            if (playOnStart) Play();
        }

        public void Play() => Play(sound);

        public void Play(SoundDef def)
        {
            var am = AudioManager.Instance;
            
            if (am == null || def == null) return;

            var voice = followThisObject ? am.PlayAttached(def, Point) : am.Play(def, Point.position);
            
            if (def.loop) loopVoice = voice;
        }

        public void StopLoop(float fade = 0.3f)
        {
            if (loopVoice != null && AudioManager.Instance != null)
                AudioManager.Instance.Stop(loopVoice, fade);
            loopVoice = null;
        }

        void OnDisable()
        {
            if (loopVoice != null) StopLoop();
        }
    }
}
