using System.Collections.Generic;
using UnityEngine;

namespace Storybook
{
    // Brief red tint on the Dragon King's body art whenever it takes damage. The boss is fixed in
    // place, so there is no hit pose or knockback. Glow, ember and eye sprites are animated by
    // DragonKingPhase and are left alone.
    [RequireComponent(typeof(MonsterHealth))]
    public sealed class DragonKingHitFlash : MonoBehaviour
    {
        const float Duration = .16f;
        static readonly Color FlashTint = new(1f, .48f, .48f);

        MonsterHealth health;
        readonly List<SpriteRenderer> body = new();
        readonly List<Color> rest = new();
        float elapsed = Duration;

        void Awake()
        {
            health = GetComponent<MonsterHealth>();
            Transform plane = transform.Find("Visual Plane");
            if (plane == null) return;
            foreach (SpriteRenderer sprite in plane.GetComponentsInChildren<SpriteRenderer>(true))
            {
                string label = sprite.name;
                if (!label.Contains("artwork") && !label.Contains("armor")) continue;
                body.Add(sprite);
                rest.Add(sprite.color);
            }
        }

        void OnEnable() { health.Damaged += Hit; health.Died += Restore; }

        void OnDisable()
        {
            health.Damaged -= Hit;
            health.Died -= Restore;
            Restore();
        }

        void Hit()
        {
            if (!health.IsDead) elapsed = 0f;
        }

        void LateUpdate()
        {
            if (elapsed >= Duration) return;
            elapsed = Mathf.Min(Duration, elapsed + Time.deltaTime);
            float t = elapsed / Duration;
            for (int i = 0; i < body.Count; i++)
                if (body[i] != null) body[i].color = Color.Lerp(rest[i] * FlashTint, rest[i], t);
        }

        void Restore()
        {
            elapsed = Duration;
            for (int i = 0; i < body.Count; i++)
                if (body[i] != null) body[i].color = rest[i];
        }
    }
}
