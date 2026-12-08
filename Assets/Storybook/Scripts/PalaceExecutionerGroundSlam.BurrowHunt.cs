using UnityEngine;

namespace Storybook
{
    public sealed partial class PalaceExecutionerGroundSlam
    {
        enum HuntPhase { None, Dive, Pursuit, Warning, Emerge, Recovery }

        [SerializeField, Min(.01f)] float huntDiveTime = .8f, huntPursuitTime = 2.2f;
        [SerializeField, Min(.01f)] float huntWarningTime = .8f;
        [SerializeField] AudioClip huntBiteSound;
        [SerializeField, Min(0f)] float huntSpeedMultiplier = 1.5f;
        [SerializeField, Min(.01f)] float huntRadius = 2f;
        [SerializeField, Min(0f)] float huntDamage = 30f;
        [SerializeField, Min(.01f)] float huntRecovery = 1f, huntCooldown = 12f;
        [SerializeField, Min(1f)] float huntEmergeFramesPerSecond = 8f;

        const int EmergeFrameCount = 5, DamageFrame = 2;

        HuntPhase huntPhase;
        float huntClock, huntCooldownLeft;
        CharacterController ignoredPlayer;
        int emergeFrame;
        bool ownsIgnore;
        Vector3 huntFacing, huntImpactCenter;
        float huntImpactRadius;

        void StartHunt(Vector3 offset)
        {
            huntFacing = offset;
            huntPhase = HuntPhase.Dive;
            huntClock = 0f;
            visual.SampleHuntDive(huntFacing, 0f);
            GameAudio.Play(Sfx.ExecutionerDive);
        }

        void TickHunt(float dt)
        {
            switch (huntPhase)
            {
                case HuntPhase.Dive:
                    huntClock += dt;
                    if (huntClock < huntDiveTime)
                    {
                        visual.SampleHuntDive(huntFacing, huntClock / huntDiveTime);
                        break;
                    }
                    float remainder = huntClock - huntDiveTime;
                    huntPhase = HuntPhase.Pursuit;
                    huntClock = 0f;
                    if (health != null) health.IsBurrowed = true;
                    ignoredPlayer = target.GetComponent<CharacterController>();
                    ownsIgnore = ignoredPlayer != null && !Physics.GetIgnoreCollision(controller, ignoredPlayer);
                    if (ownsIgnore) Physics.IgnoreCollision(controller, ignoredPlayer, true);
                    visual.ShowBurrowTravel(Vector3.zero, 0f);
                    TickHunt(remainder);
                    break;

                case HuntPhase.Pursuit:
                    float moveTime = Mathf.Min(dt, Mathf.Max(0f, huntPursuitTime - huntClock));
                    Vector3 destination = bounds.ClosestPoint(target.transform.position);
                    destination.y = transform.position.y;
                    Vector3 from = transform.position;
                    Vector3 step = Vector3.ClampMagnitude(destination - from, moveTime * chaseSpeed * huntSpeedMultiplier);
                    if (moveTime > 0f) controller.Move(step + Vector3.down * (moveTime * 1.5f));
                    Vector3 travel = Vector3.ProjectOnPlane(transform.position - from, Vector3.up);
                    if (travel.sqrMagnitude > .000001f) huntFacing = travel;
                    huntClock += dt;
                    if (huntClock < huntPursuitTime)
                    {
                        visual.ShowBurrowTravel(travel, huntClock);
                        break;
                    }
                    float warningRemainder = huntClock - huntPursuitTime;
                    BeginHuntWarning();
                    TickHunt(warningRemainder);
                    break;

                case HuntPhase.Warning:
                    huntClock += dt;
                    warning.SetProgress(huntClock / huntWarningTime);
                    if (huntClock < huntWarningTime) break;
                    float emergeRemainder = huntClock - huntWarningTime;
                    BeginEmergence();
                    TickEmergence(emergeRemainder);
                    break;

                case HuntPhase.Emerge:
                    TickEmergence(dt);
                    break;

                case HuntPhase.Recovery:
                    huntClock += dt;
                    if (huntClock < huntRecovery) break;
                    CancelHunt();
                    huntCooldownLeft = huntCooldown;
                    break;
            }
        }

        void BeginHuntWarning()
        {
            huntPhase = HuntPhase.Warning;
            huntClock = 0f;
            huntImpactCenter = transform.position;
            huntImpactRadius = huntRadius;
            visual.ShowBurrowTravel(huntFacing, 0f);

            EnsureEffects();
            Vector3 ground = huntImpactCenter + Vector3.up * .025f;
            for (int i = 0; i < outline.positionCount; i++)
            {
                float angle = i * (2f * Mathf.PI / outline.positionCount);
                outline.SetPosition(i, ground +
                    new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * huntImpactRadius);
            }
            outline.enabled = true;
            warning.BeginCircle(ground, huntImpactRadius);
        }

        void BeginEmergence()
        {
            huntPhase = HuntPhase.Emerge;
            huntClock = 0f;
            emergeFrame = 0;
            RestoreSurfaceCollision();
            // The last pursuit direction is updated even on the final movement step.
            visual.ShowHuntEmergence(huntFacing, emergeFrame);
        }

        void TickEmergence(float dt)
        {
            huntClock += dt;
            float fps = Mathf.Max(1f, huntEmergeFramesPerSecond);
            int next = Mathf.Min(EmergeFrameCount - 1, Mathf.FloorToInt(huntClock * fps));
            if (next != emergeFrame)
                visual.ShowHuntEmergence(Vector3.zero, next);

            if (emergeFrame < DamageFrame && next >= DamageFrame)
            {
                warning.Hide();
                if (huntBiteSound != null)
                    AudioSource.PlayClipAtPoint(huntBiteSound, huntImpactCenter, .75f);
                var camera = Camera.main;
                if (camera != null && camera.TryGetComponent(out ClearingCamera shake))
                    shake.RequestCombatShake(false, true);
                Vector3 offset = target.transform.position - huntImpactCenter;
                offset.y = 0f;
                if (offset.sqrMagnitude <= huntImpactRadius * huntImpactRadius)
                    target.TryTakeDamage(huntDamage);
            }

            emergeFrame = next;
            float duration = EmergeFrameCount / fps;
            if (huntClock < duration) return;
            huntPhase = HuntPhase.Recovery;
            visual.EndHuntPose();
            huntClock -= duration;
        }
        void RestoreSurfaceCollision()
        {
            if (health != null) health.IsBurrowed = false;
            if (ownsIgnore && controller.enabled && ignoredPlayer != null && ignoredPlayer.enabled &&
                controller.gameObject.activeInHierarchy && ignoredPlayer.gameObject.activeInHierarchy)
                Physics.IgnoreCollision(controller, ignoredPlayer, false);
            ownsIgnore = false;
            ignoredPlayer = null;
        }

        void CancelHunt()
        {
            if (huntPhase == HuntPhase.None) return;
            RestoreSurfaceCollision();
            if (warning != null) warning.Hide();
            huntPhase = HuntPhase.None;
            visual.EndHuntPose();
        }
    }
}