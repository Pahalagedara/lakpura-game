using System.Collections.Generic;
using Lakpura;
using Lakpura.Sim;
using NUnit.Framework;
using UnityEngine;

public class MissionTests
{
    static Simulation Begin() { return MissionRunner.Start(Story.Mission("chapter1"), null); }

    static void Talk(Simulation sim) { sim.Mission.CloseScene(); while (sim.Mission.Dialogue != null) sim.Mission.CloseDialogue(); }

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
        var ship = sim.Buildings.Find(b => b.Type == BuildingType.Ship);
        for (int y = 0; y < 4; y++) for (int x = 0; x < 4; x++) Assert.AreEqual(Ground.Water, sim.Map.Tiles[sim.Map.Index(ship.TileX + x, ship.TileY + y)], "the ship lies in the sea");
        Assert.IsTrue(sim.Map.Walkable(ship.TileX + 4, ship.TileY + 1), "and can be reached from the beach");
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
        var all = new List<Simulation> { Begin(), Begin2(), Begin3(0), MissionRunner.Start(Story.Mission("chapter4"), null), MissionRunner.Start(Story.Mission("chapter5"), null), MissionRunner.Start(Story.Mission("chapter6_ruhuna"), null), MissionRunner.Start(Story.Mission("chapter7"), null), MissionRunner.Start(Story.Mission("chapter6_dutugemunu"), null), MissionRunner.Start(Story.Mission("chapter6_elara"), null) };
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
    [Test]
    public void EachChapter_LeadsToTheNext()
    {
        for (int i = 0; i + 1 < Story.Chapters.Length; i++) Assert.AreEqual(Story.Chapters[i + 1], Story.After(Story.Chapters[i]));
        Assert.IsNull(Story.After(Story.Chapters[Story.Chapters.Length - 1]));
        Assert.IsNull(Story.After("nothing"));
    }

    [Test]
    public void EachChapter_OpensAfterTheOneBefore()
    {
        for (int i = 1; i < Story.Chapters.Length; i++)
        {
            Assert.IsFalse(Story.Unlocked(i, new List<string>()), Story.Chapters[i]);
            Assert.IsTrue(Story.Unlocked(i, new List<string> { Story.Chapters[i - 1] }), Story.Chapters[i]);
            Assert.IsNotEmpty(Story.Number(i));
        }
        // Someone who won Two Kings before The Ten Warriors existed can still play both
        int two = System.Array.IndexOf(Story.Chapters, "chapter6"), ten = System.Array.IndexOf(Story.Chapters, "chapter6_ruhuna");
        var old = new List<string> { "chapter1", "chapter2", "chapter3", "chapter4", "chapter5", "chapter6_elara", "chapter6" };
        Assert.IsTrue(Story.Unlocked(two, old) && Story.Unlocked(ten, old));
        Assert.AreEqual("6.1", Story.Number(ten)); Assert.AreEqual("6.2", Story.Number(two));
    }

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
        kuveni.Owner = 0; // as after the hidden path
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
    public void Chapter2_KuveniLeadsTheWay_WaitsAndThenJoins()
    {
        var sim = Begin2();
        var run = sim.Mission;
        var kuveni = run.Find("kuveni"); var vijaya = run.Find("vijaya");
        Assert.AreSame(kuveni, run.Guide);
        float x = kuveni.X;
        sim.CmdMove(0, new List<Unit> { kuveni }, 5, 5, false);
        int waits = 0;
        for (int i = 0; i < 20 * 20; i++) { Talk(sim); sim.Step(); waits += sim.Events.FindAll(e => e.Kind == EventKind.GuideWaits).Count; sim.Events.Clear(); }
        Assert.Greater(kuveni.X, x + 2, "she goes ahead by herself");
        Assert.AreEqual("path", run.Current.id);
        Assert.AreEqual(1, waits, "waits once, without going back and forth");
        Assert.Less(Simulation.Dist(kuveni, vijaya), Defs.GuideWaits + 0.5f);
        Assert.IsTrue(sim.InSight(kuveni), "the player can see her");
        Assert.Greater((vijaya.X - kuveni.X) * kuveni.FaceX + (vijaya.Z - kuveni.Z) * kuveni.FaceZ, 0, "looks back");

        string json = JsonUtility.ToJson(sim.Save());
        sim = Simulation.Load(JsonUtility.FromJson<SaveData>(json), Story.Mission("chapter2"));
        run = sim.Mission; kuveni = run.Find("kuveni"); vijaya = run.Find("vijaya");
        Assert.AreSame(kuveni, run.Guide, "still leads after loading");
        sim.CmdMove(0, new List<Unit> { vijaya }, 26, 22, false);
        Until(sim, () => run.Current.id == "fires", 40, "both reach the clearing");
        Assert.AreEqual(0, kuveni.Owner);
        Assert.IsNull(run.Guide);
        sim.CmdMove(0, new List<Unit> { kuveni }, 24, 24, false);
        Until(sim, () => Simulation.Dist(kuveni.X, kuveni.Z, 24, 24) < 1, 10, "obeys the player");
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

    static Simulation Begin3(int terms)
    {
        var s = MissionRunner.Start(Story.Mission("chapter3"), new Dictionary<string, int> { { "sirisavatthu_terms", terms } });
        Talk(s);
        return s;
    }

    /// <summary>A plain player: idle villagers gather, and the barracks and palace never stop training.</summary>
    static void RunTheCamp(Simulation sim, bool saveFood)
    {
        var p = sim.Players[0];
        int i = 0;
        foreach (var v in Villagers(sim))
        {
            i++;
            if (v.Order != Order.Idle) continue;
            var kind = (ResKind)(i % 3);
            var node = sim.FindSource(v, kind, 30f) ?? sim.FindSource(v, ResKind.Wood, 40f);
            if (node == null) continue;
            v.GatherKind = node is ResourceNode ? ((ResourceNode)node).Kind : ResKind.Food;
            sim.CmdTarget(0, new List<Unit> { v }, node);
        }
        foreach (var b in sim.Buildings.FindAll(b => b.Owner == 0 && b.Done && b.Queue.Count == 0))
            if (b.Type == BuildingType.Barracks) { if (sim.CmdTrain(0, b, UnitType.Archer) != null && !saveFood) sim.CmdTrain(0, b, UnitType.Spearman); }
        if (p.PopUsed >= p.PopCap && p.Stock[1] >= 40 && !sim.Buildings.Exists(b => b.Owner == 0 && !b.Done)) Build(sim, BuildingType.House, 15, 13);
    }

    [Test]
    public void Chapter3_CanBePlayedToTheEnd([Values(0, 1)] int terms)
    {
        var sim = Begin3(terms);
        var run = sim.Mission;
        var log = new System.Text.StringBuilder("Chapter 3, terms " + terms + ": ");
        System.Action<string> note = s => log.Append(s + " at " + (int)sim.Time + " s with " + Army(sim).Count + " soldiers; ");
        float next = 0;
        System.Action<float, float, System.Func<bool>, float, string> go = (x, z, ok, seconds, what) => Until(sim, () =>
        {
            if (sim.Time > next) { next = sim.Time + 6; RunTheCamp(sim, run.Current.id == "villages" && !run.TaskDone(run.Current.tasks[0])); sim.CmdMove(0, Army(sim), x, z, true); }
            return ok();
        }, seconds, what);

        sim.CmdMove(0, Army(sim), 18, 15, false);
        Until(sim, () => run.Current.id == "base", 90, "reach the camp");
        note("camp (alarm " + run.Alarmed + ")");
        Build(sim, BuildingType.Barracks, 20, 19);
        Until(sim, () => run.Current.id == "villages", 120, "barracks");
        var step = run.Current;
        next = 0; go(30, 20, () => run.TaskDone(step.tasks[0]), 400, "food"); note("food");
        next = 0;
        go(20, 18, () => Army(sim).Count >= 12, 500, "a first army");
        note("army");
        next = 0; go(44, 13, () => run.TaskDone(step.tasks[1]), 300, "raiders in the south-east"); note("raiders b");
        next = 0; go(22, 50, () => run.TaskDone(step.tasks[2]), 300, "raiders in the west"); note("raiders c");
        int before = sim.Units.FindAll(u => u.Owner == 0 && u.Type == UnitType.YakkhaWarrior).Count;
        next = 0; go(35.5f, 9, () => run.Current.id == "town", 200, "chiefs");
        Assert.AreEqual(terms == 1 ? 12 : 6, sim.Units.FindAll(u => u.Owner == 0 && u.Type == UnitType.YakkhaWarrior).Count - before);
        Assert.AreEqual(terms == 1, sim.ExtraUnits.Contains(UnitType.YakkhaWarrior));
        note("chiefs");
        bool attacking = true;
        int attacks = 1;
        next = 0;
        Until(sim, () =>
        {
            if (sim.Time > next)
            {
                next = sim.Time + 6;
                RunTheCamp(sim, false);
                int n = Army(sim).Count;
                if (attacking && n < 7) attacking = false;
                else if (!attacking && n >= 20) { attacking = true; attacks++; }
                if (attacking) sim.CmdMove(0, Army(sim), 50, 48, true); else sim.CmdMove(0, Army(sim), 20, 17, true);
            }
            return run.Choosing;
        }, 1200, "the town");
        log.Append(attacks + " attacks, ");
        note("town");
        run.Choose(0);
        Until(sim, () => sim.Winner == 0, 10, "win");
        Assert.AreEqual(1, run.Flags["abhaya_spared"]);
        Debug.Log(log.ToString());
    }

    [Test]
    public void Wewas_HaveNamesThatAreSaved()
    {
        var battle = Simulation.NewGame(7, Difficulty.Normal);
        var a = battle.SpawnBuilding(0, BuildingType.Reservoir, 24, 20, false);
        var b = battle.SpawnBuilding(1, BuildingType.Reservoir, 30, 30, false);
        Assert.AreEqual("Abhaya Wewa", a.FullName);
        Assert.AreEqual("Tissa Wewa", b.FullName, "no two have the same name");
        a.Dead = true;
        Assert.AreEqual("Abhaya Wewa", battle.SpawnBuilding(0, BuildingType.Reservoir, 24, 26, false).FullName, "a name can be used again");
        Assert.AreEqual("House", battle.SpawnBuilding(0, BuildingType.House, 34, 20, true).FullName);

        var sim = Begin3(0);
        foreach (var name in new[] { "Gamini Wewa", "Jaya Wewa", "Wewa" })
            Assert.AreEqual(name, sim.SpawnBuilding(0, BuildingType.Reservoir, 20, 20, true).FullName);
        sim.Buildings.Find(w => w.Title == "Gamini Wewa").Dead = true;
        var again = Simulation.Load(JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(sim.Save())), Story.Mission("chapter3"));
        Assert.IsTrue(again.Buildings.Exists(w => w.Title == "Jaya Wewa"), "the name is kept after loading");
        Assert.IsFalse(again.Buildings.Exists(w => w.Title == "Abhaya Wewa"), "no name from a later time");
    }

    [Test]
    public void Chapter3_TasksFordsAndSaving()
    {
        var sim = Begin3(1);
        var run = sim.Mission;
        sim.SpawnBuilding(0, BuildingType.Barracks, 22, 16, true);
        var hero = run.Find("pandukabhaya");
        hero.X = 18; hero.Z = 15;
        Until(sim, () => run.Current.id == "villages", 5, "villages");
        sim.Players[0].Stock[0] = 0;
        hero.X = 30; hero.Z = 19;
        for (int i = 0; i < 5; i++) { Talk(sim); sim.Step(); }
        Assert.IsFalse(run.TaskDone(run.Current.tasks[0]), "no food, no friends");
        sim.Players[0].Stock[0] = 260;
        for (int i = 0; i < 5; i++) { Talk(sim); sim.Step(); }
        Assert.IsTrue(run.TaskDone(run.Current.tasks[0]));
        Assert.AreEqual(60, sim.Players[0].Get(ResKind.Food));
        sim.SpawnBuilding(0, BuildingType.Reservoir, 20, 20, true);
        for (int i = 0; i < 5; i++) { Talk(sim); sim.Step(); }
        Assert.IsFalse(run.TaskDone(run.Current.tasks[3]), "a wewa elsewhere doesn't count");
        bool built = false;
        for (int y = 20; y < 32 && !built; y++) for (int x = 44; x < 56 && !built; x++)
            if (sim.CanPlace(BuildingType.Reservoir, x, y) && Simulation.Dist(x + 1.5f, y + 1.5f, 50, 24) < 7) { sim.SpawnBuilding(0, BuildingType.Reservoir, x, y, true); built = true; }
        Assert.IsTrue(built, "room for a wewa at the dry village");
        for (int i = 0; i < 20; i++) { Talk(sim); sim.Step(); }
        Assert.IsTrue(run.TaskDone(run.Current.tasks[3]));
        string json = JsonUtility.ToJson(sim.Save());
        var again = Simulation.Load(JsonUtility.FromJson<SaveData>(json), Story.Mission("chapter3"));
        Assert.AreEqual(json, JsonUtility.ToJson(again.Save()));
        Assert.IsTrue(again.Mission.TaskDone(again.Mission.Current.tasks[3]));
    }

    [Test]
    public void IdleSoldiers_DontChaseAcrossTheMap()
    {
        var sim = Begin(); Talk(sim);
        var guard = sim.Units.Find(u => u.Type == UnitType.Swordsman);
        float x = guard.X, z = guard.Z;
        var bait = sim.SpawnUnit(1, UnitType.Horseman, x + 6, z);
        bait.Hp = bait.MaxHp = 9000;
        sim.CmdMove(1, new List<Unit> { bait }, 50, 24, false);
        float furthest = 0;
        for (int i = 0; i < 20 * 30; i++) { Talk(sim); sim.Step(); furthest = Mathf.Max(furthest, Simulation.Dist(guard.X, guard.Z, x, z)); }
        Assert.Greater(furthest, 2f, "it does go after the enemy");
        Assert.Less(furthest, 11f);
        Assert.Less(Simulation.Dist(guard.X, guard.Z, x, z), 2f, "and comes back");
    }

    [Test]
    public void Chapter3_EndsWhenNobodyCanRebuild()
    {
        var sim = Begin3(0);
        foreach (var v in Villagers(sim)) v.Dead = true;
        sim.Step(); sim.Step();
        Assert.AreEqual(1, sim.Winner); Assert.AreEqual("lose.home", sim.Mission.LoseText);
        sim = Begin3(0);
        sim.SpawnBuilding(0, BuildingType.Palace, 20, 12, true);
        foreach (var v in Villagers(sim)) v.Dead = true;
        sim.Step(); sim.Step();
        Assert.Less(sim.Winner, 0, "a palace can train new villagers");
    }

    [Test]
    public void CommonCause_HealsButNeverTooMuch()
    {
        var sim = Begin3(0);
        var hero = sim.Mission.Find("pandukabhaya");
        var friends = Army(sim).FindAll(u => u != hero);
        friends[0].Hp = 10; friends[1].Hp = friends[1].MaxHp - 1;
        Assert.IsNull(sim.CmdAbility(0, hero));
        Assert.AreEqual(28f, friends[0].Hp, 0.01f);
        Assert.AreEqual(friends[1].MaxHp, friends[1].Hp, 0.01f);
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

    /// <summary>Every cut scene a mission plays.</summary>
    static List<string> Scenes(MissionDef m)
    {
        var list = new List<string>();
        if (!string.IsNullOrEmpty(m.opening)) list.Add(m.opening);
        foreach (var s in m.steps) foreach (var part in new[] { s.enter, s.later, s.done }) foreach (var a in part) if (a.type == "PlayScene") list.Add(a.text);
        return list;
    }

    [Test]
    public void EveryCutScene_IsComplete()
    {
        int n = 0;
        foreach (string id in Story.Missions())
            foreach (string scene in Scenes(Story.Mission(id)))
            {
                n++;
                var def = Cutscene.Load(scene);
                Assert.Greater(def.length, 0);
                foreach (var a in def.actors)
                {
                    Assert.IsTrue(System.Array.Exists(Catalog.Get.prefabs, p => p.name == a.model), scene + ": no model " + a.model);
                    for (int i = 1; i < a.moves.Length; i++) Assert.GreaterOrEqual(a.moves[i].t + 0.02f, a.moves[i - 1].t + a.moves[i - 1].seconds, scene + ": " + a.id + " starts a move too early");
                }
                for (int i = 1; i < def.shots.Length; i++) Assert.Greater(def.shots[i].t, def.shots[i - 1].t);
                foreach (var s in def.sounds) Names.Parse<Sound>(s.sound);
                for (int i = 0; i < def.captions.Length; i++) Assert.LessOrEqual(def.captions[i].t + def.captions[i].seconds, i + 1 < def.captions.Length ? def.captions[i + 1].t : def.length, scene + ": captions overlap");
            }
        Assert.GreaterOrEqual(n, 2);
    }

    [Test]
    public void AScene_StopsTheWorldAndSurvivesSaving()
    {
        var sim = Begin(); Talk(sim);
        var run = sim.Mission;
        sim.SpawnBuilding(0, BuildingType.Storehouse, 26, 15, true);
        sim.SpawnBuilding(0, BuildingType.House, 22, 20, true); sim.SpawnBuilding(0, BuildingType.House, 25, 20, true);
        var hero = run.Find("vijaya");
        hero.X = 25.5f; hero.Z = 17.5f;
        Until(sim, () => run.Current.id == "gather", 5, "gather");
        Gather(sim, Villagers(sim).GetRange(0, 2), ResKind.Food);
        Gather(sim, Villagers(sim).GetRange(2, 3), ResKind.Wood);
        Until(sim, () => run.Current.id == "missing", 300, "missing");
        Talk(sim);
        hero.X = 31; hero.Z = 32;
        for (int i = 0; i < 100 && run.SceneId == null; i++) sim.Step();
        Assert.AreEqual("chapter1_kuveni", run.SceneId);
        for (int i = 0; i < 100; i++) sim.Step();
        Assert.AreEqual("kuveni", run.Current.id, "the mission waits for the scene");
        var again = Simulation.Load(JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(sim.Save())), Story.Mission("chapter1")).Mission;
        Assert.AreEqual("chapter1_kuveni", again.SceneId);
        again.CloseScene();
        Assert.IsFalse(again.Waiting);
        run.CloseScene();
        sim.Step(); sim.Step();
        Assert.AreEqual("palace", run.Current.id);
        Assert.AreEqual(5, Villagers(sim).Count);
    }

    [Test]
    public void EveryChapter_HasAllItsTexts()
    {
        var all = Story.Missions();
        foreach (string id in Story.Chapters) if (!all.Contains(id)) all.Add(id);
        all.AddRange(Story.Lessons);
        foreach (string id in all)
        {
            var m = Story.Mission(id);
            var keys = new List<string> { m.title, m.intro, m.tag, m.date, m.win };
            foreach (var s in m.sides) { keys.Add(s.name); keys.Add(s.text); Assert.IsNotNull(Catalog.Get.Icon(s.portrait), s.portrait); }
            foreach (var l in m.ending) Assert.IsTrue(string.IsNullOrEmpty(l.portrait) || Catalog.Get.Icon(l.portrait) != null, "no picture of " + l.portrait);
            foreach (var l in m.lose) keys.Add(l.text);
            foreach (var s in m.steps) { keys.Add(s.objective); foreach (var c in s.choices) keys.Add(c.text); foreach (var t in s.tasks) keys.Add(t.objective); }
            foreach (var d in m.dialogues) foreach (var l in d.lines) { keys.Add(l.speaker); keys.Add(l.text); }
            foreach (var l in m.ending) { if (!string.IsNullOrEmpty(l.speaker)) keys.Add(l.speaker); keys.Add(l.text); }
            foreach (string scene in Scenes(m)) foreach (var c in Cutscene.Load(scene).captions) { if (!string.IsNullOrEmpty(c.speaker)) keys.Add(c.speaker); keys.Add(c.text); }
            foreach (var k in keys) Assert.IsTrue(Texts.Has(k), id + " has no text for '" + k + "'");
        }
    }

    [Test]
    public void Openings_EndWhereTheMissionStarts()
    {
        foreach (string id in Story.Missions())
        {
            var m = Story.Mission(id);
            if (string.IsNullOrEmpty(m.opening)) continue;
            var def = Cutscene.Load(m.opening);
            var sim = MissionRunner.Start(m, null);
            int onStage = 0;
            foreach (var a in def.actors)
            {
                Assert.IsTrue(System.Array.Exists(Catalog.Get.prefabs, p => p.name == a.model), "no model " + a.model);
                if (a.until < def.length) continue;
                onStage++;
                Vector3 p; float yaw, moving;
                Cutscene.Where(def, a, def.length, out p, out yaw, out moving);
                Assert.AreEqual(0, moving, a.id + " is still moving at the end");
                bool same = sim.Units.Exists(u => (u.Owner == 0 || u == sim.Mission.Guide) && Catalog.UnitModel(u.Type, 0) == a.model && Simulation.Dist(u.X, u.Z, p.x, p.z) < 0.05f)
                    || sim.Buildings.Exists(b => b.Owner == 0 && Catalog.BuildingModel(b.Type, 0) == a.model && Simulation.Dist(b.X, b.Z, p.x, p.z) < 0.05f);
                Assert.IsTrue(same, a.id + " ends at " + p + ", where nobody like that stands");
            }
            Assert.AreEqual(sim.Units.FindAll(u => u.Owner == 0 || u == sim.Mission.Guide).Count + (def.keepBuildings ? 0 : sim.Buildings.FindAll(b => b.Owner == 0).Count), onStage, "everybody is in the scene");
            var last = Cutscene.View(def, def.length);
            Assert.AreEqual(21f, last.distance); Assert.AreEqual(48f, last.pitch); Assert.AreEqual(45f, last.yaw);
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

    [Test]
    public void Island_HasEveryChapterOnLand()
    {
        var def = IslandDef.Get;
        float land = 0;
        var main = IslandDef.Line(def.coasts[0]);
        foreach (var c in def.coasts)
        {
            var line = IslandDef.Line(c);
            var tris = IslandDef.Triangles(line);
            Assert.AreEqual((line.Count - 2) * 3, tris.Count, "the whole shape is filled");
            float filled = 0;
            for (int i = 0; i < tris.Count; i += 3) filled += Mathf.Abs(IslandDef.Area(new List<Vector2> { line[tris[i]], line[tris[i + 1]], line[tris[i + 2]] }));
            float area = Mathf.Abs(IslandDef.Area(line));
            Assert.AreEqual(area, filled, area * 0.001f, "and nothing outside it");
            land += area;
        }
        float km2 = land * IslandDef.KmPerDegree * IslandDef.KmPerDegree;
        Debug.Log("Land on the map: " + (int)km2 + " square km (Sri Lanka has about 65,600)");
        Assert.Greater(km2, 60000f); Assert.Less(km2, 71000f);
        foreach (var id in Story.Chapters)
        {
            var p = System.Array.Find(def.chapters, c => c.id == id);
            Assert.IsNotNull(p, id + " has a place");
            foreach (var part in new[] { ".place", ".today", ".history" }) Assert.IsTrue(Texts.Has(p.key + part), p.key + part);
            if (p.km > 0) continue; // on the coast, or not known
            var at = IslandDef.Flat(p.lon, p.lat);
            bool inside = false;
            for (int i = 0, j = main.Count - 1; i < main.Count; j = i++)
                if (main[i].y > at.y != main[j].y > at.y && at.x < (main[j].x - main[i].x) * (at.y - main[i].y) / (main[j].y - main[i].y) + main[i].x) inside = !inside;
            Assert.IsTrue(inside, id + " is on land");
        }
    }
}
