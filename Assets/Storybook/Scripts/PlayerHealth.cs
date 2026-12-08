using System;
using UnityEngine;
namespace Storybook
{
    [RequireComponent(typeof(HongGildong))]
    public sealed class PlayerHealth : MonoBehaviour
    {
        [SerializeField, Min(1)] float maxHP = 100;
        [SerializeField] float currentHP;
        HongGildong player;
        double deathDeceptionUntil;
        internal double PocketWatchReadyAt { get; set; }
        internal bool HasDeathDeceptionProtection => Time.timeAsDouble < deathDeceptionUntil;
        public float CurrentHP => currentHP;
        public float MaxHP => maxHP + (Relics?.Find<PrimordialSeedRelic>()?.GetMaxHealthBonus(this) ?? 0f);
        int seedAcquiredAtKillCount;
        internal int SeedKills => MonsterKillCount - seedAcquiredAtKillCount;
        public bool IsDead => currentHP <= 0;
        public int MonsterKillCount { get; private set; }
        readonly System.Random fragmentRandom = new(Guid.NewGuid().GetHashCode());
        public long StoryFragments { get; private set; }
        public FairyTaleRelicInventory Relics { get; private set; }
        readonly TrialSkillUpgrade[] skillUpgrades = new TrialSkillUpgrade[3];
        internal event System.Action<HudSkill> SkillUpgradeChanged;
        internal int AzureUpgradeRevision { get; private set; }
        internal int SkillUpgradeCount { get; private set; }

        internal TrialSkillUpgrade SkillUpgradeFor(HudSkill skill) =>
            (int)skill >= 0 && (int)skill < skillUpgrades.Length ? skillUpgrades[(int)skill] : null;

        internal bool CanAcquireSkillUpgrade(TrialSkillUpgrade upgrade) =>
            !IsDead && upgrade != null && (int)upgrade.Skill >= 0 &&
            (int)upgrade.Skill < skillUpgrades.Length && SkillUpgradeFor(upgrade.Skill) == null;

        internal bool TryAcquireSkillUpgrade(TrialSkillUpgrade upgrade)
        {
            if (!CanAcquireSkillUpgrade(upgrade)) return false;
            SetSkillUpgrade(upgrade.Skill, upgrade);
            return true;
        }

        void SetSkillUpgrade(HudSkill skill, TrialSkillUpgrade upgrade)
        {
            int slot = (int)skill;
            var previous = skillUpgrades[slot];
            if (previous == upgrade) return;
            if (previous != null) SkillUpgradeCount--;
            if (upgrade != null) SkillUpgradeCount++;
            skillUpgrades[slot] = upgrade;
            if (skill == HudSkill.AzureSlash) AzureUpgradeRevision++;
            if (skill == HudSkill.Windstep) player.ClearWindstepUpgrade();
            SkillUpgradeChanged?.Invoke(skill);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        internal void SetSkillUpgradeForTesting(HudSkill skill, TrialSkillUpgrade upgrade)
        {
            if ((int)skill < 0 || (int)skill >= skillUpgrades.Length ||
                (upgrade != null && (upgrade.Skill != skill || !upgrade.IsImplemented))) return;
            SetSkillUpgrade(skill, upgrade);
        }
#endif
        internal event Action<int> StoryFragmentsGained;
        public event Action Damaged, Died;
        internal bool ChapterClearProtected { get; set; }
        void Awake()
        {
            player = GetComponent<HongGildong>();
            currentHP = maxHP;
            Relics = new FairyTaleRelicInventory(this);
        }
        internal void RecordMonsterKill()
        {
            var seed = IsDead ? null : Relics.Find<PrimordialSeedRelic>();
            int previous = seed != null ? seed.GrowthLevel(this) : 0;
            MonsterKillCount++;
            if (seed == null) return;

            int level = seed.GrowthLevel(this);
            if (level == previous) return;
            TryHeal(seed.CurrentHealthPerGrowth * (level - previous));
            player.PlaySeedGrowth(seed, level == seed.MaxGrowth);
        }

        internal void BeginSeedGrowth() => seedAcquiredAtKillCount = MonsterKillCount;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        internal void ClearSeedGrowthForTesting()
        {
            BeginSeedGrowth();
            currentHP = Mathf.Min(currentHP, MaxHP);
            player.ClearSeedGrowthVisual();
        }
#endif

        internal void AwardStoryFragments(int minimum, int maximum)
        {
            minimum = Mathf.Max(0, minimum);
            maximum = Mathf.Max(minimum, maximum);
            // Random.Next excludes its upper bound. Handle the largest int without overflow.
            int amount = maximum < int.MaxValue ? fragmentRandom.Next(minimum, maximum + 1)
                : minimum > 0 ? fragmentRandom.Next(minimum - 1, maximum) + 1
                : fragmentRandom.Next(1 << 30) * 2 + fragmentRandom.Next(2);
            if (amount == 0) return;

            StoryFragments += amount;
            StoryFragmentsGained?.Invoke(amount);
            GameAudio.Play(Sfx.FragmentPickup);
        }

        internal bool TrySpendStoryFragments(int amount, Func<bool> apply)
        {
            if (amount < 0 || StoryFragments < amount) return false;
            StoryFragments -= amount;
            bool committed = false;
            try
            {
                committed = apply();
                return committed;
            }
            finally
            {
                if (!committed) StoryFragments += amount;
            }
        }

        public bool TryHeal(float amount)
        {
            float limit = MaxHP;
            if (!isActiveAndEnabled || IsDead || currentHP >= limit || amount <= 0f ||
                float.IsNaN(amount) || float.IsInfinity(amount)) return false;
            float before = currentHP;
            currentHP = Mathf.Min(limit, currentHP + amount);
            CombatNumbers.Show(this, currentHP - before, CombatNumberKind.Heal);
            return true;
        }

        public bool TryTakeDamage(float damage) => TryTakeDamage(damage, CombatNumberKind.PlayerHit);

        internal bool TryTakeDamage(float damage, CombatNumberKind kind)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (TestInvulnerable || PalaceDeveloperMenu.BlocksGameplay) return false;
#endif
            if(!isActiveAndEnabled || IsDead || ChapterClearProtected || player.IsInvulnerable || damage<=0 || float.IsNaN(damage) || float.IsInfinity(damage))return false;
            float before = currentHP;
            damage *= player.WindstepDamageMultiplier;
            if (damage >= currentHP && Relics.Consume<DeceiversHeartRelic>() is { } heart)
            {
                currentHP = Mathf.Max(float.Epsilon, MaxHP * heart.HealthFraction);
                if (currentHP > before) CombatNumbers.Show(this, currentHP - before, CombatNumberKind.Heal);
                else CombatNumbers.Show(this, before - currentHP, kind);
                deathDeceptionUntil = Time.timeAsDouble + heart.InvulnerabilityDuration;
                player.PlayDeathDeception(heart);
                return true;
            }

            currentHP=Mathf.Max(0,currentHP-damage);
            CombatNumbers.Show(this, before - currentHP, kind);
            GameAudio.Play(IsDead ? Sfx.PlayerDeath : Sfx.PlayerHurt, kind == CombatNumberKind.PlayerHit ? 1f : .45f);
            if(IsDead){player.enabled=false;Died?.Invoke();}else Damaged?.Invoke();
            return true;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        internal bool TestInvulnerable { get; set; }

        internal void SetOneHPForTesting()
        {
            if (!IsDead) currentHP = 1f;
        }

        internal void ClearFragmentsForTesting() => StoryFragments = 0;
#endif
    }
}
