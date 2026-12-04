#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Storybook
{
    internal enum TestMonsterKind { Crab, Archer, Turtle, Pufferfish }

    public sealed partial class PalaceDungeon
    {
        [SerializeField] RelicSummonRow relicSummonRowPrefab;

        internal RelicSummonRow RelicSummonRowPrefab => relicSummonRowPrefab;
        internal IEnumerable<FairyTaleRelic> TestRelicCatalog => chestRewards.RegisteredRelics();

        internal bool TestRewardChest() => Current != null && Current.EnsureRewardChest();

        internal string TestChestReward(PalaceChestReward reward) =>
            health == null || health.IsDead ? "살아 있는 플레이어가 필요합니다." :
            chestRewards.Grant(reward, health, player, new System.Random());

        internal string TestRelic(string relicId, bool spawn)
        {
            var relic = chestRewards.FindRelic(relicId);
            if (relic == null) return "보상 목록에 해당 유물이 없습니다.";
            if (health == null || health.IsDead) return "살아 있는 플레이어가 필요합니다.";
            if (spawn) return SpawnTestPickup(new(PalaceChestReward.Relic, relic: relic));
            string blocked = RelicAcquireBlockReason(relic);
            if (blocked != null) return blocked;
            return health.Relics.TryAcquire(relic) ? $"동화 유물 획득: {relic.DisplayName}" : "유물을 획득할 수 없습니다.";
        }

        internal string RelicAcquireBlockReason(FairyTaleRelic relic)
        {
            if (health == null || health.IsDead) return "살아 있는 플레이어가 필요합니다.";
            if (health.Relics.Contains(relic.Id)) return "이미 보유한 유물입니다.";
            return health.Relics.IsFull ? FairyTaleRelicInventory.FullPrompt : null;
        }

        internal string TestBloodTemptationPoison()
        {
            if (chestRewards.FindRelic(BloodTemptationRelic.RelicId) is not BloodTemptationRelic relic ||
                !health.Relics.Contains(relic.Id)) return "핏빛 유혹을 먼저 획득하세요.";

            var target = testMonster;
            if (target == null || !target.CanTakeDamage)
            {
                if (Current == null) return "현재 방에 중독시킬 대상이 없습니다.";
                float closest = float.PositiveInfinity;
                foreach (var monster in Current.GetComponentsInChildren<MonsterHealth>())
                {
                    if (!monster.CanTakeDamage) continue;
                    float distance = (player.transform.position - monster.transform.position).sqrMagnitude;
                    if (distance >= closest) continue;
                    target = monster;
                    closest = distance;
                }
                if (closest == float.PositiveInfinity) return "현재 방에 중독시킬 대상이 없습니다.";
            }

            relic.ForcePoisonForTesting(health, target);
            return $"중독 적용 · 현재 HP {target.CurrentHP:0.##} · 틱당 {target.GetComponent<BloodTemptationPoison>().TickDamage:0.##} 피해";
        }

        internal string TestRewardPickup(PalaceChestReward reward)
            => SpawnTestPickup(chestRewards.CreateLoot(reward, health, new System.Random()));

        string SpawnTestPickup(PalaceChestLoot loot)
        {
            if (Current == null || rewardChestPrefab == null || health.IsDead) return "보상을 생성할 수 없습니다.";
            testPickups.RemoveAll(pickup => pickup == null);
            Vector3 center = player.transform.position;
            center.y = Current.transform.position.y;
            Vector3 direction = Quaternion.Euler(0f, testPickups.Count * 72f, 0f) * Vector3.back;
            Predicate<Vector3> canPlace = null;
            if (loot.Kind == PalaceChestReward.Relic)
            {
                Physics.SyncTransforms();
                canPlace = candidate => CanPlaceTestPickup(center, candidate);
            }
            if (!Current.TryRewardDropPosition(center, center + direction, out var position, canPlace))
                return "보상을 놓을 수 있는 위치가 없습니다.";

            var pickup = rewardChestPrefab.SpawnReward(Current.transform, position, loot);
            pickup.PreventDuplicateRelicForTesting();
            testPickups.Add(pickup);
            return "바닥 보상 생성 · " + loot.Prompt.Split('\n')[0];
        }

        bool CanPlaceTestPickup(Vector3 center, Vector3 candidate)
        {
            foreach (var pickup in testPickups)
                if (pickup.transform.parent == Current.transform &&
                    PalaceRewardPickup.IsNear(candidate, pickup.transform.position, .4f))
                    return false;

            Vector3 offset = candidate - center;
            foreach (var hit in Physics.SphereCastAll(center + Vector3.up * .32f, .20f, offset.normalized,
                offset.magnitude, ~0, QueryTriggerInteraction.Ignore))
                if (hit.collider.GetComponentInParent<PlayerHealth>() != health)
                    return false;
            return true;
        }

        PalaceRewardPickup FindTestPickup(Vector3 position)
        {
            PalaceRewardPickup nearest = null;
            float distance = float.PositiveInfinity;
            foreach (var pickup in testPickups)
            {
                if (pickup == null || pickup.transform.parent != Current.transform || !pickup.CanCollect(position))
                    continue;
                float sqrDistance = (pickup.transform.position - position).sqrMagnitude;
                if (sqrDistance >= distance) continue;
                nearest = pickup;
                distance = sqrDistance;
            }
            return nearest;
        }

        internal string TestRelicLimit()
        {
            var inventory = new FairyTaleRelicInventory(health);
            var probes = new FairyTaleRelic[FairyTaleRelicInventory.Capacity + 1];
            try
            {
                bool passed = true;
                for (int i = 0; i < probes.Length; i++)
                {
                    probes[i] = FairyTaleRelic.CreateForTesting($"test-relic-{i}");
                    passed &= inventory.TryAcquire(probes[i]) == (i < FairyTaleRelicInventory.Capacity);
                    passed &= !inventory.TryAcquire(probes[i]);
                }
                passed &= inventory.SelectRandom(probes, new System.Random(0)) == null;
                return passed ? "유물 중복 차단 및 6개 한도 검증 통과" : "유물 보유 한도 검증 실패";
            }
            finally
            {
                foreach (var probe in probes)
                    if (probe != null) Destroy(probe);
            }
        }

        internal string TestChestOdds()
        {
            const int samples = 10000;
            var random = new System.Random();
            var results = new int[4];
            for (int i = 0; i < samples; i++) results[(int)chestRewards.Roll(random)]++;
            return $"{chestRewards.DescribeOdds()} | {samples} rolls: {string.Join("/", results)}";
        }

        PalaceDungeonRoom testBossTemplate;
        GameObject testMonsterRoot;
        MonsterHealth testMonster;
        readonly List<PalaceRewardPickup> testPickups = new();
        TestMonsterKind testMonsterKind;
        readonly Dictionary<PalaceRoomType, PalaceDungeonRoom> testSpecialRooms = new();
        PalaceDungeonRoom testSpecialReturnRoom;
        Vector3 testSpecialReturnPosition;
        Rect testReturnBounds;

        static bool IsTemporaryTestRoom(PalaceDungeonRoom room) => room != null && room.Layout.Id < 0;
        internal bool InTestSpecialRoom => IsTemporaryTestRoom(Current);
        internal bool CanResetTestTreasureChest => TreasureTestTarget()?.TreasureChest != null;

        internal bool CanSpawnTestMonster => !IsBossFloor &&
            (Current?.Layout.Type is PalaceRoomType.Start or PalaceRoomType.Combat);

        internal bool TestFloor(int floor)
        {
            if (floor < 1 || floor > LastRegularFloor + 1) throw new ArgumentOutOfRangeException(nameof(floor));
            return BeginTestTravel(() => ReplaceTestFloor(floor));
        }

        internal bool TestRoom(PalaceRoomType type)
        {
            if (type is PalaceRoomType.Treasure or PalaceRoomType.Trial) return TestSpecialRoomTravel(type);
            bool special = PalaceSpecialRooms.IsSpecial(type);
            int destinationFloor = type == PalaceRoomType.Boss ? LastRegularFloor + 1 : IsBossFloor ? 1 : Floor;
            PalaceDungeonRoom destination = destinationFloor == Floor ? FindTestRoom(type) : null;
            var source = InTestSpecialRoom ? testSpecialReturnRoom : Current;
            // Room travel must preserve the current floor, including any active encounter.
            if (special && destination == null ||
                destinationFloor == Floor && (destination == null || source.InCombat && destination != source))
                return false;
            return BeginTestTravel(() =>
            {
                if (destinationFloor != Floor)
                {
                    ReplaceTestFloor(destinationFloor);
                    destination = FindTestRoom(type);
                }
                else if (InTestSpecialRoom) RestoreTestSpecialReturn();
                if (destination == null) throw new InvalidOperationException($"Floor {Floor} has no {type} test room.");

                Vector3 position = TestArrival(destination);
                player.MoveToTestRoom(position);
                Physics.SyncTransforms();
                Enter(destination, true);
            });
        }

        bool TestSpecialRoomTravel(PalaceRoomType type)
        {
            if (Current == null || StorybookTransition.IsBusy || !player.isActiveAndEnabled) return false;
            var room = FindTestRoom(type);
            chestResultUntil = 0d;
            if (room != null)
            {
                if (InTestSpecialRoom) RestoreTestSpecialReturn();
                MovePlayerIntoRoom(room, TestArrival(room), testReturnBounds);
                return true;
            }
            if (!testSpecialRooms.TryGetValue(type, out room))
            {
                var prefab = specialRooms.PrefabFor(type) ?? startRoom;
                if (prefab == null || !prefab.IsEmptySpecialRoomTemplate ||
                    (type == PalaceRoomType.Treasure && treasureChestPrefab == null)) return false;
                // Keep this room outside the floor's footprint and out of its graph and room list.
                var node = new PalaceDungeonGraph.Room(-1, type, Vector2Int.zero, 0);
                var direction = type == PalaceRoomType.Trial ? Vector3.back : Vector3.forward;
                var position = rooms[0].transform.position + direction * FloorSpacing;
                room = CreateRoom(prefab, node, position);
                room.name = $"Developer {type} Room";
                testSpecialRooms.Add(type, room);
            }

            if (room == Current) return true;
            var previous = InTestSpecialRoom ? Current : null;
            if (previous == null)
            {
                testSpecialReturnRoom = Current;
                testSpecialReturnPosition = player.transform.position;
                testSpecialReturnPosition.y = Current.transform.position.y;
            }
            room.gameObject.SetActive(true);
            Physics.SyncTransforms();
            MovePlayerIntoRoom(room, TestArrival(room), ToMovementBounds(room.EntryBounds));
            if (previous != null) previous.gameObject.SetActive(false);
            return true;
        }

        internal bool ReturnFromTestSpecialRoom()
        {
            if (!InTestSpecialRoom || testSpecialReturnRoom == null ||
                StorybookTransition.IsBusy || !player.isActiveAndEnabled) return false;
            RestoreTestSpecialReturn();
            return true;
        }

        void RestoreTestSpecialReturn()
        {
            var temporary = Current;
            chestResultUntil = 0d;
            MovePlayerIntoRoom(testSpecialReturnRoom, testSpecialReturnPosition, testReturnBounds);
            testSpecialReturnRoom = null;
            temporary.gameObject.SetActive(false);
        }

        PalaceDungeonRoom TreasureTestTarget() => FindTestRoom(PalaceRoomType.Treasure) ??
            testSpecialRooms.GetValueOrDefault(PalaceRoomType.Treasure);

        internal bool ResetTestTreasureChest()
        {
            var target = TreasureTestTarget();
            if (target == null || target.TreasureChest == null || treasureChestPrefab == null) return false;
            target.ResetTreasureChestForTesting(treasureChestPrefab);
            chestResultUntil = 0d;
            return true;
        }

        PalaceDungeonRoom FindTestRoom(PalaceRoomType type) =>
            rooms.Find(room => room.Layout.Type == type && !room.Visited) ??
            rooms.Find(room => room.Layout.Type == type);

        static Vector3 TestArrival(PalaceDungeonRoom room)
        {
            Vector3 center = room.EntryBounds.center;
            center.y = room.transform.position.y;
            if (room.Recovery != null)
                return room.Recovery.transform.position + Vector3.back * .95f;
            if (room.Layout.Type == PalaceRoomType.Merchant) return center;
            if (room.TreasureChest != null && room.TryTreasureDropPosition(room.TreasureChest.transform,
                new Vector3(.48f, 0f, -.75f), out var treasureArrival)) return treasureArrival;

            foreach (var neighbor in room.Layout.Neighbors)
            {
                int side = Array.IndexOf(Directions, neighbor.Grid - room.Layout.Grid);
                Vector3 entrance = room.EntryBounds.ClosestPoint(room.DoorwayCenter(side));
                entrance.y = center.y;
                return Vector3.MoveTowards(entrance, center, 1.1f);
            }

            if (room.TrialAltar != null) return center + Vector3.back;
            return center;
        }

        bool BeginTestTravel(Action travel) => StorybookTransition.TryBeginFloor(player, () => { }, () =>
        {
            try { travel(); }
            catch (Exception error) { Debug.LogException(error, this); }
        });

        void ReplaceTestFloor(int floor)
        {
            RemoveTestMonster();
            if (IsBossFloor)
            {
                // This copy carries the scene's existing player references and pristine encounter state.
                var replacement = Instantiate(testBossTemplate, bossRoom.transform.position,
                    bossRoom.transform.rotation, transform);
                replacement.name = bossRoom.name;
                var encounter = replacement.GetComponentInChildren<DragonKingTridentSlam>(true);
                bossHud.BindTestArena(encounter);
                bossRoom.gameObject.SetActive(false);
                Destroy(bossRoom.gameObject);
                bossRoom = replacement;
            }
            ReplaceFloor(floor);
        }

        void RememberBossForTesting()
        {
            if (testBossTemplate != null) return;
            testBossTemplate = Instantiate(bossRoom, bossRoom.transform.position, bossRoom.transform.rotation, transform);
            testBossTemplate.name = "Inactive developer arena template";
        }

        internal bool SpawnTestMonster(TestMonsterKind kind)
        {
            if (!CanSpawnTestMonster)
                throw new InvalidOperationException("Choose a regular start or combat room before spawning an enemy.");
            if (testMonster != null && !testMonster.IsDead && testMonsterKind == kind) return false;
            var prefab = encounterWaves.GetTestPrefab(kind);
            Bounds bounds = Current.EntryBounds;
            if (!TryFindTestMonsterSite(prefab, bounds, out var site))
                throw new InvalidOperationException($"No free spawn point for {kind} inside {Current.name}.");

            RemoveTestMonster();
            testMonsterRoot = new GameObject("Developer test encounter");
            testMonsterRoot.transform.SetParent(Current.transform, false);
            testMonster = Instantiate(prefab, site + Vector3.up * .025f, Quaternion.identity, testMonsterRoot.transform);
            testMonster.ApplySpawnBalance(prefab.MaxHP, CurrentMonsterBalance);
            testMonsterKind = kind;
            testMonster.SetFragmentRecipient(health);
            testMonster.GetComponent<MonsterCombatAI>().ActivateInRoom(bounds);
            return true;
        }

        internal void SpawnExecutionerPreview()
        {
            if (!CanSpawnTestMonster || executionerPrefab == null)
                throw new InvalidOperationException("일반 시작방·전투방과 처형관 프리팹을 확인하세요.");
            if (!TryFindTestMonsterSite(executionerPrefab.GetComponent<CharacterController>(),
                Current.EntryBounds, out Vector3 site, 1.85f))
                throw new InvalidOperationException("처형관이 이동할 공간이 부족합니다.");

            RemoveTestMonster();
            testMonsterRoot = new GameObject("Developer executioner preview");
            testMonsterRoot.transform.SetParent(Current.transform, false);
            var preview = Instantiate(executionerPrefab, site + Vector3.up * .025f,
                Quaternion.identity, testMonsterRoot.transform);
            preview.GetComponent<MonsterHealth>().ApplySpawnBalance(0f, CurrentMonsterBalance, executioner: true);
            preview.GetComponent<PalaceExecutionerGroundSlam>().BeginEncounter(health, Current.EntryBounds);
        }

        bool TryFindTestMonsterSite(MonsterHealth prefab, Bounds bounds, out Vector3 site) =>
            TryFindTestMonsterSite(prefab.GetComponent<CharacterController>(), bounds, out site);

        bool TryFindTestMonsterSite(CharacterController body, Bounds bounds, out Vector3 site, float margin = .55f)
        {
            Physics.SyncTransforms();
            Vector3 center = bounds.center;
            center.y = Current.transform.position.y;
            // Prefer sites near the center so the encounter is visible immediately.
            for (int ring = 0; ring <= 3; ring++)
            for (int direction = 0; direction < 8; direction++)
            {
                float angle = direction * Mathf.PI / 4f;
                site = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (ring * .85f);
                if (Mathf.Abs(site.x - center.x) > bounds.extents.x - margin ||
                    Mathf.Abs(site.z - center.z) > bounds.extents.z - margin) continue;
                if (PalaceRoomWaves.IsSpawnPointFree(body, site, health)) return true;
            }
            site = default;
            return false;
        }

        internal void RemoveTestMonster()
        {
            if (testMonsterRoot == null) return;
            testMonsterRoot.SetActive(false);
            Destroy(testMonsterRoot);
            testMonsterRoot = null;
            testMonster = null;
        }
    }
}
#endif
