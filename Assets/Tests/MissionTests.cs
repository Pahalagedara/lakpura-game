using System.Collections.Generic;
using Lakpura;
using Lakpura.Sim;
using NUnit.Framework;
using UnityEngine;

public class MissionTests
{
    static Simulation Begin() { return MissionRunner.Start(Story.Mission("chapter1"), null); }

    static void Talk(Simulation sim) { while (sim.Mission.Dialogue != null) sim.Mission.CloseDialogue(); }

    /// <summary>Steps until the condition holds, closing dialogue on the way.</summary>
    static void Until(Simulation sim, System.Func<bool> ok, float seconds, string what)
    {
        for (float t = 0; t < seconds && !ok(); t += Defs.Tick) { Talk(sim); sim.Step(); }
        Assert.IsTrue(ok(), what + " (step " + sim.Mission.Current.id + ", time " + sim.Time + ")");
    }

    static List<Unit> Villagers(Simulation sim) { return sim.Units.FindAll(u => !u.Dead && u.Owner == 0 && u.Type == UnitType.Villager); }

    static void Gather(Simulation sim, List<Unit> who, ResKind kind)
    {
        var node = sim.FindSource(who[0], kind, 60f);
        Assert.IsNotNull(node, "no " + kind);
        foreach (var u in who) u.GatherKind = kind;
        sim.CmdTarget(0, who, node);
    }

    static void Build(Simulation sim, BuildingType type, float x, float z)
    {
        for (int r = 0; r < 14; r++)
            for (int ty = (int)z - r; ty <= (int)z + r; ty++)
                for (int tx = (int)x - r; tx <= (int)x + r; tx++)
                    if (sim.CanPlace(type, tx, ty)) { Assert.IsNull(sim.CmdBuild(0, type, tx, ty, Villagers(sim))); return; }
        Assert.Fail("no room for " + type);
    }

    [Test]
    public void Chapter1_CanBePlayedToTheEnd()
    {
        var sim = Begin();
        var run = sim.Mission;
        var vijaya = new List<Unit> { run.Find("vijaya") };
        Assert.AreEqual(5, Villagers(sim).Count);
        Assert.IsNotNull(sim.CmdBuild(0, BuildingType.Palace, 20, 20, Villagers(sim)), "palace must be locked at first");

        Talk(sim);
        sim.CmdMove(0, vijaya, 25.5f, 17.5f, false);
        Until(sim, () => run.Current.id == "gather", 60, "walk up the beach");

        var v = Villagers(sim);
        Gather(sim, v.GetRange(0, 2), ResKind.Food);
        Gather(sim, v.GetRange(2, 3), ResKind.Wood);
        Until(sim, () => run.Current.id == "build", 300, "gather at the ship");

        Build(sim, BuildingType.Storehouse, 27, 15);
        Until(sim, () => sim.HasFinished(0, BuildingType.Storehouse), 120, "storehouse");
        for (int i = 0; i < 2; i++)
        {
            Gather(sim, Villagers(sim), ResKind.Wood);
            Until(sim, () => sim.Players[0].Stock[1] >= 40, 200, "wood for a house");
            Build(sim, BuildingType.House, 23, 18);
        }
        Until(sim, () => run.Current.id == "missing", 200, "houses");
        sim.Step();
        Assert.AreEqual(2, Villagers(sim).Count, "three villagers vanish");

        sim.CmdMove(0, vijaya, 31f, 32f, false);
        Until(sim, () => run.Current.id == "palace", 90, "reach the pond");
        Assert.AreEqual(5, Villagers(sim).Count, "the villagers return");

        v = Villagers(sim);
        Gather(sim, v.GetRange(0, 2), ResKind.Gold);
        Gather(sim, v.GetRange(2, 3), ResKind.Wood);
        Until(sim, () => sim.Players[0].CanAfford(Defs.Of(BuildingType.Palace).Cost), 900, "palace cost");
        Build(sim, BuildingType.Palace, 25, 20);
        Until(sim, () => sim.Winner == 0, 200, "win");
        Debug.Log("Chapter 1 finished in " + (int)sim.Time + " game seconds");
    }

    [Test]
    public void Losing_WhenVijayaFallsOrNoVillagersAreLeft()
    {
        var a = Begin(); Talk(a);
        a.Mission.Find("vijaya").Dead = true; a.Step(); a.Step();
        Assert.AreEqual(1, a.Winner); Assert.AreEqual("lose.vijaya", a.Mission.LoseText);

        var b = Begin(); Talk(b);
        foreach (var u in Villagers(b)) u.Dead = true;
        b.Step(); b.Step();
        Assert.AreEqual(1, b.Winner); Assert.AreEqual("lose.villagers", b.Mission.LoseText);
    }

    [Test]
    public void SavedMission_ContinuesExactlyTheSame()
    {
        var a = Begin(); Talk(a);
        a.CmdMove(0, new List<Unit> { a.Mission.Find("vijaya") }, 25.5f, 17.5f, false);
        Gather(a, Villagers(a), ResKind.Wood);
        Until(a, () => a.Mission.Current.id == "gather", 60, "gather");
        for (int i = 0; i < 400; i++) { Talk(a); a.Step(); }

        string json = JsonUtility.ToJson(a.Save());
        var b = Simulation.Load(JsonUtility.FromJson<SaveData>(json), Story.Mission("chapter1"));
        Assert.AreEqual(json, JsonUtility.ToJson(b.Save()), "nothing is lost in the file");
        Assert.AreEqual("gather", b.Mission.Current.id);
        CollectionAssert.AreEqual(a.Map.Blocked, b.Map.Blocked);
        CollectionAssert.AreEqual(a.Map.Occupant, b.Map.Occupant);
        Until(b, () => b.Players[0].GatheredOf[1] >= 100, 300, "villagers go on working after a load");
    }

    [Test]
    public void NeutralPeople_AreNotAttacked()
    {
        var sim = Begin(); Talk(sim);
        var v = sim.Mission.Find("vijaya");
        var k = sim.SpawnUnit(Simulation.Neutral, UnitType.YakkhaWarrior, v.X + 1, v.Z);
        for (int i = 0; i < 200; i++) { Talk(sim); sim.Step(); }
        Assert.AreEqual(k.MaxHp, k.Hp);
        Assert.AreEqual(v.MaxHp, v.Hp);
    }

    [Test]
    public void LionsCall_BoostsNearbySoldiersThenCoolsDown()
    {
        var sim = Begin(); Talk(sim);
        var v = sim.Mission.Find("vijaya");
        Assert.IsNull(sim.CmdAbility(0, v));
        Assert.IsNotNull(sim.CmdAbility(0, v), "still cooling down");
        Assert.AreEqual(3, sim.Units.FindAll(u => u.Type == UnitType.Swordsman && u.BoostTime > 0).Count);
    }

    /// <summary>A made-up mission that uses the triggers and actions chapter 1 doesn't.</summary>
    [Test]
    public void OtherTriggers_ChoiceHoldDefeatAndDestroy()
    {
        var def = JsonUtility.FromJson<MissionDef>(@"{ ""id"": ""t"",
          ""setup"": [ { ""type"": ""Spawn"", ""unit"": ""Swordsman"", ""count"": 3, ""x"": 20, ""y"": 20 },
                       { ""type"": ""Spawn"", ""unit"": ""Archer"", ""name"": ""chief"", ""owner"": 1, ""x"": 22, ""y"": 22 },
                       { ""type"": ""Spawn"", ""building"": ""YakkhaHut"", ""owner"": 2, ""x"": 25, ""y"": 25 } ],
          ""steps"": [
            { ""id"": ""fight"", ""when"": [ { ""type"": ""UnitDefeated"", ""unit"": ""chief"" } ] },
            { ""id"": ""choose"", ""when"": [ { ""type"": ""Choice"" } ], ""choices"": [ { ""text"": ""a"", ""flag"": ""terms"", ""value"": 0, ""next"": ""take"" }, { ""text"": ""b"", ""flag"": ""terms"", ""next"": ""hold"" } ] },
            { ""id"": ""take"", ""next"": ""end"", ""enter"": [ { ""type"": ""ChangeOwner"", ""from"": 2, ""owner"": 1, ""x"": 26, ""y"": 26, ""r"": 3 } ], ""when"": [ { ""type"": ""BuildingDestroyed"", ""building"": ""YakkhaHut"", ""owner"": 1 } ] },
            { ""id"": ""hold"", ""when"": [ { ""type"": ""HoldTime"", ""seconds"": 5, ""x"": 21, ""y"": 21, ""r"": 6 } ] },
            { ""id"": ""end"", ""enter"": [ { ""type"": ""GiveResources"", ""gold"": 300 }, { ""type"": ""Win"" } ] } ] }");
        for (int pick = 0; pick < 2; pick++)
        {
            var sim = MissionRunner.Start(def, null);
            Until(sim, () => sim.Mission.Choosing, 60, "chief falls");
            sim.Mission.Choose(pick);
            Until(sim, () => sim.Winner == 0, 120, "branch " + pick);
            Assert.AreEqual(pick, sim.Mission.Flags["terms"]);
            Assert.AreEqual(300, sim.Players[0].Get(ResKind.Gold));
        }
    }

    [Test]
    public void EveryChapter_HasAllItsTexts()
    {
        foreach (string id in Story.Chapters)
        {
            var m = Story.Mission(id);
            var keys = new List<string> { m.title, m.intro, m.tag, m.date, m.win };
            foreach (var l in m.lose) keys.Add(l.text);
            foreach (var s in m.steps) { keys.Add(s.objective); foreach (var c in s.choices) keys.Add(c.text); }
            foreach (var d in m.dialogues) foreach (var l in d.lines) { keys.Add(l.speaker); keys.Add(l.text); }
            foreach (var k in keys) Assert.IsTrue(Texts.Has(k), id + " has no text for '" + k + "'");
        }
    }

    [Test]
    public void SingleBattle_StillRunsWithTwoComputerPlayers()
    {
        var sim = Simulation.NewGame(7, Difficulty.Normal);
        sim.AIs.Add(new EnemyAI(sim, 0, Difficulty.Normal));
        for (int i = 0; i < 20 * 900 && sim.Winner < 0; i++) { sim.Step(); sim.Events.Clear(); }
        Assert.Greater(sim.Players[0].Kills + sim.Players[1].Kills, 0, "they fight");
    }
}
