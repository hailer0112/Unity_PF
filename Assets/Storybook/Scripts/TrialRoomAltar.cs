using System;
using UnityEngine;

namespace Storybook
{
    public sealed class TrialRoomAltar : MonoBehaviour
    {
        [SerializeField, Min(.1f)] float interactionRange = 1.35f;

        [SerializeField] Sprite rewardCrystal;
        [SerializeField] GameObject crystalBreakEffect;
        [SerializeField] AudioClip crystalBreakSound;

        public event Action<HongGildong> Interacted;

        internal TrialRewardCrystal CreateRewardCrystal(Transform anchor)
        {
            if (rewardCrystal == null) return null;
            var crystal = new GameObject("Corruption Crystal");
            crystal.transform.SetParent(anchor, false);
            crystal.transform.SetLocalPositionAndRotation(Vector3.up * 1.15f, Quaternion.Euler(45f, 0f, 0f));
            var reward = crystal.AddComponent<TrialRewardCrystal>();
            var altarArt = GetComponentInChildren<SpriteRenderer>(true);
            reward.Initialize(rewardCrystal, altarArt.sharedMaterial, interactionRange, crystalBreakEffect, crystalBreakSound);
            return reward;
        }

        internal bool InRange(Vector3 position)
        {
            Vector3 offset = position - transform.position;
            offset.y = 0f;
            return isActiveAndEnabled && offset.sqrMagnitude <= interactionRange * interactionRange;
        }

        internal bool TryInteract(HongGildong player)
        {
            if (!InRange(player.transform.position)) return false;
            GameAudio.Play(Sfx.AltarStart);
            Interacted?.Invoke(player);
            return true;
        }
    }
}
