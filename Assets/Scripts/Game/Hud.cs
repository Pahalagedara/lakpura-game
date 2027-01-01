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
            public Button Button;
            public Image Back;
            public RawImage Icon;
            public Text Name, Cost;
            public Action Click;
            public Func<bool> Ready;
        }

        readonly GameRoot root;
        readonly Canvas canvas;
        readonly RectTransform safe, game;
        readonly Text[] stock = new Text[3];
        readonly Text population, age, toast, title, details, idleText, endTitle, endStats;
        readonly Image toastBox, info, actions, boxSelect, progressBack, progressFill, boxButton;
        readonly GameObject menu, pause, end, closeButton, exit;
        readonly Button idleButton;
        readonly Minimap minimap;
        public readonly StoryUi Story;
        readonly CutsceneUi sceneUi;
        Button continueButton;
        Button[] chapterButtons;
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
            boxSelect = UiKit.Box(canvas.transform, "Selection box", new Color(0.6f, 1f, 0.5f, 0.22f), false);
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

            UiKit.Place(UiKit.MakeButton(game, "Menu", 20, UiKit.Button, () => root.SetPaused(true)), 1, 1, -10, -8, 90, 50);
            UiKit.Place(UiKit.MakeButton(game, "Army", 20, UiKit.Button, root.SelectArmy), 1, 1, -106, -8, 90, 50);
            idleButton = UiKit.MakeButton(game, "", 20, UiKit.Accent, root.SelectIdle);
            UiKit.Place(idleButton, 1, 1, -202, -8, 110, 50);
            idleText = UiKit.Label(idleButton.transform, "", 20, TextAnchor.MiddleCenter, UiKit.Ink, true);
            UiKit.Fill(idleText);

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

            var box = UiKit.MakeButton(game, "Box select", 17, UiKit.Button, ToggleBox);
            UiKit.Place(box, 0, 0, 10, 240, 110, 48);
            boxButton = (Image)box.targetGraphic;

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
            for (int i = 0; i < 8; i++) buttons.Add(MakeAction(actions.transform));
            infoGroup = info.gameObject.AddComponent<CanvasGroup>();
            actionsGroup = actions.gameObject.AddComponent<CanvasGroup>();

            toastBox = UiKit.Box(safe, "Toast", UiKit.Panel, false);
            UiKit.Place(toastBox, 0.5f, 1, 0, -72, 560, 44);
            toast = UiKit.Label(toastBox.transform, "", 20, TextAnchor.MiddleCenter, UiKit.Ink);
            UiKit.Fill(toast, 4);
            toastBox.gameObject.SetActive(false);

            Story = new StoryUi(root, safe, game);
            menu = BuildMenu();
            pause = BuildDialog("Paused", out _, out _, ("Resume", UiKit.Good, () => root.SetPaused(false)), ("Restart", UiKit.Button, root.Restart), (root.Sfx.ModeName, UiKit.Button, NextSound), ("Quit to menu", UiKit.Button, root.ShowMenu));
            foreach (var t in pause.GetComponentsInChildren<Text>(true)) if (t.text == root.Sfx.ModeName) soundLabel = t;
            end = BuildDialog("", out endTitle, out endStats, ("Play again", UiKit.Good, root.Restart), ("Main menu", UiKit.Button, root.ShowMenu));
            exit = BuildDialog("Leave the game?", out _, out _, ("Stay", UiKit.Good, () => ShowExit(false)), ("Exit game", UiKit.Button, root.Quit));
            FitSafeArea();
        }

        ActionButton MakeAction(Transform parent)
        {
            var a = new ActionButton();
            a.Button = UiKit.MakeButton(parent, "", 18, UiKit.Button, () => { if (a.Click != null) a.Click(); });
            a.Back = (Image)a.Button.targetGraphic;
            a.Icon = UiKit.Picture(a.Button.transform, null);
            UiKit.Place(a.Icon, 0.5f, 1, 0, -2, 58, 58);
            a.Name = UiKit.Label(a.Button.transform, "", 15, TextAnchor.MiddleCenter, UiKit.Ink, true);
            a.Cost = UiKit.Label(a.Button.transform, "", 14, TextAnchor.MiddleCenter, UiKit.Muted);
            UiKit.Place(a.Cost, 0.5f, 0, 0, 3, ButtonSize, 17);
            return a;
        }

        GameObject BuildMenu()
        {
            var back = UiKit.Box(safe, "Menu", new Color(0.08f, 0.06f, 0.05f, 0.62f));
            UiKit.Fill(back, -200);
            var panel = UiKit.Box(back.transform, "Panel", UiKit.Panel);
            UiKit.Place(panel, 0.5f, 0.5f, 0, 0, 760, Mathf.Max(470, 156 + (Lakpura.Story.Chapters.Length + 1) * 84));
            UiKit.Place(UiKit.Label(panel.transform, "LAKPURA", 58, TextAnchor.MiddleCenter, UiKit.Accent, true), 0.5f, 1, 0, -22, 700, 70);

            // Story on the left, single battles on the right
            UiKit.Place(UiKit.Label(panel.transform, "Story", 24, TextAnchor.MiddleCenter, UiKit.Muted, true), 0.5f, 1, -185, -104, 340, 34);
            continueButton = UiKit.MakeButton(panel.transform, "Continue", 26, UiKit.Good, root.ContinueMission);
            UiKit.Place(continueButton, 0.5f, 1, -185, -150 - Lakpura.Story.Chapters.Length * 84, 340, 72);
            chapterButtons = new Button[Lakpura.Story.Chapters.Length];
            for (int i = 0; i < Lakpura.Story.Chapters.Length; i++)
            {
                string id = Lakpura.Story.Chapters[i];
                string name = (i + 1) + ". " + Texts.Get(Lakpura.Story.Mission(id).title);
                chapterButtons[i] = UiKit.MakeButton(panel.transform, name, 24, UiKit.Button, () => root.StartMission(id));
                UiKit.Place(chapterButtons[i], 0.5f, 1, -185, -150 - i * 84, 340, 72);
            }

            UiKit.Place(UiKit.Label(panel.transform, "Single battle", 24, TextAnchor.MiddleCenter, UiKit.Muted, true), 0.5f, 1, 185, -104, 340, 34);
            string[] names = { "Easy", "Normal", "Hard" };
            for (int i = 0; i < 3; i++)
            {
                var d = (Difficulty)i;
                UiKit.Place(UiKit.MakeButton(panel.transform, names[i], 26, UiKit.Button, () => root.StartGame(d)), 0.5f, 1, 185, -150 - i * 84, 340, 72);
            }
#if !UNITY_IOS // iPhone apps don't close themselves
            UiKit.Place(UiKit.MakeButton(panel.transform, "Exit game", 24, UiKit.Button, () => ShowExit(true)), 0.5f, 1, 185, -150 - 3 * 84, 340, 72);
#endif
            return back.gameObject;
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

        void Show(GameObject screen)
        {
            menu.SetActive(screen == menu);
            pause.SetActive(screen == pause);
            end.SetActive(screen == end);
            exit.SetActive(screen == exit);
        }

        public void ShowMenu()
        {
            Story.HideAll();
            continueButton.gameObject.SetActive(Lakpura.Story.HasSave);
            for (int i = 0; i < chapterButtons.Length; i++)
            {
                bool open = Application.isEditor || Lakpura.Story.Unlocked(i); // all open in the editor, for testing
                chapterButtons[i].interactable = open;
                chapterButtons[i].GetComponentInChildren<Text>().alpha = open ? 1f : 0.4f;
            }
            Show(menu);
            game.gameObject.SetActive(false);
            toastTime = 0;
        }

        public void ShowGame() { Story.HideAll(); Show(null); game.gameObject.SetActive(true); Refresh(); }
        /// <summary>Bars and captions in place of the game's controls. 'cut': it was skipped.</summary>
        public void ShowScene(bool on, bool cut = false) { game.gameObject.SetActive(!on); sceneUi.Show(on, cut); Refresh(); }
        public bool ExitOpen { get { return exit.activeSelf; } }
        /// <summary>Asks before leaving, or goes back to the main menu.</summary>
        public void ShowExit(bool on) { Show(on ? exit : menu); }
        public void ShowPause(bool on) { Show(on ? pause : null); }

        public void ShowEnd(bool won)
        {
            var p = root.Sim.Players[0];
            endTitle.text = won ? "Victory!" : "Defeat";
            endTitle.color = won ? UiKit.Accent : UiKit.Ink;
            endStats.text = Clock(root.Sim.Time) + "   |   " + p.Kills + " defeated   |   " + p.Losses + " lost\n" + (int)p.Gathered + " resources gathered";
            var m = root.Sim.Mission;
            if (m != null) endStats.text = Texts.Get(won ? m.Def.win : m.LoseText) + "\n" + Clock(root.Sim.Time) + "   |   " + (int)p.Gathered + " resources gathered";
            Show(end);
        }

        static string Clock(float t) { return (int)t / 60 + ":" + ((int)t % 60).ToString("00"); }

        public void Toast(string message)
        {
            toast.text = message;
            toastTime = 3.5f;
            toastBox.gameObject.SetActive(true);
        }

        public void PingMinimap(float x, float z) { minimap.Ping(x, z); }

        /// <summary>Call when the selection or what it can do has changed.</summary>
        public void Refresh() { dirty = true; }

        void NextSound() { root.Sfx.NextMode(); soundLabel.text = root.Sfx.ModeName; }

        void ToggleBox() { root.Controls.BoxNext = !root.Controls.BoxNext; }

        // ---------------------------------------------------------------- Per frame

        public void Update(float dt)
        {
            if (Screen.safeArea != lastSafe) FitSafeArea();
            if (toastTime > 0 || toastBox.gameObject.activeSelf)
            {
                toastTime -= dt;
                if (toastTime <= 0) toastBox.gameObject.SetActive(false);
            }
            DrawBox();
            sceneUi.Update(dt);
            if (!root.InGame) return;
            Story.Update();
            infoGroup.alpha = actionsGroup.alpha = Story.Talking ? 0 : 1; // the dialogue box sits on top of them
            minimap.Tick(dt);
            boxButton.color = root.Controls.BoxNext ? UiKit.Accent : UiKit.Button;

            refreshTimer -= dt;
            if (!dirty && refreshTimer > 0) return;
            refreshTimer = 0.2f;
            if (dirty) { dirty = false; LayoutActions(); }

            var p = root.Sim.Players[0];
            for (int i = 0; i < 3; i++) Set(stock[i], p.Get((ResKind)i).ToString());
            Set(population, p.PopUsed + "/" + p.PopCap);
            population.color = p.PopUsed >= p.PopCap ? new Color(1f, 0.5f, 0.4f) : UiKit.Ink;
            Set(age, Defs.AgeNames[p.Age]);
            int idle = root.IdleVillagers;
            idleButton.gameObject.SetActive(idle > 0);
            Set(idleText, "Idle: " + idle);
            UpdateInfo();
            foreach (var b in buttons)
            {
                if (b.Click == null) continue;
                bool ok = b.Ready == null || b.Ready();
                b.Icon.color = b.Name.color = ok ? Color.white : new Color(1, 1, 1, 0.4f);
                b.Cost.color = ok ? UiKit.Muted : new Color(1f, 0.5f, 0.4f);
            }
        }

        static void Set(Text t, string s) { if (t.text != s) t.text = s; }

        void DrawBox()
        {
            bool on = root.InGame && root.Controls.BoxActive;
            if (boxSelect.gameObject.activeSelf != on) boxSelect.gameObject.SetActive(on);
            if (!on) return;
            float k = 1f / canvas.scaleFactor;
            Vector2 a = root.Controls.BoxStart, b = root.Controls.BoxEnd;
            UiKit.Place(boxSelect, 0, 0, Mathf.Min(a.x, b.x) * k, Mathf.Min(a.y, b.y) * k, Mathf.Abs(a.x - b.x) * k, Mathf.Abs(a.y - b.y) * k);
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
                Set(title, (b.Owner == 1 ? "Enemy " : "") + b.Def.Name);
                string s = "Health " + Mathf.CeilToInt(b.Hp) + "/" + (int)b.MaxHp;
                if (!b.Done) { s += "\nUnder construction. Villagers can help build"; progress = b.Progress; }
                else if (b.Owner != 0) s += "\n" + b.Def.Help;
                else if (b.Advancing) { s += "\nAdvancing to the Kingdom Age"; progress = b.AdvanceProgress / Defs.AdvanceTime; }
                else if (b.Queue.Count > 0)
                {
                    var d = Defs.Of(b.Queue[0]);
                    s += "\nTraining " + d.Name + (b.Queue.Count > 1 ? " (+" + (b.Queue.Count - 1) + " waiting)" : "");
                    progress = b.TrainProgress / d.TrainTime;
                }
                else if (b.Def.Trains.Length > 0) s += "\nTap the map to set where units go";
                else if (b.Type == BuildingType.Farm && root.Sim.FarmBonus(b) > 1f) s += "\nWatered by a wewa: +40% food";
                else s += "\n" + b.Def.Help;
                Set(details, s);
            }
            else if (root.Selection.Count == 1)
            {
                var u = root.Selection[0];
                Set(title, u.Def.Name);
                string s = "Health " + Mathf.CeilToInt(u.Hp) + "/" + (int)u.MaxHp + "   Attack " + u.Def.Damage;
                if (u.Carrying) s += "\nCarrying " + (int)u.CarryAmount + " " + u.CarryKind.ToString().ToLower();
                else if (u.IsMilitary) s += "\n" + (u.Def.Ability != null ? u.Def.Ability + ": " + u.Def.AbilityHelp : u.Def.Hint);
                else s += "\n" + (u.Order == Order.Idle ? "Idle" : u.Order == Order.Build ? "Building" : u.Order == Order.Hunt ? "Hunting" : u.Order == Order.Gather ? "Gathering" : "Walking");
                Set(details, s);
            }
            else
            {
                var count = new int[Defs.Units.Length];
                foreach (var u in root.Selection) count[(int)u.Type]++;
                Set(title, root.Selection.Count + " units");
                string s = "";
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
            a.Click = click;
            a.Ready = ready;
            a.Name.text = name;
            a.Name.fontSize = icon == null ? 17 : name.Length > 12 ? 12 : 15;
            a.Cost.text = cost;
            a.Back.color = color;
            a.Icon.texture = icon;
            a.Icon.gameObject.SetActive(icon != null);
            if (icon != null) UiKit.Place(a.Name, 0.5f, 0, 0, 20, ButtonSize, 20);
            else UiKit.Fill(a.Name, 4);
        }

        void LayoutActions()
        {
            used = 0;
            var p = root.Sim.Players[0];
            var b = root.SelectedBuildingEntity;

            if (root.Placing)
            {
                Add("Build", null, "", UiKit.Good, null, root.ConfirmPlacing);
                Add("Cancel", null, "", UiKit.Bad, null, root.CancelPlacing);
            }
            else if (b != null && b.Owner == 0 && b.Done)
            {
                foreach (var type in root.Sim.Trains(b))
                {
                    var t = type; var d = Defs.Of(t);
                    Add(d.Name, Catalog.UnitIcon(t), d.Cost.ToString(), UiKit.Button, () => p.Age >= d.Age && p.CanAfford(d.Cost) && p.PopUsed < p.PopCap, () => root.Train(t));
                }
                if (b.Type == BuildingType.Palace && p.Age == 0)
                    Add("Advance", Catalog.BuildingIcon(BuildingType.ElephantStable), Defs.AdvanceCost.ToString(), UiKit.Accent,
                        () => p.CanAfford(Defs.AdvanceCost) && root.Sim.HasFinished(0, BuildingType.Barracks), root.Advance);
                if (b.Def.Trains.Length > 0) Add("Cancel\nlast", null, "", UiKit.Bad, () => b.Queue.Count > 0, root.CancelTrain);
            }
            else if (root.HasVillagers && !root.HasSoldiers)
            {
                // Most used first
                BuildingType[] order = { BuildingType.House, BuildingType.Farm, BuildingType.Storehouse, BuildingType.Barracks,
                    BuildingType.Reservoir, BuildingType.ElephantStable, BuildingType.Watchtower, BuildingType.Palace };
                foreach (var type in order)
                {
                    if (!root.Sim.CanBuildType(0, type)) continue;
                    var t = type; var d = Defs.Of(t);
                    Add(d.Name, Catalog.BuildingIcon(t), d.Cost.ToString(), UiKit.Button, () => p.Age >= d.Age && p.CanAfford(d.Cost), () => root.BeginPlacing(t));
                }
            }
            else if (root.HasSoldiers)
            {
                Add("Attack\nmove", null, "", root.AttackMove ? UiKit.Accent : UiKit.Bad, null, () =>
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
                Add("Stop", null, "", UiKit.Button, null, root.StopUnits);
            }

            actions.gameObject.SetActive(used > 0);
            closeButton.SetActive(!root.Placing);
            int cols = used > 4 ? 4 : Mathf.Max(1, used), rows = (used + cols - 1) / cols;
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
