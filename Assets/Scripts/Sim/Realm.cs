using System;
using System.Collections.Generic;

namespace Lakpura.Sim
{
    /// <summary>A kingdom of the big map, and the side of the island on which it lies.</summary>
    public class KingdomDef { public int DirX, DirY; public string Name; public KingStyle Style; }

    /// <summary>How a computer king plays. The defaults are the plain opponent of a single battle.</summary>
    public class KingStyle
    {
        public float FirstAttack = 1f, Between = 1f; // parts of the usual time
        public float Army = 1f;                      // part of the usual number of soldiers in an attack
        public int Villagers;                        // more or fewer than usual
        public int Farms = 12, Reservoirs = 1, Towers = 2, Barracks = 2;
        public float Gold;                           // a greater share of the villagers look for gold
        public int ArmyFirst = 4;                    // soldiers before the Kingdom Age
        public int GoldenArmy = 14;                  // and before the Golden Age
        public bool MansTowers;                      // archers stand on the towers
        public int ArmyBeforeStable = 99;            // keeps the other places for elephants
        public float Trust = 30;                     // in others, at the beginning
        public float[] Gifts = { 6, 6, 6 };          // how much 100 food, wood or gold pleases
        public float Respect;                        // trust in someone with as many soldiers
        public int Pays = 70;                        // for 100 of something else
        public UnitType? Likes;                      // trained first when nothing else is needed
    }

    // Four Kingdoms: several kingdoms on one big map, each at war or at peace with each of the others
    public partial class Simulation
    {
        /// <summary>True in Four Kingdoms.</summary>
        public bool Realm { get; private set; }
        /// <summary>The look of the ground, kept for saving.</summary>
        public int Seed { get; private set; }
        readonly bool[] peace = new bool[Owners * Owners];

        /// <summary>Who fights on sight. Neutral people fight nobody, and animals are left alone until someone goes after them.</summary>
        public bool Hostile(int a, int b) { return a >= 0 && b >= 0 && a != b && a != Neutral && b != Neutral && a != Wild && b != Wild && !peace[a * Owners + b]; }

        /// <summary>Makes peace between two kingdoms, or ends it. Their gates open or shut for each other.</summary>
        public void SetPeace(int a, int b, bool on)
        {
            if (a == b) return;
            peace[a * Owners + b] = peace[b * Owners + a] = on;
            foreach (var g in Buildings) if (!g.Dead) OpenGate(g);
            if (on) CallOff(a, b);
        }

        /// <summary>The owner numbers of kingdoms: the player, and then the computer kings. 2 and 3 are not for kingdoms.</summary>
        public static readonly int[] Rulers = { 0, 1, 4, 5 };

        /// <summary>A new game for the player, who rules one of Defs.Kingdoms, and 1 to 3 computer kings. The one across the map comes first.</summary>
        public static Simulation NewRealm(int seed, Difficulty difficulty, int kings, int mine = 0)
        {
            var own = Defs.Kingdoms[mine];
            var here = Defs.Kingdoms.FindAll(k => k != own);
            var across = here.Find(k => k.DirX != own.DirX && k.DirY != own.DirY);
            here.Remove(across);
            here.Insert(0, across);
            here.Insert(0, own);
            here.RemoveRange(kings + 1, here.Count - kings - 1);
            for (int attempt = 0; ; attempt++)
            {
                var sim = new Simulation(RealmGenerator.MapSize) { Realm = true, Seed = seed + attempt * 7919 };
                for (int i = 0; i < here.Count; i++)
                {
                    var p = sim.Players[Rulers[i]];
                    p.Name = here[i].Name;
                    p.MaxPop = i == 0 ? Defs.MaxPopulation : Defs.KingPopulation;
                    p.Stock[0] = p.Stock[1] = 300; p.Stock[2] = 150;
                }
                RealmGenerator.Generate(sim, sim.Seed, difficulty, here);
                if (!sim.Connected(here) && attempt < 50) continue;
                for (int i = 1; i < here.Count; i++) sim.AIs.Add(new EnemyAI(sim, Rulers[i], difficulty));
                sim.FirstFeelings(difficulty);
                sim.WakeLand();
                sim.UpdatePopulation();
                return sim;
            }
        }

        bool Connected(List<KingdomDef> kingdoms)
        {
            int first = 0;
            foreach (var k in kingdoms)
            {
                var s = RealmGenerator.Seat(k);
                int r = Map.Region(0, s.X, s.Y - k.DirY * 2);
                if (r == 0 || (first != 0 && r != first)) return false;
                first = r;
            }
            return true;
        }

        /// <summary>A kingdom without a palace falls: its people leave, and its buildings go to whoever took the palace.</summary>
        void CheckKingdoms()
        {
            int others = 0;
            foreach (var p in Players)
            {
                if (p.Name.Length == 0 || p.Fallen) continue;
                if (!HasFinished(p.Index, BuildingType.Palace)) Fall(p);
                else if (p.Index != 0) others++;
            }
            if (Players[0].Fallen) Winner = 1; else if (others == 0) Winner = 0;
        }

        void Fall(Player p)
        {
            p.Fallen = true;
            AIs.RemoveAll(a => a.Owner == p.Index);
            foreach (var u in Units) if (u.Owner == p.Index) Vanish(u);
            bool taken = p.BeatenBy >= 0 && Players[p.BeatenBy].Name.Length > 0 && !Players[p.BeatenBy].Fallen;
            foreach (var b in Buildings)
            {
                if (b.Dead || b.Owner != p.Index) continue;
                if (!taken) { b.Dead = true; continue; }
                b.Owner = p.BeatenBy;
                b.Queue.Clear(); b.TrainProgress = 0; b.Advancing = b.Brewing = b.HasRally = false; b.FarmerId = 0;
                OpenGate(b);
            }
            EmitFor(p.Index, EventKind.KingdomFell);
        }
    }
}
