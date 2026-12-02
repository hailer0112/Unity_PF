using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace Storybook
{
    [DisallowMultipleComponent]
    public sealed class PalaceExecutionerHud : MonoBehaviour
    {
        [SerializeField] RectTransform panel;
        [SerializeField] Image fill;
        [SerializeField] Text bossNameLabel, healthLabel;
        [SerializeField, Min(0f)] float fillDuration = .2f;

        MonsterHealth boss;
        PalaceDungeon dungeon;
        PalaceDungeonRoom room;
        Font nameFont;
        float fromFill, targetFill, fillStartedAt;

        internal void Bind(MonsterHealth health)
        {
            boss = health;
            room = boss.GetComponentInParent<PalaceDungeonRoom>();
            dungeon = boss.GetComponentInParent<PalaceDungeon>();
            nameFont = Font.CreateDynamicFontFromOSFont(
                new[] { "Malgun Gothic", "Noto Sans CJK KR", "Apple SD Gothic Neo" }, bossNameLabel.fontSize);
            if (nameFont != null) bossNameLabel.font = nameFont;
            bossNameLabel.text = "용궁의 처형관";
            boss.Damaged += SyncHealth;
            boss.Died += SyncHealth;
            SyncHealth();
            fill.fillAmount = fromFill = targetFill;
            RefreshVisibility();
        }

        void Update()
        {
            if (boss == null) return;
            RefreshVisibility();
            if (!panel.gameObject.activeSelf) return;
            float elapsed = Time.unscaledTime - fillStartedAt;
            float progress = fillDuration > 0f ? Mathf.Clamp01(elapsed / fillDuration) : 1f;
            fill.fillAmount = Mathf.SmoothStep(fromFill, targetFill, progress);
        }

        void RefreshVisibility()
        {
            bool visible = room == null || (dungeon != null && dungeon.Current == room);
            if (panel.gameObject.activeSelf != visible) panel.gameObject.SetActive(visible);
            if (!visible) return;

            // Same narrow-viewport clearance as the Dragon King HUD.
            float leftMargin = ((RectTransform)transform).rect.width * panel.anchorMin.x;
            Vector2 offset = new Vector2(0f, leftMargin >= 260f ? -14f : -56f);
            if (panel.anchoredPosition != offset) panel.anchoredPosition = offset;
        }

        void SyncHealth()
        {
            float max = Mathf.Max(1f, boss.MaxHP);
            float hp = Mathf.Clamp(boss.CurrentHP, 0f, max);
            healthLabel.text = Mathf.CeilToInt(hp).ToString("N0", CultureInfo.InvariantCulture) + " / " +
                               Mathf.CeilToInt(max).ToString("N0", CultureInfo.InvariantCulture);
            fromFill = fill.fillAmount;
            targetFill = hp / max;
            fillStartedAt = Time.unscaledTime;
        }

        void OnDestroy()
        {
            if (boss != null)
            {
                boss.Damaged -= SyncHealth;
                boss.Died -= SyncHealth;
            }
            if (nameFont != null) Destroy(nameFont);
        }
    }
}