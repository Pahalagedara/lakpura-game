using System;

namespace Lakpura.Sim
{
    // The shape of a mission file (Resources/Missions/*.json). Kinds and types are written as names, such as
    // "EnterArea" or "House", and all text is given as keys into the text table.

    [Serializable]
    public class MissionDef
    {
        public string id, title, intro, tag, date, win;
        public int seed = 1;
        public int food, wood, gold, age;
        public MapFeature[] map = new MapFeature[0];
        /// <summary>Buildings the player may place. Empty means all of them.</summary>
        public string[] allow = new string[0];
        public ActionDef[] setup = new ActionDef[0];
        public StepDef[] steps = new StepDef[0];
        public LoseDef[] lose = new LoseDef[0];
        public bool night;
        /// <summary>No clouds over the map, for the lessons.</summary>
        public bool clear;
        /// <summary>The chapter this belongs to, if it's one of its sides.</summary>
        public string chapter;
        /// <summary>A chapter that can be played from more than one side has these, and nothing else to play.</summary>
        public SideDef[] sides = new SideDef[0];
        /// <summary>Ground that is kept free for a duel later on.</summary>
        public ArenaDef arena = new ArenaDef();
        /// <summary>Cut scene shown after the intro (Resources/Cutscenes).</summary>
        public string opening;
        /// <summary>Done once, when a sentry raises the alarm.</summary>
        public ActionDef[] alarm = new ActionDef[0];
        /// <summary>Names of heroes who return at the palace some time after they fall.</summary>
        public string[] respawn = new string[0];
        /// <summary>Names for wewas built in this mission, if the usual ones belong to a later time.</summary>
        public string[] wewas = new string[0];
        /// <summary>Still pictures with text, shown after winning.</summary>
        public LineDef[] ending = new LineDef[0];
        public DialogueDef[] dialogues = new DialogueDef[0];

        public DialogueDef Dialogue(string id) { foreach (var d in dialogues) if (d.id == id) return d; return null; }
        public int StepIndex(string id) { for (int i = 0; i < steps.Length; i++) if (steps[i].id == id) return i; return -1; }
    }

    /// <summary>
    /// One stroke of the map recipe, drawn in order. Kind: Water, Sand, Dry, Wood, Food or Gold,
    /// Path (dry ground where nothing grows later) or Clear (nothing grows there later, but looks the same).
    /// Shape: Rect (x, y, w, h), Blob (around x, y, with count tiles) Line (from x, y to x2, y2, w tiles wide)
    /// or Coast (sea up to x, then w tiles of sand).
    /// </summary>
    [Serializable]
    public class MapFeature
    {
        public string kind, shape = "Blob";
        public int x, y, x2, y2, w, h, count;
        public float amount = 100;
    }

    [Serializable] public class SideDef { public string mission, name, text, portrait; }
    [Serializable] public class ArenaDef { public float x, y, r; }

    [Serializable]
    public class StepDef
    {
        public string id, objective;
        /// <summary>Id of the step that follows. Empty means the next one in the list.</summary>
        public string next;
        public ActionDef[] enter = new ActionDef[0];
        /// <summary>Each is done once, 'at' seconds after the step began.</summary>
        public ActionDef[] later = new ActionDef[0];
        /// <summary>All of them must be met.</summary>
        public TriggerDef[] when = new TriggerDef[0];
        public ActionDef[] done = new ActionDef[0];
        /// <summary>Jobs that can be done in any order. The trigger TasksDone counts them.</summary>
        public TaskDef[] tasks = new TaskDef[0];
        /// <summary>What the finished jobs are called, such as Forts for the text progress.Forts.</summary>
        public string counts = "Tasks";
        public ChoiceDef[] choices = new ChoiceDef[0];
        /// <summary>Someone who leads the way during this step.</summary>
        public GuideDef guide = new GuideDef();
        /// <summary>English names of buttons to point at, in the order they are pressed. The last one on screen that can be used gets the arrow.</summary>
        public string[] point = new string[0];
    }

    /// <summary>The unit walks to a place by itself and waits for the follower. Both are names given by Spawn.</summary>
    [Serializable] public class GuideDef { public string unit, follower; public float x, y;
        /// <summary>Text shown when it stops to wait. Empty: its usual name is used.</summary>
        public string waits;
        /// <summary>Doesn't go on while a dangerous animal is near.</summary>
        public bool careful;
        /// <summary>Names of people who walk along with the guide when they have nothing else to do.</summary>
        public string[] company = new string[0]; }

    [Serializable]
    public class TaskDef
    {
        public string id, objective;
        public TriggerDef[] when = new TriggerDef[0];
        public ActionDef[] done = new ActionDef[0];
    }

    public enum TriggerType { EnterArea, HaveResources, BuildingFinished, UnitDefeated, BuildingDestroyed, HoldTime, DialogueEnded, Choice, GroupDefeated, TasksDone, People, Age, DuelOver, Did, HaveUnits, OnTower, Watered, Whole }

    [Serializable]
    public class TriggerDef
    {
        public string type;
        public string unit;      // name given by Spawn. HaveUnits: the type, such as Archer
        public string act;       // Did: what the player has to do on the screen, one of MissionRunner.Acts
        // OnTower: count archers on top of towers. Watered: count paddy fields beside a wewa.
        // Whole: the building called 'unit' has full health or, without a name, all of the owner's people have.
        public string building;
        public string group;     // name given by Spawn to several units
        public int owner, count = 1;
        // Age: count is 1 for the Kingdom Age and 2 for the Golden Age.
        /// <summary>A place. BuildingFinished only counts there; GroupDefeated just marks it on the map.</summary>
        public float x, y, r;
        public float seconds;
        public int food, wood, gold;
        /// <summary>Count what villagers have brought in since the mission began, not what is in stock.</summary>
        public bool gathered;
    }

    public enum ActionType { Spawn, Remove, ChangeOwner, ShowDialogue, SetFlag, GiveResources, MoveCamera, SetObjective, Allow, Win, Lose, AllowUnits, StandDown, PlayScene, Drought, Appetite, GatherBonus, AddToFlag, Duel, Hurt }

    [Serializable]
    public class ActionDef
    {
        public string type;
        public string unit, building, name, text, flag;
        public int owner, from, value = 1, count = 1;
        // Drought: value 1 begins it and 0 ends it. Appetite: value is the food each person eats in a minute. GatherBonus: value in percent.
        /// <summary>Use the number stored in this flag instead of count.</summary>
        public string countFlag;
        /// <summary>Remove: always leave at least this many.</summary>
        public int keep;
        /// <summary>In a step's 'later' list: when, in seconds.</summary>
        public float at;
        /// <summary>Spawn: the units stand guard and can raise the alarm.</summary>
        public bool sentry;
        /// <summary>Spawn: walk back and forth between here and toX, toY.</summary>
        public bool patrol;
        /// <summary>Spawn: a gate that stands along y instead of x.</summary>
        public bool turned;
        /// <summary>Spawn: the archers stand on top of the watchtower with this name.</summary>
        public string tower;
        /// <summary>Spawn: name for all of these units together.</summary>
        public string group;
        /// <summary>Only do this if the flag has the value.</summary>
        public string ifFlag;
        public int ifValue = 1;
        /// <summary>Spawn: health, if it isn't the usual amount.</summary>
        public float hp;
        /// <summary>Spawn: the units set off at once for toX, toY, fighting on the way.</summary>
        public bool send;
        public float toX, toY;
        public float x, y, r;
        public int food, wood, gold;
        // Hurt: whoever is called 'name' or, without a name, all of the owner's people are left with value percent of their health.
        // Duel: list holds the player's unit type and the other king's, x, y and r the place, and hp the health at which the other king gives up.
        public string[] list = new string[0];
    }

    [Serializable] public class ChoiceDef { public string text, flag, next; public int value = 1; }

    /// <summary>Type: UnitDefeated (with unit), NoVillagers, NoPalace, NoArmy, DuelLost, NoHome (no villagers, and no palace to train more) or FewPeople (fewer than count during a drought).</summary>
    [Serializable] public class LoseDef { public string type, unit, text; public int count;
        /// <summary>Steps: it only counts from this one on, and only until that one begins. Empty: always.</summary>
        public string from, before; }

    [Serializable] public class DialogueDef { public string id; public LineDef[] lines = new LineDef[0]; }
    [Serializable] public class LineDef { public string speaker, text, portrait; }
}
