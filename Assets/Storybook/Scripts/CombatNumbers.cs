using System.Collections.Generic;
using BlackMassSoftware.FloatingTextEngine.Lite;
using BlackMassSoftware.FloatingTextEngine.Lite.Behaviors;
using TMPro;
using UnityEngine;

namespace Storybook
{
    internal enum CombatNumberKind { Basic, Skill, SkillPeriodic, Poison, Burn, PlayerHit, Heal }

    internal sealed class CombatNumbers : MonoBehaviour
    {
        const float Lifetime = .7f, PixelSize = .038f;
        const int GlyphWidth = 5, GlyphHeight = 7;
        const string Characters = "0123456789+.";
        static readonly string[] Pixels =
        {
            "111101101101111", "010110010010111", "111001111100111",
            "111001111001111", "101101111001001", "111100111001111",
            "111100111101111", "111001001001001", "111101111101111",
            "111101111001111", "000010111010000", "000000000000010"
        };

        static CombatNumbers instance;
        [SerializeField] FloatingTextEngine engine;
        readonly List<Entry> active = new();
        readonly Dictionary<GameObject, List<SpriteRenderer>> glyphsByObject = new();
        Sprite[] glyphs;
        Texture2D atlas;
        Camera view;
        int lane;

        struct Entry
        {
            internal GameObject Item;
            internal Vector3 Origin;
            internal Color Tint;
            internal float Size, Age;
        }

        internal static void Show(Component target, float delta, CombatNumberKind kind)
        {
            if (delta <= 0f || !float.IsFinite(delta)) return;
            if (instance == null)
            {
                var prefab = Resources.Load<CombatNumbers>("CombatNumbers");
                if (prefab == null) return;
                instance = Instantiate(prefab);
            }
            instance.Spawn(target, delta, kind);
        }

        internal static void Clear()
        {
            if (instance == null) return;
            foreach (var entry in instance.active)
                instance.engine.floatingTextPool.Release(entry.Item);
            instance.active.Clear();
            instance.lane = 0;
        }

        void Spawn(Component target, float amount, CombatNumberKind kind)
        {
            if (glyphs == null) CreateGlyphs();
            if (view == null) view = Camera.main;
            var collider = target.GetComponent<Collider>();
            if (collider == null) collider = target.GetComponentInChildren<Collider>();
            Vector3 origin = target.transform.position + Vector3.up * 1.6f;
            if (collider != null && collider.enabled)
                origin.y = collider.bounds.max.y + .23f;

            Vector3 right = view != null ? view.transform.right : Vector3.right;
            int slot = lane++ % 9;
            origin += right * ((slot % 3 - 1) * .34f) + Vector3.up * (slot / 3 * .15f);
            var item = engine.floatingTextPool.Get();
            if (!glyphsByObject.TryGetValue(item, out var renderers))
            {
                item.GetComponent<TextMeshPro>().renderer.enabled = false;
                item.GetComponent<FloatingBehaviorEngine>().enabled = false;
                renderers = new List<SpriteRenderer>();
                glyphsByObject.Add(item, renderers);
            }

            var (tint, size) = kind switch
            {
                CombatNumberKind.Skill => (new Color(.48f, .83f, 1f), 1.2f),
                CombatNumberKind.SkillPeriodic => (new Color(.48f, .83f, 1f), .8f),
                CombatNumberKind.Poison => ((Color)new Color32(0xC0, 0x84, 0xFC, 0xFF), .8f),
                CombatNumberKind.Burn => (new Color(1f, .54f, .20f), .8f),
                CombatNumberKind.PlayerHit => (new Color(1f, .29f, .29f), 1.2f),
                CombatNumberKind.Heal => (new Color(.66f, 1f, .44f), 1f),
                _ => (Color.white, 1f)
            };
            // Display only: round half away from zero; a real change below 0.5 still shows as 1.
            long shown = System.Math.Max(1L, (long)System.Math.Round((double)amount, System.MidpointRounding.AwayFromZero));
            string label = (kind == CombatNumberKind.Heal ? "+" : "") +
                shown.ToString(System.Globalization.CultureInfo.InvariantCulture);
            for (int i = 0; i < label.Length; i++)
            {
                int glyph = Characters.IndexOf(label[i]);
                if (i == renderers.Count)
                {
                    var digit = new GameObject("Digit", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
                    digit.transform.SetParent(item.transform, false);
                    digit.sortingOrder = 100;
                    renderers.Add(digit);
                }
                var renderer = renderers[i];
                renderer.sprite = glyphs[Mathf.Max(0, glyph)];
                renderer.transform.localPosition = Vector3.right * ((i - (label.Length - 1) * .5f) * 4f * PixelSize);
                renderer.enabled = true;
                renderer.color = tint;
            }
            for (int i = label.Length; i < renderers.Count; i++) renderers[i].enabled = false;
            item.transform.SetPositionAndRotation(origin, view != null ? view.transform.rotation : Quaternion.identity);
            item.transform.localScale = Vector3.one * (size * 1.12f);
            active.Add(new Entry { Item = item, Origin = origin, Tint = tint, Size = size });
        }

        void LateUpdate()
        {
            for (int i = active.Count - 1; i >= 0; i--)
            {
                var entry = active[i];
                entry.Age += Time.deltaTime;
                if (entry.Age >= Lifetime)
                {
                    engine.floatingTextPool.Release(entry.Item);
                    active.RemoveAt(i);
                    continue;
                }
                active[i] = entry;
                float progress = entry.Age / Lifetime;
                var item = entry.Item.transform;
                item.position = entry.Origin + Vector3.up * (.7f * progress);
                if (view != null) item.rotation = view.transform.rotation;
                item.localScale = Vector3.one * (entry.Size * (1f + .18f * Mathf.Sin(Mathf.PI *
                    Mathf.Clamp01((entry.Age + .03f) / .15f))));
                Color tint = entry.Tint;
                tint.a = 1f - Mathf.InverseLerp(.3f, 1f, progress);
                foreach (var digit in glyphsByObject[entry.Item])
                    if (digit.enabled) digit.color = tint;
            }
        }

        void CreateGlyphs()
        {
            atlas = new Texture2D(GlyphWidth * Characters.Length, GlyphHeight, TextureFormat.RGBA32, false)
            {
                name = "Combat pixel digits", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[atlas.width * atlas.height];
            glyphs = new Sprite[Characters.Length];
            for (int glyph = 0; glyph < Characters.Length; glyph++)
            {
                string mask = Pixels[glyph];
                int offset = glyph * GlyphWidth;
                for (int y = 0; y < 5; y++)
                    for (int x = 0; x < 3; x++)
                        if (mask[y * 3 + x] == '1')
                            for (int dy = -1; dy <= 1; dy++)
                                for (int dx = -1; dx <= 1; dx++)
                                    pixels[(5 - y + dy) * atlas.width + offset + 1 + x + dx] = Color.black;
                for (int y = 0; y < 5; y++)
                    for (int x = 0; x < 3; x++)
                        if (mask[y * 3 + x] == '1')
                            pixels[(5 - y) * atlas.width + offset + 1 + x] = Color.white;
            }
            atlas.SetPixels32(pixels);
            atlas.Apply(false, true);
            for (int i = 0; i < glyphs.Length; i++)
                glyphs[i] = Sprite.Create(atlas, new Rect(i * GlyphWidth, 0, GlyphWidth, GlyphHeight),
                    new Vector2(.5f, .5f), 1f / PixelSize, 0, SpriteMeshType.FullRect);
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
            if (glyphs != null)
                foreach (var glyph in glyphs) Destroy(glyph);
            if (atlas != null) Destroy(atlas);
        }
    }
}