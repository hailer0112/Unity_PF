using UnityEngine;

namespace Storybook
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController), typeof(PalaceExecutionerVisual))]
    [RequireComponent(typeof(PalaceExecutionerSlamVfx))]
    public sealed partial class PalaceExecutionerGroundSlam : MonoBehaviour
    {
        [SerializeField, Min(0f)] float useDistance = 5f;
        [SerializeField, Min(.01f)] float windup = 1.2f;
        [SerializeField, Range(1f, 180f)] float arc = 70f;
        [SerializeField, Min(.01f)] float reach = 5f;
        [SerializeField, Min(1)] int waveCount = 3;
        [SerializeField, Min(.01f)] float interval = .3f;
        [SerializeField, Min(0f)] float damage = 20f;
        [SerializeField, Min(0f)] float recovery = .8f;
        [SerializeField, Min(0f)] float cooldown = 8f;
        [SerializeField, Min(0f)] float descent = .12f;
        [SerializeField, Min(0f)] float chaseSpeed = 1.22f;

        CharacterController controller;
        PalaceExecutionerVisual visual;
        MonsterHealth health;
        PlayerHealth target;
        Bounds bounds;
        ChargedAttackWarning warning;
        LineRenderer outline;
        PalaceExecutionerSlamVfx vfx;
        bool slashStarted;
        Vector3 origin, direction;
        float elapsed, cooldownLeft;
        int emitted;
        bool attacking;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            visual = GetComponent<PalaceExecutionerVisual>();
            health = GetComponent<MonsterHealth>();
            vfx = GetComponent<PalaceExecutionerSlamVfx>();
        }

        void OnEnable()
        {
            if (health != null) health.Died += Cancel;
        }

        void OnDisable()
        {
            if (health != null) health.Died -= Cancel;
            Cancel();
        }

        internal void BeginEncounter(PlayerHealth player, Bounds room)
        {
            target = player;
            bounds = room;
        }

        void Update()
        {
            if (target == null || target.IsDead || (health != null && health.IsDead))
            {
                if (attacking || chaining || huntPhase != HuntPhase.None) Cancel();
                return;
            }
            float dt = Time.deltaTime;
            if (dt <= 0f || (health != null && health.IsTimeStopped)) return;
            Vector3 offset = target.transform.position - transform.position;
            offset.y = 0f;
            if (chaining)
            {
                cooldownLeft = Mathf.Max(0f, cooldownLeft - dt);
                huntCooldownLeft = Mathf.Max(0f, huntCooldownLeft - dt);
                TickChain(dt);
                return;
            }
            chainCooldownLeft = Mathf.Max(0f, chainCooldownLeft - dt);
            if (huntPhase != HuntPhase.None)
            {
                cooldownLeft = Mathf.Max(0f, cooldownLeft - dt);
                TickHunt(dt);
                return;
            }
            huntCooldownLeft = Mathf.Max(0f, huntCooldownLeft - dt);
            if (attacking)
            {
                TickAttack(dt);
                return;
            }

            cooldownLeft = Mathf.Max(0f, cooldownLeft - dt);
            if (chainCooldownLeft <= 0f && offset.sqrMagnitude <= chainUseDistance * chainUseDistance)
            {
                StartChain(offset);
                return;
            }
            if (cooldownLeft <= 0f && offset.sqrMagnitude <= useDistance * useDistance)
            {
                StartAttack(offset);
                return;
            }
            if (huntCooldownLeft <= 0f && offset.sqrMagnitude <= useDistance * useDistance)
            {
                StartHunt(offset);
                return;
            }
            if (offset.sqrMagnitude <= 1f) return;
            var destination = bounds.ClosestPoint(target.transform.position);
            destination.y = transform.position.y;
            var step = Vector3.ClampMagnitude(destination - transform.position, dt * chaseSpeed);
            controller.Move(step + Vector3.down * (dt * 1.5f));
        }

        void StartAttack(Vector3 offset)
        {
            EnsureEffects();
            attacking = true;
            elapsed = 0f;
            emitted = 0;
            slashStarted = false;
            origin = transform.position;
            direction = offset.sqrMagnitude > .000001f ? offset.normalized : Vector3.back;
            visual.BeginSlam(direction);
            vfx.Prepare(origin, direction, visual.BodyMaterial);
            vfx.Charge(0f);
            Vector3 ground = origin + Vector3.up * .025f;
            outline.SetPosition(0, ground);
            for (int i = 0; i <= 32; i++)
                outline.SetPosition(i + 1, ground + Quaternion.Euler(0f, arc * (i / 32f - .5f), 0f) * direction * reach);
            outline.enabled = true;
            warning.BeginSector(ground, direction, reach, arc);
            GameAudio.Play(Sfx.MonsterWindup);
        }

        void TickAttack(float dt)
        {
            elapsed += dt;
            float strikeTime = windup + descent;
            if (elapsed < windup)
            {
                float progress = elapsed / windup;
                visual.ShowSlamFrame(progress < .12f ? 0 : progress < .33f ? 1 : 2);
                warning.SetProgress(progress);
                vfx.Charge(progress);
                return;
            }
            if (!slashStarted)
            {
                slashStarted = true;
                vfx.BeginSlash(origin, direction, descent);
            }
            if (elapsed < strikeTime)
            {
                warning.SetProgress(1f);
                visual.ShowSlamFrame(3);
                return;
            }

            warning.Hide();
            float sinceStrike = elapsed - strikeTime;
            if (emitted == 0) visual.ShowSlamFrame(4);
            while (emitted < waveCount && sinceStrike >= emitted * interval && !target.IsDead)
                EmitWave(emitted++);
            float recoveryClock = sinceStrike - (waveCount - 1) * interval;
            visual.ShowSlamFrame(recoveryClock < recovery * .65f ? 4 : 5);
            if (recoveryClock < recovery && !target.IsDead) return;
            attacking = false;
            cooldownLeft = cooldown;
            visual.EndSlam();
        }

        void EmitWave(int index)
        {
            float width = reach / waveCount;
            float near = index * width;
            float far = (index + 1) * width;
            if (index == 0) vfx.Impact(origin + direction * Mathf.Min(far, .96f), direction);
            GameAudio.Play(Sfx.ExecutionerSlam, index == 0 ? 1f : .6f);
            vfx.Wave(origin, direction, arc, near, far, interval);

            Vector3 offset = target.transform.position - origin;
            offset.y = 0f;
            float distance = offset.magnitude;
            if (distance < near || (index == waveCount - 1 ? distance > far : distance >= far)) return;
            if (distance > .0001f && Vector3.Angle(direction, offset) > arc * .5f) return;
            target.TryTakeDamage(damage);
        }

        void EnsureEffects()
        {
            if (warning == null)
            {
                var root = new GameObject("Ground Slam Warning");
                root.transform.SetParent(transform, false);
                root.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                outline = root.AddComponent<LineRenderer>();
                outline.useWorldSpace = true;
                outline.loop = true;
                outline.alignment = LineAlignment.TransformZ;
                outline.positionCount = 34;
                outline.startWidth = outline.endWidth = .045f;
                outline.sharedMaterial = visual.BodyMaterial;
                outline.startColor = outline.endColor = new Color(1f, .08f, .12f);
                outline.sortingOrder = 7;
                outline.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                outline.receiveShadows = false;
                warning = gameObject.AddComponent<ChargedAttackWarning>();
                warning.BindOutline(outline);
            }
        }

        void Cancel()
        {
            attacking = false;
            CancelHunt();
            CancelChain();
            if (warning != null) warning.Hide();
            if (vfx != null) vfx.Clear();
            if (visual != null) visual.EndSlam();
        }
    }
}