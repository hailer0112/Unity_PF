using System;
using UnityEngine;

namespace Storybook
{
    public sealed class TrialRoomAltar : MonoBehaviour
    {
        [SerializeField, Min(.1f)] float interactionRange = 1.35f;

        public event Action<HongGildong> Interacted;

        internal bool InRange(Vector3 position)
        {
            Vector3 offset = position - transform.position;
            offset.y = 0f;
            return isActiveAndEnabled && offset.sqrMagnitude <= interactionRange * interactionRange;
        }

        internal bool TryInteract(HongGildong player)
        {
            if (!InRange(player.transform.position)) return false;
            Interacted?.Invoke(player);
            return true;
        }
    }
}
