using System;
using System.Collections.Generic;
using UnityEngine;

namespace Storybook
{
    internal sealed class TrialSkillUpgrade
    {
        internal readonly HudSkill Skill;
        internal readonly string Id, Name, Description;
        internal readonly Sprite Icon;
        internal readonly bool IsImplemented;
        internal string SkillLabel => Skill switch
        {
            HudSkill.AzureSlash => "RMB · 청풍참",
            HudSkill.CloneSlash => "E · 분신연참",
            _ => "SHIFT · 풍신보"
        };

        TrialSkillUpgrade(HudSkill skill, string id, string name, string description, bool implemented = false)
        {
            Skill = skill;
            Id = id;
            IsImplemented = implemented;
            Name = name;
            Description = description;
            Icon = Resources.Load<Sprite>("TrialSkillUpgrades/" + id);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        internal static IReadOnlyList<TrialSkillUpgrade> TestCatalog => Catalog;
#endif

        static readonly TrialSkillUpgrade[] Catalog =
        {
            new(HudSkill.AzureSlash, "TripleWind", "삼연풍", "청풍참이 세 갈래 검기로 퍼집니다. 각 검기는 기본 피해의 60%를 줍니다.", implemented: true),
            new(HudSkill.AzureSlash, "ReturningWind", "회귀풍", "최대 사거리에서 돌아옵니다. 회귀 검기는 기본 피해의 70%를 줍니다.", implemented: true),
            new(HudSkill.AzureSlash, "StormSlash", "폭풍참", "첫 적중 지점에 반경 1.5의 폭풍을 일으켜 기본 피해의 40%를 줍니다.", implemented: true),
            new(HudSkill.CloneSlash, "EndlessSlashes", "무한연참", "분신연참의 공격 횟수가 3회에서 5회로 늘어납니다.", implemented: true),
            new(HudSkill.CloneSlash, "HuntingClone", "추혼분신", "분신이 5 Unit 안의 가장 가까운 적을 추적해 참격합니다.", implemented: true),
            new(HudSkill.CloneSlash, "AfterimageBurst", "잔영 폭발", "마지막 참격의 분신 위치에 반경 2 Unit, 참격 피해의 200%인 폭발이 일어납니다.", implemented: true),
            new(HudSkill.Windstep, "GaleBlade", "질풍검", "풍신보가 지속되는 동안 기본 공격속도가 50% 증가합니다.", implemented: true),
            new(HudSkill.Windstep, "WindPressure", "풍압", "발동 시 반경 2.5 Unit에 피해 30. 일반 적은 0.3초간 최대 2 Unit 밀려납니다.", implemented: true),
            new(HudSkill.Windstep, "WindBlessing", "바람의 가호", "풍신보가 지속되는 동안 받는 피해가 40% 감소합니다.", implemented: true)
        };

        internal static TrialSkillUpgrade[] MakeOffers(PlayerHealth owner, TrialSkillUpgrade[] previous)
        {
            if (previous != null && Array.TrueForAll(previous, owner.CanAcquireSkillUpgrade)) return previous;
            var result = new List<TrialSkillUpgrade>(3);
            if (previous != null)
                foreach (var choice in previous)
                    if (owner.CanAcquireSkillUpgrade(choice)) result.Add(choice);

            var pool = new List<TrialSkillUpgrade>();
            foreach (var choice in Catalog)
                if (owner.CanAcquireSkillUpgrade(choice) && !result.Contains(choice)) pool.Add(choice);

            var random = new System.Random();
            while (result.Count < 3 && pool.Count > 0)
            {
                int index = random.Next(pool.Count);
                result.Add(pool[index]);
                pool.RemoveAt(index);
            }
            return result.ToArray();
        }
    }
}