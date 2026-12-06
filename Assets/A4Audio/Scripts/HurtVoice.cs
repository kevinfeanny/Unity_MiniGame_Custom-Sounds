using UnityEngine;

namespace A4Audio
{
    /// <summary>
    /// Plays a hurt voice line ("ouch") when this object takes damage.
    /// Put it on the Player (same object as its Health component) and add this to
    /// Health.TakeDamage(), inside "if (trueDamageAmount > 0f)":
    ///     var hurt = GetComponent&lt;A4Audio.HurtVoice&gt;();
    ///     if (hurt != null) hurt.OnHurt();
    ///
    /// Several clips in the SoundDef = a random line each time (Req 4).
    /// Cooldown stops rapid fire from spamming the line.
    /// </summary>
    public class HurtVoice : MonoBehaviour
    {
        [SerializeField] SoundDef hurtSound;

        [Tooltip("Minimum seconds between hurt lines, so a burst of bullets doesn't spam it.")]
        [SerializeField, Min(0f)] float cooldown = 1.2f;

        [Tooltip("Chance (0-1) to play on each hit after the cooldown. 1 = every time.")]
        [SerializeField, Range(0f, 1f)] float chance = 1f;

        [Tooltip("Player's own voice: 2D (always centred). Untick for enemies so it comes from them in 3D.")]
        [SerializeField] bool play2D = true;

        float lastTime = -999f;

        public void OnHurt()
        {
            if (hurtSound == null || AudioManager.Instance == null) return;
            if (Time.time - lastTime < cooldown) return;
            if (Random.value > chance) return;

            lastTime = Time.time;
            if (play2D) AudioManager.Instance.Play2D(hurtSound);
            else AudioManager.Instance.PlayAttached(hurtSound, transform);
        }
    }
}
