using System.Collections.Generic;
using Lakpura;
using Lakpura.Sim;
using NUnit.Framework;
using UnityEngine;

/// <summary>Four Kingdoms: trees that grow, animals with young, the old villager, and the beauty of a city.</summary>
public class LivingLandTests
{
    static Simulation World(bool animals = true)
    {
        var sim = Simulation.NewRealm(5, Difficulty.Easy, 3);
        sim.AIs.Clear();
        for (int i = 0; i < 3; i++) sim.Players[0].Stock[i] = 5000;
        foreach (var u in sim.Units) if (u.Owner == Simulation.Wild && (!animals || u.Def.Temper > 0)) u.Dead = true;
        sim.Step();
        return sim;
    }

    static void Run(Simulation sim, float seconds) { for (int i = 0; i < seconds * 20; i++) sim.Step(); }
    static Building Palace(Simulation sim) { return sim.Buildings.Find(b => b.Owner == 0 && b.Type == BuildingType.Palace); }
    static List<Unit> Mine(Simulation sim) { return sim.Units.FindAll(u => u.Owner == 0 && u.IsWorker); }

    static Tile Free(Simulation sim, BuildingType type, int away = 4)
    {
        var p = Palace(sim);
        for (int r = away; r < 20; r++) for (int y = -r; y <= r; y++) for (int x = -r; x <= r; x++)
            if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(y)) == r && sim.CanPlace(type, (int)p.X + x, (int)p.Z + y)) return new Tile((int)p.X + x, (int)p.Z + y);
        Assert.Fail("no room for " + type);
        return new Tile();
    }

    [Test]
    public void APlantedTreeGrowsAndThenGivesWood()
    {
        var sim = World();
        var at = Free(sim, BuildingType.Sapling);
        int wood = sim.Players[0].Get(ResKind.Wood);
        Assert.IsNull(sim.CmdBuildWall(0, new List<Tile> { at }, Mine(sim), BuildingType.Sapling));
        Assert.AreEqual(wood - 5, sim.Players[0].Get(ResKind.Wood));
        ResourceNode tree = null;
        for (int i = 0; i < 40 && tree == null; i++) { Run(sim, 1); tree = sim.Nodes.Find(n => n.TileX == at.X && n.TileY == at.Y); }
        Assert.IsNotNull(tree, "planted");
        Assert.IsFalse(sim.Buildings.Exists(b => b.Type == BuildingType.Sapling));
        Assert.IsFalse(Simulation.Ripe(tree));
        Assert.IsFalse(sim.Map.Walkable(at.X, at.Y));
        Run(sim, Defs.TreeGrows + 5);
        Assert.AreEqual(Defs.TreeWood, tree.Amount);
        Assert.IsFalse(tree.Growing);
    }

    [Test]
    public void AYoungTreeIsLeftAlone()
    {
        var sim = World();
        var tree = sim.Nodes.Find(n => n.Kind == ResKind.Wood);
        tree.Growing = true; tree.Amount = 10;
        var who = Mine(sim)[0];
        who.X = tree.X + 1.2f; who.Z = tree.Z;
        sim.CmdTarget(0, new List<Unit> { who }, tree);
        Run(sim, 5);
        Assert.AreNotEqual(tree.Id, who.TargetId);
        Assert.GreaterOrEqual(tree.Amount, 10);
    }

    [Test]
    public void BerriesComeBack()
    {
        var sim = World();
        var p = Palace(sim);
        var bush = sim.Nodes.Find(n => n.Kind == ResKind.Food && Simulation.Dist(n, p) < 12);
        bush.Amount = 3;
        sim.CmdTarget(0, new List<Unit> { Mine(sim)[0] }, bush);
        Run(sim, 20);
        Assert.IsFalse(bush.Dead);
        Assert.IsTrue(bush.Growing);
        Run(sim, Defs.BerriesGrow);
        Assert.IsTrue(Simulation.Ripe(bush));
    }

    [Test]
    public void AForestSpreadsAgainButNeverClosesAPath()
    {
        var sim = World(false);
        int all = sim.Nodes.FindAll(n => n.Kind == ResKind.Wood).Count, k = 0;
        foreach (var n in sim.Nodes) if (n.Kind == ResKind.Wood && k++ % 4 == 0) n.Dead = true;
        sim.Step();
        int left = sim.Nodes.FindAll(n => n.Kind == ResKind.Wood).Count;
        Run(sim, 400);
        int now = sim.Nodes.FindAll(n => n.Kind == ResKind.Wood).Count;
        Assert.Greater(now, left + 20);
        Assert.LessOrEqual(now, all);
        int region = 0;
        foreach (int r in Simulation.Rulers)
        {
            var p = sim.Buildings.Find(b => b.Owner == r && b.Type == BuildingType.Palace);
            int x, y; sim.Map.NearestWalkable(p.X + 3, p.Z, out x, out y);
            int here = sim.Map.Region(0, x, y);
            if (region == 0) region = here;
            Assert.AreEqual(region, here, "every kingdom can still be reached");
        }
    }

    [Test]
    public void AGemPitGivesGoldForEver()
    {
        var sim = World(false);
        sim.Players[0].Age = 1;
        var at = Free(sim, BuildingType.GemPit);
        var who = new List<Unit> { Mine(sim)[0] };
        Assert.IsNull(sim.CmdBuild(0, BuildingType.GemPit, at.X, at.Y, who));
        int gold = sim.Players[0].Get(ResKind.Gold);
        Run(sim, 180);
        Assert.Greater(sim.Players[0].Get(ResKind.Gold), gold + 10);
    }

    [Test]
    public void AnimalsHaveYoungWhoGrowUp()
    {
        var sim = World();
        int first = sim.Units.FindAll(u => u.Type == UnitType.Deer).Count;
        Assert.IsTrue(sim.Units.Exists(u => u.YoungTime > 0));
        var young = sim.Units.Find(u => u.YoungTime > 0 && u.Type == UnitType.Deer);
        Assert.IsTrue(sim.AtPeace(young), "nobody hunts it");
        Run(sim, Defs.YoungFor + 2);
        Assert.AreEqual(0, young.YoungTime);
        Run(sim, 120);
        int now = sim.Units.FindAll(u => u.Type == UnitType.Deer).Count;
        Assert.Greater(now, first);
        Assert.LessOrEqual(now, Defs.MostDeer);
    }

    static Simulation Hunt(float chance, out Unit hunter, out Unit young)
    {
        var sim = World();
        sim.ScoldChance = chance;
        var p = Palace(sim);
        hunter = Mine(sim)[0];
        var mother = sim.SpawnUnit(Simulation.Wild, UnitType.Deer, p.X + 4, p.Z - 4);
        mother.Mother = true;
        young = sim.SpawnUnit(Simulation.Wild, UnitType.Deer, p.X + 4.5f, p.Z - 4);
        young.YoungTime = 100; young.MotherId = mother.Id;
        sim.CmdTarget(0, new List<Unit> { hunter }, mother);
        for (int i = 0; i < 60 && !mother.Dead; i++) Run(sim, 1);
        Assert.IsTrue(mother.Dead);
        return sim;
    }

    [Test]
    public void TheOldVillagerScoldsAndGoesAway()
    {
        Unit hunter, young;
        var sim = Hunt(1f, out hunter, out young);
        Assert.IsNotNull(sim.Scold);
        int line = sim.Scold.Line;
        Assert.Less(line, Defs.ScoldLines);
        bool talked = false, shook = false;
        float hp = hunter.Hp; int food = sim.Players[0].Get(ResKind.Food);
        for (int i = 0; i < 1200 && sim.Scold != null; i++)
        {
            sim.Step();
            if (sim.Scold == null || sim.Scold.Now != Scolding.Part.Talks) continue;
            talked = true;
            shook |= ((Unit)sim.Get(sim.Scold.Elder)).Working && hunter.ScoldTime > 0;
        }
        Assert.IsTrue(talked && shook);
        Assert.IsNull(sim.Scold);
        sim.Step();
        Assert.IsFalse(sim.Units.Exists(u => u.Type == UnitType.Elder));
        Assert.AreEqual(hp, hunter.Hp);
        Assert.GreaterOrEqual(sim.Players[0].Get(ResKind.Food), food);
        Run(sim, 20);
        Assert.AreNotEqual(Order.Idle, hunter.Order, "back to work");
        Assert.IsNotNull(sim.Get(young.MotherId), "somebody else looks after the little one");
    }

    [Test]
    public void UsuallyNobodyComes()
    {
        Unit hunter, young;
        Assert.IsNull(Hunt(0f, out hunter, out young).Scold);
    }

    [Test]
    public void RoadsAreFasterAndGrassCoversThem()
    {
        var sim = World(false);
        var p = Palace(sim);
        var line = new List<Tile>();
        int y = (int)p.Z - 3, x0 = (int)p.X - 4;
        for (int x = 0; x < 8; x++) if (sim.CanPlace(BuildingType.Road, x0 + x, y)) line.Add(new Tile(x0 + x, y));
        Assert.Greater(line.Count, 4);
        float before = sim.Beauty(0);
        Assert.IsNull(sim.CmdBuildWall(0, line, Mine(sim), BuildingType.Road));
        Run(sim, 40);
        foreach (var t in line) { Assert.AreEqual(Ground.Road, sim.Map.Tiles[sim.Map.Index(t.X, t.Y)]); Assert.IsTrue(sim.Map.Walkable(t.X, t.Y)); Assert.IsTrue(sim.Map.Buildable(t.X, t.Y)); }
        Assert.Greater(sim.Beauty(0), before);
        Assert.IsFalse(sim.CanPlace(BuildingType.Road, line[0].X, line[0].Y));
        Assert.IsNull(sim.CmdBuildWall(0, line, Mine(sim), BuildingType.Lawn));
        Run(sim, 40);
        foreach (var t in line) Assert.AreEqual(Ground.Grass, sim.Map.Tiles[sim.Map.Index(t.X, t.Y)]);
    }

    [Test]
    public void StatuesMakeACityBeautifulAndPeopleWorkFaster()
    {
        var sim = World(false);
        float before = sim.Beauty(0);
        sim.Events.Clear();
        foreach (var type in new[] { BuildingType.StatueKing, BuildingType.StatueLion, BuildingType.StatueElephant, BuildingType.Pond, BuildingType.Moonstone, BuildingType.GuardStone })
            for (int i = 0; i < 2; i++) { var at = Free(sim, type); sim.SpawnBuilding(0, type, at.X, at.Y, true); }
        Run(sim, 6);
        Assert.Greater(sim.Beauty(0), before + 60);
        Assert.IsTrue(sim.Events.Exists(e => e.Kind == EventKind.Beautiful));
        for (int i = 0; i < 12; i++) { var at = Free(sim, BuildingType.StatueLion); sim.SpawnBuilding(0, BuildingType.StatueLion, at.X, at.Y, true); }
        Run(sim, 6);
        Assert.LessOrEqual(sim.Beauty(0), 100);
    }

    [Test]
    public void TheLandIsSavedAndOldGamesWakeUp()
    {
        var sim = World();
        var tree = sim.Nodes.Find(n => n.Kind == ResKind.Wood);
        tree.Growing = true; tree.Amount = 20;
        var s = sim.Save();
        var again = Simulation.Load(JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(s)), null);
        Assert.IsTrue(((ResourceNode)again.Get(tree.Id)).Growing);
        Assert.AreEqual(sim.Units.FindAll(u => u.Mother).Count, again.Units.FindAll(u => u.Mother).Count);
        Assert.AreEqual(sim.Units.FindAll(u => u.YoungTime > 0).Count, again.Units.FindAll(u => u.YoungTime > 0).Count);
        s.forest = 0;
        foreach (var u in s.units) { u.mother = false; u.young = 0; }
        Assert.IsTrue(Simulation.Load(s, null).Units.Exists(u => u.Mother));
    }

    /// <summary>The story and single battles stay as they were.</summary>
    [Test]
    public void OnlyFourKingdomsHasThem()
    {
        var sim = Simulation.NewGame(3, Difficulty.Easy);
        foreach (var type in new[] { BuildingType.Sapling, BuildingType.Road, BuildingType.Pond, BuildingType.GemPit }) Assert.IsFalse(sim.CanBuildType(0, type));
        Assert.IsFalse(sim.Units.Exists(u => u.Mother));
    }

    [Test]
    public void EverythingHasAModelAndAPicture()
    {
        for (var t = BuildingType.Sapling; t <= BuildingType.Pond; t++) { Assert.IsNotNull(Catalog.BuildingIcon(t), t.ToString()); Assert.IsNotNull(Catalog.Get.Model(Catalog.BuildingModel(t, 0))); }
        foreach (var name in new[] { "Elder", "Deer_Doe" })
        {
            Assert.IsNotNull(Puppet.Get(name));
            Assert.IsTrue(Catalog.Get.Model(name).isReadable, name + ": import it again");
        }
    }
}
