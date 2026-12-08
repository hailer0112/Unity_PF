using UnityEngine;
using UnityEngine.InputSystem;

namespace Storybook
{
    // Opens after the Dragon King's purification. F near it asks for confirmation, then returns to the archive.
    [DefaultExecutionOrder(-650)]
    internal sealed class ArchiveReturnPortal : MonoBehaviour
    {
        const float InteractionRange = 1.35f;
        static readonly Color Gold = new(.80f, .64f, .36f);
        static readonly Color Ink = new(.94f, .90f, .80f);
        static readonly Color Panel = new(.075f, .064f, .12f);
        static readonly Color Well = new(.105f, .093f, .16f);

        static ArchiveReturnPortal current, confirming;
        static int closedFrame = -1;

        HongGildong player;
        PlayerHealth health;
        float previousTimeScale;
        string failure;
        Font font;
        GUIStyle title, message, buttonLabel;

        internal static bool BlocksGameplay => confirming != null || closedFrame == Time.frameCount;
        internal static string ActivePrompt => current != null && confirming == null && current.CanInteract()
            ? "F - 서고로 귀환" : null;

        internal static ArchiveReturnPortal Open(GameObject effectPrefab, Vector3 position, Color tint, HongGildong player)
        {
            var root = new GameObject("Archive return portal");
            root.transform.position = position;
            if (effectPrefab != null) Tint(Instantiate(effectPrefab, root.transform), tint);
            var portal = root.AddComponent<ArchiveReturnPortal>();
            portal.player = player;
            portal.health = player != null ? player.GetComponent<PlayerHealth>() : null;
            current = portal;
            return portal;
        }

        static void Tint(GameObject visual, Color tint)
        {
            foreach (var particles in visual.GetComponentsInChildren<ParticleSystem>(true))
            {
                if (particles.gameObject.name == "Distortion") continue;
                var main = particles.main;
                Color color = tint;
                color.a = main.startColor.color.a;
                main.startColor = color;
            }
        }

        bool CanInteract()
        {
            if (player == null || !player.isActiveAndEnabled || (health != null && health.IsDead) ||
                StorybookTransition.IsBusy) return false;
            Vector3 offset = player.transform.position - transform.position;
            offset.y = 0f;
            return offset.sqrMagnitude <= InteractionRange * InteractionRange;
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (confirming == this)
            {
                if (keyboard.escapeKey.wasPressedThisFrame) Close();
                return;
            }

            if (!keyboard.fKey.wasPressedThisFrame || RelicInventoryPanel.BlocksGameplay ||
                NpcDialogue.BlocksInteraction || !CanInteract()) return;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (PalaceDeveloperMenu.BlocksGameplay) return;
#endif
            failure = null;
            previousTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            confirming = this;
            GameAudio.Play(Sfx.UiOpen);
        }

        void Close()
        {
            if (confirming != this) return;
            confirming = null;
            closedFrame = Time.frameCount;
            Time.timeScale = previousTimeScale;
        }

        void Confirm()
        {
            if (confirming != this) return;
            Close();
            if (!StorybookTransition.TryBegin(StorybookTransition.ArchiveScene, StorybookTransition.Reason.Purification, player))
            {
                // Keep the dialog open with the reason instead of silently doing nothing.
                failure = "서고로 이동할 수 없습니다.";
                previousTimeScale = Time.timeScale;
                Time.timeScale = 0f;
                confirming = this;
            }
        }

        void OnDisable() => Close();

        void OnDestroy()
        {
            if (current == this) current = null;
            if (font != null) Destroy(font);
        }

        void OnGUI()
        {
            if (confirming != this) return;
            if (title == null) InitializeStyles();

            Matrix4x4 matrix = GUI.matrix;
            int depth = GUI.depth;
            GUI.depth = -1100;
            GUI.matrix = Matrix4x4.identity;
            RelicInventoryPanel.Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(.018f, .013f, .033f, .78f));

            const float width = 380f;
            const float height = 210f;
            float scale = Mathf.Min(1.4f, (Screen.width - 24f) / width, (Screen.height - 24f) / height);
            if (scale > 0f)
            {
                Vector3 offset = new((Screen.width - width * scale) * .5f, (Screen.height - height * scale) * .5f);
                GUI.matrix = Matrix4x4.TRS(offset, Quaternion.identity, new Vector3(scale, scale, 1f));
                RelicInventoryPanel.Frame(new Rect(0, 0, width, height), Gold, Panel);
                GUI.Label(new Rect(24, 16, width - 48, 48), "서고로 귀환하시겠습니까?", title);
                RelicInventoryPanel.Fill(new Rect(24, 72, width - 48, 1), Gold);
                if (failure != null) GUI.Label(new Rect(24, 76, width - 48, 26), failure, message);
                if (DrawButton(new Rect(24, 112, 158, 56), "예")) Confirm();
                if (DrawButton(new Rect(198, 112, 158, 56), "아니오")) Close();
            }

            GUI.matrix = matrix;
            GUI.depth = depth;
        }

        bool DrawButton(Rect rect, string label)
        {
            bool hovered = rect.Contains(Event.current.mousePosition);
            RelicInventoryPanel.Frame(rect, Gold, hovered ? new Color(.23f, .18f, .23f) : Well);
            bool clicked = GUI.Button(rect, label, buttonLabel);
            if (clicked) GameAudio.Play(Sfx.UiSelect);
            return clicked;
        }

        void InitializeStyles()
        {
            font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Noto Sans CJK KR", "Apple SD Gothic Neo" }, 18);
            title = new GUIStyle(GUI.skin.label) { font = font, fontSize = 24, alignment = TextAnchor.MiddleCenter };
            title.normal.textColor = Ink;
            message = new GUIStyle(title) { fontSize = 15 };
            message.normal.textColor = new Color(1f, .55f, .5f);
            buttonLabel = new GUIStyle(GUIStyle.none) { font = font, fontSize = 20, alignment = TextAnchor.MiddleCenter };
            buttonLabel.normal.textColor = Ink;
            buttonLabel.hover.textColor = Ink;
            buttonLabel.active.textColor = Ink;
        }
    }
}
