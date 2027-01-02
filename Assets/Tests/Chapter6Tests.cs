using System.Collections.Generic;
using Lakpura;
using Lakpura.Sim;
using NUnit.Framework;
using UnityEngine;

public class Chapter6Tests
{
    static void Talk(Simulation sim) { sim.Mission.CloseScene(); while (sim.Mission.Dialogue != null) sim.Mission.CloseDialogue(); }
    static List<Unit> One(Unit u) { return new List<Unit> { u }; }
    static List<Unit> Army(Simulation sim) { return sim.Units.FindAll(u => !u.Dead && u.Owner == 0 && u.IsMilitary && u.Tower == 0); }

    /// <summary>Villagers work, and the money goes into soldiers.</summary>
    static void Economy(Simulation sim, int soldiers)
    {
        var p = sim.Players[0];
        var mine = sim.Buildings.FindAll(b => !b.Dead && b.Owner == 0 && b.Done);
        foreach (var b in mine)
        {
            if (b.Queue.Count > 0) continue;
            if (b.Type == BuildingType.Palace && sim.Units.FindAll(u => !u.Dead && u.Owner == 0 && u.IsWorker).Count < 14) sim.CmdTrain(0, b, UnitType.Villager);
            if (Army(sim).Count >= soldiers) continue;
            if (b.Type == BuildingType.ElephantStable) sim.CmdTrain(0, b, UnitType.Elephant);
            if (b.Type == BuildingType.Barracks) sim.CmdTrain(0, b, UnitType.Spearman);
        }
        var workers = sim.Units.FindAll(u => !u.Dead && u.Owner == 0 && u.IsWorker);
        if (p.PopUsed >= p.PopCap - 1 && p.Get(ResKind.Wood) >= 40 && !sim.Buildings.Exists(b => b.Owner == 0 && !b.Done) && workers.Count > 0)
        {
            var palace = mine.Find(b => b.Type == BuildingType.Palace);
            for (int r = 3; r < 14 && palace != null; r++)
                for (int y = palace.TileY - r; y <= palace.TileY + r; y++)
                    for (int x = palace.TileX - r; x <= palace.TileX + r; x++)
                        if (sim.CanPlace(BuildingType.House, x, y, 0)) { sim.CmdBuild(0, BuildingType.House, x, y, workers.GetRange(0, 1)); r = 99; y = 99; break; }
        }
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

    static void PlayDutugemunu(Simulation sim)
    {
        var m = sim.Mission;
        var king = m.Find("dutugemunu"); var kandula = m.Find("kandula");
        string step = m.Current.id;
        if (step == "duel") return;
        Economy(sim, 34);
        var army = Army(sim);
        var idle = army.FindAll(u => u.Order == Order.Idle);
        if (step == "forts")
        {
            bool a = m.TaskDone(m.Current.tasks[0]);
            float x = a ? 37.5f : 15.5f, z = a ? 15.5f : 37.5f;
            if (idle.Count > army.Count / 2 && army.Count > 11) sim.CmdMove(0, army, x, z, true);
        }
        else if (step == "walls") { if (idle.Count > 0) sim.CmdMove(0, idle, 25, 24.5f, false); }
        else if (step == "siege")
        {
            if (idle.Count < 20 && !army.Exists(u => Simulation.Dist(u.X, u.Z, 34, 34) < 9)) return; // all together
            var gate = sim.Buildings.Find(b => !b.Dead && b.Owner == 1 && b.Type == BuildingType.Gate && !b.Turned);
            var palace = sim.Buildings.Find(b => !b.Dead && b.Owner == 1 && b.Type == BuildingType.Palace);
            if (palace == null) return; // just taken; the next step starts in a moment
            if (kandula != null && kandula.Working) sim.CmdAbility(0, kandula);
            if (king != null && king.Working) sim.CmdAbility(0, king);
            var beasts = idle.FindAll(u => u.Def.Big);
            if (gate != null) { sim.CmdTarget(0, beasts, gate); if (beasts.Count == 0 && idle.Count > 0) sim.CmdMove(0, idle, 34.5f, 24.5f, true); }
            else if (idle.Count > 0) { if (Simulation.Dist(idle[0], palace) < 4) sim.CmdTarget(0, idle, palace); else sim.CmdMove(0, idle, palace.X, palace.Z - 2.5f, true); }
        }
        else if (step == "city" && king != null && king.Order == Order.Idle) sim.CmdMove(0, One(king), 42.5f, 43.5f, false);
    }

    static void PlayElara(Simulation sim, bool fair)
    {
        var m = sim.Mission;
        string step = m.Current.id;
        if (m.Choosing) { m.Choose(fair ? 0 : 1); return; }
        if (step == "duel") return;
        Economy(sim, 28);
        var king = m.Find("elara");
        if (king == null) return;
        if (step.StartsWith("bell") && king.Order == Order.Idle) sim.CmdMove(0, One(king), 33.8f, 39.4f, false);
        if (step == "field" && king.Order == Order.Idle) sim.CmdMove(0, One(king), 23, 22.5f, false);
        if (step == "field") return;
        var idle = Army(sim).FindAll(u => u.Order == Order.Idle && u != king);
        // To whoever has come nearest to the palace, once they are at the walls
        Unit near = null;
        foreach (var u in sim.Units) if (!u.Dead && u.Owner == 1 && Simulation.Dist(u.X, u.Z, 43, 43) < 24 && (near == null || Simulation.Dist(u.X, u.Z, 43, 43) < Simulation.Dist(near.X, near.Z, 43, 43))) near = u;
        if (near != null && idle.Count > 0) sim.CmdMove(0, idle, near.X, near.Z, true);
    }

    static string Play(Simulation sim, System.Action<Simulation> player, float most)
    {
        var log = new System.Text.StringBuilder(sim.Mission.Def.id + ": ");
        string step = "";
        int lost = 0, fell = 0;
        float duelFrom = 0;
        for (int i = 0; sim.Time < most && sim.Winner < 0; i++)
        {
            Talk(sim);
            if (sim.Mission.Current.id != step) { step = sim.Mission.Current.id; log.Append(step + " at " + (int)sim.Time + " s with " + Army(sim).Count + " soldiers; "); }
            if (sim.Duel != null && sim.Time > duelFrom + 0.2f) foreach (var u in sim.Units) Assert.IsFalse(u.Dead || u.Type == UnitType.Dutugemunu || u.Type == UnitType.Elara || u.Type == UnitType.Kandula, u.Type + " is there twice");
            if (sim.Duel == null) duelFrom = sim.Time;
            if (sim.Duel != null) DuelTests.Fight(sim); else if (i % 20 == 0 || sim.Mission.Choosing) player(sim);
            sim.Step();
            foreach (var e in sim.Events) { if (e.Kind == EventKind.UnitDied && e.Owner == 0) lost++; if (e.Kind == EventKind.HeroFell) fell++; }
            sim.Events.Clear();
        }
        log.Append("end at " + (int)sim.Time + " s, " + lost + " lost, heroes fell " + fell + " times, left: ");
        if (sim.Winner < 0) foreach (var u in sim.Units) if (!u.Dead && u.Owner == 1) log.Append(u.Type + " " + (int)u.X + "," + (int)u.Z + " " + u.Order + "; ");
        Debug.Log(log);
        return log + " " + sim.Mission.LoseText;
    }

    [Test]
    public void Dutugemunu_CanBePlayedToTheEnd()
    {
        var sim = MissionRunner.Start(Story.Mission("chapter6_dutugemunu"), null);
        string log = Play(sim, PlayDutugemunu, 1800);
        Assert.AreEqual(0, sim.Winner, log);
        Assert.AreEqual(1, sim.Mission.Flags["ch6_side"]);
        Assert.AreEqual(1, sim.Mission.Flags["duel_won"]);
        Assert.Greater(sim.Time, 420, log);
    }

    [Test]
    public void Elara_CanBePlayedToTheEnd([Values(true, false)] bool fair)
    {
        var sim = MissionRunner.Start(Story.Mission("chapter6_elara"), null);
        string log = Play(sim, s => PlayElara(s, fair), 1800);
        Assert.AreEqual(0, sim.Winner, log);
        Assert.AreEqual(2, sim.Mission.Flags["ch6_side"]);
        Assert.AreEqual(fair ? 3 : 0, sim.Mission.Flags["ch6_fair"]);
        Assert.Greater(sim.Time, 300, log);
    }

    [Test]
    public void TakingTheCityTooEarlyDoesNotStopTheStory()
    {
        var sim = MissionRunner.Start(Story.Mission("chapter6_dutugemunu"), null);
        sim.Buildings.Find(b => b.Owner == 1 && b.Type == BuildingType.Palace).Dead = true;
        sim.Units.FindAll(u => u.Owner == 1).ForEach(u => u.Dead = true);
        for (int i = 0; i < 20 * 90 && sim.Mission.Current.id != "city"; i++)
        {
            Talk(sim);
            var king = sim.Mission.Find("dutugemunu");
            if (sim.Mission.Current.id == "walls" && king.Order == Order.Idle) sim.CmdMove(0, One(king), 25, 24.5f, false);
            sim.Step(); sim.Events.Clear();
        }
        Assert.AreEqual("city", sim.Mission.Current.id);
    }

    [Test]
    public void Elara_LosesTheCityIfNobodyDefendsIt()
    {
        var sim = MissionRunner.Start(Story.Mission("chapter6_elara"), null);
        sim.Units.FindAll(u => u.Owner == 0 && u.IsMilitary && !u.Def.Hero).ForEach(u => u.Dead = true);
        Play(sim, s => { var k = s.Mission.Find("elara"); if (s.Mission.Choosing) s.Mission.Choose(1); else if (k != null && s.Mission.Current.id.StartsWith("bell") && k.Order == Order.Idle) s.CmdMove(0, One(k), 33.8f, 39.4f, false); }, 1800);
        Assert.AreEqual(1, sim.Winner);
        Assert.AreEqual("ch6.lost_city", sim.Mission.LoseText);
    }

    [Test]
    public void JudgingStartsFromNothing_EvenAfterAnEarlierGame()
    {
        var sim = MissionRunner.Start(Story.Mission("chapter6_elara"), new Dictionary<string, int> { { "ch6_fair", 3 }, { "ch6_side", 1 } });
        Assert.AreEqual(0, sim.Mission.Flags["ch6_fair"]);
        Assert.AreEqual(2, sim.Mission.Flags["ch6_side"]);
    }

    [Test]
    public void TheChapterHasTwoSides()
    {
        var m = Story.Mission("chapter6");
        Assert.AreEqual(2, m.sides.Length);
        foreach (var s in m.sides)
        {
            Assert.AreEqual("chapter6", Story.ChapterOf(Story.Mission(s.mission)));
            Assert.Contains(s.mission, Story.Missions());
        }
        Assert.IsFalse(Story.Missions().Contains("chapter6"), "the chapter itself can't be played");
    }

    [Test]
    public void TheWallsAreClosed()
    {
        var sim = MissionRunner.Start(Story.Mission("chapter6_dutugemunu"), null);
        Assert.AreNotEqual(sim.Map.Region(0, 25, 24), sim.Map.Region(0, 34, 32), "Vijithapura can't be entered");
        Assert.AreEqual(sim.Map.Region(0, 25, 24), sim.Map.Region(0, 47, 47), "but one can walk around it");
        Assert.AreEqual(sim.Map.Region(0, 16, 18), sim.Map.Region(0, 25, 24), "and cross the river");
        sim = MissionRunner.Start(Story.Mission("chapter6_elara"), null);
        Assert.AreNotEqual(sim.Map.Region(1, 20, 20), sim.Map.Region(1, 37, 38), "nor can the city");
        Assert.AreEqual(sim.Map.Region(0, 20, 20), sim.Map.Region(0, 37, 38), "except by its own people");
    }
}
