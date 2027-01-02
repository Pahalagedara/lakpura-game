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

    // ---------------------------------------------------------------- Siege

    static float TimeToBreak(UnitType type, int count, bool ability = false)
    {
        var gate = sim.SpawnBuilding(0, BuildingType.Gate, C, C, true);
        var army = new List<Unit>();
        for (int i = 0; i < count; i++) army.Add(sim.SpawnUnit(1, type, C + i, C - 3));
        sim.CmdTarget(1, army, gate);
        float time = 0;
        for (; time < 300 && !gate.Dead; time += Defs.Tick)
        {
            if (ability && army[0].Working) sim.CmdAbility(1, army[0]);
            sim.Step();
        }
        foreach (var u in army) u.Dead = true;
        sim.Step();
        return time;
    }

    [Test]
    public void ElephantsBreakAGateMuchFaster()
    {
        float elephants = TimeToBreak(UnitType.Elephant, 2), swords = TimeToBreak(UnitType.Swordsman, 2);
        Assert.Less(elephants, 30);
        Assert.Greater(swords, elephants * 3);
    }

    [Test]
    public void KandulaBreaksAGateAlone_AndFasterWithGateBreaker()
    {
        float with = TimeToBreak(UnitType.Kandula, 1, true), without = TimeToBreak(UnitType.Kandula, 1);
        Assert.Less(without, 40);
        Assert.Less(with, without * 0.75f);
    }

    static Building Tower(int x, int y) { return sim.SpawnBuilding(0, BuildingType.Watchtower, x, y, true); }

    static List<Unit> Archers(int n, float x, float z)
    {
        var list = new List<Unit>();
        for (int i = 0; i < n; i++) list.Add(sim.SpawnUnit(0, UnitType.Archer, x + i * 0.6f, z));
        return list;
    }

    [Test]
    public void ThreeArchersClimbATower_AndComeDownWhereTheyWentUp()
    {
        var tower = Tower(C, C);
        var archers = Archers(4, C - 1, C - 4);
        var sword = sim.SpawnUnit(0, UnitType.Swordsman, C, C - 5);
        var all = new List<Unit>(archers) { sword };
        sim.CmdTarget(0, all, tower);
        Run(8);
        Assert.AreEqual(Defs.TowerRoom, sim.OnTop(tower));
        Assert.AreEqual(0, sword.Tower);
        Assert.AreEqual(0, sim.Room(tower));
        sim.CmdComeDown(0, tower);
        Run(4);
        Assert.AreEqual(0, sim.OnTop(tower));
        foreach (var a in archers) { Assert.IsTrue(sim.Map.WalkableAt(a.X, a.Z)); Assert.Less(a.Z, C, "the side they came from"); }
    }

    [Test]
    public void ArchersOnATowerShootOverTheWall_AndAreSafeUntilItFalls()
    {
        Fort(0, C, C, 4);
        var tower = Tower(C - 3, C - 3);
        var archers = Archers(2, C - 1, C - 1);
        sim.CmdTarget(0, archers, tower);
        Run(6);
        Assert.AreEqual(2, sim.OnTop(tower));
        var foe = sim.SpawnUnit(1, UnitType.Spearman, C - 3, C - 9);
        sim.CmdMove(1, new List<Unit> { foe }, C - 3, C - 7, true);
        float hp = foe.Hp;
        Run(6);
        Assert.Less(foe.Hp, hp - 15, "more than the tower alone");
        foreach (var a in archers) Assert.AreEqual(a.MaxHp, a.Hp);
        foe.Dead = true;
        tower.Hp = 1;
        var army = new List<Unit>();
        for (int i = 0; i < 3; i++) army.Add(sim.SpawnUnit(1, UnitType.Elephant, C - 1 + i, C + 1));
        sim.CmdTarget(1, army, tower);
        for (int i = 0; i < 200 && !tower.Dead; i++) sim.Step();
        Run(0.2f);
        Assert.IsTrue(tower.Dead);
        foreach (var a in archers) Assert.AreEqual(0, a.Tower, "down on the ground again");
    }

    [Test]
    public void AnOrderBringsAnArcherDown_AndATowerCanStandInAWall()
    {
        Fort(0, C, C, 4);
        Assert.IsNull(sim.CmdBuild(0, BuildingType.Watchtower, C - 4, C - 2, new List<Unit>()));
        Assert.AreEqual(0, sim.Map.Region(1, C - 4, C - 2), "still closed");
        var tower = Tower(C, C);
        var one = Archers(1, C - 1, C - 2);
        sim.CmdTarget(0, one, tower);
        Run(5);
        Assert.AreEqual(tower.Id, one[0].Tower);
        sim.CmdMove(0, one, C + 2.5f, C + 2.5f, false);
        Run(5);
        Assert.AreEqual(0, one[0].Tower);
        Assert.AreEqual(C + 2.5f, one[0].X, 0.3f);
    }

    [Test]
    public void ArchersAreStillOnTheTowerAfterLoading()
    {
        var def = Lakpura.Story.Mission("chapter4");
        sim = MissionRunner.Start(def, null);
        Building tower = null;
        for (int y = 10; y < 50 && tower == null; y++) for (int x = 10; x < 50 && tower == null; x++) if (sim.CanPlace(BuildingType.Gate, x, y)) tower = Tower(x, y);
        var a = sim.SpawnUnit(0, UnitType.Archer, tower.X + 1.5f, tower.Z);
        sim.CmdTarget(0, new List<Unit> { a }, tower);
        Run(5);
        Assert.AreEqual(tower.Id, a.Tower);
        string json = UnityEngine.JsonUtility.ToJson(sim.Save());
        var again = Simulation.Load(UnityEngine.JsonUtility.FromJson<SaveData>(json), def);
        Assert.AreEqual(1, again.OnTop((Building)again.Get(tower.Id)));
        Assert.AreEqual(json, UnityEngine.JsonUtility.ToJson(again.Save()));
    }
}
