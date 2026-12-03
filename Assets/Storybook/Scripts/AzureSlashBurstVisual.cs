using UnityEngine;

namespace Storybook
{
    internal sealed class AzureSlashBurstVisual : MonoBehaviour
    {
        [SerializeField] Sprite[] frames;
        [SerializeField, Min(1f)] float paintedRadius = 41f;
        const float Duration = .5f;
        const int RayCount = 10;
        readonly LineRenderer[] rays = new LineRenderer[RayCount];
        readonly Vector3[] directions = new Vector3[RayCount];
        SpriteRenderer core;
        float radius, elapsed;

        internal void Play(Vector3 contact, float damageRadius)
        {
            radius = damageRadius;
            transform.position = contact;
            var art = new GameObject("Explosion", typeof(SpriteRenderer));
            art.transform.SetParent(transform, false);
            art.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            core = art.GetComponent<SpriteRenderer>();
            core.sortingOrder = 5;

            float startAngle = Random.Range(0f, Mathf.PI * 2f);
            for (int i = 0; i < RayCount; i++)
            {
                float angle = startAngle + i * Mathf.PI * 2f / RayCount;
                directions[i] = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                var spark = new GameObject("Radial spark", typeof(LineRenderer));
                spark.transform.SetParent(transform, false);
                var ray = rays[i] = spark.GetComponent<LineRenderer>();
                ray.useWorldSpace = false;
                ray.sharedMaterial = core.sharedMaterial;
                ray.sortingOrder = 6;
                ray.positionCount = 2;
                ray.startWidth = radius * .01f;
                ray.endWidth = radius * .035f;
            }
            Draw(0f);
        }

        void Update()
        {
            if (core == null) return;
            elapsed += Time.deltaTime;
            if (elapsed >= Duration)
            {
                Destroy(gameObject);
                return;
            }
            Draw(elapsed / Duration);
        }

        void Draw(float progress)
        {
            if (frames.Length > 0)
            {
                core.sprite = frames[Mathf.Min((int)(progress * frames.Length), frames.Length - 1)];
                core.transform.localScale = Vector3.one * (radius * core.sprite.pixelsPerUnit / paintedRadius);
                core.color = new Color(1f, 1f, 1f, 1f - Mathf.SmoothStep(0f, 1f, (progress - .65f) / .35f));
            }
            float travel = 1f - (1f - progress) * (1f - progress);
            for (int i = 0; i < RayCount; i++)
            {
                float reach = radius * (.68f + .06f * (i % 6));
                float tip = reach * Mathf.Lerp(.22f, 1f, travel);
                float tail = Mathf.Max(0f, tip - reach * Mathf.Lerp(.28f, .04f, progress));
                rays[i].SetPosition(0, directions[i] * tail);
                rays[i].SetPosition(1, directions[i] * tip);
                rays[i].startColor = new Color(.18f, .52f, 1f, (1f - progress) * .35f);
                rays[i].endColor = new Color(.86f, .97f, 1f, 1f - progress);
            }
        }
    }
}