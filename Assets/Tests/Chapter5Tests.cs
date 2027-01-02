using System.Collections.Generic;
using Lakpura;
using Lakpura.Sim;
using NUnit.Framework;
using UnityEngine;

public class Chapter5Tests
{
    static Simulation Begin() { var s = MissionRunner.Start(Story.Mission("chapter5"), null); Talk(s); return s; }
    static void Talk(Simulation sim) { sim.Mission.CloseScene(); while (sim.Mission.Dialogue != null) sim.Mission.CloseDialogue(); }
    static void Run(Simulation sim, float seconds) { for (int i = 0; i < seconds * 20; i++) { if (sim.Mission != null) Talk(sim); sim.Step(); } }
    static List<Unit> One(Unit u) { return new List<Unit> { u }; }
    static List<Unit> All(Simulation sim, UnitType t) { return sim.Units.FindAll(u => !u.Dead && u.Owner == 0 && u.Type == t); }

    static Simulation Field()
    {
        var sim = Simulation.NewGame(7, Difficulty.Normal);
        sim.AIs.Clear();
        sim.Units.FindAll(u => u.Owner == Simulation.Wild).ForEach(u => u.Dead = true);
        sim.Step();
        return sim;
    }

    static Building Put(Simulation sim, int owner, BuildingType type, float x, float z, bool done = true)
    {
        for (int r = 0; r < 30; r++)
            for (int ty = (int)z - r; ty <= (int)z + r; ty++)
                for (int tx = (int)x - r; tx <= (int)x + r; tx++)
                    if (sim.CanPlace(type, tx, ty)) return sim.SpawnBuilding(owner, type, tx, ty, done);
        throw new System.InvalidOperationException("No room");
    }

    static bool Build(Simulation sim, BuildingType type, float x, float z, int builders)
    {
        var who = All(sim, UnitType.Villager);
        who.Sort((a, b) => Simulation.Dist(a.X, a.Z, x, z).CompareTo(Simulation.Dist(b.X, b.Z, x, z)));
        if (who.Count > builders) who = who.GetRange(0, builders);
        for (int r = 0; r < 9; r++)
            for (int ty = (int)z - r; ty <= (int)z + r; ty++)
                for (int tx = (int)x - r; tx <= (int)x + r; tx++)
                    if (sim.CanPlace(type, tx, ty, 0)) return sim.CmdBuild(0, type, tx, ty, who) == null;
        return false;
    }

    /// <summary>A plain player who does what the objective says.</summary>
    static void Play(Simulation sim)
    {
        var m = sim.Mission;
        var p = sim.Players[0];
        string step = m.Current.id;
        var king = m.Find("tissa");
        if (king == null) return;
        var guide = m.Guide;
        var spears = All(sim, UnitType.Spearman);
        if (step == "deer" && king.Order == Order.Idle) sim.CmdMove(0, One(king), 45.5f, 34.5f, false);
        if (step == "north" && king.Order == Order.Idle) { var team = new List<Unit>(spears) { king }; sim.CmdMove(0, team, 33.5f, 8f, true); }
        if (guide != null)
        {
            var danger = sim.Units.Find(u => u.Def.Temper > 0 && !u.Dead && u.Calm <= 30 && Simulation.Dist(u, guide) < 9);
            var team = new List<Unit>(spears) { king };
            if (danger != null) { if (!spears.Exists(s => s.Order == Order.Attack)) sim.CmdTarget(0, team, danger); }
            else if (Simulation.Dist(king, guide) > 2f) sim.CmdMove(0, team, guide.X, guide.Z, false);
        }
        bool busy = sim.Buildings.Exists(b => b.Owner == 0 && !b.Done);
        int farms = sim.Buildings.FindAll(b => b.Owner == 0 && b.Type == BuildingType.Farm).Count;
        if (!busy)
        {
            if (step == "city" && !sim.Buildings.Exists(b => b.Title == "Tissa Wewa")) Build(sim, BuildingType.Reservoir, 20, 40, 4);
            else if (step == "dagoba") Build(sim, BuildingType.Dagoba, 27, 39, 8);
            else if (p.PopUsed >= p.PopCap - 1 && p.PopCap < 40) Build(sim, BuildingType.House, 20, 20, 2);
            else if (farms < 8) Build(sim, BuildingType.Farm, 15, 45, 2);
        }
        var palace = sim.Buildings.Find(b => b.Owner == 0 && b.Type == BuildingType.Palace);
        if (p.Age == 1 && step == "city") sim.CmdAdvance(0, palace);
        if (palace.Queue.Count == 0 && All(sim, UnitType.Villager).Count < 20) sim.CmdTrain(0, palace, UnitType.Villager);
        var workers = All(sim, UnitType.Villager);
        int wood = workers.FindAll(u => u.Order == Order.Gather && u.GatherKind == ResKind.Wood).Count, gold = workers.FindAll(u => u.Order == Order.Gather && u.GatherKind == ResKind.Gold).Count;
        foreach (var v in workers)
        {
            if (v.Order != Order.Idle) continue;
            var kind = gold < 5 ? ResKind.Gold : wood < 5 ? ResKind.Wood : ResKind.Food;
            var source = sim.FindSource(v, kind, 40f);
            if (source == null) continue;
            if (kind == ResKind.Gold) gold++; else if (kind == ResKind.Wood) wood++;
            v.GatherKind = kind;
            sim.CmdTarget(0, One(v), source);
        }
    }

    [Test]
    public void CanBePlayedToTheEnd()
    {
        var sim = Begin();
        var log = new System.Text.StringBuilder("Chapter 5: ");
        string step = "", events = "";
        float behind = 0;
        for (int i = 0; i < 20 * 1800 && sim.Winner < 0; i++)
        {
            Talk(sim);
            if (sim.Mission.Current.id != step) { step = sim.Mission.Current.id; log.Append(step + " at " + (int)sim.Time + " s; "); }
            if (i % 20 == 0) Play(sim);
            sim.Step();
            if (sim.Mission.Guide != null && sim.Mission.Find("sanghamitta") != null) behind = Mathf.Max(behind, Simulation.Dist(sim.Mission.Find("sanghamitta"), sim.Mission.Guide));
            foreach (var e in sim.Events) if (e.Kind == EventKind.GuideAfraid || e.Kind == EventKind.DrivenOff || e.Kind == EventKind.GuideWaits || (e.Kind == EventKind.UnitDied && e.Owner == 0)) events += e.Kind + " " + (e.By != 0 ? e.By : e.Type) + " at " + (int)sim.Time + "; ";
            sim.Events.Clear();
        }
        Debug.Log(log + "end at " + (int)sim.Time + " s. " + events);
        Assert.AreEqual(0, sim.Winner, log.ToString() + events);
        Assert.Greater(behind, 0f); Assert.Less(behind, 6f, "Sanghamitta walks with the sapling");
        foreach (var m in All(sim, UnitType.Monk)) Assert.Less(Simulation.Dist(m.X, m.Z, 22, 35.5f), 16f, "the monks came to the city too");
        Assert.IsTrue(events.Contains("GuideAfraid Leopard"), "the bearers meet a leopard: " + events);
        Assert.IsTrue(events.Contains("GuideAfraid WildElephant"), "and an elephant: " + events);
        Assert.IsNotNull(sim.Buildings.Find(b => b.Title == "Abhaya Wewa")); Assert.IsNotNull(sim.Buildings.Find(b => b.Title == "Tissa Wewa"));
    }

    [Test]
    public void GoldenAge_ComesAfterTheKingdomAge_AndNeedsAWewa()
    {
        var sim = Field();
        var p = sim.Players[0];
        var palace = sim.Buildings.Find(b => b.Owner == 0 && b.Type == BuildingType.Palace);
        p.Refund(new Cost(5000, 5000, 5000));
        Assert.AreEqual("Build a barracks first", sim.CmdAdvance(0, palace));
        Put(sim, 0, BuildingType.Barracks, 20, 20);
        int food = p.Get(ResKind.Food), gold = p.Get(ResKind.Gold);
        Assert.IsNull(sim.CmdAdvance(0, palace));
        Assert.AreEqual(food - 400, p.Get(ResKind.Food)); Assert.AreEqual(gold - 150, p.Get(ResKind.Gold));
        Run(sim, 41);
        Assert.AreEqual(1, p.Age);
        Assert.IsNotNull(sim.CmdBuild(0, BuildingType.Dagoba, 5, 5, new List<Unit>()));
        Assert.AreEqual("Build a wewa first", sim.CmdAdvance(0, palace));
        Put(sim, 0, BuildingType.Reservoir, 20, 20);
        food = p.Get(ResKind.Food); gold = p.Get(ResKind.Gold);
        Assert.IsNull(sim.CmdAdvance(0, palace));
        Assert.AreEqual(food - 600, p.Get(ResKind.Food)); Assert.AreEqual(gold - 300, p.Get(ResKind.Gold));
        Run(sim, 41);
        Assert.AreEqual(1, p.Age, "it takes longer");
        Run(sim, 10);
        Assert.AreEqual(2, p.Age);
        Assert.AreEqual("This is the last age", sim.CmdAdvance(0, palace));
    }

    [Test]
    public void Monks_HealPeople_AndThereAreNeverMoreThanFive()
    {
        var sim = Field();
        var p = sim.Players[0];
        p.Refund(new Cost(5000, 5000, 5000)); p.Age = 2;
        for (int i = 0; i < 6; i++) Put(sim, 0, BuildingType.House, 20, 20);
        var dagoba = Put(sim, 0, BuildingType.Dagoba, 25, 25);
        for (int i = 0; i < 5; i++) Assert.IsNull(sim.CmdTrain(0, dagoba, UnitType.Monk));
        Run(sim, 19);
        Assert.IsNotNull(sim.CmdTrain(0, dagoba, UnitType.Monk), "one is here and four are coming");
        Run(sim, 75);
        var monks = All(sim, UnitType.Monk);
        Assert.AreEqual(5, monks.Count);
        Assert.AreEqual("You can have 5 monks", sim.CmdTrain(0, dagoba, UnitType.Monk));
        var hurt = sim.SpawnUnit(0, UnitType.Elephant, monks[0].X + 1, monks[0].Z); hurt.Hp = 10;
        Run(sim, 10);
        Assert.AreEqual(10 + hurt.MaxHp * 0.3f, hurt.Hp, hurt.MaxHp * 0.02f, "five monks heal no faster than one");
        sim.CmdTarget(0, monks, sim.Nodes[0]);
        Assert.AreNotEqual(Order.Gather, monks[0].Order, "they don't work");
        Assert.IsNotNull(sim.CmdTakeDown(0, dagoba), "a sacred place stays");
    }

    [Test]
    public void NobodyHarms_MonksOrTheDagoba()
    {
        var sim = Field();
        var dagoba = Put(sim, 0, BuildingType.Dagoba, 32, 32);
        var monk = sim.SpawnUnit(0, UnitType.Monk, dagoba.X, dagoba.Z - 3);
        Put(sim, 1, BuildingType.Watchtower, monk.X, monk.Z - 2);
        var army = new List<Unit>();
        for (int i = 0; i < 6; i++) army.Add(sim.SpawnUnit(1, i < 3 ? UnitType.Archer : UnitType.Elephant, monk.X - 2 + i * 0.7f, monk.Z - 2));
        var leopard = sim.SpawnUnit(Simulation.Wild, UnitType.Leopard, monk.X + 2, monk.Z);
        sim.CmdTarget(1, army, dagoba);
        Run(sim, 5);
        sim.CmdTarget(1, army, monk);
        Run(sim, 5);
        Assert.AreEqual(monk.MaxHp, monk.Hp); Assert.IsFalse(monk.Dead);
        Assert.AreEqual(dagoba.MaxHp, dagoba.Hp);
        Assert.AreEqual(0, sim.Projectiles.Count);
        Assert.AreNotEqual(monk.Id, leopard.TargetId);
        var villager = sim.SpawnUnit(0, UnitType.Villager, monk.X, monk.Z - 1);
        Run(sim, 12);
        Assert.IsTrue(villager.Dead, "but others are still attacked");
    }

    [Test]
    public void AnimalsNearAMonk_AreAtPeace()
    {
        var sim = Field();
        var farm = Put(sim, 0, BuildingType.Farm, 32, 32);
        float x = farm.X, z = farm.Z;
        var monk = sim.SpawnUnit(0, UnitType.Monk, x, z);
        var deer = sim.SpawnUnit(Simulation.Wild, UnitType.Deer, x + 2.5f, z);
        var soldier = sim.SpawnUnit(0, UnitType.Archer, x - 1, z);
        var hunter = sim.SpawnUnit(0, UnitType.Villager, x, z - 1);
        sim.CmdTarget(0, new List<Unit> { soldier, hunter }, deer);
        Assert.AreEqual(Order.Idle, soldier.Order); Assert.AreEqual(Order.Idle, hunter.Order);

        // The hunt was already on when the monk came
        monk.Dead = true;
        sim.CmdTarget(0, new List<Unit> { soldier, hunter }, deer);
        Assert.AreEqual(Order.Attack, soldier.Order); Assert.AreEqual(Order.Hunt, hunter.Order);
        sim.SpawnUnit(0, UnitType.Monk, deer.X, deer.Z);
        sim.Step();
        Assert.AreEqual(Order.Idle, soldier.Order); Assert.AreNotEqual(Order.Hunt, hunter.Order);
        Run(sim, 1);
        Assert.AreEqual(deer.MaxHp, deer.Hp);

        // And a leopard leaves a lonely villager alone
        soldier.Dead = deer.Dead = true;
        var leopard = sim.SpawnUnit(Simulation.Wild, UnitType.Leopard, hunter.X + 1, hunter.Z);
        sim.SpawnUnit(0, UnitType.Monk, hunter.X, hunter.Z);
        Run(sim, 5);
        Assert.AreEqual(hunter.MaxHp, hunter.Hp);
        Assert.AreNotEqual(Order.Attack, leopard.Order);
    }

    [Test]
    public void HelpingHands_MakesVillagersFaster()
    {
        var made = new float[2];
        for (int k = 0; k < 2; k++)
        {
            var sim = Field();
            var farm = Put(sim, 0, BuildingType.Farm, 25, 25);
            var v = sim.SpawnUnit(0, UnitType.Villager, farm.X, farm.Z);
            var king = sim.SpawnUnit(0, UnitType.Tissa, farm.X + 2, farm.Z);
            sim.CmdTarget(0, One(v), farm);
            if (k == 1) { Assert.IsNull(sim.CmdAbility(0, king)); Assert.IsNotNull(sim.CmdAbility(0, king), "needs a rest"); Assert.AreEqual(0, king.BoostTime); }
            Run(sim, 10);
            made[k] = v.CarryAmount;
        }
        Assert.AreEqual(1.5f, made[1] / made[0], 0.05f);
    }

    [Test]
    public void Bearers_StopForDanger_AndGoOnWhenItIsGone()
    {
        var sim = Begin();
        int road = sim.Mission.Def.StepIndex("road");
        var save = sim.Save();
        save.step = road;
        sim = Simulation.Load(JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(save)), Story.Mission("chapter5"));
        var king = sim.Mission.Find("tissa");
        king.X = 33.5f; king.Z = 8;
        var bearers = sim.SpawnUnit(Simulation.Neutral, UnitType.SaplingBearers, 33.5f, 6.5f);
        sim.Mission.Named["sapling"] = bearers.Id;
        var leopard = sim.SpawnUnit(Simulation.Wild, UnitType.Leopard, 33.5f, 11f);
        leopard.PostX = 33.5f; leopard.PostZ = 11;
        for (int i = 0; i < 4; i++) { var s = sim.SpawnUnit(0, UnitType.Spearman, 33.5f + i * 0.5f, 7.2f); s.Hp = s.MaxHp = 9999; }
        Run(sim, 2);
        Assert.AreEqual(Order.Idle, bearers.Order, "they wait");
        string json = JsonUtility.ToJson(sim.Save());
        Assert.AreEqual(json, JsonUtility.ToJson(Simulation.Load(JsonUtility.FromJson<SaveData>(json), Story.Mission("chapter5")).Save()));
        leopard.Dead = true;
        king.X = 34; king.Z = 11;
        Run(sim, 3);
        Assert.AreEqual(Order.Move, bearers.Order, "and go on");
        Assert.AreEqual(bearers.MaxHp, bearers.Hp);
    }

    [Test]
    public void Models_AreThere()
    {
        foreach (var name in new[] { "Hero_Tissa", "Monk", "SaplingBearers", "BoSapling", "Dagoba" })
        {
            Assert.IsTrue(System.Array.Exists(Catalog.Get.prefabs, p => p.name == name), name);
            Assert.IsNotNull(Catalog.Get.Icon(name), name + " icon");
        }
    }
}
