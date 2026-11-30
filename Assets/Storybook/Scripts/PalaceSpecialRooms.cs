using System;
using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace Storybook
{
    [Serializable]
    internal sealed class PalaceSpecialRooms
    {
        [Serializable]
        internal sealed class Entry
        {
            [SerializeField] PalaceRoomType type;
            [SerializeField] bool active = true;
            [SerializeField, Min(0)] int weight = 1;
            [SerializeField] PalaceDungeonRoom prefab;

            internal PalaceRoomType Type => type;
            internal bool Active => active;
            internal int Weight => weight;
            internal PalaceDungeonRoom Prefab => prefab;

            internal Entry(PalaceRoomType type) => this.type = type;
        }

        const int MaximumPerFloor = 3;
        [SerializeField, Range(1, MaximumPerFloor)] int minimum = 1;
        [SerializeField, Range(1, MaximumPerFloor)] int maximum = MaximumPerFloor;
        [SerializeField] Entry[] entries =
        {
            new(PalaceRoomType.Recovery), new(PalaceRoomType.Merchant),
            new(PalaceRoomType.Treasure), new(PalaceRoomType.Trial)
        };

        internal static bool IsSpecial(PalaceRoomType type) => Enum.IsDefined(typeof(PalaceRoomType), type) &&
            type is not (PalaceRoomType.Start or PalaceRoomType.Combat or PalaceRoomType.Portal or PalaceRoomType.Boss);

        internal string ConfigurationError(bool checkPrefabContents = true)
        {
            if (minimum < 1 || maximum < minimum || maximum > MaximumPerFloor)
                return $"Special room counts require 1 <= minimum <= maximum <= {MaximumPerFloor}.";
            if (entries == null) return "The special room list is missing.";

            var types = new HashSet<PalaceRoomType>();
            int eligible = 0;
            long totalWeight = 0;
            foreach (var entry in entries)
            {
                if (entry == null || !IsSpecial(entry.Type) || !types.Add(entry.Type))
                    return "Special room types must be valid and unique.";
                if (entry.Weight < 0) return $"Special room {entry.Type} has a negative weight.";
                if (!entry.Active || entry.Weight == 0) continue;
                if (entry.Prefab == null) return $"Special room {entry.Type} needs a room prefab.";
                if (checkPrefabContents && entry.Type is (PalaceRoomType.Treasure or PalaceRoomType.Trial) &&
                    !entry.Prefab.IsEmptySpecialRoomTemplate)
                    return $"The {entry.Type} room prefab must have no encounter, recovery fountain or shop.";
                eligible++;
                totalWeight += entry.Weight;
            }
            if (maximum > eligible) return "The special room maximum exceeds the active types with positive weight.";
            if (totalWeight > int.MaxValue) return "The total special room weight is too large.";
            return null;
        }

        internal PalaceDungeonRoom PrefabFor(PalaceRoomType type) =>
            entries == null ? null : Array.Find(entries, entry => entry != null && entry.Type == type)?.Prefab;

        internal IReadOnlyList<PalaceRoomType> Select(Random random)
        {
            string error = ConfigurationError();
            if (error != null) throw new InvalidOperationException(error);

            var available = new List<Entry>(entries.Length);
            foreach (var entry in entries)
                if (entry.Active && entry.Weight > 0) available.Add(entry);

            int count = random.Next(minimum, maximum + 1);
            var selected = new List<PalaceRoomType>(count);

            while (selected.Count < count)
            {
                int total = 0;
                foreach (var entry in available) total += entry.Weight;
                int roll = random.Next(total);
                for (int index = 0; index < available.Count; index++)
                {
                    var entry = available[index];
                    roll -= entry.Weight;
                    if (roll >= 0) continue;
                    selected.Add(entry.Type);
                    available.RemoveAt(index);
                    break;
                }
            }
            return selected;
        }
    }
}
