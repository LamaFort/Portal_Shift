using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Hands;
using UnityEngine.XR.ARFoundation;

namespace PortalShift
{
    public sealed partial class Prototype : MonoBehaviour
    {
        const float CellSize = .16f;
        // Tip separation in tracking-space metres. Release on the first open
        // sample; the gap between thresholds prevents repeated actions from jitter.
        const float PinchClose = .023f, PinchOpen = .030f;
        readonly BeamPath[] rays = { new(), new(), new() };
        readonly List<Vector2Int> route = new();
        readonly List<XRHandSubsystem> subsystems = new();
        readonly Dictionary<Transform, int> controls = new();
        readonly List<Transform> mirrors = new();
        Level level;
        int levelIndex;
        int cubeSlot;
        int stage;
        bool completed;
        string SaveKey = "PortalShift.Relay.Campaign.Index";
        readonly bool[] pinched = { true, true };
        readonly int[] pending = { -1, -1 };
        readonly Transform[] fingertips = new Transform[2];
        Material pointerNormal, pointerFocus;
        int grabOwner = -1, moveOwner = -1;
        Vector3 dragOrigin, boardOrigin;
        bool movingBoard;
        Transform board, layout, portal, leftDoor, rightDoor, robot, cube, bridge;
        Camera view;
        Feedback feedback;
        Animator robotAnimator;
        bool positioned;
        readonly LineRenderer[] segments = new LineRenderer[6];
        Power power;
        Coroutine unfolding;
        Transform entryPad, exitPad;
        TextMesh status;
        int rotation, slot;
        bool locked;
        bool exitOpen, deploying;
        float doorTravel;
        Coroutine doorMotion, travel;
        CampaignSave save;
        bool replay;
        bool desktop, simulateHand, waitRelease, eyeView;
        Vector3 savedPosition, savedScale;
        Quaternion savedRotation;

        void Start()
        {
            desktop = Application.platform != RuntimePlatform.Android;
            feedback = gameObject.AddComponent<Feedback>();
            PrepareArt();
            UpdateCamera();
            LightChamber();
            board = new GameObject("Puzzle board").transform;
            if (!desktop) CreatePointers();
#if UNITY_STANDALONE && !UNITY_EDITOR
            previewCheck = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-portalCheck") >= 0;
            if (previewCheck) SaveKey += ".QA";
            else if (QualitySettings.vSyncCount == 0) Application.targetFrameRate = 60;
#elif UNITY_EDITOR
            if (UnityEditor.SessionState.GetBool("PortalShift.Smoke", false)) SaveKey += ".Smoke";
#endif
            save = new CampaignSave(SaveKey);
            if (SaveKey.EndsWith(".QA") || SaveKey.EndsWith(".Smoke"))
            {
                save.ResetProgress();
                save.Volume = 1;
                save.Hints = true;
                save.Scale = 0;
                save.SetPosition(CampaignSave.DefaultPosition);
                save.SaveSettings();
            }
            feedback.Volume = save.Volume;
            board.localScale = Vector3.one * PreferredScale;
            if (desktop) { FrameDesktop(); Recenter(); }
            else PositionAt(board,Vector3.zero,Vector3.forward);
            Show(ScreenId.Home);
#if UNITY_STANDALONE && !UNITY_EDITOR
            if (previewCheck) StartCoroutine(PreviewCheck());
#endif
        }

        float PreferredScale => save.Scale > 0 ? save.Scale : (desktop && !eyeView ? 1f : .65f);

        void UnloadLevel()
        {
            if (travel != null) StopCoroutine(travel);
            travel = null;
            if (unfolding != null) StopCoroutine(unfolding);
            if (doorMotion != null) StopCoroutine(doorMotion);
            unfolding = doorMotion = null;
            grabOwner = -1;
            if (layout)
            {
                layout.gameObject.SetActive(false);
                Destroy(layout.gameObject);
                layout = null;
            }
            foreach (var mesh in chamberMeshes) Destroy(mesh);
            chamberMeshes.Clear();
            controls.Clear();
            mirrors.Clear();
            reflectionSpots.Clear();
            Cancel(0);
            Cancel(1);
            keys.Clear();
            highlights.Clear();
            pausedRenderers.Clear();
            feedback.StopEffects();
        }

        void LoadLevel(bool resume = false)
        {
            UnloadLevel();
            Show(ScreenId.Play);
            locked = completed = exitOpen = deploying = false;
            power = Power.None;
            entryPad = exitPad = null;
            doorTravel = 0;
            level = Campaign.Levels[levelIndex];
            if (replay || !resume || !save.TryResume(out stage,out rotation,out slot,out cubeSlot))
            {
                stage = 0;
                rotation = level.InitialMirrors;
                slot = level.Sockets.Length - 1;
                cubeSlot = 0;
            }
            layout = new GameObject(level.Name).transform;
            layout.SetParent(board, false);
            BuildChassis();
            BuildDevices();
            BindOptics();
            var robotPrefab = Resources.Load<GameObject>("PIP-01");
            if (robotPrefab)
            {
                robot = Instantiate(robotPrefab, layout).transform;
                robot.name = "PIP-01 prototype";
                robot.localPosition = Point(level.Start, 0);
                robot.localRotation = Quaternion.Euler(0,142,0);
                robotAnimator = robot.GetComponentInChildren<Animator>();
                Card("Contact shadow",robot,new(0,.0036f,0),FloorFacing,new(.065f,.052f),contactInk);
            }
            else
            {
                robot = Model("PIP-01 prototype",layout,Point(level.Start),m =>
                    m.Box(Vector3.zero,new(.070f,.090f,.066f),Porcelain,.015f,.005f),"Fallback shell");
                robotAnimator = null;
            }
            for (int i = 0; i < level.Sources; i++)
            {
                segments[i*2] = CreateBeam(laserLight);
                segments[i*2+1] = CreateBeam(laserLight);
            }
            if (stage > 0)
                robot.localPosition = Point(stage == 1 ? new Vector2Int(3,level.WalkRow) : level.DoorApproach,
                    robotAnimator ? 0 : .075f);
            BuildControlDesk();
            BuildHighlights();
            if (desktop) FrameDesktop();
            Refresh();
            Debug.Log($"Portal Shift loaded chamber {levelIndex+1:D2}: {level.Name}.");
        }

        void UpdateCamera()
        {
            view = new GameObject("Main Camera").AddComponent<Camera>();
            view.tag = "MainCamera";
            view.gameObject.AddComponent<AudioListener>();
            view.nearClipPlane = .025f;
            view.farClipPlane = desktop ? 16f : 35f;
            view.allowHDR = false;
            view.allowMSAA = true;
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = desktop ? new Color(.07f,.09f,.11f) : Color.clear;
            if (desktop)
            {
                view.fieldOfView = 30f;
                return;
            }
            var pose = view.gameObject.AddComponent<UnityEngine.InputSystem.XR.TrackedPoseDriver>();
            pose.positionInput = new InputActionProperty(new InputAction(binding: "<XRHMD>/centerEyePosition"));
            pose.rotationInput = new InputActionProperty(new InputAction(binding: "<XRHMD>/centerEyeRotation"));
            gameObject.AddComponent<ARSession>();
            view.gameObject.AddComponent<ARCameraManager>();
        }

        void Update()
        {
#if UNITY_STANDALONE && !UNITY_EDITOR
            if (capturingClip) return;
#endif
            if (desktop)
            {
                var mouse = Mouse.current;
                if(Keyboard.current!=null && Keyboard.current.vKey.wasPressedThisFrame)
                    EyeView(!eyeView);
                if (Keyboard.current!=null && Keyboard.current.mKey.wasPressedThisFrame)
                {
                    HandMode(!simulateHand);
                }
                if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                {
                    Back();
                    return;
                }
                if (screen != ScreenId.Play && !simulateHand)
                {
                    MenuMouse(mouse);
                    return;
                }
                if(simulateHand)
                {
                    SimulateFinger(mouse);
                    SetActionHint(hover[0]);
                    return;
                }
                int focus = -1;
                if (mouse != null && Physics.Raycast(view.ScreenPointToRay(mouse.position.ReadValue()),out var hit)
                    && controls.TryGetValue(hit.transform,out var action))
                {
                    focus = action;
                    if (mouse.leftButton.wasPressedThisFrame) Activate(action);
                }
                hover[0]=focus;
                SetActionHint(focus);
                return;
            }
            if (!positioned || repositionMenu)
            {
                var head = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(UnityEngine.XR.XRNode.Head);
                if (head.TryGetFeatureValue(UnityEngine.XR.CommonUsages.isTracked, out bool tracked) && tracked)
                {
                    if (!positioned) positioned = PlaceBoard();
                    if (positioned && panel) PlacePanel();
                    repositionMenu = false;
                }
            }
            SubsystemManager.GetSubsystems(subsystems);
            foreach (var subsystem in subsystems)
            {
                if (!subsystem.running) continue;
                ReadHand(subsystem.leftHand, 0);
                ReadHand(subsystem.rightHand, 1);
                return;
            }
            Cancel(0);
            Cancel(1);
        }

        void EyeView(bool enabled)
        {
            if(enabled==eyeView)return;
            if(simulateHand)Cancel(0);
            eyeView=enabled;
            if(enabled)
            {
                savedPosition=board.position;
                savedRotation=board.rotation;
                savedScale=board.localScale;
                FrameDesktop();
                board.localScale=Vector3.one*PreferredScale;
                PlaceBoard();
            }
            else
            {
                board.SetPositionAndRotation(savedPosition,savedRotation);
                board.localScale=savedScale;
                FrameDesktop();
            }
            if (panel)
            {
                PlacePanel();
                if (screen == ScreenId.Placement) Show(screen);
            }
        }

        void HandMode(bool enabled)
        {
            simulateHand=enabled;
            if(!fingertips[0])CreatePointers();
            if (panel) Show(screen);
            Cancel(0);
            waitRelease=Mouse.current!=null && Mouse.current.leftButton.isPressed;
        }

        // Desktop rehearsal. Feed the same pinch thresholds, capture and cancellation as XR Hands.
        void SimulateFinger(Mouse mouse)
        {
            if(mouse==null || mouse.rightButton.isPressed || !Application.isFocused && !Application.isBatchMode)
            {
                Cancel(0);
                waitRelease=true;
                return;
            }
            bool pressed=mouse.leftButton.isPressed;
            if(waitRelease && pressed)return;
            waitRelease=false;
            var ray=view.ScreenPointToRay(mouse.position.ReadValue());
            Vector3 point;
            if (panel)
            {
                if (!MenuPoint(ray, out point)) { Cancel(0); return; }
                SimulateButton(point,-panel.forward,pressed,mouse.leftButton.wasPressedThisFrame);
                return;
            }
            else if (moveOwner == 0)
            {
                var plane = new Plane(board.up,dragOrigin);
                if (!plane.Raycast(ray,out float distance)) { Cancel(0); return; }
                point = ray.GetPoint(distance);
            }
            else if(grabOwner==0)
            {
                var plane=new Plane(board.up,board.TransformPoint(Vector3.up*.07f));
                if(!plane.Raycast(ray,out float distance)){ Cancel(0); return; }
                point=ray.GetPoint(distance);
            }
            else if(Physics.Raycast(ray,out var hit) && controls.TryGetValue(hit.transform,out int action))
            {
                if (DeskButton(action))
                {
                    var face = hit.transform.TransformPoint(Vector3.up*KeyTop);
                    SimulateButton(face,hit.transform.up,pressed,mouse.leftButton.wasPressedThisFrame);
                    return;
                }
                point=hit.transform.position;
            }
            else point=ray.GetPoint(.3f);
            if(pressed && mouse.leftButton.wasPressedThisFrame && pinched[0])
                UpdatePinch(0,point,point+board.right*.05f);
            UpdatePinch(0,point,point+board.right*(pressed?.01f:.05f));
        }

        void CreatePointers()
        {
            pointerNormal = new Material(chamberFinish) { color = Color.white };
            pointerFocus = new Material(chamberFinish) { color = Cyan };
            for (int i = 0; i < fingertips.Length; i++)
            {
                var pointer = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                pointer.name = "Index cursor";
                pointer.transform.SetParent(transform, false);
                pointer.transform.localScale = Vector3.one * .015f;
                // Keep the sphere type in stripped Quest builds until CreatePrimitive has run.
                Destroy(pointer.GetComponent<SphereCollider>());
                pointer.SetActive(false);
                fingertips[i] = pointer.transform;
            }
        }

        void ReadHand(XRHand hand, int index)
        {
            if (!hand.isTracked ||
                !hand.GetJoint(XRHandJointID.IndexTip).TryGetPose(out var finger))
            {
                Cancel(index);
                return;
            }
            bool hasThumb = hand.GetJoint(XRHandJointID.ThumbTip).TryGetPose(out var thumb);
            UpdateFinger(index, finger.position, hasThumb ? thumb.position : null);
        }

        void UpdatePinch(int index, Vector3 finger, Vector3 thumb) => UpdateFinger(index,finger,thumb);

        void UpdateFinger(int index, Vector3 finger, Vector3? thumbTip)
        {
            var pointer = fingertips[index];
            pointer.position = finger;
            pointer.gameObject.SetActive(true);
            if (grabOwner != index && moveOwner != index && TouchButton(index,finger)) return;
            if (!thumbTip.HasValue) { Cancel(index); return; }
            Vector3 thumb = thumbTip.Value;
            float distance = Vector3.Distance(finger, thumb);
            bool open = distance >= PinchOpen;
            // The grip below the display is separate from the push buttons.
            if (moveOwner == index)
            {
                if (open)
                {
                    // Keep the last held pose, ignoring index motion as fingers separate.
                    if (movingBoard) feedback.Snap();
                    moveOwner = pending[index] = -1;
                    movingBoard = pinched[index] = false;
                    return;
                }
                var delta = finger - dragOrigin;
                if (delta.sqrMagnitude > .025f*.025f) movingBoard = true;
                if (movingBoard) board.position = boardOrigin + Vector3.ClampMagnitude(delta,.34f);
                hover[index] = 9;
                return;
            }
            int focus = -1;
            float radius = .072f * board.localScale.x;
            foreach (var control in controls)
            {
                if (DeskButton(control.Value)) continue;
                if (grabOwner == index &&
                    (pending[index] == 1 && (control.Value < 100 || control.Value >= 200) ||
                     pending[index] == 6 && control.Value < 200)) continue;
                var target = control.Key.position;
                if (control.Value >= 100 && grabOwner == index)
                    target += board.up * (.055f * board.localScale.x);
                float gap = Vector3.Distance(finger, target);
                if (gap >= radius) continue;
                focus = control.Value;
                radius = gap;
            }
            hover[index]=focus;
            pointer.GetComponent<Renderer>().sharedMaterial = focus >= 0 ? pointerFocus : pointerNormal;
            if (!pinched[index] && distance < PinchClose)
            {
                pinched[index] = true;
                if (grabOwner < 0 && moveOwner < 0)
                {
                    pending[index] = focus;
                    if (focus == 9)
                    {
                        moveOwner = index;
                        dragOrigin = finger;
                        boardOrigin = board.position;
                        movingBoard = false;
                    }
                    if (!locked && focus is 1 or 6)
                    {
                        grabOwner = index;
                        Refresh();
                    }
                }
            }
            else if (pinched[index] && open)
            {
                int action = pending[index];
                pending[index] = -1;
                pinched[index] = false;
                if (grabOwner == index)
                {
                    RestoreGrab(index, action);
                    if (focus >= 0) Activate(focus);
                    else Refresh();
                }
                else if (grabOwner < 0 && moveOwner < 0 && action >= 0 && action == focus) Activate(action);
            }
            if (grabOwner == index)
            {
                var held = pending[index] == 1 ? portal : cube;
                held.position = Vector3.Lerp(finger, thumb, .5f);
                if (pending[index]==1) AlignOptics();
            }
        }

        void RestoreGrab(int index, int action)
        {
            if (grabOwner != index) return;
            grabOwner = -1;
            if (!layout || !layout.gameObject.activeSelf) return;
            if (action == 1 && portal)
            {
                portal.localPosition = Point(level.Sockets[slot]);
                AlignOptics();
            }
            if (action == 6 && cube) cube.localPosition = Point(level.CubeSlots[cubeSlot]);
        }

        void Cancel(int index)
        {
            hover[index]=-1;
            ClearTouch(index);
            if (moveOwner == index)
            {
                board.position = boardOrigin;
                movingBoard = false;
                moveOwner = -1;
            }
            bool wasHeld = grabOwner == index;
            RestoreGrab(index, pending[index]);
            if (wasHeld) Refresh();
            if (fingertips[index]) fingertips[index].gameObject.SetActive(false);
            pinched[index] = true;
            pending[index] = -1;
        }

        void Activate(int action)
        {
            if (screen != ScreenId.Play || !layout) return;
            if (action == 8)
            {
                feedback.MenuClick();
                Show(ScreenId.Pause);
                return;
            }
            if(action is 2 or 3 or 4 or 5 or 7)
            {
                pulse=action;
                pulseEnd=Time.unscaledTime+.115f;
                feedback.MenuClick();
            }
            if (action == 2) Recenter();
            if (action == 3) ToggleScale();
            if (action == 4) board.RotateAround(board.TransformPoint(BoardCentre),Vector3.up,15);
            if (action == 5)
            {
                if (completed) replay = true;
                LoadLevel();
                return;
            }
            if (action == 7 && completed)
            {
                if (travel != null) StopCoroutine(travel);
                Advance();
                return;
            }
            if (locked) return;
            if (action >= 200) cubeSlot = action - 200;
            else if (action >= 100) slot = action - 100;
            else if (action >= 10) rotation ^= level.Linked(1 << (action - 10));
            else if (action == 1) slot = (slot + 1) % level.Sockets.Length;
            else if (action == 6) cubeSlot = (cubeSlot + 1) % level.CubeSlots.Length;
            else return;
            feedback.Snap();
            Refresh();
        }

        Vector3 BoardCentre => new(.4f,0,(backEdge-.22f)*.5f);
        Vector3 DesktopOffset => (Vector3)(save.PositionCm-CampaignSave.DefaultPosition)*.01f;
        Vector3 OverviewPosition(float scale) => BoardCentre*(1-scale) + DesktopOffset;

        void ToggleScale()
        {
            var centre = board.TransformPoint(BoardCentre);
            save.Scale = board.localScale.x > .8f ? .65f : 1f;
            save.SaveSettings();
            board.localScale = Vector3.one * save.Scale;
            board.position += centre - board.TransformPoint(BoardCentre);
            if (eyeView)
            {
                savedPosition += savedRotation * (BoardCentre * (savedScale.x-board.localScale.x));
                savedScale = board.localScale;
            }
        }

        void Recenter()
        {
            if (desktop && !eyeView)
                board.SetPositionAndRotation(OverviewPosition(board.localScale.x),Quaternion.identity);
            else PlaceBoard();
        }

        void PositionAt(Transform target, Vector3 eyes, Vector3 forward)
        {
            var yaw = Quaternion.LookRotation(forward,Vector3.up);
            var front = (Vector3)save.PositionCm*.01f;
            target.SetPositionAndRotation(eyes + yaw*(front - Vector3.right*(.4f*board.localScale.x)),yaw);
        }

        bool PlaceBoard()
        {
            var forward = Vector3.ProjectOnPlane(view.transform.forward, Vector3.up);
            if (forward.sqrMagnitude < .01f) return false;
            PositionAt(board,view.transform.position,forward);
            return true;
        }

        void Advance()
        {
            travel = null;
            if (replay)
            {
                page = levelIndex / PageSize;
                UnloadLevel();
                Show(ScreenId.Levels);
                return;
            }
            if (save.Finished) { Show(ScreenId.Finale); return; }
            levelIndex = save.Cleared;
            LoadLevel();
        }

        void Refresh()
        {
            for (int i = 0; i < mirrors.Count; i++)
                mirrors[i].localRotation = Quaternion.Euler(0, (rotation & (1 << i)) == 0 ? -45 : 45, 0);
            bool carryingPortal = grabOwner >= 0 && pending[grabOwner] == 1;
            bool carryingCube = grabOwner >= 0 && pending[grabOwner] == 6;
            if (!carryingPortal) portal.localPosition = Point(level.Sockets[slot]);
            if (!carryingCube && cube) cube.localPosition = Point(level.CubeSlots[cubeSlot]);
            AlignOptics();

            // Recompute the complete circuit on every discrete input, including pickup
            // and cancelled drops. Do not commit while a hand has an object in flight.
            Power previous = power;
            power = Puzzle.Evaluate(level, rotation, carryingPortal ? -1 : slot,
                carryingCube ? -1 : cubeSlot, rays);

            bool doorOn = (power & Power.Lock) != 0 && (!level.Staged || stage==2);
            bool bridgeOn = (power & Power.Bridge) != 0;
            bool linkOn = (power & Power.Link) != 0;
            if (bridge && ((previous ^ power) & Power.Bridge) != 0)
                SetBridge(bridgeOn);
            if (entryPad)
            {
                entryPad.gameObject.SetActive(linkOn);
                exitPad.gameObject.SetActive(linkOn);
            }
            Color off = new(.40f,.36f,.28f);
            bridgeFinish.color = bridgeOn ? new Color(.12f,1f,.85f) : off;
            circuitFinish.color = doorOn ? new Color(.45f,1f,.68f) : off;
            linkFinish.color = linkOn ? new Color(1f,.73f,.18f) : off;
            UpdateReflectionSpots();
            chamberLighting.SetDevices(level,carryingPortal ? -1 : slot,carryingCube ? -1 : cubeSlot,doorOn);
            SetNextReady(false);
            for (int i=0; i<level.Sources; i++)
            {
                var ray = rays[i];
                int split = ray.Jump < 0 ? ray.Cells.Count : ray.Jump;
                Draw(segments[i*2], ray.Cells, 0, split, ray.Jump < 0 ? ray.Tail : Vector2Int.zero);
                Draw(segments[i*2+1], ray.Cells, split, ray.Cells.Count, ray.Jump < 0 ? Vector2Int.zero : ray.Tail);
            }
            if (!Puzzle.FindRoute(level,power,route,stage) || grabOwner >= 0)
            {
                if (!replay && grabOwner < 0)
                    save.Checkpoint(levelIndex,stage,rotation,slot,cubeSlot);
                RequestDoor(doorOn);
                status.text = WaitingStatus();
                UpdateStageGuide();
                SetActionHint(-1);
                return;
            }
            locked = true;
            UpdateStageGuide();
            SetActionHint(-1);
            feedback.Powered();
            if(level.Staged && stage<2)
            {
                status.text=stage==0?"Переход через портал":"Переход по мосту";
                travel = StartCoroutine(Gameplay(Cross()));
                return;
            }
            status.text = "PIP-01 идёт к выходу";
            travel = StartCoroutine(Gameplay(Escape()));
        }

        string WaitingStatus()
        {
            if (grabOwner >= 0) return "Отпустите предмет";
            if(level.Staged) return stage==0?"1 / 3    Портал":stage==1?"2 / 3    Мост":"3 / 3    Дверь";
            if (level.Sources == 1) return "Нет питания";
            string result = (power & Power.Lock) != 0 ? "ДВЕРЬ +" : "ДВЕРЬ -";
            if (level.UsesBridge) result += (power & Power.Bridge) != 0 ? "   МОСТ +" : "   МОСТ -";
            if (level.UsesRobotPortal) result += (power & Power.Link) != 0 ? "   ПОРТАЛ +" : "   ПОРТАЛ -";
            return result;
        }

        void SetBridge(bool on)
        {
            if (unfolding != null) StopCoroutine(unfolding);
            unfolding = null;
            deploying = on;
            bridge.gameObject.SetActive(on);
            feedback.Bridge(on);
            if (on) unfolding = StartCoroutine(Gameplay(DeployBridge()));
        }

        // Gate each move, including nested routines and the frame that writes progress.
        // Menu animations, tracking and automated checks keep running on their own clocks.
        IEnumerator Gameplay(IEnumerator routine)
        {
            while (true)
            {
                if (screen != ScreenId.Play) { yield return null; continue; }
                if (!routine.MoveNext()) yield break;
                if (routine.Current is IEnumerator nested) yield return Gameplay(nested);
                else yield return routine.Current;
            }
        }

        static IEnumerator Delay(float seconds)
        {
            for (float t = 0; t < seconds; t += Time.deltaTime) yield return null;
        }

        IEnumerator DeployBridge()
        {
            var centre = Point(level.Crossing,0);
            bridge.gameObject.SetActive(true);
            for (float time=0; time<.36f; time+=Time.deltaTime)
            {
                float t=Mathf.SmoothStep(0,1,time/.36f);
                bridge.localScale=new Vector3(Mathf.Max(.001f,t),1,1);
                bridge.localPosition=centre-Vector3.right*(.072f*(1-t));
                yield return null;
            }
            bridge.localScale=Vector3.one;
            bridge.localPosition=centre;
            deploying = false;
            unfolding = null;
        }

        // Reversing the lock mid-slide must never teleport a shutter or leave
        // a competing coroutine that can close it on the robot.
        void RequestDoor(bool open)
        {
            if (doorMotion != null) StopCoroutine(doorMotion);
            doorMotion = StartCoroutine(Gameplay(SlideDoor(open)));
        }

        IEnumerator SlideDoor(bool opening)
        {
            exitOpen = false;
            if (opening && locked)
                while (deploying) yield return null;
            float target = opening ? 1f : 0f;
            while (doorTravel != target)
            {
                doorTravel = Mathf.MoveTowards(doorTravel, target, Time.deltaTime / .42f);
                SetDoorOpening(Mathf.SmoothStep(0,1,doorTravel));
                yield return null;
            }
            exitOpen = opening;
        }

        IEnumerator Cross()
        {
            while(deploying) yield return null;
            yield return WalkRoute();
            yield return Delay(.25f);
            stage++;
            travel = null;
            locked=false;
            Refresh();
        }

        IEnumerator WalkRoute()
        {
            bool walking = false;
            foreach(var cell in route)
            {
                var target=Point(cell,robotAnimator?0:.075f);
                if (level.UsesRobotPortal && Mathf.Abs(target.x-robot.localPosition.x)>CellSize*1.5f)
                {
                    if (robotAnimator) robotAnimator.Play("Idle");
                    walking = false;
                    yield return Transit(target);
                    continue;
                }
                var direction=target-robot.localPosition;
                direction.y=0;
                if (direction.sqrMagnitude>.0001f)
                {
                    // Start a stride only on solid ground, including the first
                    // segment after a portal. Keep its phase across adjacent tiles.
                    if (!walking && robotAnimator) robotAnimator.Play("Walk",0,0f);
                    walking = true;
                    robot.localRotation=Quaternion.LookRotation(direction);
                }
                while(robot.localPosition!=target)
                {
                    robot.localPosition=Vector3.MoveTowards(robot.localPosition,target,.30f*Time.deltaTime);
                    yield return null;
                }
            }
            if (walking && robotAnimator) robotAnimator.Play("Idle");
        }

        IEnumerator Transit(Vector3 destination)
        {
            var size=robot.localScale;
            var origin=robot.localPosition;
            for(int half=0;half<2;half++)
            {
                var pad=half==0?entryPad:exitPad;
                var padScale=pad.localScale;
                var point=half==0?origin:destination;
                for(float t=0;t<1;t+=Time.deltaTime/.52f)
                {
                    float f=Mathf.SmoothStep(0,1,t);
                    float visible=half==0?1-f:f;
                    float pulse=Mathf.Sin(t*Mathf.PI);
                    robot.localScale=Vector3.Scale(size,new Vector3(visible,visible*(1+.25f*pulse),visible));
                    robot.localPosition=point+Vector3.up*(.028f*pulse);
                    robot.localRotation=Quaternion.Euler(0,90+65*(1-visible)*(half==0?1:-1),0);
                    pad.localScale=padScale*(1+.22f*pulse);
                    yield return null;
                }
                pad.localScale=padScale;
                if(half==0)
                {
                    robot.localScale=Vector3.zero;
                    feedback.Snap();
                    yield return Delay(.09f);
                }
            }
            robot.localPosition=destination;
            robot.localScale=size;
            robot.localRotation=Quaternion.Euler(0,90,0);
        }

        IEnumerator Escape()
        {
            RequestDoor(true);
            var start = robot.localPosition;
            if (robotAnimator)
            {
                robotAnimator.Play("Celebrate");
                yield return Delay(1.6f);
            }
            else
            {
                for (float time = 0; time < .6f; time += Time.deltaTime)
                {
                    robot.localPosition = start + Vector3.up * (.09f * Mathf.Sin(Mathf.PI * time / .6f));
                    yield return null;
                }
                robot.localPosition = start;
            }
            while (!exitOpen || deploying) yield return null;
            yield return WalkRoute();
            yield return SlideDoor(false);
            robot.gameObject.SetActive(false);
            completed = true;
            SetNextReady(true);
            SetActionHint(-1);
            feedback.Finished();
            bool last = levelIndex + 1 == Campaign.Levels.Length;
            status.text = last ? "Кампания пройдена" : "Камера пройдена";
            if (!replay) save.Complete(levelIndex);
            yield return Delay(last && !replay ? .65f : 1.5f);
            Advance();
        }

        static Vector3 Point(Vector2Int cell, float height = .075f) =>
            new(cell.x * CellSize, height, cell.y * CellSize);

        void OnDestroy()
        {
            if (board) Destroy(board.gameObject);
            foreach (var mesh in menuMeshes) ReleaseArtObject(mesh);
            ReleaseArt();
            if (pointerNormal) Destroy(pointerNormal);
            if (pointerFocus) Destroy(pointerFocus);
        }

        LineRenderer CreateBeam(Material material)
        {
            var line = new GameObject("Laser").AddComponent<LineRenderer>();
            line.transform.SetParent(layout, false);
            line.useWorldSpace = false;
            line.widthMultiplier = .017f;
            line.numCornerVertices = 2;
            line.numCapVertices = 2;
            line.sharedMaterial = material;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        void Draw(LineRenderer line,List<Vector2Int> beam,int start,int end,Vector2Int exitDirection)
        {
            bool reachesEdge=end>start && exitDirection!=Vector2Int.zero;
            line.positionCount=end-start+(reachesEdge ? 1 : 0);
            for (int i=start;i<end;i++) line.SetPosition(i-start,Point(beam[i]));
            if (reachesEdge)
            {
                var last=Point(beam[end-1]);
                line.SetPosition(end-start,last+new Vector3(exitDirection.x,0,exitDirection.y)*(CellSize*.49f));
            }
        }
    }
}
