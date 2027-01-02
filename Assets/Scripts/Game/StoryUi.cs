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
        readonly GameObject intro, talk, ending;
        readonly Image objective, choice;
        readonly Text introTag, introTitle, introDate, introText, goal, progress, tasks, speaker, line, endingSpeaker, endingLine;
        readonly RawImage portrait, picture;
        LineDef[] slides;
        int slide;
        System.Action afterEnding;
        readonly Button[] options = new Button[3];
        readonly Text[] optionText = new Text[3];
        readonly List<Progress> parts = new List<Progress>();
        readonly StringBuilder sb = new StringBuilder();
        DialogueDef shown;
        readonly GameObject sides;
        readonly Text sidesTitle;
        readonly Button[] sideCards = new Button[2];
        readonly Text[] sideNames = new Text[2], sideTexts = new Text[2], sideWon = new Text[2];
        readonly RawImage[] sidePictures = new RawImage[2];
        MissionDef sidesOf;

        /// <summary>The player is asked which side to play.</summary>
        public bool ChoosingSide { get { return sides.activeSelf; } }
        int lineIndex;
        float tasksHeight;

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
            tasks = UiKit.Label(objective.transform, "", 16, TextAnchor.UpperLeft, UiKit.Ink);
            UiKit.Place(tasks, 0, 1, 12, -58, 320, 120);
            tasks.enableAutoSizing = false; // the panel grows with the list instead
            if (Texts.Language != "en") tasks.fontSize = 18;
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

            // Ending: a picture, a line of text, and the whole screen to tap on
            var last = UiKit.MakeButton(safe, "", 10, new Color(0.05f, 0.05f, 0.08f, 1f), NextSlide);
            UiKit.Fill(last, -200);
            ending = last.gameObject;
            picture = UiKit.Picture(last.transform, null);
            UiKit.Place(picture, 0.5f, 0.5f, 0, 95, 330, 330);
            endingSpeaker = UiKit.Label(last.transform, "", 24, TextAnchor.MiddleCenter, UiKit.Accent, true);
            UiKit.Place(endingSpeaker, 0.5f, 0.5f, 0, -100, 860, 32);
            endingLine = UiKit.Label(last.transform, "", 27, TextAnchor.UpperCenter, UiKit.Ink);
            UiKit.Place(endingLine, 0.5f, 0.5f, 0, -185, 860, 130);
            UiKit.Place(UiKit.Label(last.transform, "Tap to go on", 16, TextAnchor.LowerRight, UiKit.Muted), 1, 0, -220, 214, 200, 24);

            // Which side to play: two large cards
            var two = UiKit.Box(safe, "Sides", new Color(0.08f, 0.06f, 0.05f, 0.97f));
            UiKit.Fill(two, -200);
            sides = two.gameObject;
            sidesTitle = UiKit.Label(two.transform, "", 46, TextAnchor.MiddleCenter, UiKit.Ink, true);
            UiKit.Place(sidesTitle, 0.5f, 0.5f, 0, 290, 900, 60);
            UiKit.Place(UiKit.Label(two.transform, "Whose side will you take? You can play the other one later", 21, TextAnchor.MiddleCenter, UiKit.Muted), 0.5f, 0.5f, 0, 242, 900, 30);
            for (int i = 0; i < 2; i++)
            {
                int k = i;
                var card = sideCards[i] = UiKit.MakeButton(two.transform, "", 10, UiKit.Button, () => { var m = sidesOf.sides[k].mission; HideSides(); root.StartMission(m); });
                UiKit.Place(card, 0.5f, 0.5f, i == 0 ? -235 : 235, -40, 440, 500);
                sidePictures[i] = UiKit.Picture(card.transform, null);
                UiKit.Place(sidePictures[i], 0.5f, 1, 0, -14, 230, 230);
                sideNames[i] = UiKit.Label(card.transform, "", 32, TextAnchor.MiddleCenter, UiKit.Accent, true);
                UiKit.Place(sideNames[i], 0.5f, 1, 0, -250, 400, 42);
                sideTexts[i] = UiKit.Label(card.transform, "", 21, TextAnchor.UpperCenter, UiKit.Ink);
                UiKit.Place(sideTexts[i], 0.5f, 1, 0, -300, 396, 150);
                sideWon[i] = UiKit.Label(card.transform, "You have played this side", 17, TextAnchor.MiddleCenter, new Color(0.62f, 0.9f, 0.52f));
                UiKit.Place(sideWon[i], 0.5f, 0, 0, 10, 400, 26);
            }
            UiKit.Place(UiKit.MakeButton(two.transform, "Back", 20, new Color(0.20f, 0.16f, 0.13f, 1f), HideSides), 0, 1, 224, -224, 110, 68);
            HideAll();
        }

        public void ShowSides(MissionDef chapter)
        {
            sidesOf = chapter;
            sidesTitle.text = Texts.Get(chapter.title);
            for (int i = 0; i < 2; i++)
            {
                var s = chapter.sides[i];
                sidePictures[i].texture = Catalog.Get.Icon(s.portrait);
                sideNames[i].text = Texts.Get(s.name);
                sideTexts[i].text = Texts.Get(s.text);
                sideWon[i].gameObject.SetActive(Lakpura.Story.Won(s.mission));
            }
            sides.transform.SetAsLastSibling(); // above the menu and the victory screen
            sides.SetActive(true);
        }

        public void HideSides() { sides.SetActive(false); }

        public void HideAll()
        {
            sides.SetActive(false);
            ending.SetActive(false);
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

        /// <summary>Shows the ending pictures one by one, then calls back.</summary>
        public void ShowEnding(MissionDef m, System.Action after)
        {
            slides = m.ending;
            slide = 0;
            afterEnding = after;
            ending.SetActive(true);
            ShowSlide();
        }

        public void NextSlide()
        {
            if (++slide < slides.Length) { ShowSlide(); return; }
            ending.SetActive(false);
            afterEnding();
        }

        void ShowSlide()
        {
            var s = slides[slide];
            // A drawing called Resources/Story/<text key>, such as ch2.end1, takes the place of the model's picture
            var drawing = Resources.Load<Texture2D>("Story/" + s.text);
            picture.texture = drawing != null ? drawing : Catalog.Get.Icon(s.portrait);
            picture.enabled = picture.texture != null;
            picture.rectTransform.sizeDelta = drawing != null ? new Vector2(330f * drawing.width / drawing.height, 330) : new Vector2(330, 330);
            endingSpeaker.text = Texts.Get(s.speaker);
            endingLine.text = Texts.Get(s.text);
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
            bool on = run != null && !IntroOpen && root.Scene == null && root.Sim.Winner < 0;
            Show(objective.gameObject, on);
            var d = on ? run.Dialogue : null;
            if (d != null && shown != d) { shown = d; lineIndex = 0; ShowLine(); }
            Show(talk, d != null);
            bool choosing = on && run.Choosing;
            if (choosing && !choice.gameObject.activeSelf)
            {
                UiKit.Place(choice, 0.5f, 0.5f, 0, 0, 620, 20 + run.Current.choices.Length * 84);
                for (int i = 0; i < options.Length; i++)
                {
                    bool used = i < run.Current.choices.Length;
                    options[i].gameObject.SetActive(used);
                    if (used) optionText[i].text = Texts.Get(run.Current.choices[i].text);
                }
            }
            Show(choice.gameObject, choosing);
            if (!on) return;

            Set(goal, Texts.Get(run.Objective));
            run.GetProgress(parts);
            sb.Length = 0;
            foreach (var p in parts) sb.Append(sb.Length > 0 ? "    " : "").Append(Texts.Get("progress." + p.Key)).Append(' ').Append(p.Have).Append('/').Append(p.Need);
            Set(progress, sb.ToString());

            var list = run.Current.tasks;
            sb.Length = 0;
            foreach (var t in list) sb.Append(run.TaskDone(t) ? "<color=#8FD07A>- " : "- ").Append(Texts.Get(t.objective)).Append(run.TaskDone(t) ? " (" + Texts.Ui("done") + ")</color>\n" : "\n");
            if (tasks.text != sb.ToString())
            {
                tasks.text = sb.ToString();
                tasksHeight = list.Length > 0 ? tasks.GetPreferredValues(tasks.text.TrimEnd('\n'), 320f, 1000f).y + 8f : 0f; // long ones take two lines
            }
            float height = 92f + tasksHeight;
            if (objective.rectTransform.sizeDelta.y != height) objective.rectTransform.sizeDelta = new Vector2(340f, height);
        }

        static void Show(GameObject g, bool on) { if (g.activeSelf != on) g.SetActive(on); }
        static void Set(Text t, string s) { if (t.text != s) t.text = s; }
    }
}
