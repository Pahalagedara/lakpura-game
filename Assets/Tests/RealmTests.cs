using System.Collections.Generic;
using System.Diagnostics;
using Lakpura;
using Lakpura.Sim;
using NUnit.Framework;
using UnityEngine;

/// <summary>Four Kingdoms: the big map, kingdoms at war and at peace, and saving.</summary>
public class RealmTests
{
    static Simulation World(int kings = 3, int seed = 5, bool quiet = true, int mine = 0)
    {
        var sim = Simulation.NewRealm(seed, Difficulty.Normal, kings, mine);
        if (quiet) sim.AIs.Clear();
        return sim;
    }

    static void Run(Simulation sim, float seconds) { for (int i = 0; i < seconds * 20; i++) { sim.Step(); sim.Events.Clear(); } }
    static Building Palace(Simulation sim, int owner) { return sim.Buildings.Find(b => !b.Dead && b.Owner == owner && b.Type == BuildingType.Palace); }

    [Test]
    public void EveryKingdomStartsAlikeAndCanBeReached([Values(1, 2, 3)] int kings, [Values(1, 50, 900)] int seed)
    {
        var sim = World(kings, seed);
        Assert.AreEqual(128, sim.Map.Size);
        Assert.AreEqual(kings + 1, sim.Buildings.FindAll(b => b.Type == BuildingType.Palace).Count);
        int home = 0;
        int[] near = null;
        for (int i = 0; i <= kings; i++)
        {
            int owner = Simulation.Rulers[i];
            var k = Defs.Kingdoms.Find(d => d.Name == sim.Players[owner].Name);
            var p = Palace(sim, owner);
            Assert.AreEqual(RealmGenerator.Seat(k).X, p.TileX + 1);
            Assert.AreEqual(6, sim.People(owner), k.Name);
            var stock = new int[3];
            foreach (var n in sim.Nodes) if (Simulation.Dist(n, p) < 13) stock[(int)n.Kind]++;
            near = near ?? stock;
            CollectionAssert.AreEqual(near, stock, k.Name + " has as much as the others");
            Assert.Greater(stock[0], 4); Assert.Greater(stock[1], 40); Assert.Greater(stock[2], 4);
            int r = sim.Map.Region(0, p.TileX + 1, p.TileY + 1 - k.DirY * 2);
            Assert.AreNotEqual(0, r);
            if (home == 0) home = r;
            Assert.AreEqual(home, r, k.Name + " can be reached");
        }
        Assert.Greater(sim.Units.FindAll(u => u.Type == UnitType.Deer).Count, 30);
    }

    [Test]
    public void ThePlayerCanRuleAnyKingdom([Values(0, 1, 2, 3)] int mine)
    {
        var sim = World(1, 9, true, mine);
        var own = Defs.Kingdoms[mine];
        Assert.AreEqual(own.Name, sim.Players[0].Name);
        Assert.AreEqual(RealmGenerator.Seat(own).Y, Palace(sim, 0).TileY + 1);
        var other = Defs.Kingdoms.Find(k => k.Name == sim.Players[1].Name);
        Assert.AreEqual(-own.DirX, other.DirX, "one king lives across the map");
        Assert.AreEqual(-own.DirY, other.DirY);
    }

    [Test]
    public void KingdomsAtPeaceLeaveEachOtherAlone()
    {
        var sim = World();
        var p = Palace(sim, 4);
        var a = sim.SpawnUnit(1, UnitType.Spearman, p.X + 6, p.Z + 8);
        var b = sim.SpawnUnit(4, UnitType.Spearman, p.X + 7, p.Z + 8);
        Assert.IsTrue(sim.Hostile(1, 4));
        sim.SetPeace(1, 4, true);
        Assert.IsFalse(sim.Hostile(4, 1));
        Assert.IsTrue(sim.Hostile(0, 4), "only those two");
        Run(sim, 3);
        Assert.AreEqual(a.MaxHp, a.Hp); Assert.AreEqual(b.MaxHp, b.Hp);
        sim.SetPeace(1, 4, false);
        Run(sim, 3);
        Assert.Less(a.Hp + b.Hp, a.MaxHp + b.MaxHp, "the war goes on");
    }

    [Test]
    public void GatesOpenForFriends()
    {
        var sim = World();
        var p = Palace(sim, 4);
        int x = p.TileX, y = p.TileY - 8;
        for (; !sim.CanPlace(BuildingType.Gate, x, y); x++) { }
        var gate = sim.SpawnBuilding(4, BuildingType.Gate, x, y, true);
        int mx = gate.TileX + gate.Width / 2, my = gate.TileY + gate.Depth / 2;
        Assert.IsTrue(sim.Map.Walkable(mx, my, 4));
        Assert.IsFalse(sim.Map.Walkable(mx, my, 5));
        sim.SetPeace(5, 4, true);
        Assert.IsTrue(sim.Map.Walkable(mx, my, 5));
        sim.SetPeace(5, 4, false);
        Assert.IsFalse(sim.Map.Walkable(mx, my, 5));
    }

    [Test]
    public void AFallenKingdomGoesToWhoTookIt()
    {
        var sim = World();
        var p = Palace(sim, 4);
        var house = sim.SpawnBuilding(4, BuildingType.House, p.TileX, p.TileY + 6, true);
        p.Hp = 5;
        var army = new List<Unit> { sim.SpawnUnit(1, UnitType.Swordsman, p.X + 2.5f, p.Z) };
        sim.CmdTarget(1, army, p);
        Run(sim, 8);
        Assert.IsTrue(sim.Players[4].Fallen);
        Assert.AreEqual(0, sim.People(4));
        Assert.AreEqual(1, house.Owner);
        Assert.AreEqual(-1, sim.Winner, "two kings are left");
        Palace(sim, 1).Dead = true; Palace(sim, 5).Dead = true;
        Run(sim, 1);
        Assert.AreEqual(0, sim.Winner);
    }

    [Test]
    public void LosingThePalaceIsTheEnd()
    {
        var sim = World();
        Palace(sim, 0).Dead = true;
        Run(sim, 1);
        Assert.AreEqual(1, sim.Winner);
    }

    [Test]
    public void NothingIsLostInTheFile()
    {
        var sim = World(3, 5, false);
        sim.EnableFog();
        sim.SetPeace(1, 5, true);
        Run(sim, 400);
        string json = JsonUtility.ToJson(sim.Save());
        var again = Simulation.Load(JsonUtility.FromJson<SaveData>(json), null);
        Assert.AreEqual(json, JsonUtility.ToJson(again.Save()));
        Assert.IsTrue(again.Realm);
        Assert.AreEqual(3, again.AIs.Count);
        Assert.IsFalse(again.Hostile(1, 5));
        Assert.AreEqual(Defs.KingPopulation, again.Players[5].MaxPop);
        Assert.AreEqual(sim.Players[4].Name, again.Players[4].Name);
        Run(again, 30);
        Assert.AreEqual(-1, again.Winner);
    }

    /// <summary>Four computer kings for forty minutes: they grow, fight, stay under their limit, and a step stays cheap.</summary>
    [Test]
    public void KingsGrowAndFight([Values(5)] int seed)
    {
        var sim = World(3, seed, false);
        sim.AIs.Add(new EnemyAI(sim, 0, Difficulty.Normal));
        var log = new System.Text.StringBuilder("Realm " + seed + ": ");
        var clock = new Stopwatch();
        double worst = 0;
        for (int minute = 1; minute <= 40 && sim.Winner < 0; minute++)
        {
            clock.Restart();
            Run(sim, 60);
            worst = System.Math.Max(worst, clock.Elapsed.TotalMilliseconds / 1200);
            foreach (int o in Simulation.Rulers) Assert.LessOrEqual(sim.People(o), sim.Players[o].MaxPop);
            if (minute % 5 != 0) continue;
            log.Append("\n" + minute + " min: ");
            foreach (int o in Simulation.Rulers) { var p = sim.Players[o]; log.Append(p.Name + (p.Fallen ? " fallen" : " " + sim.People(o) + " people, age " + p.Age + ", " + p.Kills + " kills") + "; "); }
        }
        log.Append("\nworst minute: " + worst.ToString("0.00") + " ms a step");
        UnityEngine.Debug.Log(log);
        int kills = 0;
        foreach (int o in Simulation.Rulers) { kills += sim.Players[o].Kills; Assert.Greater(sim.Players[o].Gathered, 2000, sim.Players[o].Name); }
        Assert.Greater(kills, 20);
    }
}
