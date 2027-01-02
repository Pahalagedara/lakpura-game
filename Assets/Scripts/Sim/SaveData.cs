using System;
using System.Collections.Generic;

namespace Lakpura.Sim
{
    /// <summary>A mission in progress, in plain fields so that any JSON writer can store it. Paths and arrows in flight are left out.</summary>
    [Serializable]
    public class SaveData
    {
        public const int CurrentVersion = 1;

        [Serializable] public class Pair { public string key; public int value; }
        [Serializable] public class PlayerData { public float[] stock, gathered; public int age, kills, losses; public float total; public bool medicine; public int maxPop; public string name; public bool fallen; }
        /// <summary>What a computer king remembers.</summary>
        [Serializable] public class KingData { public int owner, difficulty, wave, last; public float timer, attack, rebalance; }
        [Serializable] public class NodeData { public int id, kind, x, y, carcass; public bool growing, mother; public float amount, max, faceX, faceZ; }
        [Serializable]
        public class UnitData
        {
            public int id, owner, type, order, target, carryKind, gatherKind, prey;
            public float x, z, hp, destX, destZ, faceX, faceZ, carry, ability, boost, veil, spot, max, calm;
            public bool sentry, patrol, guarding;
            public int tower, motherId;
            public bool mother;
            public float young, mate, fear, sickTime;
            public int sick, careId, jobId;
            public float careX, careZ;
            public float guardTime, listen;
            public float postX, postZ, px, pz, px2, pz2;
        }
        [Serializable]
        public class BuildingData
        {
            public int id, owner, type, x, y, farmer, rallyTarget;
            public float hp, progress, train, advance, rallyX, rallyZ, brew, ceremony;
            public bool brewing, advancing, rally, spotted, turned;
            public int[] queue;
            public string title;
        }

        public int version = CurrentVersion, nextId, step, standing, stepTicks;
        public float time, held;
        public string mission, objective;
        public string scene;
        public string[] dialogues = new string[0], tasks = new string[0];
        public int[] extraUnits = new int[0];
        public Pair[] flags = new Pair[0], named = new Pair[0], fallen = new Pair[0];
        public bool alarmed, drought, dueling;
        public Duel duel = new Duel();
        public int duelResult;
        public float appetite, hunger, gatherBonus;
        public int[] tiles, allowed;
        public int size, seed; // of the map; no size in saves from before there were big maps
        public bool realm;
        public bool[] peace = new bool[0];
        public int forest; // none in games from before the land was alive
        public float scoldAfter, beautySeen, quietUntil;
        public float[] feeling = new float[0], waits = new float[0];
        public KingData[] kings = new KingData[0];
        public string explored; // one 0 or 1 per tile
        public bool limited;
        public PlayerData[] players;
        public NodeData[] nodes;
        public UnitData[] units;
        public BuildingData[] buildings;

        public static Pair[] Pack(Dictionary<string, int> d)
        {
            var list = new List<Pair>();
            foreach (var kv in d) list.Add(new Pair { key = kv.Key, value = kv.Value });
            return list.ToArray();
        }

        public static void Unpack(Pair[] pairs, Dictionary<string, int> d) { foreach (var p in pairs) d[p.key] = p.value; }
    }

    public partial class Simulation
    {
        public SaveData Save()
        {
            if (Mission == null && !Realm) throw new InvalidOperationException("Single battles can't be saved");
            var s = new SaveData
            {
                drought = Drought, appetite = Appetite, hunger = hunger, gatherBonus = GatherBonus,
                dueling = Duel != null, duel = Duel ?? new Duel(),
                size = Map.Size, seed = Seed, realm = Realm, forest = forest, scoldAfter = scoldAfter, beautySeen = beautySeen, quietUntil = quietUntil, peace = (bool[])peace.Clone(), feeling = (float[])feeling.Clone(), waits = (float[])waits.Clone(), kings = AIs.ConvertAll(a => a.Save()).ToArray(),
                nextId = nextId, time = Time, limited = Allowed != null,
                tiles = Array.ConvertAll(Map.Tiles, t => (int)t), explored = PackExplored(),
                players = Array.ConvertAll(Players, p => new SaveData.PlayerData
                {
                    stock = (float[])p.Stock.Clone(), gathered = (float[])p.GatheredOf.Clone(), age = p.Age, kills = p.Kills, losses = p.Losses, total = p.Gathered, medicine = p.Medicine, maxPop = p.MaxPop, name = p.Name, fallen = p.Fallen
                }),
                nodes = Nodes.FindAll(n => !n.Dead).ConvertAll(n => new SaveData.NodeData
                {
                    id = n.Id, kind = (int)n.Kind, x = n.TileX, y = n.TileY, amount = n.Amount, max = n.MaxAmount,
                    growing = n.Growing, mother = n.Mother, carcass = (int)n.Carcass, faceX = n.FaceX, faceZ = n.FaceZ
                }).ToArray(),
                units = Units.FindAll(u => !u.Dead && !Passing(u.Type)).ConvertAll(u => new SaveData.UnitData
                {
                    id = u.Id, owner = u.Owner, type = (int)u.Type, order = (int)u.Order, target = u.TargetId, carryKind = (int)u.CarryKind,
                    gatherKind = (int)u.GatherKind, prey = (int)u.Prey, x = u.X, z = u.Z, hp = u.Hp, destX = u.DestX, destZ = u.DestZ, faceX = u.FaceX, faceZ = u.FaceZ,
                    carry = u.CarryAmount, ability = u.AbilityTimer, boost = u.BoostTime,
                    veil = u.VeilTime, spot = u.SpotTime, max = u.MaxHp, calm = u.Calm, sentry = u.Sentry, tower = u.Tower, guardTime = u.GuardTime, listen = u.ListenTime,
                    guarding = u.Guarding, postX = u.PostX, postZ = u.PostZ, patrol = u.Patrol, px = u.PatrolX, pz = u.PatrolZ, px2 = u.PatrolX2, pz2 = u.PatrolZ2, mother = u.Mother, motherId = u.MotherId, young = u.YoungTime, mate = u.MateTimer,
                    fear = u.Fear, sick = (int)u.Sick, sickTime = u.SickTime, careId = u.CareId, jobId = u.JobId, careX = u.CareX, careZ = u.CareZ
                }).ToArray(),
                buildings = Buildings.FindAll(b => !b.Dead).ConvertAll(b => new SaveData.BuildingData
                {
                    id = b.Id, owner = b.Owner, type = (int)b.Type, x = b.TileX, y = b.TileY, farmer = b.FarmerId, rallyTarget = b.RallyTargetId,
                    hp = b.Hp, progress = b.Progress, train = b.TrainProgress, advance = b.AdvanceProgress, rallyX = b.RallyX, rallyZ = b.RallyZ,
                    brewing = b.Brewing, brew = b.BrewProgress, ceremony = b.Ceremony, advancing = b.Advancing, rally = b.HasRally, spotted = b.Spotted, turned = b.Turned, queue = b.Queue.ConvertAll(t => (int)t).ToArray(), title = b.Title
                }).ToArray()
            };
            var allowed = new List<int>();
            if (Allowed != null) foreach (var t in Allowed) allowed.Add((int)t);
            s.allowed = allowed.ToArray();
            s.extraUnits = ExtraUnits.ConvertAll(t => (int)t).ToArray();
            if (Mission != null) Mission.Save(s);
            return s;
        }

        /// <summary>The mission is null for Four Kingdoms.</summary>
        public static Simulation Load(SaveData s, MissionDef def)
        {
            if (s.version != SaveData.CurrentVersion) throw new ArgumentException("The save is from another version");
            var sim = new Simulation(s.size > 0 ? s.size : MapGenerator.MapSize) { Realm = s.realm, Seed = s.seed, Time = s.time, Drought = s.drought, Appetite = s.appetite, hunger = s.hunger, GatherBonus = s.gatherBonus };
            for (int i = 0; i < s.tiles.Length; i++)
            {
                sim.Map.Tiles[i] = (Ground)s.tiles[i];
                sim.Map.Blocked[i] = sim.Map.Tiles[i] == Ground.Water;
            }
            for (int i = 0; i < s.players.Length; i++)
            {
                Player p = sim.Players[i];
                var d = s.players[i];
                Array.Copy(d.stock, p.Stock, 3);
                Array.Copy(d.gathered, p.GatheredOf, 3);
                p.Age = d.age; p.Kills = d.kills; p.Losses = d.losses; p.Gathered = d.total; p.Medicine = d.medicine;
                if (s.size > 0) { p.MaxPop = d.maxPop; p.Name = d.name ?? ""; p.Fallen = d.fallen; }
            }
            Array.Copy(s.peace, sim.peace, s.peace.Length); // before the gates are built
            foreach (var n in s.nodes)
            {
                sim.nextId = n.id;
                var node = sim.SpawnNode((ResKind)n.kind, n.x, n.y, n.amount);
                node.MaxAmount = n.max; node.Growing = n.growing; node.Mother = n.mother;
                if (n.carcass == 0) continue;
                node.Carcass = (UnitType)n.carcass; node.FaceX = n.faceX; node.FaceZ = n.faceZ;
                sim.Map.Occupy(n.x, n.y, 1, node.Id, false);
            }
            foreach (var d in s.buildings)
            {
                sim.nextId = d.id;
                var b = sim.SpawnBuilding(d.owner, (BuildingType)d.type, d.x, d.y, true, d.turned);
                b.Hp = d.hp; b.Progress = d.progress; b.TrainProgress = d.train; b.Advancing = d.advancing; b.AdvanceProgress = d.advance; b.Brewing = d.brewing; b.BrewProgress = d.brew; b.Ceremony = d.ceremony;
                b.Title = d.title ?? "";
                sim.OpenGate(b); // only if it's finished
                b.HasRally = d.rally; b.RallyX = d.rallyX; b.RallyZ = d.rallyZ; b.RallyTargetId = d.rallyTarget; b.FarmerId = d.farmer; b.Spotted = d.spotted;
                foreach (int q in d.queue) b.Queue.Add((UnitType)q);
            }
            foreach (var d in s.units)
            {
                sim.nextId = d.id;
                var u = sim.SpawnUnit(d.owner, (UnitType)d.type, d.x, d.z);
                u.Order = (Order)d.order; u.TargetId = d.target; u.CarryKind = (ResKind)d.carryKind; u.GatherKind = (ResKind)d.gatherKind; u.Prey = (UnitType)d.prey;
                u.Hp = d.hp; u.DestX = d.destX; u.DestZ = d.destZ; u.FaceX = d.faceX; u.FaceZ = d.faceZ;
                u.CarryAmount = d.carry; u.AbilityTimer = d.ability; u.BoostTime = d.boost;
                u.VeilTime = d.veil; u.SpotTime = d.spot; u.Calm = d.calm; u.Sentry = d.sentry;
                u.Guarding = d.guarding; u.PostX = d.postX; u.PostZ = d.postZ;
                u.Patrol = d.patrol; u.PatrolX = d.px; u.PatrolZ = d.pz; u.PatrolX2 = d.px2; u.PatrolZ2 = d.pz2;
                if (d.max > 0) u.MaxHp = d.max;
                u.Mother = d.mother; u.MotherId = d.motherId; u.YoungTime = d.young; u.MateTimer = d.mate;
                u.Fear = d.fear; u.Sick = (Ill)d.sick; u.SickTime = d.sickTime; u.CareId = d.careId; u.JobId = d.jobId; u.CareX = d.careX; u.CareZ = d.careZ;
                u.GuardTime = d.guardTime; u.ListenTime = d.listen;
                if (d.tower != 0) { u.Tower = d.tower; u.X = d.x; u.Z = d.z; }
            }
            sim.nextId = s.nextId;
            if (s.dueling) sim.Duel = s.duel;
            if (s.limited) { sim.Allowed = new HashSet<BuildingType>(); foreach (int t in s.allowed) sim.Allowed.Add((BuildingType)t); }
            foreach (int t in s.extraUnits) sim.ExtraUnits.Add((UnitType)t);
            foreach (var k in s.kings) sim.AIs.Add(new EnemyAI(sim, k));
            sim.forest = s.forest; sim.scoldAfter = s.scoldAfter; sim.beautySeen = s.beautySeen; sim.quietUntil = s.quietUntil;
            if (sim.Realm && s.forest == 0) sim.WakeLand();
            if (sim.Realm) foreach (int r in Rulers) sim.Admire(r);
            if (s.feeling.Length > 0) { Array.Copy(s.feeling, sim.feeling, s.feeling.Length); Array.Copy(s.waits, sim.waits, s.waits.Length); }
            else if (sim.Realm && s.kings.Length > 0) sim.FirstFeelings((Difficulty)s.kings[0].difficulty); // saved before there was friendship
            if (def != null) MissionRunner.Load(sim, def, s);
            sim.UnpackExplored(s.explored);
            sim.EnableFog();
            sim.UpdatePopulation();
            return sim;
        }

        internal void Halt(Unit u) { ReleaseFarm(u); Stop(u); }

        internal void Send(Unit u, float x, float z) { SetOrder(u, Order.Move, 0); u.DestX = x; u.DestZ = z; }
    }
}
