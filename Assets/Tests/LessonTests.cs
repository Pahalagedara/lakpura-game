using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lakpura;
using Lakpura.Sim;
using NUnit.Framework;
using UnityEngine;

/// <summary>Plays the tutorial the way its texts say, and nothing more.</summary>
public class LessonTests
{
    static Simulation sim;
    static MissionRunner Run { get { return sim.Mission; } }

    static void Begin(string id) { sim = MissionRunner.Start(Story.Mission(id), null); Talk(); }
    static void Talk() { while (Run.Dialogue != null) Run.CloseDialogue(); }

    static void Until(string step, float seconds)
    {
        string was = Run.Current.id;
        for (float t = 0; t < seconds && (step == null ? sim.Winner < 0 : Run.Current.id != step); t += Defs.Tick) { Talk(); sim.Step(); }
        Talk();
        Assert.IsTrue(step == null ? sim.Winner == 0 : Run.Current.id == step, "from " + was + " to " + (step ?? "the end") + ": now at " + Run.Current.id + ", winner " + sim.Winner);
    }

    static List<Unit> Mine(UnitType type) { return sim.Units.FindAll(u => !u.Dead && u.Owner == 0 && u.Type == type); }
    static List<Unit> Army() { return sim.Units.FindAll(u => !u.Dead && u.Owner == 0 && u.IsMilitary && u.Tower == 0); }
    static List<Unit> Idle() { return Mine(UnitType.Villager).FindAll(u => u.Order == Order.Idle).Take(1).ToList(); }
    static ResourceNode Node(ResKind kind, TriggerDef near) { return sim.Nodes.Find(n => !n.Dead && n.Kind == kind && Simulation.Dist(n.X, n.Z, near.x, near.y) <= near.r); }

    static void Gather(ResKind kind)
    {
        var node = Node(kind, Run.Current.when[0]);
        Assert.IsNotNull(node, "no " + kind + " in the ring");
        Assert.AreEqual(1, Idle().Count, "somebody is free");
        sim.CmdTarget(0, Idle(), node);
    }

    static void Build(BuildingType type, float x, float z, float within = 12)
    {
        for (int r = 0; r < within; r++)
            for (int ty = (int)z - r; ty <= (int)z + r; ty++)
                for (int tx = (int)x - r; tx <= (int)x + r; tx++)
                    if (sim.CanPlace(type, tx, ty, 0)) { Assert.IsNull(sim.CmdBuild(0, type, tx, ty, Mine(UnitType.Villager))); return; }
        Assert.Fail("no room for " + type);
    }

    [Test]
    public void Villagers_CanBeLearned()
    {
        Begin("lesson1");
        for (int i = 0; i < 100; i++) sim.Step();
        Assert.AreEqual("look", Run.Current.id, "waits for the player");
        Run.Act("MoveMap"); Until("select", 1);
        Run.Act("SelectVillager"); Until("food", 1);
        Gather(ResKind.Food); Until("wood", 60);
        Gather(ResKind.Wood); Until("gold", 60);
        Gather(ResKind.Gold); Until("hunt", 60);
        sim.CmdTarget(0, Idle(), sim.Get(Run.Named["deer"])); Until("house", 60);
        Build(BuildingType.House, 32, 25); Until("repair", 60);
        sim.CmdTarget(0, Mine(UnitType.Villager).Take(1).ToList(), sim.Get(Run.Named["store"])); Until("farm", 90);
        Build(BuildingType.Farm, 27, 33); Until("train", 60);
        Assert.IsNull(sim.CmdTrain(0, sim.Buildings.Find(b => b.Type == BuildingType.Palace), UnitType.Villager));
        Until(null, 30);
        Debug.Log("Lesson 1 took " + (int)sim.Time + " game seconds");
    }

    /// <summary>No tricks: everybody attack-moves, or just waits for the enemy.</summary>
    [Test]
    public void TheArmy_CanBeLearned()
    {
        Begin("lesson2");
        Run.Act("SelectCircle"); Until("move", 1);
        sim.CmdMove(0, Army(), 34, 28, false); Until("attack", 20);
        sim.CmdMove(0, Army(), 46, 28, true); Run.Act("AttackMove"); Until("spears", 60);
        Assert.GreaterOrEqual(Army().Count, 5);
        Until("archers", 90);
        Until("riders", 90);
        sim.CmdMove(0, Mine(UnitType.Horseman), 48, 26, true); Until("heal", 60);
        Assert.Greater(Army().Count, 6, "most of them live");
        sim.CmdTarget(0, Army(), sim.Buildings.Find(b => b.Type == BuildingType.Hospital)); Until(null, 90);
        Debug.Log("Lesson 2 took " + (int)sim.Time + " game seconds, with " + Army().Count + " soldiers left");
    }

    [Test]
    public void TheArmy_IsLostWithoutSoldiers()
    {
        Begin("lesson2");
        foreach (var u in Army()) u.Dead = true;
        sim.Step(); sim.Step();
        Assert.AreEqual(1, sim.Winner); Assert.AreEqual("lose.army", Run.LoseText);
    }

    [Test]
    public void TheTown_CanBeLearned()
    {
        Begin("lesson3");
        Build(BuildingType.Barracks, 34, 25); Until("train", 90);
        var barracks = sim.Buildings.Find(b => b.Type == BuildingType.Barracks);
        for (int i = 0; i < 2; i++) Assert.IsNull(sim.CmdTrain(0, barracks, UnitType.Archer));
        Until("age", 60);
        Assert.IsNull(sim.CmdAdvance(0, sim.Buildings.Find(b => b.Type == BuildingType.Palace)));
        Until("wall", 60);
        var line = new List<Tile>();
        sim.WallLine(0, 40, 27, 40, 34, line);
        Assert.IsNull(sim.CmdBuildWall(0, line, Mine(UnitType.Villager))); Until("gate", 120);
        Assert.IsTrue(sim.CanPlace(BuildingType.Gate, 40, 29, 0, true), "a gate fits on the wall");
        Assert.IsNull(sim.CmdBuild(0, BuildingType.Gate, 40, 29, Mine(UnitType.Villager), true)); Until("tower", 90);
        Build(BuildingType.Watchtower, 37, 30); Until("climb", 90);
        sim.CmdTarget(0, Mine(UnitType.Archer), sim.Buildings.Find(b => b.Type == BuildingType.Watchtower)); Until("raid", 40);
        Until("siege", 120);
        sim.CmdTarget(0, Mine(UnitType.Elephant), sim.Get(Run.Named["gate"])); Until(null, 90);
        Debug.Log("Lesson 3 took " + (int)sim.Time + " game seconds");
    }

    /// <summary>A child may press things early or in another order, and must not get stuck.</summary>
    [Test]
    public void DoingThingsEarly_IsFine()
    {
        Begin("lesson3");
        sim.Players[0].Refund(new Cost(0, 200, 200));
        Build(BuildingType.Barracks, 34, 25); Until("train", 90);
        ((Building)sim.Get(Run.Named["gate"])).Dead = true;
        while (Run.Current.id != "siege") typeof(MissionRunner).GetMethod("Enter", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(Run, new object[] { Run.StepIndex + 1 });
        Talk();
        Until(null, 5);
    }

    [Test]
    public void Lessons_AskOnlyForThingsThatExist()
    {
        string hud = File.ReadAllText("Assets/Scripts/Game/Hud.cs").Replace("\\n", " ");
        foreach (string id in Story.Lessons)
        {
            var def = Story.Mission(id);
            Assert.IsTrue(Story.IsLesson(def));
            Assert.IsFalse(Story.Chapters.Contains(id));
            foreach (var s in def.steps)
            {
                foreach (var t in s.when)
                {
                    Names.Parse<TriggerType>(t.type);
                    if (t.type == "Did") Assert.Contains(t.act, MissionRunner.Acts);
                }
                foreach (string p in s.point)
                    Assert.IsTrue(hud.Contains("\"" + p + "\"") || Defs.Units.Any(u => u.Name == p) || Defs.Buildings.Any(b => b.Name == p) || Defs.Ages.Any(a => a.Name == p), "no button called " + p);
            }
            foreach (var d in def.dialogues) foreach (var l in d.lines) Assert.IsNotNull(Catalog.Get.Icon(l.portrait), "no picture of " + l.portrait);

            // Every progress line has its words
            var run = MissionRunner.Start(def, null).Mission;
            var list = new List<Progress>();
            for (int i = 0; i < def.steps.Length; i++)
            {
                typeof(MissionRunner).GetMethod("Enter", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(run, new object[] { i });
                run.GetProgress(list);
                foreach (var p in list) Assert.IsTrue(Texts.Has("progress." + p.Key), "progress." + p.Key);
            }
        }
        Assert.AreEqual("lesson2", Story.After("lesson1"));
        Assert.IsNull(Story.After("lesson3"), "the story doesn't start by itself");
    }

    /// <summary>The player's saved chapter must be the same after a lesson.</summary>
    [Test]
    public void ALesson_NeverTouchesTheSave()
    {
        string save = Path.Combine(Application.persistentDataPath, "mission.json");
        bool had = File.Exists(save);
        string before = had ? File.ReadAllText(save) : null;
        var time = File.GetLastWriteTimeUtc(save);
        Begin("lesson1");
        Story.Save(sim);
        Assert.AreEqual(had, File.Exists(save));
        if (!had) return;
        Assert.AreEqual(before, File.ReadAllText(save));
        Assert.AreEqual(time, File.GetLastWriteTimeUtc(save));
    }
}
