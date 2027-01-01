using System;

namespace Lakpura.Sim
{
    // Wild animals, and the villagers who hunt them. Deer run when hurt or crowded; boar turn on whoever hurt them.
    public partial class Simulation
    {
        readonly Random dice = new Random(11);

        public static bool IsAnimal(Entity e) { var u = e as Unit; return u != null && u.Def.Animal; }

        // ---------------------------------------------------------------- Animals

        void UpdateAnimal(Unit u, float dt)
        {
            if (u.Fright > 0) u.Fright -= dt;
            switch (u.Order)
            {
                case Order.Attack:
                    var foe = Get(u.TargetId) as Unit;
                    if (foe == null || foe.VeilTime > 0 || Dist(u.X, u.Z, u.PostX, u.PostZ) > Defs.AnimalLeash) { GoHome(u); return; }
                    Fight(u, foe, dt);
                    return;
                case Order.Move:
                    if (GoTo(u, dt)) Rest(u); else Startle(u);
                    return;
                default:
                    if (!Map.WalkableAt(u.X, u.Z)) { int tx, ty; if (Map.NearestWalkable(u.X, u.Z, out tx, out ty)) Walk(u, tx + 0.5f, ty + 0.5f); return; } // something was built here
                    Startle(u);
                    if (u.Order == Order.Idle && u.AcquireTimer <= 0) Wander(u);
                    return;
            }
        }

        void Rest(Unit u) { SetOrder(u, Order.Idle, 0); u.Fright = 0; u.AcquireTimer = 2f + (float)dice.NextDouble() * 6f; }

        static void Walk(Unit u, float x, float z) { SetOrder(u, Order.Move, 0); u.DestX = x; u.DestZ = z; }

        void GoHome(Unit u) { Walk(u, u.PostX, u.PostZ); u.Fright = Defs.AnimalFright; }

        void Wander(Unit u)
        {
            for (int i = 0; i < 6; i++)
            {
                double a = dice.NextDouble() * Math.PI * 2, r = dice.NextDouble() * Defs.AnimalRoam;
                float x = u.PostX + (float)(Math.Cos(a) * r), z = u.PostZ + (float)(Math.Sin(a) * r);
                if (Map.WalkableAt(x, z)) { Walk(u, x, z); return; }
            }
            u.AcquireTimer = 3f;
        }

        /// <summary>Timid animals move off when people come too close.</summary>
        void Startle(Unit u)
        {
            if (!u.Def.Timid || u.Fright > 0 || u.RepathTimer > 0) return;
            u.RepathTimer = 0.4f;
            foreach (var o in Units)
                if (!o.Dead && o.Owner != Wild && o.VeilTime <= 0 && Dist(u, o) < Defs.AnimalShy) { Flee(u, o.X, o.Z); return; }
        }

        /// <summary>Runs to the best place a few steps away: far from the danger, but not too far from home.</summary>
        void Flee(Unit u, float fromX, float fromZ)
        {
            float bestScore = float.MinValue, bx = u.PostX, bz = u.PostZ;
            double turn = dice.NextDouble();
            for (int i = 0; i < 12; i++)
            {
                double a = (i + turn) * Math.PI / 6;
                float x = u.X + (float)Math.Cos(a) * 4f, z = u.Z + (float)Math.Sin(a) * 4f;
                if (!Map.WalkableAt(x, z) || !Map.WalkableAt((x + u.X) * 0.5f, (z + u.Z) * 0.5f)) continue;
                float score = Dist(x, z, fromX, fromZ) - Math.Max(0f, Dist(x, z, u.PostX, u.PostZ) - 5f);
                if (score > bestScore) { bestScore = score; bx = x; bz = z; }
            }
            Walk(u, bx, bz);
            u.Fright = Defs.AnimalFright;
        }

        /// <summary>It was hurt and lived.</summary>
        void Provoke(Unit u, Entity source)
        {
            var by = source as Unit;
            if (!u.Def.Timid && by != null)
            {
                if (u.Order != Order.Attack) SetOrder(u, Order.Attack, by.Id); // stays with the first one
                return;
            }
            if (source != null) Flee(u, source.X, source.Z); else Flee(u, u.X + 0.1f, u.Z);
        }

        /// <summary>Leaves its meat on the ground, and its hunters start on that.</summary>
        void AnimalDied(Unit u)
        {
            Emit(EventKind.UnitDied, u);
            int x, y;
            if (!MeatSpot(u.X, u.Z, out x, out y)) return;
            var meat = SpawnNode(ResKind.Food, x, y, u.Def.Meat);
            Map.Occupy(x, y, 1, meat.Id, false); // people can step over it
            meat.Carcass = u.Type;
            meat.FaceX = u.FaceX; meat.FaceZ = u.FaceZ;
            foreach (var h in Units)
                if (!h.Dead && h.Order == Order.Hunt && h.TargetId == u.Id) SetOrder(h, Order.Gather, meat.Id);
        }

        bool MeatSpot(float px, float pz, out int x, out int y)
        {
            int cx = (int)Math.Floor(px), cy = (int)Math.Floor(pz);
            for (int ring = 0; ring < 6; ring++)
                for (y = cy - ring; y <= cy + ring; y++)
                    for (x = cx - ring; x <= cx + ring; x++)
                        if (Math.Max(Math.Abs(x - cx), Math.Abs(y - cy)) == ring && Map.Walkable(x, y) && Map.Buildable(x, y)) return true;
            x = y = 0;
            return false;
        }

        // ---------------------------------------------------------------- Hunters

        void UpdateHunt(Unit u, float dt)
        {
            var prey = Get(u.TargetId) as Unit;
            if (prey == null || !prey.Def.Animal || HiddenFrom(u.Owner, prey) || u.PathFails > 4)
            {
                if (u.PathFails > 4 || !NextPrey(u)) Stop(u);
                return;
            }
            if (!Approach(u, prey, Defs.HuntRange, dt)) return;
            Face(u, prey);
            u.Working = true;
            if (u.Cooldown > 0) return;
            u.Cooldown = Defs.HuntCooldown;
            Shoot(u, prey, Defs.HuntDamage);
        }

        /// <summary>Deer hunters go on to the next deer by themselves. Boar are too dangerous for that.</summary>
        bool NextPrey(Unit u)
        {
            if (u.Prey == 0 || !Defs.Of(u.Prey).Timid || u.GatherKind != ResKind.Food) return false;
            var prey = FindPrey(u, u.Prey, Defs.NextPreyRange);
            if (prey == null) return false;
            SetOrder(u, Order.Hunt, prey.Id);
            return true;
        }

        public Unit FindPrey(Unit u, UnitType type, float range)
        {
            Unit best = null;
            foreach (var o in Units)
            {
                if (o.Dead || o.Type != type || HiddenFrom(u.Owner, o)) continue;
                float d = Dist(u, o);
                if (d < range) { range = d; best = o; }
            }
            return best;
        }
    }
}
