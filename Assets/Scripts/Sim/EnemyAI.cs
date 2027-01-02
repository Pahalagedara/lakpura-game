using System;
using System.Collections.Generic;

namespace Lakpura.Sim
{
    /// <summary>
    /// Computer opponent. It pays full price for everything and uses the same commands as the player;
    /// difficulty only changes how fast it thinks, how far it grows and when it attacks.
    /// </summary>
    public class EnemyAI
    {
        readonly Simulation sim;
        readonly int me;
        readonly Player player;
        readonly float interval, firstAttack;
        readonly int maxVillagers, maxWave, waveGrowth;
        readonly Difficulty difficulty;
        readonly KingStyle style = new KingStyle();
        public int Owner { get { return me; } }
        readonly List<Unit> one = new List<Unit>();
        float timer, rebalanceTimer, attackTimer;
        int wave, last = -1; // soldiers in the next attack, and the kingdom attacked before

        public EnemyAI(Simulation sim, int owner, Difficulty difficulty)
        {
            this.sim = sim;
            me = owner;
            this.difficulty = difficulty;
            player = sim.Players[owner];
            waveGrowth = difficulty == Difficulty.Easy ? 2 : difficulty == Difficulty.Hard ? 4 : 3;
            switch (difficulty)
            {
                case Difficulty.Easy: interval = 2.5f; maxVillagers = 13; firstAttack = 420; wave = 3; maxWave = 10; break;
                case Difficulty.Hard: interval = 0.5f; maxVillagers = 30; firstAttack = 300; wave = 12; maxWave = 30; break;
                default: interval = 1f; maxVillagers = 22; firstAttack = 330; wave = 6; maxWave = 20; break;
            }
            if (!sim.Realm) return;
            // A long game: smaller armies than in a battle, that set out later
            var kingdom = Defs.Kingdoms.Find(k => k.Name == player.Name);
            if (kingdom != null) style = kingdom.Style;
            firstAttack *= 3 * style.FirstAttack;
            maxVillagers = Math.Min(maxVillagers, player.MaxPop / 2) + style.Villagers;
            maxWave = Math.Min((int)(maxWave * style.Army), player.MaxPop - maxVillagers - 4);
            wave = Math.Min((int)Math.Ceiling(wave * style.Army), maxWave);
        }

        internal EnemyAI(Simulation sim, SaveData.KingData d) : this(sim, d.owner, (Difficulty)d.difficulty) { wave = d.wave; last = d.last - 1; timer = d.timer; attackTimer = d.attack; rebalanceTimer = d.rebalance; }
        internal SaveData.KingData Save() { return new SaveData.KingData { owner = me, difficulty = (int)difficulty, wave = wave, last = last + 1, timer = timer, attack = attackTimer, rebalance = rebalanceTimer }; }

        public void Step(float dt)
        {
            timer -= dt; rebalanceTimer -= dt; attackTimer -= dt;
            if (timer > 0) return;
            timer = interval;
            Think();
        }

        void Think()
        {
            Building hospital = null, palace = null, barracks = null, stable = null;
            int farms = 0, houses = 0, unfinished = 0, barracksCount = 0, stores = 0, reservoirs = 0, towers = 0, stables = 0, hospitals = 0;
            foreach (var b in sim.Buildings)
            {
                if (b.Dead || b.Owner != me) continue;
                if (!b.Done) { unfinished++; Staff(b); }
                switch (b.Type)
                {
                    case BuildingType.Palace: palace = b; break;
                    case BuildingType.Farm: farms++; break;
                    case BuildingType.House: if (!b.Done) houses++; break;
                    case BuildingType.Storehouse: stores++; break;
                    case BuildingType.Reservoir: reservoirs++; break;
                    case BuildingType.Watchtower: towers++; break;
                    case BuildingType.Hospital: hospitals++; if (b.Done) hospital = b; break;
                    case BuildingType.Barracks: barracksCount++; if (b.Done && (barracks == null || b.Queue.Count < barracks.Queue.Count)) barracks = b; break;
                    case BuildingType.ElephantStable: stables++; if (b.Done) stable = b; break;
                }
            }
            if (palace == null) return;

            var villagers = new List<Unit>();
            var army = new List<Unit>();
            foreach (var u in sim.Units)
                if (!u.Dead && u.Owner == me) { if (u.IsMilitary) { if (u.Tower == 0) army.Add(u); } else if (u.IsWorker) villagers.Add(u); }

            AssignVillagers(villagers);
            Defend(army, palace);
            if (sim.Realm) LookAfterFriends(army, palace);
            if (style.MansTowers) ManTowers(army);

            // Growth
            if (villagers.Count < maxVillagers && palace.Queue.Count == 0) sim.CmdTrain(me, palace, UnitType.Villager);

            if (player.PopUsed >= player.PopCap - 3 && player.PopCap < player.MaxPop && houses == 0)
            {
                TryBuild(BuildingType.House, palace.X, palace.Z, villagers, 4);
                if (player.PopUsed >= player.PopCap) return; // save up for it
            }

            if (unfinished < 2)
            {
                int food = CountGatherers(villagers, ResKind.Food);
                bool needFarm = farms < style.Farms && player.Get(ResKind.Wood) >= 50 && food >= farms + (sim.Realm && sim.Time > 300f ? 0 : BerrySlots(palace)); // later, bushes that fill again are only an extra
                if (needFarm) TryBuild(BuildingType.Farm, palace.X, palace.Z, villagers, 3);
                if (villagers.Count >= 8 && stores == 0) BuildStore(palace, villagers);
                if (villagers.Count >= 9 && barracksCount == 0 && !TryBuild(BuildingType.Barracks, palace.X, palace.Z, villagers, 5)) return;
                if (farms >= 4 + reservoirs * 3 && reservoirs < style.Reservoirs && player.Get(ResKind.Wood) >= 120) TryBuild(BuildingType.Reservoir, palace.X, palace.Z, villagers, 3);
                if (player.Age > 0 && stables == 0 && !TryBuild(BuildingType.ElephantStable, palace.X, palace.Z, villagers, 6)) return;
                if (player.Age > 0 && stables > 0 && towers < style.Towers && player.Get(ResKind.Wood) >= 150) TryBuild(BuildingType.Watchtower, palace.X, palace.Z, villagers, 5);
                if (player.Age > 0 && towers > 0 && hospitals == 0 && player.Get(ResKind.Wood) >= 200) TryBuild(BuildingType.Hospital, palace.X, palace.Z, villagers, 4);
                if (stables > 0 && barracksCount < style.Barracks && player.Get(ResKind.Wood) >= 250) TryBuild(BuildingType.Barracks, palace.X, palace.Z, villagers, 6);
            }

            if (sim.Realm && unfinished < 2) CareForLand(palace, villagers, reservoirs >= style.Reservoirs || player.Get(ResKind.Wood) >= 300);
            if (hospital != null && !player.Medicine && player.Get(ResKind.Food) >= 300 && player.Get(ResKind.Gold) >= 200) sim.CmdMedicine(me, hospital);

            // Advance once the economy can carry it, holding back a little while saving
            if (player.Age == 0 && barracks != null && villagers.Count >= Math.Min(14, maxVillagers) && army.Count >= style.ArmyFirst)
            {
                sim.CmdAdvance(me, palace);
                if (player.Age == 0 && !palace.Advancing && army.Count >= style.ArmyFirst + 4) return;
            }

            if (player.Age == 1 && player.Medicine && army.Count >= style.GoldenArmy && player.CanAfford(Defs.Ages[2].Cost)) sim.CmdAdvance(me, palace);
            if (player.Age == 2)
            {
                var dagoba = sim.Buildings.Find(b => !b.Dead && b.Owner == me && b.Type == BuildingType.Dagoba);
                if (dagoba == null) { if (unfinished < 2 && player.CanAfford(Defs.Of(BuildingType.Dagoba).Cost)) TryBuild(BuildingType.Dagoba, palace.X, palace.Z, villagers, 4); }
                else if (dagoba.Done && dagoba.Queue.Count == 0 && player.Get(ResKind.Food) >= 300) sim.CmdTrain(me, dagoba, UnitType.Monk);
            }

            // Economy before army, unless the player is already building one up
            int guard = Math.Max(4, EnemySoldiers() + 2);
            if (stable == null && army.Count >= style.ArmyBeforeStable) return;
            if (villagers.Count >= maxVillagers * 0.65f || army.Count < guard) Train(barracks, stable);
            Attack(army, palace);
        }

        int EnemySoldiers()
        {
            var count = new int[Simulation.Owners];
            int most = 0; // of one enemy: they are not in league with each other
            foreach (var u in sim.Units) if (!u.Dead && sim.Hostile(me, u.Owner) && u.IsMilitary) most = Math.Max(most, ++count[u.Owner]);
            return most;
        }

        void Train(Building barracks, Building stable)
        {
            int spears = 0, archers = 0, elephants = 0;
            foreach (var u in sim.Units)
            {
                if (u.Dead || !sim.Hostile(me, u.Owner)) continue;
                if (u.Type == UnitType.Spearman) spears++;
                else if (u.Type == UnitType.Archer) archers++;
                else if (u.Type == UnitType.Elephant || u.Type == UnitType.Horseman) elephants++; // both lose to spears
            }
            if (stable != null && stable.Queue.Count < 2 && (style.Likes == UnitType.Elephant || spears <= archers + 6)) sim.CmdTrain(me, stable, UnitType.Elephant);
            if (barracks == null || barracks.Queue.Count >= 2) return;
            // Answer what the player has; otherwise mix
            if (player.Age > 0 && spears > archers && sim.CmdTrain(me, barracks, UnitType.Swordsman) == null) return;
            if (player.Age > 0 && archers > spears + 2 && sim.CmdTrain(me, barracks, UnitType.Horseman) == null) return;
            if (style.Likes.HasValue && Defs.Of(style.Likes.Value).TrainedAt == BuildingType.Barracks && Defs.Of(style.Likes.Value).Age <= player.Age && sim.CmdTrain(me, barracks, style.Likes.Value) == null) return;
            bool archer = spears > elephants * 2 + 2 || (elephants == 0 && player.Get(ResKind.Gold) > 120 && player.Get(ResKind.Wood) > 60);
            if (!archer || sim.CmdTrain(me, barracks, UnitType.Archer) != null) sim.CmdTrain(me, barracks, UnitType.Spearman);
        }

        void Attack(List<Unit> army, Building palace)
        {
            if (sim.Time < firstAttack || attackTimer > 0) return;
            var ready = new List<Unit>();
            foreach (var u in army) if (u.Order == Order.Idle) ready.Add(u);
            if (ready.Count < wave) return;

            int foe = sim.Realm ? NextFoe(palace) : -1;
            Entity target = null;
            float best = float.MaxValue;
            foreach (var b in sim.Buildings)
            {
                if (b.Dead || b.IsBarrier || !sim.Hostile(me, b.Owner) || (foe >= 0 && b.Owner != foe)) continue; // walls are only broken to get past them
                float d = Simulation.Dist(b, palace) - (b.Type == BuildingType.Palace ? 12f : 0f);
                if (d < best) { best = d; target = b; }
            }
            if (target == null) return;
            if (ready.Count > wave) ready.RemoveRange(wave, ready.Count - wave); // the rest stay home as guards
            sim.CmdMove(me, ready, target.X, target.Z, true);
            last = foe;
            attackTimer = sim.Realm ? 200f * style.Between : 50f;
            wave = Math.Min(maxWave, wave + waveGrowth);
        }

        /// <summary>The nearest hostile kingdom, but not the same one twice in a row: everybody has more than one enemy.</summary>
        int NextFoe(Building palace)
        {
            int foe = -1;
            float best = float.MaxValue;
            foreach (var b in sim.Buildings)
            {
                if (b.Dead || b.Type != BuildingType.Palace || !sim.Hostile(me, b.Owner)) continue;
                float d = Simulation.Dist(b, palace) + (b.Owner == last ? sim.Map.Size : 0);
                if (d < best) { best = d; foe = b.Owner; }
            }
            return foe;
        }

        /// <summary>Archers with nothing to do climb the towers that have room.</summary>
        void ManTowers(List<Unit> army)
        {
            foreach (var b in sim.Buildings)
            {
                if (b.Dead || !b.Done || b.Owner != me || b.Type != BuildingType.Watchtower) continue;
                int room = sim.Room(b);
                if (room <= 0) continue;
                var up = army.FindAll(u => u.Type == UnitType.Archer && u.Order == Order.Idle && u.Tower == 0);
                if (up.Count > room) up.RemoveRange(room, up.Count - room);
                if (up.Count > 0) sim.CmdTarget(me, up, b);
            }
        }

        /// <summary>Sends a part of the soldiers who are free: to the threat, or against the kingdom 'foe'. False when there are too few.</summary>
        internal bool Help(Unit threat, int foe, float share)
        {
            var palace = sim.Buildings.Find(b => !b.Dead && b.Owner == me && b.Type == BuildingType.Palace);
            if (palace == null) return false;
            var free = sim.Units.FindAll(u => !u.Dead && u.Owner == me && u.IsMilitary && u.Tower == 0 && u.Order == Order.Idle);
            int n = (int)Math.Ceiling(free.Count * share);
            if (free.Count < 4) return false;
            Entity target = threat;
            if (target == null)
            {
                float best = float.MaxValue;
                foreach (var b in sim.Buildings)
                {
                    if (b.Dead || b.IsBarrier || b.Owner != foe) continue;
                    float d = Simulation.Dist(b, palace);
                    if (d < best) { best = d; target = b; }
                }
            }
            if (target == null) return false;
            free.RemoveRange(n, free.Count - n);
            sim.CmdMove(me, free, target.X, target.Z, true);
            return true;
        }

        /// <summary>Soldiers who came to help stay until the friend's town is safe, and then go home.</summary>
        void LookAfterFriends(List<Unit> army, Building palace)
        {
            foreach (int friend in Simulation.Rulers)
            {
                if (friend == me || sim.Hostile(me, friend)) continue;
                var guests = army.FindAll(u => u.Order == Order.Idle && Simulation.Dist(u, palace) > 25f
                    && sim.Buildings.Exists(b => !b.Dead && b.Owner == friend && Simulation.Dist(u, b) < 12f));
                if (guests.Count == 0) continue;
                var threat = sim.Threat(friend, me);
                if (threat != null) sim.CmdMove(me, guests, threat.X, threat.Z, true);
                else sim.CmdMove(me, guests, palace.X, palace.Z, false);
            }
        }

        /// <summary>Peace: soldiers who are out walk back.</summary>
        internal void ComeHome()
        {
            var palace = sim.Buildings.Find(b => !b.Dead && b.Owner == me && b.Type == BuildingType.Palace);
            if (palace == null) return;
            var away = sim.Units.FindAll(u => !u.Dead && u.Owner == me && u.IsMilitary && u.Tower == 0 && Simulation.Dist(u, palace) > 25f);
            if (away.Count > 0) sim.CmdMove(me, away, palace.X, palace.Z, false);
        }

        void Defend(List<Unit> army, Building palace)
        {
            Unit threat = null;
            float best = 16f;
            foreach (var u in sim.Units)
            {
                if (u.Dead || !sim.Hostile(me, u.Owner)) continue;
                float d = Simulation.Dist(u, palace);
                if (d < best) { best = d; threat = u; }
            }
            if (threat == null) return;
            var idle = new List<Unit>();
            foreach (var u in army) if (u.Order == Order.Idle) idle.Add(u);
            if (idle.Count > 0) sim.CmdMove(me, idle, threat.X, threat.Z, true);
        }

        // ---------------------------------------------------------------- Villagers

        static int CountGatherers(List<Unit> villagers, ResKind kind)
        {
            int n = 0;
            foreach (var v in villagers)
                if ((v.Order == Order.Gather || v.Order == Order.Return || v.Order == Order.Hunt) && v.GatherKind == kind) n++;
            return n;
        }

        float Want(ResKind k)
        {
            float w;
            if (k == ResKind.Food) w = 0.48f;
            else if (k == ResKind.Wood) w = player.Age == 0 ? 0.36f : 0.27f;
            else w = sim.Time < 90 ? 0f : player.Age == 0 ? 0.18f : 0.27f;
            if (style.Gold > 0 && sim.Time >= 90) w += k == ResKind.Gold ? style.Gold : -style.Gold / 2;
            return player.Get(k) > 500 ? w * 0.4f : w;
        }

        void AssignVillagers(List<Unit> villagers)
        {
            var count = new int[3];
            for (int k = 0; k < 3; k++) count[k] = CountGatherers(villagers, (ResKind)k);

            foreach (var v in villagers)
                if (v.Order == Order.Idle) SendToWork(v, count, villagers.Count);

            if (rebalanceTimer > 0) return;
            rebalanceTimer = 6f;
            for (int k = 0; k < 3; k++)
            {
                if (count[k] <= Want((ResKind)k) * villagers.Count + 1.5f) continue;
                foreach (var v in villagers)
                    if (v.Order == Order.Gather && v.GatherKind == (ResKind)k && !v.Carrying) { count[k]--; SendToWork(v, count, villagers.Count); return; }
            }
        }

        void SendToWork(Unit v, int[] count, int total)
        {
            var tried = new bool[3];
            for (int attempt = 0; attempt < 3; attempt++)
            {
                int pick = -1;
                float most = float.MinValue;
                for (int k = 0; k < 3; k++)
                {
                    float lack = Want((ResKind)k) * total - count[k];
                    if (!tried[k] && lack > most) { most = lack; pick = k; }
                }
                tried[pick] = true;
                Entity source = sim.FindSource(v, (ResKind)pick, pick == 0 ? 18f : 40f);
                if (pick == 0)
                {
                    var deer = sim.FindPrey(v, UnitType.Deer, 14f);
                    if (deer != null && (source == null || Simulation.Dist(v, deer) < Simulation.Dist(v, source) + 3f)) source = deer;
                }
                if (source == null) continue;
                count[pick]++;
                one.Clear(); one.Add(v);
                sim.CmdTarget(me, one, source);
                return;
            }
        }

        int BerrySlots(Building palace)
        {
            int n = 0;
            foreach (var r in sim.Nodes) if (!r.Dead && r.Kind == ResKind.Food && Simulation.Ripe(r) && Simulation.Dist(r, palace) < 14f) n++;
            return n;
        }

        void Staff(Building b)
        {
            Unit best = null;
            float bestD = float.MaxValue;
            foreach (var u in sim.Units)
            {
                if (u.Dead || u.Owner != me || !u.IsWorker) continue;
                if (u.Order == Order.Build && u.TargetId == b.Id) return;
                float d = Simulation.Dist(u, b) + (u.Carrying ? 3f : 0f);
                if (u.Order != Order.Build && d < bestD) { bestD = d; best = u; }
            }
            if (best == null) return;
            one.Clear(); one.Add(best);
            sim.CmdTarget(me, one, b);
        }

        /// <summary>When the gold or the trees near home run out: gem pits, and new trees.</summary>
        void CareForLand(Building palace, List<Unit> villagers, bool spare)
        {
            int pits = 0, trees = 0, gold = 0;
            foreach (var b in sim.Buildings) if (!b.Dead && b.Owner == me && b.Type == BuildingType.GemPit) pits++;
            foreach (var n in sim.Nodes)
            {
                if (n.Dead || Simulation.Dist(n, palace) > 24f) continue;
                if (n.Kind == ResKind.Wood) trees++; else if (n.Kind == ResKind.Gold) gold++;
            }
            if (spare && player.Age > 0 && gold < 3 && pits < 4) TryBuild(BuildingType.GemPit, palace.X, palace.Z, villagers, 5);
            if (!spare || trees >= 25 || villagers.Count == 0) return;
            one.Clear(); one.Add(villagers[villagers.Count - 1]);
            for (int ring = 9; ring < 16; ring++)
                for (int x = -ring; x <= ring; x += 3)
                {
                    var spot = new List<Tile> { new Tile((int)palace.X + x, (int)palace.Z - Inward(palace.Z) * ring) };
                    if (Roomy(BuildingType.Sapling, spot[0].X, spot[0].Y)) { sim.CmdBuildWall(me, spot, one, BuildingType.Sapling); return; }
                }
        }

        // ---------------------------------------------------------------- Building

        void BuildStore(Building palace, List<Unit> villagers)
        {
            ResourceNode tree = null;
            float best = float.MaxValue;
            foreach (var n in sim.Nodes)
            {
                if (n.Dead || n.Kind != ResKind.Wood) continue;
                float d = Simulation.Dist(n, palace);
                if (d > 5f && d < best) { best = d; tree = n; }
            }
            if (tree != null) TryBuild(BuildingType.Storehouse, tree.X, tree.Z, villagers, 1);
        }

        /// <summary>1 when the middle of the map lies further along this axis, -1 when it lies back.</summary>
        int Inward(float at) { return at < sim.Map.Size * 0.5f ? 1 : -1; }

        /// <summary>Returns false if it can't be afforded or placed yet.</summary>
        bool TryBuild(BuildingType type, float x, float z, List<Unit> villagers, int minRing)
        {
            var d = Defs.Of(type);
            if (!player.CanAfford(d.Cost) || villagers.Count == 0) return false;
            int cx = (int)x - d.Size / 2, cy = (int)z - d.Size / 2;
            int inX = Inward(x), inY = Inward(z);
            for (int ring = minRing; ring < 16; ring++)
            {
                int bestX = 0, bestY = 0;
                float bestScore = float.MinValue;
                for (int ty = cy - ring; ty <= cy + ring; ty++)
                    for (int tx = cx - ring; tx <= cx + ring; tx++)
                    {
                        if (Math.Max(Math.Abs(tx - cx), Math.Abs(ty - cy)) != ring || !Roomy(type, tx, ty)) continue;
                        // Soldiers and towers face the enemy, houses and fields stay behind
                        float front = (tx - cx) * inX + (ty - cy) * inY;
                        if (type == BuildingType.House || type == BuildingType.Farm || type == BuildingType.Reservoir) front = -front;
                        if (front > bestScore) { bestScore = front; bestX = tx; bestY = ty; }
                    }
                if (bestScore == float.MinValue) continue;

                Unit builder = null;
                float bestD = float.MaxValue;
                foreach (var v in villagers)
                {
                    float dist = Simulation.Dist(v.X, v.Z, bestX, bestY) + (v.Order == Order.Build ? 30f : 0f);
                    if (dist < bestD) { bestD = dist; builder = v; }
                }
                one.Clear(); one.Add(builder);
                return sim.CmdBuild(me, type, bestX, bestY, one) == null;
            }
            return false;
        }

        /// <summary>Free, with a walkable border so the base never seals itself in.</summary>
        bool Roomy(BuildingType type, int tx, int ty)
        {
            if (!sim.CanPlace(type, tx, ty)) return false;
            if (type == BuildingType.Farm) return true;
            int s = Defs.Of(type).Size;
            for (int y = ty - 1; y <= ty + s; y++)
                for (int x = tx - 1; x <= tx + s; x++)
                    if (!sim.Map.Walkable(x, y)) return false;
            return true;
        }
    }
}
