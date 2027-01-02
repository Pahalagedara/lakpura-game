using System.Collections.Generic;
using Lakpura;
using Lakpura.Sim;
using NUnit.Framework;
using UnityEngine;

/// <summary>Four Kingdoms at night: ghosts, fear, sickness, and the healers.</summary>
public class NightTests
{
    const float Night = Defs.DayLength * 1.8f; // the second night, which has ghosts

    static Simulation World(float time)
    {
        var sim = Simulation.NewRealm(5, Difficulty.Easy, 3);
        sim.AIs.Clear();
        foreach (var u in sim.Units) if (u.Owner == Simulation.Wild) u.Dead = true;
        for (int i = 0; i < 3; i++) sim.Players[0].Stock[i] = 5000;
        sim.Time = time;
        sim.Step();
        return sim;
    }

    static void Run(Simulation sim, float seconds) { for (int i = 0; i < seconds * 20; i++) sim.Step(); }
    static Building Palace(Simulation sim) { return sim.Buildings.Find(b => b.Owner == 0 && b.Type == BuildingType.Palace); }
    static List<Unit> Mine(Simulation sim) { return sim.Units.FindAll(u => u.Owner == 0 && u.IsWorker); }

    static Building Put(Simulation sim, BuildingType type, int away)
    {
        var p = Palace(sim);
        for (int r = away; r < 22; r++) for (int y = -r; y <= r; y++) for (int x = -r; x <= r; x++)
            if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(y)) == r && sim.CanPlace(type, (int)p.X + x, (int)p.Z + y)) return sim.SpawnBuilding(0, type, (int)p.X + x, (int)p.Z + y, true);
        Assert.Fail("no room for " + type);
        return null;
    }

    /// <summary>Everybody cuts wood away from the palace.</summary>
    static void AllToTheForest(Simulation sim)
    {
        var p = Palace(sim);
        ResourceNode tree = null;
        foreach (var n in sim.Nodes) if (n.Kind == ResKind.Wood && Simulation.Dist(n, p) > 9 && !sim.Buildings.Exists(b => b.Type == BuildingType.YakaduraHouse && Simulation.Dist(n, b) < 10) && (tree == null || Simulation.Dist(n, p) < Simulation.Dist(tree, p))) tree = n;
        sim.CmdTarget(0, Mine(sim), tree);
    }

    [Test]
    public void DayBecomesNightAndDayAgain()
    {
        var sim = World(0);
        Assert.AreEqual(0, sim.Darkness);
        sim.Time = Defs.DayLength * 0.8f; Assert.AreEqual(1, sim.Darkness); Assert.IsTrue(sim.IsNight); Assert.AreEqual(0, sim.Day);
        sim.Time = Defs.DayLength * 1.2f; Assert.AreEqual(0, sim.Darkness); Assert.AreEqual(1, sim.Day);
        var story = Simulation.NewGame(3, Difficulty.Easy);
        story.Time = Defs.DayLength * 0.8f; Assert.AreEqual(0, story.Darkness, "only in Four Kingdoms");
    }

    [Test]
    public void GhostsFrightenButNeverHurt()
    {
        var sim = World(Night - 30);
        AllToTheForest(sim);
        float most = 0; bool came = false;
        var hp = new Dictionary<int, float>();
        foreach (var u in Mine(sim)) hp[u.Id] = u.Hp;
        foreach (var u in Mine(sim)) u.Sick = Ill.None;
        for (int i = 0; i < 70 * 20; i++)
        {
            sim.Step();
            came |= sim.Units.Exists(u => u.Type == UnitType.Ghost);
            foreach (var u in Mine(sim)) most = Mathf.Max(most, u.Fear);
        }
        Assert.IsTrue(came);
        Assert.GreaterOrEqual(most, Defs.RunsHome);
        foreach (var u in Mine(sim)) if (u.Sick == Ill.None) Assert.AreEqual(hp[u.Id], u.Hp);
        sim.Time = Defs.DayLength * 2.1f;
        sim.Step(); sim.Step();
        Assert.IsFalse(sim.Units.Exists(u => u.Type == UnitType.Ghost), "gone by day");
    }

    [Test]
    public void TheFirstNightIsQuiet()
    {
        var sim = World(Defs.DayLength * 0.65f);
        AllToTheForest(sim);
        for (int i = 0; i < 60; i++) { Run(sim, 1); Assert.IsFalse(sim.Units.Exists(u => u.Type == UnitType.Ghost)); }
    }

    [Test]
    public void TheFrightenedRunHomeAndGoBackToWork()
    {
        var sim = World(10);
        AllToTheForest(sim);
        Run(sim, 15);
        var who = Mine(sim)[0];
        Assert.AreEqual(Order.Gather, who.Order);
        who.Fear = 95;
        Run(sim, 1);
        Assert.AreEqual(Palace(sim).Id, who.CareId);
        bool home = false;
        for (int i = 0; i < 60 && who.CareId != 0; i++) { Run(sim, 1); home |= sim.SafeFromGhosts(who.X, who.Z); }
        Assert.IsTrue(home);
        Assert.Less(who.Fear, 15);
        Assert.IsTrue(who.Order == Order.Gather || who.Order == Order.Return);
        Assert.AreEqual(ResKind.Wood, who.GatherKind);
    }

    [Test]
    public void ThePlayerCanSendThemElsewhere()
    {
        var sim = World(10);
        var who = Mine(sim)[0]; var p = Palace(sim);
        who.X = p.X + 7; who.Fear = 95;
        Run(sim, 1);
        sim.CmdMove(0, new List<Unit> { who }, p.X + 9, p.Z, false);
        Run(sim, 2);
        Assert.AreEqual(0, who.CareId, "the player's word counts");
    }

    [Test]
    public void TheWedagedaraCuresTheSick()
    {
        var sim = World(10);
        var house = Put(sim, BuildingType.Wedagedara, 6);
        foreach (Ill ill in new[] { Ill.Fever, Ill.Bite })
        {
            var who = Mine(sim)[ill == Ill.Fever ? 0 : 1];
            sim.MakeSick(who, ill);
            Run(sim, 1);
            Assert.AreEqual(house.Id, who.CareId);
            for (int i = 0; i < 45 && who.Sick != Ill.None; i++) Run(sim, 1);
            Assert.AreEqual(Ill.None, who.Sick);
        }
    }

    [Test]
    public void WithoutHelpItPassesAndNobodyDies()
    {
        var sim = World(10);
        sim.Troubles = true;
        var who = Mine(sim)[0];
        sim.MakeSick(who, Ill.Bite);
        who.SickTime = 100;
        Run(sim, 90);
        Assert.AreEqual(Ill.Bite, who.Sick);
        Assert.Less(who.Hp, who.MaxHp);
        Assert.GreaterOrEqual(who.Hp, who.MaxHp * 0.29f);
        Run(sim, 12);
        Assert.AreEqual(Ill.None, who.Sick);
    }

    [Test]
    public void TheCeremonyDrivesGhostsAway()
    {
        var sim = World(Night - 30);
        var house = Put(sim, BuildingType.YakaduraHouse, 7);
        AllToTheForest(sim);
        for (int i = 0; i < 40 && !sim.Units.Exists(u => u.Type == UnitType.Ghost); i++) Run(sim, 1);
        Assert.IsTrue(sim.Units.Exists(u => u.Type == UnitType.Ghost));
        var who = Mine(sim)[0]; who.X = house.X + 2; who.Z = house.Z; who.Fear = 90;
        int food = sim.Players[0].Get(ResKind.Food);
        Assert.IsNull(sim.CmdCeremony(0, house));
        Assert.LessOrEqual(sim.Players[0].Get(ResKind.Food), food - 60);
        Assert.IsNotNull(sim.CmdCeremony(0, house), "once is enough");
        Run(sim, 2);
        Assert.IsTrue(sim.Units.Exists(u => u.Type == UnitType.Yakadura));
        Assert.AreEqual(Mine(sim).Count, sim.People(0), "the dancer needs no house");
        Run(sim, Defs.CeremonyTime + 1);
        Assert.Less(who.Fear, 10);
        for (int i = 0; i < 15; i++) { Run(sim, 1); Assert.IsFalse(sim.Units.Exists(u => u.Type == UnitType.Ghost || u.Type == UnitType.Yakadura)); }
        Assert.AreEqual("The ghosts are gone for tonight", sim.WhyNoCeremony(0, house));
        sim.Time = Defs.DayLength * 2.2f;
        Assert.AreEqual("The ceremony is held at night", sim.WhyNoCeremony(0, house));
    }

    [Test]
    public void FearAndSicknessAreSavedButGhostsAreNot()
    {
        var sim = World(Night);
        var who = Mine(sim)[0];
        who.Fear = 50; sim.MakeSick(who, Ill.Fever);
        sim.SpawnUnit(Simulation.Neutral, UnitType.Ghost, who.X, who.Z);
        var again = Simulation.Load(JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(sim.Save())), null);
        var same = (Unit)again.Get(who.Id);
        Assert.AreEqual(50, same.Fear); Assert.AreEqual(Ill.Fever, same.Sick);
        Assert.IsFalse(again.Units.Exists(u => u.Type == UnitType.Ghost));
        Assert.AreEqual(sim.Darkness, again.Darkness, 0.001f);
    }

    [Test]
    public void TheModelsAreThere()
    {
        foreach (var t in new[] { BuildingType.Wedagedara, BuildingType.YakaduraHouse }) { Assert.IsNotNull(Catalog.BuildingIcon(t)); Assert.IsNotNull(Catalog.Get.Model(Catalog.BuildingModel(t, 0))); }
        Assert.IsTrue(Catalog.Get.Model("Ghost").isReadable, "import it again");
        Assert.IsNotNull(Puppet.Get("Yakadura"));
        Assert.IsTrue(Catalog.Get.Model("Yakadura").isReadable, "import it again");
        foreach (var s in new[] { "Ceremony_Drums", "Ghost_Wail" }) Assert.IsNotNull(Catalog.Get.Sound(s));
    }
}
