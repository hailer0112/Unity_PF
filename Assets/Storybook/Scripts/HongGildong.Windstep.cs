using UnityEngine;
using UnityEngine.InputSystem;

namespace Storybook
{
    public sealed partial class HongGildong
    {
        [Header("E - Windstep")]
        [SerializeField, Min(.01f)] float windstepDuration = 4f;
        [SerializeField, Min(0f)] float windstepSpeedBonus = .4f;
        [SerializeField, Min(0f)] float windstepCooldown = 12f;

        [SerializeField] Sprite[] windstepFrames = new Sprite[20];
        [SerializeField] Sprite[] drawnWindstepFrames = new Sprite[20];
        const int WindstepFramesPerDirection = 5;
        const float WindstepFrameDuration = .12f;
        float windstepMotionTime;
        double drawnWindstepStartedAt = double.NegativeInfinity;

        InputAction windstepInput;
        double windstepEndsAt, windstepReadyAt;
        bool windstepVisualActive, windstepWishRefreshAvailable;
        WindstepVisual windstepVisual;

        [SerializeField, Min(0f)] float galeBladeAttackSpeedBonus = .5f;
        [SerializeField, Min(.01f)] float windPressureRadius = 2.5f;
        [SerializeField, Min(0f)] float windPressureDamage = 30f, windPressurePush = 2f;
        [SerializeField, Min(.01f)] float windPressurePushTime = .3f;
        [SerializeField, Range(0f, .95f)] float windBlessingReduction = .4f;

        TrialSkillUpgrade windstepUpgrade;
        readonly System.Collections.Generic.List<MonsterCombatAI> pressureTargets = new();
        WindstepUpgradeVfx pressureEffect, blessingAura;

        bool WindstepHasUpgrade(string id) => IsWindstepActive && windstepUpgrade?.Id == id &&
            manaHealth != null && manaHealth.SkillUpgradeFor(HudSkill.Windstep) == windstepUpgrade;

        float WindstepBasicAttackSpeed =>
            WindstepHasUpgrade("GaleBlade") ? 1f + galeBladeAttackSpeedBonus : 1f;

        internal float WindstepDamageMultiplier =>
            WindstepHasUpgrade("WindBlessing") ? 1f - windBlessingReduction : 1f;

        void StartWindstepUpgrade()
        {
            ClearWindstepUpgrade();
            windstepUpgrade = manaHealth != null ? manaHealth.SkillUpgradeFor(HudSkill.Windstep) : null;
            if (WindstepHasUpgrade("WindBlessing")) CreateBlessingAura();
            if (!WindstepHasUpgrade("WindPressure")) return;

            Vector3 center = transform.position + Vector3.up * .4f;
            var hitTargets = new System.Collections.Generic.HashSet<AttackTarget>();
            foreach (var collider in Physics.OverlapSphere(center, windPressureRadius, targetMask, QueryTriggerInteraction.Collide))
            {
                var enemy = AttackTarget.FromDamageCollider(collider, out _);
                if (enemy == null || !enemy.CanTakeDamage || !hitTargets.Add(enemy)) continue;
                if (enemy is MonsterHealth monster)
                {
                    monster.ReceivePlayerAttack(windPressureDamage, transform.position, AttackRelics, CombatNumberKind.Skill);
                    if (!monster.CanTakeDamage || monster.GetComponent<PalaceExecutionerGroundSlam>() != null ||
                        monster.GetComponent<DragonKingTridentSlam>() != null ||
                        !monster.TryGetComponent(out MonsterCombatAI ai)) continue;
                    Vector3 away = Vector3.ProjectOnPlane(monster.transform.position - transform.position, Vector3.up);
                    if (away.sqrMagnitude <= .0001f) away = facing;
                    ai.BeginWindPressure(away.normalized * windPressurePush, windPressurePushTime);
                    pressureTargets.Add(ai);
                }
                else enemy.ReceiveDamage(ApplyAttackPower(windPressureDamage), transform.position);
            }
            pressureEffect = WindstepUpgradeVfx.ShowPressure(transform.position, windPressureRadius, body);
            GameAudio.Play(Sfx.WindPressure);
            if (hitTargets.Count > 0) ClearingCamera.SkillImpactShake(ClearingCamera.SkillImpact.WindPressure);
        }

        void CreateBlessingAura()
        {
            if (blessingAura != null) return;
            blessingAura = WindstepUpgradeVfx.ShowBlessing(transform, body);
            GameAudio.Play(Sfx.WindBlessing);
        }

        internal void ClearWindstepUpgrade()
        {
            windstepUpgrade = null;
            if (blessingAura != null)
            {
                blessingAura.gameObject.SetActive(false);
                Destroy(blessingAura.gameObject);
                blessingAura = null;
            }
            if (pressureEffect != null)
            {
                pressureEffect.gameObject.SetActive(false);
                Destroy(pressureEffect.gameObject);
                pressureEffect = null;
            }
            foreach (var target in pressureTargets)
                if (target != null) target.CancelWindPressure();
            pressureTargets.Clear();
        }
        public bool IsWindstepActive => isActiveAndEnabled && Time.timeAsDouble < windstepEndsAt;
        public float WindstepTimeRemaining => IsWindstepActive ? (float)(windstepEndsAt - Time.timeAsDouble) : 0f;
        public float WindstepCooldownRemaining => (float)System.Math.Max(0d, windstepReadyAt - Time.timeAsDouble);
        public float EffectiveWalkSpeed => walkSpeed * (IsWindstepActive ? 1f + windstepSpeedBonus : 1f);

        void InitializeWindstepInput()
        {
            windstepInput = new InputAction("Windstep", InputActionType.Button, "<Keyboard>/leftShift");
            windstepInput.AddBinding("<Keyboard>/rightShift");
        }

        void UpdateWindstep(bool acceptInput)
        {
            if (acceptInput && windstepInput.WasPressedThisFrame()) BeginWindstep();

            if (IsWindstepActive) return;

            ClearWindstepUpgrade();
            if (windstepVisualActive)
            {
                windstepVisual.End();
                windstepVisualActive = false;
            }

        }

        bool BeginWindstep()
        {
            if (IsCastingSwordTyphoon || (IsWindstepActive && !windstepWishRefreshAvailable) ||
                WindstepCooldownRemaining > 0f || !TrySpendSkillMana(HudSkill.Windstep, out float spentMana)) return false;

            windstepWishRefreshAvailable = false;

            double now = Time.timeAsDouble;
            drawnWindstepStartedAt = weaponStance == WeaponStance.Drawn ? now : double.NegativeInfinity;
            if (weaponStance == WeaponStance.Drawn)
                weaponStanceChangeAt = now + CombatStanceDuration;
            windstepMotionTime = 0f;
            windstepEndsAt = now + windstepDuration;
            windstepReadyAt = now + windstepCooldown;
            BeginWindstepVisual();
            GameAudio.Play(Sfx.Windstep);
            NotifySkillCast(HudSkill.Windstep, spentMana);
            StartWindstepUpgrade();
            return true;
        }

        Sprite DrawnWindstepPose()
        {
            if (!IsWindstepActive || weaponStance != WeaponStance.Drawn ||
                drawnWindstepFrames.Length != WindstepFramesPerDirection * 4)
                return null;
            float elapsed = (float)(Time.timeAsDouble - drawnWindstepStartedAt);
            if (elapsed >= WindstepFramesPerDirection * WindstepFrameDuration) return null;

            int frame = Mathf.FloorToInt(elapsed / WindstepFrameDuration);
            Sprite pose = drawnWindstepFrames[ArmedSpriteDirection() * WindstepFramesPerDirection + frame];
            if (pose == null) return null;
            body.flipX = false;
            return pose;
        }

        Sprite WindstepMotionPose(Vector3 velocity)
        {
            int frame = (int)(windstepMotionTime / WindstepFrameDuration);
            if (WindstepTimeRemaining <= WindstepFrameDuration)
                frame = 4;
            else if (frame >= 4)
                return null;

            windstepMotionTime += Time.deltaTime;
            int direction = Mathf.Abs(velocity.x) > Mathf.Abs(velocity.z)
                ? (velocity.x > 0f ? 0 : 1) : (velocity.z > 0f ? 3 : 2);
            return windstepFrames[direction * 5 + frame];
        }

        internal double SuspendForFloorTransition()
        {
            double windstepExpiry = windstepEndsAt;
            enabled = false;
            return windstepExpiry;
        }

        internal void ResumeFromFloorTransition(double windstepExpiry)
        {
            enabled = true;
            if (windstepExpiry <= Time.timeAsDouble) return;
            windstepEndsAt = windstepExpiry;
            BeginWindstepVisual();
        }

        void BeginWindstepVisual()
        {
            if (windstepVisual == null) windstepVisual = WindstepVisual.Create(transform);
            windstepVisual.Begin();
            windstepVisualActive = true;
        }

        void ClearWindstep()
        {
            ClearWindstepUpgrade();
            windstepEndsAt = 0d;
            drawnWindstepStartedAt = double.NegativeInfinity;
            windstepVisualActive = false;
            if (windstepVisual != null) windstepVisual.Clear();
        }
    }
}
