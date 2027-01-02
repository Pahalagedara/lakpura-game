using System;
using System.Collections.Generic;
using UnityEngine;
using static Lakpura.Joint;

namespace Lakpura
{
    public enum Joint { None, Body, Head, ArmTool, ArmFree, Tool, String, LegA, LegB, FrontL, FrontR, BackL, BackR, Tail, JawUp, JawLow, Trunk, EarL, EarR, Cape, Skirt, Rider, RiderHead, Count }
    public enum Extras { None, Load, Bow }

    /// <summary>Degrees. Swing above 0 takes an arm or leg forward, and a head or body up and back.</summary>
    public struct Turn
    {
        public float Swing, Yaw, Roll, Up, Forward;
        public bool Ride;
        public Turn(float swing, float yaw = 0, float up = 0, float forward = 0, float roll = 0, bool ride = false) { Swing = swing; Yaw = yaw; Up = up; Forward = forward; Roll = roll; Ride = ride; }
    }

    public class Pose
    {
        readonly Turn[] turns = new Turn[(int)Joint.Count];
        public float TailBend, TailAt, TrunkCurl, TrunkSide, Draw;
        public bool Arrow;
        public Turn this[Joint j] { get { return turns[(int)j]; } set { turns[(int)j] = value; } }
    }

    public class Rig
    {
        public class Hinge { public Vector3 Pivot; public Joint Parent; }

        public readonly Hinge[] Joints = new Hinge[(int)Joint.Count];
        public readonly Joint[] Pieces;
        public Func<Clip, float, Pose> Pose;
        public Extras Extras;
        /// <summary>Where in the working or fighting movement the blow lands.</summary>
        public float Strike = Rigs.Blow;
        /// <summary>Tiles covered by one round of steps.</summary>
        public float Walk = 0.96f, Run = 0.96f;
        /// <summary>Runs whenever it moves in a battle.</summary>
        public bool Gallops;
        /// <summary>In a cut scene its steps fit the ground it covers, and it begins and ends standing with its head up.</summary>
        public bool Paced;
        /// <summary>Where an elephant's trunk starts, and how long it is.</summary>
        public float TrunkTop = 1f, TrunkFront = 0.97f, TrunkLength = 0.9f;
        public float StandSeconds = 2.5f;
        public int StandFrames = 24;

        public Rig(int pieces) { Pieces = new Joint[pieces]; }

        public Rig Add(Joint j, Joint parent, float x, float y, float z, params int[] pieces)
        {
            Joints[(int)j] = new Hinge { Pivot = new Vector3(x, y, z), Parent = parent };
            foreach (int p in pieces) Pieces[p] = j;
            return this;
        }
    }

    /// <summary>
    /// Which piece of a model hangs on which joint, and how each kind moves. Pieces are numbered from the lowest up,
    /// then from x = -1 to 1 in the model file, then from back to front.
    /// </summary>
    public static partial class Rigs
    {
        public const float Blow = 0.60f;

        public static Rig Of(string model)
        {
            if (model == "Deer_Doe") return Doe();
            if (ChampionFrames.All.ContainsKey(model)) return Warrior(model);
            switch (model.Replace("_Blue", "").Replace("_Red", ""))
            {
                case "Villager": return Villager();
                case "Spearman": return Spearman();
                case "Swordsman": return Swordsman();
                case "Archer": return Archer();
                case "YakkhaWarrior": return YakkhaWarrior();
                case "Hero_Vijaya": return Vijaya();
                case "Hero_Kuveni": return Kuveni();
                case "Hero_Pandukabhaya": return Pandukabhaya();
                case "Hero_Tissa": return Tissa();
                case "Hero_Dutugemunu": return Dutugemunu();
                case "Hero_Elara": return Elara();
                case "Hero_Kandula": return Kandula();
                case "Hero_DutugemunuMounted": return DutugemunuMounted();
                case "Hero_ElaraMounted": return ElaraMounted();
                case "Monk": return Monk();
                case "SaplingBearers": return SaplingBearers();
                case "Horseman": return Horseman();
                case "WarElephant": return WarElephant();
                case "Cow_White":
                case "Cow_Brown": return Cow();
                case "Deer": return Deer();
                case "Boar": return Boar();
                case "Leopard": return Leopard();
                case "Crocodile": return Crocodile();
                case "WildElephant": return WildElephant();
                default: return null;
            }
        }

        static float S(float t) { return Mathf.Sin(t * Mathf.PI * 2f); }
        static float C(float t) { return Mathf.Cos(t * Mathf.PI * 2f); }
        static float Ease(float t) { return Mathf.SmoothStep(0, 1, t); }
        /// <summary>1 when drawn back for the blow, 0 when it has landed.</summary>
        static float Lift(float t) { return t < 0.48f ? Ease(t / 0.45f) : 1 - Ease((t - 0.48f) / (Blow - 0.48f)); }
        /// <summary>1 when the blow lands, and then back to rest.</summary>
        static float Hit(float t) { return t < Blow ? Ease((t - 0.48f) / (Blow - 0.48f)) : 1 - Ease((t - Blow) / 0.34f); }

        // ---------------------------------------------------------------- People

        static Rig Person(int pieces, int[] tool, int[] free, int[] body, int[] head)
        {
            return new Rig(pieces).Add(Body, None, 0, 0.30f, 0, body).Add(Head, Body, 0, 0.69f, 0, head)
                .Add(ArmTool, Body, -0.18f, 0.65f, 0, tool).Add(ArmFree, Body, 0.18f, 0.65f, 0, free)
                .Add(LegB, None, -0.09f, 0.30f, 0, 0).Add(LegA, None, 0.09f, 0.30f, 0, 1);
        }

        static Pose Steps(float t, float swing, float bow, float up, float twist)
        {
            var p = new Pose();
            p[LegA] = new Turn(swing * S(t)); p[LegB] = new Turn(-swing * S(t));
            p[Body] = new Turn(-bow, twist * S(t), up * Mathf.Abs(C(t)));
            return p;
        }

        static Rig Villager()
        {
            var r = Person(12, new[] { 7 }, new[] { 4 }, new[] { 2, 5, 6 }, new[] { 8, 10, 11 }).Add(Tool, ArmTool, -0.20f, 0.55f, 0.20f, 3, 9);
            r.Extras = Extras.Load;
            r.Strike = 0.70f;
            r.Pose = (clip, t) =>
            {
                float s = S(t);
                Pose p;
                if (clip == Clip.Stand)
                {
                    p = new Pose();
                    p[Body] = new Turn(-1.2f * s, 0, 0.004f * s); p[Head] = new Turn(2 * s); p[ArmFree] = new Turn(3 * s); p[ArmTool] = new Turn(2 * s);
                }
                else if (clip == Clip.Work)
                {
                    // A slow lift, a fast stroke, a short rest
                    float a = t < 0.55f ? Ease(t / 0.55f) : 1 - Ease((t - 0.55f) / 0.15f);
                    p = new Pose();
                    p[LegA] = new Turn(14); p[LegB] = new Turn(-14);
                    p[Body] = new Turn(-18 + 24 * a, -10 * a); p[Head] = new Turn(8 - 10 * a); p[ArmFree] = new Turn(10 + 35 * a); p[ArmTool] = new Turn(-25 + 110 * a);
                }
                else if (clip >= Clip.CarryFood)
                {
                    p = Steps(t, 38, -5, 0.02f, 0);
                    p[Head] = new Turn(-4); p[ArmFree] = new Turn(62); p[ArmTool] = new Turn(18);
                }
                else
                {
                    p = Steps(t, 44, 5, 0.03f, 6);
                    p[Head] = new Turn(2); p[ArmFree] = new Turn(-32 * s); p[ArmTool] = new Turn(10 * s);
                }
                return p;
            };
            return r;
        }

        static Rig Spearman()
        {
            var r = Person(11, new[] { 7 }, new int[0], new[] { 3, 4, 5, 6 }, new[] { 8, 9 }).Add(Tool, ArmTool, -0.25f, 0.52f, 0.17f, 2, 10);
            r.Pose = (clip, t) =>
            {
                float s = S(t);
                var p = new Pose();
                if (clip == Clip.Stand)
                {
                    p[Body] = new Turn(-1.2f * s, 0, 0.004f * s); p[Head] = new Turn(2 * s, -10 * s); p[ArmTool] = new Turn(2 * s); p[Tool] = new Turn(-2 * s);
                }
                else if (clip == Clip.Work)
                {
                    // The spear stays level while the arm thrusts it
                    float b = Lift(t), h = Hit(t), arm = 8 - 45 * b + 38 * h, bow = 4 - 6 * b + 14 * h, yaw = 14 * b - 16 * h;
                    p[LegA] = new Turn(20 + 10 * h); p[LegB] = new Turn(-20 - 8 * h);
                    p[Body] = new Turn(-bow, yaw, 0, -0.03f * b + 0.10f * h); p[Head] = new Turn(bow * 0.6f, -yaw);
                    p[ArmTool] = new Turn(arm); p[Tool] = new Turn(-(84 + arm - bow), -yaw);
                }
                else
                {
                    p = Steps(t, 44, 5, 0.03f, -5);
                    p[Head] = new Turn(3); p[ArmTool] = new Turn(8 * s); p[Tool] = new Turn(-10 - 8 * s);
                }
                return p;
            };
            return r;
        }

        static Rig Swordsman()
        {
            var r = Person(12, new[] { 7 }, new[] { 3, 6, 8 }, new[] { 2, 4 }, new[] { 10, 11 }).Add(Tool, ArmTool, -0.25f, 0.50f, 0.19f, 5, 9);
            r.Pose = (clip, t) =>
            {
                float s = S(t);
                var p = new Pose();
                if (clip == Clip.Stand)
                {
                    p[Body] = new Turn(-1.2f * s, 0, 0.004f * s); p[Head] = new Turn(2 * s, 10 * s); p[ArmTool] = new Turn(2 * s); p[ArmFree] = new Turn(3 * s);
                }
                else if (clip == Clip.Work)
                {
                    float b = Lift(t), h = Hit(t);
                    p[LegA] = new Turn(18 + 8 * h); p[LegB] = new Turn(-18 - 6 * h);
                    p[Body] = new Turn(5 * b - 16 * h, -16 * b + 20 * h, 0, 0.06f * h); p[Head] = new Turn(8 * h, 14 * b - 18 * h);
                    p[ArmTool] = new Turn(100 * b + 22 * h); p[Tool] = new Turn(35 * b - 62 * h); p[ArmFree] = new Turn(18 * b - 10 * h);
                }
                else
                {
                    p = Steps(t, 44, 5, 0.03f, -5);
                    p[Head] = new Turn(3); p[ArmTool] = new Turn(14 * s); p[ArmFree] = new Turn(-8 * s);
                }
                return p;
            };
            return r;
        }

        static Rig Archer()
        {
            var r = Person(12, new[] { 7 }, new[] { 3, 8, 9 }, new[] { 2, 5, 6 }, new[] { 10, 11 });
            r.Pieces[4] = Joint.String;
            r.Extras = Extras.Bow;
            r.Pose = (clip, t) =>
            {
                float s = S(t);
                var p = new Pose();
                if (clip == Clip.Stand)
                {
                    p[Body] = new Turn(-1.2f * s, 0, 0.004f * s); p[Head] = new Turn(2 * s, 14 * s); p[ArmFree] = new Turn(-20 + 2 * s); p[ArmTool] = new Turn(-30 + 2 * s);
                }
                else if (clip == Clip.Work)
                {
                    float d = t < Blow ? Ease((t - 0.12f) / 0.38f) : 0, aim = t < 0.12f ? Ease(t / 0.12f) : t < 0.85f ? 1 : 1 - Ease((t - 0.85f) / 0.15f);
                    p[LegA] = new Turn(16 * aim); p[LegB] = new Turn(-14 * aim);
                    p[Body] = new Turn(2 * d, -8 * aim); p[Head] = new Turn(0, 6 * aim);
                    p[ArmFree] = new Turn(8 * aim, -22 * aim); p[ArmTool] = new Turn(4 * aim, 10 * aim, 0, -0.13f * d);
                    p.Draw = d;
                    p.Arrow = t > 0.06f && t < Blow;
                }
                else
                {
                    p = Steps(t, 44, 5, 0.03f, -4);
                    p[Head] = new Turn(3); p[ArmTool] = new Turn(-10 * s); p[ArmFree] = new Turn(-24 + 6 * s);
                }
                return p;
            };
            return r;
        }

        static Rig YakkhaWarrior()
        {
            var r = Person(18, new[] { 7 }, new[] { 3, 5, 8 }, new[] { 2, 6, 9 }, new[] { 10, 11, 12, 13, 14, 15, 16, 17 }).Add(Tool, ArmTool, -0.25f, 0.50f, 0.18f, 4);
            r.Walk = 1f; r.StandSeconds = 4; r.StandFrames = 32;
            r.Pose = (clip, t) =>
            {
                float s = S(t);
                var p = new Pose();
                if (clip == Clip.Stand)
                {
                    p[LegA] = new Turn(9); p[LegB] = new Turn(-9);
                    p[Body] = new Turn(-5 - 1.5f * s, 0, 0.004f * s); p[Head] = new Turn(4 + 2 * s, 22 * s);
                    p[ArmTool] = new Turn(6 + 4 * s); p[Tool] = new Turn(5 * S(2 * t)); p[ArmFree] = new Turn(4 * s);
                }
                else if (clip == Clip.Dance)
                {
                    float q = S(2 * t);
                    p[LegA] = new Turn(46 * Mathf.Max(0, q)); p[LegB] = new Turn(46 * Mathf.Max(0, -q));
                    p[Body] = new Turn(-10 * C(t), 24 * s, 0.10f * Mathf.Abs(q)); p[Head] = new Turn(12 * C(t), -18 * s);
                    p[ArmTool] = new Turn(95 + 30 * q); p[Tool] = new Turn(-20 * C(2 * t)); p[ArmFree] = new Turn(60 - 35 * q);
                }
                else if (clip == Clip.Work)
                {
                    float b = Lift(t), h = Hit(t), jump = t > 0.4f && t < Blow ? 0.05f * Mathf.Sin(Mathf.PI * Ease((t - 0.4f) / 0.2f)) : 0;
                    p[LegA] = new Turn(24 + 10 * h); p[LegB] = new Turn(-24 - 8 * h);
                    p[Body] = new Turn(8 * b - 24 * h, -26 * b + 30 * h, jump, -0.03f * b + 0.10f * h); p[Head] = new Turn(10 * h, 24 * b - 26 * h);
                    p[ArmTool] = new Turn(125 * b + 18 * h); p[Tool] = new Turn(30 * b - 70 * h); p[ArmFree] = new Turn(-20 * b + 24 * h);
                }
                else
                {
                    p = Steps(t, 48, 12, 0.045f, -9); // low and springy
                    p[Head] = new Turn(9, 7 * s); p[ArmTool] = new Turn(16 * s); p[ArmFree] = new Turn(-14 * s);
                }
                return p;
            };
            return r;
        }

        static Rig Vijaya() { return SwordAndCape(Person(14, new[] { 10 }, new[] { 5 }, new[] { 3, 4, 6, 8 }, new[] { 11, 12, 13 })); }

        static Rig Pandukabhaya() { return SwordAndCape(Person(16, new[] { 10 }, new[] { 5 }, new[] { 3, 4, 6, 8, 11 }, new[] { 12, 13, 14, 15 })); }

        static Rig Tissa() { return SwordAndCape(Person(17, new[] { 10 }, new[] { 5 }, new[] { 3, 4, 6, 8, 11 }, new[] { 12, 13, 14, 15, 16 })); }

        static Rig Elara()
        {
            return SwordAndCape(Person(33, new[] { 16, 17, 20 }, new[] { 10, 11, 18 }, new[] { 4, 5, 6, 7, 8, 9, 12, 14 }, new[] { 19, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31, 32 }),
                new[] { 13, 15 }, new[] { 2, 3 });
        }

        /// <summary>Fights like a spearman, in a cape.</summary>
        static Rig Dutugemunu()
        {
            var r = new Rig(35).Add(Body, None, 0, 0.30f, 0, 7, 8, 9, 12, 13, 16, 17, 18).Add(Head, Body, 0, 0.69f, 0, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30)
                .Add(ArmTool, Body, -0.18f, 0.65f, 0, 14, 15).Add(ArmFree, Body, 0.18f, 0.65f, 0, 10, 11).Add(Tool, ArmTool, -0.25f, 0.52f, 0.17f, 2, 31, 32, 33, 34)
                .Add(LegB, None, -0.09f, 0.30f, 0, 0, 3).Add(LegA, None, 0.09f, 0.30f, 0, 1, 4).Add(Cape, Body, 0, 0.67f, -0.12f, 5, 6);
            var spear = Spearman().Pose;
            r.StandSeconds = 3.5f; r.StandFrames = 32;
            r.Pose = (clip, t) =>
            {
                float s = S(t);
                var p = spear(clip, t);
                if (clip == Clip.Stand) { p[ArmFree] = new Turn(-4 + 3 * s); p[Cape] = new Turn(-3 - 3 * S(t - 0.15f)); }
                else if (clip == Clip.Work) { float b = Lift(t), h = Hit(t); p[ArmFree] = new Turn(20 * b - 30 * h); var tool = p[Tool]; tool.Forward = -0.2f; p[Tool] = tool; /* the long spear slides back through the hand */ p[Cape] = new Turn(-8 - 8 * b - 28 * h, -6 * b + 8 * h); }
                else { p[ArmFree] = new Turn(-26 * s); p[Cape] = new Turn(-18 - 6 * S(2 * t), 4 * s); }
                return p;
            };
            return r;
        }

        /// <summary>Walks calmly, with both hands on the bowl.</summary>
        static Rig Monk()
        {
            var r = new Rig(9).Add(Body, None, 0, 0.46f, 0, 3, 4, 5, 6, 7).Add(Skirt, None, 0, 0.46f, 0, 2).Add(Head, Body, 0, 0.69f, 0, 8)
                .Add(LegB, None, -0.08f, 0.30f, 0, 0).Add(LegA, None, 0.08f, 0.30f, 0, 1);
            r.Walk = 0.8f; r.StandSeconds = 4f; r.StandFrames = 32;
            r.Pose = (clip, t) =>
            {
                float s = S(t);
                if (clip == Clip.Stand || clip == Clip.Work)
                {
                    var p = new Pose();
                    p[Body] = new Turn(-1.5f - s, 0, 0.004f * s); p[Head] = new Turn(-3 + 2 * s, 8 * s);
                    return p;
                }
                var q = Steps(t, 24, 2, 0.015f, 2);
                q[Skirt] = new Turn(0, 5 * s, roll: 1.5f * s); q[Head] = new Turn(-3);
                return q;
            };
            return r;
        }

        /// <summary>Two people who carry the sapling between them, in step so that it stays level.</summary>
        static Rig SaplingBearers()
        {
            var r = new Rig(34).Add(BackL, None, -0.09f, 0.30f, -0.72f, 0).Add(FrontL, None, -0.09f, 0.30f, 0.72f, 1).Add(BackR, None, 0.09f, 0.30f, -0.72f, 2).Add(FrontR, None, 0.09f, 0.30f, 0.72f, 3)
                .Add(Body, None, 0, 0.30f, 0, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31, 32, 33);
            r.Walk = 0.8f; r.StandSeconds = 3.5f;
            r.Pose = (clip, t) =>
            {
                float s = S(t);
                var p = new Pose();
                if (clip == Clip.Stand || clip == Clip.Work) { p[Body] = new Turn(0, 0, 0.004f * s); return p; }
                p[FrontL] = p[BackR] = new Turn(32 * s); p[FrontR] = p[BackL] = new Turn(-32 * s);
                p[Body] = new Turn(0, 0, 0.02f * Mathf.Abs(C(t)), roll: 1.2f * s);
                return p;
            };
            return r;
        }

        static Rig SwordAndCape(Rig r) { return SwordAndCape(r, new[] { 7, 9 }, new[] { 2 }); }

        static Rig SwordAndCape(Rig r, int[] sword, int[] cape)
        {
            r.Add(Tool, ArmTool, -0.25f, 0.49f, 0.20f, sword).Add(Cape, Body, 0, 0.67f, -0.12f, cape);
            r.StandSeconds = 3.5f; r.StandFrames = 32;
            r.Pose = (clip, t) =>
            {
                float s = S(t);
                var p = new Pose();
                if (clip == Clip.Stand)
                {
                    p[Body] = new Turn(1.5f - 1.2f * s, 0, 0.004f * s); p[Head] = new Turn(2 * s, 12 * s);
                    p[ArmTool] = new Turn(2 * s); p[ArmFree] = new Turn(-4 + 3 * s); p[Cape] = new Turn(-4 - 3 * S(t - 0.15f));
                }
                else if (clip == Clip.Work)
                {
                    float b = Lift(t), h = Hit(t);
                    p[LegA] = new Turn(20 + 10 * h); p[LegB] = new Turn(-20 - 8 * h);
                    p[Body] = new Turn(5 * b - 15 * h, -22 * b + 30 * h, 0, 0.09f * h); p[Head] = new Turn(7 * h, 18 * b - 26 * h);
                    p[ArmTool] = new Turn(95 * b + 28 * h, -20 * b + 24 * h); p[Tool] = new Turn(35 * b - 58 * h); p[ArmFree] = new Turn(24 * b - 34 * h);
                    p[Cape] = new Turn(-8 - 10 * b - 30 * h, -8 * b + 10 * h);
                }
                else
                {
                    p = Steps(t, 42, 3, 0.028f, -5);
                    p[Head] = new Turn(3); p[ArmTool] = new Turn(10 * s); p[ArmFree] = new Turn(-26 * s); p[Cape] = new Turn(-20 - 6 * S(2 * t), 4 * s);
                }
                return p;
            };
            return r;
        }

        /// <summary>Her feet are hidden, so the skirt swings instead. The cape is her hair.</summary>
        static Rig Kuveni(int pieces = 12)
        {
            var r = new Rig(pieces).Add(Body, None, 0, 0.44f, 0, 4, 5).Add(Skirt, None, 0, 0.44f, 0, 0).Add(Head, Body, 0, 0.69f, 0, 7, 8, 9, 10).Add(Cape, Head, 0, 0.84f, -0.11f, 2)
                .Add(ArmTool, Body, -0.16f, 0.65f, 0, 6).Add(Tool, ArmTool, -0.23f, 0.57f, 0.19f, 1, 11).Add(ArmFree, Body, 0.17f, 0.65f, 0, 3);
            r.Walk = 1.2f; r.StandSeconds = 3.5f; r.StandFrames = 32;
            r.Pose = (clip, t) =>
            {
                float s = S(t);
                var p = new Pose();
                if (clip == Clip.Stand)
                {
                    p[Skirt] = new Turn(0, roll: 0.8f * s); p[Body] = new Turn(-1.2f * s, 0, 0.004f * s, 0, -1.5f * s); p[Head] = new Turn(2 * s, 14 * s);
                    p[ArmTool] = new Turn(2 * s); p[Tool] = new Turn(-2 * s); p[ArmFree] = new Turn(4 * s); p[Cape] = new Turn(-2 - 3 * S(t - 0.15f), -5 * s);
                }
                else if (clip == Clip.Work)
                {
                    float b = Lift(t), h = Hit(t);
                    p[Skirt] = new Turn(3 * b - 7 * h, -10 * b + 12 * h); p[Body] = new Turn(5 * b - 13 * h, -14 * b + 18 * h, 0, 0.07f * h); p[Head] = new Turn(6 * h, 12 * b - 16 * h);
                    p[ArmTool] = new Turn(70 * b + 34 * h); p[Tool] = new Turn(-52 * b - 74 * h); p[ArmFree] = new Turn(-25 * b + 50 * h); p[Cape] = new Turn(-6 - 22 * h, 14 * b - 16 * h);
                }
                else
                {
                    p[Skirt] = new Turn(-4, 13 * s, 0, 0, 4 * s); p[Body] = new Turn(-4, -6 * s, 0.018f * Mathf.Abs(C(t)), 0, -2 * s); p[Head] = new Turn(3);
                    p[ArmTool] = new Turn(7 * s); p[Tool] = new Turn(-5 - 7 * s); p[ArmFree] = new Turn(-24 * s); p[Cape] = new Turn(-12 - 5 * S(2 * t), 5 * s);
                }
                return p;
            };
            return r;
        }

        // ---------------------------------------------------------------- Riders

        static Rig Horseman(int pieces = 21)
        {
            var r = Legs(new Rig(pieces), 0.13f, 0.47f, -0.34f, 0.32f, new[] { 0 }, new[] { 1 }, new[] { 2 }, new[] { 3 })
                .Add(Body, None, 0, 0.47f, 0, 5, 8).Add(Head, Body, 0, 0.80f, 0.38f, 9, 12, 13, 16, 17).Add(Tail, Body, 0, 0.76f, -0.44f, 4)
                .Add(Rider, Body, 0, 0.90f, 0, 6, 7, 10, 14).Add(RiderHead, Rider, 0, 1.23f, 0, 19, 20)
                .Add(ArmTool, Rider, -0.20f, 1.19f, 0, 15).Add(Tool, ArmTool, -0.27f, 1.03f, 0.16f, 11, 18);
            r.Gallops = true;
            r.Walk = 0.9f; r.Run = 1.7f; r.StandSeconds = 5; r.StandFrames = 64;
            r.Pose = (clip, t) =>
            {
                float s = S(t);
                Pose p;
                if (clip == Clip.Run)
                {
                    p = Gallop(t, 50);
                    var body = p[Body]; body.Swing = 6 * S(t + 0.25f); p[Body] = body;
                    p[Head] = new Turn(-10 - 9 * S(t + 0.25f)); p[Tail] = new Turn(-48 - 8 * s, 6 * s);
                    p[Rider] = new Turn(-12 - 7 * S(t + 0.25f), 0, 0.03f * Mathf.Max(0, S(t + 0.1f))); p[RiderHead] = new Turn(9); p[Tool] = new Turn(-4 + 4 * s);
                    return p;
                }
                if (clip == Clip.Walk)
                {
                    p = Trot(t, 28);
                    p[Head] = new Turn(-3 + 4 * S(2 * t)); p[Tail] = new Turn(0, 8 * s); p[Rider] = new Turn(-2 + 2 * S(2 * t)); p[Tool] = new Turn(3 * S(2 * t));
                    return p;
                }
                p = new Pose();
                if (clip != Clip.Work)
                {
                    float n = Ease((t - 0.55f) / 0.1f) * (1 - Ease((t - 0.85f) / 0.1f)); // now and then it scratches the ground
                    p[Head] = new Turn(-4 + 4 * s - 16 * n, 10 * s); p[Tail] = new Turn(0, 22 * S(3 * t)); p[FrontR] = new Turn(18 * n * (0.5f + 0.5f * S(6 * t)));
                    p[Body] = new Turn(0, 0, 0.003f * s); p[Rider] = new Turn(-1.2f * s); p[RiderHead] = new Turn(0, 14 * s);
                    return p;
                }
                float b = Lift(t), h = Hit(t); // the horse rises, and the spear comes down with it
                p[Body] = new Turn(12 * b - 3 * h, 0, 0.02f * b, -0.07f * b + 0.14f * h); p[Head] = new Turn(12 * b - 12 * h); p[Tail] = new Turn(-20 * (b + h));
                p[FrontL] = new Turn(40 * b + 14 * h, ride: true); p[FrontR] = new Turn(56 * b + 8 * h, ride: true); p[BackL] = new Turn(-6 * b - 16 * h); p[BackR] = new Turn(-4 * b - 20 * h);
                p[Rider] = new Turn(-8 * b - 12 * h, 12 * b - 14 * h); p[RiderHead] = new Turn(0, -12 * b + 14 * h);
                p[ArmTool] = new Turn(-20 * b + 30 * h, 0, 0, -0.05f * b + 0.14f * h); p[Tool] = new Turn(8 * b - 46 * h + 4, -12 * b + 14 * h);
                return p;
            };
            return r;
        }

        static Rig WarElephant()
        {
            var r = Legs(new Rig(21), 0.22f, 0.56f, -0.32f, 0.30f, new[] { 0 }, new[] { 1 }, new[] { 2 }, new[] { 3 })
                .Add(Body, None, 0, 0.56f, 0, 5, 7, 13, 16, 17, 18).Add(Head, Body, 0, 1.06f, 0.50f, 8, 9, 10)
                .Add(Trunk, Head, 0, 1f, 0.90f, 4, 6).Add(EarL, Head, -0.20f, 1.1f, 0.56f, 11).Add(EarR, Head, 0.20f, 1.1f, 0.56f, 12)
                .Add(Rider, Body, 0, 1.31f, 0, 15).Add(RiderHead, Rider, 0, 1.60f, 0, 19, 20).Add(Tool, Rider, -0.18f, 1.48f, 0.10f, 14);
            r.TrunkTop = 1.03f; r.TrunkFront = 0.92f; r.TrunkLength = 0.8f;
            r.Walk = 1.1f; r.StandSeconds = 5; r.StandFrames = 48;
            r.Pose = (clip, t) =>
            {
                float s = S(t);
                var p = ElephantPose(clip == Clip.Run ? Clip.Walk : clip, t);
                if (clip == Clip.Work)
                {
                    float b = Lift(t), h = Hit(t);
                    p[Rider] = new Turn(-4 * b - 12 * h); p[RiderHead] = new Turn(4 * h); p[Tool] = new Turn(12 * b - 58 * h, 0, 0, -0.05f * b + 0.16f * h);
                }
                else if (clip == Clip.Stand) { p[Rider] = new Turn(-1.5f * s, roll: -1.2f * s); p[RiderHead] = new Turn(0, 20 * s); }
                else { p[Rider] = new Turn(3 * S(2 * t), roll: -3 * s); p[RiderHead] = new Turn(0, roll: 2 * s); p[Tool] = new Turn(4 * S(2 * t)); }
                return p;
            };
            return r;
        }

        // ---------------------------------------------------------------- Animals

        static Rig Legs(Rig r, float x, float y, float back, float front, int[] bl, int[] fl, int[] br, int[] fr)
        {
            return r.Add(BackL, None, -x, y, back, bl).Add(FrontL, None, -x, y, front, fl).Add(BackR, None, x, y, back, br).Add(FrontR, None, x, y, front, fr);
        }

        static Pose Trot(float t, float swing)
        {
            var p = new Pose();
            p[FrontL] = p[BackR] = new Turn(swing * S(t)); p[FrontR] = p[BackL] = new Turn(-swing * S(t));
            p[Body] = new Turn(0, 0, 0.012f * Mathf.Abs(C(t)));
            return p;
        }

        static Pose Gallop(float t, float swing)
        {
            var p = new Pose(); // the front pair against the back pair
            p[FrontL] = new Turn(swing * S(t), ride: true); p[FrontR] = new Turn(swing * S(t + 0.12f), ride: true);
            p[BackL] = new Turn(-swing * S(t - 0.08f), ride: true); p[BackR] = new Turn(-swing * S(t + 0.04f), ride: true);
            p[Body] = new Turn(7 * S(t + 0.25f), 0, 0.05f * Mathf.Max(0, C(t)) + 0.01f);
            return p;
        }

        static Rig Deer()
        {
            var r = Legs(new Rig(33), 0.08f, 0.48f, -0.27f, 0.20f, new[] { 0, 4 }, new[] { 1, 5 }, new[] { 2, 6 }, new[] { 3, 7 })
                .Add(Body, None, 0, 0.48f, 0, 8, 9, 11, 12, 13, 14, 15, 16, 18, 19, 20, 21, 22, 23)
                .Add(Head, Body, 0, 0.60f, 0.20f, 17, 24, 25, 26, 27, 28, 29, 30, 31, 32).Add(Tail, Body, 0, 0.67f, -0.36f, 10);
            r.Walk = 0.85f; r.Run = 1.5f; r.StandSeconds = 6; r.StandFrames = 64;
            r.Pose = (clip, t) =>
            {
                Pose p;
                if (clip == Clip.Run) { p = Gallop(t, 48); p[Head] = new Turn(-4 - 8 * S(t + 0.25f)); p[Tail] = new Turn(-60); return p; }
                if (clip == Clip.Walk) { p = Trot(t, 26); p[Head] = new Turn(-4 + 3 * S(2 * t)); p[Tail] = new Turn(8 * S(2 * t)); return p; }
                float d = Ease(t / 0.14f) * (1 - Ease((t - 0.66f) / 0.14f)); // head down in the grass, then a look around
                p = new Pose();
                p[Head] = new Turn(-118 * d + (d > 0.9f ? 3 * S(6 * t) : 0), 18 * S(2 * t) * (1 - d)); p[Tail] = new Turn(0, 25 * S(5 * t));
                p[FrontL] = new Turn(9 * d); p[FrontR] = new Turn(-7 * d); p[Body] = new Turn(-3 * d);
                return p;
            };
            return r;
        }

        /// <summary>A deer without the pieces of the antlers.</summary>
        static Rig Doe()
        {
            var joints = ChampionFrames.All["Deer_Doe"].Joints;
            var deer = Deer();
            var r = Legs(new Rig(joints.Length), 0.08f, 0.48f, -0.27f, 0.20f, new int[0], new int[0], new int[0], new int[0])
                .Add(Body, None, 0, 0.48f, 0).Add(Head, Body, 0, 0.60f, 0.20f).Add(Tail, Body, 0, 0.67f, -0.36f);
            for (int i = 0; i < joints.Length; i++) r.Pieces[i] = (Joint)System.Enum.Parse(typeof(Joint), joints[i]);
            r.Walk = deer.Walk; r.Run = deer.Run; r.StandSeconds = deer.StandSeconds; r.StandFrames = deer.StandFrames; r.Pose = deer.Pose;
            return r;
        }

        /// <summary>Only seen in cut scenes so far.</summary>
        static Rig Cow()
        {
            var r = Legs(new Rig(19), 0.12f, 0.46f, -0.38f, 0.24f, new[] { 0, 4 }, new[] { 1, 5 }, new[] { 2, 6 }, new[] { 3, 7 })
                .Add(Body, None, 0, 0.46f, 0, 10, 14).Add(Head, Body, 0, 0.72f, 0.34f, 11, 12, 13, 17, 18).Add(Tail, Body, 0, 0.71f, -0.50f, 8, 9)
                .Add(EarL, Head, -0.09f, 0.85f, 0.54f, 15).Add(EarR, Head, 0.09f, 0.85f, 0.54f, 16);
            r.Paced = true;
            r.Walk = 0.72f; r.Run = 1.1f; r.StandSeconds = 8; r.StandFrames = 96;
            r.Pose = (clip, t) =>
            {
                Pose p;
                float flick;
                if (clip == Clip.Run || clip == Clip.Walk)
                {
                    p = Trot(t, clip == Clip.Run ? 34 : 22); // the head nods with the steps
                    p[Head] = new Turn(-6 + 4 * S(2 * t)); p[Tail] = new Turn(-4, roll: 12 * S(t));
                    flick = 5 * S(2 * t);
                }
                else
                {
                    float d = Ease((t - 0.10f) / 0.14f) * (1 - Ease((t - 0.64f) / 0.14f)); // grazes, then looks around and chews
                    float look = Mathf.Repeat(t - 0.78f, 1) / 0.32f, around = look < 1 ? S(look) : 0;
                    p = new Pose();
                    p[Head] = new Turn(-60 * d + 4 * d * S(8 * t), 14 * around * (1 - d), -0.12f * d, 0.05f * d); p[Body] = new Turn(-3 * d, 0, 0.004f * S(2 * t));
                    p[FrontL] = new Turn(8 * d); p[FrontR] = new Turn(-6 * d);
                    p[Tail] = new Turn(-5, roll: 24 * S(4 * t));
                    flick = 24 * Mathf.Max(0, S(6 * t)) * Mathf.Max(0, S(t + 0.1f));
                }
                p[EarL] = new Turn(0, roll: -flick); p[EarR] = new Turn(0, roll: flick);
                return p;
            };
            return r;
        }

        static Rig Boar()
        {
            var r = Legs(new Rig(14), 0.10f, 0.25f, -0.27f, 0.165f, new[] { 0 }, new[] { 1 }, new[] { 2 }, new[] { 3 })
                .Add(Body, None, 0, 0.25f, 0, 4, 12).Add(Head, Body, 0, 0.44f, 0.24f, 5, 6, 7, 9, 10, 11, 13).Add(Tail, Body, 0, 0.45f, -0.41f, 8);
            r.Walk = 0.5f; r.Run = 1f; r.StandSeconds = 4; r.StandFrames = 48;
            r.Pose = (clip, t) =>
            {
                Pose p;
                if (clip == Clip.Run) { p = Gallop(t, 52); p[Head] = new Turn(-8); p[Tail] = new Turn(0, 20 * S(2 * t)); return p; }
                if (clip == Clip.Walk) { p = Trot(t, 30); p[Head] = new Turn(-4 + 3 * S(2 * t)); p[Tail] = new Turn(0, 20 * S(2 * t)); return p; }
                p = new Pose();
                if (clip != Clip.Work) { p[Head] = new Turn(-20 - 7 * S(3 * t), 12 * S(t)); p[Tail] = new Turn(0, 30 * S(4 * t)); p[Body] = new Turn(0, 0, 0.003f * S(t)); return p; }
                float b = Lift(t), h = Hit(t); // the tusks go in low and come up
                p[Body] = new Turn(-5 * b + 8 * h, 0, 0, -0.07f * b + 0.16f * h); p[Head] = new Turn(-26 * b + 34 * h); p[Tail] = new Turn(-40 * h);
                p[FrontL] = new Turn(-10 * b + 26 * h); p[FrontR] = new Turn(-10 * b + 18 * h); p[BackL] = new Turn(8 * b - 24 * h); p[BackR] = new Turn(8 * b - 28 * h);
                return p;
            };
            return r;
        }

        static Rig Leopard()
        {
            var r = Legs(new Rig(36), 0.075f, 0.32f, -0.32f, 0.22f, new[] { 0 }, new[] { 1 }, new[] { 2 }, new[] { 3 })
                .Add(Body, None, 0, 0.32f, 0, 5, 6, 7, 8, 9, 10, 11, 13, 14, 15, 16, 17, 18, 19, 20, 23, 24, 25, 26, 27, 28, 29, 30, 31, 32)
                .Add(Head, Body, 0, 0.50f, 0.30f, 12, 21, 22, 33, 34, 35).Add(Tail, Body, 0, 0.44f, -0.41f, 4);
            r.Walk = 0.64f; r.Run = 1.4f; r.StandSeconds = 5; r.StandFrames = 48;
            r.Pose = (clip, t) =>
            {
                Pose p;
                if (clip == Clip.Run) { p = Gallop(t, 55); p[Head] = new Turn(-4 - 6 * S(t + 0.25f)); p[Tail] = new Turn(-25, 16 * S(t)); return p; }
                if (clip == Clip.Walk) { p = Trot(t, 30); p[Head] = new Turn(-6); p[Tail] = new Turn(0, 16 * S(t)); return p; }
                p = new Pose();
                if (clip != Clip.Work) { p[Head] = new Turn(3 * S(2 * t), 28 * S(t)); p[Tail] = new Turn(0, 26 * S(2 * t)); p[Body] = new Turn(0, 0, 0.004f * S(2 * t)); return p; }
                float b = Lift(t), h = Hit(t); // low first, then up with both paws
                p[Body] = new Turn(-6 * b + 16 * h, 0, -0.05f * b + 0.05f * h, -0.08f * b + 0.22f * h); p[Head] = new Turn(-10 * b - 14 * h); p[Tail] = new Turn(-35 * h, 20 * S(2 * t));
                p[FrontL] = new Turn(14 * b + 78 * h, ride: true); p[FrontR] = new Turn(10 * b + 58 * h, ride: true); p[BackL] = new Turn(18 * b - 34 * h); p[BackR] = new Turn(18 * b - 30 * h);
                return p;
            };
            return r;
        }

        static Rig Crocodile()
        {
            var r = new Rig(26).Add(Body, None, 0, 0.12f, 0, 4, 5, 10, 11, 13, 15, 18, 19, 20, 21, 22, 23, 24, 25).Add(Head, Body, 0, 0.16f, 0.46f, 7, 12, 14, 16, 17)
                .Add(JawUp, Head, 0, 0.15f, 0.60f, 8, 9).Add(JawLow, Head, 0, 0.10f, 0.60f, 6)
                .Add(BackL, Body, -0.13f, 0.13f, -0.32f, 0).Add(FrontL, Body, -0.13f, 0.13f, 0.26f, 1).Add(BackR, Body, 0.13f, 0.13f, -0.32f, 2).Add(FrontR, Body, 0.13f, 0.13f, 0.26f, 3);
            r.Walk = 0.5f; r.Run = 0.9f; r.StandSeconds = 5; r.StandFrames = 48;
            r.Pose = (clip, t) =>
            {
                var p = new Pose { TailAt = t };
                float s = S(t);
                if (clip == Clip.Work)
                {
                    float b = Lift(t), h = Hit(t); // wide open, and shut on the prey with a shake
                    p[Body] = new Turn(0, 0, 0.02f, -0.06f * b + 0.24f * h); p[Head] = new Turn(10 * b, 10 * h * S(4 * t)); p[JawUp] = new Turn(44 * b); p[JawLow] = new Turn(-10 * b);
                    p[FrontL] = p[BackL] = new Turn(0, 24 * h); p[FrontR] = p[BackR] = new Turn(0, -24 * h);
                    p.TailBend = 30;
                }
                else if (clip == Clip.Stand) { p[JawUp] = new Turn(12 + 4 * s); p[Head] = new Turn(0, 4 * s); p.TailBend = 9; }
                else
                {
                    float k = clip == Clip.Run ? 1.35f : 1;
                    p[Body] = new Turn(0, 5 * k * s, 0.02f); p[Head] = new Turn(0, -7 * k * s); p[JawUp] = new Turn(3);
                    p[FrontL] = p[FrontR] = new Turn(0, -28 * k * s); p[BackL] = p[BackR] = new Turn(0, 28 * k * s);
                    p.TailBend = 26 * k;
                }
                return p;
            };
            return r;
        }

        static Rig WildElephant()
        {
            var r = Legs(new Rig(19), 0.20f, 0.64f, -0.46f, 0.34f, new[] { 0, 2 }, new[] { 1, 3 }, new[] { 4, 6 }, new[] { 5, 7 })
                .Add(Body, None, 0, 0.64f, 0, 10).Add(Head, Body, 0, 1.10f, 0.52f, 11, 12, 13, 16, 17, 18).Add(Tail, Body, 0, 1f, -0.72f, 9)
                .Add(Trunk, Head, 0, 1f, 0.97f, 8).Add(EarL, Head, -0.24f, 1.1f, 0.46f, 14).Add(EarR, Head, 0.24f, 1.1f, 0.46f, 15);
            r.Walk = 1.04f; r.Run = 1.5f; r.StandSeconds = 5; r.StandFrames = 48;
            r.Pose = ElephantPose;
            return r;
        }

        /// <summary>The war elephant's shape, 12% larger and with nobody on it.</summary>
        static Rig Kandula()
        {
            var r = Legs(new Rig(37), 0.246f, 0.63f, -0.36f, 0.336f, new[] { 0, 4 }, new[] { 1, 5 }, new[] { 2, 6 }, new[] { 3, 7 })
                .Add(Body, None, 0, 0.63f, 0, 10, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 36).Add(Head, Body, 0, 1.19f, 0.56f, 23, 24, 25, 26, 27, 30, 31, 32, 33, 34, 35)
                .Add(Tail, Body, 0, 1.12f, -0.56f, 9, 11).Add(Trunk, Head, 0, 1.12f, 1.01f, 8, 12).Add(EarL, Head, -0.224f, 1.23f, 0.63f, 28).Add(EarR, Head, 0.224f, 1.23f, 0.63f, 29);
            r.TrunkTop = 1.15f; r.TrunkFront = 1.03f; r.TrunkLength = 0.9f;
            r.Walk = 1.2f; r.Run = 1.6f; r.StandSeconds = 5; r.StandFrames = 48;
            r.Pose = ElephantPose;
            return r;
        }

        static Rig DutugemunuMounted()
        {
            var r = Mounted(new[] { 10, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 43 }, new[] { 23, 24, 25, 26, 27, 30, 31, 32, 38, 39, 40 }, new[] { 33, 34, 35, 36, 44, 45, 46, 47, 48, 51, 52, 55, 56, 57 },
                new[] { 58, 59, 60, 61, 62, 63, 64, 65, 66, 67, 68, 69 }, new[] { 53, 54 }, new[] { 49, 50 }, new[] { 41, 42 })
                .Add(Tool, ArmTool, -0.28f, 1.722f, 0.13f, 37, 70, 71, 72, 73);
            r.Pose = (clip, t) =>
            {
                var p = RiderPose(clip, t);
                if (clip == Clip.Work)
                {
                    float b = Lift(t), h = Hit(t); // the spear comes down and goes forward
                    p[ArmTool] = new Turn(-25 * b + 34 * h); p[Tool] = new Turn(-30 * b - 78 * h, 0, 0, -0.05f * b + 0.10f * h);
                }
                else if (clip == Clip.Run) { p[ArmTool] = new Turn(6); p[Tool] = new Turn(-82 + 3 * S(2 * t), 0, 0, -0.1f); } // levelled for the charge
                return p;
            };
            return r;
        }

        static Rig ElaraMounted()
        {
            var r = Mounted(new[] { 10, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 42 }, new[] { 23, 24, 25, 26, 27, 30, 31, 32, 37, 38, 39 }, new[] { 33, 34, 35, 36, 43, 44, 45, 46, 47, 48, 49, 50, 53, 55 },
                new[] { 60, 62, 63, 64, 65, 66, 67, 68, 69, 70, 71, 72, 73 }, new[] { 57, 58, 61 }, new[] { 51, 52, 59 }, new[] { 40, 41 })
                .Add(Tool, ArmTool, -0.28f, 1.689f, 0.164f, 54, 56);
            r.Pose = (clip, t) =>
            {
                var p = RiderPose(clip, t);
                if (clip == Clip.Work) { float b = Lift(t), h = Hit(t); p[ArmTool] = new Turn(95 * b + 30 * h, -14 * b + 16 * h); p[Tool] = new Turn(30 * b - 62 * h); }
                else if (clip == Clip.Run) { p[ArmTool] = new Turn(38); p[Tool] = new Turn(-50 + 3 * S(2 * t)); }
                return p;
            };
            return r;
        }

        /// <summary>A king on an elephant as large as Kandula.</summary>
        static Rig Mounted(int[] body, int[] head, int[] rider, int[] riderHead, int[] armTool, int[] armFree, int[] cape)
        {
            var r = Legs(new Rig(74), 0.246f, 0.63f, -0.36f, 0.336f, new[] { 0, 4 }, new[] { 1, 5 }, new[] { 2, 6 }, new[] { 3, 7 })
                .Add(Body, None, 0, 0.63f, 0, body).Add(Head, Body, 0, 1.19f, 0.56f, head)
                .Add(Tail, Body, 0, 1.12f, -0.56f, 9, 11).Add(Trunk, Head, 0, 1.12f, 1.01f, 8, 12).Add(EarL, Head, -0.224f, 1.23f, 0.63f, 28).Add(EarR, Head, 0.224f, 1.23f, 0.63f, 29)
                .Add(Rider, Body, 0, 1.476f, -0.06f, rider).Add(RiderHead, Rider, 0, 1.913f, -0.06f, riderHead)
                .Add(ArmTool, Rider, -0.20f, 1.868f, -0.06f, armTool).Add(ArmFree, Rider, 0.20f, 1.868f, -0.06f, armFree).Add(Cape, Rider, 0, 1.89f, -0.19f, cape);
            r.TrunkTop = 1.15f; r.TrunkFront = 1.03f; r.TrunkLength = 0.9f;
            r.Walk = 1.2f; r.Run = 1.6f; r.StandSeconds = 5; r.StandFrames = 48;
            return r;
        }

        static Pose RiderPose(Clip clip, float t)
        {
            float s = S(t);
            var p = ElephantPose(clip, t);
            if (clip == Clip.Work)
            {
                float b = Lift(t), h = Hit(t);
                p[Rider] = new Turn(4 * b - 12 * h, -12 * b + 14 * h); p[RiderHead] = new Turn(5 * h, 10 * b - 12 * h); p[ArmFree] = new Turn(20 * b - 16 * h); p[Cape] = new Turn(-6 - 18 * h);
            }
            else if (clip == Clip.Stand) { p[Rider] = new Turn(-1.2f * s, roll: -1f * s); p[RiderHead] = new Turn(0, 14 * s); p[ArmTool] = new Turn(2 * s); p[Cape] = new Turn(-2 - 2 * s); }
            else
            {
                float k = clip == Clip.Run ? 1 : 0;
                p[Rider] = new Turn(-10 * k + 3 * S(2 * t), roll: -2.5f * s); p[RiderHead] = new Turn(8 * k, roll: 2 * s); p[ArmFree] = new Turn(30 * k); p[Cape] = new Turn(-8 - 26 * k - 5 * S(2 * t));
            }
            return p;
        }

        static Pose ElephantPose(Clip clip, float t)
        {
            var p = new Pose();
            float s = S(t), ears;
            if (clip == Clip.Work)
            {
                float b = Lift(t), h = Hit(t); // the head goes down, and the trunk swings up
                p[Body] = new Turn(5 * b - 4 * h, 0, 0, -0.08f * b + 0.22f * h); p[Head] = new Turn(-20 * b + 20 * h); p[Tail] = new Turn(-35 * h);
                p[FrontL] = new Turn(-8 * b + 24 * h); p[FrontR] = new Turn(-8 * b + 14 * h); p[BackL] = new Turn(6 * b - 22 * h); p[BackR] = new Turn(6 * b - 26 * h);
                p.TrunkCurl = -30 * b + 125 * h;
                ears = 45 * (b + h);
            }
            else if (clip == Clip.Stand)
            {
                p[Body] = new Turn(0, roll: 1.2f * s); p[Head] = new Turn(-2 * s, 6 * s); p[Tail] = new Turn(0, 24 * S(3 * t));
                p.TrunkCurl = 18 + 14 * s; p.TrunkSide = 16 * S(2 * t);
                ears = 38 * (0.5f + 0.5f * S(3 * t));
            }
            else
            {
                float k = clip == Clip.Run ? 1.5f : 1, a = 24 * k * s, b = 24 * k * C(t); // one foot after another
                p[FrontL] = new Turn(a); p[BackR] = new Turn(b); p[FrontR] = new Turn(-a); p[BackL] = new Turn(-b);
                p[Body] = new Turn(0, 0, 0.015f * k * Mathf.Abs(C(2 * t)), 0, 1.5f * s); p[Head] = new Turn(-3 * k * S(2 * t)); p[Tail] = new Turn(0, 14 * s);
                p.TrunkCurl = clip == Clip.Run ? 70 : 14 * s;
                ears = 18 * k * (0.5f + 0.5f * s);
            }
            p[EarL] = new Turn(0, -ears); p[EarR] = new Turn(0, ears);
            return p;
        }
    }
}
