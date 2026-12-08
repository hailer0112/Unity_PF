using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Storybook
{
    [DefaultExecutionOrder(-700)]
    internal sealed class PauseMenu : MonoBehaviour
    {
        static readonly Color Gold = new(.80f, .64f, .36f);
        static readonly Color Ink = new(.94f, .90f, .80f);
        static readonly Color Panel = new(.075f, .064f, .12f);
        static readonly Color Well = new(.105f, .093f, .16f);
        static PauseMenu active;
        static int closedFrame = -1;

        const string VolumeKey = "settings.masterVolume";
        const float VolumeStep = .1f;

        HongGildong player;
        PlayerHealth health;
        float previousTimeScale;
        bool confirmingQuit, showingSettings;
        Font font;
        GUIStyle title, buttonLabel, rowLabel;
        Vector2Int[] resolutions;

        internal static bool BlocksGameplay => active != null || closedFrame == Time.frameCount;

        // The saved volume applies from the first scene, before the menu is ever opened.
        // Unity's standalone player already remembers the window mode and resolution itself.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void ApplySavedVolume() => AudioListener.volume = PlayerPrefs.GetFloat(VolumeKey, 1f);

        void Awake()
        {
            player = GetComponent<HongGildong>();
            health = GetComponent<PlayerHealth>();
        }

        void Update()
        {
            if (Keyboard.current?.escapeKey.wasPressedThisFrame != true) return;

            if (active == this)
            {
                if (confirmingQuit) CancelQuit();
                else if (showingSettings) showingSettings = false;
                else Resume();
                return;
            }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (PalaceDeveloperMenu.BlocksGameplay) return;
#endif
            if (active != null || RelicInventoryPanel.BlocksGameplay || !player.isActiveAndEnabled ||
                (health != null && health.IsDead) || StorybookTransition.IsBusy || NpcDialogue.BlocksInteraction)
                return;

            previousTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            active = this;
            GameAudio.Play(Sfx.UiOpen);
        }

        void Resume()
        {
            if (active != this) return;
            GameAudio.Play(Sfx.UiClose);
            active = null;
            closedFrame = Time.frameCount;
            confirmingQuit = false;
            showingSettings = false;
            Time.timeScale = previousTimeScale;
        }

        void RequestQuit() => confirmingQuit = true;
        void CancelQuit() => confirmingQuit = false;

        void QuitConfirmed()
        {
            if (active == this && confirmingQuit) Application.Quit();
        }

        void OnDisable() => Resume();

        void OnDestroy()
        {
            if (font != null) Destroy(font);
        }

        void OnGUI()
        {
            if (active != this) return;
            if (title == null) InitializeStyles();

            Matrix4x4 matrix = GUI.matrix;
            int depth = GUI.depth;
            GUI.depth = -1100;
            GUI.matrix = Matrix4x4.identity;
            RelicInventoryPanel.Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(.018f, .013f, .033f, .78f));

            float width = showingSettings ? 440f : 360f;
            float height = showingSettings ? 436f : confirmingQuit ? 210f : 265f;
            float scale = Mathf.Min(1.4f, (Screen.width - 24f) / width, (Screen.height - 24f) / height);
            if (scale > 0f)
            {
                Vector3 offset = new((Screen.width - width * scale) * .5f, (Screen.height - height * scale) * .5f);
                GUI.matrix = Matrix4x4.TRS(offset, Quaternion.identity, new Vector3(scale, scale, 1f));
                RelicInventoryPanel.Frame(new Rect(0, 0, width, height), Gold, Panel);
                RelicInventoryPanel.Fill(new Rect(24, 72, width - 48, 1), Gold);
                string heading = confirmingQuit ? "종료하시겠습니까?" : showingSettings ? "설정" : "일시정지";
                GUI.Label(new Rect(24, 16, width - 48, 48), heading, title);

                if (confirmingQuit)
                {
                    if (DrawButton(new Rect(24, 106, 150, 52), "종료")) QuitConfirmed();
                    if (DrawButton(new Rect(186, 106, 150, 52), "취소")) CancelQuit();
                }
                else if (showingSettings) DrawSettings(width);
                else
                {
                    if (DrawButton(new Rect(24, 91, 312, 46), "계속하기")) Resume();
                    if (DrawButton(new Rect(24, 146, 312, 46), "설정")) showingSettings = true;
                    if (DrawButton(new Rect(24, 201, 312, 46), "게임 종료")) RequestQuit();
                }
            }

            GUI.matrix = matrix;
            GUI.depth = depth;
        }

        bool DrawButton(Rect rect, string label, bool selected = false)
        {
            bool hovered = rect.Contains(Event.current.mousePosition);
            Color fill = selected ? new Color(.30f, .23f, .16f) : hovered ? new Color(.23f, .18f, .23f) : Well;
            RelicInventoryPanel.Frame(rect, Gold, fill);
            bool clicked = GUI.Button(rect, label, buttonLabel);
            if (clicked) GameAudio.Play(Sfx.UiSelect);
            return clicked;
        }

        void DrawSettings(float width)
        {
            const float labelX = 24f, controlX = 150f, controlWidth = 266f, rowHeight = 42f;

            float y = 92f;
            GUI.Label(new Rect(labelX, y, 120, rowHeight), "화면 모드", rowLabel);
            bool fullscreen = Screen.fullScreenMode != FullScreenMode.Windowed;
            if (DrawButton(new Rect(controlX, y, 128, rowHeight), "창 모드", !fullscreen) && fullscreen)
                Screen.fullScreenMode = FullScreenMode.Windowed;
            if (DrawButton(new Rect(controlX + 138, y, 128, rowHeight), "전체 화면", fullscreen) && !fullscreen)
                Screen.fullScreenMode = FullScreenMode.FullScreenWindow;

            y += 58f;
            GUI.Label(new Rect(labelX, y, 120, rowHeight), "해상도", rowLabel);
            var sizes = Resolutions();
            int current = NearestResolution(sizes);
            int step = DrawStepper(new Rect(controlX, y, controlWidth, rowHeight), $"{sizes[current].x} × {sizes[current].y}");
            if (step != 0)
            {
                var size = sizes[Mathf.Clamp(current + step, 0, sizes.Length - 1)];
                Screen.SetResolution(size.x, size.y, Screen.fullScreenMode);
            }

            y += 58f;
            GUI.Label(new Rect(labelX, y, 120, rowHeight), "전체 음량", rowLabel);
            float volume = AudioListener.volume;
            step = DrawStepper(new Rect(controlX, y, controlWidth, rowHeight), $"{Mathf.RoundToInt(volume * 100f)}%");
            if (step != 0)
            {
                AudioListener.volume = Mathf.Clamp01(Mathf.Round((volume + step * VolumeStep) * 10f) / 10f);
                PlayerPrefs.SetFloat(VolumeKey, AudioListener.volume);
                PlayerPrefs.Save();
            }

            y += 58f;
            GUI.Label(new Rect(labelX, y, 120, rowHeight), "배경음", rowLabel);
            step = DrawStepper(new Rect(controlX, y, controlWidth, rowHeight), $"{Mathf.RoundToInt(GameAudio.BgmVolume * 100f)}%");
            if (step != 0) GameAudio.SetBgmVolume(Mathf.Round((GameAudio.BgmVolume + step * VolumeStep) * 10f) / 10f);

            y += 58f;
            GUI.Label(new Rect(labelX, y, 120, rowHeight), "효과음", rowLabel);
            step = DrawStepper(new Rect(controlX, y, controlWidth, rowHeight), $"{Mathf.RoundToInt(GameAudio.SfxVolume * 100f)}%");
            if (step != 0) GameAudio.SetSfxVolume(Mathf.Round((GameAudio.SfxVolume + step * VolumeStep) * 10f) / 10f);

            if (DrawButton(new Rect(24, 378, width - 48, 40), "뒤로")) showingSettings = false;
        }

        int DrawStepper(Rect rect, string value)
        {
            int step = 0;
            if (DrawButton(new Rect(rect.x, rect.y, 44, rect.height), "◀")) step = -1;
            if (DrawButton(new Rect(rect.xMax - 44, rect.y, 44, rect.height), "▶")) step = 1;
            RelicInventoryPanel.Frame(new Rect(rect.x + 52, rect.y, rect.width - 104, rect.height), Gold, Panel);
            GUI.Label(new Rect(rect.x + 52, rect.y, rect.width - 104, rect.height), value, buttonLabel);
            return step;
        }

        Vector2Int[] Resolutions()
        {
            if (resolutions != null) return resolutions;
            var sizes = new System.Collections.Generic.SortedSet<Vector2Int>(
                Comparer<Vector2Int>.Create((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y)));
            foreach (var mode in Screen.resolutions)
                if (mode.width >= 1024 && mode.height >= 576) sizes.Add(new Vector2Int(mode.width, mode.height));
            if (sizes.Count == 0) sizes.Add(new Vector2Int(Screen.width, Screen.height));
            resolutions = new Vector2Int[sizes.Count];
            sizes.CopyTo(resolutions);
            return resolutions;
        }

        static int NearestResolution(Vector2Int[] sizes)
        {
            int best = 0;
            long bestDistance = long.MaxValue;
            for (int i = 0; i < sizes.Length; i++)
            {
                long dx = sizes[i].x - Screen.width, dy = sizes[i].y - Screen.height;
                long distance = dx * dx + dy * dy;
                if (distance < bestDistance) { best = i; bestDistance = distance; }
            }
            return best;
        }

        void InitializeStyles()
        {
            font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Noto Sans CJK KR", "Apple SD Gothic Neo" }, 18);
            title = new GUIStyle(GUI.skin.label) { font = font, fontSize = 24, alignment = TextAnchor.MiddleCenter };
            title.normal.textColor = Ink;
            buttonLabel = new GUIStyle(GUIStyle.none) { font = font, fontSize = 18, alignment = TextAnchor.MiddleCenter };
            buttonLabel.normal.textColor = Ink;
            buttonLabel.hover.textColor = Ink;
            buttonLabel.active.textColor = Ink;
            rowLabel = new GUIStyle(buttonLabel) { alignment = TextAnchor.MiddleLeft };
        }
    }
}