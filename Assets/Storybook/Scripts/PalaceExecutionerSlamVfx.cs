using UnityEngine;

namespace Storybook
{
    public sealed class PalaceExecutionerSlamVfx : MonoBehaviour
    {
        const int Segments = 32;
        static readonly int Tint = Shader.PropertyToID("_Color");
        [SerializeField] Sprite[] chargeFrames, impactFrames;
        [SerializeField] GameObject dustPrefab, stonesPrefab;
        [SerializeField] Material sectorMaterial;

        SpriteRenderer charge, flash;
        LineRenderer slash;
        MeshRenderer band;
        Mesh mesh;
        MaterialPropertyBlock tint;
        ParticleSystem[] dust, stones;
        Transform dustRoot, stonesRoot;
        ClearingCamera cameraShake;
        bool impactEmitting, chainSweeping;
        Vector3 sweepOrigin, sweepDirection;
        float sweepAngle, sweepReach;
        float slashAt, slashDuration, impactAt, waveAt, waveDuration;
        readonly Vector3[] vertices = new Vector3[(Segments + 1) * 2];

        internal void Prepare(Vector3 origin, Vector3 direction, Material spriteMaterial)
        {
            if (charge == null) Initialize(spriteMaterial);
            charge.transform.position = origin + direction * .38f + Vector3.up * 2.13f;
        }

        internal void Charge(float progress)
        {
            if (chargeFrames.Length == 0) return;
            charge.enabled = true;
            charge.sprite = chargeFrames[Mathf.Min((int)(progress * chargeFrames.Length), chargeFrames.Length - 1)];
            charge.color = new Color(.58f, .075f, .13f, Mathf.Lerp(.32f, .76f, progress));
        }

        internal void BeginSlash(Vector3 origin, Vector3 direction, float duration, float reach = .96f)
        {
            charge.enabled = false;
            chainSweeping = false;
            slashAt = Time.time;
            slashDuration = Mathf.Max(.06f, duration);
            slash.enabled = true;
            // The entire cut lies in the vertical plane of the locked attack direction.
            for (int i = 0; i < slash.positionCount; i++)
            {
                float t = i / (float)(slash.positionCount - 1);
                slash.SetPosition(i, origin + direction * Mathf.Lerp(.2f, reach, t) +
                    Vector3.up * Mathf.Lerp(2.32f, .06f, t * t));
            }
        }

        internal void BeginChainSweep(Vector3 origin, Vector3 direction, float angle, float reach, bool reverse, float spacing)
        {
            slashAt = Time.time;
            slashDuration = Mathf.Min(.15f, spacing);
            chainSweeping = true;
            sweepOrigin = origin;
            sweepDirection = direction;
            sweepAngle = reverse ? -angle : angle;
            sweepReach = reach;
            slash.enabled = true;
            DrawChainSweep(0f);
        }

        void DrawChainSweep(float progress)
        {
            float end = Mathf.Lerp(.18f, 1f, Mathf.Clamp01(progress));
            float start = Mathf.Max(0f, end - .52f);
            for (int i = 0; i < slash.positionCount; i++)
            {
                float t = Mathf.Lerp(start, end, i / (float)(slash.positionCount - 1)) - .5f;
                Vector3 ray = Quaternion.AngleAxis(sweepAngle * t, Vector3.up) * sweepDirection;
                // Trace the hit boundary: damage reaches the full sweep radius.
                slash.SetPosition(i, sweepOrigin + ray * sweepReach + Vector3.up * .87f);
            }
        }
        internal void Impact(Vector3 point, Vector3 direction)
        {
            charge.enabled = false;
            flash.transform.position = point + Vector3.up * .29f;
            impactAt = Time.time;
            impactEmitting = true;
            flash.enabled = impactFrames.Length > 0;
            Play(dustRoot, dust, point, direction);
            Play(stonesRoot, stones, point, direction);
            if (cameraShake == null && Camera.main != null)
                cameraShake = Camera.main.GetComponent<ClearingCamera>();
            if (cameraShake != null) cameraShake.RequestCombatShake(false, true);
        }

        internal void Wave(Vector3 origin, Vector3 direction, float angle, float near, float far, float spacing)
        {
            for (int i = 0; i <= Segments; i++)
            {
                Vector3 ray = Quaternion.AngleAxis(angle * (i / (float)Segments - .5f), Vector3.up) * direction;
                vertices[i * 2] = ray * near;
                vertices[i * 2 + 1] = ray * far;
            }
            band.transform.position = origin + Vector3.up * .036f;
            mesh.vertices = vertices;
            mesh.RecalculateBounds();
            waveAt = Time.time;
            waveDuration = Mathf.Min(.26f, spacing);
            ColorWave(0f);
            band.enabled = true;
        }

        // Flash the exact rectangle the final smash damages (origin forward, full width).
        internal void SmashBand(Vector3 origin, Vector3 direction, float width, float length, float duration)
        {
            Vector3 right = Vector3.Cross(Vector3.up, direction);
            for (int i = 0; i <= Segments; i++)
            {
                Vector3 across = right * (width * (i / (float)Segments - .5f));
                vertices[i * 2] = across;
                vertices[i * 2 + 1] = across + direction * length;
            }
            band.transform.position = origin + Vector3.up * .036f;
            mesh.vertices = vertices;
            mesh.RecalculateBounds();
            waveAt = Time.time;
            waveDuration = Mathf.Max(.06f, duration);
            ColorWave(0f);
            band.enabled = true;
        }

        void LateUpdate()
        {
            if (charge == null) return;
            var camera = Camera.main;
            if (camera != null)
            {
                if (charge.enabled) charge.transform.rotation = camera.transform.rotation;
                if (flash.enabled) flash.transform.rotation = camera.transform.rotation;
            }
            if (slash.enabled)
            {
                float t = (Time.time - slashAt) / slashDuration;
                if (chainSweeping) DrawChainSweep(t);
                slash.startColor = new Color(.28f, .015f, .045f, 1f - Mathf.Clamp01(t));
                slash.endColor = new Color(.96f, .17f, .23f, 1f - Mathf.Clamp01(t));
                if (t >= 1f) slash.enabled = false;
            }
            if (impactEmitting && Time.time - impactAt >= .22f)
            {
                impactEmitting = false;
                StopParticles(dust, ParticleSystemStopBehavior.StopEmitting);
                StopParticles(stones, ParticleSystemStopBehavior.StopEmitting);
            }
            if (flash.enabled)
            {
                float t = (Time.time - impactAt) / .24f;
                if (t >= 1f) flash.enabled = false;
                else flash.sprite = impactFrames[Mathf.Min((int)(t * impactFrames.Length), impactFrames.Length - 1)];
            }
            if (band.enabled)
            {
                float t = (Time.time - waveAt) / waveDuration;
                if (t >= 1f) band.enabled = false;
                else ColorWave(t);
            }
        }

        void ColorWave(float progress)
        {
            tint.SetColor(Tint, new Color(.45f, .028f, .085f, Mathf.Lerp(.69f, 0f, progress)));
            band.SetPropertyBlock(tint);
        }

        void Initialize(Material spriteMaterial)
        {
            charge = MakeSprite("Sword corruption", .9f, new Color(.58f, .075f, .13f));
            flash = MakeSprite("Impact flash", .92f, new Color(1f, .73f, .61f));
            var cut = new GameObject("Vertical cut", typeof(LineRenderer));
            cut.transform.SetParent(transform, false);
            slash = cut.GetComponent<LineRenderer>();
            slash.sharedMaterial = spriteMaterial;
            slash.positionCount = 9;
            slash.widthMultiplier = .22f;
            slash.widthCurve = AnimationCurve.EaseInOut(0f, .05f, 1f, 1f);
            slash.sortingOrder = 8;
            slash.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            slash.enabled = false;

            var floor = new GameObject("Slam wave sector", typeof(MeshFilter), typeof(MeshRenderer));
            floor.transform.SetParent(transform, false);
            mesh = new Mesh { name = "Executioner wave sector" };
            mesh.MarkDynamic();
            mesh.vertices = vertices;
            var indices = new int[Segments * 6];
            for (int i = 0; i < Segments; i++)
            {
                int v = i * 2, t = i * 6;
                indices[t] = v;
                indices[t + 1] = v + 1;
                indices[t + 2] = v + 3;
                indices[t + 3] = v;
                indices[t + 4] = v + 3;
                indices[t + 5] = v + 2;
            }
            mesh.triangles = indices;
            floor.GetComponent<MeshFilter>().sharedMesh = mesh;
            band = floor.GetComponent<MeshRenderer>();
            band.sharedMaterial = sectorMaterial;
            band.sortingOrder = 2;
            band.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            band.enabled = false;
            tint = new MaterialPropertyBlock();

            dust = MakeParticles(dustPrefab, .48f, out dustRoot);
            stones = MakeParticles(stonesPrefab, .45f, out stonesRoot);
        }

        SpriteRenderer MakeSprite(string label, float scale, Color color)
        {
            var child = new GameObject(label, typeof(SpriteRenderer));
            child.transform.SetParent(transform, false);
            child.transform.localScale = Vector3.one * scale;
            var renderer = child.GetComponent<SpriteRenderer>();
            renderer.sortingOrder = 8;
            renderer.color = color;
            renderer.enabled = false;
            return renderer;
        }

        ParticleSystem[] MakeParticles(GameObject prefab, float scale, out Transform root)
        {
            root = null;
            if (prefab == null) return null;
            root = Instantiate(prefab, transform).transform;
            root.localScale *= scale;
            var systems = root.GetComponentsInChildren<ParticleSystem>(true);
            foreach (var system in systems)
            {
                var main = system.main;
                main.loop = false;
                main.playOnAwake = false;
                main.stopAction = ParticleSystemStopAction.None;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            return systems;
        }

        static void Play(Transform root, ParticleSystem[] systems, Vector3 point, Vector3 direction)
        {
            if (root == null) return;
            root.SetPositionAndRotation(point, Quaternion.LookRotation(direction));
            foreach (var system in systems)
                if (system.name != "Glow" && system.name != "Flash") system.Play(false);
        }

        internal void Clear()
        {
            if (charge == null) return;
            charge.enabled = flash.enabled = slash.enabled = band.enabled = false;
            impactEmitting = false;
            StopParticles(dust, ParticleSystemStopBehavior.StopEmittingAndClear);
            StopParticles(stones, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        static void StopParticles(ParticleSystem[] systems, ParticleSystemStopBehavior behavior)
        {
            if (systems == null) return;
            foreach (var system in systems) system.Stop(false, behavior);
        }

        void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
        }
    }
}