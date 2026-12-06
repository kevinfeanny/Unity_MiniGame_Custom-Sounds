using UnityEngine;

namespace A4Audio
{
    /// <summary>
    /// Marks a surface for FootstepAudio (Req 7).
    ///  - On a solid floor object (non-trigger collider): used when the player stands on it.
    ///  - On a trigger volume (e.g. a box over a puddle): overrides the floor while inside it.
    /// </summary>
    public class SurfaceAudio : MonoBehaviour
    {
        public string surfaceName = "Metal";
        public SoundDef footsteps;
        public SoundDef landing;
        [Tooltip("When inside several trigger volumes, the highest priority wins.")]
        public int priority = 0;
    }
}
