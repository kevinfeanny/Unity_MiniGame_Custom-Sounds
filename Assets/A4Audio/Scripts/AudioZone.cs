using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace A4Audio
{
    /// <summary>
    /// Put one on a trigger BoxCollider covering each room.
    /// On enter: transitions the mixer to this room's reverb snapshot (Req 3)
    /// and crossfades to this room's music, optionally with a stinger (Req 5).
    /// Handles overlapping zones at doorways: leaving a zone re-applies the one you're still in.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class AudioZone : MonoBehaviour
    {
        [SerializeField] string playerTag = "Player";

        [Header("Reverb (Req 3)")]
        [SerializeField] AudioMixerSnapshot snapshot;
        [SerializeField, Min(0f)] float snapshotTransition = 1f;

        [Header("Music (Req 5) - leave empty to keep current music")]
        [SerializeField] AudioClip music;
        [SerializeField, Min(0f)] float musicFade = 2.5f;
        [Tooltip("Optional short musical hit played over the transition.")]
        [SerializeField] AudioClip stinger;

        [Header("Editor")]
        [SerializeField] Color gizmoColor = new Color(0.2f, 0.8f, 1f, 0.15f);

        static readonly List<AudioZone> occupied = new List<AudioZone>();

        void Reset()
        {
            GetComponent<Collider>().isTrigger = true;
        }

        void OnTriggerEnter(Collider other)
        {
           
               
                if (!IsPlayer(other)) return;
                if (!IsPlayer(other)) return;
            occupied.Remove(this);
            occupied.Add(this);
            Apply();
        }

        void OnTriggerExit(Collider other)
        {
            if (!IsPlayer(other)) return;
            bool wasCurrent = occupied.Count > 0 && occupied[occupied.Count - 1] == this;
            occupied.Remove(this);
            occupied.RemoveAll(z => z == null);
            if (wasCurrent && occupied.Count > 0) occupied[occupied.Count - 1].Apply();
        }

        void OnDisable()
        {
            occupied.Remove(this);
        }

        void Apply()
        {
            var am = AudioManager.Instance;
            if (am == null) return;
            if (snapshot != null) am.TransitionToSnapshot(snapshot, snapshotTransition);
            if (music != null) am.PlayMusic(music, musicFade, stinger);
        }

        bool IsPlayer(Collider c)
        {
            if (c.CompareTag(playerTag)) return true;
            if (c.attachedRigidbody != null && c.attachedRigidbody.CompareTag(playerTag)) return true;
            return c.transform.root.CompareTag(playerTag);
        }

        void OnDrawGizmos()
        {
            var box = GetComponent<BoxCollider>();
            if (box == null) return;
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = gizmoColor;
            Gizmos.DrawCube(box.center, box.size);
            Gizmos.color = new Color(gizmoColor.r, gizmoColor.g, gizmoColor.b, 1f);
            Gizmos.DrawWireCube(box.center, box.size);
        }

    }
}
