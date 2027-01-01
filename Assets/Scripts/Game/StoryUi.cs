using System.Collections.Generic;
using System.Text;
using Lakpura.Sim;
using UnityEngine;
using UnityEngine.UI;
using Text = TMPro.TextMeshProUGUI;

namespace Lakpura
{
    /// <summary>The campaign's own screens: chapter intro, objective panel, dialogue and choices.</summary>
    public class StoryUi
    {
        readonly GameRoot root;
        readonly GameObject intro, talk;
        readonly Image objective, choice;
        readonly Text introTag, introTitle, introDate, introText, goal, progress, speaker, line;
        readonly RawImage portrait;
        readonly Button[] options = new Button[3];
        readonly Text[] optionText = new Text[3];
        readonly List<Progress> parts = new List<Progress>();
        readonly StringBuilder sb = new StringBuilder();
        DialogueDef shown;
        int lineIndex;

        /// <summary>A dialogue or a choice is on screen.</summary>
        public bool Talking { get { return talk.activeSelf || choice.gameObject.activeSelf; } }
        public bool IntroOpen { get { return intro.activeSelf; } }
        MissionRunner Run { get { return root.InGame ? root.Sim.Mission : null; } }

        public StoryUi(GameRoot root, Transform safe, Transform game)
        {
            this.root = root;

            objective = UiKit.Box(game, "Objective", UiKit.Panel, false);
            UiKit.Place(objective, 0, 1, 10, -64, 340, 92);
            goal = UiKit.Label(objective.transform, "", 19, TextAnchor.UpperLeft, UiKit.Ink, true);
            UiKit.Place(goal, 0, 1, 12, -7, 316, 50);
            progress = UiKit.Label(objective.transform, "", 18, TextAnchor.LowerLeft, UiKit.Accent, true);
            UiKit.Place(progress, 0, 0, 12, 6, 316, 24);

            // Dialogue. The whole screen is the "next" button, so there is nothing small to hit
            var cover = UiKit.MakeButton(safe, "", 10, new Color(0, 0, 0, 0.25f), NextLine);
            UiKit.Fill(cover, -200);
            talk = cover.gameObject;
            var box = UiKit.Box(cover.transform, "Dialogue", UiKit.Panel, false);
            UiKit.Place(box, 0.5f, 0, 0, 216, 860, 170);
            portrait = UiKit.Picture(box.transform, null);
            UiKit.Place(portrait, 0, 0.5f, 14, 0, 142, 142);
            speaker = UiKit.Label(box.transform, "", 24, TextAnchor.UpperLeft, UiKit.Accent, true);
            UiKit.Place(speaker, 0, 1, 172, -14, 660, 32);
            line = UiKit.Label(box.transform, "", 24, TextAnchor.UpperLeft, UiKit.Ink);
            UiKit.Place(line, 0, 1, 172, -50, 664, 90);
            UiKit.Place(UiKit.Label(box.transform, "Tap to go on", 16, TextAnchor.LowerRight, UiKit.Muted), 1, 0, -16, 8, 200, 24);

            choice = UiKit.Box(safe, "Choice", UiKit.Panel);
            UiKit.Place(choice, 0.5f, 0.5f, 0, 0, 620, 280);
            for (int i = 0; i < options.Length; i++)
            {
                int k = i;
                options[i] = UiKit.MakeButton(choice.transform, "", 22, UiKit.Button, () => { if (Run != null) Run.Choose(k); });
                UiKit.Place(options[i], 0.5f, 1, 0, -14 - i * 84, 580, 76);
                optionText[i] = UiKit.Label(options[i].transform, "", 22, TextAnchor.MiddleCenter, UiKit.Ink, true);
                UiKit.Fill(optionText[i], 6);
            }

            var back = UiKit.Box(safe, "Chapter intro", new Color(0.08f, 0.06f, 0.05f, 0.94f));
            UiKit.Fill(back, -200);
            intro = back.gameObject;
            var tagBox = UiKit.Box(back.transform, "Tag", UiKit.Accent, false);
            UiKit.Place(tagBox, 0.5f, 0.5f, 0, 230, 150, 36);
            introTag = UiKit.Label(tagBox.transform, "", 20, TextAnchor.MiddleCenter, new Color(0.12f, 0.08f, 0.05f), true);
            UiKit.Fill(introTag);
            introTitle = UiKit.Label(back.transform, "", 56, TextAnchor.MiddleCenter, UiKit.Ink, true);
            UiKit.Place(introTitle, 0.5f, 0.5f, 0, 165, 900, 70);
            introDate = UiKit.Label(back.transform, "", 21, TextAnchor.MiddleCenter, UiKit.Muted);
            UiKit.Place(introDate, 0.5f, 0.5f, 0, 112, 900, 30);
            introText = UiKit.Label(back.transform, "", 27, TextAnchor.MiddleCenter, UiKit.Ink);
            UiKit.Place(introText, 0.5f, 0.5f, 0, 0, 800, 180);
            UiKit.Place(UiKit.MakeButton(back.transform, "Begin", 26, UiKit.Good, CloseIntro), 0.5f, 0.5f, 0, -170, 280, 72);
            HideAll();
        }

        public void HideAll()
        {
            intro.SetActive(false);
            talk.SetActive(false);
            choice.gameObject.SetActive(false);
            objective.gameObject.SetActive(false);
            shown = null;
        }

        public void ShowIntro(MissionDef m)
        {
            introTag.text = Texts.Get(m.tag);
            introTitle.text = Texts.Get(m.title);
            introDate.text = Texts.Get(m.date);
            introText.text = Texts.Get(m.intro);
            intro.SetActive(true);
        }

        public void CloseIntro() { intro.SetActive(false); }

        public void NextLine()
        {
            if (shown == null || Run == null || root.Paused) return;
            if (++lineIndex < shown.lines.Length) { ShowLine(); return; }
            shown = null;
            Run.CloseDialogue();
        }

        void ShowLine()
        {
            var l = shown.lines[lineIndex];
            speaker.text = Texts.Get(l.speaker);
            line.text = Texts.Get(l.text);
            portrait.texture = Catalog.Get.Icon(l.portrait);
            portrait.enabled = portrait.texture != null;
        }

        public void Update()
        {
            var run = Run;
            bool on = run != null && !IntroOpen && root.Sim.Winner < 0;
            Show(objective.gameObject, on);
            var d = on ? run.Dialogue : null;
            if (d != null && shown != d) { shown = d; lineIndex = 0; ShowLine(); }
            Show(talk, d != null);
            bool choosing = on && run.Choosing;
            if (choosing && !choice.gameObject.activeSelf)
                for (int i = 0; i < options.Length; i++)
                {
                    bool used = i < run.Current.choices.Length;
                    options[i].gameObject.SetActive(used);
                    if (used) optionText[i].text = Texts.Get(run.Current.choices[i].text);
                }
            Show(choice.gameObject, choosing);
            if (!on) return;

            Set(goal, Texts.Get(run.Objective));
            run.GetProgress(parts);
            sb.Length = 0;
            foreach (var p in parts) sb.Append(sb.Length > 0 ? "    " : "").Append(Texts.Get("progress." + p.Key)).Append(' ').Append(p.Have).Append('/').Append(p.Need);
            Set(progress, sb.ToString());
        }

        static void Show(GameObject g, bool on) { if (g.activeSelf != on) g.SetActive(on); }
        static void Set(Text t, string s) { if (t.text != s) t.text = s; }
    }
}
