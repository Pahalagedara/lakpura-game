using System.Collections.Generic;
using Lakpura;
using Lakpura.Sim;
using NUnit.Framework;
using UnityEngine;

/// <summary>Four Kingdoms: trust, gifts, peace and trade with the computer kings.</summary>
public class FriendshipTests
{
    const int Ruhunu = 1, Maya = 4, Mathota = 5;

    static Simulation World(Difficulty level = Difficulty.Normal)
    {
        var sim = Simulation.NewRealm(5, level, 3); // the player rules Pihiti
        sim.AIs.Clear();
        for (int i = 0; i < 3; i++) foreach (int o in Simulation.Rulers) sim.Players[o].Stock[i] = 5000;
        return sim;
    }

    static void Run(Simulation sim, float seconds) { for (int i = 0; i < seconds * 20; i++) sim.Step(); }

    static void GiveUntil(Simulation sim, int king, ResKind kind, float trust)
    {
        for (int i = 0; i < 40 && sim.Feeling(king, 0) < trust; i++) { Assert.IsNull(sim.CmdGift(0, king, kind)); sim.Time += Defs.GiftWait + 1; }
        Assert.GreaterOrEqual(sim.Feeling(king, 0), trust);
    }

    [Test]
    public void GiftsLeadToPeace()
    {
        var sim = World();
        Assert.IsNotNull(sim.CmdAskPeace(0, Mathota), "not for nothing");
        Assert.IsTrue(sim.Hostile(0, Mathota));
        Assert.IsNull(sim.CmdGift(0, Mathota, ResKind.Gold));
        Assert.AreEqual(4900, sim.Players[0].Get(ResKind.Gold));
        Assert.AreEqual(5100, sim.Players[Mathota].Get(ResKind.Gold));
        Assert.AreEqual("Your messenger is still on the way", sim.CmdGift(0, Mathota, ResKind.Gold));
        sim.Time += 100;
        Assert.IsNotNull(sim.CmdAskPeace(0, Mathota), "one gift is not enough");
        for (int i = 0; i < 2; i++) { sim.Time += 100; Assert.IsNull(sim.CmdGift(0, Mathota, ResKind.Gold)); }
        sim.Time += 100;
        Assert.IsNull(sim.CmdAskPeace(0, Mathota), "three are");
        Assert.IsFalse(sim.Hostile(0, Mathota));
        Assert.IsTrue(sim.Hostile(0, Maya), "the others are still at war with the player");
        Assert.GreaterOrEqual(sim.BondWith(Mathota, 0), Bond.Peace);
        Assert.Less(sim.BondWith(Mathota, 0), Bond.Friend);
    }

    [Test]
    public void EachKingLikesDifferentGifts()
    {
        var sim = World();
        float gold = sim.Feeling(Mathota, 0), wood = sim.Feeling(Maya, 0);
        sim.CmdGift(0, Mathota, ResKind.Gold); sim.CmdGift(0, Maya, ResKind.Wood);
        gold = sim.Feeling(Mathota, 0) - gold; wood = sim.Feeling(Maya, 0) - wood;
        sim = World();
        float other = sim.Feeling(Mathota, 0);
        sim.CmdGift(0, Mathota, ResKind.Wood);
        Assert.Greater(gold, sim.Feeling(Mathota, 0) - other);
        Assert.Greater(wood, 4);
    }

    [Test]
    public void RuhunuRespectsAStrongArmy()
    {
        var sim = World();
        Assert.IsNotNull(sim.CmdAskPeace(0, Ruhunu));
        var p = sim.Buildings.Find(b => b.Owner == 0 && b.Type == BuildingType.Palace);
        for (int i = 0; i < 4; i++) sim.SpawnUnit(0, UnitType.Spearman, p.X + 3 + i, p.Z + 4);
        sim.Time += 100;
        Assert.IsNotNull(sim.CmdAskPeace(0, Ruhunu), "four against none, but no gifts");
        for (int i = 0; i < 2; i++) { sim.Time += 100; Assert.IsNull(sim.CmdGift(0, Ruhunu, ResKind.Gold)); }
        Assert.Less(sim.Feeling(Ruhunu, 0), Defs.PeaceFeeling);
        sim.Time += 100;
        Assert.IsNull(sim.CmdAskPeace(0, Ruhunu), "the army counts as well");
    }

    [Test]
    public void PartnersTradeAndFriendsPayBetter()
    {
        var sim = World();
        Assert.IsNotNull(sim.CmdTrade(0, Mathota, ResKind.Food, ResKind.Gold), "not at war");
        GiveUntil(sim, Mathota, ResKind.Gold, Defs.TradeFeeling);
        Assert.IsNull(sim.CmdAskPeace(0, Mathota));
        int pays = sim.TradePays(Mathota, 0), food = sim.Players[0].Get(ResKind.Food), gold = sim.Players[0].Get(ResKind.Gold);
        Assert.IsNull(sim.CmdTrade(0, Mathota, ResKind.Food, ResKind.Gold));
        Assert.AreEqual(food - 100, sim.Players[0].Get(ResKind.Food));
        Assert.AreEqual(gold + pays, sim.Players[0].Get(ResKind.Gold));
        GiveUntil(sim, Mathota, ResKind.Gold, Defs.BrotherFeeling);
        Assert.AreEqual(Bond.Brother, sim.BondWith(Mathota, 0));
        Assert.Greater(sim.TradePays(Mathota, 0), pays);
        Assert.LessOrEqual(sim.TradePays(Mathota, 0), Defs.GiftSize, "trade never makes something out of nothing");
    }

    [Test]
    public void ABrokenPromiseIsRemembered()
    {
        var sim = World();
        GiveUntil(sim, Maya, ResKind.Wood, Defs.FriendFeeling);
        sim.CmdAskPeace(0, Maya);
        float others = sim.Feeling(Mathota, 0);
        sim.CmdBreakPeace(0, Maya);
        Assert.IsTrue(sim.Hostile(0, Maya));
        Assert.Less(sim.Feeling(Maya, 0), Defs.PeaceFeeling);
        Assert.Less(sim.Feeling(Mathota, 0), others);
        sim.Time += 100;
        Assert.IsNotNull(sim.CmdAskPeace(0, Maya));
    }

    [Test]
    public void AFriendOfTheEnemyLosesTrust()
    {
        var sim = World();
        foreach (int k in new[] { Maya, Mathota }) { GiveUntil(sim, k, k == Maya ? ResKind.Wood : ResKind.Gold, Defs.PeaceFeeling); sim.Time += 100; Assert.IsNull(sim.CmdAskPeace(0, k)); }
        Run(sim, 11);
        float before = sim.Feeling(Maya, 0);
        Run(sim, 11);
        Assert.Greater(sim.Feeling(Maya, 0), before, "peace grows by itself");
        GiveUntil(sim, Mathota, ResKind.Gold, 99);
        before = sim.Feeling(Maya, 0);
        Run(sim, 11);
        Assert.Less(sim.Feeling(Maya, 0), before, "Mathota is at war with Maya");
        sim.Events.Clear();
        for (int i = 0; i < 400 && !sim.Hostile(0, Maya); i++) { GiveUntil(sim, Mathota, ResKind.Gold, 95); Run(sim, 5); }
        Assert.IsTrue(sim.Hostile(0, Maya), "in the end Maya breaks the peace");
        Assert.IsTrue(sim.Events.Exists(e => e.Kind == EventKind.PeaceBroken && e.Owner == Maya));
    }

    [Test]
    public void KillingIsRemembered()
    {
        var sim = World();
        var p = sim.Buildings.Find(b => b.Owner == Maya && b.Type == BuildingType.Palace);
        float before = sim.Feeling(Maya, 0);
        var mine = new List<Unit>();
        for (int i = 0; i < 6; i++) mine.Add(sim.SpawnUnit(0, UnitType.Swordsman, p.X + 3, p.Z + i - 3));
        sim.CmdMove(0, mine, p.X + 4, p.Z, true);
        Run(sim, 15);
        Assert.Greater(sim.Players[0].Kills, 0);
        Assert.Less(sim.Feeling(Maya, 0), before);
    }

    /// <summary>Soldiers on their way turn back when peace is made, and no war party comes any more.</summary>
    [Test]
    public void PeaceStopsAnAttack()
    {
        var sim = World();
        sim.AIs.Add(new EnemyAI(sim, Ruhunu, Difficulty.Normal));
        var home = sim.Buildings.Find(b => b.Owner == Ruhunu && b.Type == BuildingType.Palace);
        var mine = sim.Buildings.Find(b => b.Owner == 0 && b.Type == BuildingType.Palace);
        var party = new List<Unit>();
        for (int i = 0; i < 5; i++) party.Add(sim.SpawnUnit(Ruhunu, UnitType.Spearman, mine.X + 12 + i, mine.Z - 12));
        sim.CmdMove(Ruhunu, party, mine.X, mine.Z, true);
        Run(sim, 2);
        sim.SetPeace(0, Ruhunu, true);
        int lost = sim.Players[0].Losses;
        Run(sim, 90);
        Assert.AreEqual(lost, sim.Players[0].Losses);
        foreach (var u in party) Assert.Less(Simulation.Dist(u, home), 30, "home again");
    }

    static List<Unit> Army(Simulation sim, int king, int n)
    {
        var p = sim.Buildings.Find(b => b.Owner == king && b.Type == BuildingType.Palace);
        var list = new List<Unit>();
        for (int i = 0; i < n; i++) list.Add(sim.SpawnUnit(king, UnitType.Swordsman, p.X - 3 + i % 6, p.Z + 4 + i / 6));
        sim.AIs.Add(new EnemyAI(sim, king, Difficulty.Normal));
        return list;
    }

    [Test]
    public void AFriendAttacksACommonEnemy()
    {
        var sim = World();
        var army = Army(sim, Mathota, 8);
        int foe;
        Assert.AreEqual("Only friends send soldiers", sim.CmdAskHelp(0, Mathota, out foe));
        GiveUntil(sim, Mathota, ResKind.Gold, Defs.FriendFeeling);
        sim.SetPeace(0, Mathota, true);
        sim.SetPeace(Mathota, Maya, true);
        float trust = sim.Feeling(Mathota, 0);
        Assert.IsNull(sim.CmdAskHelp(0, Mathota, out foe));
        Assert.AreEqual(Ruhunu, foe, "Mathota is at peace with Maya");
        Assert.AreEqual(4, army.FindAll(u => u.Order == Order.AttackMove).Count, "half of them");
        Assert.Less(sim.Feeling(Mathota, 0), trust);
        GiveUntil(sim, Mathota, ResKind.Gold, Defs.FriendFeeling);
        Assert.AreEqual("Their soldiers need a rest first", sim.CmdAskHelp(0, Mathota, out foe));
        sim.Time += Defs.HelpWait;
        sim.SetPeace(Mathota, Ruhunu, true);
        Assert.AreEqual("They are not at war with your enemies", sim.CmdAskHelp(0, Mathota, out foe));
    }

    /// <summary>Ruhunu attacks the town. The brothers come by themselves, win, and walk home again.</summary>
    [Test]
    public void ABrotherProtectsTheTownAndGoesHome()
    {
        var sim = World();
        var army = Army(sim, Mathota, 10);
        sim.SetPeace(0, Mathota, true);
        GiveUntil(sim, Mathota, ResKind.Gold, 99);
        var town = sim.Buildings.Find(b => b.Owner == 0 && b.Type == BuildingType.Palace);
        var home = sim.Buildings.Find(b => b.Owner == Mathota && b.Type == BuildingType.Palace);
        var enemy = sim.SpawnUnit(Ruhunu, UnitType.Spearman, town.X + 5, town.Z - 5);
        enemy.Hp = enemy.MaxHp = 400;
        sim.Events.Clear();
        bool came = false;
        for (int i = 0; i < 200 && !came; i++) { Run(sim, 1); came = army.Exists(u => !u.Dead && Simulation.Dist(u, town) < 12); }
        Assert.IsTrue(sim.Events.Exists(e => e.Kind == EventKind.FriendComes && e.Owner == Mathota));
        Assert.IsTrue(came, "they reach the town");
        for (int i = 0; i < 60 && !enemy.Dead; i++) Run(sim, 1);
        Assert.IsTrue(enemy.Dead);
        Assert.Greater(sim.Players[Mathota].Kills, 0);
        for (int i = 0; i < 150 && army.Exists(u => !u.Dead && Simulation.Dist(u, town) < 30); i++) Run(sim, 1);
        Assert.IsFalse(army.Exists(u => !u.Dead && Simulation.Dist(u, town) < 30), "no guests stay behind");
    }

    [Test]
    public void TrustIsSavedAndOldSavesStillOpen()
    {
        var sim = World();
        sim.CmdGift(0, Mathota, ResKind.Gold);
        sim.AIs.Add(new EnemyAI(sim, Mathota, Difficulty.Normal));
        var s = sim.Save();
        var again = Simulation.Load(JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(s)), null);
        Assert.AreEqual(sim.Feeling(Mathota, 0), again.Feeling(Mathota, 0));
        Assert.AreEqual("Your messenger is still on the way", again.CmdGift(0, Mathota, ResKind.Gold));
        s.feeling = new float[0]; s.waits = new float[0];
        Assert.Greater(Simulation.Load(s, null).Feeling(Mathota, 0), 20, "saved before there was friendship");
    }

    [Test]
    public void EveryFlagHasAPictureForEveryOwner()
    {
        foreach (var k in Defs.Kingdoms) foreach (int o in Simulation.Rulers) Assert.IsNotNull(Catalog.Get.FlagIcon(k.Name, o), k.Name + o);
        foreach (var k in Defs.Kingdoms) Assert.IsTrue(Catalog.Get.Model("Flag_" + k.Name).isReadable, k.Name + " can wave");
    }
}
