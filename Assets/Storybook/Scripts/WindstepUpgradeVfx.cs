using System;
using UnityEngine;

namespace Storybook
{
    internal sealed class WindstepUpgradeVfx : MonoBehaviour
    {
        const int PressureFramesPerDirection = 6;
        const float AuraFrameTime = .10f;
        const float PressureFrameTime = .055f;
        static Sprite[] auraFrames, pressureFrames;

        SpriteRenderer display, playerBody;
        Sprite[] frames;
        Camera view;
        int startFrame, frameCount;
        float frameTime, elapsed;
        bool loop;

        internal static WindstepUpgradeVfx ShowBlessing(Transform player, SpriteRenderer body)
        {
            auraFrames ??= Load("청록빛_회오리_바람_오라_스프라이트_시트");
            if (auraFrames.Length != 8) return null;

            var aura = Create("Wind Blessing Aura", body, auraFrames, 0, 8, AuraFrameTime, 1.9f);
            aura.loop = true;
            aura.transform.SetParent(player, true);
            aura.transform.position = player.position + Vector3.up * .48f;
            aura.display.color = new Color(1f, 1f, 1f, .72f);
            return aura;
        }

        // Wind Pressure damages every enemy in the radius, so the burst plays all four
        // directional rows around the player plus a ground ring that grows to the hit radius.
        internal static WindstepUpgradeVfx ShowPressure(Vector3 center, float radius, SpriteRenderer body)
        {
            pressureFrames ??= Load("픽셀_아트_바람_폭발_스프라이트_시트");

            var root = new GameObject("Wind Pressure Burst", typeof(WindstepUpgradeVfx));
            root.transform.position = center;
            var burst = root.GetComponent<WindstepUpgradeVfx>();
            burst.frameCount = PressureFramesPerDirection;
            burst.frameTime = PressureFrameTime;
            burst.ringRadius = radius;
            burst.ring = CreateRing(root.transform, body);
            burst.UpdateRing(0f);

            if (pressureFrames.Length == 24)
            {
                var camera = Camera.main;
                Vector3 screenRight = camera != null ? Vector3.ProjectOnPlane(camera.transform.right, Vector3.up) : Vector3.zero;
                Vector3 screenUp = camera != null ? Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up) : Vector3.zero;
                screenRight = screenRight.sqrMagnitude > .0001f ? screenRight.normalized : Vector3.right;
                screenUp = screenUp.sqrMagnitude > .0001f ? screenUp.normalized : Vector3.forward;
                // Sheet rows: 0 down, 1 up, 2 left, 3 right (screen space).
                Vector3[] directions = { -screenUp, screenUp, -screenRight, screenRight };
                for (int row = 0; row < directions.Length; row++)
                {
                    var wave = Create("Wind Pressure Wave", body, pressureFrames,
                        row * PressureFramesPerDirection, PressureFramesPerDirection, PressureFrameTime, radius * 1.15f);
                    wave.transform.SetParent(root.transform, false);
                    wave.transform.position = center + directions[row] * (radius * .55f) + Vector3.up * .28f;
                }
            }
            return burst;
        }

        const int RingSegments = 48;
        LineRenderer ring;
        float ringRadius;

        static LineRenderer CreateRing(Transform parent, SpriteRenderer body)
        {
            var line = new GameObject("Wind Pressure Ring", typeof(LineRenderer)).GetComponent<LineRenderer>();
            line.transform.SetParent(parent, false);
            line.useWorldSpace = false;
            line.loop = true;
            line.positionCount = RingSegments;
            line.sharedMaterial = body.sharedMaterial;
            line.sortingLayerID = body.sortingLayerID;
            line.sortingOrder = body.sortingOrder - 2;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        void UpdateRing(float progress)
        {
            if (ring == null) return;
            float radius = Mathf.Lerp(.35f, ringRadius, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(progress * 1.4f)));
            for (int i = 0; i < RingSegments; i++)
            {
                float angle = i * (Mathf.PI * 2f / RingSegments);
                ring.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius, .03f, Mathf.Sin(angle) * radius));
            }
            ring.startWidth = ring.endWidth = Mathf.Lerp(.07f, .025f, progress);
            ring.startColor = ring.endColor = new Color(.55f, 1f, .95f, .9f * (1f - progress));
        }

        static Sprite[] Load(string sheet)
        {
            Sprite[] sprites = Resources.LoadAll<Sprite>("WindstepVfx/" + sheet);
            Array.Sort(sprites, (a, b) => string.CompareOrdinal(a.name, b.name));
            return sprites;
        }

        static WindstepUpgradeVfx Create(string name, SpriteRenderer body, Sprite[] frames,
            int start, int count, float secondsPerFrame, float width)
        {
            var effect = new GameObject(name, typeof(SpriteRenderer), typeof(WindstepUpgradeVfx));
            var vfx = effect.GetComponent<WindstepUpgradeVfx>();
            vfx.display = effect.GetComponent<SpriteRenderer>();
            vfx.playerBody = body;
            vfx.frames = frames;
            vfx.startFrame = start;
            vfx.frameCount = count;
            vfx.frameTime = secondsPerFrame;
            vfx.display.sprite = frames[start];
            vfx.display.sortingLayerID = body.sortingLayerID;
            vfx.display.sortingOrder = body.sortingOrder - 1;
            vfx.view = Camera.main;
            effect.transform.rotation = vfx.view != null ? vfx.view.transform.rotation : body.transform.rotation;
            effect.transform.localScale = Vector3.one * (width / vfx.display.sprite.bounds.size.x);
            return vfx;
        }

        void LateUpdate()
        {
            elapsed += Time.deltaTime;
            if (display == null)
            {
                // Burst root: owns the ring; the directional waves remove themselves.
                float life = frameCount * frameTime;
                if (elapsed >= life)
                {
                    Destroy(gameObject);
                    return;
                }
                UpdateRing(elapsed / life);
                return;
            }
            int frame = Mathf.FloorToInt(elapsed / frameTime);
            if (!loop && frame >= frameCount)
            {
                Destroy(gameObject);
                return;
            }

            display.sprite = frames[startFrame + frame % frameCount];
            if (view != null) transform.rotation = view.transform.rotation;
            if (loop && playerBody != null) display.sortingOrder = playerBody.sortingOrder - 1;
        }
    }
}