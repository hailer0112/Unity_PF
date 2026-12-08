using System.Globalization;
using UnityEngine;

namespace Storybook
{
    [CreateAssetMenu(menuName = "Storybook/Relics/Primordial Seed")]
    public sealed class PrimordialSeedRelic : FairyTaleRelic
    {
        [SerializeField, Min(1)] int killsPerGrowth = 10, maxGrowth = 10;
        [SerializeField, Min(0f)] float maxHealthPerGrowth = 3f, currentHealthPerGrowth = 3f;
        [SerializeField, Min(0f)] float attackBonusPerGrowth = .03f;
        [Tooltip("Index = growth count. Missing entries fall back to the nearest earlier stage.")]
        [SerializeField] string[] stageNames;
        [Tooltip("Index = growth count. Missing icons fall back to the nearest earlier stage, then the base icon.")]
        [SerializeField] Sprite[] stageIcons;
        [SerializeField] Sprite sprout;
        [SerializeField] Material lifeParticleMaterial;
        [SerializeField, Min(.1f)] float growthDuration = .7f, evolutionDuration = 1.2f;
        [SerializeField, Min(.01f)] float growthSize = .37f, evolutionSize = .51f;

        int KillsPerGrowth => Mathf.Max(1, killsPerGrowth);
        internal int MaxGrowth => Mathf.Max(1, maxGrowth);
        float MaxHealthPerGrowth => Mathf.Max(0f, maxHealthPerGrowth);
        internal float CurrentHealthPerGrowth => Mathf.Max(0f, currentHealthPerGrowth);
        float AttackBonusPerGrowth => Mathf.Max(0f, attackBonusPerGrowth);
        internal Sprite Sprout => sprout;
        internal Material LifeParticleMaterial => lifeParticleMaterial;
        internal float GrowthDuration => Mathf.Max(.1f, growthDuration);
        internal float EvolutionDuration => Mathf.Max(.1f, evolutionDuration);
        internal float GrowthSize => Mathf.Max(.01f, growthSize);
        internal float EvolutionSize => Mathf.Max(.01f, evolutionSize);

        internal int GrowthLevel(PlayerHealth player) => Mathf.Min(MaxGrowth, player.SeedKills / KillsPerGrowth);
        internal float GetMaxHealthBonus(PlayerHealth player) => GrowthLevel(player) * MaxHealthPerGrowth;
        protected internal override float GetAttackBonus(PlayerHealth player) => GrowthLevel(player) * AttackBonusPerGrowth;
        protected internal override void OnAcquired(PlayerHealth player) => player.BeginSeedGrowth();

        internal override Sprite GetOwnedIcon(PlayerHealth player)
        {
            if (stageIcons != null)
                for (int i = Mathf.Min(GrowthLevel(player), stageIcons.Length - 1); i >= 0; i--)
                    if (stageIcons[i] != null) return stageIcons[i];
            return Icon;
        }

        string StageName(int level)
        {
            if (stageNames != null)
                for (int i = Mathf.Min(level, stageNames.Length - 1); i >= 0; i--)
                    if (!string.IsNullOrWhiteSpace(stageNames[i])) return stageNames[i];
            return $"{level + 1}단계";
        }

        public override string Description => base.Description?
            .Replace("{kills}", KillsPerGrowth.ToString(CultureInfo.InvariantCulture))
            .Replace("{maxHP}", Number(MaxHealthPerGrowth))
            .Replace("{currentHP}", Number(CurrentHealthPerGrowth))
            .Replace("{attack}", Percent(AttackBonusPerGrowth))
            .Replace("{cap}", MaxGrowth.ToString(CultureInfo.InvariantCulture));

        internal override string DescribeActiveEffect(PlayerHealth player)
        {
            int level = GrowthLevel(player);
            string stage = $"성장 단계   {StageName(level)}";
            return level >= MaxGrowth ? stage :
                $"{stage}\n다음 성장까지   {player.SeedKills % KillsPerGrowth} / {KillsPerGrowth}";
        }

        internal string GrowthNotice(bool evolved) => evolved ? StageName(MaxGrowth) :
            $"최대 HP +{Number(MaxHealthPerGrowth)}  ·  공격력 +{Percent(AttackBonusPerGrowth)}";

        static string Number(float value) => value.ToString("G", CultureInfo.InvariantCulture);
        static string Percent(float value) => value.ToString("0.##%", CultureInfo.InvariantCulture);
    }
}
