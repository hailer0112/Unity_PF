using UnityEngine;

namespace Storybook
{
    internal readonly struct TreasureRewardDrop
    {
        internal readonly Vector3 Origin;
        internal readonly float Duration, EffectScale;
        internal readonly AudioClip CollectionSound;

        internal TreasureRewardDrop(Vector3 origin, float duration, float effectScale, AudioClip collectionSound)
        {
            Origin = origin;
            Duration = duration;
            EffectScale = effectScale;
            CollectionSound = collectionSound;
        }
    }

    public sealed class PalaceRewardPickup : MonoBehaviour
    {
        PalaceChestLoot loot;
        Sprite runtimeSprite;
        PalacePickupVisual effects;
        ParticleSystem pickupSparks;
        TreasureRewardDrop? treasureDrop;
        float collectableAt;
        bool collected;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        bool rejectOwnedRelic;
        internal void PreventDuplicateRelicForTesting() => rejectOwnedRelic = true;
#endif

        PalaceChestLoot TreasureFallback => new(PalaceChestReward.Fragments, loot.Amount);

        internal string Prompt(FairyTaleRelicInventory relics)
        {
            string blocked = BlockReason(relics);
            if (blocked == null) return loot.Prompt;
            return treasureDrop.HasValue ? TreasureFallback.Prompt : blocked;
        }

        string BlockReason(FairyTaleRelicInventory relics)
        {
            if (loot.Kind != PalaceChestReward.Relic) return null;
            if (treasureDrop.HasValue)
            {
                if (relics.Contains(loot.Relic.Id)) return "이미 보유 중인 유물입니다.";
                if (relics.IsFull) return "더 이상 유물을 보유할 수 없습니다.";
            }
            if (relics.IsFull) return FairyTaleRelicInventory.FullPrompt;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (rejectOwnedRelic && relics.Contains(loot.Relic.Id)) return "이미 보유한 유물입니다.";
#endif
            return null;
        }

        internal static PalaceRewardPickup Spawn(Transform parent, Vector3 position, Quaternion rotation,
            PalaceChestLoot loot, Sprite sprite, Texture2D glow, ParticleSystem pickupSparks, bool ownsSprite,
            TreasureRewardDrop? treasureDrop = null)
        {
            var root = new GameObject("Chest reward pickup");
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(position, rotation);

            var icon = new GameObject("Reward sprite").AddComponent<SpriteRenderer>();
            icon.transform.SetParent(root.transform, false);
            icon.sprite = sprite;
            float size = Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y);
            icon.transform.localScale = Vector3.one * (.35f / size);
            icon.sortingOrder = 2;

            var pickup = root.AddComponent<PalaceRewardPickup>();
            pickup.loot = loot;
            pickup.pickupSparks = pickupSparks;
            pickup.treasureDrop = treasureDrop;
            pickup.collectableAt = Time.time + (treasureDrop?.Duration ?? 0f);
            if (ownsSprite) pickup.runtimeSprite = sprite;
            pickup.effects = PalacePickupVisual.Create(root.transform, icon.transform, glow, loot.Kind, treasureDrop);
            return pickup;
        }

        internal bool CanCollect(Vector3 playerPosition)
            => !collected && Time.time >= collectableAt && IsNear(playerPosition, transform.position, .8f);

        internal bool TryCollect(Vector3 playerPosition, PlayerHealth health, HongGildong player,
            PalaceChestRewards rewards, out string result)
        {
            result = null;
            if (!CanCollect(playerPosition)) return false;
            string blocked = BlockReason(health.Relics);
            if (blocked != null && !treasureDrop.HasValue)
            {
                return false;
            }
            collected = true;
            bool granted = false;
            try
            {
                if (blocked != null)
                    granted = rewards.TryGrantLoot(TreasureFallback, health, player, out result);
                else if (treasureDrop.HasValue && loot.Kind == PalaceChestReward.Relic)
                {
                    granted = health.Relics.TryAcquire(loot.Relic);
                    if (granted) result = $"동화 유물 획득: {loot.Relic.DisplayName}";
                }
                else granted = rewards.TryGrantLoot(loot, health, player, out result);
            }
            finally
            {
                if (!granted) collected = false;
            }
            if (!granted) return false;

            effects.PlayCollection(pickupSparks);
            if (treasureDrop?.CollectionSound is AudioClip sound)
                AudioSource.PlayClipAtPoint(sound, transform.position, .65f);
            else if (blocked == null)
            {
                // Fragments already sound from AwardStoryFragments.
                if (loot.Kind == PalaceChestReward.Health) GameAudio.Play(Sfx.HpPickup);
                else if (loot.Kind == PalaceChestReward.Mana) GameAudio.Play(Sfx.MpPickup);
                else if (loot.Kind == PalaceChestReward.Relic) GameAudio.Play(Sfx.RelicPickup);
            }
            Destroy(gameObject);
            return true;
        }

        internal static bool IsNear(Vector3 playerPosition, Vector3 position, float range)
        {
            Vector3 offset = playerPosition - position;
            offset.y = 0f;
            return offset.sqrMagnitude <= range * range;
        }

        void OnDestroy()
        {
            if (runtimeSprite != null) Destroy(runtimeSprite);
        }
    }
}
