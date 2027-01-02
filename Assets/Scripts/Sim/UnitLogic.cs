using System;

namespace Lakpura.Sim
{
    // What each unit does every tick: walking, gathering, building and fighting.
    public partial class Simulation
    {
        void UpdateUnit(Unit u, float dt)
        {
            u.Cooldown -= dt;
            u.RepathTimer -= dt;
            u.AcquireTimer -= dt;
            if (u.AbilityTimer > 0) u.AbilityTimer -= dt;
            if (u.BoostTime > 0) u.BoostTime -= dt;
            if (u.VeilTime > 0) u.VeilTime -= dt;
            if (u.GuardTime > 0) u.GuardTime -= dt;
            if (u.Sentry && Mission != null) KeepWatch(u, dt);
            if (u.HurtTime > 0) u.HurtTime -= dt;
            u.Healing = false;
            u.Moving = false;
            u.Working = false;

            if (u.Def.Animal) { UpdateAnimal(u, dt); return; }
            if (u.Type == UnitType.Ghost || u.Type == UnitType.Yakadura) return; // see Night.cs
            if (u.ScoldTime > 0) { u.ScoldTime -= dt; return; }
            if (u.ListenTime > 0) { u.ListenTime -= dt; return; }
            if (u.Tower != 0) { ShootFromTower(u); return; }

            switch (u.Order)
            {
                case Order.Idle: UpdateIdle(u, dt); break;
                case Order.Move: if (GoTo(u, dt)) Stop(u); break;
                case Order.AttackMove: UpdateAttackMove(u, dt); break;
                case Order.Attack:
                    if (u.Guarding && Dist(u.X, u.Z, u.PostX, u.PostZ) > Defs.ChaseRange) { BackToPost(u); break; }
                    var t = Get(u.TargetId);
                    if (t == null || !(Foe(u.Owner, t) || IsAnimal(t)) || HiddenFrom(u.Owner, t) || LeftAlone(t)) { if (u.Guarding) NextFoe(u); else Stop(u); }
                    else Fight(u, t, dt);
                    break;
                case Order.Gather: UpdateGather(u, dt); break;
                case Order.Return: UpdateReturn(u, dt); break;
                case Order.Build: UpdateBuild(u, dt); break;
                case Order.Hunt: UpdateHunt(u, dt); break;
                case Order.Climb: UpdateClimb(u, dt); break;
            }
        }

        void UpdateClimb(Unit u, float dt)
        {
            var b = Get(u.TargetId) as Building;
            if (b == null || b.Owner != u.Owner || !b.Done || OnTop(b) >= Defs.TowerRoom || u.PathFails > 3) { Stop(u); return; }
            if (!Approach(u, b, 0.9f, dt)) return;
            float x = u.X, z = u.Z;
            SetOrder(u, Order.Idle, 0);
            u.Tower = b.Id;
            u.PostX = x; u.PostZ = z;
            u.X = b.X; u.Z = b.Z;
        }

        /// <summary>The arrows come from the tower, so whoever is hit goes for that.</summary>
        void ShootFromTower(Unit u)
        {
            var b = Get(u.Tower) as Building;
            if (b == null || b.Owner != u.Owner) { BackToPost(u); return; } // it fell, or changed hands
            if (u.Cooldown <= 0)
            {
                u.Cooldown = 0.3f;
                u.TargetId = 0;
                var target = TowerTarget(b, u.Def.Range + Defs.TowerReach);
                if (target != null)
                {
                    u.TargetId = target.Id;
                    u.Cooldown = u.Def.Cooldown;
                    Shoot(b, target, u.Def.Damage * Defs.Multiplier(u.Type, target) * (u.BoostTime > 0 ? Defs.LionsCallBonus : 1f));
                }
            }
            var aim = Get(u.TargetId);
            if (aim == null) return;
            Face(u, aim);
            u.Working = true;
        }

        static void BackToPost(Unit u)
        {
            float x = u.PostX, z = u.PostZ;
            SetOrder(u, Order.Move, 0);
            u.DestX = x; u.DestZ = z;
        }

        /// <summary>The enemy is gone: on to another one nearby, or back to where it all began.</summary>
        void NextFoe(Unit u)
        {
            float x = u.PostX, z = u.PostZ;
            var foe = Acquire(u, u.Sentry ? Defs.SentrySight : Defs.SightRange, true);
            if (foe == null) { BackToPost(u); return; }
            Guard(u, foe);
            u.PostX = x; u.PostZ = z;
        }

        /// <summary>A sentry needs a few seconds to be sure of what it sees. Then the whole place hears of it.</summary>
        void KeepWatch(Unit u, float dt)
        {
            if (Mission.Alarmed) return;
            bool sees = false;
            foreach (var o in Units)
                if (!o.Dead && Foe(u.Owner, o) && !HiddenFrom(u.Owner, o) && Dist(u, o) <= Defs.SentrySight) { sees = true; break; }
            u.SpotTime = sees ? u.SpotTime + dt : Math.Max(0f, u.SpotTime - dt * 0.5f);
            if (u.SpotTime >= Defs.SentryDelay) Mission.RaiseAlarm(u);
        }

        static void Stop(Unit u) { SetOrder(u, Order.Idle, 0); u.AcquireTimer = Math.Min(u.AcquireTimer, 0.1f); }

        void UpdateIdle(Unit u, float dt)
        {
            if (!Map.WalkableAt(u.X, u.Z))
            {
                // Something was built here: step aside
                int tx, ty;
                if (Map.NearestWalkable(u.X, u.Z, out tx, out ty)) { SetOrder(u, Order.Move, 0); u.DestX = tx + 0.5f; u.DestZ = ty + 0.5f; }
                return;
            }
            if (!u.IsMilitary || u.AcquireTimer > 0 || u.VeilTime > 0) return; // veiled people wait for an order
            u.AcquireTimer = 0.5f;
            var enemy = Acquire(u, u.Sentry ? Defs.SentrySight : Defs.SightRange, true);
            if (enemy != null) { Guard(u, enemy); return; }
            if (!u.Patrol) return;
            bool far = Dist(u.X, u.Z, u.PatrolX, u.PatrolZ) > Dist(u.X, u.Z, u.PatrolX2, u.PatrolZ2);
            SetOrder(u, Order.AttackMove, 0);
            u.DestX = far ? u.PatrolX : u.PatrolX2; u.DestZ = far ? u.PatrolZ : u.PatrolZ2;
        }

        void UpdateAttackMove(Unit u, float dt)
        {
            var target = Get(u.TargetId);
            if (target != null && (HiddenFrom(u.Owner, target) || LeftAlone(target))) target = null;
            if (u.AcquireTimer <= 0)
            {
                u.AcquireTimer = 0.5f;
                // Keep hitting a soldier; otherwise look for something better
                if (!(target is Unit) || !CanReach(u, target))
                {
                    var found = Acquire(u, u.Sentry ? Defs.SentrySight : Defs.SightRange);
                    if (found == null && target is Building && ((Building)target).IsBarrier) found = target; // not through yet
                    if (found != target) { ClearPath(u); target = found; u.TargetId = found == null ? 0 : found.Id; }
                }
            }
            if (target != null) { Fight(u, target, dt); return; }
            if (u.TargetId != 0) { u.TargetId = 0; ClearPath(u); }
            if (!GoTo(u, dt)) return;
            var barrier = Barrier(u);
            if (barrier == null) { Stop(u); return; }
            u.TargetId = barrier.Id;
            ClearPath(u);
        }

        void Fight(Unit u, Entity target, float dt)
        {
            var d = u.Def;
            if (!Approach(u, target, d.Range, dt)) return;
            Face(u, target);
            u.Working = true;
            if (u.Cooldown > 0) return;
            u.Cooldown = d.Cooldown;
            float dmg = d.Damage * (0.5f + 0.5f * Spirit(u)) * Defs.Multiplier(u.Type, target) * (u.BoostTime <= 0 ? 1f : u.Type != UnitType.Kandula ? Defs.LionsCallBonus : target is Building ? Defs.GateBreakerBonus : 1f) * (u.VeilTime > 0 ? Defs.AmbushBonus : 1f);
            if (Duel != null && target.Id == Duel.Foe && Duel.Now == Duel.Part.Dazed) dmg *= Defs.DazedHurt;
            u.VeilTime = 0; // striking gives them away
            if (d.Ranged) Shoot(u, target, dmg); else Damage(target, dmg, u.Owner, u);
        }

        // ---------------------------------------------------------------- Villagers

        void UpdateGather(Unit u, float dt)
        {
            if (u.CarryAmount > 0 && u.CarryKind != u.GatherKind)
            {
                if (u.Carrying) { BeginReturn(u); return; } // drop the old load off first
                u.CarryAmount = 0;
            }
            var target = Get(u.TargetId);
            if (target is ResourceNode && !Ripe((ResourceNode)target)) target = null;
            if (u.CarryAmount >= (target is ResourceNode && ((ResourceNode)target).Carcass != 0 ? Defs.MeatLoad : Defs.CarryCapacity)) { BeginReturn(u); return; }

            var farm = target as Building;
            if (farm != null)
            {
                var farmer = Get(farm.FarmerId) as Unit;
                bool taken = farmer != null && farmer != u && Works(farmer, farm);
                if (taken || !farm.Done || farm.Owner != u.Owner) target = null;
                else farm.FarmerId = u.Id;
            }
            if (target == null)
            {
                if (NextPrey(u)) return;
                target = FindSource(u, u.GatherKind, 14f);
                if (target == null) { if (u.Carrying) BeginReturn(u); else Stop(u); return; }
                SetOrder(u, Order.Gather, target.Id);
                return;
            }

            if (!Approach(u, target, farm != null ? 0.3f : 0.9f, dt))
            {
                if (u.PathFails > 3) { if (u.Carrying) BeginReturn(u); else Stop(u); }
                return;
            }
            Face(u, target);
            u.Working = true;
            u.CarryKind = u.GatherKind;
            var node = target as ResourceNode;
            if (node != null)
            {
                float amount = Math.Min(node.Amount, (node.Carcass != 0 ? Defs.MeatRate : Defs.GatherRate(node.Kind)) * Haste(u) * dt);
                u.CarryAmount += amount * Skill(u);
                node.Amount -= amount;
                node.Growing = false;
                if (node.Amount <= 0.001f) UsedUp(node);
            }
            else u.CarryAmount += (farm.Type == BuildingType.GemPit ? Defs.GemRate : Defs.FarmRate * FarmBonus(farm)) * Skill(u) * Haste(u) * dt;
        }

        float Skill(Unit u) { return u.Owner == 0 ? 1f + GatherBonus : 1f; }

        /// <summary>Villagers near King Tissa work faster for a while, and those of a beautiful city always.</summary>
        float Haste(Unit u) { return u.IsWorker ? (u.BoostTime > 0 ? Defs.HelpingBonus : 1f) * BeautyBonus(u.Owner) * Spirit(u) : 1f; }

        static bool Works(Unit farmer, Building farm)
        {
            return farmer.TargetId == farm.Id && (farmer.Order == Order.Gather || farmer.Order == Order.Return);
        }

        /// <summary>In a drought nothing grows without a wewa, and no more than usual beside one.</summary>
        public float FarmBonus(Building farm)
        {
            return Watered(farm) ? Drought ? 1f : Defs.ReservoirBonus : Drought ? 0f : 1f;
        }

        public bool Watered(Building farm)
        {
            foreach (var b in Buildings)
                if (!b.Dead && b.Done && b.Type == BuildingType.Reservoir && b.Owner == farm.Owner && Dist(b, farm) <= Defs.ReservoirRange)
                    return true;
            return false;
        }

        void ReleaseFarm(Unit u)
        {
            var farm = Get(u.TargetId) as Building;
            if (farm != null && farm.FarmerId == u.Id) farm.FarmerId = 0;
        }

        /// <summary>Nearest reachable-looking resource of a kind; for food, also free paddy fields.</summary>
        public Entity FindSource(Unit u, ResKind kind, float range)
        {
            Entity best = null;
            float bestD = range;
            foreach (var n in Nodes)
            {
                if (n.Dead || n.Kind != kind || !Ripe(n) || HiddenFrom(u.Owner, n)) continue;
                float d = Dist(u, n);
                if (d < bestD && HasOpenSide(n) && !Dangerous(u.Owner, n)) { bestD = d; best = n; }
            }
            if (kind == ResKind.Wood) return best;
            foreach (var b in Buildings)
            {
                if (b.Dead || b.Owner != u.Owner || !IsField(b) || FieldKind(b) != kind || !b.Done) continue;
                var farmer = Get(b.FarmerId) as Unit;
                if (farmer != null && farmer != u && Works(farmer, b)) continue;
                float d = Dist(u, b);
                if (d < bestD) { bestD = d; best = b; }
            }
            return best;
        }

        bool HasOpenSide(ResourceNode n)
        {
            for (int y = n.TileY - 1; y <= n.TileY + 1; y++)
                for (int x = n.TileX - 1; x <= n.TileX + 1; x++)
                    if (Map.Walkable(x, y)) return true;
            return false;
        }

        // Keeps TargetId, so the villager goes back to the same tree afterwards
        static void BeginReturn(Unit u) { u.Order = Order.Return; u.PathFails = 0; ClearPath(u); }

        void UpdateReturn(Unit u, float dt)
        {
            Building best = null;
            float bestD = float.MaxValue;
            foreach (var b in Buildings)
            {
                if (b.Dead || b.Owner != u.Owner || !b.IsDropOff) continue;
                float d = EdgeDist(u.X, u.Z, b);
                if (d < bestD) { bestD = d; best = b; }
            }
            if (best == null || u.PathFails > 3) { Stop(u); return; }
            if (!Approach(u, best, 0.9f, dt)) return;

            int amount = (int)Math.Round(u.CarryAmount);
            Players[u.Owner].Stock[(int)u.CarryKind] += amount;
            Players[u.Owner].Gathered += amount;
            Players[u.Owner].GatheredOf[(int)u.CarryKind] += amount;
            u.CarryAmount = 0;
            u.Order = Order.Gather;
            ClearPath(u);
            if (u.TargetId == 0) Stop(u); // was told to drop off, not to keep gathering
        }

        void UpdateBuild(Unit u, float dt)
        {
            var b = Get(u.TargetId) as Building;
            if (b == null || u.PathFails > 3) { Stop(u); return; }
            if (b.Done && b.Hp >= b.MaxHp) { AfterBuild(u, b); return; }
            if (!Approach(u, b, 0.9f, dt)) return;
            Face(u, b);
            u.Working = true;
            if (b.Done) { b.Hp = Math.Min(b.MaxHp, b.Hp + 8f * dt); b.RepairTime = 0.5f; return; }

            float step = Math.Min(Haste(u) * dt / b.Def.BuildTime, 1f - b.Progress);
            b.Progress += step;
            b.Hp = Math.Min(b.MaxHp, b.Hp + b.MaxHp * 0.9f * step);
            if (b.Progress >= 0.9999f)
            {
                b.Progress = 1f;
                if (b.Hp > b.MaxHp * 0.99f) b.Hp = b.MaxHp;
                OpenGate(b);
                if (!Becomes(b)) Emit(EventKind.BuildingDone, b);
                AfterBuild(u, b);
            }
        }

        /// <summary>After finishing a building, do the obvious next job.</summary>
        void AfterBuild(Unit u, Building b)
        {
            Building next = null;
            float near = 10f;
            foreach (var o in Buildings)
                if (!o.Dead && o.Owner == u.Owner && !o.Done && Dist(u, o) < near && CanReach(u, o)) { near = Dist(u, o); next = o; }
            if (next != null) { SetOrder(u, Order.Build, next.Id); return; }

            if (IsField(b)) { u.GatherKind = FieldKind(b); SetOrder(u, Order.Gather, b.Id); return; }
            if (b.Type == BuildingType.Storehouse)
            {
                Entity best = null;
                for (int k = 0; k < 3; k++)
                {
                    var s = FindSource(u, (ResKind)k, 7f);
                    if (s != null && (best == null || Dist(u, s) < Dist(u, best))) { best = s; u.GatherKind = (ResKind)k; }
                }
                if (best != null) { SetOrder(u, Order.Gather, best.Id); return; }
            }
            Stop(u);
        }

        // ---------------------------------------------------------------- Movement

        static void ClearPath(Unit u) { u.Path.Clear(); u.PathIndex = 0; u.GoalKey = 0; u.RepathTimer = 0; }

        static void Face(Unit u, Entity t)
        {
            float d = Dist(u, t);
            if (d > 0.01f) { u.FaceX = (t.X - u.X) / d; u.FaceZ = (t.Z - u.Z) / d; }
        }

        bool GoTo(Unit u, float dt)
        {
            if (Dist(u.X, u.Z, u.DestX, u.DestZ) < 0.15f) return true;
            int tx = (int)Math.Floor(u.DestX), ty = (int)Math.Floor(u.DestZ);
            if (u.GoalKey == 0)
            {
                pathfinder.Find(u.X, u.Z, tx, ty, 1, 1, 0, u.Path, u.Owner);
                u.PathIndex = 0;
                u.GoalKey = 1;
            }
            if (!Follow(u, dt)) return false;
            return true; // got as close as the map allows
        }

        /// <summary>Walks until within reach of the target. Returns true once there.</summary>
        bool Approach(Unit u, Entity target, float reach, float dt)
        {
            if (EdgeDist(u.X, u.Z, target) <= reach && Map.WalkableAt(u.X, u.Z, u.Owner))
            {
                if (u.Path.Count > 0) ClearPath(u);
                u.PathFails = 0;
                return true;
            }
            int tx, ty, width = 1, depth = 1, grow = 1;
            var b = target as Building;
            var n = target as ResourceNode;
            if (b != null)
            {
                tx = b.TileX; ty = b.TileY; width = b.Width; depth = b.Depth;
                if (b.Type == BuildingType.Farm || b.Def.Flat) grow = 0;
            }
            else if (n != null) { tx = n.TileX; ty = n.TileY; }
            else { tx = (int)Math.Floor(target.X); ty = (int)Math.Floor(target.Z); }

            int key = 1 + tx + ty * Map.Size;
            bool moved = key != u.GoalKey;
            if (u.GoalKey == 0 || (moved && u.RepathTimer <= 0))
            {
                u.RepathTimer = 0.5f;
                u.GoalKey = key;
                u.PathIndex = 0;
                if (!pathfinder.Find(u.X, u.Z, tx, ty, width, depth, grow, u.Path, u.Owner)) u.PathFails++;
            }
            if (Follow(u, dt) && u.RepathTimer <= 0)
            {
                // End of the path, still out of reach
                if (target is Unit && Dist(u, target) < 2.2f) StepTowards(u, target.X, target.Z, dt);
                else { u.PathFails++; u.GoalKey = 0; u.RepathTimer = 0.5f; }
                if (u.PathFails > 6 && (u.Order == Order.Attack || u.Order == Order.AttackMove))
                {
                    if (u.Order == Order.Attack) Stop(u);
                    else { u.TargetId = 0; u.PathFails = 0; u.AcquireTimer = 1.5f; }
                }
            }
            return false;
        }

        bool Follow(Unit u, float dt)
        {
            while (u.PathIndex < u.Path.Count)
            {
                var p = u.Path[u.PathIndex];
                if (Dist(u.X, u.Z, p.X, p.Z) < 0.12f) { u.PathIndex++; continue; }
                if (!StepTowards(u, p.X, p.Z, dt)) { u.GoalKey = 0; u.Path.Clear(); u.PathIndex = 0; return false; }
                return false;
            }
            return true;
        }

        public bool NearTrees(float x, float z)
        {
            int cx = (int)Math.Floor(x), cy = (int)Math.Floor(z);
            for (int j = cy - 2; j <= cy + 2; j++)
                for (int i = cx - 2; i <= cx + 2; i++)
                {
                    if (!Map.InBounds(i, j)) continue;
                    var n = Get(Map.Occupant[Map.Index(i, j)]) as ResourceNode;
                    if (n != null && n.Kind == ResKind.Wood) return true;
                }
            return false;
        }

        /// <summary>One step in a straight line. Returns false if a building or tree is in the way.</summary>
        bool StepTowards(Unit u, float x, float z, float dt)
        {
            float d = Dist(u.X, u.Z, x, z);
            if (d < 0.001f) return true;
            float speed = u.Def.Speed * (u.Type == UnitType.YakkhaWarrior && NearTrees(u.X, u.Z) ? Defs.ForestSpeed : u.Wandering ? Defs.AnimalCalmSpeed : 1f) * (!u.Def.Animal && Map.Tiles[Map.Index((int)u.X, (int)u.Z)] == Ground.Road ? Defs.RoadSpeed : 1f) * (u.Sick != Ill.None ? 0.75f : 1f);
            float step = Math.Min(d, speed * dt);
            float nx = u.X + (x - u.X) / d * step, nz = u.Z + (z - u.Z) / d * step;
            if (!Map.WalkableAt(nx, nz, u.Owner) && Map.WalkableAt(u.X, u.Z, u.Owner)) return false;
            u.FaceX = (x - u.X) / d; u.FaceZ = (z - u.Z) / d;
            u.X = nx; u.Z = nz;
            u.Moving = true;
            return true;
        }

        /// <summary>Gently pushes overlapping units apart. Working villagers hold their place.</summary>
        void Separate(float dt)
        {
            for (int i = 0; i < Units.Count; i++)
            {
                var a = Units[i];
                if (a.Dead || a.Tower != 0 || a.Type == UnitType.Ghost || a.Type == UnitType.Yakadura) continue;
                for (int j = i + 1; j < Units.Count; j++)
                {
                    var b = Units[j];
                    if (b.Dead || b.Tower != 0 || b.Type == UnitType.Ghost || b.Type == UnitType.Yakadura) continue;
                    float min = a.Def.Radius + b.Def.Radius + 0.05f;
                    float dx = b.X - a.X, dz = b.Z - a.Z;
                    if (Math.Abs(dx) >= min || Math.Abs(dz) >= min) continue;
                    float d = (float)Math.Sqrt(dx * dx + dz * dz);
                    if (d >= min) continue;
                    if (d < 0.01f)
                    {
                        double angle = (a.Id * 31 + b.Id * 17) % 360 * Math.PI / 180;
                        dx = (float)Math.Cos(angle); dz = (float)Math.Sin(angle); d = 1f;
                    }
                    float push = Math.Min((min - Math.Min(d, min)) * 0.5f + 0.005f, 1.1f * dt);
                    Nudge(a, -dx / d * push, -dz / d * push);
                    Nudge(b, dx / d * push, dz / d * push);
                }
            }
        }

        void Nudge(Unit u, float dx, float dz)
        {
            if (u.Working && u.IsWorker) return;
            if (Map.WalkableAt(u.X + dx, u.Z + dz, u.Owner)) { u.X += dx; u.Z += dz; }
        }
    }
}
