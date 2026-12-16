using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PortalShift
{
    public sealed partial class Prototype
    {
        enum ScreenId { Play, Home, Levels, Help, Settings, Placement, Confirm, Pause, Finale, Credits }
        enum Command
        {
            None = -1, Start = 300, Levels, Help, Settings, Back, Resume, Retry, Home,
            Softer, Louder, Hints, Scale, Center, Reset, Erase, Prev, Next, Credits, Repeat,
            Placement, Raise, Lower, Nearer, Farther, Left, Right, PositionDefaults,
            Chamber = 400
        }

        const int PageSize = 5;
        ScreenId screen, settingsFrom, creditsFrom;
        Transform panel;
        int page;
        bool recentered, menuLostFocus, repositionMenu;
        readonly List<MenuKey> menuKeys = new();
        readonly List<Mesh> menuMeshes = new();
        readonly List<Renderer> pausedRenderers = new();

        const float PanelDistance = .50f;

        // A menu is anchored once per opening. Head motion never drags a target
        // away from a fingertip. A new page keeps the preceding page's pose.
        void PlacePanel()
        {
            var head = view.transform;
            if (desktop && !eyeView)
            {
                float distance = Mathf.Max(.81f, .98f / Mathf.Max(view.aspect,.2f));
                panel.SetPositionAndRotation(head.position + head.forward * distance, head.rotation);
                return;
            }
            var forward = Vector3.ProjectOnPlane(head.forward,Vector3.up);
            if (forward.sqrMagnitude < .01f) forward = board.forward;
            var facing = Quaternion.LookRotation(forward) * Quaternion.Euler(12,0,0);
            panel.SetPositionAndRotation(head.position + facing * Vector3.forward * PanelDistance, facing);
        }

        // Use the eyes and yaw at menu opening. Leaning in to touch a key
        // must not shift the board by more than the chosen step.
        void PlaceFromPanel(Transform target)
        {
            PositionAt(target,panel.position-panel.forward*PanelDistance,
                Vector3.ProjectOnPlane(panel.forward,Vector3.up));
        }

        void ShiftBoard(Vector3Int direction)
        {
            save.SetPosition(direction == Vector3Int.zero ? CampaignSave.DefaultPosition :
                save.PositionCm + direction*CampaignSave.PositionStep);
            save.SaveSettings();
            if (desktop && !eyeView) Recenter();
            else PlaceFromPanel(board);
            if (eyeView)
            {
                savedRotation = Quaternion.identity;
                savedPosition = OverviewPosition(savedScale.x);
            }
            Show(ScreenId.Placement);
        }

        void Show(ScreenId next)
        {
            Cancel(0);
            Cancel(1);
            waitRelease = Mouse.current != null && Mouse.current.leftButton.isPressed;
            if (layout && screen == ScreenId.Play && next != ScreenId.Play)
            {
                // Keep the entire simulation alive without letting a near mirror or
                // a rotated wall poke through the physical menu in either eye.
                layout.GetComponentsInChildren(true,pausedRenderers);
                foreach (var renderer in pausedRenderers) renderer.forceRenderingOff = true;
                if (robotAnimator) robotAnimator.speed = 0;
                feedback.Pause(true);
            }
            screen = next;
            if (desktop && (eyeView || next == ScreenId.Play)) FrameDesktop();
            menuKeys.Clear();
            if (panel)
            {
                foreach (Transform child in panel)
                {
                    child.gameObject.SetActive(false);
                    Destroy(child.gameObject);
                }
                foreach (var mesh in menuMeshes) Destroy(mesh);
                menuMeshes.Clear();
            }
            if (screen == ScreenId.Play)
            {
                if (panel) Destroy(panel.gameObject);
                panel = null;
                foreach (var renderer in pausedRenderers)
                    if (renderer) renderer.forceRenderingOff = false;
                pausedRenderers.Clear();
                if (layout && robotAnimator) robotAnimator.speed = 1;
                feedback.Pause(false);
                return;
            }
            if (!panel)
            {
                panel = Group("Operator terminal",transform,Vector3.zero);
                PlacePanel();
            }
            DrawPanel();
        }

        void Back()
        {
            switch (screen)
            {
                case ScreenId.Play: Show(ScreenId.Pause); break;
                case ScreenId.Pause: Show(ScreenId.Play); break;
                case ScreenId.Placement:
                case ScreenId.Confirm: Show(ScreenId.Settings); break;
                case ScreenId.Settings: Show(settingsFrom); break;
                case ScreenId.Credits: Show(creditsFrom); break;
                case ScreenId.Home: break;
                default: GoHome(); break;
            }
        }

        void GoHome()
        {
            UnloadLevel();
            replay = false;
            Show(ScreenId.Home);
        }

        void Replay(int index)
        {
            if (index < 0 || index >= save.Cleared) return;
            replay = true;
            levelIndex = index;
            LoadLevel();
        }

        void Choose(Command command)
        {
            if (command == Command.None || !panel) return;
            feedback.MenuClick();
            recentered = false;
            if ((int)command >= (int)Command.Chamber)
            {
                Replay((int)command - (int)Command.Chamber);
                return;
            }
            switch (command)
            {
                case Command.Start:
                    if (save.Finished) { Replay(0); break; }
                    replay = false;
                    levelIndex = save.Cleared;
                    LoadLevel(true);
                    break;
                case Command.Levels:
                    page = Mathf.Max(0,save.Cleared-1) / PageSize;
                    if (layout) UnloadLevel();
                    Show(ScreenId.Levels);
                    break;
                case Command.Prev: page--; Show(ScreenId.Levels); break;
                case Command.Next: page++; Show(ScreenId.Levels); break;
                case Command.Back: Back(); break;
                case Command.Help: page = 0; Show(ScreenId.Help); break;
                case Command.Settings: settingsFrom = screen; Show(ScreenId.Settings); break;
                case Command.Resume: Show(ScreenId.Play); break;
                case Command.Retry:
                    if (completed) replay = true;
                    LoadLevel();
                    break;
                case Command.Home: GoHome(); break;
                case Command.Softer:
                case Command.Louder:
                    save.Volume = Mathf.Clamp01(save.Volume + (command == Command.Louder ? .1f : -.1f));
                    feedback.Volume = save.Volume;
                    save.SaveSettings();
                    Show(ScreenId.Settings);
                    break;
                case Command.Hints:
                    save.Hints = !save.Hints;
                    save.SaveSettings();
                    UpdateStageGuide();
                    SetActionHint(-1);
                    Show(ScreenId.Settings);
                    break;
                case Command.Scale: ToggleScale(); Show(ScreenId.Settings); break;
                case Command.Center: Recenter(); PlacePanel(); recentered = true; Show(ScreenId.Settings); break;
                case Command.Placement: Show(ScreenId.Placement); break;
                case Command.Raise: ShiftBoard(Vector3Int.up); break;
                case Command.Lower: ShiftBoard(Vector3Int.down); break;
                case Command.Nearer: ShiftBoard(Vector3Int.back); break;
                case Command.Farther: ShiftBoard(Vector3Int.forward); break;
                case Command.Left: ShiftBoard(Vector3Int.left); break;
                case Command.Right: ShiftBoard(Vector3Int.right); break;
                case Command.PositionDefaults: ShiftBoard(Vector3Int.zero); break;
                case Command.Reset: Show(ScreenId.Confirm); break;
                case Command.Erase:
                    if (screen != ScreenId.Confirm) return;
                    save.ResetProgress();
                    GoHome();
                    break;
                case Command.Credits: creditsFrom = screen; Show(ScreenId.Credits); break;
                case Command.Repeat: Replay(Campaign.Levels.Length-1); break;
            }
        }

        void OnApplicationPause(bool paused) => FocusChanged(!paused);
        void OnApplicationFocus(bool focused) => FocusChanged(focused);

        void FocusChanged(bool focused)
        {
            if (!board || !Application.isPlaying || Application.isBatchMode) return;
            if (!focused)
            {
                menuLostFocus = true;
                if (screen == ScreenId.Play) Show(ScreenId.Pause);
                else { Cancel(0); Cancel(1); }
            }
            else if (menuLostFocus)
            {
                menuLostFocus = false;
                if (!desktop) repositionMenu = true;
            }
        }

        // Test a rectangle on the physical key, not the board behind it.
        bool MenuPoint(Ray ray, out Vector3 point)
        {
            var plane = new Plane(panel.forward,panel.TransformPoint(new(0,0,PanelTop)));
            bool ok = plane.Raycast(ray,out float distance);
            point = ray.GetPoint(distance);
            return ok;
        }

        Command MenuAt(Vector3 position)
        {
            var p = panel.InverseTransformPoint(position);
            foreach (var key in menuKeys)
                if (key.bounds.Contains(new Vector2(p.x,p.y))) return key.command;
            return Command.None;
        }

        void MenuMouse(Mouse mouse)
        {
            if (mouse == null) return;
            var ray = view.ScreenPointToRay(mouse.position.ReadValue());
            int focus = MenuPoint(ray,out var point) ? (int)MenuAt(point) : -1;
            hover[0] = focus;
            if (mouse.leftButton.wasPressedThisFrame) pending[0] = focus;
            if (pending[0] != focus) pending[0] = -1;
            if (mouse.leftButton.wasReleasedThisFrame && pending[0] >= 0)
            {
                pending[0] = -1;
                Choose((Command)focus);
            }
        }
    }
}
