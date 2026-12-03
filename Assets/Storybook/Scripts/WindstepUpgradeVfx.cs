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

        internal static WindstepUpgradeVfx ShowPressure(Vector3 center, Vector3 facing, float radius, SpriteRenderer body)
        {
            pressureFrames ??= Load("픽셀_아트_바람_폭발_스프라이트_시트");
            if (pressureFrames.Length != 24) return null;

            var camera = Camera.main;
            Vector3 right = camera != null ? camera.transform.right : Vector3.right;
            Vector3 up = camera != null ? camera.transform.up : Vector3.forward;
            float x = Vector3.Dot(facing, right);
            float y = Vector3.Dot(facing, up);
            int row = Mathf.Abs(x) > Mathf.Abs(y) ? (x < 0f ? 2 : 3) : (y < 0f ? 0 : 1);
            var wave = Create("Wind Pressure Wave", body, pressureFrames,
                row * PressureFramesPerDirection, PressureFramesPerDirection, PressureFrameTime, radius * 2f);
            wave.transform.position = center + Vector3.up * .28f;
            return wave;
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