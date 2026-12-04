using UnityEngine;
using UnityEngine.UI;
namespace Storybook
{
    [DefaultExecutionOrder(100)]
    public sealed class EnemyHealthBar : MonoBehaviour
    {
        [SerializeField] MonsterHealth health;
        [SerializeField] Camera viewCamera;
        [SerializeField] SpriteRenderer body;
        [SerializeField] Canvas barCanvas;
        [SerializeField] RectTransform fill;
        [SerializeField] Vector2 size = new Vector2(.65f,.07f);
        [SerializeField, Min(0)] float headGap = .12f;
        [SerializeField, Min(0)] float heightOverride;
        [SerializeField, Min(0)] float visibleSeconds = 3f;
        float displayHeight, hideAt;
        MonsterCombatAI attackOwner;
        Canvas chargeCanvas;
        RectTransform chargeFill;
        bool requestedVisible;
        public bool IsVisible => barCanvas != null && barCanvas.enabled;
        public float DisplayedRatio => fill != null ? fill.anchorMax.x : 0;
        void Awake()
        {
            if (health == null) health = GetComponentInParent<MonsterHealth>();
            if (body == null && health != null) body = health.GetComponentInChildren<SpriteRenderer>();
            if (viewCamera == null)
            {
                var follow = FindFirstObjectByType<ClearingCamera>();
                viewCamera = follow != null ? follow.GetComponent<Camera>() : Camera.main;
            }
            attackOwner = health != null ? health.GetComponent<MonsterCombatAI>() : null;
            if (attackOwner is not (CrabSoldierAI or FishArcherAI or TurtleGuardAI)) attackOwner = null;
            // Sample the initial upright image, never the shaking hit/death transform.
            displayHeight = body != null && body.sprite != null
                ? body.sprite.bounds.size.y * body.transform.lossyScale.y : 1f;
            barCanvas.enabled = false;
        }
        void OnEnable()
        {
            requestedVisible = false;
            barCanvas.enabled = false;
            if (health != null) { health.Damaged += OnDamaged; health.Died += Hide; }
        }
        void OnDisable()
        {
            if (health != null) { health.Damaged -= OnDamaged; health.Died -= Hide; }
            Hide();
            if (chargeCanvas != null) chargeCanvas.enabled = false;
        }
        void OnDamaged()
        {
            if (health == null || health.IsDead) { Hide(); return; }
            requestedVisible = true;
            hideAt = Time.time + visibleSeconds;
            RefreshFill();
            PositionBar();
        }
        void Hide() { requestedVisible = false; if (barCanvas != null) barCanvas.enabled = false; }
        void RefreshFill()
        {
            float ratio = health.MaxHP > 0 ? Mathf.Clamp01(health.CurrentHP / health.MaxHP) : 0;
            fill.anchorMax = new Vector2(ratio,1);
        }
        internal Vector3 PositionAboveHead(Vector3 up)
            => health.transform.position + up * ((heightOverride > 0 ? heightOverride : displayHeight) + headGap);

        void PositionBar()
        {
            if (viewCamera == null || health == null) { barCanvas.enabled = false; return; }
            var rect = (RectTransform)barCanvas.transform;
            rect.position = PositionAboveHead(viewCamera.transform.up);
            rect.rotation = viewCamera.transform.rotation;
            rect.localScale = Vector3.one * .01f;
            rect.sizeDelta = new Vector2(Mathf.Max(.1f,size.x),Mathf.Max(.02f,size.y)) * 100f;
            barCanvas.enabled = requestedVisible && Vector3.Dot(rect.position-viewCamera.transform.position,viewCamera.transform.forward)>0;
        }
        void UpdateChargeGauge()
        {
            if (viewCamera == null || health == null || health.IsDead || attackOwner == null ||
                !attackOwner.TryGetWindupProgress(out float progress))
            {
                if (chargeCanvas != null) chargeCanvas.enabled = false;
                return;
            }

            if (chargeCanvas == null)
            {
                var root = new GameObject("Attack charge gauge", typeof(RectTransform), typeof(Canvas));
                root.transform.SetParent(health.transform, false);
                chargeCanvas = root.GetComponent<Canvas>();
                chargeCanvas.renderMode = RenderMode.WorldSpace;
                var rect = (RectTransform)root.transform;
                rect.localScale = Vector3.one * .01f;
                rect.sizeDelta = new Vector2(48f, 4f);
                AddGaugeImage("Background", root.transform, new Color(.12f, .03f, .04f, .92f));
                chargeFill = AddGaugeImage("Progress", root.transform, new Color(.95f, .20f, .16f));
            }

            chargeFill.anchorMax = new Vector2(progress, 1f);
            var cameraTransform = viewCamera.transform;
            chargeCanvas.transform.SetPositionAndRotation(
                PositionAboveHead(cameraTransform.up) + cameraTransform.up * .11f, cameraTransform.rotation);
            chargeCanvas.enabled = true;
        }

        static RectTransform AddGaugeImage(string name, Transform parent, Color color)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent, false);
            image.color = color;
            image.raycastTarget = false;
            var rect = image.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        void LateUpdate()
        {
            UpdateChargeGauge();
            if (health == null || health.IsDead || !health.isActiveAndEnabled || Time.time >= hideAt) { Hide(); return; }
            if (!requestedVisible) return;
            RefreshFill();PositionBar();
        }
    }
}
