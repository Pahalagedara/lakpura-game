using System;
using System.Collections.Generic;
using Lakpura.Sim;
using UnityEngine;
using UnityEngine.UI;
using Text = TMPro.TextMeshProUGUI;

namespace Lakpura
{
    /// <summary>All menus and in-game controls.</summary>
    public class Hud
    {
        class ActionButton
        {
            public string Key = ""; // its English name on one line
            public Button Button;
            public Image Back, Inside, Strip; // Inside leaves only a rim of Back; Strip is the dark ground under the cost
            public RawImage Icon;
            public Text Name, Cost;
            public Action Click;
            public Func<bool> Ready;
        }

        /// <summary>A picture in a ring, with its name on a tag below.</summary>
        class RoundButton
        {
            public Button Button;
            public Image Rim, Face;
            public Transform Inside; // where the picture goes
            public Text Name;
        }

        readonly GameRoot root;
        readonly Canvas canvas;
        readonly RectTransform safe, game;
        readonly Text[] stock = new Text[3];
        readonly Text population, age, toast, title, details, idleText, endTitle, endStats, lessonTitle, lessonStats, wonTitle, wonStats, lostStats;
        readonly Image toastBox, info, actions, progressBack, progressFill;
        readonly CircleGraphic circle;
        readonly GameObject menu, pause, end, chapterWon, lessonWon, missionLost, closeButton, exit;
        readonly RoundButton select, idle, armyButton;
        readonly ArrowGraphic arrow; // shows which button to press in a lesson
        readonly Minimap minimap;
        public readonly StoryUi Story;
        readonly CutsceneUi sceneUi;
        readonly KingdomsUi kingdoms;
        readonly RoundButton kingdomsButton;
        readonly RawImage ownFlag;
        Text day;          // which day or night it is, in Four Kingdoms
        Image speech;      // what the old villager says
        Text speechText;
        bool cityPage;     // the second page of things to build, in Four Kingdoms
        static readonly string[] Scoldings = { "Hey! That was a mother!", "Who will feed the little one now? You?", "I will tell your mother about this!", "Would you like somebody to hunt your mother?", "Eat your rice, and leave the mothers alone!" };
        Button continueButton, storyButton, realmButton, battleButton, learnButton, exitButton, settingsButton;
        Image mainPage, storyPage, settingsPage, learnPage, realmPage;
        Button realmGo, realmNew;
        readonly Button[] lessons = new Button[Lakpura.Story.Lessons.Length];
        StoryMap storyMap;
        Text soundLabel;
        readonly CanvasGroup infoGroup, actionsGroup;
        readonly List<ActionButton> buttons = new List<ActionButton>();
        float toastTime, refreshTimer;
        bool dirty = true;
        Rect lastSafe;

        const float ButtonSize = 100f, Gap = 6f;

        public Hud(GameRoot root)
        {
            this.root = root;
            canvas = UiKit.Canvas();
            circle = UiKit.Group(canvas.transform, "Selection circle").gameObject.AddComponent<CircleGraphic>();
            circle.color = new Color(0.6f, 1f, 0.5f, 0.2f);
            circle.raycastTarget = false;
            var under = UiKit.Group(canvas.transform, "Cut scene");
            UiKit.Fill(under);
            safe = UiKit.Group(canvas.transform, "Safe area");
            UiKit.Fill(safe);
            game = UiKit.Group(safe, "Game");
            UiKit.Fill(game);

            sceneUi = new CutsceneUi(root, under, safe);

            // Top bar
            var top = UiKit.Box(game, "Top bar", UiKit.Panel);
            UiKit.Place(top, 0, 1, 10, -8, 640, 50);
            for (int i = 0; i < 3; i++)
            {
                UiKit.Place(UiKit.Picture(top.transform, Catalog.NodeIcon((ResKind)i)), 0, 0.5f, 8 + i * 118, 0, 42, 42);
                stock[i] = UiKit.Label(top.transform, "0", 24, TextAnchor.MiddleLeft, UiKit.Ink, true);
                UiKit.Place(stock[i], 0, 0.5f, 54 + i * 118, 0, 70, 40);
            }
            UiKit.Place(UiKit.Picture(top.transform, Catalog.UnitIcon(UnitType.Villager)), 0, 0.5f, 364, 0, 42, 42);
            population = UiKit.Label(top.transform, "", 24, TextAnchor.MiddleLeft, UiKit.Ink, true);
            UiKit.Place(population, 0, 0.5f, 408, 0, 90, 40);
            age = UiKit.Label(top.transform, "", 19, TextAnchor.MiddleRight, UiKit.Muted);
            UiKit.Place(age, 1, 0.5f, -14, 0, 135, 40);
            day = UiKit.Label(top.transform, "", 15, TextAnchor.MiddleRight, UiKit.Accent);
            UiKit.Place(day, 1, 0.5f, -14, -13, 135, 22);

            var menuButton = MakeRound("Menu", 80, 1, 1, -54, -50, () => root.SetPaused(true));
            for (int i = 0; i < 3; i++) UiKit.Place(UiKit.Box(menuButton.Inside, "Bar", UiKit.Ink, false), 0.5f, 0.5f, 0, 18 - i * 12, 34, 7);

            var army = armyButton = MakeRound("Army", 80, 1, 1, -146, -50, root.SelectArmy);
            AddPicture(army, UnitType.Elephant, 0, 5, 76);

            idle = MakeRound("Idle", 80, 1, 1, -238, -50, root.SelectIdle);
            AddPicture(idle, UnitType.Villager, 0, 6, 66);
            var badge = UiKit.Disc(idle.Button.transform, "How many", UiKit.Accent);
            UiKit.Place(badge, 1, 1, 4, 4, 32, 32);
            idleText = UiKit.Label(badge.transform, "", 19, TextAnchor.MiddleCenter, new Color(0.12f, 0.08f, 0.05f), true);
            UiKit.Fill(idleText);

            kingdomsButton = MakeRound("Kingdoms", 80, 1, 1, -330, -50, () => kingdoms.Show(!kingdoms.Open));
            ((RectTransform)kingdomsButton.Name.transform.parent).sizeDelta = new Vector2(88, 24);
            ownFlag = UiKit.Picture(kingdomsButton.Inside, null);
            UiKit.Place(ownFlag, 0.5f, 0.5f, 0, 5, 54, 54);

            // Minimap
            var mapBack = UiKit.Disc(game, "Minimap back", new Color(0.13f, 0.10f, 0.08f, 1f));
            var mr = UiKit.Place(mapBack, 0, 0, 0, 0, 212, 212);
            mr.pivot = new Vector2(0.5f, 0.5f);
            mr.anchoredPosition = new Vector2(118, 118);
            mr.localRotation = Quaternion.Euler(0, 0, 45);
            var hole = UiKit.Disc(mapBack.transform, "Minimap hole", Color.white);
            UiKit.Fill(hole, 6);
            hole.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var pic = UiKit.Picture(hole.transform, null);
            pic.raycastTarget = true;
            UiKit.Fill(pic);
            minimap = pic.gameObject.AddComponent<Minimap>();
            minimap.Init(root);

            // Circle select: round like what it draws, with soldiers in a ring
            select = MakeRound("Select", 92, 0, 0, 58, 284, ToggleCircle);
            var ring = UiKit.Group(select.Inside, "Ring").gameObject.AddComponent<CircleGraphic>();
            ring.color = new Color(0.6f, 1f, 0.5f, 0.16f);
            ring.raycastTarget = false;
            UiKit.Fill(ring, 7);
            AddPicture(select, UnitType.Archer, -14, 9, 58);
            AddPicture(select, UnitType.Spearman, 11, 6, 72);

            // Selection details
            info = UiKit.Box(game, "Info", UiKit.Panel);
            UiKit.Place(info, 0, 0, 246, 10, 330, 118);
            title = UiKit.Label(info.transform, "", 23, TextAnchor.UpperLeft, UiKit.Ink, true);
            UiKit.Place(title, 0, 1, 14, -8, 260, 30);
            details = UiKit.Label(info.transform, "", 17, TextAnchor.UpperLeft, UiKit.Muted);
            UiKit.Place(details, 0, 1, 14, -38, 304, 48);
            progressBack = UiKit.Box(info.transform, "Progress", new Color(0, 0, 0, 0.5f), false);
            UiKit.Place(progressBack, 0, 0, 14, 9, 302, 14);
            progressFill = UiKit.Box(progressBack.transform, "Fill", UiKit.Accent, false);
            UiKit.Place(progressFill, 0, 0.5f, 0, 0, 0, 14);
            var close = UiKit.MakeButton(info.transform, "X", 20, UiKit.Button, root.ClearSelection);
            UiKit.Place(close, 1, 1, -6, -6, 42, 38);
            closeButton = close.gameObject;

            // Actions
            actions = UiKit.Box(game, "Actions", UiKit.Panel);
            for (int i = 0; i < 15; i++) buttons.Add(MakeAction(actions.transform));
            infoGroup = info.gameObject.AddComponent<CanvasGroup>();
            actionsGroup = actions.gameObject.AddComponent<CanvasGroup>();

            kingdoms = new KingdomsUi(root, game);

            toastBox = UiKit.Box(safe, "Toast", UiKit.Panel, false);
            UiKit.Place(toastBox, 0.5f, 1, 0, -72, 560, Texts.Language == "en" ? 44 : 62);
            toast = UiKit.Label(toastBox.transform, "", 20, TextAnchor.MiddleCenter, UiKit.Ink);
            UiKit.Fill(toast, 4);
            toastBox.gameObject.SetActive(false);

            speech = UiKit.Box(game, "Speech", new Color(0.98f, 0.95f, 0.86f, 0.97f), false);
            UiKit.Place(speech, 0.5f, 0.5f, 0, 0, 300, 66);
            speech.rectTransform.pivot = new Vector2(0.5f, 0);
            speechText = UiKit.Label(speech.transform, "", 20, TextAnchor.MiddleCenter, new Color(0.18f, 0.12f, 0.08f), true);
            UiKit.Fill(speechText, 8);
            speech.gameObject.SetActive(false);

            arrow = UiKit.Group(game, "Arrow").gameObject.AddComponent<ArrowGraphic>();
            arrow.color = new Color(1f, 0.84f, 0.3f);
            arrow.raycastTarget = false;
            UiKit.Place(arrow, 0.5f, 0.5f, 0, 0, 46, 58);

            Story = new StoryUi(root, safe, game);
            menu = BuildMenu();
            pause = BuildDialog("Paused", out _, out _, ("Resume", UiKit.Good, () => root.SetPaused(false)), ("Restart", UiKit.Button, root.Restart), (root.Sfx.ModeName, UiKit.Button, NextSound), ("Quit to menu", UiKit.Button, root.ShowMenu));
            foreach (var t in pause.GetComponentsInChildren<Text>(true)) if (t.text == Texts.Ui(root.Sfx.ModeName)) soundLabel = t;
            missionLost = BuildDialog("Defeat", out _, out lostStats, ("Try this part again", UiKit.Good, root.ContinueMission), ("Start again", UiKit.Button, root.Restart), ("Main menu", UiKit.Button, root.ShowMenu));
            end = BuildDialog("", out endTitle, out endStats, ("Play again", UiKit.Good, root.Restart), ("Main menu", UiKit.Button, root.ShowMenu));
            chapterWon = BuildDialog("", out wonTitle, out wonStats, ("Next chapter", UiKit.Good, root.StartNextChapter), ("Play again", UiKit.Button, root.Restart), ("Main menu", UiKit.Button, root.ShowMenu));
            lessonWon = BuildDialog("", out lessonTitle, out lessonStats, ("Next lesson", UiKit.Good, root.StartNextChapter), ("Play again", UiKit.Button, root.Restart), ("Main menu", UiKit.Button, root.ShowMenu));
            exit = BuildDialog("Leave the game?", out _, out _, ("Stay", UiKit.Good, () => ShowExit(false)), ("Exit game", UiKit.Button, root.Quit));
            FitSafeArea();
        }

        /// <summary>x and y are its middle, measured from a corner of the screen.</summary>
        RoundButton MakeRound(string name, float size, float ax, float ay, float x, float y, Action click)
        {
            var r = new RoundButton { Button = UiKit.MakeButton(game, "", 16, UiKit.Accent, click) };
            var at = UiKit.Place(r.Button, ax, ay, 0, 0, size, size);
            at.pivot = new Vector2(0.5f, 0.5f); // it swells around its middle
            at.anchoredPosition = new Vector2(x, y);
            r.Button.name = name;
            r.Face = UiKit.Disc(at, "Face", UiKit.Button);
            UiKit.Fill(r.Face, 4);
            r.Inside = r.Face.transform;
            r.Rim = (Image)r.Button.targetGraphic;
            r.Rim.sprite = r.Face.sprite;
            r.Rim.type = Image.Type.Simple;
            var tag = UiKit.Box(at, "Name", new Color(0.10f, 0.07f, 0.05f, 0.92f), false);
            UiKit.Place(tag, 0.5f, 0, 0, -6, size - 16, 24);
            r.Name = UiKit.Label(tag.transform, name, 16, TextAnchor.MiddleCenter, UiKit.Ink, true);
            UiKit.Fill(r.Name);
            return r;
        }

        static void AddPicture(RoundButton b, UnitType who, float x, float y, float size)
        {
            UiKit.Place(UiKit.Picture(b.Inside, Catalog.UnitIcon(who)), 0.5f, 0.5f, x, y, size, size);
        }

        ActionButton MakeAction(Transform parent)
        {
            var a = new ActionButton();
            a.Button = UiKit.MakeButton(parent, "", 18, UiKit.Button, () => { if (a.Click != null) a.Click(); });
            a.Back = (Image)a.Button.targetGraphic;
            a.Inside = UiKit.Box(a.Button.transform, "Inside", UiKit.Button, false);
            UiKit.Fill(a.Inside, 4);
            a.Icon = UiKit.Picture(a.Button.transform, null);
            UiKit.Place(a.Icon, 0.5f, 1, 0, -4, 54, 54);
            a.Name = UiKit.Label(a.Button.transform, "", 15, TextAnchor.MiddleCenter, UiKit.Ink, true);
            a.Strip = UiKit.Box(a.Button.transform, "Cost", new Color(0.10f, 0.07f, 0.05f, 0.85f), false);
            UiKit.Place(a.Strip, 0.5f, 0, 0, 4, ButtonSize - 8, 20);
            a.Cost = UiKit.Label(a.Strip.transform, "", 14, TextAnchor.MiddleCenter, UiKit.Muted, true);
            UiKit.Fill(a.Cost);
            return a;
        }

        const int MenuWidth = 560;

        /// <summary>The main menu is four pages: where to go, which chapter, the lessons, the settings.</summary>
        GameObject BuildMenu()
        {
            var back = UiKit.Box(safe, "Menu", new Color(0.08f, 0.06f, 0.05f, 0.62f));
            UiKit.Fill(back, -200);

            mainPage = UiKit.Box(back.transform, "Main page", UiKit.Panel);
            UiKit.Place(UiKit.Label(mainPage.transform, "LAKPURA", 58, TextAnchor.MiddleCenter, UiKit.Accent, true), 0.5f, 1, 0, -18, 500, 70);
            continueButton = Choice(mainPage.transform, "Continue", "", UiKit.Good, root.ContinueMission);
            storyButton = Choice(mainPage.transform, "Story", "Play the chapters in order", UiKit.Button, () => ShowPage(storyPage));
            battleButton = Choice(mainPage.transform, "Single battle", "Destroy the enemy palace to win", UiKit.Button, root.StartBattle);
            realmButton = Choice(mainPage.transform, "Four Kingdoms", "A long game on a big map", UiKit.Button, () => ShowPage(realmPage));
            learnButton = Choice(mainPage.transform, "Learn to play", "Three short lessons", UiKit.Button, () => ShowPage(learnPage));
#if !UNITY_IOS // iPhone apps don't close themselves
            exitButton = UiKit.MakeButton(mainPage.transform, "Exit game", 20, new Color(0.20f, 0.16f, 0.13f, 1f), () => ShowExit(true));
#endif

            settingsButton = UiKit.MakeButton(mainPage.transform, "Settings", 20, new Color(0.20f, 0.16f, 0.13f, 1f), () => ShowPage(settingsPage));

            storyMap = new StoryMap(back.transform, () => ShowPage(mainPage), root.StartMission);
            storyPage = storyMap.Page;

            learnPage = SubPage(back.transform, "Learn to play", 110 + lessons.Length * 104);
            for (int i = 0; i < lessons.Length; i++)
            {
                string id = Lakpura.Story.Lessons[i];
                lessons[i] = Choice(learnPage.transform, Texts.Get(Lakpura.Story.Mission(id).title), "", UiKit.Button, () => root.StartMission(id));
                UiKit.Place(lessons[i], 0.5f, 1, 0, -100 - i * 104, 500, 92);
            }

            realmPage = SubPage(back.transform, "Four Kingdoms", 530);
            int mine = root.Kingdom;
            Action<int> markMine = null;
            markMine = Setting(realmPage.transform, "Which kingdom do you rule?", -100, Defs.Kingdoms.ConvertAll(k => k.Name).ToArray(), i => { mine = i; markMine(i); }, Defs.Kingdoms.ConvertAll(k => Catalog.Get.FlagIcon(k.Name, 0)).ToArray());
            markMine(mine);
            UiKit.Place(UiKit.Label(realmPage.transform, "Defeat all the other kings to win. You are always blue", 18, TextAnchor.MiddleCenter, UiKit.Muted), 0.5f, 1, 0, -272, MenuWidth - 32, 32);
            realmGo = Choice(realmPage.transform, "Continue", "From where you stopped", UiKit.Good, root.ContinueRealm);
            UiKit.Place(realmGo, 0.5f, 1, 0, -316, 500, 92);
            realmNew = Choice(realmPage.transform, "New game", "", UiKit.Button, () => root.StartRealm(mine));
            foreach (var b in new[] { battleButton, realmButton, realmNew }) AddBadge(b);

            settingsPage = SubPage(back.transform, "Settings", 410);
            // Each language is called by its own name, so that anyone can find the way back
            string[] codes = { "en", "si" }, languages = { "English", "සිංහල" };
            Setting(settingsPage.transform, "Language", -100, languages, i => root.SetLanguage(codes[i]))(Mathf.Max(0, Array.IndexOf(codes, Texts.Language)));

            string[] about = { "A slow enemy. Best for your first battle", "A stronger enemy and wild elephants", "A fast enemy, big attacks, more wild animals" };
            Text note = null;
            Action<int> mark = null;
            Action<int> choose = i => { mark(i); note.text = Texts.Ui(about[i]); };
            mark = Setting(settingsPage.transform, "Difficulty of battles and Four Kingdoms", -240, LevelNames, i => { root.SetDifficulty((Difficulty)i); choose(i); ShowLevel(); });
            note = UiKit.Label(settingsPage.transform, "", 18, TextAnchor.MiddleCenter, UiKit.Muted);
            UiKit.Place(note, 0.5f, 1, 0, -362, MenuWidth - 32, 32);
            choose((int)root.Difficulty);
            return back.gameObject;
        }

        static readonly string[] LevelNames = { "Easy", "Normal", "Hard" };

        static readonly Color[] LevelColors = { new Color(0.36f, 0.66f, 0.27f), UiKit.Accent, new Color(0.78f, 0.27f, 0.20f) };
        readonly List<Image> badges = new List<Image>();

        /// <summary>A small coloured plate at the end of a button that starts a game with the chosen difficulty.</summary>
        void AddBadge(Button b)
        {
            var plate = UiKit.Box(b.transform, "Difficulty plate", UiKit.Accent, false);
            UiKit.Place(plate, 1, 1, -10, -10, 84, 28);
            UiKit.Fill(UiKit.Label(plate.transform, LevelNames[0], 16, TextAnchor.MiddleCenter, Color.white, true), 2);
            badges.Add(plate);
        }

        /// <summary>The difficulty is chosen in the settings only. The buttons that start a game with it show which it is.</summary>
        void ShowLevel()
        {
            foreach (var b in badges)
            {
                b.color = LevelColors[(int)root.Difficulty];
                b.GetComponentInChildren<Text>(true).text = Texts.Ui(LevelNames[(int)root.Difficulty]);
            }
            About(realmNew, Lakpura.Story.HasRealm ? "Replaces your saved game" : "Three kings are against you");
        }

        /// <summary>A heading with buttons side by side, of which one is chosen. Returns what marks the chosen one.</summary>
        static Action<int> Setting(Transform page, string heading, float y, string[] names, Action<int> choose, Texture2D[] pictures = null)
        {
            UiKit.Place(UiKit.Label(page, heading, 20, TextAnchor.MiddleLeft, UiKit.Ink, true), 0.5f, 1, 0, y, 500, 32);
            var all = new Button[names.Length];
            float wide = (500f - 10f * (names.Length - 1)) / names.Length;
            for (int i = 0; i < names.Length; i++)
            {
                int k = i;
                all[i] = UiKit.MakeButton(page, names[i], 22, UiKit.Button, () => choose(k));
                UiKit.Place(all[i], 0.5f, 1, -250f + wide * 0.5f + i * (wide + 10f), y - 40, wide, pictures != null ? 118 : 72);
                if (pictures == null) continue;
                UiKit.Place(UiKit.Picture(all[i].transform, pictures[i]), 0.5f, 1, 0, -2, 80, 80);
                UiKit.Place(all[i].GetComponentInChildren<TMPro.TMP_Text>(), 0.5f, 0, 0, 4, wide, 34);
            }
            return chosen => { for (int i = 0; i < all.Length; i++) all[i].targetGraphic.color = i == chosen ? UiKit.Good : UiKit.Button; };
        }

        /// <summary>A page with a heading and a way back.</summary>
        Image SubPage(Transform parent, string heading, float height)
        {
            var page = UiKit.Box(parent, heading + " page", UiKit.Panel);
            UiKit.Place(page, 0.5f, 0.5f, 0, 0, MenuWidth, height);
            UiKit.Place(UiKit.MakeButton(page.transform, "Back", 20, new Color(0.20f, 0.16f, 0.13f, 1f), () => ShowPage(mainPage)), 0, 1, 16, -14, 110, 68);
            UiKit.Place(UiKit.Label(page.transform, heading, 38, TextAnchor.MiddleCenter, UiKit.Accent, true), 0.5f, 1, 0, -18, 290, 60);
            return page;
        }

        /// <summary>A wide button with a smaller line under its name.</summary>
        static Button Choice(Transform parent, string name, string about, Color color, Action click)
        {
            var b = UiKit.MakeButton(parent, "", 0, color, click);
            b.name = name;
            UiKit.Place(UiKit.Label(b.transform, name, 27, TextAnchor.MiddleCenter, UiKit.Ink, true), 0.5f, 1, 0, -12, 490, 38);
            UiKit.Place(UiKit.Label(b.transform, about, 18, TextAnchor.MiddleCenter, UiKit.Ink), 0.5f, 1, 0, -52, 490, 28);
            return b;
        }

        static void About(Button b, string text) { b.GetComponentsInChildren<Text>(true)[1].text = Texts.Ui(text); }

        void ShowPage(Image page)
        {
            mainPage.gameObject.SetActive(page == mainPage);
            storyPage.gameObject.SetActive(page == storyPage);
            settingsPage.gameObject.SetActive(page == settingsPage);
            learnPage.gameObject.SetActive(page == learnPage);
            realmPage.gameObject.SetActive(page == realmPage);
        }

        public void ShowSettings() { ShowPage(settingsPage); }

        /// <summary>Android's back button in the menu: to the first page, and from there out of the game.</summary>
        public void MenuBack()
        {
            if (exit.activeSelf) ShowExit(false);
            else if (!mainPage.gameObject.activeSelf) ShowPage(mainPage);
#if !UNITY_IOS
            else ShowExit(true);
#endif
        }

        GameObject BuildDialog(string heading, out Text title, out Text body, params (string, Color, Action)[] options)
        {
            var back = UiKit.Box(safe, "Dialog", new Color(0.08f, 0.06f, 0.05f, 0.62f));
            UiKit.Fill(back, -200);
            var panel = UiKit.Box(back.transform, "Panel", UiKit.Panel);
            UiKit.Place(panel, 0.5f, 0.5f, 0, 0, 440, 160 + options.Length * 80);
            title = UiKit.Label(panel.transform, heading, 42, TextAnchor.MiddleCenter, UiKit.Ink, true);
            UiKit.Place(title, 0.5f, 1, 0, -20, 420, 56);
            body = UiKit.Label(panel.transform, "", 19, TextAnchor.MiddleCenter, UiKit.Muted);
            UiKit.Place(body, 0.5f, 1, 0, -78, 420, 50);
            for (int i = 0; i < options.Length; i++)
                UiKit.Place(UiKit.MakeButton(panel.transform, options[i].Item1, 24, options[i].Item2, options[i].Item3), 0.5f, 1, 0, -138 - i * 80, 320, 68);
            back.gameObject.SetActive(false);
            return back.gameObject;
        }

        /// <summary>Takes the screens away, to make them again in another language.</summary>
        public void Destroy() { UnityEngine.Object.Destroy(canvas.gameObject); }

        void Show(GameObject screen)
        {
            menu.SetActive(screen == menu);
            pause.SetActive(screen == pause);
            end.SetActive(screen == end);
            chapterWon.SetActive(screen == chapterWon);
            lessonWon.SetActive(screen == lessonWon);
            missionLost.SetActive(screen == missionLost);
            exit.SetActive(screen == exit);
        }

        public void ShowMenu()
        {
            Story.HideAll();
            // Continue only when there is something to go on with, and always first
            int saved = Lakpura.Story.SavedChapter, row = 0;
            bool any = Lakpura.Story.HasSave;
            continueButton.gameObject.SetActive(any);
            if (saved >= 0) About(continueButton, "Chapter " + Lakpura.Story.Number(saved) + ": " + Texts.Get(Lakpura.Story.Mission(Lakpura.Story.Chapters[saved]).title));
            // Someone who has never played is shown the lessons first
            bool isNew = Lakpura.Story.NewPlayer;
            learnButton.targetGraphic.color = isNew ? UiKit.Good : UiKit.Button;
            int step = any ? 92 : 104; // five of them have to stand closer
            foreach (var b in isNew ? new[] { continueButton, learnButton, storyButton, realmButton, battleButton } : new[] { continueButton, storyButton, realmButton, battleButton, learnButton })
                if (b != continueButton || any) UiKit.Place(b, 0.5f, 1, 0, -100 - row++ * step, 500, step - 10);
            bool realm = Lakpura.Story.HasRealm;
            realmGo.gameObject.SetActive(realm);
            UiKit.Place(realmPage, 0.5f, 0.5f, 0, 0, MenuWidth, realm ? 530 : 426);
            UiKit.Place(realmNew, 0.5f, 1, 0, realm ? -420 : -316, 500, 92);
            UiKit.Place(settingsButton, 0.5f, 1, exitButton != null ? -128 : 0, -112 - row * step, 244, 68);
            if (exitButton != null) UiKit.Place(exitButton, 0.5f, 1, 128, -112 - row * step, 244, 68);
            UiKit.Place(mainPage, 0.5f, 0.5f, 0, 0, MenuWidth, 200 + row * step);

            string[] about = { "Gather, hunt, build and farm", "Choose, move, fight and heal", "Soldiers, walls, gates and towers" };
            for (int i = 0; i < lessons.Length; i++)
            {
                bool done = Lakpura.Story.Won(Lakpura.Story.Lessons[i]);
                lessons[i].targetGraphic.color = done ? UiKit.Good : UiKit.Button;
                About(lessons[i], done ? "Done. You can play it again" : about[i]);
            }
            ShowLevel();
            storyMap.Refresh(saved);
            ShowPage(mainPage);
            Show(menu);
            game.gameObject.SetActive(false);
            toastTime = 0;
        }

        public void ShowGame()
        {
            Story.HideAll(); Show(null); game.gameObject.SetActive(true); Refresh();
            kingdoms.Show(false);
            kingdomsButton.Button.gameObject.SetActive(root.Sim.Realm);
            if (root.Sim.Realm) ownFlag.texture = Catalog.Get.FlagIcon(root.Sim.Players[0].Name, 0);
        }
        /// <summary>Bars and captions in place of the game's controls. 'cut': it was skipped.</summary>
        public void ShowScene(bool on, bool cut = false) { game.gameObject.SetActive(!on); sceneUi.Show(on, cut); Refresh(); }
        /// <summary>Asks before leaving, or goes back to the main menu.</summary>
        public void ShowExit(bool on) { Show(on ? exit : menu); }
        public void ShowPause(bool on) { Show(on ? pause : null); }

        public void ShowEnd(bool won)
        {
            var p = root.Sim.Players[0];
            bool lesson = root.Sim.Mission != null && Lakpura.Story.IsLesson(root.Sim.Mission.Def);
            bool again = !won && !lesson && root.Sim.Mission != null && Lakpura.Story.HasSave; // from the step where it was lost
            bool goesOn = won && root.NextChapter != null; // the story has another chapter
            Text heading = !goesOn ? endTitle : lesson ? lessonTitle : wonTitle, stats = again ? lostStats : !goesOn ? endStats : lesson ? lessonStats : wonStats;
            heading.text = Texts.Ui(won && lesson ? "Well done!" : won ? "Victory!" : "Defeat");
            heading.color = won ? UiKit.Accent : UiKit.Ink;
            stats.text = Texts.Ui(Clock(root.Sim.Time) + "   |   " + p.Kills + " defeated   |   " + p.Losses + " lost\n" + (int)p.Gathered + " resources gathered");
            var m = root.Sim.Mission;
            if (m != null) stats.text = Texts.Get(won ? m.Def.win : m.LoseText) + "\n" + Texts.Ui(Clock(root.Sim.Time) + "   |   " + (int)p.Gathered + " resources gathered");
            Show(again ? missionLost : !goesOn ? end : lesson ? lessonWon : chapterWon);
        }

        static string Clock(float t) { return (int)t / 60 + ":" + ((int)t % 60).ToString("00"); }

        public void Toast(string message)
        {
            toast.text = Texts.Ui(message);
            toastTime = 3.5f;
            toastBox.gameObject.SetActive(true);
        }

        public void PingMinimap(float x, float z) { minimap.Ping(x, z); }

        /// <summary>Call when the selection or what it can do has changed.</summary>
        public void Refresh() { dirty = true; }

        void NextSound() { root.Sfx.NextMode(); soundLabel.text = Texts.Ui(root.Sfx.ModeName); }

        void ToggleCircle()
        {
            root.Controls.CircleNext = !root.Controls.CircleNext;
            if (root.Controls.CircleNext) Toast("Press in the middle of your people and drag outwards");
        }

        // ---------------------------------------------------------------- Per frame

        public void Update(float dt)
        {
            if (Screen.safeArea != lastSafe) FitSafeArea();
            if (toastTime > 0 || toastBox.gameObject.activeSelf)
            {
                toastTime -= dt;
                if (toastTime <= 0) toastBox.gameObject.SetActive(false);
            }
            DrawCircle();
            sceneUi.Update(dt);
            if (!root.InGame) return;
            if (sureOf != 0 && Time.unscaledTime >= sureUntil) { sureOf = 0; Refresh(); }
            Story.Update();
            infoGroup.alpha = actionsGroup.alpha = Story.Talking ? 0 : 1; // the dialogue box sits on top of them
            minimap.Tick(dt);
            bool ready = root.Controls.CircleNext || root.Controls.CircleActive; // waiting for the drag: green, and gently swelling
            select.Face.color = ready ? UiKit.Good : UiKit.Button;
            select.Rim.color = ready ? new Color(0.75f, 1f, 0.67f) : UiKit.Accent;
            select.Rim.transform.localScale = Vector3.one * (ready ? 1.04f + 0.04f * Mathf.Sin(Time.unscaledTime * 6f) : 1f);
            Set(select.Name, ready ? "Drag" : "Select");

            PointArrow();
            DrawSpeech();

            refreshTimer -= dt;
            if (!dirty && refreshTimer > 0) return;
            refreshTimer = 0.2f;
            if (dirty) { dirty = false; LayoutActions(); }

            var p = root.Sim.Players[0];
            for (int i = 0; i < 3; i++) Set(stock[i], p.Get((ResKind)i).ToString());
            Set(population, p.PopUsed + "/" + p.PopCap);
            population.color = p.PopUsed >= p.PopCap ? new Color(1f, 0.5f, 0.4f) : UiKit.Ink;
            Set(age, Defs.Ages[p.Age].Name);
            if (day.gameObject.activeSelf != root.Sim.Realm) { day.gameObject.SetActive(root.Sim.Realm); UiKit.Place(age, 1, 0.5f, -14, root.Sim.Realm ? 10 : 0, 135, root.Sim.Realm ? 24 : 40); }
            if (root.Sim.Realm) Set(day, (root.Sim.Darkness > 0 ? "Night " : "Day ") + (root.Sim.Day + 1));
            int resting = root.IdleVillagers;
            idle.Button.gameObject.SetActive(resting > 0);
            Set(idleText, resting.ToString());
            UpdateInfo();
            kingdoms.Update();
            foreach (var b in buttons)
            {
                if (b.Click == null) continue;
                bool ok = b.Ready == null || b.Ready();
                b.Icon.color = b.Name.color = ok ? Color.white : new Color(1, 1, 1, 0.55f);
                b.Cost.color = ok ? UiKit.Ink : new Color(1f, 0.62f, 0.52f); // both easy to read on the dark strip
            }
        }

        /// <summary>A bubble over the head of the old villager.</summary>
        void DrawSpeech()
        {
            var s = root.Sim.Scold;
            var who = s != null && s.Now == Scolding.Part.Talks ? root.Sim.Get(s.Elder) as Unit : null;
            bool on = who != null && root.Sim.InSight(who);
            if (speech.gameObject.activeSelf != on) speech.gameObject.SetActive(on);
            if (!on) return;
            Set(speechText, Scoldings[(s.Line + (s.Left < Defs.ScoldTime * 0.5f ? 1 : 0)) % Scoldings.Length]);
            speech.rectTransform.position = root.Cam.ToScreen(who.X, 1.45f, who.Z);
            speech.rectTransform.localRotation = Quaternion.Euler(0, 0, 1.5f * Mathf.Sin(Time.time * 16f)); // really angry
        }

        /// <summary>In a lesson an arrow bobs beside the button to press next.</summary>
        void PointArrow()
        {
            RectTransform at = null;
            var run = root.Sim.Mission;
            if (run != null && !run.Waiting && !root.Paused && root.Sim.Winner < 0 && !(select.Button.isActiveAndEnabled && root.Controls.CircleNext)
                && !root.Sim.Buildings.Exists(b => b.Owner == 0 && (!b.Done || b.Advancing))) // someone is at work on it already
                foreach (string name in run.Current.point) at = FindButton(name) ?? at;
            if (arrow.gameObject.activeSelf != (at != null)) arrow.gameObject.SetActive(at != null);
            if (at == null) return;
            bool high = at.position.y > Screen.height * 0.5f; // from below there, or it would be off the screen
            float away = at.rect.height * 0.5f + 42f + 7f * Mathf.Sin(Time.unscaledTime * 6f);
            Vector3 middle = at.TransformPoint(at.rect.center);
            arrow.rectTransform.position = middle + Vector3.up * ((high ? -away : away) * canvas.scaleFactor);
            arrow.rectTransform.localRotation = Quaternion.Euler(0, 0, high ? 180 : 0);
        }

        /// <summary>A button by its English name, if it is on the screen and can be used.</summary>
        RectTransform FindButton(string name)
        {
            foreach (var r in new[] { select, idle, armyButton })
                if (r.Button.name == name) return r.Button.isActiveAndEnabled ? (RectTransform)r.Button.transform : null;
            foreach (var a in buttons)
                if (a.Click != null && a.Key == name && (a.Ready == null || a.Ready())) return (RectTransform)a.Button.transform;
            return null;
        }

        static void Set(Text t, string s) { s = Texts.Ui(s); if (t.text != s) t.text = s; }

        void DrawCircle()
        {
            bool on = root.InGame && root.Controls.CircleActive;
            if (circle.gameObject.activeSelf != on) circle.gameObject.SetActive(on);
            if (!on) return;
            float k = 1f / canvas.scaleFactor;
            Vector2 m = root.Controls.CircleMiddle;
            float r = root.Controls.CircleRadius;
            UiKit.Place(circle, 0, 0, (m.x - r) * k, (m.y - r) * k, 2 * r * k, 2 * r * k);
        }

        void FitSafeArea()
        {
            lastSafe = Screen.safeArea;
            if (Screen.width <= 0 || Screen.height <= 0) return;
            safe.anchorMin = new Vector2(lastSafe.xMin / Screen.width, lastSafe.yMin / Screen.height);
            safe.anchorMax = new Vector2(lastSafe.xMax / Screen.width, lastSafe.yMax / Screen.height);
            safe.offsetMin = safe.offsetMax = Vector2.zero;
        }

        void UpdateInfo()
        {
            var b = root.SelectedBuildingEntity;
            bool any = b != null || root.Selection.Count > 0;
            info.gameObject.SetActive(any);
            if (!any) return;
            float progress = -1f;

            if (b != null)
            {
                Set(title, root.Sim.Realm && b.Owner != 0 && root.Sim.Players[b.Owner].Name.Length > 0 ? b.FullName + " (" + root.Sim.Players[b.Owner].Name + ")" : (b.Owner == 1 ? "Enemy " : "") + b.FullName);
                string s = b.Def.Sacred && b.Done ? "Nobody can harm it" : "Health " + Mathf.CeilToInt(b.Hp) + "/" + (int)b.MaxHp;
                if (!b.Done) { s += "\nUnder construction. Villagers can help build"; progress = b.Progress; }
                else if (b.Owner != 0) s += "\n" + (!root.Sim.Hostile(0, b.Owner) ? b.Def.Help : b.Type == BuildingType.Wall ? "Find the gate, or break through" : b.Type == BuildingType.Gate ? "Shut for your people. Break it to get in" : b.Def.Help);
                else if (b.Brewing) { s += "\nMaking strong medicine: +15% health"; progress = b.BrewProgress / Defs.MedicineTime; }
                else if (b.Advancing) { s += "\nAdvancing to the " + Defs.Ages[root.Sim.Players[0].Age + 1].Name; progress = b.AdvanceProgress / Defs.Ages[root.Sim.Players[0].Age + 1].Time; }
                else if (b.Queue.Count > 0)
                {
                    var d = Defs.Of(b.Queue[0]);
                    s += "\nTraining " + d.Name + (b.Queue.Count > 1 ? " (+" + (b.Queue.Count - 1) + " waiting)" : "");
                    progress = b.TrainProgress / d.TrainTime;
                }
                else if (b.RepairTime > 0) { s += "\nVillagers are repairing it"; progress = b.Hp / b.MaxHp; }
                else if (b.Def.Trains.Length > 0) s += "\nTap the map to set where units go";
                else if (b.Type == BuildingType.Hospital && root.Sim.Patients(b) > 0) s += "\nTaking care of " + root.Sim.Patients(b) + (root.Sim.Patients(b) == 1 ? " person" : " people");
                else if (b.Type == BuildingType.Hospital && root.Sim.WhyNoMedicine(0, b) == null) s += "\nHeals people nearby. Strong medicine: +15% health for everyone";
                else if (b.Ceremony > 0) { s += "\nThe drums are already beating"; progress = 1f - b.Ceremony / Defs.CeremonyTime; }
                else if (b.Type == BuildingType.YakaduraHouse) s += "\n" + (root.Sim.WhyNoCeremony(0, b) ?? b.Def.Help);
                else if (b.Type == BuildingType.Watchtower) s += "\nArchers on top: " + root.Sim.OnTop(b) + " of " + Defs.TowerRoom + (root.Sim.OnTop(b) == 0 ? ". Choose archers, then tap the tower" : "");
                else if (b.Type == BuildingType.Farm && root.Sim.Drought) s += root.Sim.Watered(b) ? "\nThe wewa keeps it green" : "\nDry. Nothing grows here without a wewa nearby";
                else if (b.Type == BuildingType.Farm && root.Sim.FarmBonus(b) > 1f) s += "\nWatered by a wewa: +40% food";
                else s += "\n" + b.Def.Help;
                Set(details, s);
            }
            else if (root.Selection.Count == 1)
            {
                var u = root.Selection[0];
                Set(title, u.Def.Name);
                string s = "Health " + Mathf.CeilToInt(u.Hp) + "/" + (int)u.MaxHp + (u.Def.Damage > 0 ? "   Attack " + u.Def.Damage : "");
                if (u.Sick != Ill.None) s += u.Sick == Ill.Fever ? "\nFever: slow and weak. A wedagedara helps" : "\nSnake bite: slow and weak. A wedagedara helps";
                else if (u.Fear >= Defs.Afraid) s += "\nFrightened by a ghost. Works slowly";
                else if (u.Carrying) s += "\nCarrying " + (int)u.CarryAmount + " " + u.CarryKind.ToString().ToLower();
                else if (!u.IsWorker) s += "\n" + (u.Def.Ability != null ? u.Def.Ability + ": " + u.Def.AbilityHelp : u.Def.Hint);
                else s += "\n" + (u.Order == Order.Idle ? "Idle" : u.Order == Order.Build ? "Building" : u.Order == Order.Hunt ? "Hunting" : u.Order == Order.Gather ? "Gathering" : "Walking");
                Set(details, s);
            }
            else
            {
                var count = new int[Defs.Units.Length];
                foreach (var u in root.Selection) count[(int)u.Type]++;
                Set(title, root.Selection.Count + " units");
                string s = "";
                // The ten have long names, so together they are only counted
                int warriors = 0;
                foreach (var u in root.Selection) if (Defs.Warrior(u.Type)) warriors++;
                if (warriors > 2)
                {
                    s = warriors + " warriors";
                    for (int i = 0; i < count.Length; i++) if (Defs.Warrior((UnitType)i)) count[i] = 0;
                }
                for (int i = 0; i < count.Length; i++) if (count[i] > 0) s += (s.Length > 0 ? ", " : "") + count[i] + " " + (count[i] == 1 ? Defs.Units[i].Name : Defs.Units[i].Plural).ToLower();
                Set(details, s);
            }

            progressBack.gameObject.SetActive(progress >= 0);
            if (progress >= 0) ((RectTransform)progressFill.transform).sizeDelta = new Vector2(302f * Mathf.Clamp01(progress), 14);
        }

        // ---------------------------------------------------------------- Action buttons

        int used;

        void Add(string name, Texture icon, string cost, Color color, Func<bool> ready, Action click)
        {
            if (used >= buttons.Count) return;
            var a = buttons[used++];
            a.Key = name.Replace("\n", " ");
            a.Click = click;
            a.Ready = ready;
            a.Name.text = Texts.Ui(name);
            a.Name.fontSize = a.Name.fontSizeMax = (icon == null ? 17 : 15) * (Texts.Language != "en" ? 1.2f : 1f);
            a.Name.fontSizeMin = 10;
            a.Name.enableAutoSizing = icon != null || Texts.Language != "en"; // long names shrink to stay on one line
            a.Name.textWrappingMode = icon != null ? TMPro.TextWrappingModes.NoWrap : TMPro.TextWrappingModes.Normal;
            a.Cost.text = Texts.Ui(cost);
            a.Back.color = color;
            a.Inside.gameObject.SetActive(icon != null && color == UiKit.Accent); // special ones have a golden rim
            a.Strip.gameObject.SetActive(cost.Length > 0);
            a.Icon.texture = icon;
            a.Icon.gameObject.SetActive(icon != null);
            if (icon != null) UiKit.Place(a.Name, 0.5f, 0, 0, 24, ButtonSize - 8, 18);
            else { UiKit.Fill(a.Name, 4); if (cost.Length > 0) a.Name.rectTransform.offsetMin = new Vector2(4, 24); }
        }

        int sureOf; // the building that one more tap takes down
        float sureUntil;

        void AddBuilding(BuildingType type, Player p)
        {
            if (!root.Sim.CanBuildType(0, type)) return;
            var d = Defs.Of(type);
            Add(d.Name, Catalog.BuildingIcon(type), d.Cost.ToString(), UiKit.Button, () => p.Age >= d.Age && p.CanAfford(d.Cost), () => root.BeginPlacing(type));
        }

        void LayoutActions()
        {
            used = 0;
            if (!root.HasVillagers) cityPage = false;
            var p = root.Sim.Players[0];
            var b = root.SelectedBuildingEntity;

            if (root.Placing)
            {
                Add("Build", null, root.WallBlocks > 0 && root.PlacingWall ? root.WallPrice.ToString() : "", UiKit.Good, root.PlacingWall ? () => root.WallBlocks > 0 && p.CanAfford(root.WallPrice) : null, root.ConfirmPlacing);
                if (root.PlacingGate) Add("Turn", null, "", UiKit.Button, null, root.TurnGhost);
                Add(root.PlacingWall && root.WallBlocks == 0 ? "Done" : "Cancel", null, "", UiKit.Bad, null, root.CancelPlacing);
            }
            else if (b != null && b.Owner == 0)
            {
                if (b.Done) foreach (var type in root.Sim.Trains(b))
                {
                    var t = type; var d = Defs.Of(t);
                    Add(d.Name, Catalog.UnitIcon(t), d.Cost.ToString(), UiKit.Button, () => p.Age >= d.Age && p.CanAfford(d.Cost) && p.PopUsed < p.PopCap, () => root.Train(t));
                }
                if (b.Done && b.Type == BuildingType.Palace && p.Age + 1 < Defs.Ages.Length)
                {
                    var next = Defs.Ages[p.Age + 1];
                    Add(next.Name, Catalog.BuildingIcon(p.Age == 0 ? BuildingType.ElephantStable : BuildingType.Dagoba), next.Cost.ToString(), UiKit.Accent,
                        () => !b.Advancing && p.CanAfford(next.Cost) && root.Sim.HasFinished(0, next.Needs), root.Advance);
                }
                if (root.Sim.WhyNoMedicine(0, b) == null)
                    Add("Strong medicine", Catalog.BuildingIcon(BuildingType.Hospital), Defs.MedicineCost.ToString(), UiKit.Accent, () => p.CanAfford(Defs.MedicineCost), root.Medicine);
                if (b.Done && b.Type == BuildingType.YakaduraHouse)
                    Add("Ceremony", Catalog.UnitIcon(UnitType.Yakadura), Defs.CeremonyCost.ToString(), UiKit.Accent, () => root.Sim.WhyNoCeremony(0, b) == null && p.CanAfford(Defs.CeremonyCost), root.Ceremony);
                if (b.Done && b.Def.Trains.Length > 0) Add("Cancel\nlast", null, "", UiKit.Bad, () => b.Queue.Count > 0, root.CancelTrain);
                if (b.Done && b.Type == BuildingType.Watchtower) Add("Come\ndown", null, "", UiKit.Button, () => root.Sim.OnTop(b) > 0, root.ComeDown);
                if (root.Sim.WhyKeep(0, b) == null)
                {
                    bool sure = sureOf == b.Id && Time.unscaledTime < sureUntil;
                    Add(sure ? "Tap\nagain" : "Take\ndown", null, "+" + Simulation.TakeDownValue(b), sure ? UiKit.Accent : UiKit.Bad, null, () =>
                    {
                        if (sureOf == b.Id && Time.unscaledTime < sureUntil) { sureOf = 0; root.TakeDown(); return; }
                        sureOf = b.Id; // a second tap soon after does it
                        sureUntil = Time.unscaledTime + 3f;
                        Toast("Take down " + b.FullName + "? You get back " + Simulation.TakeDownValue(b).ToWords());
                        Refresh();
                    });
                }
            }
            else if (root.HasVillagers && !root.HasSoldiers && cityPage && root.Sim.Realm)
            {
                BuildingType[] order = { BuildingType.Sapling, BuildingType.Road, BuildingType.Lawn, BuildingType.Pond, BuildingType.Moonstone, BuildingType.GuardStone, BuildingType.StatueLion, BuildingType.StatueElephant, BuildingType.StatueKing, BuildingType.GemPit, BuildingType.Dagoba };
                foreach (var type in order) AddBuilding(type, p);
                Add("Back", null, "", UiKit.Bad, null, () => { cityPage = false; Refresh(); });
            }
            else if (root.HasVillagers && !root.HasSoldiers)
            {
                // Most used first
                BuildingType[] order = { BuildingType.House, BuildingType.Farm, BuildingType.Storehouse, BuildingType.Barracks,
                    BuildingType.Wedagedara, BuildingType.YakaduraHouse, BuildingType.Hospital, BuildingType.Reservoir, BuildingType.ElephantStable, BuildingType.Watchtower, BuildingType.Wall, BuildingType.Gate, BuildingType.Dagoba, BuildingType.Palace };
                foreach (var type in order)
                {
                    if (type == BuildingType.Dagoba && root.Sim.Realm) continue; // on the other page
                    AddBuilding(type, p);
                }
                if (root.Sim.Realm) Add("Land and city", Catalog.BuildingIcon(BuildingType.Sapling), (int)root.Sim.Beauty(0) + "/100", UiKit.Good, null, () => { cityPage = true; Refresh(); Toast("Trees, roads and carvings make a beautiful city: " + (int)root.Sim.Beauty(0) + " of 100"); });
            }
            else if (root.HasSoldiers)
            {
                if (root.Sim.Duel == null) Add("Attack\nmove", null, "", root.AttackMove ? UiKit.Accent : UiKit.Bad, null, () =>
                {
                    root.AttackMove = !root.AttackMove;
                    if (root.AttackMove) Toast("Tap where to go. They'll fight anything on the way");
                    Refresh();
                });
                foreach (var u in root.Selection)
                {
                    if (u.Def.Ability == null) continue;
                    var hero = u;
                    Add(u.Def.Ability, Catalog.UnitIcon(u.Type), (int)u.Def.AbilityCooldown + " s", UiKit.Accent, () => hero.AbilityTimer <= 0, () => root.UseAbility(hero));
                }
                if (root.Sim.Duel == null) Add("Stop", null, "", UiKit.Button, null, root.StopUnits);
            }

            actions.gameObject.SetActive(used > 0);
            closeButton.SetActive(!root.Placing);
            int cols = used > 12 ? 5 : used > 4 ? 4 : Mathf.Max(1, used), rows = (used + cols - 1) / cols;
            UiKit.Place(actions, 1, 0, -10, 10, cols * (ButtonSize + Gap) + Gap, rows * (ButtonSize + Gap) + Gap);
            for (int i = 0; i < buttons.Count; i++)
            {
                bool on = i < used;
                buttons[i].Button.gameObject.SetActive(on);
                if (!on) { buttons[i].Click = null; continue; }
                UiKit.Place(buttons[i].Button, 0, 1, Gap + i % cols * (ButtonSize + Gap), -Gap - i / cols * (ButtonSize + Gap), ButtonSize, ButtonSize);
            }
        }
    }
}
