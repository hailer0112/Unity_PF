using UnityEngine;

namespace Storybook
{
    internal sealed class AzureSlashStormVisual : MonoBehaviour
    {
        [SerializeField] Sprite[] windFrames;
        const float Duration = .34f;
        SpriteRenderer wind;
        LineRenderer ring;
        float radius, elapsed;

        internal void Play(Vector3 contact, float damageRadius)
        {
            radius = damageRadius;
            transform.position = contact;
            var art = new GameObject("Ground wind", typeof(SpriteRenderer));
            art.transform.SetParent(transform, false);
            art.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            wind = art.GetComponent<SpriteRenderer>();
            wind.sortingOrder = 5;

            var edge = new GameObject("Storm perimeter", typeof(LineRenderer));
            edge.transform.SetParent(transform, false);
            edge.transform.localRotation = art.transform.localRotation;
            ring = edge.GetComponent<LineRenderer>();
            ring.useWorldSpace = false;
            ring.alignment = LineAlignment.TransformZ;
            ring.loop = true;
            ring.positionCount = 64;
            ring.startWidth = ring.endWidth = .045f;
            ring.sharedMaterial = wind.sharedMaterial;
            ring.sortingOrder = 6;
            for (int i = 0; i < ring.positionCount; i++)
            {
                float angle = i * (2f * Mathf.PI / ring.positionCount);
                ring.SetPosition(i, new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * radius);
            }
            Draw(0f);
        }

        void Update()
        {
            elapsed += Time.deltaTime;
            if (elapsed >= Duration) { Destroy(gameObject); return; }
            Draw(elapsed / Duration);
        }

        void Draw(float progress)
        {
            float alpha = 1f - progress;
            ring.startColor = ring.endColor = new Color(.68f, .92f, 1f, alpha);
            if (windFrames == null || windFrames.Length == 0) return;
            wind.sprite = windFrames[Mathf.Min((int)(progress * windFrames.Length), windFrames.Length - 1)];
            if (wind.sprite == null) return;
            Vector3 size = wind.sprite.bounds.size;
            wind.transform.localScale = Vector3.one * (2f * radius / Mathf.Max(size.x, size.y));
            wind.color = new Color(.64f, .88f, 1f, alpha);
        }
    }
}