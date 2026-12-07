using UnityEngine;
using UnityEngine.Rendering;

namespace Storybook
{
    // Impact dressing for the Dragon King's attacks: reused Hovl dust/stone bursts, a ground flash
    // over the exact hit radius, and camera shake. Visual only; damage stays in DragonKingTridentSlam.
    [DisallowMultipleComponent]
    internal sealed class DragonKingImpactEffects : MonoBehaviour
    {
        const int DiscSegments = 48;
        const float DiscHeight = .03f;

        sealed class Burst
        {
            Transform root;
            ParticleSystem[] systems;

            internal static Burst Create(GameObject prefab, Transform parent, float scale, Color? tint)
            {
                if (prefab == null) return null;
                var burst = new Burst { root = Instantiate(prefab, parent).transform };
                burst.root.localScale *= scale;
                burst.systems = burst.root.GetComponentsInChildren<ParticleSystem>(true);
                foreach (var system in burst.systems)
                {
                    var main = system.main;
                    main.loop = false;
                    main.playOnAwake = false;
                    main.stopAction = ParticleSystemStopAction.None;
                    main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                    if (tint.HasValue) main.startColor = tint.Value;
                    system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
                return burst;
            }

            internal void Play(Vector3 point, Vector3 direction)
            {
                root.SetPositionAndRotation(point, Quaternion.LookRotation(direction));
                foreach (var system in systems)
                {
                    // Same filter as the executioner's reuse of these prefabs.
                    if (system.name == "Glow" || system.name == "Flash") continue;
                    system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                    system.Play(false);
                }
            }

            internal void Clear()
            {
                foreach (var system in systems) system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        internal struct Settings
        {
            internal GameObject dustPrefab, stonesPrefab;
            internal float tridentDustScale, tridentStonesScale, eruptionDustScale, eruptionStonesScale;
            internal Color eruptionDustTint;
            internal Material discMaterial;
        }

        Burst tridentDust, tridentStones, eruptionDust, eruptionStones;
        MeshRenderer disc;
        Mesh discMesh;
        readonly Color[] discColors = new Color[DiscSegments + 1];
        Color discColor;
        float discElapsed, discDuration;
        ClearingCamera shakeCamera;

        internal void Initialize(Settings settings)
        {
            tridentDust = Burst.Create(settings.dustPrefab, transform, settings.tridentDustScale, null);
            tridentStones = Burst.Create(settings.stonesPrefab, transform, settings.tridentStonesScale, null);
            eruptionDust = Burst.Create(settings.dustPrefab, transform, settings.eruptionDustScale, settings.eruptionDustTint);
            eruptionStones = Burst.Create(settings.stonesPrefab, transform, settings.eruptionStonesScale, null);
            CreateDisc(settings.discMaterial);
        }

        void CreateDisc(Material material)
        {
            var child = new GameObject("Impact ground flash", typeof(MeshFilter), typeof(MeshRenderer));
            child.transform.SetParent(transform, false);
            discMesh = new Mesh { name = "Dragon King impact flash" };
            discMesh.MarkDynamic();
            var vertices = new Vector3[DiscSegments + 1];
            var triangles = new int[DiscSegments * 3];
            for (int i = 0; i < DiscSegments; i++)
            {
                float angle = 2f * Mathf.PI * i / DiscSegments;
                vertices[i + 1] = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                // Clockwise seen from above so the top face is the front face.
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = (i + 1) % DiscSegments + 1;
                triangles[i * 3 + 2] = i + 1;
            }
            discMesh.vertices = vertices;
            discMesh.triangles = triangles;
            discMesh.colors = discColors;
            discMesh.RecalculateBounds();
            child.GetComponent<MeshFilter>().sharedMesh = discMesh;
            disc = child.GetComponent<MeshRenderer>();
            disc.sharedMaterial = material;
            disc.sortingOrder = 6;
            disc.shadowCastingMode = ShadowCastingMode.Off;
            disc.receiveShadows = false;
            disc.enabled = false;
        }

        internal void PlayTrident(Vector3 center, float radius, Vector3 direction, float shakeStrength, float shakeDuration)
        {
            tridentDust?.Play(center, direction);
            tridentStones?.Play(center, direction);
            Flash(center, radius, new Color(1f, .72f, .45f), .22f);
            Shake(shakeStrength, shakeDuration);
        }

        internal void PlayEruption(Vector3 center, float radius, Vector3 direction, float shakeStrength, float shakeDuration)
        {
            eruptionDust?.Play(center, direction);
            eruptionStones?.Play(center, direction);
            Flash(center, radius, new Color(.78f, .08f, .18f), .26f);
            Shake(shakeStrength, shakeDuration);
        }

        internal void Shake(float strength, float duration)
        {
            if (strength <= 0f || duration <= 0f) return;
            if (shakeCamera == null && Camera.main != null) shakeCamera = Camera.main.GetComponent<ClearingCamera>();
            if (shakeCamera != null) shakeCamera.RequestImpactShake(strength, duration);
        }

        void Flash(Vector3 center, float radius, Color color, float duration)
        {
            if (disc == null) return;
            disc.transform.SetPositionAndRotation(center + Vector3.up * DiscHeight, Quaternion.identity);
            disc.transform.localScale = new Vector3(radius, 1f, radius);
            discColor = color;
            discElapsed = 0f;
            discDuration = duration;
            ColorDisc(0f);
            disc.enabled = true;
        }

        void ColorDisc(float progress)
        {
            float fade = 1f - Mathf.SmoothStep(0f, 1f, progress);
            Color centerColor = discColor, edgeColor = discColor;
            centerColor.a = .28f * fade;
            edgeColor.a = .62f * fade;
            discColors[0] = centerColor;
            for (int i = 1; i < discColors.Length; i++) discColors[i] = edgeColor;
            discMesh.colors = discColors;
        }

        void LateUpdate()
        {
            if (disc == null || !disc.enabled) return;
            discElapsed += Time.deltaTime;
            float progress = discElapsed / Mathf.Max(.01f, discDuration);
            if (progress >= 1f) disc.enabled = false;
            else ColorDisc(progress);
        }

        internal void Clear()
        {
            tridentDust?.Clear();
            tridentStones?.Clear();
            eruptionDust?.Clear();
            eruptionStones?.Clear();
            if (disc != null) disc.enabled = false;
        }

        void OnDestroy()
        {
            if (discMesh != null) Destroy(discMesh);
        }
    }
}
