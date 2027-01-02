using UnityEngine;

namespace Lakpura
{
    /// <summary>
    /// Lets the cloth of a flag wave: nothing moves at the pole, and the free end moves most. The models are cut into strips
    /// 0.1 wide (kingdom_flags.py). Between two cuts everything bends in a straight line, so the sign never sinks into the cloth.
    /// </summary>
    public class FlagWave : MonoBehaviour
    {
        const float Strip = 0.1f, Reach = 0.11f, Speed = 4.2f, Waves = 6.5f;
        const int Cuts = 13;

        Mesh mesh;
        Renderer seen;
        Vector3[] flat, flatNormals, points, normals;
        readonly float[] bend = new float[Cuts + 1];
        float phase;

        void Awake()
        {
            var shape = GetComponentInChildren<MeshFilter>();
            seen = shape.GetComponent<Renderer>();
            mesh = shape.mesh; // a copy of its own
            mesh.MarkDynamic();
            flat = mesh.vertices; flatNormals = mesh.normals;
            points = (Vector3[])flat.Clone(); normals = (Vector3[])flatNormals.Clone();
            var size = mesh.bounds; size.Expand(new Vector3(0, 0, Reach * 2)); mesh.bounds = size;
            phase = Random.value * 10f;
        }

        void OnDestroy() { Destroy(mesh); }

        void Update()
        {
            if (!seen.isVisible) return;
            for (int i = 0; i <= Cuts; i++)
            {
                float x = i * Strip;
                bend[i] = Reach * x * Mathf.Sin(x * Waves - Time.time * Speed - phase) * (0.85f + 0.15f * Mathf.Sin(Time.time * 0.9f + phase)); // the wind comes and goes
            }
            for (int i = 0; i < flat.Length; i++)
            {
                var p = flat[i];
                float away = Mathf.Abs(p.x); // from the pole
                if (away < 0.045f) continue;
                int k = Mathf.Min(Cuts - 1, (int)(away / Strip));
                float slope = (bend[k + 1] - bend[k]) / Strip;
                p.z += bend[k] + slope * (away - k * Strip);
                points[i] = p;
                var n = flatNormals[i];
                n.x -= slope * Mathf.Sign(p.x) * n.z; // leans with the cloth, so that light runs over it
                normals[i] = n.normalized;
            }
            mesh.vertices = points;
            mesh.normals = normals;
        }
    }
}
