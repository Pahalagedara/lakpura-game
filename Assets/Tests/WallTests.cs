using System.Collections.Generic;
using Lakpura.Sim;
using NUnit.Framework;

public class WallTests
{
    static Simulation sim;

    [SetUp]
    public void Start()
    {
        sim = Simulation.NewGame(7, Difficulty.Normal);
        sim.AIs.Clear();
        // An open field with nothing on it but the palaces, so that distances are known
        foreach (var n in sim.Nodes) n.Dead = true;
        foreach (var u in sim.Units) u.Dead = true;
        foreach (var b in sim.Buildings) if (b.Type != BuildingType.Palace) b.Dead = true;
        sim.Step();
        for (int i = 0; i < sim.Map.Tiles.Length; i++) if (sim.Map.Tiles[i] == Ground.Water) { sim.Map.Tiles[i] = Ground.Grass; sim.Map.Blocked[i] = false; }
        foreach (var p in sim.Players) { p.Age = 1; for (int k = 0; k < 3; k++) p.Stock[k] = 1000; }
        sim.Step();
    }

    static void Run(float seconds) { for (float t = 0; t < seconds; t += Defs.Tick) sim.Step(); }

    /// <summary>A square of walls around a point, with a gate in the middle of the south side.</summary>
    static Building Fort(int owner, int cx, int cy, int r, bool gate = true)
    {
        for (int i = -r; i <= r; i++)
            for (int j = -r; j <= r; j++)
                if (System.Math.Max(System.Math.Abs(i), System.Math.Abs(j)) == r && !(gate && j == -r && System.Math.Abs(i) <= 1))
                    sim.SpawnBuilding(owner, BuildingType.Wall, cx + i, cy + j, true);
        return gate ? sim.SpawnBuilding(owner, BuildingType.Gate, cx - 1, cy - r, true) : null;
    }

    static int C { get { return sim.Map.Size / 2; } }

    static bool Inside(Unit u, int r) { return System.Math.Abs(u.X - C - 0.5f) < r && System.Math.Abs(u.Z - C - 0.5f) < r; }

    [Test]
    public void AGateOpensForItsOwnPeople_NotForEnemiesOrAnimals()
    {
        Fort(0, C, C, 4);
        var mine = sim.SpawnUnit(0, UnitType.Villager, C + 0.5f, C - 8);
        var neutral = sim.SpawnUnit(Simulation.Neutral, UnitType.Villager, C + 2.5f, C - 8);
        var theirs = sim.SpawnUnit(1, UnitType.Villager, C - 2.5f, C - 8);
        foreach (var u in new[] { mine, neutral, theirs }) sim.CmdMove(u.Owner, new List<Unit> { u }, C + 0.5f, C + 0.5f, false);
        Run(20);
        Assert.IsTrue(Inside(mine, 4), "mine");
        Assert.IsTrue(Inside(neutral, 4), "neutral");
        Assert.IsFalse(Inside(theirs, 4), "theirs");
        Assert.AreNotEqual(0, sim.Map.Region(0, C, C - 4));
        Assert.AreEqual(0, sim.Map.Region(1, C, C - 4));
        Assert.AreEqual(0, sim.Map.Region(Simulation.Wild, C, C - 4));
    }

    [Test]
    public void AGateIsShutUntilItIsFinished([Values(true, false)] bool turned)
    {
        var who = new List<Unit> { sim.SpawnUnit(0, UnitType.Villager, C + 0.5f, C - 4) };
        Assert.IsNull(sim.CmdBuild(0, BuildingType.Gate, C, C, who, turned));
        var gate = sim.Buildings[sim.Buildings.Count - 1];
        int mx = turned ? C : C + 1, my = turned ? C + 1 : C;
        Assert.AreEqual(turned ? 1 : 3, gate.Width); Assert.AreEqual(turned ? 3 : 1, gate.Depth);
        Assert.IsFalse(sim.Map.Walkable(mx, my, 0));
        Run(30);
        Assert.IsTrue(gate.Done);
        Assert.IsTrue(sim.Map.Walkable(mx, my, 0), "the middle is open");
        Assert.IsFalse(sim.Map.Walkable(C, C, 0), "the posts are not");
        Assert.IsFalse(sim.Map.Walkable(mx, my, 1));
        Assert.IsNull(sim.CmdTakeDown(0, gate));
        sim.Step();
        Assert.IsTrue(sim.Map.Walkable(mx, my, 1), "gone");
        Assert.IsTrue(sim.CanPlace(BuildingType.Gate, C, C, 0, turned));
    }

    [Test]
    public void AWallIsPaidByThePiece_AndBuiltToTheEnd()
    {
        var line = new List<Tile>();
        sim.WallLine(0, C, C, C + 6, C + 3, line);
        Assert.AreEqual(10, line.Count);
        var who = new List<Unit> { sim.SpawnUnit(0, UnitType.Villager, C, C - 3), sim.SpawnUnit(0, UnitType.Villager, C + 1, C - 3) };
        float wood = sim.Players[0].Get(ResKind.Wood);
        Assert.IsNull(sim.CmdBuildWall(0, line, who));
        Assert.AreEqual(wood - 100, sim.Players[0].Get(ResKind.Wood), 0.01f);
        Run(60);
        Assert.AreEqual(10, sim.Buildings.FindAll(b => b.Type == BuildingType.Wall && b.Done).Count);
        Assert.IsNotNull(sim.CmdBuildWall(0, line, who), "nothing left to build there");

        sim.WallLine(0, C, C - 10, C + 50, C - 10, line);
        Assert.LessOrEqual(line.Count, Defs.WallLimit);
        sim.Players[0].Stock[1] = 15;
        int before = sim.Buildings.Count;
        Assert.AreEqual("Not enough resources", sim.CmdBuildWall(0, line, who));
        Assert.AreEqual(before, sim.Buildings.Count, "all of it or none");
        Assert.AreEqual(15, sim.Players[0].Stock[1]);
    }

    [Test]
    public void AGateTakesThePlaceOfOnesOwnWalls()
    {
        Fort(0, C, C, 4, false);
        Fort(1, C, C + 14, 4, false);
        Assert.IsTrue(sim.CanPlace(BuildingType.Gate, C - 1, C - 4, 0));
        Assert.IsFalse(sim.CanPlace(BuildingType.Gate, C - 1, C + 10, 0), "not the enemy's");
        Assert.IsFalse(sim.CanPlace(BuildingType.House, C - 1, C - 4, 0));
        int walls = sim.Buildings.FindAll(b => b.Type == BuildingType.Wall).Count;
        float wood = sim.Players[0].Get(ResKind.Wood);
        Assert.IsNull(sim.CmdBuild(0, BuildingType.Gate, C - 1, C - 4, new List<Unit>()));
        sim.Step();
        Assert.AreEqual(walls - 3, sim.Buildings.FindAll(b => b.Type == BuildingType.Wall).Count);
        Assert.AreEqual(wood - 60 + 21, sim.Players[0].Get(ResKind.Wood), 0.01f, "the gate, less 70% of three walls");
        Assert.IsFalse(sim.Map.Walkable(C, C - 4, 1), "still closed");
    }

    [Test]
    public void SoldiersSentIntoAClosedFortBreakTheirWayIn([Values(true, false)] bool gate)
    {
        Fort(0, C, C, 4, gate);
        var house = sim.SpawnBuilding(0, BuildingType.House, C, C, true);
        var army = new List<Unit>();
        for (int i = 0; i < 6; i++) army.Add(sim.SpawnUnit(1, UnitType.Swordsman, C - 3 + i, C - 9));
        sim.CmdMove(1, army, C + 0.5f, C - 0.5f, true);
        int walls = sim.Buildings.FindAll(b => b.Type == BuildingType.Wall).Count;
        Run(150);
        Assert.IsTrue(house.Dead, "they got to the house");
        int broken = walls - sim.Buildings.FindAll(b => b.Type == BuildingType.Wall).Count;
        if (gate) { Assert.AreEqual(0, broken, "the gate is the way in"); Assert.IsFalse(sim.Buildings.Exists(b => b.Type == BuildingType.Gate)); }
        else Assert.That(broken, Is.InRange(1, 4));
    }

    [Test]
    public void IdleSoldiersDontChaseSomeoneBehindAWall()
    {
        Fort(0, C, C, 3, false); // a gate would be something to attack
        var safe = sim.SpawnUnit(0, UnitType.Villager, C + 0.5f, C + 0.5f);
        var guard = sim.SpawnUnit(1, UnitType.Spearman, C + 5.5f, C + 0.5f);
        Run(10);
        Assert.AreEqual(C + 5.5f, guard.X, 0.3f);
        Assert.AreEqual(safe.MaxHp, safe.Hp);
    }

    [Test]
    public void TheEnemyStillAttacksATownBehindWalls()
    {
        sim = Simulation.NewGame(7, Difficulty.Hard);
        var palace = sim.Buildings.Find(b => b.Owner == 0 && b.Type == BuildingType.Palace);
        int px = palace.TileX + 1, py = palace.TileY + 1;
        for (int i = -8; i <= 8; i++)
            for (int j = -8; j <= 8; j++)
                if (System.Math.Max(System.Math.Abs(i), System.Math.Abs(j)) == 8 && sim.CanPlace(BuildingType.Wall, px + i, py + j)) sim.SpawnBuilding(0, BuildingType.Wall, px + i, py + j, true);
        for (int i = 0; i < 20 * 60 * 30 && sim.Winner < 0; i++) { sim.Step(); sim.Events.Clear(); }
        Assert.AreEqual(1, sim.Winner, "walls alone don't win the game");
    }

    [Test]
    public void GatesAreOpenOrShutAfterLoading()
    {
        var def = Lakpura.Story.Mission("chapter4");
        sim = MissionRunner.Start(def, null);
        int x = 0, y = 0;
        Building Put(bool done, bool turned)
        {
            for (y = 4; y < 60; y++) for (x = 4; x < 60; x++) if (sim.CanPlace(BuildingType.Gate, x, y, -1, turned)) return sim.SpawnBuilding(0, BuildingType.Gate, x, y, done, turned);
            throw new System.InvalidOperationException("No room");
        }
        var open = Put(true, true);
        var shut = Put(false, false);
        var again = Simulation.Load(UnityEngine.JsonUtility.FromJson<SaveData>(UnityEngine.JsonUtility.ToJson(sim.Save())), def);
        Assert.IsTrue(((Building)again.Get(open.Id)).Turned);
        Assert.IsTrue(again.Map.Walkable(open.TileX, open.TileY + 1, 0));
        Assert.IsFalse(again.Map.Walkable(open.TileX, open.TileY + 1, 1));
        Assert.IsFalse(again.Map.Walkable(shut.TileX + 1, shut.TileY, 0), "not finished yet");
    }

    [Test]
    public void EarlierChaptersHaveNoWallsToBuild()
    {
        sim.Allowed = new HashSet<BuildingType> { BuildingType.House };
        Assert.IsFalse(sim.CanBuildType(0, BuildingType.Wall));
        Assert.IsFalse(sim.CanBuildType(0, BuildingType.Gate));
        sim.Players[1].Age = 0;
        Assert.AreEqual("Needs the Kingdom Age", sim.CmdBuild(1, BuildingType.Gate, C, C, new List<Unit>()));
    }
}
