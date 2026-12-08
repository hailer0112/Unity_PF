using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Storybook
{
    public sealed class AzureSlashProjectile : MonoBehaviour
    {
        const float WallProbeHalfWidth = .12f;
        readonly HashSet<AttackTarget> hitTargets = new HashSet<AttackTarget>();
        Transform owner;
        HongGildong attacker;
        PlayerHealth upgradeOwner;
        int upgradeRevision;
        Vector3 castOrigin;
        float remainingDistance;
        float speed;
        float damage;
        float returnDamage, life, burstRadius, burstDamage;
        enum FlightState { Outbound, Returning, Expired }
        FlightState flight;
        bool canReturn, burstTriggered;
        float returnLifetime;
        PalaceDungeon launchDungeon;
        PalaceDungeonRoom launchRoom;
        Collider turnWall;
        Vector3 turnNormal, turnPoint;
        static AzureSlashBurstVisual burstPrefab;
        LayerMask targetMask;
        Vector3 halfExtents;
        Transform spriteVisual;
        float spriteWidthScale, spriteLength;
        Mesh crescent;
        Material crescentMaterial;
        static ParticleSystem impactPrefab;
        ClearingCamera hitCamera;

        public static void Launch(Transform owner, Vector3 direction, float range, float speed,
            float width, float damage, LayerMask targetMask, Sprite sprite = null, bool pointsLeft = false, Camera camera = null,
            float returnDamage = 0f, float life = 0f, float burstRadius = 0f, float burstDamage = 0f, PlayerHealth upgradeOwner = null)
        {
            var root = new GameObject("Azure Slash");
            root.transform.SetPositionAndRotation(owner.position + Vector3.up * .42f,
                Quaternion.LookRotation(direction, Vector3.up));

            var projectile = root.AddComponent<AzureSlashProjectile>();
            projectile.owner = owner;
            projectile.upgradeOwner = upgradeOwner;
            if (upgradeOwner != null) projectile.upgradeRevision = upgradeOwner.AzureUpgradeRevision;
            owner.TryGetComponent(out projectile.attacker);
            if (camera != null) camera.TryGetComponent(out projectile.hitCamera);
            projectile.castOrigin = owner.position;
            projectile.remainingDistance = range;
            projectile.speed = speed;
            projectile.damage = damage;
            projectile.returnDamage = returnDamage;
            projectile.canReturn = life > 0f;
            if (projectile.canReturn)
            {
                projectile.returnLifetime = life;
                projectile.life = Mathf.Max(life, range / Mathf.Max(speed, .01f) + .25f);
                projectile.launchDungeon = FindAnyObjectByType<PalaceDungeon>();
                projectile.launchRoom = projectile.launchDungeon != null ? projectile.launchDungeon.Current : null;
            }
            projectile.burstRadius = burstRadius;
            projectile.burstDamage = burstDamage;
            projectile.targetMask = targetMask;
            projectile.halfExtents = new Vector3(width * .5f, .25f, .04f);
            if (sprite != null) projectile.CreateSpriteVisual(width, sprite, pointsLeft);
            else projectile.CreateVisual(width);
        }

        void Update() => Advance(Time.deltaTime);

        void Advance(float deltaTime)
        {
            if (flight == FlightState.Expired) return;
            if (owner == null || (upgradeOwner != null && upgradeOwner.AzureUpgradeRevision != upgradeRevision) ||
                (canReturn && (!owner.gameObject.activeInHierarchy ||
                    (upgradeOwner != null && upgradeOwner.IsDead) || StorybookTransition.IsBusy ||
                    (launchDungeon != null && launchDungeon.Current != launchRoom))))
            {
                Expire();
                return;
            }
            if (deltaTime <= 0f) return;
            if (canReturn && (life -= deltaTime) <= 0f) { Expire(); return; }

            Vector3 direction = transform.forward;
            float available = remainingDistance;
            if (flight == FlightState.Returning)
            {
                Vector3 toOwner = owner.position + Vector3.up * .42f - transform.position;
                available = toOwner.magnitude;
                if (available <= .05f) { Expire(); return; }
                direction = toOwner / available;
                transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
            }
            float step = Mathf.Min(speed * deltaTime, available);
            if (step <= 0f) return;
            var hits = Physics.BoxCastAll(transform.position, halfExtents, direction,
                transform.rotation, step, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            // Walls use a thin probe through the blade's center. The full-width box stays for hitting
            // enemies, but it made a slash vanish when only its edge grazed a wall or pillar beside it.
            var wallHits = Physics.BoxCastAll(transform.position,
                new Vector3(Mathf.Min(WallProbeHalfWidth, halfExtents.x), halfExtents.y, halfExtents.z), direction,
                transform.rotation, step, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

            float wallDistance = float.PositiveInfinity;
            RaycastHit nearestWall = default;
            foreach (RaycastHit hit in wallHits)
            {
                if (hit.collider.isTrigger || hit.collider.transform.IsChildOf(owner)) continue;
                if (hit.collider.GetComponentInParent<AttackTarget>() != null || hit.distance >= wallDistance) continue;
                if (flight == FlightState.Returning && hit.collider == turnWall && hit.distance <= .025f &&
                    (transform.position - turnPoint).sqrMagnitude < .36f && Vector3.Dot(direction, turnNormal) > 0f)
                    continue;
                wallDistance = hit.distance;
                nearestWall = hit;
            }

            if (burstRadius > 0f && !burstTriggered)
                System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (RaycastHit hit in hits)
            {
                if (hit.distance >= wallDistance || hit.collider.transform.IsChildOf(owner) ||
                    (targetMask.value & (1 << hit.collider.gameObject.layer)) == 0) continue;
                var target = AttackTarget.FromDamageCollider(hit.collider, out _);
                if (target == null || !target.CanTakeDamage || !hitTargets.Add(target)) continue;

                Vector3 contact = hit.distance > 0f ? hit.point : hit.collider.ClosestPoint(transform.position);
                DealDamage(target, flight == FlightState.Returning ? damage * returnDamage : damage, contact, true);
                if (burstRadius > 0f && !burstTriggered) Burst(contact, target);
            }

            bool hitWall = wallDistance <= step;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // Click the log line to select the collider that stopped the slash.
            if (hitWall)
                Debug.Log($"[Azure Slash] stopped by '{nearestWall.collider.name}' " +
                          $"({GetPath(nearestWall.collider.transform)})", nearestWall.collider);
#endif
            float travelled = hitWall && canReturn && flight == FlightState.Outbound
                ? Mathf.Max(0f, wallDistance - .025f)
                : Mathf.Min(step, wallDistance);
            transform.position += direction * travelled;
            remainingDistance -= travelled;
            if (spriteVisual != null && flight == FlightState.Outbound) UpdateSpriteLength();

            if (flight == FlightState.Outbound && (hitWall || remainingDistance <= .0001f))
            {
                if (canReturn)
                {
                    turnWall = nearestWall.collider;
                    turnNormal = nearestWall.normal;
                    turnPoint = transform.position;
                    BeginReturn();
                }
                else Expire();
            }
            else if (flight == FlightState.Returning && (hitWall || step >= available))
                Expire();
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        static string GetPath(Transform node)
        {
            string path = node.name;
            for (var parent = node.parent; parent != null; parent = parent.parent) path = parent.name + "/" + path;
            return path;
        }
#endif

        void BeginReturn()
        {
            flight = FlightState.Returning;
            life = returnLifetime;
            hitTargets.Clear();
            Vector3 direction = owner.position + Vector3.up * .42f - transform.position;
            if (direction.sqrMagnitude > .0025f)
                transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
            if (spriteVisual != null)
                spriteVisual.localScale = new Vector3(spriteWidthScale, spriteWidthScale, 1f);
        }

        void Expire()
        {
            flight = FlightState.Expired;
            Destroy(gameObject);
        }
        void DealDamage(AttackTarget target, float amount, Vector3 contact, bool feedback)
        {
            var relics = attacker != null ? attacker.AttackRelics : null;
            Vector3 source = flight == FlightState.Returning ? transform.position : castOrigin;
            if (target is MonsterHealth monster)
            {
                if (feedback && monster.HasSkillHitFeedback)
                {
                    monster.ReceiveSkillDamage(amount, source, SkillHit.AzureSlash, contact, hitCamera, relics);
                    return;
                }
                monster.ReceivePlayerAttack(amount, source, relics, CombatNumberKind.Skill);
            }
            else target.ReceiveDamage(attacker != null ? attacker.ApplyAttackPower(amount) : amount, source);
            if (feedback && target is not MonsterHealth { HasDefeatPresentation: true }) PlayImpact(contact);
        }

        void Burst(Vector3 contact, AttackTarget first)
        {
            burstTriggered = true;
            var affected = new HashSet<AttackTarget> { first };
            if (first.CanTakeDamage) DealDamage(first, damage * burstDamage, contact, false);
            foreach (var collider in Physics.OverlapSphere(contact, burstRadius, targetMask, QueryTriggerInteraction.Collide))
            {
                if (collider.transform.IsChildOf(owner)) continue;
                var target = AttackTarget.FromDamageCollider(collider, out _);
                if (target == null || !target.CanTakeDamage || !affected.Add(target)) continue;
                DealDamage(target, damage * burstDamage, contact, false);
            }
            if (burstPrefab == null) burstPrefab = Resources.Load<AzureSlashBurstVisual>("AzureSlashBurst");
            if (burstPrefab != null)
                Instantiate(burstPrefab).Play(contact + Vector3.up * .02f, burstRadius);
            GameAudio.Play(Sfx.StormBurst);
            ClearingCamera.SkillImpactShake(ClearingCamera.SkillImpact.StormBurst);
        }
        static void PlayImpact(Vector3 contact)
        {
            if (impactPrefab == null) impactPrefab = Resources.Load<ParticleSystem>("AzureSlashImpact");
            if (impactPrefab != null) Instantiate(impactPrefab, contact, Quaternion.identity);
        }
        void CreateSpriteVisual(float width, Sprite sprite, bool pointsLeft)
        {
            var renderer = new GameObject("Piercing slash sprite").AddComponent<SpriteRenderer>();
            spriteVisual = renderer.transform;
            spriteVisual.SetParent(transform, false);
            // Keep the painted tip facing along the projectile's forward axis.
            spriteVisual.localRotation = Quaternion.LookRotation(Vector3.up, pointsLeft ? Vector3.left : Vector3.right);
            renderer.sprite = sprite;
            renderer.sortingOrder = 4;
            spriteWidthScale = width / sprite.bounds.size.y;
            spriteLength = sprite.bounds.size.x * spriteWidthScale;
            UpdateSpriteLength();
        }

        void UpdateSpriteLength()
        {
            // Reveal the trailing art behind the tip as it moves away from the caster.
            float distance = Vector3.Dot(transform.position - castOrigin, transform.forward);
            float lengthScale = Mathf.Clamp(distance / spriteLength, .08f, 1f);
            spriteVisual.localScale = new Vector3(spriteWidthScale * lengthScale, spriteWidthScale, 1f);
        }

        void CreateVisual(float width)
        {
            // Three strips form a pale leading edge and a tapered blue crescent.
            const int segments = 24;
            var vertices = new Vector3[(segments + 1) * 3];
            var colors = new Color[vertices.Length];
            var indices = new int[segments * 12];

            for (int i = 0; i <= segments; i++)
            {
                float u = 2f * i / segments - 1f;
                float curve = 1f - u * u;
                float x = width * .5f * u;
                float edge = width * .19f * curve;
                int row = i * 3;
                vertices[row] = new Vector3(x, 0f, edge - width * .18f * curve);
                vertices[row + 1] = new Vector3(x, 0f, edge - width * .035f * curve);
                vertices[row + 2] = new Vector3(x, 0f, edge);
                colors[row] = new Color32(23, 105, 210, 0);
                colors[row + 1] = new Color32(53, 185, 255, 242);
                colors[row + 2] = new Color32(224, 248, 255, 230);

                if (i == segments) continue;
                for (int strip = 0; strip < 2; strip++)
                {
                    int a = row + strip;
                    int index = i * 12 + strip * 6;
                    indices[index] = a;
                    indices[index + 1] = a + 1;
                    indices[index + 2] = a + 3;
                    indices[index + 3] = a + 1;
                    indices[index + 4] = a + 4;
                    indices[index + 5] = a + 3;
                }
            }

            crescent = new Mesh { name = "Azure Slash Crescent" };
            crescent.vertices = vertices;
            crescent.colors = colors;
            crescent.uv = new Vector2[vertices.Length];
            crescent.triangles = indices;
            crescent.RecalculateBounds();
            gameObject.AddComponent<MeshFilter>().sharedMesh = crescent;
            var renderer = gameObject.AddComponent<MeshRenderer>();
            crescentMaterial = new Material(Shader.Find("Sprites/Default"));
            renderer.sharedMaterial = crescentMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortingOrder = 4;
        }

        void OnDestroy()
        {
            if (crescent != null) Destroy(crescent);
            if (crescentMaterial != null) Destroy(crescentMaterial);
        }
    }
}
