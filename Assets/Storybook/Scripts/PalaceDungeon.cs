using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Storybook
{
    [DisallowMultipleComponent]
    public sealed partial class PalaceDungeon : MonoBehaviour
    {
        internal const int LastRegularFloor = 3;
        // Well beyond one floor's grid. Any world-space effects still expiring stay at their original position.
        [System.Serializable]
        internal struct MonsterBalance
        {
            [Min(.01f)] public float healthMultiplier;
            [Min(0f)] public float damageMultiplier;
            [Min(1)] public int executionerHP;

            internal MonsterBalance(float health, float damage, int bossHP)
            {
                healthMultiplier = health;
                damageMultiplier = damage;
                executionerHP = bossHP;
            }
        }

        [Header("Monster Balance")]
        [SerializeField] MonsterBalance floorOneBalance = new(1f, 1f, 350);
        [SerializeField] MonsterBalance floorTwoBalance = new(1.25f, 1.15f, 450);
        [SerializeField] MonsterBalance floorThreeBalance = new(1.5f, 1.3f, 550);

        MonsterBalance CurrentMonsterBalance => Floor switch
        {
            2 => floorTwoBalance,
            3 => floorThreeBalance,
            _ => floorOneBalance
        };

        const float FloorSpacing = 1280f;
        static readonly Vector2Int[] Directions = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };

        [SerializeField] HongGildong player;
        [SerializeField] ClearingCamera followCamera;
        [SerializeField] PalaceDungeonRoom startRoom, bossRoom;
        [SerializeField] DragonKingBossHud bossHud;
        [SerializeField] PalaceDungeonRoom[] combatRooms = new PalaceDungeonRoom[2];
        [SerializeField] GameObject passage;
        [SerializeField, Min(1f), Tooltip("Distance between the east and west doorways of neighboring rooms.")]
        float eastWestPassageLength = 4.5f;
        [SerializeField, Min(1f), Tooltip("Distance between the north and south doorways of neighboring rooms.")]
        float northSouthPassageLength = 5f;
        [SerializeField] GameObject floorPortalEffect;
        [SerializeField] PalaceRewardChest rewardChestPrefab;
        [SerializeField] TreasureChestController treasureChestPrefab;
        [SerializeField] TrialRoomAltar trialAltarPrefab;
        [SerializeField] PalaceExecutionerVisual executionerPrefab;
        [SerializeField] PalaceChestRewards chestRewards = new();
        [SerializeField] PalaceRoomWaves.Settings encounterWaves = new();
        [SerializeField, Min(3)] int minimumCombatRooms = 5;
        [SerializeField, Min(3)] int maximumCombatRooms = 7;
        [SerializeField, Range(.01f, 1f)] float recoveryAmount = .4f;
        [SerializeField] PalaceSpecialRooms specialRooms = new();
        [SerializeField, Tooltip("TreasureChestAnchor offset from the center of the room, in local space.")]
        Vector3 treasureChestAnchorOffset;
        [SerializeField] PalaceMinimapIcons minimapIcons = new();
        [SerializeField] bool useFixedSeed;
        [SerializeField] int fixedSeed = 42;

        readonly List<PalaceDungeonRoom> rooms = new();
        readonly HashSet<string> floorLayouts = new();
        readonly System.Random chestRandom = new();
        readonly System.Random treasureRandom = new();
        readonly System.Random trialRewardRandom = new();
        PalaceDungeonMinimap minimap;
        ShopPresentation shopPresentation;
        PlayerHealth health;
        Transform floorRoot;
        PalaceDungeonRoom portalRoom;
        SphereCollider portalRange;
        GameObject portalVisual;
        int runSeed;

        public IReadOnlyList<PalaceDungeonRoom> Rooms => rooms;
        public PalaceDungeonRoom Current { get; private set; }
        public PalaceDungeonGraph Layout { get; private set; }
        public int Seed { get; private set; }
        public int Floor { get; private set; } = 1;
        [SerializeField, Min(0)] int shopPriceIncreasePerFloor = 50;
        int ShopSurcharge => (Floor - 1) * Mathf.Max(0, shopPriceIncreasePerFloor);

        bool TryGetFloorRelicPrice(out int price)
        {
            var merchantPrefab = specialRooms.PrefabFor(PalaceRoomType.Merchant);
            if (merchantPrefab != null && merchantPrefab.TryGetComponent(out ShopPedestalRow shop))
            {
                price = shop.RelicPrice + ShopSurcharge;
                return true;
            }

            price = 0;
            return false;
        }
        public bool IsBossFloor => Floor > LastRegularFloor;
        internal string PortalPrompt => CanUsePortal() ? "F - 다음 구역으로 이동" : null;
        internal string TrialAltarPrompt
        {
            get
            {
                if (!CanUseRoomObject()) return null;
                Vector3 position = player.transform.position;
                if (Current.TrialRewardAvailable && Current.TrialCrystal != null && Current.TrialCrystal.InRange(position))
                    return "F — 침식의 결정 파괴";
                return Current.CanStartTrial && Current.TrialAltar.InRange(position) ? "F - 시련 시작" : null;
            }
        }
        internal string ChestPrompt
        {
            get
            {
                if (!CanUseRoomObject()) return null;
                Vector3 position = player.transform.position;
                var treasure = Current.TreasureChest;
                var treasurePickup = treasure != null ? treasure.PickupInRange(position) : null;
                if (treasurePickup != null) return treasurePickup.Prompt(health.Relics);
                if (treasure != null && treasure.CanOpen(position))
                    return "F - 보물 상자 열기";
                var chest = Current.RewardChest;
                var pickup = FindPickup(chest, position);
                if (pickup != null) return pickup.Prompt(health.Relics);
                return chest != null && chest.CanOpen(position) ? "F - 보상 상자 열기" : null;
            }
        }
        internal string ChestResult => Time.unscaledTimeAsDouble < chestResultUntil ? chestResult : null;
        internal bool ShopClaimsInteraction => shopPresentation != null && shopPresentation.HasOfferInRange;
        internal PalaceMinimapIcons MinimapIcons => minimapIcons;
        string chestResult;
        double chestResultUntil;

        internal static Vector2Int Direction(int side) => Directions[side];

        void Awake() => bossRoom.gameObject.SetActive(false);

        void OnValidate()
        {
            string error = specialRooms?.ConfigurationError(checkPrefabContents: false);
            if (error != null) Debug.LogWarning(error, this);
        }

        void Start()
        {
            health = player.GetComponent<PlayerHealth>();
            runSeed = useFixedSeed ? fixedSeed : Guid.NewGuid().GetHashCode();
            minimap = gameObject.AddComponent<PalaceDungeonMinimap>();
            shopPresentation = gameObject.AddComponent<ShopPresentation>();
            shopPresentation.Initialize(health, followCamera.GetComponent<Camera>(), minimap);
            GenerateFloor();
            gameObject.AddComponent<RelicInventoryPanel>().Initialize(health);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            gameObject.AddComponent<PalaceDeveloperMenu>().Initialize(this, player, health);
#endif
        }

        void GenerateFloor()
        {
            Seed = unchecked(runSeed + (Floor - 1) * 486187739);
            if (IsBossFloor)
            {
                GenerateBossFloor();
                return;
            }

            var selected = PalaceDungeonGraph.SelectSpecialRooms(Seed, specialRooms);
            const int maximumLayoutAttempts = 9;
            for (int attempt = 1; attempt <= maximumLayoutAttempts; attempt++)
            {
                Layout = PalaceDungeonGraph.GenerateFloor(Seed, minimumCombatRooms, maximumCombatRooms,
                    combatRooms.Length, selected);
                if (floorLayouts.Add(Signature(Layout)) || attempt == maximumLayoutAttempts) break;
                Seed = unchecked(Seed + 1);
            }

            CreateFloorRoot();
            // The regular room prefabs share the same shell and doorway positions.
            Vector2 gridSpacing = new(
                startRoom.DoorwayCenter(1).x - startRoom.DoorwayCenter(3).x + eastWestPassageLength,
                startRoom.DoorwayCenter(0).z - startRoom.DoorwayCenter(2).z + northSouthPassageLength);
            Vector3 origin = transform.position + Vector3.right * ((Floor - 1) * FloorSpacing);
            try
            {
                foreach (var node in Layout.Rooms)
                {
                    PalaceDungeonRoom prefab = node.Type switch
                    {
                        PalaceRoomType.Combat => combatRooms[node.Template],
                        PalaceRoomType.Start or PalaceRoomType.Portal => startRoom,
                        _ => specialRooms.PrefabFor(node.Type)
                    };
                    Vector3 position = origin + new Vector3(node.Grid.x * gridSpacing.x, 0f, node.Grid.y * gridSpacing.y);
                    AddRoom(prefab, node, position);
                }

                foreach (var room in rooms)
                    foreach (var neighbor in room.Layout.Neighbors)
                        if (neighbor.Id > room.Layout.Id) Connect(room, rooms[neighbor.Id]);

                portalRoom = rooms[Layout.Portal.Id];
                CreatePortal();
            }
            catch (Exception)
            {
                Debug.LogError($"Palace floor {Floor}, seed {Seed}: created {rooms.Count}/{Layout.Rooms.Count} rooms " +
                    $"before generation failed. Planned: {Layout.RoomCounts()}.", this);
                throw;
            }

            Debug.Log($"Palace floor {Floor}, seed {Seed}: {rooms.Count} rooms. {Layout.RoomCounts()}.", this);
            Bounds envelope = new(rooms[0].transform.position, Vector3.zero);
            foreach (var room in rooms) envelope.Encapsulate(room.transform.position);
            envelope.Expand(new Vector3(gridSpacing.x, 0f, gridSpacing.y));
            PlacePlayer(rooms[0], rooms[0].transform.position, envelope);
        }

        void GenerateBossFloor()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            RememberBossForTesting();
#endif
            Layout = PalaceDungeonGraph.BossArena();
            CreateFloorRoot();
            float northDoorOffset = startRoom.DoorwayCenter(0).z - startRoom.transform.position.z;
            Vector3 approach = bossRoom.transform.position;
            approach.z = bossRoom.DoorwayCenter(2).z - northDoorOffset - northSouthPassageLength;
            PalaceDungeonRoom preparationRoom = AddRoom(startRoom, Layout.Start, approach);
            bossRoom.Initialize(Layout.Boss, health, recoveryAmount, encounterWaves, Seed);
            bossRoom.gameObject.SetActive(true);
            rooms.Add(bossRoom);
            Connect(preparationRoom, bossRoom);

            Bounds envelope = preparationRoom.EntryBounds;
            envelope.Encapsulate(bossRoom.EntryBounds);
            PlacePlayer(preparationRoom, approach, envelope);
        }

        void CreateFloorRoot()
        {
            floorRoot = new GameObject($"Palace Floor {Floor}").transform;
            floorRoot.SetParent(transform, false);
        }

        PalaceDungeonRoom AddRoom(PalaceDungeonRoom prefab, PalaceDungeonGraph.Room node, Vector3 position)
        {
            var room = CreateRoom(prefab, node, position);
            rooms.Add(room);
            return room;
        }

        PalaceDungeonRoom CreateRoom(PalaceDungeonRoom prefab, PalaceDungeonGraph.Room node, Vector3 position)
        {
            PalaceDungeonRoom room = Instantiate(prefab, position, Quaternion.identity, floorRoot);
            room.name = $"{node.Id:00} {node.Type} ({node.Grid.x}, {node.Grid.y})";
            room.Initialize(node, health, recoveryAmount, encounterWaves, Seed, rewardChestPrefab, CurrentMonsterBalance, ShopSurcharge);
            if (node.Type == PalaceRoomType.Treasure)
                room.CreateTreasureAnchor(treasureChestAnchorOffset, treasureChestPrefab);
            else if (node.Type == PalaceRoomType.Trial) room.CreateTrialAltar(trialAltarPrefab, encounterWaves, Seed, executionerPrefab);
            return room;
        }

        void PlacePlayer(PalaceDungeonRoom room, Vector3 position, Bounds bounds)
        {
            Rect movementBounds = ToMovementBounds(bounds);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            testReturnBounds = movementBounds;
#endif
            MovePlayerIntoRoom(room, position, movementBounds);
            minimap.Initialize(this, health);
        }

        static Rect ToMovementBounds(Bounds bounds) =>
            Rect.MinMaxRect(bounds.min.x, bounds.min.z, bounds.max.x, bounds.max.z);

        void MovePlayerIntoRoom(PalaceDungeonRoom room, Vector3 position, Rect bounds)
        {
            player.PlaceInDungeon(position, bounds);
            Physics.SyncTransforms();
            Enter(room, true);
        }

        void CreatePortal()
        {
            var interaction = new GameObject("Floor portal interaction", typeof(SphereCollider));
            interaction.transform.SetParent(portalRoom.transform, false);
            portalRange = interaction.GetComponent<SphereCollider>();
            portalRange.isTrigger = true;
            portalRange.center = Vector3.up * .55f;
            portalRange.radius = 1.35f;
            if (floorPortalEffect != null)
                portalVisual = Instantiate(floorPortalEffect, interaction.transform);
        }

        bool CanUsePortal()
        {
            if (!isActiveAndEnabled || portalRange == null || Current != portalRoom || Current.InCombat ||
                player == null || !player.isActiveAndEnabled || health.IsDead || StorybookTransition.IsBusy)
                return false;

            Vector3 playerCenter = player.transform.position + Vector3.up * .55f;
            return (portalRange.ClosestPoint(playerCenter) - playerCenter).sqrMagnitude < .0001f;
        }

        void Update()
        {
            if (RelicInventoryPanel.BlocksGameplay) return;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (PalaceDeveloperMenu.BlocksGameplay) return;
#endif
            if (Keyboard.current?.fKey.wasPressedThisFrame != true || NpcDialogue.BlocksInteraction) return;
            if (shopPresentation.TryInteract(player, out var message, out var purchased))
            {
                if (message != null && (purchased != null || message != ChestResult))
                    ShowChestReward(message, shopPresentation.PurchaseFeedbackDuration);
                if (purchased != null)
                {
                    var kind = purchased.Kind switch
                    {
                        ShopProductKind.HealthOrb => PalaceChestReward.Health,
                        ShopProductKind.ManaOrb => PalaceChestReward.Mana,
                        _ => PalaceChestReward.Relic
                    };
                    var position = player.transform.position + Vector3.up * .45f;
                    if (rewardChestPrefab != null)
                        PalacePickupVisual.PlaySparkBurst(rewardChestPrefab.PickupSparks, position, player.transform,
                            PalacePickupVisual.Tint(kind));
                    var sound = shopPresentation.PurchaseSound;
                    if (sound != null) AudioSource.PlayClipAtPoint(sound, position);
                    else GameAudio.Play(Sfx.Purchase);
                }
                return;
            }
            if (CanUsePortal())
                StorybookTransition.TryBeginFloor(player, IntensifyPortal, AdvanceFloor);
            else if (!TryInteractWithTrialAltar() && !TryInteractWithTreasureChest())
                TryInteractWithChest();
        }

        bool TryInteractWithTrialAltar()
        {
            if (!CanUseRoomObject()) return false;
            if (Current.CanStartTrial) return Current.TrialAltar.TryInteract(player);
            if (!Current.TrialRewardAvailable || Current.TrialCrystal == null ||
                !Current.TrialCrystal.InRange(player.transform.position)) return false;
            if (health.SkillUpgradeCount >= 3) return TryGrantTrialFallback();
            if (!TryGetComponent(out TrialUpgradePanel menu)) menu = gameObject.AddComponent<TrialUpgradePanel>();
            return menu.Open(this, Current, health);
        }

        bool TryGrantTrialFallback()
        {
            var room = Current;
            if (!TryGetFloorRelicPrice(out int relicPrice) || !room.TryReserveTrialFallback()) return false;

            var relic = health.Relics.AcquireRandom(chestRewards.RegisteredRelics(), trialRewardRandom);
            if (relic != null)
                ShowChestReward($"동화 유물 획득: {relic.DisplayName}");
            else if (chestRewards.TryGrantLoot(new(PalaceChestReward.Fragments, relicPrice),
                         health, player, out string result))
                ShowChestReward(result);
            room.CompleteTrialReward();
            return true;
        }

        bool TryInteractWithTreasureChest()
        {
            var chest = Current?.TreasureChest;
            if (chest == null || !CanUseRoomObject()) return false;
            Vector3 position = player.transform.position;
            if (!chest.TryCollect(position, health, player, chestRewards, out string result) &&
                (!TryGetFloorRelicPrice(out int relicPrice) ||
                 !chest.TryOpen(position, Current, rewardChestPrefab, health.Relics, chestRewards.RegisteredRelics(),
                     treasureRandom, relicPrice, out result))) return false;
            if (result != null) ShowChestReward(result);
            return true;
        }

        bool CanUseRoomObject()
        {
            if (RelicInventoryPanel.BlocksGameplay) return false;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (PalaceDeveloperMenu.BlocksGameplay) return false;
#endif
            return Current != null && player != null && player.isActiveAndEnabled &&
                !health.IsDead && !StorybookTransition.IsBusy && !NpcDialogue.BlocksInteraction;
        }

        internal bool TryInteractWithChest()
        {
            if (!CanUseRoomObject()) return false;
            var chest = Current.RewardChest;
            Vector3 position = player.transform.position;
            var pickup = FindPickup(chest, position);
            if (pickup != null)
            {
                bool collected = pickup.TryCollect(position, health, player, chestRewards, out string result);
                if (result != null) ShowChestReward(result);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                if (collected) Debug.Log($"[Palace chest] collected {result}", this);
#endif
                return collected;
            }
            if (chest == null || !chest.CanOpen(position) || !Current.TryRewardDropPosition(position, out var drop)) return false;
            var reward = chestRewards.Roll(chestRandom);
            chest.BeginOpening(chestRewards.CreateLoot(reward, health, chestRandom), drop);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Debug.Log($"[Palace chest] {chestRewards.DescribeOdds()}, rolled {reward}", this);
#endif
            return true;
        }

        PalaceRewardPickup FindPickup(PalaceRewardChest chest, Vector3 position)
        {
            var pickup = chest != null ? chest.PickupInRange(position) : null;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (pickup == null) pickup = FindTestPickup(position);
#endif
            return pickup;
        }

        void ShowChestReward(string result, float duration = 2.4f)
        {
            chestResult = result;
            chestResultUntil = Time.unscaledTimeAsDouble + duration;
        }

        void IntensifyPortal()
        {
            if (portalVisual == null || !portalVisual.activeInHierarchy) return;
            portalVisual.transform.localScale *= 1.12f;
            foreach (var particles in portalVisual.GetComponentsInChildren<ParticleSystem>())
            {
                var main = particles.main;
                main.simulationSpeed *= 1.6f;
            }
        }

        void AdvanceFloor() => ReplaceFloor(Floor + 1);

        void ReplaceFloor(int floor)
        {
            CombatNumbers.Clear();
            player.CancelCurseDashForRoomChange();
            player.ClearWindstepUpgrade();
            shopPresentation.SetShop(null);
            chestResultUntil = 0d;
            Current = null;
            portalRoom = null;
            portalRange = null;
            portalVisual = null;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            testSpecialRooms.Clear();
            testSpecialReturnRoom = null;
#endif
            floorRoot.gameObject.SetActive(false);
            Destroy(floorRoot.gameObject);
            floorRoot = null;
            rooms.Clear();
            Floor = floor;
            GenerateFloor();
        }

        void Connect(PalaceDungeonRoom a, PalaceDungeonRoom b)
        {
            Vector2Int direction = b.Layout.Grid - a.Layout.Grid;
            int side = Array.IndexOf(Directions, direction);
            Vector3 first = a.DoorwayCenter(side);
            Vector3 last = b.DoorwayCenter((side + 2) % Directions.Length);
            var link = Instantiate(passage, (first + last) * .5f, Quaternion.LookRotation(last - first), floorRoot);
            link.name = $"Passage {a.Layout.Id:00}–{b.Layout.Id:00}";
            link.transform.localScale = new Vector3(1f, 1f, Vector3.Distance(first, last) + .12f);
        }

        void LateUpdate()
        {
            if (RelicInventoryPanel.BlocksGameplay) return;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (PalaceDeveloperMenu.BlocksGameplay) return;
#endif
            if (Current == null || player == null) return;
            Current.RefreshClear();
            if (Current.InCombat || !player.isActiveAndEnabled) return;

            foreach (var neighbor in Current.Layout.Neighbors)
            {
                var next = rooms[neighbor.Id];
                if (!next.Contains(player.transform.position)) continue;
                Enter(next);
                break;
            }
        }

        internal bool CanFastTravelTo(PalaceDungeonRoom room)
        {
            if (room == null || Current == null || room == Current || !rooms.Contains(room) ||
                Current.InCombat || health == null || health.IsDead || player == null || !player.isActiveAndEnabled)
                return false;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (InTestSpecialRoom) return false;
#endif
            return room.Layout.Type switch
            {
                PalaceRoomType.Start => true,
                PalaceRoomType.Combat => room.Cleared,
                PalaceRoomType.Trial => room.TrialCompleted,
                PalaceRoomType.Merchant or PalaceRoomType.Recovery or PalaceRoomType.Treasure or
                    PalaceRoomType.Portal => room.Visited,
                _ => false
            };
        }

        internal bool TryFastTravel(PalaceDungeonRoom room)
        {
            if (!CanFastTravelTo(room) || !player.TryGetComponent(out CharacterController body)) return false;
            Physics.SyncTransforms();
            Bounds bounds = room.EntryBounds;
            Vector3 center = new(bounds.center.x, room.transform.position.y, bounds.center.z);
            float margin = body.radius + body.skinWidth + .08f;
            for (int ring = 0; ring <= 5; ring++)
            for (int direction = 0; direction < (ring == 0 ? 1 : 8); direction++)
            {
                float angle = direction * Mathf.PI * .25f;
                var site = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (ring * .5f);
                if (Mathf.Abs(site.x - center.x) > bounds.extents.x - margin ||
                    Mathf.Abs(site.z - center.z) > bounds.extents.z - margin ||
                    !PalaceRoomWaves.IsSpawnPointFree(body, site, health)) continue;
                player.PlaceForFastTravel(site);
                Physics.SyncTransforms();
                Enter(room, true);
                return true;
            }
            return false;
        }

        void Enter(PalaceDungeonRoom room, bool snapCamera = false)
        {
            if (Current != room)
            {
                CombatNumbers.Clear();
                if (Current?.Layout.Type == PalaceRoomType.Merchant) chestResultUntil = 0d;
                player.CancelCurseDashForRoomChange();
                player.ClearWindstepUpgrade();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                if (!InTestSpecialRoom && !IsTemporaryTestRoom(room))
                    RemoveTestMonster();
#endif
            }
            Current = room;
            room.Enter();
            ShopPedestalRow shop = null;
            if (room.Layout.Type == PalaceRoomType.Merchant && room.TryGetComponent(out shop))
                shop.InitializeRelics(Seed, room.Layout.Id, chestRewards.RegisteredRelics(), health.Relics);
            shopPresentation.SetShop(shop);
            if (room == bossRoom) bossHud.gameObject.SetActive(true);
            followCamera.SetDungeonRoom(room == bossRoom, snapCamera);
            minimap.UpdateDiscovery();
        }

        static string Signature(PalaceDungeonGraph layout)
        {
            var nodes = new List<string>();
            foreach (var room in layout.Rooms)
            {
                if (PalaceSpecialRooms.IsSpecial(room.Type)) continue;
                foreach (var neighbor in room.Neighbors)
                    if (neighbor.Id > room.Id && !PalaceSpecialRooms.IsSpecial(neighbor.Type))
                    {
                        string a = $"{room.Grid}/{room.Type}";
                        string b = $"{neighbor.Grid}/{neighbor.Type}";
                        nodes.Add(string.CompareOrdinal(a, b) < 0 ? a + b : b + a);
                    }
            }
            nodes.Sort(StringComparer.Ordinal);
            return string.Join("|", nodes);
        }
    }
}
