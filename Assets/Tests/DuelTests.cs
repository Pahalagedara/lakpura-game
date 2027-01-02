using System.Collections.Generic;
using Lakpura.Sim;
using NUnit.Framework;
using UnityEngine;

public class DuelTests
{
    static MissionDef Def(float stops = 0)
    {
        return new MissionDef
        {
            id = "duel", allow = new[] { "House" }, arena = new ArenaDef { x = 32, y = 32, r = 6.5f },
            setup = new[]
            {
                new ActionDef { type = "Spawn", building = "Palace", owner = 0, x = 14, y = 30 },
                new ActionDef { type = "Spawn", building = "Watchtower", owner = 1, x = 44, y = 32, name = "tower" },
                new ActionDef { type = "Spawn", unit = "Archer", count = 2, owner = 1, x = 46, y = 30, tower = "tower" },
                new ActionDef { type = "Spawn", unit = "Spearman", count = 14, owner = 0, x = 30, y = 32 },
                new ActionDef { type = "Spawn", unit = "Spearman", count = 14, owner = 1, x = 36, y = 34 },
            },
            steps = new[]
            {
                new StepDef { id = "duel", enter = new[] { new ActionDef { type = "Duel", list = new[] { "DutugemunuMounted", "ElaraMounted" }, x = 32, y = 32, r = 6.5f, hp = stops } }, when = new[] { new TriggerDef { type = "DuelOver" } } },
                new StepDef { id = "end", enter = new[] { new ActionDef { type = "Win" } } },
            },
            lose = new[] { new LoseDef { type = "DuelLost", text = "lost" } },
        };
    }

    /// <summary>Steps out of the way of every charge, and charges when the other king is dizzy.</summary>
    public static void Fight(Simulation sim)
    {
        var d = sim.Duel;
        var me = (Unit)sim.Get(d.Mine); var foe = (Unit)sim.Get(d.Foe);
        var one = new List<Unit> { me };
        if (d.Now == Duel.Part.Warn && d.Left < Defs.DuelWarns - 0.5f && me.Order != Order.Move)
        {
            float side = (d.X - me.X) * d.DirZ - (d.Z - me.Z) * d.DirX >= 0 ? 3f : -3f; // towards the middle
            sim.CmdMove(0, one, me.X + d.DirZ * side, me.Z - d.DirX * side, false);
        }
        if (d.Now == Duel.Part.Dazed && me.AbilityTimer <= 0) sim.CmdAbility(0, me);
        else if (d.Now == Duel.Part.Dazed && d.Run <= 0 && me.Order != Order.Attack) sim.CmdTarget(0, one, foe);
    }

    static float Play(Simulation sim, System.Action<Simulation> player, float most = 400)
    {
        while (sim.Duel != null && sim.Time < most) { player?.Invoke(sim); sim.Step(); }
        sim.Step(); sim.Step();
        return sim.Time;
    }

    [Test]
    public void SomeoneWhoStandsStillLoses()
    {
        var sim = MissionRunner.Start(Def(), null);
        float t = Play(sim, null);
        Debug.Log("Lost after " + t);
        Assert.AreEqual(1, sim.Winner);
        Assert.AreEqual("lost", sim.Mission.LoseText);
    }

    [Test]
    public void SomeoneWhoStepsAsideAndChargesWins()
    {
        var sim = MissionRunner.Start(Def(), null);
        int id = sim.Duel.Mine, missed = 0;
        float t = Play(sim, s => { missed += s.Events.FindAll(e => e.Kind == EventKind.DuelMissed).Count; s.Events.Clear(); Fight(s); });
        Debug.Log("Won after " + t + " with " + ((Unit)sim.Get(id)).Hp);
        Assert.AreEqual(0, sim.Winner);
        Assert.Greater(missed, 1);
        Assert.Greater(t, 25f, "not over too soon"); Assert.Less(t, 180f);
        Assert.AreEqual(1, sim.Mission.Flags["duel_won"]);
    }

    [Test]
    public void TheOtherKingCanStopEarly()
    {
        var sim = MissionRunner.Start(Def(350), null);
        int foe = sim.Duel.Foe;
        Play(sim, Fight);
        Assert.AreEqual(0, sim.Winner);
        Assert.AreEqual(350, ((Unit)sim.Get(foe)).Hp);
    }

    [Test]
    public void EveryoneElseWatches()
    {
        var sim = MissionRunner.Start(Def(), null);
        var others = sim.Units.FindAll(u => !sim.Duelist(u));
        var at = others.ConvertAll(u => new Vector2(u.X, u.Z));
        foreach (var u in others) if (u.Tower == 0) Assert.Greater(Simulation.Dist(u.X, u.Z, 32, 32), 7f, "outside the ring");
        var me = (Unit)sim.Get(sim.Duel.Mine);
        for (int i = 0; i < 20 * 20; i++)
        {
            if (i % 40 == 0) sim.CmdTarget(0, new List<Unit> { me }, others.Find(u => u.Owner == 1 && u.Tower == 0));
            if (i % 40 == 20) sim.CmdMove(0, new List<Unit> { me }, 50, 32, false);
            sim.Step();
            Assert.LessOrEqual(Simulation.Dist(me.X, me.Z, 32, 32), 6.5f, "the king stays in the ring");
        }
        for (int i = 0; i < others.Count; i++)
        {
            Assert.AreEqual(others[i].MaxHp, others[i].Hp);
            Assert.AreEqual(at[i], new Vector2(others[i].X, others[i].Z));
        }
    }

    [Test]
    public void SurvivesSaving()
    {
        var def = Def(200);
        var sim = MissionRunner.Start(def, null);
        for (int i = 0; i < 20 * 11; i++) sim.Step();
        string json = JsonUtility.ToJson(sim.Save());
        var again = Simulation.Load(JsonUtility.FromJson<SaveData>(json), def);
        Assert.AreEqual(json, JsonUtility.ToJson(again.Save()));
        Play(again, Fight);
        Assert.AreEqual(0, again.Winner, "and can be finished");
    }

    [Test]
    public void NobodyBuildsInTheRing()
    {
        var def = Def();
        def.steps[0].enter = new ActionDef[0];
        var sim = MissionRunner.Start(def, null);
        sim.Players[0].Stock[1] = 500;
        sim.Units.ForEach(u => { if (u.Tower == 0) { u.X = 10; u.Z = 40; } });
        sim.Units.Find(u => u.Owner == 0).X = 31;
        sim.Units.Find(u => u.Owner == 0).Z = 32;
        sim.Step();
        Assert.IsTrue(sim.Seen(33, 33));
        Assert.IsFalse(sim.CanPlace(BuildingType.House, 33, 33, 0));
    }

    [Test]
    public void EnemyArchersCanStartOnATower()
    {
        var def = Def();
        def.steps[0].enter = new ActionDef[0];
        var sim = MissionRunner.Start(def, null);
        var tower = sim.Buildings.Find(b => b.Type == BuildingType.Watchtower);
        Assert.AreEqual(2, sim.OnTop(tower));
    }

    // ---------------------------------------------------------------- The new heroes

    static Simulation Field(out Unit hero, UnitType type)
    {
        var sim = Simulation.NewGame(7, Difficulty.Normal);
        sim.AIs.Clear();
        sim.Units.ForEach(u => u.Dead = true);
        sim.Step();
        hero = sim.SpawnUnit(0, type, 32, 32);
        return sim;
    }

    [Test]
    public void TenChampions_TakeHalfTheDamage()
    {
        var sim = Field(out var hero, UnitType.Dutugemunu);
        var men = new List<Unit>();
        for (int i = 0; i < 12; i++) men.Add(sim.SpawnUnit(0, UnitType.Spearman, 29 + i * 0.5f, 33));
        Assert.IsNull(sim.CmdAbility(0, hero));
        Assert.AreEqual(Defs.Champions, men.FindAll(u => u.GuardTime > 0).Count);
        Assert.AreEqual(0, hero.GuardTime);
        for (int i = 0; i < 20 * (Defs.ChampionsTime + 1); i++) sim.Step();
        Assert.AreEqual(0, men.FindAll(u => u.GuardTime > 0).Count);
    }

    [Test]
    public void BellOfJustice_StopsEnemiesForAWhile()
    {
        var sim = Field(out var hero, UnitType.Elara);
        var foe = sim.SpawnUnit(1, UnitType.Spearman, 33.2f, 32);
        Assert.IsNull(sim.CmdAbility(0, hero));
        float hp = hero.Hp;
        for (int i = 0; i < 20 * (Defs.BellTime - 0.5f); i++) sim.Step();
        Assert.AreEqual(hp, hero.Hp, "nobody hits him while they listen");
        Assert.LessOrEqual(foe.ListenTime, 0.6f);
    }

    [Test]
    public void SpearmenBeatKandula_LikeAnyElephant()
    {
        var sim = Field(out var hero, UnitType.Kandula);
        Assert.Greater(Defs.Multiplier(UnitType.Spearman, hero), 2f);
    }
}
