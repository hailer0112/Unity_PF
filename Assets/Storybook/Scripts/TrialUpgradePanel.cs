using UnityEngine;
using UnityEngine.InputSystem;

namespace Storybook
{
    internal sealed class TrialUpgradePanel : MonoBehaviour
    {
        static readonly Color Gold = new(.80f, .64f, .36f);
        static readonly Color Ink = new(.94f, .90f, .80f);
        static readonly Color Panel = new(.075f, .064f, .12f);
        static readonly Color Well = new(.105f, .093f, .16f);
        static TrialUpgradePanel active;
        static int closedFrame = -1;
        internal static bool BlocksGameplay => active != null || closedFrame == Time.frameCount;

        PalaceDungeon dungeon;
        PalaceDungeonRoom room;
        PlayerHealth owner;
        TrialSkillUpgrade[] offers;
        float previousTimeScale;
        Font font;
        GUIStyle title, nameLabel, description, button;

        internal bool Open(PalaceDungeon source, PalaceDungeonRoom target, PlayerHealth health)
        {
            if (active != null) return false;
            offers = target.GetTrialUpgradeOffers();
            if (offers.Length == 0) return false;
            dungeon = source;
            room = target;
            owner = health;
            previousTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            active = this;
            GameAudio.Play(Sfx.UiOpen);
            return true;
        }

        void Update()
        {
            if (active != this) return;
            if (owner == null || owner.IsDead || room == null || dungeon.Current != room ||
                Keyboard.current?.escapeKey.wasPressedThisFrame == true) Close();
        }

        void Close()
        {
            if (active != this) return;
            active = null;
            closedFrame = Time.frameCount;
            Time.timeScale = previousTimeScale;
            room = null;
            owner = null;
            offers = null;
        }

        void OnDisable() => Close();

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
            GUI.depth = -1050;
            GUI.matrix = Matrix4x4.identity;
            RelicInventoryPanel.Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(.018f, .013f, .033f, .78f));

            const float width = 820f, height = 388f;
            float scale = Mathf.Min(1.6f, (Screen.width - 24f) / width, (Screen.height - 24f) / height);
            if (scale > 0f)
            {
                Vector3 offset = new((Screen.width - width * scale) * .5f, (Screen.height - height * scale) * .5f);
                GUI.matrix = Matrix4x4.TRS(offset, Quaternion.identity, new Vector3(scale, scale, 1f));
                DrawPanel(width, height);
            }

            GUI.matrix = matrix;
            GUI.depth = depth;
        }

        void DrawPanel(float width, float height)
        {
            RelicInventoryPanel.Frame(new Rect(0, 0, width, height), Gold, Panel);
            GUI.Label(new Rect(24, 12, width - 48, 50), "시련 극복", title);
            RelicInventoryPanel.Fill(new Rect(24, 65, width - 48, 1), Gold);
            for (int i = 0; i < offers.Length; i++)
            {
                var offer = offers[i];
                var card = new Rect(32 + i * 256, 82, 244, 258);
                bool hovered = card.Contains(Event.current.mousePosition);
                RelicInventoryPanel.Frame(card, hovered ? Gold : new Color(.39f, .30f, .31f), Well);
                GUI.Label(new Rect(card.x + 12, card.y + 9, 220, 26), offer.SkillLabel, description);
                RelicInventoryPanel.DrawIcon(offer.Icon, new Rect(card.center.x - 43, card.y + 38, 86, 86));
                GUI.Label(new Rect(card.x + 12, card.y + 125, 220, 32), offer.Name, nameLabel);
                GUI.Label(new Rect(card.x + 14, card.y + 160, 216, 49), offer.Description, description);
                var select = new Rect(card.x + 24, card.y + 211, 196, 33);
                RelicInventoryPanel.Frame(select, Gold, Panel);
                if (GUI.Button(select, "선택", button) && room.TryClaimTrialUpgrade(offer))
                {
                    GameAudio.Play(Sfx.UpgradeChosen);
                    Close();
                    return;
                }
            }
            GUI.Label(new Rect(24, 344, width - 48, 32), "ESC - 닫기", description);
        }

        void InitializeStyles()
        {
            font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Noto Sans CJK KR", "Apple SD Gothic Neo" }, 18);
            description = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter, wordWrap = true, fontSize = 15, normal = { textColor = Ink }
            };
            if (font != null) description.font = font;
            nameLabel = new GUIStyle(description) { fontSize = 21, fontStyle = FontStyle.Bold, normal = { textColor = Gold } };
            title = new GUIStyle(nameLabel) { fontSize = 29 };
            button = new GUIStyle(description) { fontStyle = FontStyle.Bold, hover = { textColor = Gold } };
        }
    }
}