#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Storybook
{
    internal sealed partial class PalaceDeveloperMenu
    {
        RectTransform skillUpgradePanel;
        readonly List<(TrialSkillUpgrade upgrade, Outline border)> upgradeBorders = new();

        void OpenSkillUpgrades()
        {
            if (skillUpgradePanel == null) BuildSkillUpgrades();
            mainPanel.gameObject.SetActive(false);
            skillUpgradePanel.gameObject.SetActive(true);
            RefreshSkillUpgrades();
        }

        void CloseSkillUpgrades()
        {
            if (skillUpgradePanel == null || !skillUpgradePanel.gameObject.activeSelf) return;
            skillUpgradePanel.gameObject.SetActive(false);
            mainPanel.gameObject.SetActive(true);
        }

        void BuildSkillUpgrades()
        {
            skillUpgradePanel = Rectangle(mainPanel.parent, "Skill upgrade panel", 0, 0, 760, 683);
            skillUpgradePanel.anchorMin = skillUpgradePanel.anchorMax = skillUpgradePanel.pivot = new Vector2(.5f, .5f);
            skillUpgradePanel.anchoredPosition = Vector2.zero;
            Paint(skillUpgradePanel, new Color(.075f, .105f, .15f));
            Paint(Rectangle(skillUpgradePanel, "Top accent", 0, 0, 760, 3), Accent);
            Label(skillUpgradePanel, "스킬 강화", 24, 15, 400, 34, 25, Ink);
            AddButton(skillUpgradePanel, "닫기", 630, 16, 106, CloseSkillUpgrades);

            for (int row = 0; row < 3; row++)
            {
                var skill = (HudSkill)row;
                float y = 83 + row * 122;
                bool first = true;
                int column = 0;
                foreach (var upgrade in TrialSkillUpgrade.TestCatalog)
                {
                    if (upgrade.Skill != skill) continue;
                    if (first)
                    {
                        Label(skillUpgradePanel, upgrade.SkillLabel, 24, y, 420, 28, 18, Accent);
                        first = false;
                    }

                    string caption = upgrade.IsImplemented ? upgrade.Name : upgrade.Name + " · 미구현";
                    var button = AddButton(skillUpgradePanel, caption, 24 + column++ * 176, y + 34, 166, () =>
                    {
                        health.SetSkillUpgradeForTesting(skill, upgrade);
                        RefreshSkillUpgrades();
                    });
                    button.interactable = upgrade.IsImplemented;
                    var border = button.gameObject.AddComponent<Outline>();
                    border.effectColor = Accent;
                    border.effectDistance = new Vector2(2f, 2f);
                    border.useGraphicAlpha = false;
                    upgradeBorders.Add((upgrade, border));
                }

                AddButton(skillUpgradePanel, "초기화", 560, y + 34, 176, () =>
                {
                    health.SetSkillUpgradeForTesting(skill, null);
                    RefreshSkillUpgrades();
                });
            }

            AddButton(skillUpgradePanel, "전체 강화 초기화", 24, 470, 190, () =>
            {
                for (int i = 0; i < 3; i++) health.SetSkillUpgradeForTesting((HudSkill)i, null);
                RefreshSkillUpgrades();
            });
        }

        void RefreshSkillUpgrades()
        {
            foreach (var (upgrade, border) in upgradeBorders)
                border.enabled = health.SkillUpgradeFor(upgrade.Skill) == upgrade;
        }
    }
}
#endif