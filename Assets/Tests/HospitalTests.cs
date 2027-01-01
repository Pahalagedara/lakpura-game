using System.Collections.Generic;
using Lakpura;
using Lakpura.Sim;
using NUnit.Framework;

public class HospitalTests
{
    static Simulation sim;
    static Building hospital;

    [SetUp]
    public void Start()
    {
        sim = Simulation.NewGame(7, Difficulty.Normal);
        sim.AIs.Clear();
        hospital = Put(0);
    }

    static Building Put(int owner)
    {
        for (int y = 20; y < 60; y++)
            for (int x = 20; x < 60; x++)
                if (sim.CanPlace(BuildingType.Hospital, x, y)) { var b = sim.SpawnBuilding(owner, BuildingType.Hospital, x, y, true); sim.Step(); return b; }
        throw new System.InvalidOperationException("No room");
    }

    static Unit Hurt(UnitType type, float away = 2.5f, int owner = 0)
    {
        var u = sim.SpawnUnit(owner, type, hospital.X, hospital.Z - away);
        u.Hp = 1;
        return u;
    }

    static void Run(float seconds) { for (int i = 0; i < seconds * 20; i++) sim.Step(); }

    [Test]
    public void VillagersAndSoldiers_AreHealedInTwentySeconds([Values(UnitType.Villager, UnitType.Spearman, UnitType.Elephant)] UnitType type)
    {
        var u = Hurt(type);
        Run(10);
        Assert.AreEqual(u.MaxHp * 0.5f, u.Hp, u.MaxHp * 0.06f);
        Assert.IsTrue(u.Healing);
        Assert.AreEqual(1, sim.Patients(hospital));
        Run(11);
        Assert.AreEqual(u.MaxHp, u.Hp);
        sim.Step();
        Assert.IsFalse(u.Healing);
    }

    [Test]
    public void NoCare_FarAway_ForOthers_OrWhileItIsBuilt()
    {
        var far = Hurt(UnitType.Villager, 9f);
        var neutral = Hurt(UnitType.Spearman, 3f, Simulation.Neutral);
        Run(5);
        Assert.AreEqual(1, far.Hp); Assert.AreEqual(1, neutral.Hp);
        hospital.Progress = 0.5f;
        var near = Hurt(UnitType.Villager);
        Run(5);
        Assert.AreEqual(1, near.Hp);
    }

    [Test]
    public void NoCare_DuringAFight()
    {
        var mine = Hurt(UnitType.Spearman);
        mine.Hp = mine.MaxHp = 5000;
        var foe = sim.SpawnUnit(1, UnitType.Spearman, mine.X + 1, mine.Z);
        foe.Hp = foe.MaxHp = 5000;
        float last = mine.Hp;
        for (int i = 0; i < 200; i++) { sim.Step(); Assert.LessOrEqual(mine.Hp, last); last = mine.Hp; }
        Assert.Less(mine.Hp, 5000);
        foe.Dead = true;
        Run(5);
        Assert.Greater(mine.Hp, last, "care begins after the fight");
    }

    [Test]
    public void TwoHospitals_AreNoFaster()
    {
        var u = Hurt(UnitType.Elephant);
        var second = sim.SpawnBuilding(0, BuildingType.Hospital, hospital.TileX, hospital.TileY, true); // same place, only for the rule
        Run(5);
        Assert.AreEqual(1 + u.MaxHp * 0.25f, u.Hp, u.MaxHp * 0.02f);
        Assert.IsFalse(second.Dead);
    }

    [Test]
    public void HurtPeople_CanBeSentThere()
    {
        var group = new List<Unit>();
        for (int i = 0; i < 6; i++) { var u = sim.SpawnUnit(0, i < 2 ? UnitType.Villager : UnitType.Archer, 14 + i * 0.5f, 14); u.Hp = 3; group.Add(u); }
        sim.CmdTarget(0, group, hospital);
        Run(70);
        foreach (var u in group) Assert.AreEqual(u.MaxHp, u.Hp, u.Type + " at " + u.X + "," + u.Z);
    }

    static void Learn()
    {
        sim.Players[0].Refund(new Cost(1000, 1000, 1000));
        Assert.IsNull(sim.CmdMedicine(0, hospital));
        Run(Defs.MedicineTime + 0.2f);
        Assert.IsTrue(sim.Players[0].Medicine);
    }

    [Test]
    public void StrongMedicine_RaisesFullHealth_OfEveryoneNowAndLater()
    {
        var v = Hurt(UnitType.Villager, 12f); v.Hp = 15;
        var e = Hurt(UnitType.Elephant, 12f); e.Hp = e.MaxHp;
        var foe = sim.Units.Find(u => u.Owner == 1); float foeHp = foe.MaxHp;
        Learn();
        Assert.AreEqual(35, v.MaxHp); Assert.AreEqual(17.5f, v.Hp, 0.01f, "still half hurt");
        Assert.AreEqual(219, e.MaxHp); Assert.AreEqual(219, e.Hp, 0.01f);
        Assert.AreEqual(69, sim.SpawnUnit(0, UnitType.Spearman, 20, 20).MaxHp, "trained later");
        Assert.AreEqual(foeHp, foe.MaxHp);
        Assert.AreEqual(Defs.Of(BuildingType.Hospital).Hp, hospital.MaxHp, "buildings don't take medicine");
        var guest = sim.SpawnUnit(Simulation.Neutral, UnitType.Spearman, 21, 21);
        sim.Join(guest, 0);
        Assert.AreEqual(69, guest.MaxHp, "people who join");
        sim.Join(guest, 0);
        Assert.AreEqual(69, guest.MaxHp, "only once");
        Assert.IsNotNull(sim.CmdMedicine(0, hospital));
    }

    [Test]
    public void StrongMedicine_IsPaidOnce_AndNeedsAHospital()
    {
        System.Array.Clear(sim.Players[0].Stock, 0, 3);
        Assert.IsNotNull(sim.CmdMedicine(0, hospital), "no money");
        sim.Players[0].Refund(new Cost(450, 0, 250));
        Assert.IsNotNull(sim.CmdMedicine(0, sim.Buildings.Find(b => b.Type == BuildingType.Palace && b.Owner == 0)));
        Assert.IsNotNull(sim.CmdMedicine(1, hospital));
        Assert.IsNull(sim.CmdMedicine(0, hospital));
        Assert.AreEqual(250, sim.Players[0].Get(ResKind.Food)); Assert.AreEqual(150, sim.Players[0].Get(ResKind.Gold));
        Assert.IsNotNull(sim.CmdMedicine(0, hospital), "already started");
        Assert.IsNotNull(sim.CmdTakeDown(0, hospital), "not while it is being made");
        Assert.AreEqual(250, sim.Players[0].Get(ResKind.Food));
    }

    [Test]
    public void StrongMedicine_IsSaved([Values(10f, 31f)] float after)
    {
        sim = MissionRunner.Start(Story.Mission("chapter2"), null);
        while (sim.Mission.Waiting) { sim.Mission.CloseScene(); sim.Mission.CloseDialogue(); }
        hospital = Put(0);
        sim.Players[0].Refund(Defs.MedicineCost);
        Assert.IsNull(sim.CmdMedicine(0, hospital));
        Run(after);
        string json = UnityEngine.JsonUtility.ToJson(sim.Save());
        var again = Simulation.Load(UnityEngine.JsonUtility.FromJson<SaveData>(json), Story.Mission("chapter2"));
        Assert.AreEqual(json, UnityEngine.JsonUtility.ToJson(again.Save()));
        Assert.AreEqual(after > Defs.MedicineTime, again.Players[0].Medicine);
        sim = again;
        Run(25);
        Assert.AreEqual(299, sim.Mission.Find("vijaya").MaxHp, "260 and 15% more, only once");
    }

    [Test]
    public void CanBeBuilt_InBattlesAndChapters2And3()
    {
        Assert.IsTrue(sim.CanBuildType(0, BuildingType.Hospital));
        foreach (string id in new[] { "chapter2", "chapter3" })
            Assert.IsTrue(MissionRunner.Start(Story.Mission(id), null).CanBuildType(0, BuildingType.Hospital), id);
        for (int owner = 0; owner < 2; owner++) Assert.IsTrue(System.Array.Exists(Catalog.Get.prefabs, p => p.name == Catalog.BuildingModel(BuildingType.Hospital, owner)));
        Assert.IsNotNull(Catalog.BuildingIcon(BuildingType.Hospital));
    }
}
