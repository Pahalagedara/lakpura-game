using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Lakpura;
using Lakpura.Sim;
using NUnit.Framework;
using UnityEngine;

public class SinhalaTests
{
    [System.Serializable] class Entry { public string key = "", en = "", si = ""; }
    [System.Serializable] class Table { public Entry[] entries = new Entry[0]; }

    static IEnumerable<Entry> All(string file) { return JsonUtility.FromJson<Table>(Resources.Load<TextAsset>("Text/" + file).text).entries; }

    string before;
    [SetUp] public void UseSinhala() { before = Texts.Language; Texts.Language = "si"; }
    [TearDown] public void Back() { Texts.Language = before; }

    [Test]
    public void EveryTextIsInSinhala()
    {
        foreach (var e in All("story").Concat(All("ui")))
        {
            string name = e.key + " " + e.en;
            Assert.IsNotEmpty(e.si, name);
            foreach (char c in e.si) Assert.IsTrue(c < 127 || c == '\u200D' || (c >= '\u0D80' && c <= '\u0DFF'), name + " has the letter " + (int)c);
            Assert.AreEqual(Holes(e.en), Holes(e.si), name);
        }
    }

    static string Holes(string s) { return string.Join(" ", Regex.Matches(s, @"\{\d\}").Cast<Match>().Select(m => m.Value).OrderBy(x => x)); }

    [Test]
    public void EveryNameAndHintIsInSinhala()
    {
        var all = new List<string>();
        foreach (var u in Defs.Units) { all.AddRange(new[] { u.Name, u.Plural, u.Hint, u.Ability, u.AbilityHelp }); }
        foreach (var b in Defs.Buildings) { all.Add(b.Name); all.Add(b.Help); }
        foreach (var a in Defs.Ages) { all.Add(a.Name); all.Add(a.News); }
        all.AddRange(Defs.WewaNames);
        foreach (string id in Story.Missions()) all.AddRange(Story.Mission(id).wewas);
        foreach (string s in all) if (!string.IsNullOrEmpty(s)) Assert.IsTrue(Texts.HasUi(s), s);
    }

    /// <summary>Reads the code of the screens: a new English text must also go into ui.json.</summary>
    [Test]
    public void NoScreenTextIsForgotten()
    {
        string table = string.Join("\n", All("ui").Select(e => e.en.ToLower()));
        var missing = new List<string>();
        foreach (string file in new[] { "Game/Hud", "Game/GameRoot", "Game/StoryUi", "Game/StoryMap", "Game/CutsceneUi", "Game/KingdomsUi", "Sim/Friendship", "Sim/Simulation", "Sim/Night", "Sim/Duel" })
            foreach (string line in File.ReadAllLines("Assets/Scripts/" + file + ".cs"))
            {
                if (file.StartsWith("Sim") && !line.Contains("return \"")) continue;
                string code = Regex.Replace(line, @"(Group|Box|Disc|Plain|GameObject|Did|Load<\w+>)\([^""]*""[^""]*""|^\s*///.*|//.*$", "");
                foreach (Match m in Regex.Matches(code, "\"((?:[^\"\\\\]|\\\\.)*)\""))
                    foreach (string part in m.Groups[1].Value.Replace("\\n", "\n").Split('\n'))
                        if (Regex.IsMatch(part, "[A-Za-z]{3}") && !part.Contains("<") && !table.Contains(part.Trim().ToLower())) missing.Add(file + ": " + part);
            }
        missing.RemoveAll(s => s.EndsWith(": English") || s.EndsWith(": progress.") || s.EndsWith(": .place") || s.EndsWith(": .today") || s.EndsWith(": .history") || s.EndsWith(": Story/") || s.EndsWith(": _RtsTint") || s.EndsWith(" page") || s.EndsWith(" name"));
        Assert.IsEmpty(missing, string.Join("\n", missing));
    }

    [TestCase("Needs the Kingdom Age")]
    [TestCase("Build a barracks first")]
    [TestCase("A leopard is attacking!")]
    [TestCase("The enemy has reached the Golden Age")]
    [TestCase("They've stopped. Drive the wild elephant away first")]
    [TestCase("Take down Abhaya Wewa? You get back 56 wood, 14 gold")]
    [TestCase("House taken down. You get back 28 wood")]
    [TestCase("3 spearmen, 1 war elephant")]
    [TestCase("12 units")]
    [TestCase("You gave 100 food and got 70 gold")]
    [TestCase("Ruhunu agrees to peace")]
    [TestCase("Ruhunu sends soldiers against Maya")]
    [TestCase("Mathota sends soldiers to protect you")]
    [TestCase("Mathota breaks the peace with you")]
    [TestCase("House (Maya)")]
    [TestCase("70 s")]
    [TestCase("Enemy Palace")]
    [TestCase("Health 120/260   Attack 14\nLion's Call: Nearby soldiers hit 25% harder for 10 seconds")]
    [TestCase("Health 30/30   Attack 3\nCarrying 7 food")]
    [TestCase("Health 700/700\nTraining Spearman (+2 waiting)")]
    [TestCase("Health 450/450\nArchers on top: 0 of 3. Choose archers, then tap the tower")]
    [TestCase("Health 9/1400\nAdvancing to the Kingdom Age")]
    [TestCase("You can have 5 monks")]
    [TestCase("Spotted Deer. Select villagers first, then tap it to hunt")]
    [TestCase("Kingdom Age! Elephant stables and watchtowers unlocked")]
    [TestCase("Gate Breaker!")]
    [TestCase("King Tissa has fallen, and will return at the palace in 45 seconds")]
    [TestCase("12:05   |   3 defeated   |   2 lost\n900 resources gathered")]
    [TestCase("100F 50W 20G")]
    [TestCase("Chapter 6.2: රජවරු")]
    [TestCase("Finish chapter 3 first")]
    [TestCase("Finish chapter 6.1 first")]
    public void PutTogetherMessages(string english)
    {
        string s = Texts.Ui(english);
        Debug.Log(s);
        Assert.IsFalse(Regex.IsMatch(s, @"[A-Za-z]|\{"), s);
        foreach (Match n in Regex.Matches(english, @"\d+")) StringAssert.Contains(n.Value, s);
    }

    /// <summary>A text set straight on a label isn't translated by itself.</summary>
    [Test]
    public void NoLabelIsSetInEnglish()
    {
        foreach (string file in new[] { "Hud", "GameRoot", "StoryUi", "StoryMap", "CutsceneUi", "KingdomsUi" })
            foreach (string line in File.ReadAllLines("Assets/Scripts/Game/" + file + ".cs"))
                Assert.IsFalse(Regex.IsMatch(line, "\\.text = (?!.*Texts\\.).*\"[^\"]*[A-Za-z]{3}"), file + ": " + line.Trim());
    }

    [Test]
    public void EnglishStaysEnglish()
    {
        Texts.Language = "en";
        Assert.AreEqual("Needs the Kingdom Age", Texts.Ui("Needs the Kingdom Age"));
        Assert.AreEqual("The Landing", Texts.Get("ch1.title"));
        Assert.IsFalse(Texts.NeedsShaping("The Landing"));
        Assert.IsTrue(Texts.NeedsShaping("සිංහල"));
    }
}
