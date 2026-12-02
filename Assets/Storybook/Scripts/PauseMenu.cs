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

        HongGildong player;
        PlayerHealth health;
        float previousTimeScale;
        bool confirmingQuit;
        Font font;
        GUIStyle title, buttonLabel;

        internal static bool BlocksGameplay => active != null || closedFrame == Time.frameCount;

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
        }

        void Resume()
        {
            if (active != this) return;
            active = null;
            closedFrame = Time.frameCount;
            confirmingQuit = false;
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

            const float width = 360f;
            const float height = 210f;
            float scale = Mathf.Min(1.4f, (Screen.width - 24f) / width, (Screen.height - 24f) / height);
            if (scale > 0f)
            {
                Vector3 offset = new((Screen.width - width * scale) * .5f, (Screen.height - height * scale) * .5f);
                GUI.matrix = Matrix4x4.TRS(offset, Quaternion.identity, new Vector3(scale, scale, 1f));
                RelicInventoryPanel.Frame(new Rect(0, 0, width, height), Gold, Panel);
                RelicInventoryPanel.Fill(new Rect(24, 72, width - 48, 1), Gold);
                GUI.Label(new Rect(24, 16, width - 48, 48), confirmingQuit ? "종료하시겠습니까?" : "일시정지", title);

                if (confirmingQuit)
                {
                    if (DrawButton(new Rect(24, 106, 150, 52), "종료")) QuitConfirmed();
                    if (DrawButton(new Rect(186, 106, 150, 52), "취소")) CancelQuit();
                }
                else
                {
                    if (DrawButton(new Rect(24, 91, 312, 46), "계속하기")) Resume();
                    if (DrawButton(new Rect(24, 146, 312, 46), "게임 종료")) RequestQuit();
                }
            }

            GUI.matrix = matrix;
            GUI.depth = depth;
        }

        bool DrawButton(Rect rect, string label)
        {
            bool hovered = rect.Contains(Event.current.mousePosition);
            RelicInventoryPanel.Frame(rect, Gold, hovered ? new Color(.23f, .18f, .23f) : Well);
            return GUI.Button(rect, label, buttonLabel);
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
        }
    }
}