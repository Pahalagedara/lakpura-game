using System;
using System.Collections.Generic;

namespace Lakpura.Sim
{
    /// <summary>One line of progress for the objective panel, such as food 40 of 100.</summary>
    public struct Progress
    {
        public string Key; // ResKind or BuildingType name, or "Time"
        public int Have, Need;
    }

    /// <summary>A place on the map the current step is about.</summary>
    public struct Goal { public float X, Z, R; }

    /// <summary>
    /// Plays a mission: watches the current step's triggers and carries out its actions.
    /// It can't show anything itself. The game reads Dialogue, Choosing and the camera request, and answers
    /// with CloseDialogue and Choose.
    /// </summary>
    public class MissionRunner
    {
        public readonly MissionDef Def;
        public readonly Dictionary<string, int> Flags = new Dictionary<string, int>();
        public readonly Dictionary<string, int> Named = new Dictionary<string, int>();
        public int StepIndex { get; private set; }
        public string Objective { get; private set; }
        /// <summary>Text key of the reason, once the mission is lost.</summary>
        public string LoseText { get; private set; }
        /// <summary>Goes up each time a step begins. The game saves when it changes.</summary>
        public int StepsEntered { get; private set; }

        public bool CameraWaiting;
        public float CameraX, CameraZ;

        /// <summary>A cut scene the game should play now (Resources/Cutscenes), or null. It answers with CloseScene.</summary>
        public string SceneId { get; private set; }

        readonly Simulation sim;
        readonly List<string> dialogues = new List<string>();
        /// <summary>A sentry has raised the alarm.</summary>
        public bool Alarmed { get; private set; }
        readonly Dictionary<string, int> fallen = new Dictionary<string, int>(); // ticks since each hero fell
        readonly HashSet<string> tasksDone = new HashSet<string>();
        bool alarmDue;
        int stepTicks;
        float held;
        int standing;       // buildings to destroy that stood when the step began
        int chosen = -1;
        string jump;
        int duelResult;     // 1: the player's king won, 2: the other one

        internal void DuelEnded(bool won) { duelResult = won ? 1 : 2; Flags["duel_won"] = won ? 1 : 0; }

        /// <summary>What a lesson can ask the player to do on the screen.</summary>
        public static readonly string[] Acts = { "MoveMap", "SelectVillager", "SelectCircle", "AttackMove" };
        readonly HashSet<string> acted = new HashSet<string>(); // during this step

        /// <summary>The game tells what the player did, as only it knows about fingers and selections.</summary>
        public void Act(string what) { acted.Add(what); }

        public StepDef Current { get { return Def.steps[StepIndex]; } }
        public DialogueDef Dialogue { get { return dialogues.Count > 0 ? Def.Dialogue(dialogues[0]) : null; } }
        public bool Choosing { get { return SceneId == null && dialogues.Count == 0 && Current.choices.Length > 0 && chosen < 0; } }
        /// <summary>The world stands still while someone is talking or the player has to choose.</summary>
        public bool Waiting { get { return SceneId != null || dialogues.Count > 0 || Choosing; } }

        MissionRunner(Simulation sim, MissionDef def) { this.sim = sim; Def = def; }

        /// <summary>Starts a mission from the beginning. Flags are the choices kept from earlier missions.</summary>
        public static Simulation Start(MissionDef def, Dictionary<string, int> flags)
        {
            var sim = new Simulation();
            var run = new MissionRunner(sim, def);
            sim.Mission = run;
            if (flags != null) foreach (var f in flags) run.Flags[f.Key] = f.Value;
            var p = sim.Players[0];
            p.Stock[0] = def.food; p.Stock[1] = def.wood; p.Stock[2] = def.gold;
            p.Age = def.age;
            if (def.allow.Length > 0) run.Allow(def.allow);
            // Buildings go first so that trees and water leave room for them
            foreach (var a in def.setup) if (!string.IsNullOrEmpty(a.building)) run.Do(a);
            MissionMap.Build(sim, def);
            foreach (var a in def.setup) if (string.IsNullOrEmpty(a.building)) run.Do(a);
            sim.UpdatePopulation();
            run.Enter(0);
            if (!def.clear) sim.EnableFog();
            return sim;
        }

        // ---------------------------------------------------------------- Running

        internal void Step(float dt)
        {
            if (sim.Winner >= 0 || Waiting) return;
            foreach (var l in Def.lose) if (Counts(l) && IsLost(l)) { Lose(l.text); return; }
            BringBackHeroes();
            if (alarmDue) { alarmDue = false; foreach (var a in Def.alarm) Do(a); }
            Lead(Current.guide);
            KeepCompany(Current.guide);
            float was = stepTicks * Defs.Tick, now = ++stepTicks * Defs.Tick;
            foreach (var a in Current.later) if (a.at > was && a.at <= now) Do(a);

            var step = Current;
            foreach (var task in step.tasks)
            {
                if (TaskDone(task)) continue;
                bool met = true;
                foreach (var t in task.when) met &= Met(t, dt);
                if (!met) continue;
                tasksDone.Add(task.id);
                foreach (var a in task.done) Do(a);
            }
            bool all = true;
            foreach (var t in step.when) all &= Met(t, dt);
            if (!all) return;

            foreach (var a in step.done) Do(a);
            if (sim.Winner >= 0) return;
            string next = jump ?? step.next;
            int index = string.IsNullOrEmpty(next) ? StepIndex + 1 : Def.StepIndex(next);
            if (index < 0 || index >= Def.steps.Length) throw new InvalidOperationException("No step after '" + step.id + "'");
            Enter(index);
        }

        public bool TaskDone(TaskDef t) { return tasksDone.Contains(t.id); }

        void Enter(int index)
        {
            StepIndex = index;
            Objective = Current.objective;
            held = 0;
            stepTicks = 0;
            chosen = -1;
            jump = null;
            acted.Clear();
            foreach (var a in Current.enter) Do(a);
            standing = 0;
            foreach (var t in Current.when) if (t.type == "BuildingDestroyed") standing = Count(t.building, t.owner, false);
            StepsEntered++;
        }

        /// <summary>The unit that leads the way now, or null. The player can't command it.</summary>
        public Unit Guide { get { var u = Find(Current.guide.unit); return u != null && u.Owner != 0 ? u : null; } }

        /// <summary>The guide walks ahead, and stands still when the follower falls too far behind.</summary>
        void Lead(GuideDef g)
        {
            var guide = Guide;
            if (guide == null) return;
            float left = Simulation.Dist(guide.X, guide.Z, g.x, g.y);
            var follower = Find(g.follower);
            float gap = follower == null ? float.MaxValue : Simulation.Dist(guide, follower);
            var danger = g.careful ? sim.DangerNear(guide, Defs.RoadDanger + (guide.Order == Order.Move ? 0f : 1.5f)) : null;
            bool ahead = follower != null && Simulation.Dist(follower.X, follower.Z, g.x, g.y) <= left; // no need to wait for them
            if (guide.Order == Order.Move)
            {
                if (danger == null && (ahead || gap <= Defs.GuideWaits)) return;
                sim.Halt(guide);
                if (danger != null) sim.Emit(EventKind.GuideAfraid, guide, false, danger.Type); else sim.Emit(EventKind.GuideWaits, guide);
            }
            else if (danger == null && left > 1f && (ahead || gap <= Defs.GuideGoesOn)) { sim.Send(guide, g.x, g.y); return; }
            if (follower == null || gap < 0.1f) return;
            guide.FaceX = (follower.X - guide.X) / gap; guide.FaceZ = (follower.Z - guide.Z) / gap;
        }

        /// <summary>The guide's friends come along by themselves, and stop a little way from them.</summary>
        void KeepCompany(GuideDef g)
        {
            var guide = Guide;
            if (guide == null) return;
            foreach (string name in g.company)
            {
                var u = Find(name);
                if (u == null || u.Order != Order.Idle) continue;
                float gap = Simulation.Dist(u, guide);
                if (gap <= Defs.CompanyGap) continue;
                float part = Defs.CompanyStops / gap;
                sim.Send(u, guide.X + (u.X - guide.X) * part, guide.Z + (u.Z - guide.Z) * part);
            }
        }

        public void CloseScene() { SceneId = null; }

        public void CloseDialogue() { if (dialogues.Count > 0) dialogues.RemoveAt(0); }

        public void Choose(int index)
        {
            if (!Choosing) return;
            var c = Current.choices[index];
            chosen = index;
            jump = string.IsNullOrEmpty(c.next) ? null : c.next;
            if (!string.IsNullOrEmpty(c.flag)) Flags[c.flag] = c.value;
        }

        internal void RaiseAlarm(Unit sentry)
        {
            if (Alarmed) return;
            Alarmed = alarmDue = true;
            sim.Emit(EventKind.Alarm, sentry);
        }

        void BringBackHeroes()
        {
            foreach (string name in Def.respawn)
            {
                if (!Defeated(name)) continue;
                int ticks;
                fallen.TryGetValue(name, out ticks);
                fallen[name] = ++ticks;
                if (ticks * Defs.Tick < Defs.HeroReturnTime) continue;
                var palace = sim.Buildings.Find(b => !b.Dead && b.Done && b.Owner == 0 && b.Type == BuildingType.Palace)
                    ?? sim.Buildings.Find(b => !b.Dead && b.Owner == 0 && b.IsDropOff) // before there is a palace
                    ?? sim.Buildings.Find(b => b.Type == BuildingType.Cave); // or any home at all
                var first = Array.Find(Def.setup, a => a.name == name);
                if (palace == null || first == null) continue;
                fallen.Remove(name);
                var u = sim.SpawnUnit(0, Names.Parse<UnitType>(first.unit), palace.X, palace.Z - palace.Size * 0.5f - 0.5f);
                Named[name] = u.Id;
                sim.Emit(EventKind.HeroBack, u);
            }
        }

        /// <summary>Whether this kind of hero comes back after falling.</summary>
        public bool Returns(UnitType type)
        {
            foreach (var a in Def.setup) if (!string.IsNullOrEmpty(a.name) && a.unit == type.ToString() && Array.IndexOf(Def.respawn, a.name) >= 0) return true;
            return false;
        }

        void Lose(string text) { LoseText = text; sim.Winner = 1; }

        bool Counts(LoseDef l)
        {
            return (string.IsNullOrEmpty(l.from) || StepIndex >= Def.StepIndex(l.from)) && (string.IsNullOrEmpty(l.before) || StepIndex < Def.StepIndex(l.before));
        }

        bool IsLost(LoseDef l)
        {
            if (l.type == "UnitDefeated") return Defeated(l.unit);
            if (l.type == "DuelLost") return duelResult == 2;
            if (l.type == "FewPeople") return sim.Drought && sim.People(0) < l.count;
            if (l.type == "NoPalace") return !sim.HasFinished(0, BuildingType.Palace);
            if (l.type == "NoArmy") return !sim.Units.Exists(u => !u.Dead && u.Owner == 0 && u.IsMilitary);
            if (l.type == "NoHome" && sim.HasFinished(0, BuildingType.Palace)) return false; // it can train new villagers
            if (l.type != "NoVillagers" && l.type != "NoHome") throw new ArgumentException("Unknown way to lose: " + l.type);
            foreach (var u in sim.Units) if (!u.Dead && u.Owner == 0 && u.Type == UnitType.Villager) return false;
            return true;
        }

        public Unit Find(string name)
        {
            int id;
            return !string.IsNullOrEmpty(name) && Named.TryGetValue(name, out id) ? sim.Get(id) as Unit : null;
        }

        bool Defeated(string name) { return Named.ContainsKey(name) && sim.Get(Named[name]) == null; }

        bool GroupDefeated(string group)
        {
            for (int i = 0; Named.ContainsKey(group + "#" + i); i++) if (Find(group + "#" + i) != null) return false;
            return true;
        }

        int Count(string type, int owner, bool finished, TriggerDef at = null)
        {
            var t = Names.Parse<BuildingType>(type);
            int n = 0;
            foreach (var b in sim.Buildings) if (!b.Dead && b.Owner == owner && b.Type == t && (b.Done || !finished)
                && (at == null || at.r <= 0 || Simulation.Dist(b.X, b.Z, at.x, at.y) <= at.r)) n++;
            return n;
        }

        // ---------------------------------------------------------------- Triggers

        bool Met(TriggerDef t, float dt)
        {
            switch (Names.Parse<TriggerType>(t.type))
            {
                case TriggerType.EnterArea: return Inside(t);
                case TriggerType.HaveResources:
                    for (int k = 0; k < 3; k++) if (Have(t, k) < Need(t, k)) return false;
                    return true;
                case TriggerType.BuildingFinished: return Count(t.building, t.owner, true, t) >= t.count;
                case TriggerType.UnitDefeated: return Defeated(t.unit);
                case TriggerType.BuildingDestroyed: // or all gone already, before this step began
                    int left = Count(t.building, t.owner, false);
                    return left == 0 || standing - left >= t.count;
                case TriggerType.HoldTime:
                    if (t.r <= 0 || Inside(t)) held += dt;
                    return held >= t.seconds;
                case TriggerType.GroupDefeated: return GroupDefeated(t.group);
                case TriggerType.TasksDone: return CountTasks() >= t.count;
                case TriggerType.Age: return sim.Players[t.owner].Age >= t.count;
                case TriggerType.DuelOver: return duelResult != 0;
                case TriggerType.Did: return acted.Contains(t.act);
                case TriggerType.HaveUnits: return CountUnits(t) >= t.count;
                case TriggerType.OnTower: return CountOnTowers(t.owner) >= t.count;
                case TriggerType.Watered: return CountWatered(t.owner) >= t.count;
                case TriggerType.Whole:
                    if (string.IsNullOrEmpty(t.unit)) return !sim.Units.Exists(u => !u.Dead && u.Owner == t.owner && u.Hp < u.MaxHp);
                    var whole = sim.Get(Named[t.unit]);
                    return whole == null || whole.Hp >= whole.MaxHp;
                case TriggerType.People: return sim.People(t.owner) >= t.count;
                case TriggerType.DialogueEnded: return dialogues.Count == 0;
                default: return chosen >= 0;
            }
        }

        /// <summary>The named unit is in the area or, without a name, any of the player's units.</summary>
        bool Inside(TriggerDef t)
        {
            if (!string.IsNullOrEmpty(t.unit))
            {
                var u = Find(t.unit);
                return u != null && Simulation.Dist(u.X, u.Z, t.x, t.y) <= t.r;
            }
            foreach (var u in sim.Units) if (!u.Dead && u.Owner == t.owner && Simulation.Dist(u.X, u.Z, t.x, t.y) <= t.r) return true;
            return false;
        }

        int CountUnits(TriggerDef t) { var type = Names.Parse<UnitType>(t.unit); return sim.Units.FindAll(u => !u.Dead && u.Owner == t.owner && u.Type == type).Count; }
        int CountOnTowers(int owner) { return sim.Units.FindAll(u => !u.Dead && u.Owner == owner && u.Tower != 0).Count; }
        int CountWatered(int owner) { return sim.Buildings.FindAll(b => !b.Dead && b.Done && b.Owner == owner && b.Type == BuildingType.Farm && sim.Watered(b)).Count; }

        int CountTasks() { int n = 0; foreach (var t in Current.tasks) if (TaskDone(t)) n++; return n; }

        static int Need(TriggerDef t, int kind) { return kind == 0 ? t.food : kind == 1 ? t.wood : t.gold; }
        int Have(TriggerDef t, int kind) { var p = sim.Players[0]; return (int)(t.gathered ? p.GatheredOf[kind] : p.Stock[kind]); }

        /// <summary>Fills a list with how far the current step has come.</summary>
        public void GetProgress(List<Progress> list)
        {
            list.Clear();
            foreach (var t in Current.when)
            {
                if (t.type == "HaveResources")
                    for (int k = 0; k < 3; k++) { if (Need(t, k) > 0) Add(list, ((ResKind)k).ToString(), Have(t, k), Need(t, k)); }
                else if (t.type == "BuildingFinished") Add(list, t.building, Count(t.building, t.owner, true), t.count);
                else if (t.type == "BuildingDestroyed") Add(list, t.building, standing - Count(t.building, t.owner, false), t.count);
                else if (t.type == "HoldTime") Add(list, "Time", (int)held, (int)t.seconds);
                else if (t.type == "Age") Add(list, "Age" + t.count, sim.Players[t.owner].Age >= t.count ? 1 : 0, 1);
                else if (t.type == "HaveUnits") Add(list, t.unit, CountUnits(t), t.count);
                else if (t.type == "OnTower") Add(list, t.type, CountOnTowers(t.owner), t.count);
                else if (t.type == "Watered") Add(list, "Farm", CountWatered(t.owner), t.count);
                else if (t.type == "People") Add(list, "People", sim.People(t.owner), t.count);
                else if (t.type == "TasksDone") Add(list, Current.counts, CountTasks(), t.count);
            }
        }

        /// <summary>Fills a list with the places to mark on the map.</summary>
        public void GetGoals(List<Goal> list)
        {
            list.Clear();
            GetGoals(Current.when, list);
            foreach (var task in Current.tasks) if (!TaskDone(task)) GetGoals(task.when, list);
        }

        void GetGoals(TriggerDef[] when, List<Goal> list)
        {
            foreach (var t in when)
            {
                if (t.r > 0) { if (!list.Exists(g => g.X == t.x && g.Z == t.y)) list.Add(new Goal { X = t.x, Z = t.y, R = t.r }); }
                else if (t.type == "UnitDefeated" || t.type == "Whole")
                {
                    int id;
                    var e = !string.IsNullOrEmpty(t.unit) && Named.TryGetValue(t.unit, out id) ? sim.Get(id) : null;
                    var b = e as Building;
                    if (e != null) list.Add(new Goal { X = e.X, Z = e.Z, R = b != null ? Math.Max(b.Width, b.Depth) * 0.5f + 0.7f : 0.8f });
                }
                else if (t.type == "BuildingDestroyed")
                    foreach (var b in sim.Buildings)
                        if (!b.Dead && b.Owner == t.owner && b.Type.ToString() == t.building) list.Add(new Goal { X = b.X, Z = b.Z, R = b.Size * 0.5f + 0.7f });
            }
        }

        static void Add(List<Progress> list, string key, int have, int need)
        {
            list.Add(new Progress { Key = key, Have = Math.Max(0, Math.Min(have, need)), Need = need });
        }

        // ---------------------------------------------------------------- Actions

        void Do(ActionDef a)
        {
            int flag = 0;
            if (!string.IsNullOrEmpty(a.ifFlag)) { Flags.TryGetValue(a.ifFlag, out flag); if (flag != a.ifValue) return; }
            int count = a.count;
            if (!string.IsNullOrEmpty(a.countFlag) && !Flags.TryGetValue(a.countFlag, out count)) count = 0;

            switch (Names.Parse<ActionType>(a.type))
            {
                case ActionType.Spawn:
                    if (!string.IsNullOrEmpty(a.building))
                    {
                        var b = sim.SpawnBuilding(a.owner, Names.Parse<BuildingType>(a.building), (int)a.x, (int)a.y, true, a.turned);
                        if (!string.IsNullOrEmpty(a.name)) Named[a.name] = b.Id;
                        return;
                    }
                    var made = new List<Unit>();
                    for (int i = 0; i < count; i++)
                    {
                        // A loose row, so that they don't start on top of each other
                        float dx = count == 1 ? 0 : (i % 4 - 1.5f) * 0.8f, dz = count == 1 ? 0 : i / 4 * 0.9f;
                        var u = sim.SpawnUnit(a.owner, Names.Parse<UnitType>(a.unit), a.x + dx, a.y + dz);
                        u.FaceX = 0; u.FaceZ = -1;
                        u.Sentry = a.sentry;
                        if (a.patrol) { u.Patrol = true; u.PatrolX = u.X; u.PatrolZ = u.Z; u.PatrolX2 = a.toX + dx; u.PatrolZ2 = a.toY + dz; }
                        if (!string.IsNullOrEmpty(a.group)) Named[a.group + "#" + i] = u.Id;
                        if (a.hp > 0) u.Hp = u.MaxHp = a.hp;
                        if (!string.IsNullOrEmpty(a.name)) Named[a.name] = u.Id;
                        if (!string.IsNullOrEmpty(a.tower)) { u.Tower = Named[a.tower]; var top = sim.Get(u.Tower); u.PostX = u.X; u.PostZ = u.Z; u.X = top.X; u.Z = top.Z; }
                        made.Add(u);
                    }
                    if (a.send) sim.CmdMove(a.owner, made, a.toX, a.toY, true);
                    return;

                case ActionType.Remove: Remove(a, count); return;
                case ActionType.ChangeOwner:
                    foreach (var u in sim.Units)
                        if (!u.Dead && (string.IsNullOrEmpty(a.name) ? u.Owner == a.from && Near(a, u) : Find(a.name) == u)) sim.Join(u, a.owner);
                    if (!string.IsNullOrEmpty(a.name)) return;
                    foreach (var b in sim.Buildings) if (!b.Dead && b.Owner == a.from && Near(a, b)) { b.Owner = a.owner; b.Queue.Clear(); sim.OpenGate(b); }
                    return;
                case ActionType.ShowDialogue:
                    if (Def.Dialogue(a.text) == null) throw new ArgumentException("No dialogue called '" + a.text + "'");
                    dialogues.Add(a.text);
                    return;
                case ActionType.Drought: sim.Drought = a.value != 0; return;
                case ActionType.Appetite: sim.Appetite = a.value; return;
                case ActionType.GatherBonus: sim.GatherBonus = a.value / 100f; return;
                case ActionType.Hurt:
                    if (!string.IsNullOrEmpty(a.name)) { var one = sim.Get(Named[a.name]); if (one != null) one.Hp = one.MaxHp * a.value / 100f; return; }
                    foreach (var u in sim.Units) if (!u.Dead && u.Owner == a.owner) u.Hp = Math.Min(u.Hp, u.MaxHp * a.value / 100f);
                    return;
                case ActionType.PlayScene: SceneId = a.text; return;
                case ActionType.SetFlag: Flags[a.flag] = a.value; return;
                case ActionType.AddToFlag: Flags.TryGetValue(a.flag, out flag); Flags[a.flag] = flag + a.value; return;
                case ActionType.Duel:
                    duelResult = 0;
                    sim.StartDuel(Names.Parse<UnitType>(a.list[0]), Names.Parse<UnitType>(a.list[1]), a.x, a.y, a.r, a.hp);
                    return;
                case ActionType.GiveResources: sim.Players[a.owner].Refund(new Cost(a.food, a.wood, a.gold)); return;
                case ActionType.MoveCamera: CameraWaiting = true; CameraX = a.x; CameraZ = a.y; return;
                case ActionType.SetObjective: Objective = a.text; return;
                case ActionType.Allow: Allow(a.list); return;
                case ActionType.AllowUnits: foreach (var n in a.list) sim.ExtraUnits.Add(Names.Parse<UnitType>(n)); return;
                case ActionType.StandDown:
                    var watch = sim.Units.FindAll(u => !u.Dead && u.Sentry);
                    foreach (var u in watch) { u.Sentry = u.Patrol = false; u.SpotTime = 0; }
                    if (watch.Count > 0) sim.CmdMove(watch[0].Owner, watch, a.toX, a.toY, false);
                    return;
                case ActionType.Win: sim.Winner = 0; return;
                case ActionType.Lose: Lose(a.text); return;
            }
        }

        static bool Near(ActionDef a, Entity e) { return a.r <= 0 || Simulation.Dist(e.X, e.Z, a.x, a.y) <= a.r; }

        void Allow(string[] names)
        {
            if (sim.Allowed == null) sim.Allowed = new HashSet<BuildingType>();
            foreach (var n in names) sim.Allowed.Add(Names.Parse<BuildingType>(n));
        }

        /// <summary>Takes away a named unit, or the ones nearest to a point. The number taken is kept in the flag.</summary>
        void Remove(ActionDef a, int count)
        {
            if (!string.IsNullOrEmpty(a.name)) { var one = Find(a.name); Named.Remove(a.name); if (one != null) sim.Vanish(one); return; }
            var type = Names.Parse<UnitType>(a.unit);
            var found = sim.Units.FindAll(u => !u.Dead && u.Owner == a.owner && u.Type == type);
            found.Sort((p, q) => Simulation.Dist(p.X, p.Z, a.x, a.y).CompareTo(Simulation.Dist(q.X, q.Z, a.x, a.y)));
            int take = Math.Max(0, Math.Min(count, found.Count - a.keep));
            for (int i = 0; i < take; i++) sim.Vanish(found[i]);
            if (!string.IsNullOrEmpty(a.flag)) Flags[a.flag] = take;
        }

        // ---------------------------------------------------------------- Saving

        internal void Save(SaveData s)
        {
            s.mission = Def.id;
            s.step = StepIndex;
            s.objective = Objective;
            s.held = held;
            s.standing = standing;
            s.stepTicks = stepTicks;
            s.alarmed = Alarmed;
            s.duelResult = duelResult;
            s.tasks = new string[tasksDone.Count];
            tasksDone.CopyTo(s.tasks);
            s.fallen = SaveData.Pack(fallen);
            s.dialogues = dialogues.ToArray();
            s.scene = SceneId;
            s.flags = SaveData.Pack(Flags);
            s.named = SaveData.Pack(Named);
        }

        internal static void Load(Simulation sim, MissionDef def, SaveData s)
        {
            if (def.id != s.mission || s.step < 0 || s.step >= def.steps.Length) throw new ArgumentException("The save belongs to another mission");
            var run = new MissionRunner(sim, def) { StepIndex = s.step, Objective = s.objective, held = s.held, standing = s.standing, stepTicks = s.stepTicks, Alarmed = s.alarmed, duelResult = s.duelResult };
            foreach (string d in s.dialogues) if (def.Dialogue(d) != null) run.dialogues.Add(d); // an update may have removed one
            if (!string.IsNullOrEmpty(s.scene)) run.SceneId = s.scene;
            SaveData.Unpack(s.flags, run.Flags);
            SaveData.Unpack(s.named, run.Named);
            SaveData.Unpack(s.fallen, run.fallen);
            run.tasksDone.UnionWith(s.tasks);
            sim.Mission = run;
        }
    }
}
