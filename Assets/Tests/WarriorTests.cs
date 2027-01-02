using System;
using System.Collections.Generic;
using Lakpura;
using Lakpura.Sim;
using NUnit.Framework;
using UnityEngine;

public class WarriorTests
{
    static IEnumerable<UnitType> Everyone() { for (var t = UnitType.Kavantissa; t <= UnitType.Labhiyavasabha; t++) yield return t; }

    [Test]
    public void EachHasAModelAPictureAndMovements([ValueSource(nameof(Everyone))] UnitType type)
    {
        string model = Catalog.UnitModel(type, 0);
        Assert.AreEqual("Hero_" + type, model);
        Assert.IsNotNull(Catalog.Get.Icon(model), "picture");
        var mesh = Catalog.Get.Model(model);
        Assert.AreEqual(0, mesh.bounds.min.y, 0.01f, "stands on the ground");
        var puppet = Puppet.Get(model);
        foreach (Clip clip in new[] { Clip.Stand, Clip.Walk, Clip.Run, Clip.Work }) Assert.Greater(puppet.At(clip, 0.3f).vertexCount, 0);
    }

    [Test]
    public void TheirBodiesFitTheChronicle()
    {
        // Measured to the top of the head, without what they carry
        Func<UnitType, float> neck = t => ChampionFrames.All["Hero_" + t].Neck;
        foreach (var t in Everyone())
        {
            if (t == UnitType.Velusumana) continue; // on his horse
            if (t != UnitType.Mahasona) Assert.Less(neck(t), neck(UnitType.Mahasona), t + " is smaller than the giant");
            if (t != UnitType.Gothaimbara) Assert.Greater(neck(t), neck(UnitType.Gothaimbara), t + " is taller than the dwarf");
        }
        Assert.Greater(Defs.Of(UnitType.Velusumana).Speed, Defs.Of(UnitType.Horseman).Speed);
        Assert.Greater(Defs.Of(UnitType.Suranimila).Speed, Defs.Of(UnitType.Spearman).Speed);
        Assert.Greater(Defs.Of(UnitType.Phussadeva).Range, Defs.Of(UnitType.Archer).Range);
    }

    [Test]
    public void ThereAreTen()
    {
        int n = 0;
        foreach (UnitType t in Enum.GetValues(typeof(UnitType))) if (Defs.Warrior(t)) { n++; Assert.IsTrue(Defs.Of(t).Hero); }
        Assert.AreEqual(10, n);
        Assert.AreEqual(Enum.GetValues(typeof(UnitType)).Length, Defs.Units.Length, "every kind has its numbers");
    }
}
