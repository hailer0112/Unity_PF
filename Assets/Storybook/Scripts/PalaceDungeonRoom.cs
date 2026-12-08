using System.Collections.Generic;
using UnityEngine;

namespace Storybook
{
    public sealed class PalaceDungeonRoom : MonoBehaviour
    {
        [SerializeField] BoxCollider entryArea;
        [SerializeField] GameObject encounter;
        [SerializeField] PalaceRecovery recovery;
        [SerializeField] GameObject[] solidEdges = new GameObject[4];
        [SerializeField] GameObject[] doorways = new GameObject[4];
        [SerializeField] GameObject[] gates = new GameObject[4];

        public PalaceDungeonGraph.Room Layout { get; private set; }
        public bool Visited { get; private set; }
        public bool Cleared { get; private set; }
        public bool InCombat => Visited && !Cleared &&
            (Layout?.Type == PalaceRoomType.Combat || Layout?.Type == PalaceRoomType.Boss && encounter != null || trialStarted);
        internal bool CanStartTrial => Visited && !trialStarted && TrialAltar != null && waves != null && player != null && !player.IsDead;
        bool trialRewardClaimed;
        internal TrialRewardCrystal TrialCrystal { get; private set; }
        TrialSkillUpgrade[] trialOffers;
        internal bool TrialCompleted => trialStarted && Cleared;
        internal bool TrialRewardAvailable => TrialCompleted && !trialRewardClaimed;

        internal TrialSkillUpgrade[] GetTrialUpgradeOffers()
        {
            if (!TrialRewardAvailable) return System.Array.Empty<TrialSkillUpgrade>();
            return trialOffers = TrialSkillUpgrade.MakeOffers(player, trialOffers);
        }

        internal bool TryClaimTrialUpgrade(TrialSkillUpgrade choice)
        {
            if (!TrialRewardAvailable || trialOffers == null || System.Array.IndexOf(trialOffers, choice) < 0 ||
                !player.TryAcquireSkillUpgrade(choice)) return false;
            CompleteTrialReward();
            return true;
        }

        internal bool TryReserveTrialFallback()
        {
            if (!TrialRewardAvailable || player.SkillUpgradeCount < 3) return false;
            trialRewardClaimed = true;
            return true;
        }

        internal void CompleteTrialReward()
        {
            trialRewardClaimed = true;
            trialOffers = null;
            if (TrialCrystal != null) TrialCrystal.Break();
            TrialCrystal = null;
            NotifyServiceChanged();
        }
        bool trialStarted;
        public bool RewardUsed => recovery != null && recovery.Used;
        public int LivingEnemies { get; private set; }
        public Bounds EntryBounds => entryArea != null ? entryArea.bounds : default;
        internal PalaceRecovery Recovery => recovery;
        ShopPedestalRow shop;
        internal event System.Action<PalaceDungeonRoom> ServiceChanged;
        internal bool ServiceCompleted => Layout.Type switch
        {
            PalaceRoomType.Treasure => TreasureChest != null && TreasureChest.Looted,
            PalaceRoomType.Merchant => shop != null && shop.AllProductsSold,
            PalaceRoomType.Recovery => RewardUsed,
            PalaceRoomType.Trial => trialRewardClaimed,
            _ => false
        };
        internal bool IsEmptySpecialRoomTemplate => entryArea != null && entryArea.enabled && encounter == null &&
            GetComponentInChildren<PalaceRecovery>(true) == null &&
            GetComponentInChildren<ShopPedestalRow>(true) == null &&
            GetComponentInChildren<MonsterHealth>(true) == null &&
            GetComponentInChildren<PalaceRewardChest>(true) == null;
        public Transform TreasureChestAnchor { get; private set; }
        public Transform TrialAltarAnchor { get; private set; }
        internal TrialRoomAltar TrialAltar { get; private set; }
        internal TreasureChestController TreasureChest { get; private set; }
        internal PalaceRewardChest RewardChest { get; private set; }
        public bool IsLinked(int side) => side >= 0 && side < doorways.Length && doorways[side] != null && doorways[side].activeSelf;
        public bool IsSealed(int side) => side >= 0 && side < gates.Length && gates[side] != null && gates[side].activeSelf;

        readonly List<MonsterHealth> enemies = new();
        PalaceRoomWaves waves;
        internal PalaceDungeon.MonsterBalance MonsterBalance { get; private set; }
        PlayerHealth player;
        PalaceRewardChest rewardChestPrefab;

        internal void Initialize(PalaceDungeonGraph.Room layout, PlayerHealth hero, float healingFraction,
            PalaceRoomWaves.Settings waveSettings, int seed, PalaceRewardChest chestPrefab = null, PalaceDungeon.MonsterBalance monsterBalance = default, int shopSurcharge = 0)
        {
            Layout = layout;
            MonsterBalance = monsterBalance;
            player = hero;
            rewardChestPrefab = chestPrefab;
            if (layout.Type == PalaceRoomType.Merchant && TryGetComponent(out shop))
            {
                shop.StockChanged += NotifyServiceChanged;
                shop.Initialize(seed, layout.Id, shopSurcharge);
            }
            for (int side = 0; side < gates.Length; side++)
            {
                Vector2Int direction = PalaceDungeon.Direction(side);
                bool connected = false;
                foreach (var neighbor in layout.Neighbors)
                    connected |= neighbor.Grid == layout.Grid + direction;
                if (solidEdges[side] != null) solidEdges[side].SetActive(!connected);
                if (doorways[side] != null) doorways[side].SetActive(connected);
                if (gates[side] != null) gates[side].SetActive(false);
            }

            if (encounter != null) encounter.SetActive(false);
            if (layout.Type == PalaceRoomType.Combat)
            {
                string error = hero == null ? "missing PlayerHealth" :
                    entryArea == null || !entryArea.enabled ? "missing or disabled entry area collider" :
                    waveSettings == null ? "missing wave settings" : waveSettings.ConfigurationError();
                if (error == null)
                    waves = new PalaceRoomWaves(this, hero, waveSettings, seed);
                else
                    Debug.LogError($"[PalaceDungeonRoom] {name} (seed {seed}): {error}. Combat cannot start.", this);
            }
            else if (layout.Type == PalaceRoomType.Boss && encounter != null)
                enemies.AddRange(encounter.GetComponentsInChildren<MonsterHealth>(true));
            LivingEnemies = enemies.Count;
            if (recovery != null)
            {
                recovery.Initialize(this, hero, healingFraction);
                recovery.WaterUsed += NotifyServiceChanged;
            }
        }

        internal Vector3 DoorwayCenter(int side) => doorways[side].transform.position;

        internal void CreateTreasureAnchor(Vector3 localOffset, TreasureChestController chestPrefab)
        {
            TreasureChestAnchor = CreateRoomAnchor("TreasureChestAnchor", localOffset);
            if (chestPrefab != null) CreateTreasureChest(chestPrefab);
        }

        internal void CreateTrialAltar(TrialRoomAltar altarPrefab, PalaceRoomWaves.Settings settings,
            int seed, PalaceExecutionerVisual executioner)
        {
            if (TrialAltarAnchor != null) return;
            TrialAltarAnchor = CreateRoomAnchor("TrialAltarAnchor", Vector3.zero);
            if (altarPrefab == null) return;
            TrialAltar = Instantiate(altarPrefab, TrialAltarAnchor, false);
            if (player == null || settings == null || settings.ConfigurationError() != null ||
                executioner == null || !executioner.TryGetComponent(out MonsterHealth boss) ||
                !executioner.TryGetComponent<PalaceExecutionerGroundSlam>(out _) ||
                !executioner.TryGetComponent<CharacterController>(out _))
            {
                Debug.LogError($"[PalaceDungeonRoom] {name}: trial encounter configuration is incomplete.", this);
                return;
            }
            waves = new PalaceRoomWaves(this, player, settings, seed, boss);
            TrialAltar.Interacted += StartTrial;
        }

        void StartTrial(HongGildong hero)
        {
            if (!CanStartTrial || hero.gameObject != player.gameObject) return;
            trialStarted = true;
            TrialAltar.gameObject.SetActive(false);
            Cleared = false;
            SetGates(true);
            waves.Begin(enemies);
            TrackCombatKills(0);
            LivingEnemies = enemies.Count;
        }

        Transform CreateRoomAnchor(string anchorName, Vector3 localOffset)
        {
            Vector3 center = EntryBounds.center;
            center.y = transform.position.y;
            var anchor = new GameObject(anchorName).transform;
            anchor.SetParent(transform, false);
            anchor.localPosition = transform.InverseTransformPoint(center) + localOffset;
            return anchor;
        }

        void CreateTreasureChest(TreasureChestController chestPrefab)
        {
            TreasureChest = Instantiate(chestPrefab, TreasureChestAnchor, false);
            TreasureChest.LootCollected += NotifyServiceChanged;
            NotifyServiceChanged();
        }

        void NotifyServiceChanged() => ServiceChanged?.Invoke(this);

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        internal void ResetTreasureChestForTesting(TreasureChestController chestPrefab)
        {
            TreasureChest.LootCollected -= NotifyServiceChanged;
            TreasureChest.gameObject.SetActive(false);
            Destroy(TreasureChest.gameObject);
            CreateTreasureChest(chestPrefab);
        }
#endif

        internal bool EnsureRewardChest()
        {
            if (Layout?.Type != PalaceRoomType.Combat || !Cleared || rewardChestPrefab == null ||
                player == null || player.IsDead) return false;
            if (RewardChest != null) return true;
            if (!TryChestPosition(out Vector3 position)) return false;
            RewardChest = Instantiate(rewardChestPrefab, position, rewardChestPrefab.transform.rotation, transform);
            return true;
        }

        bool TryChestPosition(out Vector3 position)
        {
            Physics.SyncTransforms();
            Bounds bounds = EntryBounds;
            Vector3 center = bounds.center;
            center.y = transform.position.y;
            if (ChestPositionFree(center, bounds))
            {
                position = center;
                return true;
            }

            const float step = .5f;
            float limit = Mathf.Max(bounds.extents.x, bounds.extents.z);
            for (float distance = step; distance <= limit; distance += step)
            for (int side = 0; side < 8; side++)
            {
                float angle = side * Mathf.PI / 4f;
                Vector3 candidate = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
                if (!ChestPositionFree(candidate, bounds)) continue;
                position = candidate;
                return true;
            }
            position = default;
            return false;
        }

        internal bool TryRewardDropPosition(Vector3 approach, out Vector3 position)
            => TryRewardDropPosition(RewardChest.transform.position, approach, out position);

        internal bool TryTreasureDropPosition(Transform chest, Vector3 offset, out Vector3 position)
        {
            Physics.SyncTransforms();
            Vector3 center = chest.position;
            center.y = transform.position.y;
            Vector3 direction = Vector3.ProjectOnPlane(chest.TransformDirection(offset), Vector3.up);
            float distance = Mathf.Max(.65f, direction.magnitude);
            direction = direction.sqrMagnitude > 0f ? direction.normalized : Vector3.back;
            Bounds bounds = EntryBounds;

            for (int ring = 0; ring < 4; ring++)
            for (int side = 0; side < 8; side++)
            {
                float angle = (side + 1) / 2 * (side % 2 == 1 ? 45f : -45f);
                Vector3 offsetDirection = Quaternion.Euler(0f, angle, 0f) * direction;
                Vector3 candidate = center + offsetDirection * (distance + ring * .4f);
                if (!ChestPositionFree(candidate, bounds, .22f, ignorePlayer: true)) continue;

                // Treat walls and props between the chest and the landing tile as obstructions.
                var hits = Physics.SphereCastAll(center + Vector3.up * .24f, .16f, offsetDirection,
                    Vector3.Distance(center, candidate), ~0, QueryTriggerInteraction.Ignore);
                bool blocked = false;
                foreach (var hit in hits)
                    if (!hit.collider.transform.IsChildOf(chest) && hit.collider.GetComponentInParent<PlayerHealth>() == null)
                    {
                        blocked = true;
                        break;
                    }
                if (blocked) continue;
                position = candidate;
                return true;
            }
            position = default;
            return false;
        }

        internal bool TryRewardDropPosition(Vector3 center, Vector3 approach, out Vector3 position,
            System.Predicate<Vector3> canPlace = null)
        {
            Vector3 direction = Vector3.ProjectOnPlane(approach - center, Vector3.up).normalized;
            if (direction == Vector3.zero) direction = Vector3.back;
            for (float distance = .75f; distance <= 2.25f; distance += .5f)
            for (int side = 0; side < 8; side++)
            {
                Vector3 candidate = center + Quaternion.Euler(0f, side * 45f, 0f) * direction * distance;
                if (!ChestPositionFree(candidate, EntryBounds, .22f, canPlace == null) ||
                    (canPlace != null && !canPlace(candidate))) continue;
                position = candidate;
                return true;
            }
            position = default;
            return false;
        }

        static bool ChestPositionFree(Vector3 point, Bounds bounds, float clearance = .45f, bool ignorePlayer = false)
        {
            if (point.x - clearance < bounds.min.x || point.x + clearance > bounds.max.x ||
                point.z - clearance < bounds.min.z || point.z + clearance > bounds.max.z)
                return false;
            foreach (var collider in Physics.OverlapBox(point + Vector3.up * .32f,
                new Vector3(clearance, .29f, clearance), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                if ((!ignorePlayer || collider.GetComponentInParent<PlayerHealth>() == null) &&
                    collider.GetComponentInParent<MonsterHealth>() == null) return false;
            return true;
        }

        internal bool Contains(Vector3 position)
        {
            if (entryArea == null || !entryArea.enabled) return false;
            Bounds bounds = EntryBounds;
            return position.x >= bounds.min.x && position.x <= bounds.max.x &&
                   position.z >= bounds.min.z && position.z <= bounds.max.z;
        }

        internal void Enter()
        {
            if (Visited) return;
            Visited = true;
            if (!InCombat)
            {
                Cleared = true;
                return;
            }

            SetGates(true);
            if (Layout.Type == PalaceRoomType.Combat)
            {
                if (waves == null) return;
                waves.Begin(enemies);
                TrackCombatKills(0);
                LivingEnemies = enemies.Count;
                return;
            }

            TrackCombatKills(0);
            encounter.SetActive(true);
            foreach (MonsterHealth enemy in enemies)
            {
                enemy.Died += RefreshClear;
                if (enemy.TryGetComponent(out MonsterCombatAI ai)) ai.ActivateInRoom(EntryBounds);
            }
            RefreshClear();
        }

        internal void RefreshClear()
        {
            if (!InCombat || (Layout.Type == PalaceRoomType.Combat && waves == null)) return;
            if (trialStarted && (player == null || player.IsDead))
            {
                waves.Tick(enemies);
                return;
            }
            LivingEnemies = 0;
            foreach (MonsterHealth enemy in enemies)
                if (enemy != null && !enemy.IsDead) LivingEnemies++;
            if (LivingEnemies > 0) return;

            if (waves != null && waves.HasPending)
            {
                int before = enemies.Count;
                waves.Tick(enemies);
                TrackCombatKills(before);
                LivingEnemies = enemies.Count - before;
                if (waves.HasPending || LivingEnemies > 0) return;
            }

            Cleared = true;
            foreach (var stoppedEnemy in GetComponentsInChildren<EnemyTimeStopController>())
                stoppedEnemy.Cancel();
            SetGates(false);
            if (TrialRewardAvailable && TrialCrystal == null && TrialAltar != null)
                TrialCrystal = TrialAltar.CreateRewardCrystal(TrialAltarAnchor);
            if (Layout.Type == PalaceRoomType.Combat && player != null && !player.IsDead && !EnsureRewardChest())
                Debug.LogWarning($"[PalaceDungeonRoom] {name}: reward chest prefab or free placement is unavailable.", this);
        }

        void TrackCombatKills(int first)
        {
            if (Layout.Type != PalaceRoomType.Combat && !trialStarted) return;
            for (int i = first; i < enemies.Count; i++)
                enemies[i].SetFragmentRecipient(player);
        }

        void SetGates(bool closed)
        {
            GameAudio.Play(closed ? Sfx.GateLock : Sfx.GateOpen);
            if (!closed && Layout.Type != PalaceRoomType.Boss) GameAudio.Play(Sfx.RoomClear);
            for (int side = 0; side < gates.Length; side++)
                if (IsLinked(side) && gates[side] != null) gates[side].SetActive(closed);
        }

        void OnDestroy()
        {
            if (TrialAltar != null) TrialAltar.Interacted -= StartTrial;
            if (TreasureChest != null) TreasureChest.LootCollected -= NotifyServiceChanged;
            if (shop != null) shop.StockChanged -= NotifyServiceChanged;
            if (recovery != null) recovery.WaterUsed -= NotifyServiceChanged;
            waves?.Dispose();
            foreach (MonsterHealth enemy in enemies)
            {
                if (enemy == null) continue;
                if (waves == null) enemy.Died -= RefreshClear;
            }
        }
    }
}
