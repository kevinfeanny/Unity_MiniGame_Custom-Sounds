using System.Collections;
using UnityEngine;

namespace A4Audio
{
    /// <summary>
    /// Gives an enemy (e.g. the boss) a voice line when it spots the player.
    /// Put it on the SAME object as the enemy's EnemyController, and add this to
    /// EnemyController.OnDetectedTarget():
    ///     var voice = GetComponent&lt;A4Audio.EnemyVoice&gt;();
    ///     if (voice != null) voice.OnDetected();
    ///
    /// Use a SoundDef with Channel = Dialogue so the mixer's ducking lowers the music
    /// while the line plays (Req 1 + Req 6). Spatial Blend ~0.5 makes it come from the boss
    /// but stay clearly audible.
    /// </summary>
    public class EnemyVoice : MonoBehaviour
    {
        [Header("Line played when this enemy spots the player")]
        [Tooltip("SoundDef with Channel = Dialogue. Several clips = a random line each time.")]
        [SerializeField] SoundDef detectLine;

        [Tooltip("Wait a moment so the line lands after the alarm/stinger hit.")]
        [SerializeField, Min(0f)] float delay = 0.6f;

        [Header("How often")]
        [SerializeField] bool playOnlyOnce = true;
        [Tooltip("If not only once: minimum seconds between lines.")]
        [SerializeField, Min(0f)] float cooldown = 15f;

        [Tooltip("The voice follows the enemy as it moves.")]
        [SerializeField] bool followEnemy = true;

        bool hasPlayed;
        float lastTime = -999f;

        public void OnDetected()
        {
            if (detectLine == null) return;
            if (playOnlyOnce && hasPlayed) return;
            if (Time.time - lastTime < cooldown) return;

            hasPlayed = true;
            lastTime = Time.time;
            StartCoroutine(PlayAfterDelay());
        }

        IEnumerator PlayAfterDelay()
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);

            var am = AudioManager.Instance;
            if (am == null || this == null) yield break;

            if (followEnemy) am.PlayAttached(detectLine, transform);
            else am.Play(detectLine, transform.position);
        }
    }
}
