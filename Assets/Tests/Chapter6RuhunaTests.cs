using System.Collections.Generic;
using Lakpura;
using Lakpura.Sim;
using NUnit.Framework;
using UnityEngine;

/// <summary>Chapter 6.1: the ten warriors.</summary>
public class Chapter6RuhunaTests
{
    static readonly string[] Ten = { "nandhimitta", "suranimila", "mahasona", "gothaimbara", "theraputtabhaya", "bharana", "velusumana", "khanjadeva", "phussadeva", "labhiyavasabha" };

    static Simulation Begin() { return MissionRunner.Start(Story.Mission("chapter6_ruhuna"), null); }
    static void Talk(Simulation sim) { sim.Mission.CloseScene(); while (sim.Mission.Dialogue != null) sim.Mission.CloseDialogue(); }
    static List<Unit> One(Unit u) { return new List<Unit> { u }; }
    static void Go(Simulation sim, string name, float x, float z)
    {
        var u = sim.Mission.Find(name);
        if (u != null && u.Order == Order.Idle && Simulation.Dist(u.X, u.Z, x, z) > 1f) sim.CmdMove(0, One(u), x, z, false);
    }
    static bool Left(MissionRunner m, string task) { foreach (var t in m.Current.tasks) if (t.id == task) return !m.TaskDone(t); return false; }

    /// <summary>Villagers work; soldiers, houses, and whatever the story asks for.</summary>
    static void Economy(Simulation sim, int spearmen, int archers)
    {
        var p = sim.Players[0];
        var mine = sim.Buildings.FindAll(b => !b.Dead && b.Owner == 0 && b.Done);
        var workers = sim.Units.FindAll(u => !u.Dead && u.Owner == 0 && u.IsWorker);
        foreach (var b in mine)
        {
            if (b.Queue.Count > 0) continue;
            if (b.Type == BuildingType.Palace && workers.Count < 12) sim.CmdTrain(0, b, UnitType.Villager);
            if (b.Type != BuildingType.Barracks) continue;
            if (sim.Units.FindAll(u => !u.Dead && u.Owner == 0 && u.Type == UnitType.Archer).Count < archers) sim.CmdTrain(0, b, UnitType.Archer);
            else if (sim.Units.FindAll(u => !u.Dead && u.Owner == 0 && u.Type == UnitType.Spearman).Count < spearmen) sim.CmdTrain(0, b, UnitType.Spearman);
        }
        if (p.PopUsed >= p.PopCap - 1) Build(sim, BuildingType.House, 15, 15, 14);
        var counts = new int[3];
        foreach (var v in workers) if (v.Order != Order.Idle && v.Order != Order.Build) counts[(int)v.GatherKind]++;
        foreach (var v in workers)
        {
            if (v.Order != Order.Idle) continue;
            var kind = counts[0] <= counts[1] && counts[0] <= counts[2] ? ResKind.Food : counts[1] <= counts[2] ? ResKind.Wood : ResKind.Gold;
            var source = sim.FindSource(v, kind, 30f);
            if (source == null) continue;
            counts[(int)kind]++;
            v.GatherKind = kind;
            sim.CmdTarget(0, One(v), source);
        }
    }

    static void Build(Simulation sim, BuildingType type, int cx, int cy, int most)
    {
        if (!sim.Players[0].CanAfford(Defs.Of(type).Cost) || sim.Buildings.Exists(b => !b.Dead && b.Owner == 0 && !b.Done)) return;
        var workers = sim.Units.FindAll(u => !u.Dead && u.Owner == 0 && u.IsWorker);
        workers.Sort((a, b) => Simulation.Dist(a.X, a.Z, cx, cy).CompareTo(Simulation.Dist(b.X, b.Z, cx, cy)));
        for (int r = 0; r < most; r++)
            for (int y = cy - r; y <= cy + r; y++)
                for (int x = cx - r; x <= cx + r; x++)
                    if (sim.CanPlace(type, x, y, 0)) { sim.CmdBuild(0, type, x, y, workers.GetRange(0, System.Math.Min(3, workers.Count))); return; }
    }

    static void Player(Simulation sim)
    {
        var m = sim.Mission;
        string step = m.Current.id;
        bool saving = step == "guard";
        Economy(sim, saving ? 0 : 8, saving || step == "lazy" ? 0 : 6);
        var army = sim.Units.FindAll(u => !u.Dead && u.Owner == 0 && u.IsMilitary && u.Type != UnitType.Gemunu && u.Type != UnitType.Kavantissa && !(u.Type == UnitType.Suranimila && step == "east"));
        var idle = army.FindAll(u => u.Order == Order.Idle);
        var p = sim.Players[0];
        if (step == "guard") Build(sim, BuildingType.Barracks, 17, 23, 8);
        else if (step == "lazy") Go(sim, "gemunu", 28.5f, 14.5f);
        else if (step == "errand") Go(sim, "suranimila", 44.5f, 14.5f);
        else if (step == "back") Go(sim, "suranimila", 16.5f, 18.5f);
        else if (step == "west")
        {
            if (Left(m, "gothaimbara")) Build(sim, BuildingType.Farm, 10, 27, 5);
            if (Left(m, "theraputtabhaya")) Go(sim, "gemunu", 20.5f, 30.5f); else if (Left(m, "mahasona")) Go(sim, "gemunu", 10.5f, 38.5f);
        }
        else if (step == "east")
        {
            if (Left(m, "labhiyavasabha")) Build(sim, BuildingType.Reservoir, 33, 25, 6);
            if (Left(m, "bharana")) Go(sim, "suranimila", 44.5f, 22.5f);
            if (Left(m, "phussadeva")) Go(sim, "gemunu", 36.5f, 9.5f);
            var boar = sim.Units.Find(u => !u.Dead && u.Type == UnitType.Boar);
            if (Left(m, "khanjadeva") && boar != null && idle.Count > 0) sim.CmdTarget(0, idle, boar);
        }
        else if (step == "river")
        {
            if (Left(m, "nandhimitta") && idle.Count > 0) sim.CmdMove(0, idle, 30, 47.5f, true);
            if (Left(m, "velusumana")) Go(sim, "gemunu", 47.5f, 28.5f);
        }
        else if (step == "council" || step == "no") Go(sim, "gemunu", 16.5f, 18.5f);
        else if (step == "fords")
        {
            Unit near = null;
            foreach (var u in sim.Units) if (!u.Dead && u.Owner == 1 && (near == null || Simulation.Dist(u.X, u.Z, 38, 38) < Simulation.Dist(near.X, near.Z, 38, 38))) near = u;
            if (near != null && idle.Count > 0) sim.CmdMove(0, idle, near.X, near.Z, true);
        }
        else if (step == "anger") Go(sim, "gemunu", 12.5f, 46.5f);
    }

    [Test]
    public void CanBePlayedToTheEnd()
    {
        var sim = Begin();
        foreach (string n in Ten) Assert.AreEqual(Simulation.Neutral, sim.Mission.Find(n).Owner, n + " hasn't been found yet");
        var log = new System.Text.StringBuilder();
        string step = "";
        int lost = 0, fell = 0;
        for (int i = 0; sim.Time < 2400 && sim.Winner < 0; i++)
        {
            Talk(sim);
            if (sim.Mission.Current.id != step)
            {
                step = sim.Mission.Current.id;
                log.Append(step + " at " + (int)sim.Time + " s with " + sim.Units.FindAll(u => !u.Dead && u.Owner == 0 && u.IsMilitary).Count + "; ");
                if (step == "council") foreach (string n in Ten) Assert.IsTrue(sim.Mission.Find(n) == null || sim.Mission.Find(n).Owner == 0, n + " has joined");
            }
            if (i % 20 == 0) Player(sim);
            sim.Step();
            foreach (var e in sim.Events) { if (e.Kind == EventKind.UnitDied && e.Owner == 0) lost++; if (e.Kind == EventKind.HeroFell) fell++; }
            sim.Events.Clear();
        }
        log.Append("end at " + (int)sim.Time + " s, " + lost + " lost, heroes fell " + fell + " times");
        if (sim.Winner < 0)
        {
            foreach (var t in sim.Mission.Current.tasks) if (!sim.Mission.TaskDone(t)) log.Append(" open: " + t.id);
            foreach (var u in sim.Units) if (!u.Dead && u.Owner == 1) log.Append("; " + u.Type + " " + (int)u.X + "," + (int)u.Z);
        }
        Debug.Log(log);
        Assert.AreEqual(0, sim.Winner, log + " " + sim.Mission.LoseText);
        Assert.Greater(sim.Time, 300, log.ToString());
    }

    [Test]
    public void EverythingCanBeReached()
    {
        var sim = Begin();
        var from = sim.Mission.Find("gemunu");
        int home = sim.Map.Region(0, (int)from.X, (int)from.Z);
        foreach (string n in Ten) { var u = sim.Mission.Find(n); Assert.AreEqual(home, sim.Map.Region(0, (int)u.X, (int)u.Z), n); }
        foreach (var p in new[] { new[] { 36, 57 }, new[] { 57, 36 }, new[] { 44, 14 }, new[] { 12, 46 } }) Assert.AreEqual(home, sim.Map.Region(0, p[0], p[1]), p[0] + "," + p[1]);
    }

    [Test]
    public void AFallenWarriorComesBack()
    {
        var sim = Begin();
        Talk(sim);
        var u = sim.Mission.Find("gemunu");
        u.Hp = 0; u.Dead = true;
        for (int i = 0; i < 20 * 50; i++) { Talk(sim); sim.Step(); sim.Events.Clear(); }
        Assert.IsNotNull(sim.Mission.Find("gemunu"));
    }

    [Test]
    public void CanBeSavedHalfway()
    {
        var sim = Begin();
        for (int i = 0; i < 20 * 120; i++) { Talk(sim); if (i % 20 == 0) Player(sim); sim.Step(); sim.Events.Clear(); }
        var again = Simulation.Load(JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(sim.Save())), Story.Mission("chapter6_ruhuna"));
        Assert.AreEqual(sim.Mission.Current.id, again.Mission.Current.id);
        foreach (string n in Ten) Assert.AreEqual(sim.Mission.Find(n).Owner, again.Mission.Find(n).Owner, n);
    }
}
