using Lakpura;
using NUnit.Framework;
using UnityEngine;

public class PuppetTests
{
    [Test]
    public void EveryPose_StaysWholeAndOnTheGround([Values("Villager_Blue", "Villager_Red", "Spearman_Blue", "Spearman_Red", "Swordsman_Blue", "Swordsman_Red",
        "Archer_Blue", "Archer_Red", "Horseman_Blue", "Horseman_Red", "WarElephant_Blue", "WarElephant_Red", "YakkhaWarrior", "Hero_Vijaya", "Hero_Kuveni", "Hero_Pandukabhaya", "Hero_Tissa", "Monk", "SaplingBearers", "Deer", "Boar", "Leopard", "Crocodile", "WildElephant")] string model)
    {
        var puppet = Puppet.Get(model);
        var still = Catalog.Get.Model(model).bounds;
        foreach (Clip clip in System.Enum.GetValues(typeof(Clip)))
            for (int f = 0, n = Puppet.Frames(clip, puppet.Rig); f < n; f++)
            {
                var b = puppet.At(clip, (f + 0.5f) / n).bounds;
                string at = model + " " + clip + " " + f + " " + b.min + b.max;
                Assert.That(b.min.y, Is.InRange(-0.08f, 0.12f), at);
                Assert.That(b.max.y, Is.InRange(still.max.y * 0.45f, still.max.y + 0.4f), at); // a grazing deer is much lower
                Assert.That(b.max.z, Is.LessThan(still.max.z + 1.05f), at);
                Assert.That(Mathf.Max(b.max.x, -b.min.x), Is.LessThan(still.extents.x + 0.5f), at);
            }
        Assert.AreSame(puppet.At(Clip.Walk, 0.3f), puppet.At(Clip.Walk, 1.3f), "poses are shared");
    }

    [Test]
    public void EveryUnit_HasMovements()
    {
        foreach (Lakpura.Sim.UnitType type in System.Enum.GetValues(typeof(Lakpura.Sim.UnitType)))
            for (int owner = 0; owner < 2; owner++) Assert.IsNotNull(Puppet.Get(Catalog.UnitModel(type, owner)), type.ToString());
    }

    [Test]
    public void Villager_LiftsTheToolAndStrikes()
    {
        var puppet = Puppet.Get("Villager_Blue");
        float top = puppet.At(Clip.Work, 0.55f).bounds.max.y, stand = puppet.At(Clip.Stand, 0).bounds.max.y, after = puppet.Rig.Strike + 0.1f;
        Assert.Greater(top, stand + 0.04f, "the tool goes over the head");
        Assert.Less(puppet.At(Clip.Work, after).bounds.max.y, stand + 0.01f, "and comes down");
        Assert.Greater(puppet.At(Clip.Work, after).bounds.max.z, 0.3f, "in front");
    }

    [Test]
    public void Blows_ReachFarthestWhenTheyLand([Values("Spearman_Blue", "YakkhaWarrior", "Hero_Vijaya", "Hero_Kuveni", "Hero_Pandukabhaya", "Hero_Tissa", "Horseman_Blue", "WarElephant_Blue", "Boar", "Leopard", "Crocodile", "WildElephant")] string model)
    {
        var puppet = Puppet.Get(model);
        float landed = puppet.At(Clip.Work, puppet.Rig.Strike + 0.01f).bounds.max.z, drawn = puppet.At(Clip.Work, 0.46f).bounds.max.z;
        Assert.Greater(landed, drawn + 0.1f);
    }

    [Test]
    public void Archer_LetsTheArrowGoWhenItLands()
    {
        var puppet = Puppet.Get("Archer_Blue");
        int still = puppet.At(Clip.Stand, 0).vertexCount;
        Assert.Greater(puppet.At(Clip.Work, 0.5f).vertexCount, still, "an arrow on the string");
        Assert.AreEqual(still, puppet.At(Clip.Work, puppet.Rig.Strike + 0.03f).vertexCount, "and gone");
    }
}
