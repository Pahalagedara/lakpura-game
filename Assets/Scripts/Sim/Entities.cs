using System.Collections.Generic;

namespace Lakpura.Sim
{
    public struct Tile
    {
        public int X, Y;
        public Tile(int x, int y) { X = x; Y = y; }
    }

    public abstract class Entity
    {
        public int Id;
        public int Owner = -1; // 0 = player, 1 = enemy, 2 = neutral people, 3 = wild animals, -1 = nature
        public float X, Z;     // centre, in tiles
        public float Hp, MaxHp;
        public bool Dead;
    }

    public class ResourceNode : Entity
    {
        public ResKind Kind;
        public int TileX, TileY;
        public float Amount, MaxAmount;
        public bool Growing;     // a young tree, or a bush that fills again
        public bool Mother;      // the meat of one
        public UnitType Carcass; // the animal this meat is from; Villager means it is no animal
        public float FaceX, FaceZ = 1f;
    }

    public class Building : Entity
    {
        public BuildingType Type;
        public int TileX, TileY;
        public bool Turned; // a gate that stands along z instead of x
        public float Progress; // 0..1, finished at 1
        public readonly List<UnitType> Queue = new List<UnitType>();
        public float TrainProgress; // seconds spent on Queue[0]
        public bool Advancing;
        public float AdvanceProgress;
        public bool Brewing;         // this hospital is working on Strong Medicine
        public float BrewProgress;
        public bool HasRally;
        public float RallyX, RallyZ;
        public int RallyTargetId;
        public float Cooldown;
        public float Ceremony; // seconds of the yakadura's dance left
        public int FarmerId; // villager working this paddy field
        public float RepairTime; // above 0 while someone is mending it
        public bool Spotted; // the player has seen it
        public string Title = ""; // its own name, if it has one
        public string FullName { get { return string.IsNullOrEmpty(Title) ? Def.Name : Title; } }

        public BuildingDef Def { get { return Defs.Of(Type); } }
        public int Size { get { return Def.Size; } }
        /// <summary>How many tiles it covers along x and z.</summary>
        public int Width { get { return Def.Width(Turned); } }
        public int Depth { get { return Def.Depth(Turned); } }
        public bool IsBarrier { get { return Type == BuildingType.Wall || Type == BuildingType.Gate; } }
        public bool Done { get { return Progress >= 1f; } }
        public bool IsDropOff { get { return Done && (Type == BuildingType.Palace || Type == BuildingType.Storehouse || Type == BuildingType.Ship || Type == BuildingType.Cave); } }
    }

    public enum Order { Idle, Move, AttackMove, Attack, Gather, Return, Build, Hunt, Climb } // saved, so only ever add to the end

    public class Unit : Entity
    {
        public UnitType Type;
        public Order Order;
        public int TargetId;        // attack, gather or build target
        public float DestX, DestZ;  // move and attack-move destination
        public float FaceX, FaceZ = 1f;
        public bool Moving, Working;
        public float Cooldown;
        public float AbilityTimer; // seconds until a hero can use the ability again
        public float BoostTime;    // seconds of Lion's Call left
        public float VeilTime;     // seconds of Forest Veil left
        public float GuardTime;    // seconds of Ten Champions left
        public float ListenTime;   // seconds until it stops listening to the Bell of Justice
        public bool Sentry;        // raises the alarm in a mission
        public bool Mother;        // an animal that can have young
        public float YoungTime;    // seconds until it is grown up
        public int MotherId;
        internal float MateTimer;  // seconds until the next young one
        public float Fear;         // from 0 to 100
        public Ill Sick;
        public float SickTime;     // seconds until it's over by itself
        public int CareId, JobId;  // the place it has gone to for help, and the work it left
        internal float CareX, CareZ, CareWait; // where it stands there; seconds until it goes again by itself
        internal float GhostTime;  // seconds of scaring left
        public float ScoldTime;    // seconds that it stands and is told off
        public bool Healing;       // a hospital is taking care of it
        internal float HurtTime;   // seconds until care can begin
        public float SpotTime;     // seconds this sentry has had someone in view
        public bool Guarding;      // fighting on its own accord, and will return to PostX, PostZ
        public float PostX, PostZ;
        public int Tower;          // the watchtower it stands on, where nobody can hurt it. It climbed up from PostX, PostZ
        public bool Patrol;        // walks between two points while there is nobody to fight
        public float PatrolX, PatrolZ, PatrolX2, PatrolZ2;

        public bool Carrying { get { return CarryAmount >= 1f; } }
        public ResKind CarryKind;
        public float CarryAmount;
        public ResKind GatherKind;
        public UnitType Prey;      // what a hunter is after; Villager means nothing

        // Movement internals
        internal readonly List<Vec2> Path = new List<Vec2>();
        internal int PathIndex;
        internal float RepathTimer, AcquireTimer;
        internal int PathFails, GoalKey;
        /// <summary>An animal that wanders rather than runs.</summary>
        public bool Wandering { get { return Def.Animal && Order == Order.Move && Fright <= 0; } }
        internal float Fright;     // seconds an animal keeps running
        public float Calm;         // seconds a dangerous animal leaves people alone
        public float Warning;      // how long a wild elephant has been warning someone

        public UnitDef Def { get { return Defs.Of(Type); } }
        public bool IsMilitary { get { return Type != UnitType.Villager && !Def.Animal && !Def.Peaceful; } }
        /// <summary>Gathers, builds and hunts.</summary>
        public bool IsWorker { get { return Type == UnitType.Villager; } }
    }

    public struct Vec2
    {
        public float X, Z;
        public Vec2(float x, float z) { X = x; Z = z; }
    }

    public class Projectile
    {
        public int Id, Owner, TargetId, SourceId;
        public float X, Z, StartX, StartZ, Damage;
        public float Travelled, Total;
        public bool Dead;
    }

    public class Player
    {
        public int Index;
        public float[] Stock = { 200, 200, 100 };
        public int Age;
        public bool Medicine; // has Strong Medicine
        public int PopCap, PopUsed, MaxPop = Defs.MaxPopulation;
        public string Name = "";   // of its kingdom, in Four Kingdoms
        public bool Fallen;        // it has lost its palace
        public int BeatenBy = -1;  // who destroyed it
        public int Kills, Losses;
        public float Gathered;
        public readonly float[] GatheredOf = new float[3];

        public int Get(ResKind k) { return (int)Stock[(int)k]; }
        public bool CanAfford(Cost c) { return Stock[0] >= c.Food && Stock[1] >= c.Wood && Stock[2] >= c.Gold; }
        public void Pay(Cost c) { Stock[0] -= c.Food; Stock[1] -= c.Wood; Stock[2] -= c.Gold; }
        public void Refund(Cost c) { Stock[0] += c.Food; Stock[1] += c.Wood; Stock[2] += c.Gold; }
    }

    public enum EventKind { Hit, UnitDied, BuildingDestroyed, BuildingDone, UnitTrained, AgeUp, UnderAttack, Ability, Vanished, Shoot, Alarm, HeroFell, HeroBack, Warned, DrivenOff, GuideWaits, MedicineReady, FoodLow, PersonLeft, GuideAfraid, DuelWarns, DuelMissed, DuelHit, KingdomFell, PeaceBroken, FriendComes, Scolded, Beautiful, GhostsCome, FellIll, CeremonyDone }

    public struct SimEvent
    {
        public EventKind Kind;
        public int Owner;
        public int EntityId;
        public float X, Z;
        public UnitType Type; // when it's about a unit
        public bool Ranged;   // hit by an arrow
        public UnitType By;   // the animal that did it; Villager means it was no animal
    }
}
