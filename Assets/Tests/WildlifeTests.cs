using System.Collections.Generic;
using Lakpura;
using Lakpura.Sim;
using NUnit.Framework;
using UnityEngine;

public class WildlifeTests
{
    /// <summary>Chapter 1's map without its steps in the way: a quiet place with a palace, for trying out animals.</summary>
    static Simulation Quiet()
    {
        var sim = Simulation.NewGame(7, Difficulty.Normal);
        sim.AIs.Clear();
        foreach (var u in sim.Units) if (u.Owner == Simulation.Wild) sim.Vanish(u);
        sim.Step();
        return sim;
    }

    static List<Unit> Mine(Simulation sim, int count) { return sim.Units.FindAll(u => u.Owner == 0 && u.Type == UnitType.Villager).GetRange(0, count); }

    static void Run(Simulation sim, float seconds, System.Func<bool> until = null)
    {
        for (float t = 0; t < seconds && (until == null || !until()); t += Defs.Tick) { sim.Step(); sim.Events.Clear(); }
    }

    static Unit Near(Simulation sim, UnitType type, float dx, float dz)
    {
        var palace = sim.Buildings.Find(b => b.Owner == 0);
        return sim.SpawnUnit(Simulation.Wild, type, palace.X + dx, palace.Z + dz);
    }

    [Test]
    public void OneVillager_BringsHomeADeerAndThenTheNext()
    {
        var sim = Quiet();
        var first = Near(sim, UnitType.Deer, 6, -4);
        Near(sim, UnitType.Deer, 7, -3);
        var hunter = Mine(sim, 1);
        float had = sim.Players[0].Stock[0];
        sim.CmdTarget(0, hunter, first);
        Assert.AreEqual(Order.Hunt, hunter[0].Order);
        Run(sim, 60, () => first.Dead);
        Assert.IsTrue(first.Dead, "the deer was caught");
        Assert.IsTrue(sim.Nodes.Exists(n => n.Carcass == UnitType.Deer), "it left meat");
        Assert.AreEqual(Order.Gather, hunter[0].Order);
        float began = sim.Time;
        Run(sim, 600, () => sim.Players[0].Stock[0] >= had + 200);
        Debug.Log("Two deer, one villager: " + (int)(sim.Time - began) + " s");
        Assert.GreaterOrEqual(sim.Players[0].Stock[0], had + 200, "both deer were eaten");
        Assert.AreEqual(0, sim.Players[0].Kills, "deer aren't enemies");
    }

    [Test]
    public void Boar_BeatsOneVillagerButNotThree()
    {
        foreach (int count in new[] { 1, 3 })
        {
            var sim = Quiet();
            var boar = Near(sim, UnitType.Boar, 7, -5);
            var hunters = Mine(sim, count);
            sim.CmdTarget(0, hunters, boar);
            Run(sim, 60, () => boar.Dead || hunters.TrueForAll(h => h.Dead));
            Debug.Log(count + " against a boar: boar " + boar.Hp + ", hunters lost " + hunters.FindAll(h => h.Dead).Count);
            Assert.AreEqual(count == 3, boar.Dead, count + " villagers");
            if (count == 3) Assert.IsTrue(hunters.TrueForAll(h => !h.Dead), "nobody was lost");
        }
    }

    [Test]
    public void Animals_AreLeftAloneAndStayNearHome()
    {
        var sim = Quiet();
        var boar = Near(sim, UnitType.Boar, 6, -5);
        var deer = Near(sim, UnitType.Deer, 7, -3);
        var guard = sim.SpawnUnit(0, UnitType.Archer, boar.X + 2.5f, boar.Z);
        float far = 0;
        Run(sim, 120, () => { far = Mathf.Max(far, Simulation.Dist(deer.X, deer.Z, deer.PostX, deer.PostZ)); return false; });
        Assert.AreEqual(boar.MaxHp, boar.Hp, "nobody attacks a boar on sight");
        Assert.AreEqual(guard.MaxHp, guard.Hp, "and it attacks nobody");
        Assert.Less(far, 12f);
        // Soldiers only attack one when told to, and a boar gives up when they get away
        sim.CmdTarget(0, new List<Unit> { guard }, boar);
        Run(sim, 10, () => boar.Hp < boar.MaxHp);
        Assert.AreEqual(Order.Attack, boar.Order);
        guard.X = boar.PostX + 20; guard.Z = boar.PostZ;
        sim.CmdMove(0, new List<Unit> { guard }, guard.X, guard.Z, false);
        Run(sim, 40);
        Assert.Less(Simulation.Dist(boar.X, boar.Z, boar.PostX, boar.PostZ), Defs.AnimalRoam + 1f, "it went home");
    }

    [Test]
    public void Hunting_SurvivesSaving()
    {
        var sim = MissionRunner.Start(Story.Mission("chapter1"), null);
        System.Action talk = () => { sim.Mission.CloseScene(); while (sim.Mission.Dialogue != null) sim.Mission.CloseDialogue(); };
        talk();
        var who = sim.Units.Find(u => u.Owner == 0 && u.Type == UnitType.Villager);
        var deer = sim.SpawnUnit(Simulation.Wild, UnitType.Deer, who.X + 3, who.Z);
        sim.CmdTarget(0, new List<Unit> { who }, deer);
        for (int i = 0; i < 20 * 60 && !deer.Dead; i++) { talk(); sim.Step(); }
        Assert.IsTrue(deer.Dead);
        var boar = sim.SpawnUnit(Simulation.Wild, UnitType.Boar, who.X + 5, who.Z + 2);
        var again = Simulation.Load(JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(sim.Save())), Story.Mission("chapter1"));
        var meat = again.Nodes.Find(n => n.Carcass == UnitType.Deer);
        Assert.IsNotNull(meat, "the meat is still there");
        Assert.IsTrue(again.Map.Walkable(meat.TileX, meat.TileY));
        Assert.AreEqual(UnitType.Deer, ((Unit)again.Get(who.Id)).Prey);
        Assert.AreEqual(boar.PostX, ((Unit)again.Get(boar.Id)).PostX);
    }

    [Test]
    public void Battles_HaveTheSameAnimalsOnBothSides()
    {
        for (int seed = 1; seed <= 8; seed++)
        {
            var sim = Simulation.NewGame(seed * 1000, Difficulty.Normal);
            int n = sim.Map.Size;
            var wild = sim.Units.FindAll(u => u.Owner == Simulation.Wild);
            Assert.AreEqual(20, wild.Count);
            foreach (var u in wild)
            {
                Assert.IsTrue(wild.Exists(o => o.Type == u.Type && Simulation.Dist(o.X, o.Z, n - u.X, n - u.Z) < 0.1f), "mirrored, seed " + seed);
                foreach (var b in sim.Buildings) if (u.Type == UnitType.Boar) Assert.Greater(Simulation.Dist(u, b), 10f, "no boar at a base");
            }
        }
    }

    [Test]
    public void ComputerPlayer_HuntsDeer()
    {
        var sim = Simulation.NewGame(7, Difficulty.Normal);
        bool hunted = false;
        Run(sim, 240, () => hunted |= sim.Units.Exists(u => u.Owner == 1 && u.Order == Order.Hunt));
        Assert.IsTrue(hunted);
    }
}
