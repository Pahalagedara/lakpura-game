using System.Collections.Generic;
using Lakpura;
using Lakpura.Sim;
using NUnit.Framework;
using UnityEngine;

public class Chapter4Tests
{
    static Simulation Begin(int spared = 1)
    {
        var s = MissionRunner.Start(Story.Mission("chapter4"), new Dictionary<string, int> { { "abhaya_spared", spared } });
        Talk(s);
        return s;
    }

    static void Talk(Simulation sim) { sim.Mission.CloseScene(); while (sim.Mission.Dialogue != null) sim.Mission.CloseDialogue(); }

    static List<Unit> Villagers(Simulation sim) { return sim.Units.FindAll(u => !u.Dead && u.Owner == 0 && u.Type == UnitType.Villager); }

    static bool Build(Simulation sim, BuildingType type, float x, float z, int builders)
    {
        var who = Villagers(sim);
        who.Sort((a, b) => Simulation.Dist(a.X, a.Z, x, z).CompareTo(Simulation.Dist(b.X, b.Z, x, z)));
        if (who.Count > builders) who = who.GetRange(0, builders);
        for (int r = 0; r < 9; r++)
            for (int ty = (int)z - r; ty <= (int)z + r; ty++)
                for (int tx = (int)x - r; tx <= (int)x + r; tx++)
                    if (sim.CanPlace(type, tx, ty, 0)) return sim.CmdBuild(0, type, tx, ty, who) == null;
        return false;
    }

    /// <summary>A plain player: keeps everybody busy, trains villagers and builds houses and fields. 'careful' puts the fields beside the wewa.</summary>
    static void Play(Simulation sim, bool careful)
    {
        var p = sim.Players[0];
        string step = sim.Mission.Current.id;
        var hero = sim.Mission.Find("pandukabhaya");
        if (step == "cattle") { if (hero.Order == Order.Idle) sim.CmdMove(0, new List<Unit> { hero }, 37.5f, 38, false); }
        bool busy = sim.Buildings.Exists(b => b.Owner == 0 && !b.Done);
        int farms = sim.Buildings.FindAll(b => b.Owner == 0 && b.Type == BuildingType.Farm).Count;
        if (!busy)
        {
            if (step == "dig") Build(sim, BuildingType.Reservoir, 35, 36, 5);
            else if (p.PopUsed >= p.PopCap - 2 && p.PopCap < 50) Build(sim, BuildingType.House, 19, 20, 3);
            else if (step != "cattle" && farms < (step == "fields" ? 6 : 12)) Build(sim, BuildingType.Farm, careful || step == "fields" ? 35.5f : 21, careful || step == "fields" ? 36.5f : 22, 3);
            else if (farms >= 6 && !sim.Buildings.Exists(b => b.Owner == 0 && b.Type == BuildingType.Storehouse && b.X > 30)) Build(sim, BuildingType.Storehouse, 33, 33, 3);
        }
        var palace = sim.Buildings.Find(b => b.Owner == 0 && b.Type == BuildingType.Palace);
        if (palace.Queue.Count == 0 && sim.People(0) < 42 && !sim.Drought) sim.CmdTrain(0, palace, UnitType.Villager);
        int wood = Villagers(sim).FindAll(u => u.Order == Order.Gather && u.GatherKind == ResKind.Wood).Count;
        foreach (var v in Villagers(sim))
        {
            if (v.Order != Order.Idle) continue;
            var kind = wood < (sim.Drought ? 2 : 6) ? ResKind.Wood : ResKind.Food;
            if (kind == ResKind.Food)
            {
                // A free field that grows something comes first
                var farm = sim.Buildings.Find(b => b.Owner == 0 && b.Done && b.Type == BuildingType.Farm && sim.FarmBonus(b) > 0 && !Villagers(sim).Exists(o => o.TargetId == b.Id));
                v.GatherKind = ResKind.Food;
                if (farm != null) { sim.CmdTarget(0, new List<Unit> { v }, farm); continue; }
            }
            var node = sim.FindSource(v, kind, 50f);
            if (node == null) continue;
            if (kind == ResKind.Wood) wood++;
            v.GatherKind = kind;
            sim.CmdTarget(0, new List<Unit> { v }, node);
        }
    }

    [Test]
    public void CanBeWon([Values(0, 1)] int spared)
    {
        var sim = Begin(spared);
        var log = new System.Text.StringBuilder("Chapter 4, Abhaya spared " + spared + ": ");
        string step = "";
        int left = 0;
        float low = 9999;
        for (int i = 0; i < 20 * 1500 && sim.Winner < 0; i++)
        {
            Talk(sim);
            if (sim.Mission.Current.id != step) { step = sim.Mission.Current.id; log.Append(step + " at " + (int)sim.Time + " s with " + sim.People(0) + " people and " + sim.Players[0].Get(ResKind.Food) + " food; "); }
            if (i % 40 == 0) Play(sim, true);
            sim.Step();
            if (sim.Drought) low = Mathf.Min(low, sim.Players[0].Stock[0]);
            left += sim.Events.FindAll(e => e.Kind == EventKind.PersonLeft).Count;
            sim.Events.Clear();
        }
        Debug.Log(log + "lowest food in the drought " + (int)low + ", " + left + " left, end at " + (int)sim.Time + " s");
        Assert.AreEqual(0, sim.Winner, log.ToString());
        Assert.AreEqual(spared * 0.1f, sim.GatherBonus, 0.001f);
        Assert.IsFalse(sim.Drought);
        Assert.AreEqual("Abhaya Wewa", sim.Buildings.Find(b => b.Type == BuildingType.Reservoir).FullName);
        Assert.AreEqual(5f, sim.Appetite);
    }

    [Test]
    public void FieldsByTheWewa_CarryPeopleThroughTheDrought()
    {
        var food = new float[2];
        for (int careful = 0; careful < 2; careful++)
        {
            var sim = Begin(0);
            for (int i = 0; i < 20 * 1500 && sim.Winner < 0; i++)
            {
                Talk(sim);
                if (i % 40 == 0) Play(sim, careful == 1);
                if (sim.Drought) food[careful] = sim.Players[0].Stock[0];
                sim.Step();
                sim.Events.Clear();
            }
        }
        Debug.Log("Food left after the drought: fields far away " + (int)food[0] + ", by the wewa " + (int)food[1]);
        Assert.Greater(food[1], 250f);
        Assert.Less(food[0], 100f);
    }

    [Test]
    public void InADrought_OnlyFieldsByAWewaGrow()
    {
        var sim = Begin();
        var wewa = sim.SpawnBuilding(0, BuildingType.Reservoir, 35, 36, true);
        var near = sim.SpawnBuilding(0, BuildingType.Farm, 38, 34, true);
        var far = sim.SpawnBuilding(0, BuildingType.Farm, 19, 21, true);
        Assert.AreEqual(Defs.ReservoirBonus, sim.FarmBonus(near)); Assert.AreEqual(1f, sim.FarmBonus(far));
        sim.Drought = true;
        Assert.AreEqual(1f, sim.FarmBonus(near)); Assert.AreEqual(0f, sim.FarmBonus(far));
        wewa.Dead = true;
        Assert.AreEqual(0f, sim.FarmBonus(near));
    }

    [Test]
    public void PeopleEat_AndLeaveOneByOneWithoutFood()
    {
        var sim = Begin();
        foreach (var w in sim.Units.FindAll(u => u.Owner == Simulation.Wild)) w.Dead = true;
        int people = sim.People(0);
        Assert.AreEqual(9, people);
        sim.Players[0].Stock[0] = 100;
        int low = 0, left = 0;
        System.Action<float> run = s =>
        {
            for (int i = 0; i < s * 20; i++) { Talk(sim); sim.Step(); low += sim.Events.FindAll(e => e.Kind == EventKind.FoodLow).Count; left += sim.Events.FindAll(e => e.Kind == EventKind.PersonLeft).Count; sim.Events.Clear(); }
        };
        run(60);
        Assert.AreEqual(100 - people * sim.Appetite, sim.Players[0].Stock[0], 0.5f);
        Assert.AreEqual(0, low);
        run(60);
        Assert.Greater(low, 0, "a warning first");
        Assert.AreEqual(0, left);
        run(40);
        Assert.Greater(left, 0);
        Assert.AreEqual(people - left, sim.People(0));
        Assert.IsNotNull(sim.Mission.Find("pandukabhaya"), "the king stays");
        sim.Players[0].Stock[0] = 500;
        int before = left;
        run(30);
        Assert.AreEqual(before, left, "nobody leaves when there is food");
        sim.Drought = true;
        sim.Step();
        Assert.AreEqual(1, sim.Winner); Assert.AreEqual("lose.people", sim.Mission.LoseText);
    }

    [Test]
    public void DroughtAndHunger_AreSaved_AndOtherGamesHaveNone()
    {
        var sim = Begin();
        for (int i = 0; i < 30; i++) sim.SpawnUnit(0, UnitType.Villager, 20 + i % 6, 21);
        sim.Drought = true; sim.GatherBonus = 0.1f; sim.Players[0].Stock[0] = 0;
        for (int i = 0; i < 90; i++) { Talk(sim); sim.Step(); }
        string json = JsonUtility.ToJson(sim.Save());
        var again = Simulation.Load(JsonUtility.FromJson<SaveData>(json), Story.Mission("chapter4"));
        Assert.AreEqual(json, JsonUtility.ToJson(again.Save()));
        Assert.IsTrue(again.Drought); Assert.AreEqual(5f, again.Appetite); Assert.AreEqual(0.1f, again.GatherBonus);
        foreach (var other in new[] { Simulation.NewGame(7, Difficulty.Normal), MissionRunner.Start(Story.Mission("chapter3"), null) })
        {
            Assert.IsFalse(other.Drought); Assert.AreEqual(0f, other.Appetite); Assert.AreEqual(0f, other.GatherBonus);
        }
    }
}
