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
                    if (sim.CanPlace(type, tx, ty, 0)) { Assert.IsNull(sim.CmdBuild(0, type, tx, ty, Villagers(sim))); return; }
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
        Until(a, () => a.Mission.Current.id == "gather", 60, "gather");
        Gather(a, Villagers(a), ResKind.Wood); // the first trees come out of the clouds on the way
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

    [Test]
    public void Clouds_ClearWhereThePlayerGoesAndStayClear()
    {
        var sim = Begin(); Talk(sim);
        var v = new List<Unit> { sim.Mission.Find("vijaya") };
        Assert.IsTrue(sim.Seen(v[0]));
        Assert.IsFalse(sim.Seen(33, 30), "the pond starts under cloud");
        Assert.IsFalse(sim.CanPlace(BuildingType.House, 30, 30, 0), "no building under cloud");
        sim.CmdMove(0, v, 31, 30, false);
        for (int i = 0; i < 20 * 20; i++) { Talk(sim); sim.Step(); }
        Assert.IsTrue(sim.Seen(33, 30));
        sim.CmdMove(0, v, 17, 17, false);
        for (int i = 0; i < 20 * 20; i++) { Talk(sim); sim.Step(); }
        Assert.IsTrue(sim.Seen(33, 30), "cleared ground stays clear");

        var save = sim.Save();
        Assert.IsTrue(Simulation.Load(save, Story.Mission("chapter1")).Seen(33, 30), "and is saved");
        save.explored = null; // a save from before the clouds
        var old = Simulation.Load(save, Story.Mission("chapter1"));
        Assert.IsTrue(old.SeenAt(v[0].X, v[0].Z));
        Assert.IsFalse(old.Seen(50, 50));
    }

    [Test]
    public void Map_IsRoundAndEverythingIsOnIt()
    {
        var all = new List<Simulation> { Begin() };
        for (int seed = 1; seed <= 8; seed++) all.Add(Simulation.NewGame(seed * 1000, Difficulty.Normal));
        foreach (var sim in all)
        {
            var m = sim.Map;
            Assert.IsFalse(m.Walkable(1, 1)); Assert.IsFalse(m.Walkable(62, 62)); Assert.IsFalse(m.Buildable(2, 60));
            foreach (var b in sim.Buildings)
                for (int y = b.TileY; y < b.TileY + b.Size; y++) for (int x = b.TileX; x < b.TileX + b.Size; x++) Assert.IsTrue(m.Inside(x, y), b.Type + " off the map");
            foreach (var n in sim.Nodes) Assert.IsTrue(m.Inside(n.TileX, n.TileY));
        }
    }

    static Simulation Begin2() { var s = MissionRunner.Start(Story.Mission("chapter2"), null); Talk(s); return s; }
    static List<Unit> Army(Simulation sim) { return sim.Units.FindAll(u => !u.Dead && u.Owner == 0 && u.IsMilitary); }

    [Test]
    public void Chapter2_CanBeWonBothWays([Values(0, 1)] int pick)
    {
        var sim = Begin2();
        var run = sim.Mission;
        sim.CmdMove(0, Army(sim), 26, 22, false);
        Until(sim, () => run.Current.id == "fires", 60, "hidden path");
        foreach (var fire in sim.Buildings.FindAll(b => b.Type == BuildingType.SignalFire))
        {
            sim.CmdMove(0, Army(sim), fire.X, fire.Z, true);
            Until(sim, () => fire.Dead, 120, "fire at " + fire.X + "," + fire.Z);
        }
        Until(sim, () => run.Current.id == "guard", 5, "fires out");
        float next = 0;
        Until(sim, () =>
        {
            if (sim.Time > next) { next = sim.Time + 8; sim.CmdMove(0, Army(sim), 35.5f, 36.5f, true); } // heroes who return walk back in
            return run.Choosing;
        }, 240, "guard of the town");
        Debug.Log("Before the choice: alarm " + run.Alarmed + ", army left " + Army(sim).Count + " of 14, time " + (int)sim.Time);
        run.Choose(pick);
        next = 0;
        Until(sim, () =>
        {
            if (sim.Time > next) { next = sim.Time + 8; var hut = pick == 0 ? sim.Buildings.Find(b => !b.Dead && b.Owner == 1) : null; if (hut != null) sim.CmdTarget(0, Army(sim), hut); else sim.CmdMove(0, Army(sim), 35.5f, 36.5f, true); }
            return sim.Winner >= 0;
        }, 500, "end");
        Assert.AreEqual(0, sim.Winner);
        Assert.AreEqual(pick, run.Flags["sirisavatthu_terms"]);
        Debug.Log("Chapter 2 choice " + pick + " finished in " + (int)sim.Time + " game seconds, army left " + Army(sim).Count);
    }

    [Test]
    public void Chapter2_VeiledGroupTakesAnOutpostWithoutTheAlarm([Values(0, 1, 2)] int outpost)
    {
        var sim = Begin2();
        var kuveni = sim.Mission.Find("kuveni");
        var group = sim.Units.FindAll(u => u.Type == UnitType.Swordsman).GetRange(0, 6);
        group.Add(kuveni);
        var fire = sim.Buildings.FindAll(b => b.Type == BuildingType.SignalFire)[outpost];
        var guards = sim.Units.FindAll(u => u.Sentry && Simulation.Dist(u.X, u.Z, fire.X, fire.Z) < 4);
        Assert.AreEqual(2, guards.Count);
        // Cover among the trees, where the group sees both guards (8 to 9 tiles) but they don't see it (5)
        float best = 99, cx = 0, cz = 0;
        for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                float a = Simulation.Dist(x + 0.5f, y + 0.5f, guards[0].X, guards[0].Z), b = Simulation.Dist(x + 0.5f, y + 0.5f, guards[1].X, guards[1].Z), d = Mathf.Max(a, b);
                int open = 0;
                for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++) if (sim.Map.Walkable(x + i, y + j)) open++;
                if (Mathf.Min(a, b) < 7 || d > best || open < 8 || !sim.NearTrees(x + 0.5f, y + 0.5f) || Simulation.Dist(x, y, 35.5f, 36) < 14) continue;
                best = d; cx = x + 0.5f; cz = y + 0.5f;
            }
        Assert.Less(best, 8.5f, "there is cover near the outpost");
        foreach (var u in group) { u.X = cx + (u.Id % 3 - 1) * 0.3f; u.Z = cz; } // the walk there isn't what is being tested
        group.Remove(kuveni); group.Insert(0, kuveni);
        sim.CmdMove(0, group, cx, cz, false);
        for (int i = 0; i < 20 * 5; i++) { Talk(sim); sim.Step(); }
        Assert.IsFalse(sim.Mission.Alarmed, "unseen from outside their sight");
        Assert.IsNull(sim.CmdAbility(0, kuveni));
        Assert.AreEqual(7, group.FindAll(u => u.VeilTime > 0).Count);
        sim.CmdTarget(0, group.GetRange(1, 3), guards[0]);
        sim.CmdTarget(0, group.GetRange(4, 3), guards[1]);
        Until(sim, () => guards.TrueForAll(g => g.Dead), 30, "guards fall");
        Assert.IsFalse(sim.Mission.Alarmed);
    }

    [Test]
    public void Chapter2_BeingSeenRaisesTheAlarmOnce()
    {
        var sim = Begin2();
        int Foes() { return sim.Units.FindAll(u => !u.Dead && u.Owner == 1).Count; }
        int before = Foes();
        var v = sim.SpawnUnit(0, UnitType.Villager, 18.5f, 32.5f);
        v.Hp = v.MaxHp = 9000;
        Until(sim, () => sim.Mission.Alarmed, 10, "alarm");
        for (int i = 0; i < 100; i++) { Talk(sim); sim.Step(); }
        Assert.AreEqual(before + 6, Foes());
        string json = JsonUtility.ToJson(sim.Save());
        var again = Simulation.Load(JsonUtility.FromJson<SaveData>(json), Story.Mission("chapter2"));
        Assert.AreEqual(json, JsonUtility.ToJson(again.Save()));
        Assert.IsTrue(again.Mission.Alarmed);
    }

    [Test]
    public void FallenHero_ReturnsAtThePalace()
    {
        var sim = Begin2();
        var old = sim.Mission.Find("kuveni");
        old.Dead = true;
        for (int i = 0; i < 20 * 44; i++) { Talk(sim); sim.Step(); }
        Assert.IsNull(sim.Mission.Find("kuveni"));
        for (int i = 0; i < 20 * 2; i++) { Talk(sim); sim.Step(); }
        var k = sim.Mission.Find("kuveni");
        Assert.IsNotNull(k); Assert.AreNotSame(old, k); Assert.AreEqual(UnitType.Kuveni, k.Type);
        Assert.Less(sim.Winner, 0, "the mission goes on");
    }

    [Test]
    public void Enemies_AreOnlySeenWhileSomeoneIsNear()
    {
        var sim = Begin(); Talk(sim);
        var v = sim.Mission.Find("vijaya");
        var foe = sim.SpawnUnit(1, UnitType.Villager, v.X + 5, v.Z + 3);
        foe.Hp = foe.MaxHp = 9000;
        sim.Step();
        Assert.IsTrue(sim.InSight(foe));
        foreach (var u in sim.Units) if (u.Owner == 0) { u.X = 40; u.Z = 25; }
        for (int i = 0; i < 10; i++) { Talk(sim); sim.Step(); }
        Assert.IsTrue(sim.Seen(foe), "the ground stays clear");
        Assert.IsFalse(sim.InSight(foe), "but the unit is out of sight");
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
            foreach (var l in m.ending) { if (!string.IsNullOrEmpty(l.speaker)) keys.Add(l.speaker); keys.Add(l.text); }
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
