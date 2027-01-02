using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace Lakpura
{
    /// <summary>
    /// One finger: tap to select or command, drag to pan, hold then drag to select in a circle around that place.
    /// Two fingers: pinch to zoom, drag to pan. In the editor the left mouse button acts as a finger,
    /// the wheel zooms and WASD or the arrow keys pan.
    /// </summary>
    public class TouchControls
    {
        enum Mode { None, Press, Pan, Circle, Ghost, Pinch, Ignore }

        const float HoldTime = 0.35f;

        readonly GameRoot root;
        Mode mode;
        Vector2 start, pinchMid;
        Vector3 grab;
        float pressTime, pinchDist;
        readonly List<RaycastResult> uiHits = new List<RaycastResult>();

        public bool CircleActive { get { return mode == Mode.Circle; } }
        /// <summary>The circle's middle is where the finger came down; it reaches to where the finger is now.</summary>
        public Vector2 CircleMiddle { get { return start; } }
        public float CircleRadius { get; private set; }
        /// <summary>Turned on by the Select button: the next one-finger drag selects instead of panning.</summary>
        public bool CircleNext;

        static float DragThreshold { get { return Mathf.Max(12f, Screen.height * 0.018f); } }

        public TouchControls(GameRoot root)
        {
            this.root = root;
            if (!EnhancedTouchSupport.enabled) EnhancedTouchSupport.Enable();
        }

        public void Cancel() { mode = Mode.None; CircleNext = false; }

        bool finishing;
        /// <summary>Takes no notice of the finger that is down now. A quick tap on a menu button would otherwise also land on the map behind it.</summary>
        public void IgnoreThisTouch() { Cancel(); finishing = true; }

        public void Update(float dt)
        {
            var touches = Touch.activeTouches;
            if (finishing && touches.Count > 0) return;
            finishing = false;
            if (touches.Count >= 2) { Pinch(); return; }
            if (mode == Mode.Pinch) mode = Mode.Ignore; // one finger left down after a pinch

            bool down, held, up;
            Vector2 pos;
            if (touches.Count == 1)
            {
                var t = touches[0];
                pos = t.screenPosition;
                down = t.phase == TouchPhase.Began;
                up = t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled;
                held = !up;
                if (t.phase == TouchPhase.Canceled) { mode = Mode.None; return; }
            }
            else
            {
                DesktopKeys(dt);
                var mouse = Mouse.current;
                if (mouse == null) { mode = Mode.None; return; }
                pos = mouse.position.ReadValue();
                down = mouse.leftButton.wasPressedThisFrame;
                up = mouse.leftButton.wasReleasedThisFrame;
                held = mouse.leftButton.isPressed;
            }

            if (down)
            {
                mode = OverUi(pos) ? Mode.Ignore : Mode.Press;
                start = pos;
                pressTime = 0;
                grab = root.Cam.GroundPoint(pos);
            }
            else if (held && mode != Mode.None) Hold(pos, dt);

            if (up) { Release(pos); mode = Mode.None; }
            else if (!held) mode = Mode.None;
        }

        /// <summary>Asks the UI directly. IsPointerOverGameObject can be a frame late for a new touch.</summary>
        bool OverUi(Vector2 pos)
        {
            var es = EventSystem.current;
            if (es == null) return false;
            uiHits.Clear();
            es.RaycastAll(new PointerEventData(es) { position = pos }, uiHits);
            return uiHits.Count > 0;
        }

        void Hold(Vector2 pos, float dt)
        {
            if (mode == Mode.Press)
            {
                pressTime += dt;
                bool moved = (pos - start).magnitude > DragThreshold;
                if (root.Placing)
                {
                    if (moved && root.PlacingWall) { mode = Mode.Ghost; root.StartWall(grab); }
                    else if (moved) mode = root.OverGhost(grab) ? Mode.Ghost : Mode.Pan;
                }
                else if ((moved && CircleNext) || (!moved && pressTime > HoldTime)) mode = Mode.Circle;
                else if (moved) mode = Mode.Pan;
            }
            if (mode == Mode.Pan) root.Cam.MoveBy(grab - root.Cam.GroundPoint(pos));
            else if (mode == Mode.Circle) CircleRadius = (pos - start).magnitude;
            else if (mode == Mode.Ghost && root.PlacingWall) root.DragWall(root.Cam.GroundPoint(pos));
            else if (mode == Mode.Ghost) root.MoveGhost(root.Cam.GroundPoint(pos));
        }

        void Release(Vector2 pos)
        {
            if (mode == Mode.Press) root.Tap(pos);
            else if (mode == Mode.Pan) root.Did("MoveMap");
            else if (mode == Mode.Circle)
            {
                CircleNext = false;
                // A long press without a drag still counts as a tap
                if ((pos - start).magnitude < DragThreshold) root.Tap(pos); else root.SelectCircle(start, (pos - start).magnitude);
            }
        }

        void Pinch()
        {
            Vector2 a = Touch.activeTouches[0].screenPosition, b = Touch.activeTouches[1].screenPosition;
            Vector2 mid = (a + b) * 0.5f;
            float dist = Mathf.Max(10f, (a - b).magnitude);
            if (mode == Mode.Pinch)
            {
                root.Cam.MoveBy(root.Cam.GroundPoint(pinchMid) - root.Cam.GroundPoint(mid));
                root.Cam.Zoom(pinchDist / dist);
                root.Did("MoveMap");
            }
            mode = Mode.Pinch;
            pinchMid = mid;
            pinchDist = dist;
        }

        void DesktopKeys(float dt)
        {
            float wheel = Mouse.current != null ? Mouse.current.scroll.ReadValue().y : 0;
            if (wheel != 0) root.Cam.Zoom(wheel > 0 ? 0.9f : 1.1f);
            var k = Keyboard.current;
            if (k == null) return;
            float x = 0, y = 0;
            if (k.aKey.isPressed || k.leftArrowKey.isPressed) x -= 1;
            if (k.dKey.isPressed || k.rightArrowKey.isPressed) x += 1;
            if (k.sKey.isPressed || k.downArrowKey.isPressed) y -= 1;
            if (k.wKey.isPressed || k.upArrowKey.isPressed) y += 1;
            if (x == 0 && y == 0) return;
            var f = root.Cam.Camera.transform.forward;
            f.y = 0;
            root.Cam.MoveBy((root.Cam.Right * x + f.normalized * y) * (18f * dt));
            root.Did("MoveMap");
        }
    }
}
