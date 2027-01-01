using Lakpura;
using NUnit.Framework;
using UnityEngine;

public class PuppetTests
{
    [Test]
    public void Villager_StaysWholeAndOnTheGroundInEveryPose([Values("Villager_Blue", "Villager_Red")] string model)
    {
        var puppet = Puppet.Get(model);
        foreach (Clip clip in System.Enum.GetValues(typeof(Clip)))
            for (int f = 0; f < Puppet.Frames; f++)
            {
                var b = puppet.At(clip, (f + 0.5f) / Puppet.Frames).bounds;
                string at = model + " " + clip + " " + f + " " + b.min + b.max;
                Assert.That(b.min.y, Is.InRange(-0.06f, 0.12f), at);
                Assert.That(b.max.y, Is.InRange(0.85f, 1.35f), at);
                Assert.That(Mathf.Max(b.extents.x, b.extents.z), Is.LessThan(0.5f), at);
            }
        Assert.AreSame(puppet.At(Clip.Walk, 0.3f), puppet.At(Clip.Walk, 1.3f), "poses are shared");
    }

    [Test]
    public void Villager_LiftsTheToolAndStrikes()
    {
        var puppet = Puppet.Get("Villager_Blue");
        float top = puppet.At(Clip.Work, 0.55f).bounds.max.y, stand = puppet.At(Clip.Stand, 0).bounds.max.y;
        Assert.Greater(top, stand + 0.04f, "the tool goes over the head");
        Assert.Less(puppet.At(Clip.Work, Puppet.Strike + 0.1f).bounds.max.y, stand + 0.01f, "and comes down");
        Assert.Greater(puppet.At(Clip.Work, Puppet.Strike + 0.1f).bounds.max.z, 0.3f, "in front");
    }
}
