using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Storybook
{
    [DisallowMultipleComponent]
    public sealed class TreasureChestController : MonoBehaviour
    {
        [SerializeField] SpriteRenderer artwork;
        [SerializeField] Sprite closedSprite, openSprite, openedSprite;
        [SerializeField, Min(.1f)] float interactionRange = 1.05f;
        [SerializeField, Min(.01f)] float revealDuration = .22f;
        [SerializeField, Tooltip("Preferred horizontal landing offset in chest space.")]
        Vector3 dropOffset = new(0f, 0f, -.95f);
        [SerializeField, Min(.01f)] float dropDuration = .4f;
        [SerializeField, Min(1)] int substituteFragments = 150;
        [SerializeField, Min(.01f)] float effectScale = 1f;
        [SerializeField] AudioClip collectionSound;

        enum State { Closed, Opening, AwaitingPickup, Looted }
        State state;
        PalaceChestLoot loot;
        PalaceRewardPickup pickup;
        PalaceRewardChest pickupFactory;
        Vector3 landing;
        float revealEndsAt;
        Coroutine opening;
        internal bool Looted => state == State.Looted;
        internal event System.Action LootCollected;

        void Awake() => artwork.sprite = closedSprite;

        internal bool CanOpen(Vector3 position) => isActiveAndEnabled && state == State.Closed &&
            PalaceRewardPickup.IsNear(position, transform.position, interactionRange);

        internal PalaceRewardPickup PickupInRange(Vector3 position) =>
            state == State.AwaitingPickup && pickup != null && pickup.CanCollect(position) ? pickup : null;

        internal bool TryOpen(Vector3 position, PalaceDungeonRoom room, PalaceRewardChest factory,
            FairyTaleRelicInventory inventory, IEnumerable<FairyTaleRelic> catalog, System.Random random, out string result)
        {
            result = null;
            if (!CanOpen(position) || factory == null) return false;
            if (!room.TryTreasureDropPosition(transform, dropOffset, out landing))
            {
                result = "보상을 놓을 수 있는 공간이 없습니다.";
                return true;
            }

            var relic = inventory.SelectRandom(catalog, random);
            loot = relic != null ? new(PalaceChestReward.Relic, relic: relic) :
                new(PalaceChestReward.Fragments, Mathf.Max(1, substituteFragments));
            pickupFactory = factory;
            state = State.Opening;
            artwork.sprite = openSprite;
            revealEndsAt = Time.time + Mathf.Max(.01f, revealDuration);
            opening = StartCoroutine(FinishOpening());
            return true;
        }

        internal bool TryCollect(Vector3 position, PlayerHealth health, HongGildong player,
            PalaceChestRewards rewards, out string result)
        {
            result = null;
            var reward = PickupInRange(position);
            if (reward == null) return false;
            if (reward.TryCollect(position, health, player, rewards, out result))
            {
                state = State.Looted;
                LootCollected?.Invoke();
            }
            return true;
        }

        IEnumerator FinishOpening()
        {
            float remaining = revealEndsAt - Time.time;
            if (remaining > 0f) yield return new WaitForSeconds(remaining);
            else yield return null;
            opening = null;
            artwork.sprite = openedSprite;
            Vector3 origin = transform.TransformPoint(new Vector3(0f, .43f, -.08f));
            var motion = new TreasureRewardDrop(origin, Mathf.Max(.01f, dropDuration),
                Mathf.Max(.01f, effectScale), collectionSound);
            pickup = pickupFactory.SpawnReward(transform, landing, loot, motion);
            state = State.AwaitingPickup;
            PalacePickupVisual.PlaySparkBurst(pickupFactory.PickupSparks, origin, transform,
                PalacePickupVisual.Tint(PalaceChestReward.Relic), motion.EffectScale);
        }

        void OnEnable()
        {
            if (state == State.Opening) opening = StartCoroutine(FinishOpening());
        }

        void OnDisable()
        {
            if (opening != null) StopCoroutine(opening);
            opening = null;
        }
    }
}
