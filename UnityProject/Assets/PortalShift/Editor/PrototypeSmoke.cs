using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Hands;

namespace PortalShift
{
    [InitializeOnLoad]
    static class PrototypeSmoke
    {
        const string Key = "PortalShift.Smoke";
        static double started;
        static int index;
        enum Phase { Start, Relay, LockOnly, CrossingsOnly, Escaping }
        static Phase phase;
        static int[][] guide;
        static int nextStage;
        static float phaseStart;
        static bool entered, resetDuringWalk;
        static Vector3 waitPosition;
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        const string SaveKey = "PortalShift.Relay.Campaign.Index.Smoke";
        static Prototype prototype;
        static Transform robot, doorway, bridge;
        static MeshFilter leftLeaf, rightLeaf;
        static BoxCollider nextButton;
        static bool crossedThreshold;

        static PrototypeSmoke()
        {
            if (SessionState.GetBool(Key, false)) EditorApplication.update += Check;
        }

        public static void Run()
        {
            PrototypeSetup.SetupAndVerify();
            SaveTests.Run();
            SessionState.SetBool(Key, true);
            EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
        }

        static void Check()
        {
            if (!EditorApplication.isPlaying) return;
            try
            {
                if (started == 0)
                {
                    started = EditorApplication.timeSinceStartup;
                    Time.timeScale = 12f;
                }
                if (EditorApplication.timeSinceStartup - started > 120)
                    throw new InvalidOperationException($"Campaign smoke timed out at level {index + 1}");
                prototype ??= UnityEngine.Object.FindAnyObjectByType<Prototype>();
                if (!prototype) return;
                if (!entered)
                {
                    if (State<System.Collections.IList>("menuKeys").Count == 0) return;
                    if (State<string>("SaveKey") != SaveKey || State<Transform>("layout") || Reload().Started)
                        throw new InvalidOperationException("Expected an isolated fresh menu before entering play");
                    prototype.SendMessage("CreatePointers");
                    VerifyMenuStart();
                    entered = true;
                }
                var status = GameObject.Find("Route locked")?.GetComponent<TextMesh>();
                if (!status) return;
                var level = Campaign.Levels[index];
                if (phase == Phase.Start)
                {
                    if (State<CampaignSave>("save").Cleared != index || State<Power>("power") != Power.None)
                        throw new InvalidOperationException($"Incorrect start or saved progress for {level.Name}");
                    if (index == 0)
                    {
                        VerifyConsoleTouch();
                        VerifyHandle();
                        VerifyPauseDuringGrab();
                        VerifyPinchTransfer("Entry portal", 100, 0);
                        VerifyResetDuringGrab();
                        // Reset replaces the entire layout, including the console.
                        status = GameObject.Find("Route locked").GetComponent<TextMesh>();
                        VerifyMirrorPinch();
                        VerifyFeedback();
                    }
                    var aperture=GameObject.Find("Entry portal").transform.Find("Optical transfer surface");
                    var optics=aperture.GetComponent<Renderer>().sharedMaterial;
                    if (!optics.GetTexture("_Views") || optics.GetFloat("_HasView")<.5f)
                        throw new InvalidOperationException($"Missing paired portal view for {level.Name}");
                    doorway = GameObject.Find("Exit doorway").transform;
                    VerifyDoorLining();
                    robot = GameObject.Find("PIP-01 prototype").transform;
                    var animator = robot.GetComponentInChildren<Animator>();
                    if (!animator || !animator.runtimeAnimatorController ||
                        new[] { "Idle", "Celebrate", "Walk" }.Any(name =>
                            !animator.runtimeAnimatorController.animationClips.Any(c => c.name == name && c.length > 0)))
                        throw new InvalidOperationException("PIP-01 animations are missing");
                    waitPosition = robot.localPosition;
                    bridge = doorway.parent.Find("Energy bridge");
                    var shaft = doorway.parent.Find("Portal well");
                    if ((shaft != null) != level.UsesRobotPortal)
                        throw new InvalidOperationException("Portal shaft mismatch in " + level.Name);
                    if (shaft)
                    {
                        var a = doorway.parent.Find("Robot portal A").localPosition;
                        var b = doorway.parent.Find("Robot portal B").localPosition;
                        var midpoint = (a+b)*.5f;
                        midpoint.y = 0;
                        var path = new List<Vector2Int>();
                        if (shaft.localPosition != midpoint || shaft.GetComponent<MeshFilter>().sharedMesh.bounds.min.y > -.11f ||
                            bridge.localPosition == midpoint || Puzzle.FindRoute(level,Power.Lock|Power.Bridge,path) ||
                            !Puzzle.FindRoute(level,level.Staged ? Power.Link : level.Required,path) ||
                            path.Contains(level.PortalGap) || !path.Contains(new Vector2Int(3,level.WalkRow)))
                            throw new InvalidOperationException("Unsafe portal crossing in " + level.Name);
                        Debug.Log($"Portal Shift SHAFT PASS: {level.Name}, no route without portal power.");
                    }
                    var well = doorway.parent.Find("Bridge well");
                    if ((well != null) != level.UsesBridge || (bridge != null) != level.UsesBridge)
                        throw new InvalidOperationException("Bridge hardware mismatch in " + level.Name);
                    if (well)
                    {
                        var centre = new Vector3(level.Crossing.x*.16f,0,level.Crossing.y*.16f);
                        if (well.localPosition != centre || bridge.localPosition != centre ||
                            well.GetComponent<MeshFilter>().sharedMesh.bounds.min.y > -.11f ||
                            well.GetComponentInChildren<TextMesh>(true) ||
                            !doorway.parent.Find("МОСТ plate/МОСТ lettering"))
                            throw new InvalidOperationException("Unexpected bridge well or receiver label in " + level.Name);
                    }
                    leftLeaf = doorway.Find("Left exit leaf").GetComponent<MeshFilter>();
                    rightLeaf = doorway.Find("Right exit leaf").GetComponent<MeshFilter>();
                    nextButton = Control(7).GetComponent<BoxCollider>();
                    crossedThreshold = false;
                    if (Mathf.Abs(DoorGap()) > .001f || nextButton.enabled || (bridge && bridge.gameObject.activeSelf))
                        throw new InvalidOperationException($"Exit machinery started in the wrong state in {level.Name}");
                    if (index == 6)
                    {
                        VerifyPinchTransfer("Cube", 201, 1);
                        VerifyPinchTransfer("Entry portal", 100, 1);
                    }
                    if(level.Staged)
                    {
                        guide=RouteGuide.Solve(level);
                        nextStage=0;
                        phase=Phase.Relay;
                        return;
                    }
                    Transfer(1,100,index%2);
                    if (level.CubeSlots.Length>0) Transfer(6,200+level.ClearDock,1-index%2);
                    int doorChanges = (level.InitialMirrors^level.Solution) & level.Circuits[0].MirrorMask;
                    Turn(level,doorChanges);
                    if (level.Circuits.Length==1) BeginEscape(status,level);
                    else
                    {
                        phase = Phase.LockOnly;
                        phaseStart = Time.time;
                    }
                }
                if(phase==Phase.Relay)
                {
                    if(State<bool>("locked"))return;
                    if(State<int>("stage")!=nextStage || State<CampaignSave>("save").Cleared!=index ||
                        Mathf.Abs(robot.localPosition.x-(nextStage==0?0:nextStage==1?.48f:.80f))>.002f)
                        throw new InvalidOperationException("Bad checkpoint "+level.Name);
                    if (!Reload().TryResume(out int step, out int turns, out int slot, out int cube) ||
                        step != nextStage || turns != State<int>("rotation") || slot != State<int>("slot") ||
                        cube != State<int>("cubeSlot"))
                        throw new InvalidOperationException("Missing stable checkpoint in " + level.Name);
                    foreach(var action in guide[nextStage])
                    {
                        if(action>=100)Transfer(action>=200?6:1,action,nextStage%2);
                        else Pinch(action%2,Control(action).position);
                    }
                    if(!State<bool>("locked"))throw new InvalidOperationException("Gesture route failed "+level.Name+" "+nextStage);
                    if(++nextStage<3)return;
                    Debug.Log("Portal Shift RELAY PASS "+level.Name);
                    BeginEscape(status,level);
                }
                if (phase == Phase.LockOnly || phase == Phase.CrossingsOnly)
                {
                    bool lockOnly = phase==Phase.LockOnly;
                    Power expected = lockOnly ? Power.Lock : level.Required & ~Power.Lock;
                    CheckWaiting(expected,level);
                    if (Time.time-phaseStart < 1.2f) return;
                    if (lockOnly ? DoorGap()<.14f : Mathf.Abs(DoorGap())>.001f || (bridge && bridge.localScale.x<.999f))
                        throw new InvalidOperationException($"Incorrect {phase} machinery in {level.Name}");
                    int changes = level.InitialMirrors^level.Solution;
                    int doorChanges = changes & level.Circuits[0].MirrorMask;
                    if (lockOnly)
                    {
                        Turn(level,doorChanges);
                        Turn(level,changes & ~doorChanges);
                        phase=Phase.CrossingsOnly;
                        phaseStart=Time.time;
                        return;
                    }
                    // Remove and restore each crossing independently, including while
                    // a bridge is still unfolding. No stored pulse may survive a cut.
                    for (int i=1; i<level.Circuits.Length; i++)
                    {
                        var circuit = level.Circuits[i];
                        int bits = changes & circuit.MirrorMask;
                        for (int pulse=0;pulse<2;pulse++)
                        {
                            Turn(level,bits);
                            CheckWaiting(expected & ~circuit.Target,level);
                            Turn(level,bits);
                            CheckWaiting(expected,level);
                        }
                    }
                    if (level.UsesBridge)
                    {
                        var rays=State<BeamPath[]>("rays");
                        if (rays[1].Jump>=0)
                        {
                            var start=Control(1).position;
                            Pose(0,start,false);
                            Pose(0,start,true);
                            CheckWaiting(expected & ~Power.Bridge,level);
                            Call("ReadHand",default(XRHand),0);
                            CheckWaiting(expected,level);
                            Debug.Log($"Portal Shift PORTAL PASS: lifting the portal cuts the bridge, loss restores it in {level.Name}.");
                        }
                        for (int dock=0;dock<level.ClearDock;dock++)
                        {
                            if (!rays[1].Cells.Contains(level.CubeSlots[dock])) continue;
                            Transfer(6,200+dock,1);
                            if (bridge.gameObject.activeSelf) throw new InvalidOperationException("Cube did not cut the bridge");
                            Transfer(6,200+level.ClearDock,1);
                            CheckWaiting(expected,level);
                            Debug.Log($"Portal Shift CUBE PASS: interrupted bridge in {level.Name}.");
                        }
                    }
                    Turn(level,doorChanges);
                    BeginEscape(status,level);
                    Debug.Log($"Portal Shift LIVE PASS: {level.Name}, lock only, crossings only, cut, restore, full route.");
                }
                float gap = DoorGap();
                if (gap > .001f && bridge && bridge.localScale.x < .999f)
                    throw new InvalidOperationException($"Door opened before the bridge finished in {level.Name}");
                var position = doorway.InverseTransformPoint(robot.position);
                if (level.UsesBridge && !resetDuringWalk && robot.localPosition.x > .10f && position.z < 0)
                {
                    ConsoleTap(5, 0);
                    resetDuringWalk = true;
                    phase = Phase.Start;
                    if (robot.gameObject.activeInHierarchy || GameObject.Find("Energy bridge") ||
                        GameObject.Find("PIP-01 prototype").transform.localPosition != waitPosition ||
                        State<CampaignSave>("save").Cleared != index)
                        throw new InvalidOperationException("Reset during robot walk failed");
                    Debug.Log("Portal Shift RESET PASS: interrupted robot, bridge cleared, progress unchanged.");
                    return;
                }
                if (!crossedThreshold && position.z >= 0)
                {
                    if (gap < .14f || Mathf.Abs(position.x) > .005f)
                        throw new InvalidOperationException($"Robot missed the clear opening in {level.Name}");
                    crossedThreshold = true;
                }
                bool finished = status.text == "Камера пройдена" || status.text == "Кампания пройдена";
                if (!finished)
                {
                    if (nextButton.enabled || State<CampaignSave>("save").Cleared != index)
                        throw new InvalidOperationException($"Advanced before the robot entered in {level.Name}");
                    return;
                }
                if (!crossedThreshold || position.z < .06f || gap > .001f || robot.gameObject.activeSelf || !nextButton.enabled)
                    throw new InvalidOperationException($"Exit sequence did not finish inside the door in {level.Name}");
                if (status.text == "Кампания пройдена")
                {
                    if (!resetDuringWalk) throw new InvalidOperationException("Walk reset never exercised");
                    if (!Reload().Finished)
                        throw new InvalidOperationException("Campaign completion was not saved");
                    VerifyFinishedReplay();
                    Debug.Log("Portal Shift PLAY PASS: solved and traversed all 20 levels, with saved progress.");
                    Finish(0);
                    return;
                }
                if (Reload().Cleared != index + 1)
                    throw new InvalidOperationException($"Progress was not saved when the door closed in {level.Name}");
                EditorApplication.update -= Check;
                EditorApplication.update += WaitForAdvance;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                Finish(1);
            }
        }

        static object Call(string method, params object[] args) =>
            typeof(Prototype).GetMethod(method, Private).Invoke(prototype, args);

        static void Activate(int action) => Call("Activate", action);

        static T State<T>(string field) =>
            (T)typeof(Prototype).GetField(field,Private).GetValue(prototype);

        static void CheckWaiting(Power expected,Level level)
        {
            if (State<Power>("power") != expected || State<bool>("locked") ||
                (bridge && bridge.gameObject.activeSelf != ((expected & Power.Bridge)!=0)) ||
                ((expected & Power.Bridge)==0 && State<bool>("deploying")) ||
                (level.UsesRobotPortal && State<Transform>("entryPad").gameObject.activeSelf!=((expected&Power.Link)!=0)) ||
                robot.localPosition!=waitPosition || nextButton.enabled || State<CampaignSave>("save").Cleared!=index)
                throw new InvalidOperationException($"Expected {expected} and stationary robot in {level.Name}, got {State<Power>("power")}");
        }

        static void Transfer(int item,int destination,int hand)
        {
            var source=Control(item);
            var dock=Control(destination);
            var target=dock.position + dock.up * (.055f*dock.lossyScale.x);
            Pose(hand,source.position,false);
            Pose(hand,source.position,true);
            Pose(hand,target,true);
            Pose(hand,target,false);
            if (State<int>(item==1?"slot":"cubeSlot")!=destination%100)
                throw new InvalidOperationException($"Failed to place {item} on {destination} at level {index+1}");
        }

        static void Turn(Level level, int bits)
        {
            bits=level.Linked(bits);
            for (int i = 0; i < level.Mirrors.Length; i++)
                if ((bits & (1 << i)) != 0) Pinch((index+i)%2,Control(10+i).position);
        }

        static void BeginEscape(TextMesh status, Level level)
        {
            if (status.text != "PIP-01 идёт к выходу")
                throw new InvalidOperationException($"Failed to release PIP-01 in {level.Name}: {status.text}");
            phase = Phase.Escaping;
            if (index == 12) VerifyBoardTransform();
            // Once a route is committed, attempts to change the optics must be ignored.
            var mirror = Control(10);
            var orientation = mirror.localRotation;
            Activate(10);
            if (mirror.localRotation != orientation || status.text != "PIP-01 идёт к выходу")
                throw new InvalidOperationException($"Route did not lock in {level.Name}");
        }

        static void VerifyBoardTransform()
        {
            var layout = robot.parent;
            var board = layout.parent;
            var position = board.position;
            var rotation = board.rotation;
            var scale = board.localScale;
            var nodes = layout.GetComponentsInChildren<Transform>(true)
                .Select(t => (node: t, point: board.InverseTransformPoint(t.position))).ToArray();
            var lines = layout.GetComponentsInChildren<LineRenderer>();
            int sources=Campaign.Levels[index].Sources;
            if (lines.Length!=2*sources || lines.Any(l=>l.useWorldSpace) || lines.Count(l=>l.positionCount>=2)!=sources+1)
                throw new InvalidOperationException("Expected one local line per ray plus a segment after the portal");
            if (lines.Any(l => !l.sharedMaterial || l.sharedMaterial != lines[0].sharedMaterial))
                throw new InvalidOperationException("Emitters or portal segments use different beam materials");
            var level = Campaign.Levels[index];
            int shared = Enumerable.Range(0, level.Mirrors.Length).Single(i => (level.SharedMask & (1 << i)) != 0);
            var spots = Control(10 + shared).GetComponentsInChildren<Renderer>()
                .Where(r => r.name == "Laser contact" && r.enabled).ToArray();
            if (State<BeamPath[]>("rays").Take(sources).Count(r => r.Cells.Contains(level.Mirrors[shared])) != 2 ||
                spots.Length != 2 || spots[0].transform.localPosition.z * spots[1].transform.localPosition.z >= 0)
                throw new InvalidOperationException("Both faces of the shared reflector must show a laser contact");
            Debug.Log("Portal Shift BEAM PASS: one material and two active contacts on opposite faces.");
            var vertices = lines.SelectMany(line => Enumerable.Range(0, line.positionCount)
                .Select(i => (line, i, point: board.InverseTransformPoint(line.transform.TransformPoint(line.GetPosition(i))))))
                .ToArray();
            void CheckLocal()
            {
                foreach (var (node, point) in nodes)
                    if (Vector3.Distance(node.position, board.TransformPoint(point)) > .0001f)
                        throw new InvalidOperationException($"Board moved relative to {node.name}");
                foreach (var (line, i, point) in vertices)
                    if (Vector3.Distance(line.transform.TransformPoint(line.GetPosition(i)), board.TransformPoint(point)) > .0001f)
                        throw new InvalidOperationException("Laser did not follow board");
            }
            if (!(bool)Call("PlaceBoard") || position == board.position)
                throw new InvalidOperationException("Board placement failed");
            CheckLocal();
            var placed = board.rotation;
            ConsoleTap(4, 0);
            if (Mathf.Abs(Quaternion.Angle(placed, board.rotation) - 15) > .01f)
                throw new InvalidOperationException("Turn was not 15 degrees");
            CheckLocal();
            ConsoleTap(3, 1);
            if (board.localScale != .65f * Vector3.one) throw new InvalidOperationException("Scale failed");
            CheckLocal();
            ConsoleTap(3, 1);
            if (board.localScale != scale) throw new InvalidOperationException("Scale toggle failed");
            board.SetPositionAndRotation(position, rotation);
            CheckLocal();
            Debug.Log($"Portal Shift BOARD PASS: placement, 15 degree turn, scale, {nodes.Length} transforms and {vertices.Length} laser points.");
        }

        static void VerifyFeedback()
        {
            var feedback = prototype.GetComponents<MonoBehaviour>().Single(c => c.GetType().Name == "Feedback");
            var clips = feedback.GetType().GetFields(Private).Where(f => f.FieldType == typeof(AudioClip))
                .Select(f => (AudioClip)f.GetValue(feedback)).ToArray();
            if (!prototype.GetComponent<AudioSource>() || clips.Length < 3)
                throw new InvalidOperationException("Missing feedback source or clips");
            foreach (var clip in clips)
            {
                var samples = new float[clip.samples * clip.channels];
                if (!clip.GetData(samples, 0) || !samples.Any(s => Mathf.Abs(s) > .01f))
                    throw new InvalidOperationException($"Silent or unreadable clip: {clip.name}");
            }
            Debug.Log($"Portal Shift AUDIO PASS: {clips.Length} non-silent clips generated.");
        }

        static void VerifyDoorLining()
        {
            // Read the generated gallery, including the low enamel panels, even
            // after UploadMeshData. Its cutout must not share a plane with either
            // visible side of the 160 mm passage.
            var wall = State<Transform>("rearWall");
            using var mesh = MeshUtility.AcquireReadOnlyMeshData(wall.GetComponent<MeshFilter>().sharedMesh);
            using var points = new Unity.Collections.NativeArray<Vector3>(
                mesh[0].vertexCount, Unity.Collections.Allocator.Temp);
            mesh[0].GetVertices(points);
            float left = float.PositiveInfinity, right = float.PositiveInfinity;
            foreach (var vertex in points)
            {
                var p = doorway.InverseTransformPoint(wall.TransformPoint(vertex));
                if (p.y > .164f || p.z > .144f || p.z < 0) continue;
                if (p.x < 0) left = Mathf.Min(left,-p.x);
                else right = Mathf.Min(right,p.x);
            }
            if (left < .084f || right < .084f || left > .091f || right > .091f)
                throw new InvalidOperationException($"Check exit lining in chamber {index+1}: {left}, {right}");
            if (index==0)
                Debug.Log($"Portal Shift LINING PASS: wall edges {left*1000:F1} / {right*1000:F1} mm from centre.");
        }

        static float DoorGap()
        {
            float leftEdge = leftLeaf.transform.localPosition.x + leftLeaf.sharedMesh.bounds.max.x;
            float rightEdge = rightLeaf.transform.localPosition.x + rightLeaf.sharedMesh.bounds.min.x;
            return rightEdge - leftEdge;
        }

        static CampaignSave Reload() => new CampaignSave(SaveKey);

        static void ExpectScreen(string expected)
        {
            var actual = State<object>("screen").ToString();
            if (actual != expected)
                throw new InvalidOperationException($"Expected screen {expected}, found {actual}");
        }

        static Vector3 MenuPosition(string command)
        {
            foreach (var key in State<System.Collections.IList>("menuKeys"))
            {
                var type = key.GetType();
                if (type.GetField("command").GetValue(key).ToString() != command) continue;
                var bounds = (Rect)type.GetField("bounds").GetValue(key);
                return State<Transform>("panel").TransformPoint(new Vector3(bounds.center.x, bounds.center.y, -.021f));
            }
            throw new InvalidOperationException("Menu button missing: " + command);
        }

        // A button must work with a tracked index even when no thumb pose is available.
        static void Finger(int hand, Vector3 point) => Call("UpdateFinger", hand, point, null);

        static void Touch(int hand, Vector3 surface, Vector3 outward)
        {
            Finger(hand, surface + outward * .036f);
            Finger(hand, surface - outward * .008f);
            Finger(hand, surface + outward * .036f);
        }

        static Vector3 KeySurface(Transform key) => key.TransformPoint(new Vector3(0, .013f, 0));

        static void ConsoleTap(int action, int hand)
        {
            var key = Control(action);
            Touch(hand, KeySurface(key), key.up);
        }

        static void MenuTap(string command, int hand, string next)
        {
            Touch(hand, MenuPosition(command), -State<Transform>("panel").forward);
            ExpectScreen(next);
        }

        static void StationaryPinch(int hand, Vector3 finger)
        {
            Call("UpdatePinch", hand, finger, finger + Vector3.right * .05f);
            Call("UpdatePinch", hand, finger, finger + Vector3.right * .01f);
            Call("UpdatePinch", hand, finger, finger + Vector3.right * .05f);
        }

        static void VerifyMenuStart()
        {
            ExpectScreen("Home");
            var panel = State<Transform>("panel");
            var start = MenuPosition("Start");
            StationaryPinch(1, start - panel.forward * .022f);
            ExpectScreen("Home");
            Finger(1, start - panel.forward * .036f);
            Finger(1, start + panel.right * .45f);
            Finger(1, start + panel.forward * .008f);
            ExpectScreen("Home");

            // Settings redraws the same button under the resting fingertip.
            MenuTap("Settings", 0, "Settings");
            var hints = MenuPosition("Hints");
            Finger(1, hints - panel.forward * .036f);
            Finger(1, hints + panel.forward * .008f);
            if (Reload().Hints) throw new InvalidOperationException("Touch did not disable hints");
            Finger(1, hints + panel.forward * .008f);
            Finger(1, hints - panel.forward * .006f);
            Finger(1, hints + panel.forward * .008f);
            if (Reload().Hints) throw new InvalidOperationException("Resting index retriggered a redrawn key");
            MenuTap("Hints", 1, "Settings");
            if (!Reload().Hints) throw new InvalidOperationException("A fresh touch did not restore hints");
            MenuTap("Placement", 0, "Placement");
            MenuTap("Lower", 0, "Placement");
            MenuTap("Farther", 1, "Placement");
            MenuTap("Left", 0, "Placement");
            if (Reload().PositionCm != new Vector3Int(-5,-55,52) || Reload().Started)
                throw new InvalidOperationException("Index adjustment did not persist independently of the campaign");
            MenuTap("Raise", 1, "Placement");
            MenuTap("Nearer", 0, "Placement");
            MenuTap("Right", 1, "Placement");
            if (Reload().PositionCm != CampaignSave.DefaultPosition)
                throw new InvalidOperationException("Opposite position buttons must cancel exactly");
            MenuTap("Back", 0, "Settings");
            Debug.Log("Portal Shift POSITION TOUCH PASS: both hands, all six directions, no campaign started.");
            MenuTap("Back", 0, "Home");
            MenuTap("Start", 0, "Play");
            if (!Reload().Started || State<int>("levelIndex") != 0)
                throw new InvalidOperationException("First chamber did not start from the main menu");
            Debug.Log("Portal Shift HOME PASS: index touch, cancelled approach, redraw, release and repeat.");
        }

        static void VerifyConsoleTouch()
        {
            var board = State<Transform>("board");
            var origin = board.position;
            var rotation = board.rotation;
            var key = Control(4);
            // Follow the physical key as the board rotates under the finger.
            void Sample(float height, float offset = 0) =>
                Finger(0, KeySurface(key) + key.up * height + key.forward * offset);
            void Expect(float angle, string step)
            {
                if (Mathf.Abs(Quaternion.Angle(rotation, board.rotation) - angle) > .02f)
                    throw new InvalidOperationException("Unexpected rotation during " + step);
            }

            StationaryPinch(0, KeySurface(key) + key.up * .022f);
            Expect(0, "stationary pinch");
            Call("ReadHand", default(XRHand), 0);
            Sample(-.008f, .10f);
            Sample(-.008f);
            Expect(0, "side entry");
            Sample(.036f);
            Sample(.005f, .10f);
            Sample(-.008f);
            Expect(0, "leaving the key before pressing");
            Sample(.036f);
            Call("ReadHand", default(XRHand), 0);
            Sample(-.008f);
            Expect(0, "tracking resumed inside key");
            Sample(.036f);
            Sample(-.001f);
            Expect(0, "shallow contact");
            Sample(-.008f);
            Expect(15, "first touch");
            Sample(-.008f);
            Sample(.006f);
            Sample(-.008f);
            Sample(.014f);
            Sample(-.008f);
            Expect(15, "hold and surface jitter");
            Sample(.020f);
            Sample(-.008f);
            Expect(30, "release and second touch");
            Sample(.036f);
            ConsoleTap(2, 1);
            Expect(0, "recentering");
            if (board.position != origin) throw new InvalidOperationException("Recenter shifted board");
            Debug.Log("Portal Shift TOUCH PASS: index only, side entry, tracking loss, jitter and two 15-degree turns.");
        }

        static void VerifyHandle()
        {
            var board=State<Transform>("board");
            var old=board.position;
            var point=Control(9).position;
            var delta=new Vector3(.1f,.02f,-.15f);
            Pose(0,point,false);
            Pose(0,point,true);
            Pose(0,point+delta,true);
            if (Vector3.Distance(board.position,old+delta)>.001f)
                throw new InvalidOperationException("Board handle did not track the hand");
            Call("ReadHand",default(XRHand),0);
            if (board.position!=old)
                throw new InvalidOperationException("Lost handle did not restore position");
            Pose(1,point,false);
            Pose(1,point,true);
            Pose(1,point+delta,true);
            SampleGap(1,point+delta+Vector3.up*.015f,.031f);
            if (State<int>("moveOwner") != -1 || Vector3.Distance(board.position,old+delta)>.001f)
                throw new InvalidOperationException("Released handle did not retain position");
            ConsoleTap(2, 0);
            if (board.position!=old) throw new InvalidOperationException("Recenter failed");
            Debug.Log("Portal Shift HANDLE PASS: drag, cancel, release and recenter.");
        }

        static void VerifyPauseDuringGrab()
        {
            var piece = Control(1);
            var start = piece.position;
            var mirror = Control(10);
            var orientation = mirror.localRotation;
            Pose(0, start, false);
            Pose(0, start, true);
            Pose(0, start + Vector3.up * .22f, true);
            if (State<int>("grabOwner") != 0 || piece.position == start)
                throw new InvalidOperationException("Pause test could not lift the portal");
            foreach (var field in new[] { "fieldBlue", "fieldAmber" })
                if (State<Material>(field).GetFloat("_HasView") != 0)
                    throw new InvalidOperationException("A carried portal left the pair linked");

            ConsoleTap(8, 1);
            ExpectScreen("Pause");
            if (!mirror.GetComponent<Renderer>().forceRenderingOff)
                throw new InvalidOperationException("Board overlaps pause menu");
            if (piece.position != start || State<int>("grabOwner") != -1 || State<Animator>("robotAnimator").speed != 0)
                throw new InvalidOperationException("Pause did not cancel the transfer and stop PIP-01");
            foreach (var field in new[] { "fieldBlue", "fieldAmber" })
                if (State<Material>(field).GetFloat("_HasView") != 1)
                    throw new InvalidOperationException("Pause did not reconnect the optical pair");

            Pinch(0, mirror.position);
            if (mirror.localRotation != orientation)
                throw new InvalidOperationException("Pinch through the pause menu reached the board");
            Pose(0, mirror.position, true);
            MenuTap("Resume", 1, "Play");
            Pose(0, mirror.position, true);
            Pose(0, mirror.position, false);
            if (mirror.GetComponent<Renderer>().forceRenderingOff || mirror.localRotation != orientation || State<Animator>("robotAnimator").speed != 1)
                throw new InvalidOperationException("Held pinch or stopped animation leaked through resume");
            Debug.Log("Portal Shift PAUSE PASS: second hand, cancelled transfer, optical pair and held pinch.");
        }

        static void VerifyFinishedReplay()
        {
            if (State<object>("screen").ToString() == "Play") ConsoleTap(7, 1);
            ExpectScreen("Finale");
            MenuTap("Repeat", 0, "Play");
            if (!State<bool>("replay") || State<int>("levelIndex") != Campaign.Levels.Length - 1 ||
                !GameObject.Find("PIP-01 prototype") || Control(7).GetComponent<BoxCollider>().enabled)
                throw new InvalidOperationException("Replay did not restore the last chamber");
            ConsoleTap(5, 0);
            if (!Reload().Finished || !State<bool>("replay") || !GameObject.Find("PIP-01 prototype"))
                throw new InvalidOperationException("Restarting a replay lost the completed campaign");
            ConsoleTap(8, 0);
            MenuTap("Home", 1, "Home");
            if (!Reload().Finished || State<Transform>("layout"))
                throw new InvalidOperationException("Returning home lost progress or left a chamber active");
            Debug.Log("Portal Shift EXIT PASS: all thresholds crossed, finale, replay, restart and home.");
        }

        static Transform Control(int action)
        {
            var controls = (Dictionary<Transform, int>)typeof(Prototype).GetField("controls", Private).GetValue(prototype);
            return controls.Single(pair => pair.Value == action).Key;
        }

        static void Pose(int hand, Vector3 position, bool closed) =>
            SampleGap(hand, position, closed ? .010f : .048f);

        static void SampleGap(int hand, Vector3 position, float metres)
        {
            var halfGap = Vector3.right * (metres * .5f);
            Call("UpdatePinch", hand, position + halfGap, position - halfGap);
        }

        static void Pinch(int hand, Vector3 position)
        {
            Pose(hand, position, false);
            Pose(hand, position, true);
            Pose(hand, position, false);
        }

        static void VerifyResetDuringGrab()
        {
            var piece = Control(1);
            var start = piece.position;
            Pose(0, start, false);
            Pose(0, start, true);
            Pose(0, start + Vector3.up * .22f, true);
            ConsoleTap(5, 1);
            Pose(0, Control(100).position + Vector3.up * .055f, false);
            if (piece == Control(1) || Control(1).position != start)
                throw new InvalidOperationException("Reset by second hand did not cancel the original grab");
            Debug.Log("Portal Shift RESET PASS: second hand reset during transfer.");
        }

        static void VerifyMirrorPinch()
        {
            var mirror = Control(10);
            var initial = mirror.localRotation;
            Pinch(0, mirror.position);
            if (Mathf.Abs(Quaternion.Angle(initial, mirror.localRotation) - 90) > .01f)
                throw new InvalidOperationException("Left pinch did not turn the mirror 90 degrees");
            Pinch(1, mirror.position);
            if (mirror.localRotation != initial)
                throw new InvalidOperationException("Right pinch did not restore the mirror");
            foreach (int hand in new[] { 0, 1 })
            {
                if (hand==1) ConsoleTap(3,0);
                var before = mirror.localRotation;
                void Gap(float mm) => SampleGap(hand,mirror.position,mm*.001f);
                Gap(31);
                Gap(24);
                Gap(31);
                if (mirror.localRotation != before) throw new InvalidOperationException("False pinch at 24 mm");
                Gap(22);
                Gap(26);
                Gap(24);
                Gap(29);
                if (mirror.localRotation != before) throw new InvalidOperationException("Released during jitter");
                Gap(31);
                var after = mirror.localRotation;
                if (Mathf.Abs(Quaternion.Angle(before,after)-90)>.01f)
                    throw new InvalidOperationException("First open sample did not release the mirror");
                Gap(27);
                Gap(31);
                if (mirror.localRotation != after) throw new InvalidOperationException("Duplicate release");
                Gap(22);
                Gap(31);
                if (mirror.localRotation != before) throw new InvalidOperationException("Missed rapid second pinch");
                if (hand==1) ConsoleTap(3,0);
            }
            Debug.Log("Portal Shift RELEASE PASS: held at 29 mm, released at 31 mm, jitter, repeat, both hands and scales.");
            Debug.Log("Portal Shift MIRROR PASS: both hands, 90 degree increments.");
        }

        static void VerifyPinchTransfer(string name, int slotAction, int hand)
        {
            var piece = GameObject.Find(name).transform;
            var slot = Control(slotAction);
            var start = piece.position;
            var target = slot.localPosition;
            target.y = piece.localPosition.y;
            var destination = piece.parent.TransformPoint(target);
            var outside = start + piece.up * .22f;

            void Expect(Vector3 position, string step)
            {
                if (Vector3.Distance(piece.position, position) > .001f)
                    throw new InvalidOperationException($"{name} failed {step} at {piece.position}, expected {position}");
            }

            Pose(hand, start, false);
            Pose(hand, start, true);
            Pose(hand, outside, true);
            Expect(outside, "grab");
            Pose(1 - hand, outside, false);
            Pose(1 - hand, outside, true);
            Pose(1 - hand, destination, false);
            Expect(outside, "exclusive grab");
            Call("ReadHand", default(XRHand), hand);
            Expect(start, "tracking loss");
            Pose(hand, destination, true);
            Pose(hand, destination, false);
            Expect(start, "return with fingers already pinched");
            Pose(hand, start, true);
            Pose(hand, outside, false);
            Expect(start, "release outside a socket");
            if (Campaign.Levels[index].CubeSlots.Length > 0)
            {
                var wrong = Control(slotAction < 200 ? 201 : 100);
                Pose(hand, start, true);
                Pose(hand, wrong.position + Vector3.up * .055f, false);
                Expect(start, "wrong socket type");
            }
            Pose(hand, start, true);
            SampleGap(hand, destination, .029f);
            if (State<int>("grabOwner") != hand) throw new InvalidOperationException("Early release of " + name);
            SampleGap(hand, destination, .031f);
            if (State<int>("grabOwner") != -1) throw new InvalidOperationException("Late release of " + name);
            Expect(destination, "snap");
            Pose(hand, destination, true);
            Pose(hand, start, false);
            Expect(start, "return to the original socket");
            Debug.Log($"Portal Shift PINCH PASS: {name}, hand {hand}, exclusive grab, tracking loss, rejected release and snap.");
        }

        static void WaitForAdvance()
        {
            if (!GameObject.Find(Campaign.Levels[index + 1].Name))
            {
                if (EditorApplication.timeSinceStartup - started <= 120) return;
                Debug.LogError($"Level {index + 1} never advanced");
                Finish(1);
                return;
            }
            index++;
            phase = Phase.Start;
            EditorApplication.update -= WaitForAdvance;
            EditorApplication.update += Check;
        }

        static void Finish(int code)
        {
            SessionState.EraseBool(Key);
            EditorApplication.update -= Check;
            EditorApplication.update -= WaitForAdvance;
            Reload().ResetProgress();
            EditorApplication.Exit(code);
        }
    }
}
