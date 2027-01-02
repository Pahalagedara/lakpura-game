using System.Collections.Generic;
using Lakpura.Sim;
using NUnit.Framework;

public class TakeDownTests
{
    static Simulation sim;

    static Building Put(BuildingType type, bool done = true, int owner = 0)
    {
        for (int y = 4; y < 60; y++)
            for (int x = 4; x < 60; x++)
                if (sim.CanPlace(type, x, y)) { var b = sim.SpawnBuilding(owner, type, x, y, done); sim.Step(); return b; }
        throw new System.InvalidOperationException("No room");
    }

    [SetUp]
    public void Start()
    {
        sim = Simulation.NewGame(7, Difficulty.Normal);
        sim.AIs.Clear();
        sim.Step();
    }

    [Test]
    public void SeventyPercentComesBack_AndTheGroundIsFree([Values(true, false)] bool done)
    {
        var b = Put(BuildingType.Watchtower, done);
        var stock = (float[])Stock().Clone();
        Assert.IsNull(sim.CmdTakeDown(0, b));
        Assert.AreEqual(stock[1] + 56, Stock()[1], 0.01f, "wood: 70% of 80");
        Assert.AreEqual(stock[2] + 42, Stock()[2], 0.01f, "gold: 70% of 60");
        sim.Step();
        Assert.IsFalse(sim.Buildings.Contains(b));
        Assert.IsTrue(sim.CanPlace(BuildingType.Watchtower, b.TileX, b.TileY));
        Assert.IsNotNull(sim.CmdTakeDown(0, b), "only once");
        Assert.AreEqual(stock[1] + 56, Stock()[1], 0.01f);
    }

    [Test]
    public void WaitingUnits_ArePaidBackInFull()
    {
        var b = Put(BuildingType.Barracks);
        sim.Players[0].Refund(new Cost(500, 500, 500));
        var stock = (float[])Stock().Clone();
        Assert.IsNull(sim.CmdTrain(0, b, UnitType.Spearman));
        Assert.IsNull(sim.CmdTakeDown(0, b));
        Assert.AreEqual(stock[0], Stock()[0], 0.01f);
        Assert.AreEqual(stock[1] + 91, Stock()[1], 0.01f);
    }

    [Test]
    public void TheLastPalace_AndOtherPeoplesBuildings_Stay()
    {
        var palace = sim.Buildings.Find(b => b.Owner == 0 && b.Type == BuildingType.Palace);
        Assert.IsNotNull(sim.CmdTakeDown(0, palace));
        Assert.IsNotNull(sim.CmdTakeDown(0, sim.Buildings.Find(b => b.Owner == 1)));
        Assert.IsNotNull(sim.CmdTakeDown(0, Put(BuildingType.YakkhaHut)), "placed by the story");
        Assert.IsNotNull(sim.CmdTakeDown(0, null));
        var second = Put(BuildingType.Palace, false);
        Assert.IsNotNull(sim.CmdTakeDown(0, palace), "the other one isn't finished");
        Assert.IsNull(sim.CmdTakeDown(0, second));
    }

    [Test]
    public void VillagersOnALostField_StopWork()
    {
        var farm = Put(BuildingType.Farm);
        var farmer = sim.Units.Find(u => u.Owner == 0 && u.Type == UnitType.Villager);
        farmer.X = farm.X; farmer.Z = farm.Z;
        sim.CmdTarget(0, new List<Unit> { farmer }, farm);
        for (int i = 0; i < 100; i++) sim.Step();
        Assert.IsNull(sim.CmdTakeDown(0, farm));
        for (int i = 0; i < 100; i++) sim.Step();
        Assert.IsFalse(farmer.Dead);
        Assert.AreNotEqual(farm.Id, farmer.TargetId);
    }

    static float[] Stock() { return System.Array.ConvertAll(new[] { 0, 1, 2 }, k => (float)sim.Players[0].Stock[k]); }

    [Test]
    public void MendingABuildingShowsUntilItIsDone()
    {
        var sim = MissionRunner.Start(Lakpura.Story.Mission("lesson1"), null);
        sim.Mission.CloseScene();
        while (sim.Mission.Dialogue != null) sim.Mission.CloseDialogue();
        var store = (Building)sim.Get(sim.Mission.Named["store"]);
        store.Hp = store.MaxHp - 40;
        sim.Step();
        Assert.LessOrEqual(store.RepairTime, 0, "nobody is there yet");
        var villager = sim.Units.Find(u => u.Owner == 0 && u.IsWorker);
        sim.CmdTarget(0, new System.Collections.Generic.List<Unit> { villager }, store);
        bool shown = false;
        for (int i = 0; i < 20 * 60 && store.Hp < store.MaxHp; i++)
        {
            float hp = store.Hp;
            sim.Step();
            if (store.Hp > hp) { shown = true; Assert.Greater(store.RepairTime, 0); }
        }
        Assert.IsTrue(shown);
        for (int i = 0; i < 20; i++) sim.Step();
        Assert.LessOrEqual(store.RepairTime, 0, "the bar goes away");
    }
}
