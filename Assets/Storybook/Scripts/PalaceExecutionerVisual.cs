using UnityEngine;
using Facing = Storybook.CameraRelativeFacing.Direction;

namespace Storybook
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController))]
    public sealed class PalaceExecutionerVisual : MonoBehaviour
    {
        [SerializeField] SpriteRenderer body;
        [SerializeField] PalaceExecutionerHud hudPrefab;
        PalaceExecutionerHud hud;
        bool started;
        [SerializeField] Sprite front, right, back, left;
        [SerializeField] Sprite[] walkFront, walkBack, walkLeft, walkRight;
        [SerializeField, Min(1f)] float walkFramesPerSecond = 8f;

        [SerializeField] Sprite[] slamFront, slamBack, slamLeft, slamRight;
        Sprite[] slamPose;
        [SerializeField] Animator diveAnimator;
        bool diving;

        [SerializeField] Sprite[] burrowFront, burrowBack, burrowLeft, burrowRight;
        [SerializeField] AnimationClip diveFront, diveBack, diveLeft, diveRight;
        [SerializeField, Min(1f)] float burrowFramesPerSecond = 8f;
        bool huntPose;

        internal void SampleHuntDive(Vector3 direction, float progress)
        {
            StartHuntPose(direction);
            var clip = facing switch
            {
                Facing.Back => diveBack, Facing.Left => diveLeft, Facing.Right => diveRight, _ => diveFront
            };
            if (clip != null)
                clip.SampleAnimation(body.gameObject, Mathf.Clamp01(progress) * Mathf.Max(0f, clip.length - .001f));
        }

        internal void ShowBurrowTravel(Vector3 direction, float elapsed)
        {
            StartHuntPose(direction);
            var frames = facing switch
            {
                Facing.Back => burrowBack, Facing.Left => burrowLeft, Facing.Right => burrowRight, _ => burrowFront
            };
            if (frames != null && frames.Length > 0)
                body.sprite = frames[Mathf.FloorToInt(elapsed * burrowFramesPerSecond) % frames.Length];
        }

        void StartHuntPose(Vector3 direction)
        {
            StopDive();
            huntPose = true;
            if (view == null) view = Camera.main;
            facing = CameraRelativeFacing.Resolve(direction, view, facing, true);
        }

        [SerializeField] Sprite[] emergeFront, emergeBack, emergeLeft, emergeRight;

        internal void ShowHuntEmergence(Vector3 direction, int frame)
        {
            StartHuntPose(direction);
            var frames = facing switch
            {
                Facing.Back => emergeBack, Facing.Left => emergeLeft, Facing.Right => emergeRight, _ => emergeFront
            };
            if (frames != null && frame < frames.Length) body.sprite = frames[frame];
        }

        [SerializeField] Sprite[] chainFront, chainBack, chainLeft, chainRight;

        internal void ShowChain(Vector3 direction, int frame)
        {
            StartHuntPose(direction);
            var frames = facing switch
            {
                Facing.Back => chainBack, Facing.Left => chainLeft, Facing.Right => chainRight, _ => chainFront
            };
            if (frames != null && frame < frames.Length) body.sprite = frames[frame];
        }

        internal void EndHuntPose()
        {
            huntPose = false;
            walkClock = 0f;
        }

        [SerializeField] AnimationClip hitFront, hitBack, hitLeft, hitRight;
        MonsterHealth hitHealth;
        AnimationClip hitClip;
        float hitUntil;

        void OnDamaged()
        {
            if (!hitHealth.CanTakeDamage || diving || huntPose || slamPose != null) return;
            // Repeated damage during the same reaction leaves the current clip running.
            if (hitClip != null && Time.time < hitUntil) return;
            hitClip = facing switch
            {
                Facing.Back => hitBack, Facing.Left => hitLeft, Facing.Right => hitRight, _ => hitFront
            };
            if (hitClip != null) hitUntil = Time.time + hitClip.length;
        }

        void ApplyHitPose()
        {
            if (hitClip == null) return;
            if (Time.time >= hitUntil || !hitHealth.CanTakeDamage)
            {
                hitClip = null;
                return;
            }
            hitClip.SampleAnimation(body.gameObject, hitClip.length - (hitUntil - Time.time));
        }

        [SerializeField] Sprite[] deathFront, deathBack, deathLeft, deathRight;
        [SerializeField] GameObject deathCorruptionEffect;
        const float DeathMotionDuration = 1.2f, DeathPoseHold = .5f, DeathEffectDuration = .35f;

        void OnDeath()
        {
            StopDive();
            hitClip = null;
            var frames = facing switch
            {
                Facing.Right => deathRight, Facing.Back => deathBack, Facing.Left => deathLeft, _ => deathFront
            };
            StartCoroutine(PlayDeath(frames));
        }

        System.Collections.IEnumerator PlayDeath(Sprite[] frames)
        {
            float elapsed = 0f;
            while (elapsed < DeathMotionDuration && frames != null && frames.Length > 0)
            {
                int index = Mathf.Min(frames.Length - 1, (int)(elapsed * frames.Length / DeathMotionDuration));
                body.sprite = frames[index];
                yield return null;
                elapsed += Time.deltaTime;
            }
            if (frames != null && frames.Length > 0) body.sprite = frames[frames.Length - 1];
            RemoveHud();
            yield return new WaitForSeconds(DeathPoseHold);

            if (deathCorruptionEffect != null)
            {
                var effect = Instantiate(deathCorruptionEffect, transform.position, Quaternion.identity, transform);
                effect.transform.localScale *= .34f;
                var particles = effect.GetComponentsInChildren<ParticleSystem>(true);
                foreach (var system in particles)
                {
                    system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                    var main = system.main;
                    main.loop = false;
                    main.playOnAwake = false;
                    main.stopAction = ParticleSystemStopAction.None;
                    main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                }
                foreach (var system in particles)
                    if (system.name == "Core" || system.name == "Glow") system.Play(false);
            }

            Color color = body.color;
            for (float fade = 0f; fade < DeathEffectDuration; fade += Time.deltaTime)
            {
                float progress = fade / DeathEffectDuration;
                body.color = Color.Lerp(color, new Color(.55f, .09f, .18f, 0f), progress);
                yield return null;
            }
            Destroy(gameObject);
        }

        [ContextMenu("Preview Dive")]
        void PreviewDive()
        {
            if (Application.isPlaying) TryPlayDive(Vector3.zero);
        }

        public bool TryPlayDive(Vector3 direction)
        {
            if (!isActiveAndEnabled || (hitHealth != null && hitHealth.IsDead) || slamPose != null || diving || huntPose || diveAnimator == null) return false;
            if (view == null) view = Camera.main;
            facing = CameraRelativeFacing.Resolve(direction, view, facing, false);
            string state = facing switch
            {
                Facing.Right => "Dive_Right", Facing.Back => "Dive_Back",
                Facing.Left => "Dive_Left", _ => "Dive_Front"
            };
            diving = true;
            diveAnimator.enabled = true;
            diveAnimator.Play(state, 0, 0f);
            diveAnimator.Update(0f);
            return true;
        }

        void StopDive()
        {
            if (!diving) return;
            diving = false;
            diveAnimator.enabled = false;
        }

        void OnDisable()
        {
            RemoveHud();
            StopDive();
            hitClip = null;
            if (hitHealth != null)
            {
                hitHealth.Damaged -= OnDamaged;
                hitHealth.Died -= OnDeath;
            }
        }
        internal Material BodyMaterial => body.sharedMaterial;
        float walkClock;

        internal void BeginSlam(Vector3 direction)
        {
            StopDive();
            if (view == null) view = Camera.main;
            facing = CameraRelativeFacing.Resolve(direction, view, facing, false);
            slamPose = facing switch
            {
                Facing.Right => slamRight, Facing.Back => slamBack, Facing.Left => slamLeft, _ => slamFront
            };
            ShowSlamFrame(0);
        }

        internal void ShowSlamFrame(int frame)
        {
            if (slamPose != null && frame < slamPose.Length) body.sprite = slamPose[frame];
        }

        internal void EndSlam()
        {
            slamPose = null;
            walkClock = 0f;
        }

        Facing facing = Facing.Front;
        Camera view;
        Vector3 previousPosition;

        void Awake()
        {
            GroundShadow.Attach(transform, new GroundShadow.Style(new Vector2(1.25f, .86f),
                new Vector3(0f, .012f, .015f), .46f));
            body.sprite = front;
        }

        void OnEnable()
        {
            previousPosition = transform.position;
            hitHealth = GetComponent<MonsterHealth>();
            if (hitHealth != null)
            {
                hitHealth.Damaged += OnDamaged;
                hitHealth.Died += OnDeath;
            }
            if (started) EnsureHud();
        }

        void Start()
        {
            started = true;
            // All components have completed Awake, so MonsterHealth has initialized HP.
            EnsureHud();
        }

        void EnsureHud()
        {
            if (hitHealth == null || hitHealth.IsDead || hud != null || hudPrefab == null) return;
            hud = Instantiate(hudPrefab);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(hud.gameObject, gameObject.scene);
            hud.Bind(hitHealth);
        }

        void RemoveHud()
        {
            if (hud == null) return;
            hud.gameObject.SetActive(false);
            Destroy(hud.gameObject);
            hud = null;
        }

        void LateUpdate()
        {
            if (hitHealth != null && hitHealth.IsDead) return;
            Vector3 travel = Vector3.ProjectOnPlane(transform.position - previousPosition, Vector3.up);
            previousPosition = transform.position;
            if (slamPose != null || huntPose || diving) hitClip = null;
            if (Time.deltaTime <= 0f || slamPose != null || huntPose) return;
            if (diving)
            {
                if (diveAnimator.GetCurrentAnimatorStateInfo(0).normalizedTime < 1f) return;
                StopDive();
            }
            if (travel.sqrMagnitude <= .000001f)
            {
                walkClock = 0f;
                body.sprite = facing switch
                {
                    Facing.Right => right, Facing.Back => back, Facing.Left => left, _ => front
                };
                ApplyHitPose();
                return;
            }
            if (view == null) view = Camera.main;

            var next = CameraRelativeFacing.Resolve(travel, view, facing, true);
            if (next != facing) walkClock = 0f;
            facing = next;
            Sprite[] frames = facing switch
            {
                Facing.Right => walkRight, Facing.Back => walkBack, Facing.Left => walkLeft, _ => walkFront
            };
            if (frames == null || frames.Length == 0) return;
            body.sprite = frames[(int)walkClock];
            walkClock = Mathf.Repeat(walkClock + Time.deltaTime * walkFramesPerSecond, frames.Length);
            ApplyHitPose();
        }
    }
}
