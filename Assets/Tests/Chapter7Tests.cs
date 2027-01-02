using System.Collections.Generic;
using Lakpura;
using Lakpura.Sim;
using NUnit.Framework;
using UnityEngine;

/// <summary>Chapter 7: the king in the caves.</summary>
public class Chapter7Tests
{
    static Simulation Begin() { return MissionRunner.Start(Story.Mission("chapter7"), null); }
    static void Talk(Simulation sim) { sim.Mission.CloseScene(); while (sim.Mission.Dialogue != null) sim.Mission.CloseDialogue(); }
    static List<Unit> Mine(Simulation sim, System.Predicate<Unit> who) { return sim.Units.FindAll(u => !u.Dead && u.Owner == 0 && who(u)); }

    static void Build(Simulation sim, BuildingType type, int cx, int cy)
    {
        var workers = Mine(sim, u => u.IsWorker);
        if (workers.Count == 0 || !sim.Players[0].CanAfford(Defs.Of(type).Cost) || sim.Buildings.Exists(b => !b.Dead && b.Owner == 0 && !b.Done)) return;
        for (int r = 0; r < 12; r++)
            for (int y = cy - r; y <= cy + r; y++)
                for (int x = cx - r; x <= cx + r; x++)
                    if (sim.CanPlace(type, x, y, 0)) { sim.CmdBuild(0, type, x, y, workers.GetRange(0, System.Math.Min(3, workers.Count))); return; }
    }

    static void Economy(Simulation sim, int soldiers)
    {
        var p = sim.Players[0];
        var workers = Mine(sim, u => u.IsWorker);
        foreach (var b in sim.Buildings)
        {
            if (b.Dead || b.Owner != 0 || !b.Done || b.Queue.Count > 0) continue;
            if (b.Type == BuildingType.Cave && workers.Count < 14) sim.CmdTrain(0, b, UnitType.Villager);
            if (b.Type != BuildingType.Barracks || Mine(sim, u => u.IsMilitary).Count >= soldiers) continue;
            if (Mine(sim, u => u.Type == UnitType.Archer).Count < soldiers / 3) sim.CmdTrain(0, b, UnitType.Archer); else sim.CmdTrain(0, b, UnitType.Spearman);
        }
        if (p.PopUsed >= p.PopCap - 1) Build(sim, BuildingType.House, 14, 10);
        else if (!sim.HasFinished(0, BuildingType.Barracks) && (sim.Allowed == null || sim.Allowed.Contains(BuildingType.Barracks))) Build(sim, BuildingType.Barracks, 18, 12);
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
            sim.CmdTarget(0, new List<Unit> { v }, source);
        }
    }

    /// <summary>Goes on while no sentry is near, and stays where it is otherwise.</summary>
    static void Sneak(Simulation sim, float x, float z)
    {
        var all = Mine(sim, u => true);
        var king = sim.Mission.Find("valagamba");
        if (king == null || Simulation.Dist(king.X, king.Z, x, z) < 1f) return;
        float ahead = Mathf.Max(0.01f, Simulation.Dist(king.X, king.Z, x, z));
        float nx = king.X + (x - king.X) / ahead * 3f, nz = king.Z + (z - king.Z) / ahead * 3f;
        bool watched = sim.Units.Exists(u => !u.Dead && u.Owner == 1 && Simulation.Dist(u.X, u.Z, nx, nz) < 6.5f);
        if (watched && king.VeilTime <= 0) sim.CmdAbility(0, king);
        if (!watched || king.VeilTime > 1) sim.CmdMove(0, all, x, z, false);
        else if (king.VeilTime <= 0) sim.CmdMove(0, all, king.X, king.Z, false);
    }

    static void Player(Simulation sim)
    {
        var m = sim.Mission;
        string step = m.Current.id;
        if (step == "flee") { Sneak(sim, 31.5f, 23.2f); return; }
        if (step == "hide") return;
        if (step == "second") { Sneak(sim, 20.5f, 33.2f); return; }
        if (step == "third") { Sneak(sim, 31.5f, 12.2f); return; }
        if (step == "hills") { sim.CmdMove(0, Mine(sim, u => true), 14.5f, 13.6f, false); return; }
        Economy(sim, step == "work" || step == "name" ? 0 : step == "march" ? 40 : 24);
        var army = Mine(sim, u => u.IsMilitary);
        var idle = army.FindAll(u => u.Order == Order.Idle);
        if (step == "raids")
        {
            Entity target = null;
            foreach (string s in new[] { "store_south", "store_west", "store_east" }) { target = sim.Get(m.Named[s]); if (target != null) break; }
            if (target != null && army.Count >= 14 && idle.Count > army.Count / 2) sim.CmdMove(0, army, target.X, target.Z - 1.6f, true);
            else if (target != null) foreach (var u in idle) if (Simulation.Dist(u, target) < 5) sim.CmdTarget(0, new List<Unit> { u }, target);
        }
        else if (step == "leave" && idle.Count > 0) sim.CmdMove(0, idle, 24, 31.5f, true);
        else if (step == "camp")
        {
            var near = sim.Units.Find(u => !u.Dead && u.Owner == 1 && Simulation.Dist(u.X, u.Z, 14.5f, 14) < 22);
            if (idle.Count > 0) sim.CmdMove(0, idle, near != null ? near.X : 15, near != null ? near.Z : 14, true);
        }
        else if (step == "march" && (army.Count >= 34 || army.Exists(u => u.X > 30)) && idle.Count > army.Count / 2) sim.CmdMove(0, army, 48.5f, 45.6f, true);
    }

    static string Play(Simulation sim, int words)
    {
        var log = new System.Text.StringBuilder();
        string step = "";
        int lost = 0;
        for (int i = 0; sim.Time < 1500 && sim.Winner < 0; i++)
        {
            Talk(sim);
            if (sim.Mission.Choosing) sim.Mission.Choose(words);
            if (sim.Mission.Current.id != step)
            {
                step = sim.Mission.Current.id;
                log.Append(step + " at " + (int)sim.Time + " s with " + Mine(sim, u => u.IsMilitary).Count + (sim.Mission.Alarmed ? " (alarm)" : "") + "; ");
            }
            if (i % 20 == 0) Player(sim);
            sim.Step();
            foreach (var e in sim.Events) if (e.Kind == EventKind.UnitDied && e.Owner == 0) lost++;
            sim.Events.Clear();
        }
        log.Append("end at " + (int)sim.Time + " s, " + lost + " lost, " + sim.Mission.LoseText);
        if (sim.Winner < 0) foreach (var u in sim.Units) if (!u.Dead && u.Owner < 2 && !u.IsWorker) log.Append("; " + u.Owner + u.Type + " " + (int)u.X + "," + (int)u.Z);
        Debug.Log("Chapter 7, " + (words == 0 ? "words: " : "anger: ") + log);
        return log.ToString();
    }

    /// <summary>0: he keeps his temper both times. 1: he doesn't, as in the chronicle.</summary>
    [Test]
    public void CanBePlayedToTheEnd([Values(0, 1)] int words)
    {
        var sim = Begin();
        string log = Play(sim, words);
        Assert.AreEqual(0, sim.Winner, log);
        Assert.AreEqual(1 - words, sim.Mission.Flags["ch7_tanasiva"]);
        Assert.AreEqual(1 - words, sim.Mission.Flags["ch7_kapisisa"]);
        Assert.Greater(sim.Time, 420, log);
    }

    [Test]
    public void TheFlightIsLostWhenEveryoneIsCaught()
    {
        var sim = Begin();
        Talk(sim);
        foreach (var u in sim.Units) if (u.Owner == 0 && u.IsMilitary) u.Dead = true;
        for (int i = 0; i < 20 && sim.Winner < 0; i++) sim.Step();
        Assert.AreEqual(1, sim.Winner);
        Assert.AreEqual("ch7.lost", sim.Mission.LoseText);
    }

    [Test]
    public void LaterARaidThatFailsIsNotTheEnd()
    {
        var sim = Begin();
        for (int i = 0; i < 20 * 600 && sim.Mission.Current.id != "raids"; i++) { Talk(sim); if (sim.Mission.Choosing) sim.Mission.Choose(0); if (i % 20 == 0) Player(sim); sim.Step(); sim.Events.Clear(); }
        Assert.AreEqual("raids", sim.Mission.Current.id);
        foreach (var u in sim.Units) if (u.Owner == 0 && u.IsMilitary) u.Dead = true;
        for (int i = 0; i < 20 * 50; i++) { Talk(sim); sim.Step(); sim.Events.Clear(); }
        Assert.AreEqual(-1, sim.Winner);
        Assert.IsNotNull(sim.Mission.Find("valagamba"), "he comes back to the camp");
    }

    [Test]
    public void SoldiersPassTheCaveWithoutSeeingTheKing()
    {
        var sim = Begin();
        foreach (var u in sim.Units) if (u.Owner == 0) { u.X = 30.3f + u.Id % 5 * 0.6f; u.Z = 23.3f; }
        for (int i = 0; i < 20 * 45 && sim.Mission.Current.id != "second"; i++) { Talk(sim); sim.Step(); sim.Events.Clear(); }
        Assert.AreEqual("second", sim.Mission.Current.id);
        Assert.IsFalse(sim.Mission.Alarmed);
        Assert.AreEqual(4, Mine(sim, u => u.IsMilitary).Count);
        Assert.Greater(sim.Mission.Find("valagamba").Hp, 200, "he has rested");
    }

    [Test]
    public void EverythingCanBeReached()
    {
        var sim = Begin();
        var king = sim.Mission.Find("valagamba");
        int home = sim.Map.Region(0, (int)king.X, (int)king.Z);
        foreach (var p in new[] { new[] { 31, 23 }, new[] { 20, 33 }, new[] { 31, 12 }, new[] { 14, 13 }, new[] { 41, 17 }, new[] { 18, 42 }, new[] { 50, 30 }, new[] { 48, 46 }, new[] { 24, 31 } })
            Assert.AreEqual(home, sim.Map.Region(0, p[0], p[1]), p[0] + "," + p[1]);
    }
}
