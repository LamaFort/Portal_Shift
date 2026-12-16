#if UNITY_STANDALONE && !UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace PortalShift
{
    // Opt-in check for desktop players. Uses a separate save, never a player's campaign.
    public sealed partial class Prototype
    {
        bool previewCheck;
        Mouse virtualMouse;

        IEnumerator Click(int action)
        {
            var control = controls.Single(pair => pair.Value == action).Key;
            Physics.SyncTransforms();
            Vector2 point = view.WorldToScreenPoint(control.position);
            if (!Physics.Raycast(view.ScreenPointToRay(point),out var hit) || hit.transform!=control)
            {
                Debug.LogWarning($"Occlusion in chamber {levelIndex+1}: {action} by {hit.transform?.name}");
                var bounds = control.GetComponent<BoxCollider>();
                bool found=false;
                for (int y=-2; y<=2 && !found; y++)
                for (int x=-2; x<=2 && !found; x++)
                {
                    var offset = bounds.center + Vector3.Scale(bounds.size,new Vector3(x*.19f,0,y*.19f));
                    var candidate = view.WorldToScreenPoint(control.TransformPoint(offset));
                    if (!Physics.Raycast(view.ScreenPointToRay(candidate),out hit) || hit.transform!=control) continue;
                    point=candidate;
                    found=true;
                }
                if (!found) throw new System.InvalidOperationException($"No clear mouse target {action} in {level.Name}");
            }
            var state = new MouseState { position = point };
            InputSystem.QueueStateEvent(virtualMouse, state.WithButton(MouseButton.Left));
            yield return null;
            InputSystem.QueueStateEvent(virtualMouse, new MouseState { position = point });
            yield return null;
        }

        void Photograph(string name, Vector3 focus, Vector3 offset)
        {
            var camera = view.transform;
            var oldPosition = camera.position;
            var oldRotation = camera.rotation;
            float oldAspect = view.aspect;
            var oldTarget = RenderTexture.active;
            var target = RenderTexture.GetTemporary(2160,1440,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Default,4);
            var photo = new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
            try
            {
                view.targetTexture = target;
                view.aspect = 1.5f;
                if (offset != Vector3.zero)
                {
                    camera.position = focus + offset;
                    camera.LookAt(focus);
                }
                view.Render();
                RenderTexture.active = target;
                photo.ReadPixels(new Rect(0,0,target.width,target.height),0,0);
                photo.Apply();
                Directory.CreateDirectory("PortalChecks");
                File.WriteAllBytes(Path.Combine("PortalChecks",name+".png"),photo.EncodeToPNG());
                Debug.Log($"Portal Shift PHOTO {name}, {screen}");
            }
            finally
            {
                camera.SetPositionAndRotation(oldPosition,oldRotation);
                view.aspect = oldAspect;
                view.targetTexture = null;
                RenderTexture.active = oldTarget;
                RenderTexture.ReleaseTemporary(target);
                Destroy(photo);
            }
        }

        IEnumerator CheckDesk()
        {
            EyeView(true);
            yield return null;
            Photograph("eye",view.transform.position,Vector3.zero);
            void VerifyPlacement(float expectedScale)
            {
                Require(Mathf.Approximately(board.localScale.x,expectedScale),"Desk scale "+expectedScale);
                var front = board.TransformPoint(new Vector3(.4f,0,0)) - view.transform.position;
                Require(Vector3.Distance(front,new Vector3(0,-.50f,.47f)) < .001f,"Eye placement");
                foreach (var control in controls)
                {
                    if (!DeskButton(control.Value) && control.Value != 9) continue;
                    var p = view.WorldToViewportPoint(control.Key.position);
                    Require(p.z>0 && p.x>0 && p.x<1 && p.y>0 && p.y<1,"Offscreen "+control.Key.name);
                }
            }
            VerifyPlacement(1f);
            HandMode(true);
            foreach (float scale in new[] { .65f, 1f })
            {
                yield return Click(3);
                board.position += Vector3.up*.03f;
                yield return Click(2);
                VerifyPlacement(scale);
            }
            Debug.Log("Portal Shift HEIGHT PASS: 50 cm below eyes, 47 cm forward, recenter at both scales, desk visible.");
            yield return Click(8);
            Require(screen==ScreenId.Pause,"Pause in head view");
            Photo("pause-eye");
            yield return Press(Command.Settings);
            Require(screen==ScreenId.Settings,"Settings via index");
            yield return Press(Command.Placement);
            Require(screen==ScreenId.Placement,"Placement via pause");
            var anchor = panel.position;
            yield return Press(Command.Raise);
            yield return Press(Command.Right);
            yield return Press(Command.Farther);
            var guide=panel.Find("Board footprint");
            Require(panel.position==anchor && guide && guide.position==board.position &&
                guide.rotation==board.rotation && guide.lossyScale==board.lossyScale,"Placement preview");
            var selected = new Vector3(.05f,-.45f,.52f);
            Require(new CampaignSave(SaveKey).PositionCm==new Vector3Int(5,-45,52),"Persisted offsets");
            Photo("placement-eye");
            yield return Press(Command.Back);
            yield return Press(Command.Back);
            yield return Press(Command.Resume);
            foreach (float scale in new[] { .65f, 1f })
            {
                yield return Click(3);
                board.position += Vector3.right*.03f;
                yield return Click(2);
                var centre=board.TransformPoint(new Vector3(.4f,0,0));
                Require(centre==selected && Mathf.Approximately(board.localScale.x,scale),"Reapply position");
            }
            yield return Click(8);
            yield return Press(Command.Settings);
            yield return Press(Command.Placement);
            yield return Press(Command.PositionDefaults);
            Require(new CampaignSave(SaveKey).PositionCm==CampaignSave.DefaultPosition &&
                    !menuKeys.Any(k=>k.command==Command.Erase),"Position reset only");
            yield return Press(Command.Back);
            yield return Press(Command.Back);
            Require(screen==ScreenId.Pause,"Settings lost pause");
            yield return Press(Command.Resume);
            VerifyPlacement(1f);
            Debug.Log("Portal Shift POSITION PASS: pause, guide, adjustment, stored offsets, both scales and defaults.");
            EyeView(false);
            yield return null;
            Transform Key(int id)=>controls.Single(x=>x.Value==id).Key;
            void MouseAt(Vector3 pos,bool down,bool lost=false)
            {
                var state=new MouseState { position=view.WorldToScreenPoint(pos) };
                InputSystem.QueueStateEvent(virtualMouse,state.WithButton(MouseButton.Left,down).WithButton(MouseButton.Right,lost));
            }
            Physics.SyncTransforms();
            var cap=Key(4).Find("Turn cap");
            MouseAt(Key(4).position,false);
            yield return null;
            MouseAt(Key(4).position,true);
            // The turn takes effect on contact. The key then moves away from
            // the stationary fingertip, so sample its full stroke as it happens.
            float timeout=Time.realtimeSinceStartup+1f;
            while(cap.localPosition.y>-.007f && Time.realtimeSinceStartup<timeout)yield return null;
            Require(cap.localPosition.y<=-.007f,"Key travel");
            Require(Mathf.Abs(Quaternion.Angle(board.rotation,Quaternion.identity)-15)<.01f,"Turn on contact");
            Photograph("press",cap.position,new(.085f,.66f,-.57f));
            MouseAt(Key(4).position,false);
            yield return new WaitForSecondsRealtime(.4f);
            if(cap.localPosition.y<-.001f || Mathf.Abs(Quaternion.Angle(board.rotation,Quaternion.identity)-15)>.01f)
                throw new System.Exception("Turn or return failed");
            yield return Click(2);
            yield return null;
            Physics.SyncTransforms();
            if(Quaternion.Angle(board.rotation,Quaternion.identity)>.01f)throw new System.Exception("Centre failed");
            var source=portal.position;
            MouseAt(source,false);
            yield return null;
            MouseAt(source,true);
            yield return null;
            MouseAt(source+Vector3.right*.08f,true);
            yield return null;
            if(grabOwner!=0)throw new System.Exception("Pickup failed");
            MouseAt(source,true,true);
            yield return null;
            if(grabOwner!=-1 || Vector3.Distance(portal.position,source)>.001f)throw new System.Exception("Tracking loss failed");
            MouseAt(source,false);
            yield return null;
            MouseAt(source,true);
            yield return null;
            MouseAt(Key(100).position+board.up*.055f,false);
            yield return null;
            if(slot!=0)throw new System.Exception("Simulated snap failed");
            HandMode(false);
            LoadLevel();
            yield return new WaitForSecondsRealtime(.35f);
            Debug.Log("Portal Shift DESK PASS: press, return, turn, centre, pinch, cancellation and drop.");
        }

        IEnumerator CheckStride(bool afterPortal)
        {
            var bones = robot.GetComponentsInChildren<Transform>();
            var left = bones.Single(t=>t.name=="Foot.L");
            var right = bones.Single(t=>t.name=="Foot.R");
            float start = afterPortal ? exitPad.parent.localPosition.x : 0f;
            float end = afterPortal ? Point(level.DoorApproach).x : entryPad.parent.localPosition.x;
            float limit = Time.realtimeSinceStartup+8f;
            Vector3? first = null;
            float swing = 0;
            while (locked && robot.localPosition.x < end-.002f && Time.realtimeSinceStartup<limit)
            {
                if (robot.localPosition.x > start+.015f)
                {
                    Require(robotAnimator.GetCurrentAnimatorStateInfo(0).IsName("Walk"),
                        $"Missing stride in {level.Name} at x={robot.localPosition.x}");
                    // Measure relative foot motion, excluding root travel, turning and board scale.
                    var stride = robot.InverseTransformPoint(left.position)-robot.InverseTransformPoint(right.position);
                    first ??= stride;
                    swing = Mathf.Max(swing,Vector3.Distance(stride,first.Value));
                }
                yield return null;
            }
            Require(swing>.003f,$"Frozen feet in {level.Name}, after portal={afterPortal}");
            Debug.Log($"Portal Shift STRIDE PASS: {levelIndex+1:D2}, after portal={afterPortal}, swing={swing*1000:F1} mm.");
        }

        IEnumerator PreviewCheck()
        {
            Application.runInBackground = true;
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-portalClip") >= 0)
            { yield return PreviewClip(); yield break; }
            virtualMouse = InputSystem.AddDevice<Mouse>();
            yield return null;
            yield return null;
            yield return CheckMenus();
            Photograph("desk",new(.561f,.02f,-.163f),new(.085f,.66f,-.57f));
            yield return CheckDesk();
            Photograph("01-start",new(.4f,.055f,.38f),new(.90f,1.86f,-1.98f));
            Photograph("01-camera",view.transform.position,Vector3.zero);
            yield return Click(10);
            yield return Click(100);
            if (!locked) { Debug.LogError("First chamber mouse check failed"); Application.Quit(1); yield break; }
            Debug.Log("Portal Shift MOUSE PASS: first mirror and portal.");
            yield return new WaitForSeconds(.85f);
            Require(exitOpen,"Open door inspection");
            var opening = leftDoor.parent.position + new Vector3(0,.085f,.035f);
            Photograph("01-door-left",opening,new(-.18f,.024f,-.408f));
            Photograph("01-door-right",opening,new(.18f,.024f,-.408f));
            float deadline = Time.realtimeSinceStartup + 25;
            while (levelIndex == 0 && Time.realtimeSinceStartup < deadline) yield return null;
            if (levelIndex != 1 || new CampaignSave(SaveKey).Cleared != 1)
            { Debug.LogError("First chamber transition failed"); Application.Quit(1); yield break; }

            for (int index = 1; index < Campaign.Levels.Length; index++)
            {
                if (levelIndex != index || new CampaignSave(SaveKey).Cleared != index)
                { Debug.LogError($"Wrong chamber or save before {index+1}"); Application.Quit(1); yield break; }
                bool photo = index == 12 || index == 19;
                Time.timeScale = level.UsesRobotPortal || index==1 ? 1f : 5f;
                deadline = Time.realtimeSinceStartup + 30;
                yield return null;
                if (index==8 || index==12)
                {
                    Require(bridge && !bridge.gameObject.activeSelf,"Empty bridge well");
                    if(index==8) Photo("09-approach");
                    if(index==12) Photograph("13-shaft",Point(level.PortalGap,.02f),new(.12f,.58f,-.46f));
                    Photograph($"{index+1:D2}-gap",Point(level.Crossing,.018f),new(.21f,.54f,-.52f));
                }
                Require(level.Staged == (stageGuide != null),"Stage guide only on staged routes");
                if(level.Staged)
                {
                    var actions=RouteGuide.Solve(level);
                    string[] targets = { "портал", "мост", "дверь" };
                    for(int step=0;step<3;step++)
                    {
                        if(index==15 && step==0)
                        {
                            foreach (bool enabled in new[] { false, true })
                            {
                                yield return Click(8);
                                yield return Press(Command.Settings);
                                yield return Press(Command.Hints);
                                yield return Press(Command.Back);
                                yield return Press(Command.Resume);
                                Require(stageGuide.gameObject.activeInHierarchy==enabled,"Toggle stage guide");
                            }
                            Photo("16-start");
                            Photograph("16-guide",stageGuide.position+Vector3.down*.09f,new(.12f,.54f,-1.23f));
                        }
                        Require(stageGuide.gameObject.activeInHierarchy && stageNumber.text==$"{step+1}/3" &&
                            stageInstruction.text.Contains(targets[step]),$"Stage guide {index+1}/{step+1}");
                        foreach(int command in actions[step]) yield return Click(command);
                        Require(locked && !stageGuide.gameObject.activeSelf,"Hide guide while walking");
                        if(step<2)
                        {
                            if(step==0) yield return CheckStride(false);
                            if(index==15 && step==0)
                            {
                                while(robot.localScale.x>.9f && locked && Time.realtimeSinceStartup<deadline) yield return null;
                                Require(locked && robot.localScale.x<.9f,"Portal animation");
                                yield return Freeze("teleport");
                            }
                            if(index==15 && step==1)
                            {
                                Require(deploying,"Bridge deployment");
                                yield return Freeze("bridge");
                            }
                            if(step==1) yield return CheckStride(true);
                            while(locked && Time.realtimeSinceStartup<deadline)yield return null;
                            if(stage!=step+1 || locked || completed)
                            { Debug.LogError($"Checkpoint failed {index+1}/{step}"); Application.Quit(1); yield break; }
                            Require(robotAnimator.GetCurrentAnimatorStateInfo(0).IsName("Idle"),"Idle at safe stop");
                            if(index==15 && step==0)
                            {
                                var point=robot.localPosition;
                                int mirrorsBefore=rotation, socketBefore=slot, cubeBefore=cubeSlot;
                                yield return Click(8);
                                yield return Press(Command.Home);
                                yield return Press(Command.Start);
                                Require(stage==1 && point==robot.localPosition && rotation==mirrorsBefore &&
                                    slot==socketBefore && cubeSlot==cubeBefore, "Resume after portal");
                                Debug.Log("Portal Shift CHECKPOINT PASS: landing, mirrors, portal and cube restored.");
                            }
                            if(index==19) Photograph("20-stop"+step,view.transform.position,Vector3.zero);
                        }
                    }
                }
                else
                {
                    yield return Click(100);
                    if(level.CubeSlots.Length>0)yield return Click(200+level.ClearDock);
                    int presses=level.Linked(rotation^level.Solution);
                    for(int i=0;i<level.RealCount;i++)
                        if((presses & (1<<i))!=0)yield return Click(10+i);
                }
                if(index==1)
                {
                    Require(rays[0].Jump>0 && rays[0].Cells[rays[0].Jump-1]==level.PortalExit &&
                        segments[1].GetPosition(0)==Point(level.Sockets[slot]),"Orange entrance");
                    Photo("02-reverse");
                }
                yield return new WaitForSeconds(1.15f);
                if (!locked || !exitOpen)
                { Debug.LogError("Door state failed in "+(index+1)); Application.Quit(1); yield break; }
                if (index==8)
                {
                    Require(bridge.gameObject.activeSelf && !deploying,"Powered bridge");
                    Photograph("09-on",Point(level.Crossing,.018f),new(.21f,.54f,-.52f));
                }
                if (index==1)
                {
                    while(robot.localPosition.x<.12f && Time.realtimeSinceStartup<deadline)yield return null;
                    yield return Freeze("walk");
                    while(doorTravel>=1 && Time.realtimeSinceStartup<deadline)yield return null;
                    Require(!completed && doorTravel>0,"Closing window");
                    yield return Freeze("shutters");
                }
                if (photo) Photograph(index==12 ? "13-route" : "20-finale", new(.4f,.055f,.38f),new(.90f,1.86f,-1.98f));
                if (level.UsesRobotPortal && !level.Staged)
                {
                    yield return CheckStride(false);
                    if (index==12) Photograph("13-crossing",new(.435f,.115f,.77f),new(.28f,.61f,-1.18f));
                    yield return CheckStride(true);
                }
                while (levelIndex == index && !completed && Time.realtimeSinceStartup < deadline) yield return null;
                if (!completed || robot.gameObject.activeSelf || exitOpen)
                { Debug.LogError($"Exit failed in {index+1}"); Application.Quit(1); yield break; }
                if(index==1) yield return Freeze("advance");
                if (index + 1 < Campaign.Levels.Length)
                    while (levelIndex == index && Time.realtimeSinceStartup < deadline) yield return null;
            }
            while(screen!=ScreenId.Finale && Time.realtimeSinceStartup<deadline)yield return null;
            Require(new CampaignSave(SaveKey).Finished && screen==ScreenId.Finale,"Final save");
            Photo("finale");
            yield return Press(Command.Credits);
            yield return Press(Command.Back);
            yield return Press(Command.Levels);
            Require(page==3,"Final page");
            Photo("selection");
            yield return Press(Command.Prev);
            yield return Press(Command.Prev);
            yield return Press(Command.Prev);
            yield return Press(Command.Chamber);
            Require(replay && levelIndex==0,"Replay first");
            yield return Click(10);
            yield return Click(100);
            deadline=Time.realtimeSinceStartup+15;
            while(screen==ScreenId.Play && Time.realtimeSinceStartup<deadline)yield return null;
            Require(screen==ScreenId.Levels && new CampaignSave(SaveKey).Finished,"Replay lost progress");
            yield return Press(Command.Back);
            yield return Press(Command.Settings);
            yield return Press(Command.Reset);
            yield return Press(Command.Back);
            Require(new CampaignSave(SaveKey).Finished,"Cancel reset");
            yield return Press(Command.Reset);
            yield return Press(Command.Erase);
            var fresh = new CampaignSave(SaveKey);
            Require(!fresh.Started && fresh.Cleared==0 && Mathf.Approximately(fresh.Volume,.9f) &&
                screen==ScreenId.Home,"Reset or settings");
            Debug.Log("Portal Shift UI PASS: actual keys, settings, unlocks, replay, cancel and confirm reset.");
            Debug.Log("Portal Shift PLAYER PASS: all 20 chambers by virtual mouse, saves, live bridges, robot portals and finale.");
            Application.Quit(0);
        }

        static void Require(bool ok,string message)
        {
            if (!ok) throw new System.InvalidOperationException("CHECK FAIL " + message);
        }

        void Photo(string name) => Photograph(name,view.transform.position,Vector3.zero);

        IEnumerator Press(Command command)
        {
            var key=menuKeys.Single(k=>k.command==command);
            var center=key.bounds.center;
            var point=view.WorldToScreenPoint(panel.TransformPoint(new(center.x,center.y,-.021f)));
            Require(point.x>0 && point.x<Screen.width && point.y>0 && point.y<Screen.height,"Offscreen "+command);
            var state=new MouseState{ position=point };
            InputSystem.QueueStateEvent(virtualMouse,state);
            yield return null;
            InputSystem.QueueStateEvent(virtualMouse,state.WithButton(MouseButton.Left));
            yield return null;
            if (!simulateHand) Require(pending[0]==(int)command,"Button press "+command);
            InputSystem.QueueStateEvent(virtualMouse,new MouseState{ position=point });
            yield return null;
            yield return null;
        }

        IEnumerator CheckMenus()
        {
            Require(screen==ScreenId.Home && !layout && !save.Started,"Startup");
            Photo("main");
            EyeView(true);
            yield return null;
            Photo("main-eye");
            EyeView(false);
            yield return Press(Command.Help);
            Photo("help");
            yield return Press(Command.Credits);
            Photo("credits");
            yield return Press(Command.Back);
            yield return Press(Command.Back);
            yield return Press(Command.Levels);
            Require(!menuKeys.Any(k=>(int)k.command>=(int)Command.Chamber),"Locked chapters");
            Photo("locked");
            for(int i=1;i<=3;i++)yield return Press(Command.Next);
            Require(page==3 && !menuKeys.Any(k=>(int)k.command>=(int)Command.Chamber),"Locked last page");
            yield return Press(Command.Back);
            yield return Press(Command.Settings);
            yield return Press(Command.Softer);
            yield return Press(Command.Hints);
            yield return Press(Command.Scale);
            var stored=new CampaignSave(SaveKey);
            Require(!stored.Hints && Mathf.Approximately(stored.Volume,.9f) && stored.Scale==.65f,"Saved settings");
            yield return Press(Command.Scale);
            yield return Press(Command.Hints);
            yield return Press(Command.Center);
            Photo("settings");
            yield return Press(Command.Placement);
            Photo("placement");
            yield return Press(Command.Nearer);
            yield return Press(Command.Nearer);
            Require(!menuKeys.Any(k=>k.command==Command.Nearer) && save.PositionCm.z==37,
                "Minimum distance key disabled");
            yield return Press(Command.PositionDefaults);
            yield return Press(Command.Back);
            yield return Press(Command.Reset);
            Photo("confirm");
            yield return Press(Command.Back);
            yield return Press(Command.Back);
            HandMode(true);
            yield return Press(Command.Settings);
            Require(screen==ScreenId.Settings,"Index settings");
            yield return Press(Command.Back);
            yield return Press(Command.Start);
            HandMode(false);
            Require(screen==ScreenId.Play && layout && levelIndex==0,"Start with hand");
        }

        IEnumerator Freeze(string phase)
        {
            yield return Click(8);
            Require(screen==ScreenId.Pause,"Pause "+phase);
            var at=robot.localPosition;
            var size=robot.localScale;
            float door=doorTravel;
            var span=bridge ? bridge.localScale : Vector3.zero;
            int cleared=save.Cleared;
            int room=levelIndex;
            bool done=completed;
            if(phase=="teleport")Photo("pause");
            yield return new WaitForSecondsRealtime(phase=="advance" ? 1.65f : .45f);
            Require(screen==ScreenId.Pause && at==robot.localPosition && size==robot.localScale &&
                door==doorTravel && (!bridge || span==bridge.localScale) && cleared==new CampaignSave(SaveKey).Cleared &&
                levelIndex==room && completed==done,"Paused "+phase);
            yield return Press(Command.Resume);
            Require(screen==ScreenId.Play,"Resume "+phase);
            Debug.Log("Portal Shift FREEZE PASS: "+phase);
        }
    }
}
#endif
