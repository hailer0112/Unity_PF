using UnityEngine;

namespace Storybook
{
    [RequireComponent(typeof(SpriteRenderer))]
    internal sealed class CloneAfterimageBurstVisual : MonoBehaviour
    {
        const float Duration = .42f;
        [SerializeField] Sprite[] frames;
        [SerializeField, Min(1f)] float paintedHalfWidth = 32f;

        SpriteRenderer display;
        Vector3 ground;
        float radius, elapsed;

        internal void Play(Vector3 center, float damageRadius)
        {
            if (frames == null || frames.Length == 0)
            {
                Destroy(gameObject);
                return;
            }

            ground = center - Vector3.up * .37f;
            radius = damageRadius;
            Camera view = Camera.main;
            if (view != null) transform.rotation = view.transform.rotation;
            display = GetComponent<SpriteRenderer>();
            display.sortingOrder = 5;
            ShowFrame(0);
        }

        void Update()
        {
            if (display == null) return;
            elapsed += Time.deltaTime;
            if (elapsed >= Duration)
            {
                Destroy(gameObject);
                return;
            }

            ShowFrame(Mathf.Min((int)(elapsed / Duration * frames.Length), frames.Length - 1));
        }

        void ShowFrame(int index)
        {
            Sprite frame = frames[index];
            display.sprite = frame;
            if (frame == null) return;
            float unitsPerPixel = radius / paintedHalfWidth;
            transform.localScale = Vector3.one * (unitsPerPixel * frame.pixelsPerUnit);
            transform.position = ground + transform.up * (frame.pivot.y * unitsPerPixel);
        }
    }
}