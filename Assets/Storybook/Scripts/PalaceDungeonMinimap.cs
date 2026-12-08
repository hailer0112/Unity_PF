using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Storybook
{
    [System.Serializable]
    internal sealed class PalaceMinimapIcons
    {
        [System.Serializable]
        struct Entry
        {
            [SerializeField] PalaceRoomType type;
            [SerializeField] Sprite sprite;

            internal PalaceRoomType Type => type;
            internal Sprite Sprite => sprite;
        }

        [SerializeField] Entry[] entries = System.Array.Empty<Entry>();
        [SerializeField, Range(.1f, 1f)] float size = .78f;
        [SerializeField, Tooltip("Offset in minimap pixels, before HUD scaling.")] Vector2 offset;
        [SerializeField, Range(0f, 1f)] float completedBrightness = .78f;
        [SerializeField] Color completedTint = Color.white;
        [SerializeField] Shader shader;

        internal float Size => size;
        internal Vector2 Offset => offset;
        internal float CompletedBrightness => completedBrightness;
        internal Color CompletedTint => completedTint;
        internal Shader Shader => shader;

        internal Sprite Find(PalaceRoomType type)
        {
            foreach (var entry in entries)
                if (entry.Type == type) return entry.Sprite;
            return null;
        }
    }

    [DefaultExecutionOrder(-400)]
    public sealed class PalaceDungeonMinimap : MonoBehaviour
    {
        const float MapWidth = 198f;
        const float MapHeight = 186f;
        static readonly Rect LayoutArea = new(12f, 28f, MapWidth - 24f, MapHeight - 38f);
        static readonly Color Panel = new(.035f, .095f, .13f, .95f);
        static readonly Color Trim = new(.58f, .48f, .31f);
        static readonly Color Unvisited = new(.23f, .32f, .37f);
        static readonly Color Visited = new(.24f, .54f, .59f);
        static readonly Color Cleared = new(.24f, .63f, .47f);
        static readonly Color Current = new(.96f, .78f, .39f);
        static readonly Color Ink = new(.95f, .94f, .85f);

        readonly Dictionary<PalaceDungeonRoom, Rect> tiles = new();
        readonly HashSet<PalaceDungeonRoom> discoveredRooms = new();
        readonly HashSet<(int from, int to)> discoveredLinks = new();
        readonly List<(PalaceDungeonRoom first, PalaceDungeonRoom second, Rect line)> links = new();
        readonly Dictionary<PalaceDungeonRoom, (Texture2D texture, Rect uv, float aspect, bool completed)> icons = new();

        readonly Queue<(int amount, float expires)> fragmentGains = new();
        PlayerHealth fragmentOwner;
        HongGildongHud playerHud;
        PalaceDungeon dungeon;
        PalaceDungeonRoom currentRoom;
        Font font;
        Texture2D fragmentIcon;
        GUIStyle label, roomIcon, trialIcon, promptStyle;
        Material iconMaterial;
        int geometryWidth, geometryHeight;
        Vector2Int gridMin, gridMax;

        const float TravelFadeSeconds = .3f;
        static readonly Color TravelReady = new(.32f, .81f, .87f);
        static PalaceDungeonMinimap openMap;
        static int mapClosedFrame = -1;
        internal static bool FullMapBlocksGameplay => openMap != null || mapClosedFrame == Time.frameCount;
        float previousTimeScale;
        PalaceDungeonRoom travelTarget;
        double travelStarted;
        bool travelAttempted, travelSucceeded, travelFailed;

        internal void Initialize(PalaceDungeon owner, PlayerHealth playerHealth)
        {
            CloseFullMap();
            dungeon = owner;
            var settings = dungeon.MinimapIcons;
            if (iconMaterial == null && settings.Shader != null)
                iconMaterial = new Material(settings.Shader) { hideFlags = HideFlags.HideAndDontSave };
            if (iconMaterial != null)
            {
                iconMaterial.SetFloat("_CompletedBrightness", settings.CompletedBrightness);
                iconMaterial.SetColor("_CompletedTint", settings.CompletedTint);
            }
            if (fragmentOwner != playerHealth)
            {
                if (fragmentOwner != null) fragmentOwner.StoryFragmentsGained -= ShowFragmentGain;
                fragmentGains.Clear();
                fragmentOwner = playerHealth;
                playerHud = playerHealth != null ? playerHealth.GetComponent<HongGildongHud>() : null;
                if (fragmentOwner != null) fragmentOwner.StoryFragmentsGained += ShowFragmentGain;
            }
            ClearIcons();
            discoveredRooms.Clear();
            discoveredLinks.Clear();
            currentRoom = null;

            gridMin = gridMax = owner.Layout.Start.Grid;
            foreach (var room in owner.Rooms)
            {
                gridMin = Vector2Int.Min(gridMin, room.Layout.Grid);
                gridMax = Vector2Int.Max(gridMax, room.Layout.Grid);
                RegisterIcon(room);
            }
            RebuildGeometry(Screen.width, Screen.height, MapScale);
            UpdateDiscovery();
            if (roomIcon != null)
                trialIcon.fontSize = roomIcon.fontSize = IconSize;
        }

        void RebuildGeometry(int width, int height, float scale)
        {
            geometryWidth = width;
            geometryHeight = height;
            tiles.Clear();
            links.Clear();
            Vector2Int span = gridMax - gridMin + Vector2Int.one;
            float limit = Mathf.Min(LayoutArea.width / span.x, LayoutArea.height / span.y) * scale;
            int spacing = Mathf.Max(1, Mathf.Min(Mathf.RoundToInt(27f * scale), Mathf.FloorToInt(limit)));
            int stroke = Mathf.Max(1, Mathf.RoundToInt(2f * scale));
            // Match the stroke's parity so it can be centered on an integer pixel rectangle.
            int halfSteps = Mathf.RoundToInt((spacing * .7f - stroke) * .5f);
            int size = stroke + 2 * Mathf.Clamp(halfSteps, 0, Mathf.Max(0, (spacing - stroke - 1) / 2));
            Vector2 center = MapBounds(width, scale).position + LayoutArea.center;
            Vector2 first = center * scale - ((Vector2)(span - Vector2Int.one) * spacing + Vector2.one * size) * .5f;
            first = new Vector2(Mathf.Round(first.x), Mathf.Round(first.y));
            foreach (var room in dungeon.Rooms)
            {
                Vector2Int grid = room.Layout.Grid;
                Vector2 position = first + new Vector2(grid.x - gridMin.x, gridMax.y - grid.y) * spacing;
                tiles.Add(room, new Rect(position, Vector2.one * size));
            }

            foreach (var room in dungeon.Rooms)
                foreach (var neighbor in room.Layout.Neighbors)
                {
                    if (neighbor.Id <= room.Layout.Id) continue;
                    var other = dungeon.Rooms[neighbor.Id];
                    Rect a = tiles[room], b = tiles[other];
                    Rect line;
                    if (a.x == b.x)
                    {
                        float from = Mathf.Min(a.yMax, b.yMax);
                        line = new Rect(a.center.x - stroke * .5f, from, stroke, Mathf.Max(a.yMin, b.yMin) - from);
                    }
                    else
                    {
                        float from = Mathf.Min(a.xMax, b.xMax);
                        line = new Rect(from, a.center.y - stroke * .5f, Mathf.Max(a.xMin, b.xMin) - from, stroke);
                    }
                    links.Add((room, other, FromPixels(line, scale)));
                }
            foreach (var room in dungeon.Rooms)
                tiles[room] = FromPixels(tiles[room], scale);
        }

        public bool IsVisible(PalaceDungeonRoom room) => room != null &&
            (room == currentRoom || discoveredRooms.Contains(room));

        void Update() => UpdateFullMap();

        void LateUpdate()
        {
            UpdateDiscovery();
            while (fragmentGains.Count > 0 && fragmentGains.Peek().expires <= Time.unscaledTime)
                fragmentGains.Dequeue();
        }

        void ShowFragmentGain(int amount)
        {
            if (fragmentGains.Count >= 4) fragmentGains.Dequeue();
            fragmentGains.Enqueue((amount, Time.unscaledTime + 1.5f));
        }

        internal void UpdateDiscovery()
        {
            if (dungeon == null || dungeon.Current == null || currentRoom == dungeon.Current) return;
            currentRoom = dungeon.Current;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (dungeon.InTestSpecialRoom)
            {
                RegisterIcon(currentRoom);
                return;
            }
#endif
            discoveredRooms.Add(currentRoom);
            foreach (var neighbor in currentRoom.Layout.Neighbors)
            {
                discoveredRooms.Add(dungeon.Rooms[neighbor.Id]);
                discoveredLinks.Add(LinkKey(currentRoom.Layout.Id, neighbor.Id));
            }
        }

        static (int, int) LinkKey(int a, int b) => a < b ? (a, b) : (b, a);

        void RegisterIcon(PalaceDungeonRoom room)
        {
            if (icons.ContainsKey(room)) return;
            var sprite = dungeon.MinimapIcons.Find(room.Layout.Type);
            if (sprite == null) return;
            var texture = sprite.texture;
            Rect source = sprite.textureRect;
            var uv = new Rect(source.x / texture.width, source.y / texture.height,
                source.width / texture.width, source.height / texture.height);
            icons.Add(room, (texture, uv, source.width / source.height, room.ServiceCompleted));
            room.ServiceChanged += RefreshIcon;
        }

        void RefreshIcon(PalaceDungeonRoom room)
        {
            if (!icons.TryGetValue(room, out var icon)) return;
            icon.completed = room.ServiceCompleted;
            icons[room] = icon;
        }

        void ClearIcons()
        {
            foreach (var room in icons.Keys)
                room.ServiceChanged -= RefreshIcon;
            icons.Clear();
        }

        static float HudScale => Mathf.Clamp(Mathf.Min(Screen.width / 1280f, Screen.height / 720f), .50f, 2f);
        static float MapScale => Mathf.Min(HudScale, Screen.width * .21f / (MapWidth + 18f));
        int IconSize => currentRoom != null && tiles.TryGetValue(currentRoom, out var tile)
            ? Mathf.Clamp(Mathf.FloorToInt(tile.width * .76f), 8, 12) : 12;
        static Rect MapBounds(int width, float scale) => new(width / scale - MapWidth - 18f, 18f, MapWidth, MapHeight);
        static Rect FromPixels(Rect rect, float scale) => new(rect.position / scale, rect.size / scale);

        internal Rect ScreenBounds
        {
            get
            {
                float scale = MapScale;
                float bottom = 18f + MapHeight + (fragmentOwner == null ? 0f : 42f + 19f * fragmentGains.Count);
                return Rect.MinMaxRect(Screen.width - (MapWidth + 18f) * scale, Screen.height - bottom * scale,
                    Screen.width - 18f * scale, Screen.height - 18f * scale);
            }
        }

        void UpdateFullMap()
        {
            var keys = Keyboard.current;
            if (openMap == this)
            {
                if (fragmentOwner == null || fragmentOwner.IsDead || StorybookTransition.IsBusy)
                {
                    CloseFullMap();
                    return;
                }
                if (travelTarget != null)
                {
                    double elapsed = Time.unscaledTimeAsDouble - travelStarted;
                    if (!travelAttempted && elapsed >= TravelFadeSeconds * .5f)
                    {
                        travelAttempted = true;
                        travelSucceeded = dungeon.TryFastTravel(travelTarget);
                        if (travelSucceeded) UpdateDiscovery();
                    }
                    if (elapsed >= TravelFadeSeconds)
                    {
                        travelTarget = null;
                        if (travelSucceeded) CloseFullMap();
                        else travelFailed = true;
                    }
                    return;
                }

                if (keys?.mKey.wasPressedThisFrame == true || keys?.escapeKey.wasPressedThisFrame == true)
                    CloseFullMap();
                return;
            }

            if (keys?.mKey.wasPressedThisFrame != true || keys.escapeKey.wasPressedThisFrame ||
                currentRoom == null || fragmentOwner == null || fragmentOwner.IsDead ||
                RelicInventoryPanel.BlocksGameplay || StorybookTransition.IsBusy || NpcDialogue.BlocksInteraction)
                return;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (PalaceDeveloperMenu.BlocksGameplay || dungeon.InTestSpecialRoom) return;
#endif
            previousTimeScale = Time.timeScale;
            openMap = this;
            travelFailed = travelSucceeded = false;
            Time.timeScale = 0f;
            GameAudio.Play(Sfx.MapOpen);
        }

        void CloseFullMap()
        {
            if (openMap != this) return;
            if (travelTarget == null && !travelSucceeded) GameAudio.Play(Sfx.MapClose);
            openMap = null;
            travelTarget = null;
            mapClosedFrame = Time.frameCount;
            Time.timeScale = previousTimeScale;
        }

        void DrawFullMap()
        {
            var evt = Event.current;
            if (evt.type != EventType.Repaint && evt.type != EventType.MouseDown) return;
            if (label == null) InitializeStyles();
            float mapScale = MapScale;
            if (geometryWidth != Screen.width || geometryHeight != Screen.height)
            {
                RebuildGeometry(Screen.width, Screen.height, mapScale);
                roomIcon.fontSize = trialIcon.fontSize = IconSize;
            }

            Rect map = MapBounds(Screen.width, mapScale);
            float zoom = Mathf.Min(Screen.width * .85f / MapWidth, Screen.height * .86f / (MapHeight + 24f));
            Vector2 screenOrigin = new((Screen.width - map.width * zoom) * .5f,
                (Screen.height - (map.height + 24f) * zoom) * .5f);
            Vector2 mouseScreen = Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.negativeInfinity;
            mouseScreen.y = Screen.height - mouseScreen.y;
            Vector2 pointer = map.position + (mouseScreen - screenOrigin) / zoom;

            if (evt.type == EventType.MouseDown)
            {
                if (evt.button == 0 && travelTarget == null)
                {
                    foreach (var (room, tile) in tiles)
                    {
                        if (!tile.Contains(pointer) || !IsVisible(room) || !dungeon.CanFastTravelTo(room)) continue;
                        travelTarget = room;
                        travelStarted = Time.unscaledTimeAsDouble;
                        travelAttempted = travelSucceeded = travelFailed = false;
                        GameAudio.Play(Sfx.FastTravel);
                        break;
                    }
                }
                evt.Use();
                return;
            }

            Matrix4x4 previousMatrix = GUI.matrix;
            Color previousColor = GUI.color;
            int previousDepth = GUI.depth;
            GUI.depth = -100;
            GUI.matrix = Matrix4x4.identity;
            if (travelSucceeded && travelTarget != null)
            {
                float progress = (float)(Time.unscaledTimeAsDouble - travelStarted) / TravelFadeSeconds;
                Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0f, 0f, 0f,
                    1f - Mathf.InverseLerp(.5f, 1f, progress)));
                GUI.depth = previousDepth;
                GUI.color = previousColor;
                GUI.matrix = previousMatrix;
                return;
            }
            Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0f, 0f, 0f, .76f));
            Vector2 offset = screenOrigin - map.position * zoom;
            GUI.matrix = Matrix4x4.TRS(offset, Quaternion.identity, new Vector3(zoom, zoom, 1f));
            Fill(new Rect(map.x, map.y, map.width, map.height + 24f), Trim);
            Fill(new Rect(map.x + 1f, map.y + 1f, map.width - 2f, map.height + 22f), Panel);
            GUI.Label(new Rect(map.x, map.y + 5f, map.width, 20f),
                dungeon.IsBossFloor ? "용왕 구역 지도" : $"용궁 · {dungeon.Floor}구역 지도", label);

            // Like the minimap, only rooms seen from a visited room (and their links) are revealed.
            foreach (var (first, second, line) in links)
            {
                if (!discoveredLinks.Contains(LinkKey(first.Layout.Id, second.Layout.Id))) continue;
                Fill(line, first.Visited && second.Visited ? Visited : Unvisited);
            }
            foreach (var (room, tile) in tiles)
            {
                if (!IsVisible(room)) continue;
                bool available = dungeon.CanFastTravelTo(room);
                Color? border = available ? (tile.Contains(pointer) ? Ink : TravelReady) : null;
                DrawRoomTile(room, tile, border);
            }

            string status = currentRoom.InCombat ? "전투 중에는 이동할 수 없습니다."
                : travelFailed ? "안전한 이동 위치를 찾을 수 없습니다."
                : "금색 현재 위치 · 청록색 빠른 이동";
            GUI.Label(new Rect(map.x, map.yMax - 2f, map.width, 12f), status, roomIcon);
            GUI.Label(new Rect(map.x, map.yMax + 10f, map.width, 12f), "좌클릭 이동 · M / ESC 닫기", roomIcon);

            GUI.matrix = Matrix4x4.identity;
            if (travelTarget != null)
            {
                float progress = Mathf.Clamp01((float)(Time.unscaledTimeAsDouble - travelStarted) / TravelFadeSeconds);
                float opacity = travelAttempted ? 1f - Mathf.InverseLerp(.5f, 1f, progress) : Mathf.Clamp01(progress * 2f);
                Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0f, 0f, 0f, opacity));
            }
            GUI.depth = previousDepth;
            GUI.color = previousColor;
            GUI.matrix = previousMatrix;
        }

        void OnDisable() => CloseFullMap();

        void OnGUI()
        {
            if (openMap == this)
            {
                DrawFullMap();
                return;
            }
            if (Event.current.type != EventType.Repaint || currentRoom == null || StorybookTransition.IsBusy ||
                (currentRoom.Layout.Type == PalaceRoomType.Boss && currentRoom.Cleared))
                return;
            if (label == null) InitializeStyles();
            float scale = HudScale;
            Matrix4x4 matrix = GUI.matrix;
            Color tint = GUI.color;
            float width = Screen.width / scale;
            float height = Screen.height / scale;

            // Keep the same top-right anchor through room changes, including the boss room.
            float mapScale = MapScale;
            if (geometryWidth != Screen.width || geometryHeight != Screen.height)
            {
                RebuildGeometry(Screen.width, Screen.height, mapScale);
                roomIcon.fontSize = trialIcon.fontSize = IconSize;
            }
            GUI.matrix = Matrix4x4.Scale(new Vector3(mapScale, mapScale, 1f));
            Rect map = MapBounds(Screen.width, mapScale);
            DrawMap(map);
            DrawFragments(map);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            var recovery = currentRoom.Recovery;
            string prompt = ArchiveReturnPortal.ActivePrompt ?? dungeon.PortalPrompt ?? (recovery != null ? recovery.Prompt : null) ?? dungeon.ChestPrompt ?? dungeon.TrialAltarPrompt;
            float hudTop = playerHud != null ? playerHud.SkillRowTop / scale : 104f;
            float bottom = height - hudTop - 13f;
            if (prompt != null) bottom = DrawMessage(width, bottom, prompt, prompt.Contains('\n') ? 620f : 390f) - 8f;
            if (dungeon.ChestResult is string result) DrawMessage(width, bottom, result, 420f);

            GUI.color = tint;
            GUI.matrix = matrix;
        }

        float DrawMessage(float screenWidth, float bottom, string message, float preferredWidth)
        {
            float width = Mathf.Min(preferredWidth, screenWidth - 24f);
            float height = Mathf.Ceil(promptStyle.CalcHeight(new GUIContent(message), width - 4f)) + 4f;
            var bounds = new Rect((screenWidth - width) * .5f, bottom - height, width, height);
            Fill(bounds, Trim);
            var inside = new Rect(bounds.x + 2, bounds.y + 2, bounds.width - 4, bounds.height - 4);
            Fill(inside, Panel);
            GUI.Label(inside, message, promptStyle);
            return bounds.yMin;
        }

        void InitializeStyles()
        {
            font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Noto Sans CJK KR" }, 16);
            label = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                normal = { textColor = Ink }
            };
            if (font != null) label.font = font;
            roomIcon = new GUIStyle(label) { padding = new RectOffset(), clipping = TextClipping.Clip,
                fontSize = IconSize };
            trialIcon = new GUIStyle(roomIcon) { normal = { textColor = new Color(1f, .37f, .34f) } };
            promptStyle = new GUIStyle(label)
            {
                fontSize = 17,
                wordWrap = true,
                padding = new RectOffset(15, 15, 9, 9)
            };
            fragmentIcon = Resources.Load<Texture2D>("StoryFragment");
        }

        void DrawMap(Rect bounds)
        {
            Fill(bounds, Trim);
            Fill(new Rect(bounds.x + 2, bounds.y + 2, bounds.width - 4, bounds.height - 4), Panel);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (dungeon.InTestSpecialRoom)
            {
                string title = currentRoom.Layout.Type == PalaceRoomType.Trial ? "시련방 테스트" : "보물방 테스트";
                GUI.Label(new Rect(bounds.x, bounds.y + 3, bounds.width, 22), title, label);
                Vector2 center = bounds.position + LayoutArea.center;
                DrawRoomTile(currentRoom, new Rect(center - Vector2.one * 9f, Vector2.one * 18f));
                return;
            }
#endif
            GUI.Label(new Rect(bounds.x, bounds.y + 3, bounds.width, 22), dungeon.IsBossFloor ? "용왕 구역" : $"용궁 · {dungeon.Floor}구역", label);

            foreach (var (first, second, line) in links)
            {
                if (!discoveredLinks.Contains(LinkKey(first.Layout.Id, second.Layout.Id))) continue;
                Fill(line, first.Visited && second.Visited ? Visited : Unvisited);
            }

            foreach (var (room, tile) in tiles)
                if (IsVisible(room)) DrawRoomTile(room, tile);
        }

        void DrawRoomTile(PalaceDungeonRoom room, Rect tile, Color? borderOverride = null)
        {
            bool active = room == currentRoom;
            Fill(tile, borderOverride ?? (active ? Current : room.Cleared ? Cleared : room.Visited ? Visited : Unvisited));
            float border = Mathf.Min(2f, tile.width * .22f);
            var inside = new Rect(tile.x + border, tile.y + border, tile.width - 2f * border,
                tile.height - 2f * border);
            Fill(inside, Panel);

            if (icons.TryGetValue(room, out var image))
                DrawSpecialIcon(tile, inside, image.texture, image.uv, image.aspect, image.completed);
            else
            {
                string icon = room.Layout.Type switch
                {
                    PalaceRoomType.Start => "◆",
                    PalaceRoomType.Boss => "♛",
                    PalaceRoomType.Portal => "◎",
                    PalaceRoomType.Recovery => room.RewardUsed ? "·" : "+",
                    PalaceRoomType.Merchant => "상",
                    PalaceRoomType.Treasure => "보",
                    PalaceRoomType.Trial => "!",
                    _ => room.Cleared ? "·" : ""
                };
                if (tile.width >= 8f && !string.IsNullOrEmpty(icon))
                    GUI.Label(tile, icon, room.Layout.Type == PalaceRoomType.Trial ? trialIcon : roomIcon);
            }

            if (active)
            {
                float size = Mathf.Clamp(tile.width * .25f, 2f, 5f);
                Fill(new Rect(tile.xMax - size, tile.yMin, size, size), Ink);
            }
        }

        void DrawSpecialIcon(Rect tile, Rect inside, Texture2D texture, Rect uv, float aspect, bool completed)
        {
            var settings = dungeon.MinimapIcons;
            float maxSize = Mathf.Min(tile.width * settings.Size, inside.width, inside.height);
            var size = aspect >= 1f ? new Vector2(maxSize, maxSize / aspect) : new Vector2(maxSize * aspect, maxSize);
            Vector2 center = inside.center + settings.Offset;
            float x = Mathf.Clamp(center.x - size.x * .5f, inside.xMin, inside.xMax - size.x);
            float y = Mathf.Clamp(center.y - size.y * .5f, inside.yMin, inside.yMax - size.y);
            var rect = new Rect(x, y, size.x, size.y);
            if (iconMaterial == null)
            {
                GUI.DrawTextureWithTexCoords(rect, texture, uv);
                return;
            }

            Graphics.DrawTexture(rect, texture, uv, 0, 0, 0, 0, completed ? Color.white : Color.black, iconMaterial);
        }

        void DrawFragments(Rect map)
        {
            if (fragmentOwner == null) return;
            Rect panel = new(map.x, map.yMax + 6f, map.width, 34f);
            Fill(panel, Trim);
            Fill(new Rect(panel.x + 1f, panel.y + 1f, panel.width - 2f, panel.height - 2f), Panel);
            if (fragmentIcon != null)
                GUI.DrawTexture(new Rect(panel.x + 7f, panel.y + 1f, 32f, 32f), fragmentIcon, ScaleMode.ScaleToFit);
            GUI.Label(new Rect(panel.x + 39f, panel.y, panel.width - 45f, panel.height),
                $"이야기 파편  {fragmentOwner.StoryFragments:N0}", label);

            float y = panel.yMax + 2f;
            foreach (var gain in fragmentGains)
            {
                var gainRect = new Rect(map.xMax - 68f, y, 68f, 19f);
                Fill(gainRect, Panel);
                GUI.Label(gainRect, $"+{gain.amount}", label);
                y += gainRect.height;
            }
        }

        static void Fill(Rect rect, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        void OnDestroy()
        {
            ClearIcons();
            if (iconMaterial != null) Destroy(iconMaterial);
            if (fragmentOwner != null) fragmentOwner.StoryFragmentsGained -= ShowFragmentGain;
            if (font != null) Destroy(font);
        }
    }
}
