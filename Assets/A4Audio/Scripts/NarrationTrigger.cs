using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace A4Audio
{
    /// <summary>
    /// Plays one or more recorded narration lines in sequence (Req 1).
    /// Use as a trigger volume, or tick Play On Start for an intro line.
    /// Music ducks automatically via the mixer while lines play (Req 6).
    /// Tick "Only Once Per Session" so a line doesn't repeat when the scene reloads
    /// (e.g. after the player dies and the level restarts).
    /// </summary>
    public class NarrationTrigger : MonoBehaviour
    {
        [SerializeField] AudioClip[] lines;
        [SerializeField, Min(0f)] float delay = 0.3f;
        [SerializeField, Min(0f)] float gapBetweenLines = 0.4f;
        [SerializeField] bool playOnce = true;
        [Tooltip("Never play again for the rest of this play session, even if the scene reloads (death / restart).")]
        [SerializeField] bool onlyOncePerSession = true;
        [SerializeField] bool playOnStart = false;
        [SerializeField] string playerTag = "Player";

        bool played;

        // Remembers which narration triggers already played this session (survives scene reloads).
        static readonly HashSet<string> playedThisSession = new HashSet<string>();

        // Clear the memory each time you press Play in the editor.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSession() => playedThisSession.Clear();

        string SessionKey => gameObject.scene.name + "/" + gameObject.name;

        void Reset()
        {
            var c = GetComponent<Collider>();
            if (c != null) c.isTrigger = true;
        }

        void Start()
        {
            if (playOnStart) Play();
        }

        void OnTriggerEnter(Collider other)
        {
            if (other.CompareTag(playerTag) || other.transform.root.CompareTag(playerTag))
                Play();
        }

        public void Play()
        {
            if (played && playOnce) return;
            if (onlyOncePerSession && playedThisSession.Contains(SessionKey)) return;

            played = true;
            if (onlyOncePerSession) playedThisSession.Add(SessionKey);

            StopAllCoroutines();
            StartCoroutine(Sequence());
        }

        IEnumerator Sequence()
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);

            foreach (var line in lines)
            {
                if (line == null || AudioManager.Instance == null) continue;
                float len = AudioManager.Instance.PlayDialogue(line);
                yield return new WaitForSeconds(len + gapBetweenLines);
            }
        }
    }
}
