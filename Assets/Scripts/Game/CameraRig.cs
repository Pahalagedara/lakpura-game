using UnityEngine;

namespace Lakpura
{
    public class CameraRig
    {
        static readonly Color Plain = new Color(0.27f, 0.38f, 0.21f);
        const float Pitch = 48f, MinDistance = 11f, MaxDistance = 34f;

        public readonly Camera Camera;
        Vector3 focus;
        float distance = 21f, mapSize = 64f;

        public Vector3 Focus { get { return focus; } }
        public Vector3 Right { get { return Camera.transform.right; } }
        public Vector3 Up { get { return Camera.transform.up; } }

        public CameraRig()
        {
            var go = new GameObject("Game Camera");
            Camera = go.AddComponent<Camera>();
            go.AddComponent<AudioListener>();
            Camera.fieldOfView = 34f;
            Camera.nearClipPlane = 1f;
            Camera.farClipPlane = 150f;
            Camera.clearFlags = CameraClearFlags.SolidColor;
            Camera.backgroundColor = Plain;
            Release();
        }

        /// <summary>How far the camera may go.</summary>
        public void SetMap(int size) { mapSize = size; }

        public void LookAt(float x, float z) { focus = new Vector3(x, 0, z); Apply(); }

        public void MoveBy(Vector3 delta) { focus += new Vector3(delta.x, 0, delta.z); Apply(); }

        public void Zoom(float factor) { distance = Mathf.Clamp(distance * factor, MinDistance, MaxDistance); Apply(); }

        /// <summary>Free camera for cut scenes. Call Release to go back to the player's view.</summary>
        public void Pose(Vector3 at, float away, float pitch, float yaw)
        {
            Camera.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
            Camera.transform.position = at - Camera.transform.forward * away;
        }

        /// <summary>What shows beyond the edge of the world when the camera looks far.</summary>
        public void Sky(Color c) { Camera.backgroundColor = c; }

        public void Release()
        {
            Camera.transform.rotation = Quaternion.Euler(Pitch, 45f, 0f);
            Camera.backgroundColor = Plain;
            distance = 21f;
            Apply();
        }

        void Apply()
        {
            // The map is round
            var centre = new Vector3(mapSize * 0.5f, 0, mapSize * 0.5f);
            focus = centre + Vector3.ClampMagnitude(focus - centre, mapSize * 0.5f - 3f);
            Camera.transform.position = focus - Camera.transform.forward * distance;
        }

        /// <summary>Where a screen position meets a level plane.</summary>
        public Vector3 GroundPoint(Vector2 screen, float height = 0f)
        {
            var ray = Camera.ScreenPointToRay(screen);
            if (ray.direction.y > -0.01f) return focus;
            return ray.origin + ray.direction * ((height - ray.origin.y) / ray.direction.y);
        }

        public Vector2 ToScreen(float x, float y, float z) { return Camera.WorldToScreenPoint(new Vector3(x, y, z)); }
    }
}
