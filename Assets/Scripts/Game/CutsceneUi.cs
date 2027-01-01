using UnityEngine;
using UnityEngine.UI;
using Text = TMPro.TextMeshProUGUI;

namespace Lakpura
{
    /// <summary>The black bars, captions, fades and Skip button of a cut scene.</summary>
    public class CutsceneUi
    {
        const float BarHeight = 88f;
        readonly GameRoot root;
        readonly Image top, bottom, cover;
        readonly Text caption;
        readonly GameObject skip;
        float black;

        public CutsceneUi(GameRoot root, Transform canvas, Transform safe)
        {
            this.root = root;
            cover = Plain(canvas, "Fade");
            UiKit.Fill(cover);
            top = Plain(canvas, "Top black bar");
            bottom = Plain(canvas, "Bottom black bar");
            Bar(top, 1);
            Bar(bottom, 0);
            caption = UiKit.Label(bottom.transform, "", 25, TextAnchor.MiddleCenter, UiKit.Ink);
            UiKit.Place(caption, 0.5f, 0.5f, 0, 0, 1000, BarHeight - 8);
            var b = UiKit.MakeButton(safe, "Skip", 22, UiKit.Button, root.EndScene);
            UiKit.Place(b, 1, 1, -12, -12, 120, 62);
            skip = b.gameObject;
            Show(false);
        }

        static Image Plain(Transform parent, string name)
        {
            var i = UiKit.Group(parent, name).gameObject.AddComponent<Image>();
            i.color = Color.black;
            i.raycastTarget = false;
            return i;
        }

        static void Bar(Image i, float side)
        {
            var r = i.rectTransform;
            r.anchorMin = new Vector2(0, side); r.anchorMax = new Vector2(1, side); r.pivot = new Vector2(0.5f, side);
            r.anchoredPosition = Vector2.zero;
            r.sizeDelta = new Vector2(0, BarHeight);
        }

        /// <summary>'cut' hides the jump back to the game when the scene was skipped.</summary>
        public void Show(bool on, bool cut = false)
        {
            top.gameObject.SetActive(on);
            bottom.gameObject.SetActive(on);
            skip.SetActive(on);
            caption.text = "";
            black = on || cut ? 1f : 0f;
            Cover();
        }

        public void Update(float dt)
        {
            var s = root.Scene;
            if (s == null)
            {
                if (black > 0) { black = Mathf.Max(0, black - dt * 2f); Cover(); }
                return;
            }
            black = s.Black;
            Cover();
            var c = s.Caption;
            string text = c == null ? "" : string.IsNullOrEmpty(c.speaker) ? Texts.Get(c.text) : "<color=#CC8F2E><b>" + Texts.Get(c.speaker) + "</b></color>   " + Texts.Get(c.text);
            if (caption.text != text) caption.text = text;
        }

        void Cover()
        {
            cover.color = new Color(0, 0, 0, black);
            if (cover.gameObject.activeSelf != black > 0) cover.gameObject.SetActive(black > 0);
        }
    }
}
