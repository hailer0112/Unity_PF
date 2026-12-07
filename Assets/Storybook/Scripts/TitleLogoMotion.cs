using UnityEngine;
using UnityEngine.UI;

namespace Storybook
{
    // Fades the title logo in, then lets it drift and breathe slightly. Unscaled time, purely visual.
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Image))]
    public sealed class TitleLogoMotion : MonoBehaviour
    {
        [SerializeField, Min(0f)] float fadeInDuration = .7f;
        [SerializeField, Range(0f, 12f)] float floatAmplitude = 3f;
        [SerializeField, Min(1f)] float floatPeriod = 6.4f;
        [SerializeField, Range(0f, .2f)] float dimAmount = .07f;
        [SerializeField, Min(1f)] float breathePeriod = 5.2f;

        Image image;
        RectTransform rect;
        Vector2 restPosition;
        double startedAt;

        void Awake()
        {
            image = GetComponent<Image>();
            image.raycastTarget = false;
            rect = (RectTransform)transform;
            restPosition = rect.anchoredPosition;
        }

        void OnEnable()
        {
            startedAt = Time.unscaledTimeAsDouble;
            Update();
        }

        void Update()
        {
            float elapsed = (float)(Time.unscaledTimeAsDouble - startedAt);
            float appear = fadeInDuration > 0f ? Mathf.SmoothStep(0f, 1f, elapsed / fadeInDuration) : 1f;
            float wave = Mathf.Sin(2f * Mathf.PI * elapsed / floatPeriod);
            // Round to whole canvas units so the pixel art does not shimmer between samples.
            rect.anchoredPosition = restPosition + new Vector2(0f, Mathf.Round(floatAmplitude * wave) + (1f - appear) * 10f);

            float brightness = 1f - dimAmount * (.5f + .5f * Mathf.Sin(2f * Mathf.PI * elapsed / breathePeriod));
            image.color = new Color(brightness, brightness, brightness, appear);
        }
    }
}
