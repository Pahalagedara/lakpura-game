using System.Collections.Generic;

namespace Lakpura
{
    /// <summary>Written by ten_warriors.py together with the models: the joint of every piece, in the order of Rigs.cs, and the size of each body.</summary>
    public static class ChampionFrames
    {
        public class Frame
        {
            public readonly string[] Joints;
            public readonly float Hip, Leg, ShoulderX, ShoulderY, Neck, HandX, HandY, HandZ;
            public Frame(string joints, float hip = 0, float leg = 0, float shoulderX = 0, float shoulderY = 0, float neck = 0, float handX = 0, float handY = 0, float handZ = 0)
            { Joints = joints.Split(' '); Hip = hip; Leg = leg; ShoulderX = shoulderX; ShoulderY = shoulderY; Neck = neck; HandX = handX; HandY = handY; HandZ = handZ; }
        }

        public static readonly Dictionary<string, Frame> All = new Dictionary<string, Frame>
        {
            { "Hero_Kavantissa", new Frame("LegB LegA Tool Cape Cape Body Body Body ArmFree Body ArmFree Body ArmTool ArmTool Head Body Head Head Head Head Head Head Head Head Tool Head Tool Head Head", 0.300f, 0.110f, 0.209f, 0.692f, 0.737f, -0.286f, 0.537f, 0.190f) },
            { "Hero_Gemunu", new Frame("LegB LegA Tool Body ArmFree Body ArmFree Body Body ArmTool ArmTool Head Head Head Head Head Head Head Head Tool Tool", 0.294f, 0.080f, 0.151f, 0.616f, 0.653f, -0.211f, 0.469f, 0.180f) },
            { "Hero_Nandhimitta", new Frame("LegB LegA Tool Body Tool Body Body ArmFree ArmFree Body Tool ArmTool ArmTool Body Head Head Head Head Head Head", 0.318f, 0.135f, 0.271f, 0.717f, 0.763f, -0.379f, 0.543f, 0.213f) },
            { "Hero_Suranimila", new Frame("LegB LegA LegB LegA Body ArmFree Body ArmFree Body Body Body Tool ArmTool ArmTool Tool Body Body Tool Head Head Head Head Head Head", 0.465f, 0.082f, 0.155f, 0.808f, 0.847f, -0.214f, 0.653f, 0.190f) },
            { "Hero_Mahasona", new Frame("LegB LegA Tool Body Tool Body ArmFree Body Body ArmTool ArmFree ArmTool Head Head Head Head Head Head Head Tool Tool Tool Tool Tool Tool", 0.555f, 0.129f, 0.269f, 1.062f, 1.121f, -0.369f, 0.842f, 0.270f) },
            { "Hero_Gothaimbara", new Frame("LegB LegA Body Tool ArmFree ArmFree Body Body ArmTool ArmTool Head Head Head Head Tool Tool Head Head Head", 0.180f, 0.124f, 0.246f, 0.439f, 0.469f, -0.344f, 0.306f, 0.163f) },
            { "Hero_Theraputtabhaya", new Frame("LegB LegA Body Tool Body ArmFree ArmFree Body Body ArmTool ArmTool Head Tool Head Head Head Tool Head Tool", 0.366f, 0.114f, 0.229f, 0.772f, 0.818f, -0.319f, 0.594f, 0.218f) },
            { "Hero_Bharana", new Frame("LegB LegA Tool Tool Body ArmFree Body ArmFree Body Body ArmTool ArmTool Body Body Body Head Head Head Head Head Head Head Tool Tool", 0.396f, 0.095f, 0.198f, 0.767f, 0.809f, -0.267f, 0.600f, 0.205f) },
            { "Hero_Velusumana", new Frame("BackL FrontL BackR FrontR Tail Body Rider Rider Body Head Head Rider Tool Head Head Rider Rider ArmTool Head Head RiderHead Tool RiderHead RiderHead RiderHead") },
            { "Hero_Khanjadeva", new Frame("LegB LegA Tool LegB Body ArmFree ArmFree Body Body ArmTool ArmTool Head Head Head Head Head Tool Tool Tool Head Head", 0.294f, 0.122f, 0.267f, 0.700f, 0.746f, -0.369f, 0.511f, 0.232f) },
            { "Hero_Phussadeva", new Frame("LegB LegA Body ArmFree String Body Body Body Body Body ArmTool ArmFree ArmFree Head Head Head Head Head Body Body Body Head Head", 0.300f, 0.093f, 0.176f, 0.650f, 0.690f, -0.246f, 0.495f, 0.190f) },
            { "Hero_Labhiyavasabha", new Frame("LegB LegA Tool Body Body ArmFree Body Body ArmTool ArmFree ArmTool Body Body Head Head Head Head Tool Head Head Head Head Tool Head", 0.378f, 0.103f, 0.241f, 0.777f, 0.823f, -0.321f, 0.600f, 0.217f) },
            { "Hero_Valagamba", new Frame("LegB LegA Cape Body Body ArmFree ArmFree Body Tool Body ArmTool ArmTool Tool Tool Head Head Head Head Head Head Head Head Head Head", 0.342f, 0.098f, 0.208f, 0.720f, 0.763f, -0.281f, 0.554f, 0.203f) },
            { "Hero_Tanasiva", new Frame("LegB LegA Body ArmFree String Body Body Body Body ArmTool ArmFree ArmFree Head Head Head Head Head Head Head Body Head Body Body", 0.294f, 0.110f, 0.209f, 0.665f, 0.707f, -0.286f, 0.510f, 0.190f) },
            { "Hero_Dathika", new Frame("LegB LegA Cape Cape Body Body ArmFree ArmFree Body Tool Body Body ArmTool ArmTool Tool Body Tool Body Body Head Head Head Head Head Head Head Head Head", 0.330f, 0.108f, 0.222f, 0.722f, 0.767f, -0.301f, 0.555f, 0.205f) },
            { "Hero_Mahaculika", new Frame("LegB LegA Body Body ArmFree ArmFree Tool Body ArmTool ArmTool Tool Head Head Head Head", 0.198f, 0.068f, 0.130f, 0.429f, 0.455f, -0.181f, 0.327f, 0.125f) },
            { "Hero_Anula", new Frame("Skirt Cape Tool ArmFree Body Body Body Tool Tool Tool ArmTool Head Head Head Head") },
            { "Hero_Somadevi", new Frame("Skirt Skirt Cape ArmFree Body Body Body ArmTool Tool Tool Body Head Head Head Head Head Head") },
            { "RoyalChariot", new Frame("BackL FrontL BackR FrontR BackL FrontL BackR FrontR Skirt Skirt Skirt Skirt Skirt Skirt Tail Tail Skirt Body Body Skirt Skirt Skirt Skirt Skirt Skirt Skirt Skirt Head Head Skirt Body Body Head Head Skirt Head Head Head Head Head Head Skirt Skirt") },
            { "Deer_Doe", new Frame("BackL FrontL BackR FrontR BackL FrontL BackR FrontR Body Body Tail Body Body Body Body Body Body Head Body Body Body Body Body Body Head Head Head Head Head") },
            { "Elder", new Frame("Tool LegB LegA Body ArmFree Body Body Body ArmTool Head Head Head Head Tool Head Head Head Head", 0.282f, 0.086f, 0.162f, 0.611f, 0.649f, -0.221f, 0.456f, 0.190f) },
            { "Yakadura", new Frame("LegB LegA Body Tool ArmFree Body Body ArmTool Head Tool Head Head Head Tool Head Head Head Head Tool Head Head Head Head Head Head Head Head Head Head", 0.300f, 0.095f, 0.180f, 0.650f, 0.690f, -0.246f, 0.487f, 0.200f) },
        };
    }
}
