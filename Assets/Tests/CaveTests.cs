using System.Collections.Generic;
using Lakpura;
using Lakpura.Sim;
using NUnit.Framework;

/// <summary>Hiding in caves, and the people of chapter 7.</summary>
public class CaveTests
{
    static Simulation World()
    {
        return MissionRunner.Start(new MissionDef
        {
            id = "cave", seed = 3, food = 200,
            map = new[] { new MapFeature { kind = "Clear", x = 32, y = 32, count = 900 } },
            setup = new[]
            {
                new ActionDef { type = "Spawn", building = "Cave", owner = 2, x = 31, y = 31, name = "cave" },
                new ActionDef { type = "Spawn", unit = "Valagamba", owner = 0, x = 32.5f, y = 30.2f, name = "king" },
            },
            steps = new[] { new StepDef { id = "a", when = new[] { new TriggerDef { type = "HoldTime", seconds = 9999 } } } },
        }, null);
    }

    static void Run(Simulation sim, float seconds) { for (int i = 0; i < seconds * 20; i++) { sim.Step(); sim.Events.Clear(); } }

    [Test]
    public void NobodySeesThoseWhoStandStillInACave()
    {
        var sim = World();
        var king = sim.Mission.Find("king");
        king.Hp = 100;
        Run(sim, 1);
        var foe = sim.SpawnUnit(1, UnitType.Swordsman, 33.5f, 28.5f);
        Run(sim, 10);
        Assert.Greater(king.Hp, 110, "he rests");
        Assert.AreEqual(foe.MaxHp, foe.Hp, "and waits for an order");
        float rested = king.Hp;
        sim.CmdMove(0, new List<Unit> { king }, 25, 22, false);
        Run(sim, 6);
        Assert.Less(king.Hp, rested, "outside he is seen");
    }

    [Test]
    public void ACaveDoesNotHideSomeoneWhoIsBeingHit()
    {
        var sim = World();
        var king = sim.Mission.Find("king");
        king.Z = 24;
        sim.SpawnUnit(1, UnitType.Swordsman, 32.5f, 23.2f).Hp = 9999;
        Run(sim, 3);
        sim.CmdMove(0, new List<Unit> { king }, 32.5f, 30.2f, false);
        Run(sim, 5);
        float before = king.Hp;
        Assert.LessOrEqual(Simulation.Dist(king, sim.Buildings[0]), Defs.CaveRange, "he is in the cave");
        Run(sim, 4);
        Assert.Less(king.Hp, before, "but the soldier came in behind him");
    }

    [Test]
    public void ACaveHasRoomForEight()
    {
        var sim = World();
        for (int i = 0; i < 11; i++) sim.SpawnUnit(0, UnitType.Archer, 30.5f + i * 0.4f, 30.2f);
        Run(sim, 1);
        Assert.AreEqual(Defs.CaveRoom, sim.Units.FindAll(u => u.VeilTime > 0).Count);
    }

    [Test]
    public void AHomeCaveHidesNobodyButTrainsPeople()
    {
        var sim = World();
        var cave = sim.Buildings.Find(b => b.Type == BuildingType.Cave);
        cave.Owner = 0;
        Run(sim, 1);
        Assert.AreEqual(0, sim.Mission.Find("king").VeilTime);
        sim.CmdTrain(0, cave, UnitType.Villager);
        Run(sim, 12);
        Assert.IsTrue(sim.Units.Exists(u => u.IsWorker && u.Owner == 0));
        Assert.IsTrue(Simulation.Safe(cave), "nobody attacks a cave");
    }

    [Test]
    public void TheKingCanVanishAnywhere()
    {
        var sim = World();
        var king = sim.Mission.Find("king");
        king.X = 24; king.Z = 24;
        for (int i = 0; i < 10; i++) sim.SpawnUnit(0, UnitType.Archer, 22f + i * 0.5f, 25);
        Assert.IsNull(sim.CmdAbility(0, king));
        Assert.AreEqual(1 + Defs.SmokeUnits, sim.Units.FindAll(u => u.VeilTime > 0).Count);
    }

    [Test]
    public void EachHasAModelAPictureAndMovements([Values("Hero_Valagamba", "Hero_Tanasiva", "Hero_Dathika", "Hero_Mahaculika", "Hero_Anula", "Hero_Somadevi", "RoyalChariot")] string model)
    {
        Assert.IsNotNull(Catalog.Get.Icon(model), "picture");
        Assert.AreEqual(0, Catalog.Get.Model(model).bounds.min.y, 0.01f, "stands on the ground");
        foreach (Clip clip in new[] { Clip.Stand, Clip.Walk, Clip.Run, Clip.Work }) Assert.Greater(Puppet.Get(model).At(clip, 0.3f).vertexCount, 0);
    }
}
