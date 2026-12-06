using System.Collections.Generic;
using UnityEngine;

namespace A4Audio
{
    /// <summary>
    /// Surface-aware footsteps for the player (Req 7: SFX changes with game state; Req 4: randomized).
    /// Add to the player object that has the CharacterController.
    /// Default mode: steps play on a timer only while a movement key is held, so they stop
    /// the instant the player lets go (the Microgame player slides a bit after release).
    /// Sprinting uses a shorter interval. Any step still ringing fades out quickly.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class FootstepAudio : MonoBehaviour
    {
        [Header("Default surface (anything without a SurfaceAudio)")]
        [SerializeField] SoundDef defaultFootsteps;
        [SerializeField] SoundDef defaultLanding;

        [Header("Jump")]
        [SerializeField] SoundDef jumpSound;
        [Tooltip("Upward speed needed when leaving the ground to count as a jump (walking off a ledge won't trigger it).")]
        [SerializeField, Min(0f)] float jumpMinUpVelocity = 2f;

        public enum StepMode { InputTimer, Distance }

        [Header("Timing")]
        [Tooltip("InputTimer: steps only while a movement key is held, on a fixed timer (stops the instant you let go).\nDistance: one step per Stride Length metres travelled.")]
        [SerializeField] StepMode stepMode = StepMode.InputTimer;
        [Tooltip("Seconds between steps while walking (InputTimer mode).")]
        [SerializeField, Min(0.1f)] float walkStepInterval = 0.45f;
        [Tooltip("Seconds between steps while sprinting (InputTimer mode).")]
        [SerializeField, Min(0.1f)] float sprintStepInterval = 0.3f;
        [SerializeField] KeyCode sprintKey = KeyCode.LeftShift;
        [Tooltip("Delay before the first step after pressing a movement key.")]
        [SerializeField, Min(0f)] float firstStepDelay = 0.1f;
        [Tooltip("Metres travelled per footstep (Distance mode).")]
        [SerializeField, Min(0.2f)] float strideLength = 3.5f;
        [SerializeField, Min(0f)] float minSpeed = 0.5f;

        [Header("Landing")]
        [SerializeField, Min(0f)] float landingMinFallSpeed = 4f;

        [Header("Ground check")]
        [SerializeField] LayerMask groundMask = ~0;
        [SerializeField, Min(0f)] float extraRayLength = 0.3f;

        [Header("Debug")]
        [SerializeField] bool logSurfaceChanges = true;

        [Header("Stopping")]
        [Tooltip("When the player stops, any footstep still ringing fades out after this many seconds.")]
        [SerializeField, Min(0f)] float stopFadeDelay = 0.15f;
        [SerializeField, Min(0f)] float stopFadeTime = 0.1f;

        AudioSource lastStepVoice;
        AudioClip lastStepClip;
        float stoppedTime;
        float stepTimer;

        CharacterController cc;
        Vector3 lastPos;
        float distanceAccum;
        bool wasGrounded = true;
        float minAirVelocity;

        readonly List<SurfaceAudio> volumes = new List<SurfaceAudio>();
        Collider cachedGround;
        SurfaceAudio cachedGroundSurface;
        SurfaceAudio lastLoggedSurface;
        bool loggedOnce;

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            lastPos = transform.position;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            Vector3 pos = transform.position;
            Vector3 delta = pos - lastPos;
            lastPos = pos;

            Vector3 horiz = new Vector3(delta.x, 0f, delta.z);
            if (horiz.magnitude > 5f) return;   // teleport / respawn

            float vy = delta.y / dt;
            bool grounded = GroundCheck(out RaycastHit hit);
            SurfaceAudio surface = CurrentSurface(grounded ? hit.collider : null);

            if (grounded)
            {
                if (!wasGrounded && -minAirVelocity >= landingMinFallSpeed)
                {
                    PlayLanding(surface);
                    distanceAccum = 0f;
                }

                float speed = horiz.magnitude / dt;
                bool walking;

                if (stepMode == StepMode.InputTimer)
                {
                    // Steps only while a movement key is held (and we're actually moving),
                    // so sliding to a stop after releasing the keys makes no sound.
                    walking = MoveInputHeld(out bool sprinting) && speed > minSpeed;
                    if (walking)
                    {
                        stepTimer -= dt;
                        if (stepTimer <= 0f)
                        {
                            PlayStep(surface);
                            stepTimer = sprinting ? sprintStepInterval : walkStepInterval;
                        }
                    }
                    else
                    {
                        stepTimer = firstStepDelay;
                    }
                }
                else
                {
                    walking = speed > minSpeed;
                    if (walking)
                    {
                        distanceAccum += horiz.magnitude;
                        if (distanceAccum >= strideLength)
                        {
                            distanceAccum = 0f;
                            PlayStep(surface);
                        }
                    }
                    else
                    {
                        distanceAccum = strideLength * 0.7f;
                    }
                }

                if (walking)
                {
                    stoppedTime = 0f;
                }
                else
                {
                    // fade out a footstep that's still ringing after we stopped
                    stoppedTime += dt;
                    if (stoppedTime >= stopFadeDelay) FadeLastStep();
                }
                minAirVelocity = 0f;
            }
            else
            {
                if (wasGrounded && vy >= jumpMinUpVelocity)
                    AudioManager.PlaySfx(jumpSound, FootPosition());

                minAirVelocity = Mathf.Min(minAirVelocity, vy);
            }

            wasGrounded = grounded;
        }

        /// <summary>True while WASD / arrow keys / left stick are held (same axes the Microgame uses).</summary>
        bool MoveInputHeld(out bool sprinting)
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            float h = Input.GetAxisRaw("Horizontal");
            float v = Input.GetAxisRaw("Vertical");
            sprinting = Input.GetKey(sprintKey);
            return Mathf.Abs(h) > 0.1f || Mathf.Abs(v) > 0.1f;
#else
            // Legacy input disabled: fall back to "always held" (speed check still applies).
            sprinting = false;
            return true;
#endif
        }

        bool GroundCheck(out RaycastHit hit)
        {
            Vector3 origin = transform.TransformPoint(cc.center);
            float dist = cc.height * 0.5f + extraRayLength;
            return Physics.Raycast(origin, Vector3.down, out hit, dist, groundMask, QueryTriggerInteraction.Ignore);
        }

        SurfaceAudio CurrentSurface(Collider ground)
        {
            // Trigger volumes (water etc.) override the floor.
            SurfaceAudio best = null;
            for (int i = volumes.Count - 1; i >= 0; i--)
            {
                var v = volumes[i];
                if (v == null || !v.isActiveAndEnabled) { volumes.RemoveAt(i); continue; }
                if (best == null || v.priority > best.priority) best = v;
            }
            if (best != null) return best;

            if (ground != cachedGround)
            {
                cachedGround = ground;
                cachedGroundSurface = ground != null ? ground.GetComponentInParent<SurfaceAudio>() : null;
            }
            return cachedGroundSurface;
        }

        void PlayStep(SurfaceAudio surface)
        {
            LogSurface(surface);
            var def = surface != null && surface.footsteps != null ? surface.footsteps : defaultFootsteps;
            lastStepVoice = AudioManager.PlaySfx(def, FootPosition());
            lastStepClip = lastStepVoice != null ? lastStepVoice.clip : null;
        }

        void FadeLastStep()
        {
            if (lastStepVoice == null || AudioManager.Instance == null) return;
            // only fade if that voice is still playing OUR footstep (voices get reused)
            if (lastStepVoice.isPlaying && lastStepVoice.clip == lastStepClip)
                AudioManager.Instance.Stop(lastStepVoice, stopFadeTime);
            lastStepVoice = null;
            lastStepClip = null;
        }

        void PlayLanding(SurfaceAudio surface)
        {
            var def = surface != null && surface.landing != null ? surface.landing : defaultLanding;
            AudioManager.PlaySfx(def, FootPosition());
        }

        Vector3 FootPosition() =>
            transform.TransformPoint(cc.center) + Vector3.down * (cc.height * 0.5f);

        void LogSurface(SurfaceAudio surface)
        {
            if (!logSurfaceChanges) return;
            if (loggedOnce && surface == lastLoggedSurface) return;
            loggedOnce = true;
            lastLoggedSurface = surface;
            Debug.Log($"[A4Audio] Footstep surface -> {(surface != null ? surface.surfaceName : "Default")}");
        }

        void OnTriggerEnter(Collider other)
        {
            if (!other.isTrigger) return;
            var s = other.GetComponent<SurfaceAudio>();
            if (s != null && !volumes.Contains(s)) volumes.Add(s);
        }

        void OnTriggerExit(Collider other)
        {
            var s = other.GetComponent<SurfaceAudio>();
            if (s != null) volumes.Remove(s);
        }
    }
}
