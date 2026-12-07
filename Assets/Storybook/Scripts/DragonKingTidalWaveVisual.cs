using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Storybook
{
    [DisallowMultipleComponent]
    public sealed class DragonKingTidalWaveVisual : MonoBehaviour
    {
        [SerializeField, Tooltip("WaterWave sheet frames, top to bottom: rise, curl, crash, recede, fade, fade.")]
        Sprite[] crestFrames;
        [SerializeField] Material sprayMaterial;
        [SerializeField, Min(.1f), Tooltip("World width of one 64px wave cell.")]
        float crestCellSize = 1.5f;
        [SerializeField, Range(.2f, 1f), Tooltip("Spacing between wave sprites as a fraction of the cell size.")]
        float crestSpacing = .5f;
        [SerializeField] Color crestTint = Color.white;

        // Frames 1-3 (curl, crash, recede) loop while the crest travels; frame 0 opens the wave.
        static readonly int[] TravelFrames = { 1, 2, 3, 2 };
        const float FrameSeconds = .1f;
        // The wave art sits in the lower part of its cell; lift it so the base meets the floor.
        const float BaseLift = .36f;

        readonly List<SpriteRenderer> crests = new();
        ParticleSystem foam;
        float sprayCarry;
        int sprayIndex;
        float laneWidth = -1f;

        bool HasCrestArt => crestFrames != null && crestFrames.Length >= 4 &&
            System.Array.TrueForAll(crestFrames, frame => frame != null);

        void Awake()
        {
            var spray = new GameObject("Tidal wave foam");
            spray.transform.SetParent(transform, false);
            foam = spray.AddComponent<ParticleSystem>();
            foam.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = foam.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 128;
            main.gravityModifier = 1.35f;
            var emission = foam.emission;
            emission.enabled = false;
            var shape = foam.shape;
            shape.enabled = false;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(.75f, .35f), new GradientAlphaKey(0, 1) });
            var color = foam.colorOverLifetime;
            color.enabled = true;
            color.color = gradient;
            var renderer = spray.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = sprayMaterial;
            renderer.sortingOrder = 9;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            if (!HasCrestArt) Debug.LogWarning("[DragonKingTidalWaveVisual] WaterWave crest frames are not assigned.", this);
            Clear();
        }

        // Rebuild the row of wave sprites only when the lane width changes.
        void LayoutCrests(float width)
        {
            if (!HasCrestArt || Mathf.Approximately(width, laneWidth)) return;
            laneWidth = width;
            float spacing = crestCellSize * crestSpacing;
            int count = Mathf.Max(2, Mathf.CeilToInt(width / spacing) + 1);
            while (crests.Count < count)
            {
                var crest = new GameObject("Wave crest", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
                crest.transform.SetParent(transform, false);
                crest.sortingOrder = 8;
                crest.shadowCastingMode = ShadowCastingMode.Off;
                crest.receiveShadows = false;
                crests.Add(crest);
            }
            for (int i = 0; i < crests.Count; i++)
            {
                var crest = crests[i];
                bool used = i < count;
                crest.gameObject.SetActive(used);
                if (!used) continue;
                float t = count == 1 ? .5f : i / (float)(count - 1);
                // Taper the outer waves so the lane edge does not end on a hard full-height wave.
                float edge = Mathf.Min(t, 1f - t) * 2f;
                float scale = crestCellSize * Mathf.Lerp(.62f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(edge * 2.5f)));
                crest.transform.localScale = Vector3.one * scale;
                crest.transform.localPosition = new Vector3((t - .5f) * width, BaseLift * scale,
                    -DragonKingWaveLane.CrestDepth * .4f);
            }
        }

        internal void Launch(DragonKingWaveLane lane, Vector3 weaponTip)
        {
            Clear();
            sprayIndex = 0;
            sprayCarry = 0f;
            foam.Play();
            Vector3 launch = lane.Origin + Vector3.up * .22f;
            // A short spray at the blade joins the physical swing to the ground crest.
            for (int i = 0; i < 14; i++)
            {
                float t = i / 13f;
                Vector3 position = Vector3.Lerp(weaponTip, launch, t);
                Emit(position, (launch - position) * 4f + lane.Forward * .8f, .27f, .15f + .16f * t);
            }
            Move(lane, 0f, 0f, 0f);
        }

        internal void Move(DragonKingWaveLane lane, float front, float distanceMoved, float elapsed)
        {
            transform.SetPositionAndRotation(lane.Origin + lane.Forward * front, lane.Rotation);
            LayoutCrests(lane.Width);
            bool visible = front > .001f && HasCrestArt;
            var view = Camera.main;
            for (int i = 0; i < crests.Count; i++)
            {
                var crest = crests[i];
                if (!crest.gameObject.activeSelf) continue;
                crest.enabled = visible;
                if (!visible) continue;
                // Open on the rising frame, then loop the curl; stagger neighbours so the row ripples.
                int step = Mathf.FloorToInt(elapsed / FrameSeconds) + i * 3;
                int frame = elapsed < FrameSeconds ? 0 : TravelFrames[step % TravelFrames.Length];
                crest.sprite = crestFrames[frame];
                crest.flipX = i % 2 == 1;
                crest.color = crestTint;
                if (view != null) crest.transform.rotation = view.transform.rotation;
            }

            float depth = Mathf.Min(DragonKingWaveLane.CrestDepth, front);
            sprayCarry += distanceMoved * 21f;
            int drops = Mathf.Min(36, (int)sprayCarry);
            sprayCarry -= drops;
            for (int i = 0; i < drops; i++)
            {
                float spread = Mathf.Repeat(sprayIndex++ * .618034f, 1f);
                Vector3 position = transform.position + lane.Right * ((spread - .5f) * lane.Width)
                    - lane.Forward * Mathf.Min(depth, distanceMoved * (i / (float)drops)) + Vector3.up * .42f;
                Emit(position, -lane.Forward * .65f + Vector3.up * (.85f + spread * 1.5f), .24f + spread * .15f, .12f + spread * .15f);
            }
        }

        void Emit(Vector3 position, Vector3 velocity, float life, float size)
        {
            foam.Emit(new ParticleSystem.EmitParams
            {
                position = position,
                velocity = velocity,
                startLifetime = life,
                startSize = size,
                startColor = new Color(.65f, .98f, .92f, .84f)
            }, 1);
        }

        internal void Clear()
        {
            foreach (var crest in crests)
                if (crest != null) crest.enabled = false;
            foam.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }
}
