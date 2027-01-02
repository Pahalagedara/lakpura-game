using System.Collections.Generic;
using Lakpura.Sim;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Lakpura
{
    /// <summary>Starts itself when any scene loads, runs the simulation and holds what the player has selected.</summary>
    public class GameRoot : MonoBehaviour
    {
        public Simulation Sim { get; private set; }
        public WorldView View { get; private set; }
        public CameraRig Cam { get; private set; }
        public TouchControls Controls { get; private set; }
        public Sfx Sfx { get; private set; }
        Hud hud;
        static GameRoot running;

        /// <summary>False while the menu is up; two AIs then play in the background.</summary>
        public bool InGame { get; private set; }
        public bool Paused { get; private set; }
        /// <summary>The cut scene that is playing, or null.</summary>
        public Cutscene Scene { get; private set; }

        public readonly List<Unit> Selection = new List<Unit>();
        readonly HashSet<int> selectedIds = new HashSet<int>();
        public int SelectedBuilding { get; private set; }
        public bool AttackMove;

        public bool Placing { get; private set; }
        public BuildingType PlacingType { get; private set; }
        int ghostX, ghostY;
        bool ghostTurned;              // the gate stands along z
        readonly List<Tile> wall = new List<Tile>(), stroke = new List<Tile>(); // the blocks laid out so far, and those the finger just went over
        int wallDrawn;

        /// <summary>Of single battles. Remembered between games.</summary>
        public Difficulty Difficulty { get; private set; } = Difficulty.Normal;
        float accumulator, lastTapTime;
        UnitType lastTapType;
        bool ended;
        Light sun;
        int idleCursor, savedStep;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (running == null) running = new GameObject("Lakpura").AddComponent<GameRoot>();
        }

        void Awake()
        {
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            foreach (var c in Camera.allCameras) c.gameObject.SetActive(false); // leftover scene cameras
            WorldView.LoadMaterials();
#if UNITY_EDITOR
            // The editor keeps the font in memory between plays; if its file changed meanwhile, letters come out broken
            Catalog.Get.font.ClearFontAssetData();
#endif
            // One sun without shadows for the pack's models; the ground shader has the same sun built in
            sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.None;
            sun.transform.rotation = Quaternion.LookRotation(new Vector3(0.35f, -0.8f, 0.15f));
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            SetNight(false);
            Sfx = gameObject.AddComponent<Sfx>();
            UiKit.Clicked = () => Sfx.Play(Sound.Tap);
            Cam = new CameraRig();
            Controls = new TouchControls(this);
            Texts.LoadLanguage();
            Difficulty = (Difficulty)Mathf.Clamp(PlayerPrefs.GetInt("difficulty", (int)Difficulty.Normal), 0, 2);
            hud = new Hud(this);
            ShowMenu();
        }

        /// <summary>"en" or "si". From the settings, which stay open.</summary>
        public void SetLanguage(string to)
        {
            Texts.SaveLanguage(to);
            hud.Destroy();
            hud = new Hud(this);
            hud.ShowMenu();
            hud.ShowSettings();
        }

        // ---------------------------------------------------------------- Flow

        void Load(bool demo)
        {
            int seed = Random.Range(1, 1000000);
            var sim = Simulation.NewGame(seed, demo ? Difficulty.Normal : Difficulty);
            if (demo) sim.AIs.Add(new EnemyAI(sim, 0, Difficulty.Normal)); else sim.EnableFog();
            Use(sim, seed);
        }

        void SetNight(bool night)
        {
            sun.color = night ? new Color(0.62f, 0.72f, 1f) : new Color(1f, 0.95f, 0.85f);
            sun.intensity = night ? 0.62f : 1.1f;
            RenderSettings.ambientLight = night ? new Color(0.30f, 0.35f, 0.52f) : new Color(0.55f, 0.57f, 0.62f);
            Shader.SetGlobalColor("_RtsTint", night ? new Color(0.46f, 0.54f, 0.78f) : Color.white);
        }

        /// <summary>From 0 in daylight to 1 at night, with a red evening and morning between. Not as dark as a night in the story: this one is played in for a long time.</summary>
        void SetDusk(float k)
        {
            float red = Mathf.Clamp01(1f - Mathf.Abs(k - 0.4f) / 0.4f), dark = Mathf.SmoothStep(0, 1, k) * 0.85f;
            sun.color = Color.Lerp(Color.Lerp(new Color(1f, 0.95f, 0.85f), new Color(0.62f, 0.72f, 1f), dark), new Color(1f, 0.66f, 0.42f), red * 0.6f);
            sun.intensity = Mathf.Lerp(1.1f, 0.62f, dark);
            RenderSettings.ambientLight = Color.Lerp(new Color(0.55f, 0.57f, 0.62f), new Color(0.30f, 0.35f, 0.52f), dark);
            var tint = Color.Lerp(Color.Lerp(Color.white, new Color(0.46f, 0.54f, 0.78f), dark), new Color(1f, 0.74f, 0.58f), red * 0.45f);
            Shader.SetGlobalColor("_RtsTint", tint);
            Cam.Sky(new Color(0.84f, 0.88f, 0.92f) * tint);
        }

        /// <summary>The hard yellow light of a drought, from 0 to 1.</summary>
        void SetDry(float k)
        {
            sun.color = Color.Lerp(new Color(1f, 0.95f, 0.85f), new Color(1f, 0.86f, 0.58f), k);
            Shader.SetGlobalColor("_RtsTint", Color.Lerp(Color.white, new Color(1.08f, 0.93f, 0.66f), k));
        }

        /// <summary>Grey light under rain clouds, from 0 to 1. Comes after SetDawn.</summary>
        public void SetRain(float k)
        {
            if (k <= 0) return;
            sun.color = Color.Lerp(sun.color, new Color(0.78f, 0.84f, 0.92f), k);
            sun.intensity *= 1f - 0.35f * k;
            Shader.SetGlobalColor("_RtsTint", Color.Lerp(Color.white, new Color(0.74f, 0.82f, 0.86f), k));
            Cam.Sky(Color.Lerp(new Color(0.84f, 0.88f, 0.92f), new Color(0.55f, 0.62f, 0.68f), k));
        }

        /// <summary>1 is the first light of dawn, 0 full day.</summary>
        public void SetDawn(float k)
        {
            if (Sim.Mission != null && Sim.Mission.Def.night) { Cam.Sky(new Color(0.21f, 0.26f, 0.39f)); return; }
            sun.color = Color.Lerp(new Color(1f, 0.95f, 0.85f), new Color(1f, 0.64f, 0.42f), k);
            sun.intensity = Mathf.Lerp(1.1f, 0.85f, k);
            RenderSettings.ambientLight = Color.Lerp(new Color(0.55f, 0.57f, 0.62f), new Color(0.44f, 0.41f, 0.56f), k);
            var tint = Color.Lerp(Color.white, new Color(1f, 0.76f, 0.66f), k);
            Shader.SetGlobalColor("_RtsTint", tint);
            Cam.Sky(new Color(0.84f, 0.88f, 0.92f) * tint * tint.g);
        }

        void PlayScene(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            CancelPlacing();
            Scene = new Cutscene(this, Cutscene.Load(id));
            View.Stage(Scene);
            hud.ShowScene(true);
        }

        /// <summary>Ends the cut scene, whether it has finished or is being skipped.</summary>
        public void EndScene()
        {
            if (Scene == null) return;
            bool cut = !Scene.Over || Scene.Def.fadeOut;
            Scene.Destroy();
            Scene = null;
            View.Stage(null);
            Cam.Release();
            SetNight(Sim.Mission != null && Sim.Mission.Def.night);
            hud.ShowScene(false, cut);
            if (Sim.Mission != null) Sim.Mission.CloseScene();
        }

        float dry; // how much of the drought shows in the light

        void Use(Simulation sim, int seed)
        {
            EndScene();
            dry = sim.Drought ? 1f : 0f;
            Cam.Sky(new Color(0.84f, 0.88f, 0.92f));
            SetNight(sim.Mission != null && sim.Mission.Def.night);
            Sfx.Calm();
            if (View != null) { View.HideGhost(); View.Destroy(); }
            Sim = sim;
            View = new WorldView(this, seed);
            accumulator = 0;
            ended = false;
            Paused = false;
            Placing = false;
            AttackMove = false;
            Controls.IgnoreThisTouch();
            ClearSelection();
            Cam.SetMap(Sim.Map.Size);
            foreach (var b in Sim.Buildings) if (b.Owner == 0 && (!Sim.Realm || b.Type == BuildingType.Palace)) Cam.LookAt(b.X + 1, b.Z + 1);
        }

        public void ShowMenu()
        {
            InGame = false;
            Load(true);
            hud.ShowMenu();
        }

        public void SetDifficulty(Difficulty d)
        {
            Difficulty = d;
            PlayerPrefs.SetInt("difficulty", (int)d);
            PlayerPrefs.Save();
        }

        /// <summary>A single battle, as hard as the settings say.</summary>
        public void StartBattle()
        {
            InGame = true;
            Load(false);
            hud.ShowGame();
            hud.Toast("Tap a villager, then tap a tree, bush, gold or deer");
        }

        /// <summary>Which of Defs.Kingdoms the player ruled in the last game of Four Kingdoms.</summary>
        public int Kingdom { get; private set; }
        const float SaveEvery = 120f; // seconds of play
        float savedAt;

        /// <summary>Four Kingdoms: a big map and a long game, against three computer kings.</summary>
        public void StartRealm(int kingdom)
        {
            Kingdom = kingdom;
            var sim = Simulation.NewRealm(Random.Range(1, 1000000), Difficulty, Defs.Kingdoms.Count - 1, kingdom);
            sim.EnableFog();
            OpenRealm(sim);
            hud.Toast("Build your kingdom. The other kings are far away, for now");
        }

        public void ContinueRealm()
        {
            var sim = Story.ResumeRealm();
            if (sim == null) { Story.DeleteRealm(); ShowMenu(); Fail("That save can't be opened"); return; }
            Kingdom = Defs.Kingdoms.FindIndex(k => k.Name == sim.Players[0].Name);
            OpenRealm(sim);
        }

        void OpenRealm(Simulation sim)
        {
            InGame = true;
            Use(sim, sim.Seed);
            savedAt = sim.Time;
            hud.ShowGame();
        }

        public void StartMission(string id)
        {
            var def = Story.Mission(id);
            if (def.sides.Length > 0) { hud.Story.ShowSides(def); return; } // it starts once a side is chosen
            OpenMission(MissionRunner.Start(def, Story.Flags()), 0);
            PlayScene(def.opening);
            hud.Story.ShowIntro(def); // the scene waits behind it
        }

        /// <summary>Carries on from the last save.</summary>
        public void ContinueMission()
        {
            var sim = Story.Resume();
            if (sim == null) { Story.DeleteSave(); ShowMenu(); Fail("That save can't be opened"); return; }
            OpenMission(sim, sim.Mission.StepsEntered);
            foreach (var u in sim.Units) if (u.Owner == 0 && u.Def.Hero) Cam.LookAt(u.X, u.Z);
        }

        void OpenMission(Simulation sim, int alreadySaved)
        {
            InGame = true;
            Use(sim, sim.Mission.Def.seed);
            savedStep = alreadySaved;
            hud.ShowGame();
        }

        /// <summary>After winning a chapter with two sides, the player can choose again.</summary>
        public void Restart() { if (Sim.Mission != null) StartMission(ended && Sim.Winner == 0 ? Story.ChapterOf(Sim.Mission.Def) : Sim.Mission.Def.id); else if (Sim.Realm) StartRealm(Kingdom); else StartBattle(); }

        /// <summary>The chapter after the one being played, or null.</summary>
        public string NextChapter { get { return Sim.Mission != null ? Story.After(Story.ChapterOf(Sim.Mission.Def)) : null; } }
        public void StartNextChapter() { if (NextChapter != null) StartMission(NextChapter); }

        void FollowMission()
        {
            var m = Sim.Mission;
            if (m == null || !InGame) return;
            if (m.CameraWaiting && (Scene == null || hud.Story.IntroOpen)) { m.CameraWaiting = false; Cam.LookAt(m.CameraX, m.CameraZ); if (Scene != null) Scene.Update(0); }
            if (m.StepsEntered == savedStep || Sim.Winner >= 0) return;
            bool first = m.StepsEntered == 1;
            savedStep = m.StepsEntered;
            Story.Save(Sim);
            hud.Refresh(); // the step may have unlocked buildings
            if (!first) Sfx.Play(Sound.Done);
            foreach (var t in m.Current.when) if (t.r > 0) hud.PingMinimap(t.x, t.y);
        }

        bool dueling;

        /// <summary>The player takes over the king as soon as the duel begins.</summary>
        void FollowDuel()
        {
            bool now = Sim.Duel != null;
            if (now == dueling) return;
            dueling = now;
            if (!now || !InGame) return;
            Select(new List<Unit> { (Unit)Sim.Get(Sim.Duel.Mine) });
            Cam.LookAt(Sim.Duel.X, Sim.Duel.Z);
            Cam.Zoom(0.95f);
        }

        public void SetPaused(bool p)
        {
            if (!InGame || ended) return;
            Paused = p;
            if (p && Sim.Mission != null) Story.Save(Sim);
            if (p && Sim.Realm) Story.SaveRealm(Sim);
            hud.ShowPause(p);
        }

        void OnApplicationPause(bool away) { if (away && InGame) SetPaused(true); }

        void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Back(); // also Android's back button

            bool waiting = hud.Story.IntroOpen || Scene != null || (Sim.Mission != null && Sim.Mission.Waiting);
            if (!Paused && !ended && !waiting)
            {
                accumulator += dt;
                int steps = 0;
                while (accumulator >= Defs.Tick && steps++ < 4 && (Sim.Mission == null || !Sim.Mission.Waiting)) { Sim.Step(); accumulator -= Defs.Tick; }
                if (accumulator > Defs.Tick) accumulator = 0; // slow phone: slow down rather than spiral
            }
            if (InGame && !Paused && !ended && !waiting) Controls.Update(dt);
            else if (InGame) Controls.Cancel();
            else if (!InGame) Cam.MoveBy(new Vector3(Mathf.Sin(Time.time * 0.05f), 0, Mathf.Cos(Time.time * 0.07f)) * dt);

            if (Sim.Realm && Scene == null) SetDusk(Sim.Darkness);
            if (Scene == null && (dry > 0 || Sim.Drought)) SetDry(dry = Mathf.MoveTowards(dry, Sim.Drought ? 1f : 0f, dt / 4f));
            FollowMission();
            FollowDuel();
            if (Scene == null && InGame && !Paused && !ended && Sim.Mission != null) PlayScene(Sim.Mission.SceneId);
            if (Scene != null && !Paused && !hud.Story.IntroOpen)
            {
                Scene.Update(dt);
                if (Scene.Over) EndScene();
            }
            if (InGame && Sim.Realm && !ended && Sim.Winner < 0 && Sim.Time > savedAt + SaveEvery) { savedAt = Sim.Time; Story.SaveRealm(Sim); }
            HandleEvents();
            PruneSelection();
            if (Placing) DrawGhost();
            View.Update(dt, Paused || ended || waiting);
            hud.Update(dt);

            if (Sim.Winner >= 0 && !ended)
            {
                if (!InGame) { ShowMenu(); return; }
                ended = true;
                CancelPlacing();
                Controls.Cancel();
                bool won = Sim.Winner == 0;
                Sfx.Calm();
                if (Sim.Realm) Story.DeleteRealm();
                if (Sim.Mission != null && won) Story.Finish(Sim.Mission);
                if (Sim.Mission != null && won && Sim.Mission.Def.ending.Length > 0) hud.Story.ShowEnding(Sim.Mission.Def, () => ShowResult(true));
                else ShowResult(won);
            }
        }

        void ShowResult(bool won)
        {
            hud.ShowEnd(won);
            Sfx.Play(won ? Sound.Victory : Sound.Defeat);
        }

        public void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void Back()
        {
            if (hud.Story.ChoosingSide) { hud.Story.HideSides(); return; }
            if (!InGame) { hud.MenuBack(); return; }
            if (ended) return;
            if (Scene != null && !Paused && !hud.Story.IntroOpen) { EndScene(); return; }
            if (Placing) CancelPlacing(); else SetPaused(!Paused);
        }

        void HandleEvents()
        {
            foreach (var e in Sim.Events)
            {
                if (e.Kind == EventKind.Hit) 
                {
                    View.Flash(e.EntityId);
                    bool near = InGame && InSight(e.X, e.Z);
                    if (near) Sfx.Fighting();
                    if (near && OnScreen(e.X, e.Z)) Sfx.Play(e.Ranged ? Sound.ArrowHit : Sound.Hit);
                }
                if (e.Kind == EventKind.Shoot && InGame && InSight(e.X, e.Z) && OnScreen(e.X, e.Z)) Sfx.Play(Sound.Shoot);
                if (e.Kind == EventKind.Vanished) View.Forget(e.EntityId);
                if (!InGame) continue;
                if (e.Kind == EventKind.BuildingDestroyed && OnScreen(e.X, e.Z)) Sfx.Play(Sound.Crash);
                if (e.Kind == EventKind.AgeUp && Sim.Realm && e.Owner != 0) hud.Toast(Sim.Players[e.Owner].Name + " has reached the " + Defs.Ages[Sim.Players[e.Owner].Age].Name);
                else if (e.Kind == EventKind.AgeUp && e.Owner == 1) hud.Toast("The enemy has reached the " + Defs.Ages[Sim.Players[1].Age].Name);
                if (e.Kind == EventKind.Scolded && InSight(e.X, e.Z)) Sfx.Play(Sound.Error);
                if (e.Kind == EventKind.Beautiful) { hud.Toast("Your city is beautiful: " + (int)Sim.Beauty(0) + " of 100. People work faster"); Sfx.Play(Sound.Ready); hud.Refresh(); }
                if (e.Kind == EventKind.GhostsCome) { hud.Toast(Sim.Buildings.Exists(b => b.Owner == 0 && b.Done && b.Type == BuildingType.YakaduraHouse) ? "Ghosts are about! Hold a ceremony at the yakadura's house" : "Ghosts are about! A yakadura can drive them away"); hud.PingMinimap(e.X, e.Z); Sfx.Play(Sound.Ghost); }
                if (e.Kind == EventKind.CeremonyDone && e.Owner == 0) { hud.Toast("The ghosts are gone for tonight"); Sfx.Play(Sound.Ready); hud.Refresh(); }
                if (e.Kind == EventKind.FellIll)
                {
                    var ill = Sim.Get(e.EntityId) as Unit;
                    bool healer = Sim.Buildings.Exists(b => b.Owner == 0 && b.Done && (b.Type == BuildingType.Wedagedara || b.Type == BuildingType.Hospital));
                    if (ill != null) hud.Toast(ill.Sick == Ill.Bite ? healer ? "A snake bit a villager, who goes to the healer" : "A snake bit a villager! Build a wedagedara" : healer ? "A villager has a fever, and goes to the healer" : "A villager has a fever. Build a wedagedara");
                    hud.PingMinimap(e.X, e.Z);
                }
                if (e.Kind == EventKind.FriendComes) { hud.Toast(Sim.Players[e.Owner].Name + " sends soldiers to protect you"); Sfx.Play(Sound.Ready); }
                if (e.Kind == EventKind.PeaceBroken && Sim.Hostile(0, e.Owner)) { hud.Toast(Sim.Players[e.Owner].Name + " breaks the peace with you"); Sfx.Play(Sound.Alarm); }
                if (e.Kind == EventKind.KingdomFell && e.Owner != 0) { hud.Toast("The kingdom of " + Sim.Players[e.Owner].Name + " has fallen"); Sfx.Play(Sound.Alarm); }
                if (e.Kind == EventKind.Warned) { hud.Toast("A wild elephant is warning you. Move away!"); hud.PingMinimap(e.X, e.Z); Sfx.Play(Sound.Alarm); }
                if (e.Kind == EventKind.DrivenOff && InSight(e.X, e.Z)) hud.Toast("The " + Defs.Of(e.Type).Name.ToLower() + " has run away");
                if (e.Kind == EventKind.GuideWaits) 
                {
                    string waits = Sim.Mission != null ? Sim.Mission.Current.guide.waits : null;
                    hud.Toast(string.IsNullOrEmpty(waits) ? Defs.Of(e.Type).Name + " is waiting for you" : Texts.Get(waits));
                }
                if (e.Kind == EventKind.GuideAfraid) { hud.Toast("They've stopped. Drive the " + Defs.Of(e.By).Name.ToLower() + " away first"); hud.PingMinimap(e.X, e.Z); Sfx.Play(Sound.Alarm); }
                if (e.Kind == EventKind.DuelWarns) { hud.Toast("He is about to charge! Tap the ground to step aside"); Sfx.Play(Sound.Alarm); }
                if (e.Kind == EventKind.DuelMissed) { hud.Toast("He missed, and he's dizzy. Charge now!"); Sfx.Play(Sound.Ready); }
                if (e.Kind == EventKind.DuelHit) Sfx.Play(Sound.Crash);
                if (e.Kind == EventKind.Alarm) { hud.Toast("A guard has raised the alarm!"); hud.PingMinimap(e.X, e.Z); Sfx.Play(Sound.Alarm); }
                if (e.Owner != 0) continue;
                switch (e.Kind)
                {
                    case EventKind.UnderAttack: hud.Toast(e.By != 0 ? "A " + Defs.Of(e.By).Name.ToLower() + " is attacking!" : "You're under attack!"); hud.PingMinimap(e.X, e.Z); Sfx.Play(Sound.Alarm); break;
                    case EventKind.FoodLow: hud.Toast("Food is running out! Your people need to eat"); Sfx.Play(Sound.Alarm); break;
                    case EventKind.PersonLeft: hud.Toast("There is no food. Someone has left the city"); hud.PingMinimap(e.X, e.Z); break;
                    case EventKind.MedicineReady: hud.Toast("Strong medicine is ready! All your people have 15% more health"); Sfx.Play(Sound.AgeUp); hud.Refresh(); break;
                    case EventKind.AgeUp: hud.Toast(Defs.Ages[Sim.Players[0].Age].Name + "! " + Defs.Ages[Sim.Players[0].Age].News); Sfx.Play(Sound.AgeUp); hud.Refresh(); break;
                    case EventKind.BuildingDone:
                        var done = Sim.Get(e.EntityId) as Building;
                        if (done != null && done.Title.Length > 0) hud.Toast(done.Title + " is ready. Paddy fields nearby give more food");
                        else if (done != null && done.Type == BuildingType.Dagoba) hud.Toast("The dagoba is finished. Monks can come to live here");
                        if (done == null || done.Type != BuildingType.Wall) Sfx.Play(Sound.Done); // a wall has many pieces
                        hud.Refresh();
                        break;
                    case EventKind.Ability: hud.Toast(Defs.Of(e.Type).Ability + "!"); Sfx.Play(Sound.Ability); break;
                    case EventKind.HeroFell: hud.Toast(Defs.Of(e.Type).Name + " has fallen, and will return at the palace in " + (int)Defs.HeroReturnTime + " seconds"); break;
                    case EventKind.HeroBack: hud.Toast(Defs.Of(e.Type).Name + " has returned at the palace"); Sfx.Play(Sound.Ready); break;
                    case EventKind.UnitTrained: Sfx.Play(Sound.Ready); break;
                }
            }
            Sim.Events.Clear();
        }

        bool InSight(float x, float z) { return Sim.InSight(Mathf.FloorToInt(x), Mathf.FloorToInt(z)); }

        public void WorkSound(Unit u) { if (InGame && u.Owner == 0 && u.Order != Order.Hunt && OnScreen(u.X, u.Z)) Sfx.Work(u); }

        bool OnScreen(float x, float z)
        {
            if (!Sim.SeenAt(x, z)) return false;
            var p = Cam.ToScreen(x, 0, z);
            return p.x > 0 && p.y > 0 && p.x < Screen.width && p.y < Screen.height;
        }

        /// <summary>Tells a lesson what the player did, one of MissionRunner.Acts.</summary>
        public void Did(string act) { if (InGame && Sim.Mission != null) Sim.Mission.Act(act); }

        // ---------------------------------------------------------------- Selection

        public bool IsSelected(int id) { return selectedIds.Contains(id); }
        public Building SelectedBuildingEntity { get { return Sim.Get(SelectedBuilding) as Building; } }

        public bool HasVillagers { get { foreach (var u in Selection) if (u.IsWorker) return true; return false; } }
        public bool HasSoldiers { get { foreach (var u in Selection) if (u.IsMilitary) return true; return false; } }

        public void ClearSelection()
        {
            Selection.Clear();
            selectedIds.Clear();
            SelectedBuilding = 0;
            AttackMove = false;
            CancelPlacing();
            hud.Refresh();
        }

        void Select(List<Unit> units)
        {
            ClearSelection();
            foreach (var u in units) { Selection.Add(u); selectedIds.Add(u.Id); }
            hud.Refresh();
            if (units.Count > 0) Sfx.Play(Sound.Select);
            if (HasVillagers) Did("SelectVillager");
        }

        void SelectBuilding(Building b)
        {
            ClearSelection();
            SelectedBuilding = b.Id;
            hud.Refresh();
            Sfx.Play(Sound.Select);
        }

        void PruneSelection()
        {
            int removed = Selection.RemoveAll(u => u.Dead || u.Tower != 0); // up on a tower, they belong to that
            if (removed > 0)
            {
                selectedIds.Clear();
                foreach (var u in Selection) selectedIds.Add(u.Id);
                if (Placing && !HasVillagers) CancelPlacing();
                hud.Refresh();
            }
            if (SelectedBuilding != 0 && Sim.Get(SelectedBuilding) == null) { SelectedBuilding = 0; hud.Refresh(); }
        }

        /// <summary>Selects the player's people inside a circle on the screen.</summary>
        public void SelectCircle(Vector2 middle, float radius)
        {
            var found = new List<Unit>();
            bool soldiers = false;
            foreach (var u in Sim.Units)
            {
                if (u.Owner != 0 || u.Tower != 0) continue;
                if (((Vector2)Cam.ToScreen(u.X, 0.4f, u.Z) - middle).magnitude > radius) continue;
                found.Add(u);
                soldiers |= u.IsMilitary;
            }
            if (soldiers) found.RemoveAll(u => !u.IsMilitary); // soldiers win over villagers and monks caught in the circle
            if (found.Count > 0) Select(found);
            if (found.Count > 1) Did("SelectCircle");
        }

        public void SelectArmy()
        {
            var army = Sim.Units.FindAll(u => u.Owner == 0 && u.IsMilitary && u.Tower == 0);
            if (army.Count == 0) { hud.Toast("No soldiers yet. Build a barracks first"); return; }
            Select(army);
        }

        public int IdleVillagers
        {
            get { int n = 0; foreach (var u in Sim.Units) if (u.Owner == 0 && u.IsWorker && u.Order == Order.Idle) n++; return n; }
        }

        public void SelectIdle()
        {
            var idle = Sim.Units.FindAll(u => u.Owner == 0 && u.IsWorker && u.Order == Order.Idle);
            if (idle.Count == 0) return;
            var pick = idle[idleCursor++ % idle.Count];
            Select(new List<Unit> { pick });
            Cam.LookAt(pick.X, pick.Z);
        }

        // ---------------------------------------------------------------- Taps

        static bool Big(Unit u) { return u.Def.Big; }

        Entity Pick(Vector2 screen)
        {
            // Units by distance on screen, so small ones are still easy to hit with a thumb
            float reach = Mathf.Max(28f, Screen.height * 0.05f);
            Unit best = null;
            float bestD = reach;
            foreach (var u in Sim.Units)
            {
                if (!Sim.InSight(u) || u.Tower != 0) continue;
                float d = (Cam.ToScreen(u.X, Big(u) ? 0.9f : 0.45f, u.Z) - screen).magnitude;
                if (Big(u)) d *= 0.6f;
                if (Selection.Count > 0 && u.Owner != 0 && (HasVillagers || !u.Def.Animal)) d *= 0.7f; // favour enemies when about to command
                if (d < bestD) { bestD = d; best = u; }
            }
            if (best != null) return best;

            // Then whatever stands on the tile, checking from roof height down
            for (int i = 2; i >= 0; i--)
            {
                var p = Cam.GroundPoint(screen, i * 0.5f);
                int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.z);
                if (!Sim.Seen(x, y)) continue;
                var e = Sim.Get(Sim.Map.Occupant[Sim.Map.Index(x, y)]);
                if (e == null) continue;
                var b = e as Building;
                if (b != null && !Sim.Shown(b)) continue;
                bool low = b != null && (b.Type == BuildingType.Farm || b.Type == BuildingType.Reservoir || b.Def.Flat);
                if (i > 0 && low) continue;
                return e;
            }
            return null;
        }

        public void Tap(Vector2 screen)
        {
            var ground = Cam.GroundPoint(screen);
            if (PlacingWall) { TapWall(ground); return; }
            if (Placing) { MoveGhost(ground); return; }

            var hit = Pick(screen);
            var unit = hit as Unit;
            var building = hit as Building;

            if (unit != null && unit.Owner == 0)
            {
                bool again = Time.unscaledTime - lastTapTime < 0.4f && lastTapType == unit.Type;
                lastTapTime = Time.unscaledTime;
                lastTapType = unit.Type;
                if (again) Select(Sim.Units.FindAll(u => u.Owner == 0 && u.Type == unit.Type && u.Tower == 0 && OnScreen(u.X, u.Z)));
                else Select(new List<Unit> { unit });
                return;
            }

            if (Selection.Count > 0) { Command(hit, ground); return; }

            var own = SelectedBuildingEntity;
            if (own != null && own.Owner == 0 && own.Def.Trains.Length > 0 && building == null)
            {
                float x = hit != null ? hit.X : ground.x, z = hit != null ? hit.Z : ground.z;
                Sim.CmdRally(0, own, x, z, hit);
                View.Ping(x, z, new Color32(255, 220, 90, 255));
                Sfx.Play(Sound.Order);
                return;
            }
            if (building != null) { SelectBuilding(building); return; }
            ClearSelection();
            if (unit != null && Sim.Mission != null && unit == Sim.Mission.Guide) hud.Toast(unit.Def.Name + " leads the way. Stay close");
            if (Simulation.IsAnimal(unit)) hud.Toast(unit.Def.Name + ". " + unit.Def.Hint);
        }

        void Command(Entity hit, Vector3 ground)
        {
            var building = hit as Building;
            if (building != null && building.Owner == 0)
            {
                // Villagers can use a building that needs work; otherwise tapping it selects it
                bool drop = false;
                foreach (var u in Selection) drop |= u.IsWorker && u.Carrying;
                bool useful = HasVillagers && (!building.Done || building.Hp < building.MaxHp || Simulation.IsField(building) || (building.IsDropOff && drop));
                if (building.Type == BuildingType.Hospital && building.Done) useful |= Selection.Exists(u => u.Hp < u.MaxHp); // off to be healed
                if (building.Type == BuildingType.Watchtower && building.Done && Selection.Exists(Simulation.CanClimb))
                {
                    useful |= Sim.Room(building) > 0;
                    if (!useful) hud.Toast("This tower is full");
                }
                if (!useful) { SelectBuilding(building); return; }
            }

            if ((HasSoldiers || HasVillagers) && Sim.AtPeace(hit)) { AttackMove = false; hud.Refresh(); Fail(((Unit)hit).YoungTime > 0 ? "It's only a little one. Let it grow" : "Nobody harms an animal near a monk"); return; }
            if (hit is ResourceNode && HasVillagers && !Simulation.Ripe((ResourceNode)hit)) hud.Toast("It's still growing");

            bool animal = Simulation.IsAnimal(hit), enemy = hit != null && (animal || Sim.Foe(0, hit));
            if (animal && !HasSoldiers && !HasVillagers) { }
            else if (animal && ((Unit)hit).Def.Temper > 0 && !HasSoldiers) hud.Toast("That's dangerous work for villagers. Send soldiers");
            else if (animal && !((Unit)hit).Def.Timid && !HasSoldiers && Selection.Count < 3) hud.Toast("Wild boar fight back. Three villagers together are safer");
            if (hit != null && (enemy || (building != null && building.Owner == 0) || (hit is ResourceNode && HasVillagers)))
            {
                Sim.CmdTarget(0, Selection, hit);
                View.Ping(hit.X, hit.Z, enemy ? new Color32(255, 80, 60, 255) : new Color32(255, 220, 90, 255));
            }
            else
            {
                Sim.CmdMove(0, Selection, ground.x, ground.z, AttackMove);
                View.Ping(ground.x, ground.z, AttackMove ? new Color32(255, 80, 60, 255) : new Color32(150, 255, 130, 255));
            }
            if (AttackMove) Did("AttackMove");
            AttackMove = false;
            hud.Refresh();
            Sfx.Play(Sound.Order);
        }

        public void StopUnits()
        {
            foreach (var u in Selection) Sim.CmdMove(0, new List<Unit> { u }, u.X, u.Z, false);
        }

        // ---------------------------------------------------------------- Building

        int PlaceWidth { get { return Defs.Of(PlacingType).Width(ghostTurned); } }
        int PlaceDepth { get { return Defs.Of(PlacingType).Depth(ghostTurned); } }
        Vector3 GhostCentre { get { return new Vector3(ghostX + PlaceWidth * 0.5f, 0, ghostY + PlaceDepth * 0.5f); } }

        /// <summary>A wall, trees, a road or grass are laid out block by block: a tap adds or removes one, a drag adds many.</summary>
        public bool PlacingWall { get { return Placing && Defs.Of(PlacingType).Line; } }
        public bool PlacingGate { get { return Placing && PlacingType == BuildingType.Gate; } }
        public int WallBlocks { get { return wall.Count; } }
        /// <summary>The price of the blocks laid out now.</summary>
        public Cost WallPrice { get { return Simulation.WallCost(wall.Count, PlacingType); } }

        void DrawGhost()
        {
            if (!PlacingWall) { View.ShowGhost(PlacingType, GhostCentre.x, GhostCentre.z, ghostTurned, Sim.CanPlace(PlacingType, ghostX, ghostY, 0, ghostTurned)); return; }
            wall.RemoveAll(t => !Sim.CanPlace(PlacingType, t.X, t.Y, 0)); // something else was built there
            View.ShowWallGhost(wall, Sim.Players[0].CanAfford(WallPrice), PlacingType);
            if (wall.Count != wallDrawn) { wallDrawn = wall.Count; hud.Refresh(); } // shows the price
        }

        /// <summary>Puts down one block, or takes it back if there is one.</summary>
        public void TapWall(Vector3 p)
        {
            MoveGhost(p);
            if (wall.RemoveAll(t => t.X == ghostX && t.Y == ghostY) > 0) { Sfx.Play(Sound.Order); return; }
            if (!Sim.CanPlace(PlacingType, ghostX, ghostY, 0)) { Fail("Can't build there"); return; }
            StartWall(p);
            Sfx.Play(Sound.Order);
        }

        public void StartWall(Vector3 p) { MoveGhost(p); AddBlocks(ghostX, ghostY); }

        /// <summary>Adds blocks along the way the finger goes, with no gaps.</summary>
        public void DragWall(Vector3 p)
        {
            int x = ghostX, y = ghostY;
            MoveGhost(p);
            if (x != ghostX || y != ghostY) AddBlocks(x, y);
        }

        void AddBlocks(int fromX, int fromY)
        {
            Sim.WallLine(0, fromX, fromY, ghostX, ghostY, stroke);
            foreach (var t in stroke)
            {
                if (!Sim.CanPlace(PlacingType, t.X, t.Y, 0) || wall.Exists(o => o.X == t.X && o.Y == t.Y)) continue;
                if (wall.Count >= Defs.WallLimit) { hud.Toast("Press Build first, then add more"); return; }
                wall.Add(t);
            }
        }

        public void TurnGhost()
        {
            var c = GhostCentre;
            ghostTurned = !ghostTurned;
            Settle(c);
        }

        /// <summary>A gate on a wall turns the way the wall runs.</summary>
        void TurnWithWall()
        {
            int x = ghostX + PlaceWidth / 2, y = ghostY + PlaceDepth / 2;
            bool alongX = Sim.WallAt(0, x - 1, y) != null || Sim.WallAt(0, x + 1, y) != null, alongZ = Sim.WallAt(0, x, y - 1) != null || Sim.WallAt(0, x, y + 1) != null;
            if (alongX != alongZ && ghostTurned != alongZ) TurnGhost();
        }

        public void BeginPlacing(BuildingType type)
        {
            var d = Defs.Of(type);
            if (Sim.Players[0].Age < d.Age) { Fail("Needs the " + Defs.Ages[d.Age].Name); return; }
            if (!Sim.Players[0].CanAfford(d.Cost)) { Fail("Not enough resources"); return; }
            PlacingType = type;
            Placing = true;
            ghostTurned = false;
            wall.Clear();
            MoveGhost(Cam.Focus);
            wallDrawn = 0;
            NudgeGhostToFreeSpot();
            hud.Refresh();
            hud.Toast(PlacingWall && type != BuildingType.Wall ? "Tap or drag on the ground, then press Build" : PlacingWall ? "Tap to put down a block, or drag for many. Tap a block to remove it. Two fingers move the map"
                : PlacingGate ? "Put it on a wall or on open ground, then press Build" : "Tap or drag to move it, then press Build");
        }

        void NudgeGhostToFreeSpot()
        {
            int cx = ghostX, cy = ghostY;
            for (int r = 0; r < 8; r++)
                for (int y = cy - r; y <= cy + r; y++)
                    for (int x = cx - r; x <= cx + r; x++)
                        if (Mathf.Max(Mathf.Abs(x - cx), Mathf.Abs(y - cy)) == r && Sim.CanPlace(PlacingType, x, y, 0, ghostTurned)) { ghostX = x; ghostY = y; return; }
        }

        public void MoveGhost(Vector3 p)
        {
            Settle(p);
            if (PlacingGate) TurnWithWall();
        }

        void Settle(Vector3 p)
        {
            ghostX = Mathf.Clamp(Mathf.RoundToInt(p.x - PlaceWidth * 0.5f), 0, Sim.Map.Size - PlaceWidth);
            ghostY = Mathf.Clamp(Mathf.RoundToInt(p.z - PlaceDepth * 0.5f), 0, Sim.Map.Size - PlaceDepth);
        }

        public bool OverGhost(Vector3 p)
        {
            return Mathf.Abs(p.x - GhostCentre.x) < PlaceWidth * 0.5f + 1f && Mathf.Abs(p.z - GhostCentre.z) < PlaceDepth * 0.5f + 1f;
        }

        public void ConfirmPlacing()
        {
            if (!Placing) return;
            if (PlacingWall)
            {
                string no = wall.Count == 0 ? "Tap the ground to put down a block" : Sim.CmdBuildWall(0, wall, Selection, PlacingType);
                if (no != null) { Fail(no); return; }
                wall.Clear(); // and ready for more
                Sfx.Play(Sound.Order);
                return;
            }
            string error = Sim.CmdBuild(0, PlacingType, ghostX, ghostY, Selection, ghostTurned);
            if (error != null) { Fail(error); return; }
            var placed = Sim.Buildings[Sim.Buildings.Count - 1];
            if (placed.Title.Length > 0) hud.Toast("Your people are building " + placed.Title);
            CancelPlacing();
            Sfx.Play(Sound.Order);
        }

        public void CancelPlacing()
        {
            if (!Placing) return;
            Placing = false;
            View.HideGhost();
            hud.Refresh();
        }

        public void Train(UnitType type) { Report(Sim.CmdTrain(0, SelectedBuildingEntity, type)); }
        public void Ceremony() { Report(Sim.CmdCeremony(0, SelectedBuildingEntity)); }
        public void Medicine() { Report(Sim.CmdMedicine(0, SelectedBuildingEntity)); }
        public void Advance() { Report(Sim.CmdAdvance(0, SelectedBuildingEntity)); }
        public void TakeDown()
        {
            var b = SelectedBuildingEntity;
            string error = Sim.CmdTakeDown(0, b);
            Report(error);
            if (error != null) return;
            hud.Toast(b.FullName + " taken down. You get back " + Simulation.TakeDownValue(b).ToWords());
            ClearSelection();
        }
        public void ComeDown() { Sim.CmdComeDown(0, SelectedBuildingEntity); Sfx.Play(Sound.Order); hud.Refresh(); }
        public void CancelTrain() { Sim.CmdCancelTrain(0, SelectedBuildingEntity); hud.Refresh(); }

        public void UseAbility(Unit hero) { Report(Sim.CmdAbility(0, hero)); }

        void Report(string error)
        {
            if (error != null) Fail(error); else { Sfx.Play(Sound.Order); hud.Refresh(); }
        }

        void Fail(string message) { hud.Toast(message); Sfx.Play(Sound.Error); }
    }
}
