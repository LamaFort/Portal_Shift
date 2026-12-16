using UnityEngine;

namespace PortalShift
{
    public sealed partial class Prototype
    {
        // All thresholds are in tracking-space metres. Scaling the board changes
        // the size of the keys but never the physical stroke needed for a press.
        const float Retract = .016f, PressDepth = .003f, HoverRange = .065f;
        const float KeyTop = .013f, PanelTop = -.021f;
        readonly int[] armedButton = { -1, -1 };
        readonly int[] heldButton = { -1, -1 };
        readonly float[] touchTravel = new float[2];

        static bool DeskButton(int action) => action is 2 or 3 or 4 or 5 or 7 or 8;

        int ButtonAt(Vector3 tip, out float gap)
        {
            if (panel)
            {
                var point = panel.InverseTransformPoint(tip);
                gap = PanelTop - point.z;
                return (int)MenuAt(tip);
            }
            foreach (var key in keys)
            {
                if (key.action == 7 && !completed) continue;
                if ((grabOwner >= 0 || moveOwner >= 0) && key.action is not (5 or 8)) continue;
                var socket = key.face.parent;
                var p = socket.InverseTransformPoint(tip);
                if (Mathf.Abs(p.x) > .045f || Mathf.Abs(p.z) > .041f) continue;
                gap = (p.y-KeyTop)*socket.lossyScale.y;
                return key.action;
            }
            gap = float.PositiveInfinity;
            return -1;
        }

        void ClearTouch(int hand)
        {
            armedButton[hand] = heldButton[hand] = -1;
            touchTravel[hand] = 0;
        }

        float Stroke(int action)
        {
            float a = hover[0] == action ? touchTravel[0] : 0;
            float b = hover[1] == action ? touchTravel[1] : 0;
            return Mathf.Max(a,b);
        }

        bool TouchButton(int hand, Vector3 tip)
        {
            int id = ButtonAt(tip,out float gap);
            if (id < 0 || gap > HoverRange || gap < -.05f)
            {
                ClearTouch(hand);
                if (!panel) return false;
                hover[hand] = -1;
                fingertips[hand].GetComponent<Renderer>().sharedMaterial = pointerNormal;
                return true;
            }

            // Index-only input. Arriving sideways, tracking regained inside a key,
            // or a new page under the same finger must never activate a button.
            hover[hand] = id;
            pending[hand] = -1;
            pinched[hand] = true;
            fingertips[hand].GetComponent<Renderer>().sharedMaterial = pointerFocus;
            if (gap >= Retract)
            {
                heldButton[hand] = -1;
                armedButton[hand] = id;
            }
            if (armedButton[hand] != id) armedButton[hand] = -1;
            touchTravel[hand] = heldButton[hand] == id ? 1 :
                armedButton[hand] == id ? Mathf.InverseLerp(.006f,-PressDepth,gap) : 0;
            if (armedButton[hand] == id && gap <= -PressDepth)
            {
                armedButton[hand] = -1;
                heldButton[hand] = id;
                if (heldButton[1-hand] == id) return true;
                if (panel) Choose((Command)id);
                else Activate(id);
            }
            return true;
        }

        // M on the desktop follows the same approach/press/retract path as a real index.
        void SimulateButton(Vector3 surface, Vector3 normal, bool down, bool justPressed)
        {
            if (justPressed) UpdateFinger(0,surface+normal*.032f,null);
            UpdateFinger(0,surface+normal*(down ? -.006f : .032f),null);
        }
    }
}
