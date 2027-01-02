using System.Collections.Generic;
using Lakpura;
using Lakpura.Sim;
using NUnit.Framework;
using UnityEngine;

public class WildlifeTests
{
    /// <summary>Chapter 1's map without its steps in the way: a quiet place with a palace, for trying out animals.</summary>
    static Simulation Quiet()
    {
        var sim = Simulation.NewGame(7, Difficulty.Normal);
        sim.AIs.Clear();
        foreach (var u in sim.Units) if (u.Owner == Simulation.Wild) sim.Vanish(u);
        sim.Step();
        return sim;
    }

    static List<Unit> Mine(Simulation sim, int count) { return sim.Units.FindAll(u => u.Owner == 0 && u.Type == UnitType.Villager).GetRange(0, count); }

    static void Run(Simulation sim, float seconds, System.Func<bool> until = null)
    {
        for (float t = 0; t < seconds && (until == null || !until()); t += Defs.Tick) { sim.Step(); sim.Events.Clear(); }
    }

    static Unit Near(Simulation sim, UnitType type, float dx, float dz)
    {
        var palace = sim.Buildings.Find(b => b.Owner == 0);
        return sim.SpawnUnit(Simulation.Wild, type, palace.X + dx, palace.Z + dz);
    }

    [Test]
    public void OneVillager_BringsHomeADeerAndThenTheNext()
    {
        var sim = Quiet();
        var first = Near(sim, UnitType.Deer, 6, -4);
        Near(sim, UnitType.Deer, 7, -3);
        var hunter = Mine(sim, 1);
        float had = sim.Players[0].Stock[0];
        sim.CmdTarget(0, hunter, first);
        Assert.AreEqual(Order.Hunt, hunter[0].Order);
        Run(sim, 60, () => first.Dead);
        Assert.IsTrue(first.Dead, "the deer was caught");
        Assert.IsTrue(sim.Nodes.Exists(n => n.Carcass == UnitType.Deer), "it left meat");
        Assert.AreEqual(Order.Gather, hunter[0].Order);
        float began = sim.Time;
        Run(sim, 600, () => sim.Players[0].Stock[0] >= had + 200);
        Debug.Log("Two deer, one villager: " + (int)(sim.Time - began) + " s");
        Assert.GreaterOrEqual(sim.Players[0].Stock[0], had + 200, "both deer were eaten");
        Assert.AreEqual(0, sim.Players[0].Kills, "deer aren't enemies");
    }

    [Test]
    public void Boar_BeatsOneVillagerButNotThree()
    {
        foreach (int count in new[] { 1, 3 })
        {
            var sim = Quiet();
            var boar = Near(sim, UnitType.Boar, 12, -6); // out of the palace's reach, which would help
            var hunters = Mine(sim, count);
            sim.CmdTarget(0, hunters, boar);
            Run(sim, 60, () => boar.Dead || hunters.TrueForAll(h => h.Dead));
            Debug.Log(count + " against a boar: boar " + boar.Hp + ", hunters lost " + hunters.FindAll(h => h.Dead).Count);
            Assert.AreEqual(count == 3, boar.Dead, count + " villagers");
            if (count == 3) Assert.IsTrue(hunters.TrueForAll(h => !h.Dead), "nobody was lost");
        }
    }

    [Test]
    public void Animals_AreLeftAloneAndStayNearHome()
    {
        var sim = Quiet();
        var boar = Near(sim, UnitType.Boar, 6, -5);
        var deer = Near(sim, UnitType.Deer, 7, -3);
        var guard = sim.SpawnUnit(0, UnitType.Archer, boar.X + 2.5f, boar.Z);
        float far = 0;
        Run(sim, 120, () => { far = Mathf.Max(far, Simulation.Dist(deer.X, deer.Z, deer.PostX, deer.PostZ)); return false; });
        Assert.AreEqual(boar.MaxHp, boar.Hp, "nobody attacks a boar on sight");
        Assert.AreEqual(guard.MaxHp, guard.Hp, "and it attacks nobody");
        Assert.Less(far, 12f);
        // Soldiers only attack one when told to, and a boar gives up when they get away
        sim.CmdTarget(0, new List<Unit> { guard }, boar);
        Run(sim, 10, () => boar.Hp < boar.MaxHp);
        Assert.AreEqual(Order.Attack, boar.Order);
        guard.X = boar.PostX + 20; guard.Z = boar.PostZ;
        sim.CmdMove(0, new List<Unit> { guard }, guard.X, guard.Z, false);
        Run(sim, 40);
        Assert.Less(Simulation.Dist(boar.X, boar.Z, boar.PostX, boar.PostZ), Defs.AnimalRoam + 1f, "it went home");
    }

    [Test]
    public void Meat_IsBroughtHomeInReasonableTime()
    {
        foreach (var type in new[] { UnitType.Deer, UnitType.Boar })
        {
            var sim = Quiet();
            var animal = Near(sim, type, 10, -6);
            var army = new List<Unit>();
            for (int i = 0; i < 3; i++) army.Add(sim.SpawnUnit(0, UnitType.Archer, animal.X - 2, animal.Z + i));
            sim.CmdTarget(0, army, animal);
            Run(sim, 30, () => animal.Dead);
            var meat = sim.Nodes.Find(n => n.Carcass == type);
            Assert.IsNotNull(meat, "soldiers leave the meat for villagers");
            float start = sim.Time;
            sim.CmdTarget(0, Mine(sim, 1), meat);
            Run(sim, 200, () => meat.Dead);
            Debug.Log("One villager, " + type + ": " + (int)(sim.Time - start) + " s");
            Assert.Less(sim.Time - start, 100f, "one villager and a " + type);
        }
    }

    [Test]
    public void Hunting_SurvivesSaving()
    {
        var sim = MissionRunner.Start(Story.Mission("chapter1"), null);
        System.Action talk = () => { sim.Mission.CloseScene(); while (sim.Mission.Dialogue != null) sim.Mission.CloseDialogue(); };
        talk();
        var who = sim.Units.Find(u => u.Owner == 0 && u.Type == UnitType.Villager);
        var deer = sim.SpawnUnit(Simulation.Wild, UnitType.Deer, who.X + 3, who.Z);
        sim.CmdTarget(0, new List<Unit> { who }, deer);
        for (int i = 0; i < 20 * 60 && !deer.Dead; i++) { talk(); sim.Step(); }
        Assert.IsTrue(deer.Dead);
        var boar = sim.SpawnUnit(Simulation.Wild, UnitType.Boar, who.X + 5, who.Z + 2);
        var again = Simulation.Load(JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(sim.Save())), Story.Mission("chapter1"));
        var meat = again.Nodes.Find(n => n.Carcass == UnitType.Deer);
        Assert.IsNotNull(meat, "the meat is still there");
        Assert.IsTrue(again.Map.Walkable(meat.TileX, meat.TileY));
        Assert.AreEqual(UnitType.Deer, ((Unit)again.Get(who.Id)).Prey);
        Assert.AreEqual(boar.PostX, ((Unit)again.Get(boar.Id)).PostX);
    }

    [Test]
    public void Battles_HaveTheSameAnimalsOnBothSides()
    {
        for (int seed = 1; seed <= 8; seed++)
        {
            var sim = Simulation.NewGame(seed * 1000, Difficulty.Normal);
            int n = sim.Map.Size;
            var wild = sim.Units.FindAll(u => u.Owner == Simulation.Wild);
            Assert.AreEqual(20, wild.FindAll(u => u.Def.Temper <= 0).Count);
            foreach (var u in wild)
            {
                Assert.IsTrue(wild.Exists(o => o.Type == u.Type && Simulation.Dist(o.X, o.Z, n - u.X, n - u.Z) < 0.1f), "mirrored, seed " + seed);
                foreach (var b in sim.Buildings) if (u.Type != UnitType.Deer) Assert.Greater(Simulation.Dist(u, b), 10f, "no " + u.Type + " at a base");
            }
        }
    }

    [Test]
    public void Leopard_OnlyGoesForPeopleAlone()
    {
        foreach (bool company in new[] { true, false })
        {
            var sim = Quiet();
            var leopard = Near(sim, UnitType.Leopard, 9, -6);
            var who = Mine(sim, company ? 3 : 1);
            for (int i = 0; i < who.Count; i++) { who[i].X = leopard.X - 3; who[i].Z = leopard.Z + i * 0.6f; }
            Run(sim, 5);
            Assert.AreEqual(!company, who.Exists(u => u.Hp < u.MaxHp), company ? "three together" : "one alone");
        }
    }

    [Test]
    public void Soldiers_HelpAgainstAnimals()
    {
        var sim = Quiet();
        var leopard = Near(sim, UnitType.Leopard, 9, -6);
        var who = Mine(sim, 1)[0];
        who.X = leopard.X - 3; who.Z = leopard.Z;
        for (int i = 0; i < 2; i++) sim.SpawnUnit(0, UnitType.Spearman, who.X - 4, who.Z + i);
        Run(sim, 15);
        Assert.IsTrue(!who.Dead, "the villager was saved");
        Assert.IsTrue(leopard.Dead || leopard.Calm > 0, "the leopard was beaten or ran");
    }

    [Test]
    public void WildElephant_WarnsFirstAndCanOnlyBeDrivenOff()
    {
        var sim = Quiet();
        var elephant = Near(sim, UnitType.WildElephant, 9, -6);
        var who = Mine(sim, 1);
        // Leaving in time is safe
        who[0].X = elephant.X - 4; who[0].Z = elephant.Z;
        Run(sim, 1.5f);
        Assert.Greater(elephant.Warning, 0, "it warns");
        sim.CmdMove(0, who, elephant.X - 9, elephant.Z, false);
        Run(sim, 8);
        Assert.AreEqual(who[0].MaxHp, who[0].Hp, "it let them go");
        // Staying is not
        who[0].X = elephant.X - 4; who[0].Z = elephant.Z;
        sim.CmdMove(0, who, who[0].X, who[0].Z, false);
        Run(sim, 10, () => who[0].Hp < who[0].MaxHp);
        Assert.Less(who[0].Hp, who[0].MaxHp, "it charged");
        // Enough spears drive it away, but never kill it
        var spears = new List<Unit>();
        for (int i = 0; i < 6; i++) spears.Add(sim.SpawnUnit(0, UnitType.Spearman, elephant.X - 3, elephant.Z + i * 0.6f));
        sim.CmdTarget(0, spears, elephant);
        Run(sim, 40, () => elephant.Calm > 20);
        Assert.Greater(elephant.Calm, 20, "driven off");
        Run(sim, 20);
        Assert.IsTrue(!elephant.Dead);
        Assert.IsTrue(spears.TrueForAll(s => s.Order != Order.Attack), "and then left in peace");
    }

    [Test]
    public void AttackMove_GoesOnAfterAnElephantHasFled()
    {
        var sim = Quiet();
        var elephant = Near(sim, UnitType.WildElephant, 9, -6);
        var spears = new List<Unit>();
        for (int i = 0; i < 6; i++) spears.Add(sim.SpawnUnit(0, UnitType.Spearman, elephant.X - 3, elephant.Z + i * 0.6f));
        float x = elephant.X - 8, z = elephant.Z;
        Run(sim, 20, () => elephant.Order == Order.Attack);
        sim.CmdMove(0, spears, x, z, true);
        Run(sim, 40);
        Assert.IsFalse(elephant.Dead);
        Assert.IsTrue(spears.TrueForAll(s => s.Dead || Simulation.Dist(s.X, s.Z, x, z) < 6), "they arrive");
    }

    [Test]
    public void DangerousAnimals_GiveUpTheChase()
    {
        foreach (var type in new[] { UnitType.Leopard, UnitType.Crocodile, UnitType.WildElephant })
        {
            var sim = Quiet();
            var animal = Near(sim, type, 9, -6);
            var hero = sim.SpawnUnit(0, UnitType.Vijaya, animal.X - 2.2f, animal.Z); // tough enough to get away
            Run(sim, 8, () => animal.Order == Order.Attack);
            Assert.AreEqual(Order.Attack, animal.Order, type + " attacks");
            sim.CmdMove(0, new List<Unit> { hero }, 32, 32, false);
            Run(sim, 30);
            Assert.IsTrue(!hero.Dead, "got away from the " + type);
            Assert.Less(Simulation.Dist(animal.X, animal.Z, animal.PostX, animal.PostZ), animal.Def.Roam + 1.5f, type + " went home");
        }
    }

    [Test]
    public void HarderBattles_HaveMoreDanger()
    {
        var count = new int[3];
        for (int d = 0; d < 3; d++)
            for (int seed = 1; seed <= 6; seed++)
            {
                var sim = Simulation.NewGame(seed * 1000, (Difficulty)d);
                var wild = sim.Units.FindAll(u => u.Def.Temper > 0);
                count[d] += wild.Count;
                foreach (var u in wild) foreach (var b in sim.Buildings) Assert.Greater(Simulation.Dist(u, b), 11.5f, u.Type + " near a base");
            }
        Debug.Log("Dangerous animals in 6 maps: " + string.Join(", ", count));
        Assert.Greater(count[1], count[0]);
        Assert.Greater(count[2], count[1]);
    }

    [Test]
    public void Chapters_HaveAnimalsInSafePlaces()
    {
        var places = new Dictionary<string, float[][]>
        {
            // Where the story sends people, who mustn't be attacked while they do as they're told
            { "chapter1", new[] { new[] { 25.5f, 17.5f }, new[] { 31f, 32f }, new[] { 32.6f, 33.4f }, new[] { 30f, 30f } } },
            { "chapter2", new[] { new[] { 26f, 22f }, new[] { 18f, 37f }, new[] { 49f, 28f }, new[] { 38f, 52f }, new[] { 35f, 36f } } },
            { "chapter3", new[] { new[] { 18f, 15.5f }, new[] { 30f, 20f }, new[] { 44f, 12f }, new[] { 22f, 50f }, new[] { 50f, 24f }, new[] { 35.5f, 9f } } },
            { "chapter4", new[] { new[] { 37.5f, 38.5f }, new[] { 36f, 37f }, new[] { 30f, 10f }, new[] { 24f, 23f }, new[] { 43f, 37f } } },
            { "chapter5", new[] { new[] { 45.5f, 34.5f }, new[] { 22f, 35.5f }, new[] { 29f, 41f }, new[] { 33.5f, 8f }, new[] { 24.5f, 45.5f } } },
            { "chapter7", new[] { new[] { 39.5f, 36.5f }, new[] { 31.5f, 23.5f }, new[] { 20.5f, 33.5f }, new[] { 31.5f, 12.5f }, new[] { 14.5f, 13.6f }, new[] { 18f, 43f }, new[] { 41f, 18f }, new[] { 50f, 31f }, new[] { 48.5f, 45.6f }, new[] { 24f, 31.5f } } },
            { "chapter6_ruhuna", new[] { new[] { 16.5f, 18.5f }, new[] { 28.5f, 14.5f }, new[] { 44.5f, 14.5f }, new[] { 10f, 28f }, new[] { 20.5f, 30.5f }, new[] { 10.5f, 38.5f }, new[] { 34f, 26f }, new[] { 44.5f, 22.5f }, new[] { 36.5f, 9.5f }, new[] { 30f, 46f }, new[] { 47.5f, 28.5f }, new[] { 12.5f, 46.5f } } },
            { "chapter6_dutugemunu", new[] { new[] { 15.5f, 37.5f }, new[] { 37.5f, 15.5f }, new[] { 25f, 24.5f }, new[] { 42.5f, 43.5f } } },
            { "chapter6_elara", new[] { new[] { 36.5f, 36.5f }, new[] { 23f, 22.5f }, new[] { 18f, 18f } } },
        };
        var expected = new Dictionary<string, string> { { "chapter1", "Crocodile 1, Deer 4" }, { "chapter2", "Leopard 1" }, { "chapter3", "Boar 2, Deer 4, WildElephant 1" }, { "chapter4", "Boar 2, Deer 5, WildElephant 1" }, { "chapter5", "Boar 2, Deer 6" }, { "chapter7", "Boar 2, Deer 4, Leopard 1" }, { "chapter6_ruhuna", "Boar 3, Deer 4" }, { "chapter6_dutugemunu", "Boar 2, Deer 4" }, { "chapter6_elara", "Boar 2, Deer 4" } };
        foreach (var chapter in places)
        {
            var sim = MissionRunner.Start(Story.Mission(chapter.Key), null);
            var wild = sim.Units.FindAll(u => u.Owner == Simulation.Wild);
            var names = new SortedDictionary<string, int>();
            foreach (var u in wild)
            {
                string name = u.Type.ToString();
                names.TryGetValue(name, out int n); names[name] = n + 1;
                Assert.IsTrue(sim.Map.Walkable((int)u.X, (int)u.Z), chapter.Key + " " + name + " stands on open ground");
                if (u.Def.Temper <= 0) continue;
                float reach = u.Def.Temper + u.Def.Roam;
                foreach (var p in chapter.Value) Assert.Greater(Simulation.Dist(u.X, u.Z, p[0], p[1]), reach, chapter.Key + " " + name + " near " + p[0] + "," + p[1]);
                foreach (var b in sim.Buildings) if (b.Owner == 0) Assert.Greater(Simulation.Dist(u, b), 10f, name + " near the base");
            }
            Assert.AreEqual(expected[chapter.Key], string.Join(", ", new List<string>(names.Keys).ConvertAll(k => k + " " + names[k])));
            var croc = wild.Find(u => u.Type == UnitType.Crocodile);
            if (croc == null) continue;
            bool water = false;
            for (int y = -2; y <= 2; y++) for (int x = -2; x <= 2; x++) water |= sim.Map.Tiles[sim.Map.Index((int)croc.X + x, (int)croc.Z + y)] == Ground.Water;
            Assert.IsTrue(water, "the crocodile lives by the water");
        }
    }

    [Test]
    public void ComputerPlayer_HuntsDeer()
    {
        var sim = Simulation.NewGame(7, Difficulty.Normal);
        bool hunted = false;
        Run(sim, 240, () => hunted |= sim.Units.Exists(u => u.Owner == 1 && u.Order == Order.Hunt));
        Assert.IsTrue(hunted);
    }
}
