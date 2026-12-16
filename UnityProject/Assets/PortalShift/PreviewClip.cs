#if UNITY_STANDALONE && !UNITY_EDITOR
using System.Collections;
using System.IO;
using UnityEngine;

namespace PortalShift
{
    public sealed partial class Prototype
    {
        // Optional capture in the same isolated profile as -portalCheck.
        // Each frame comes from the game camera at a fixed simulation step.
        bool capturingClip;
        IEnumerator PreviewClip()
        {
            const int fps=24;
            Time.captureFramerate=fps;
            Directory.CreateDirectory("PortalFrames");
            var target=RenderTexture.GetTemporary(1296,864,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Default,4);
            var pixels=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
            int frame=0;
            IEnumerator Capture(int count)
            {
                for (int i=0;i<count;i++)
                {
                    yield return null;
                    var previous=RenderTexture.active;
                    view.targetTexture=target;
                    view.Render();
                    RenderTexture.active=target;
                    pixels.ReadPixels(new Rect(0,0,target.width,target.height),0,0,false);
                    view.targetTexture=null;
                    RenderTexture.active=previous;
                    File.WriteAllBytes($"PortalFrames/{frame++:D4}.jpg",pixels.EncodeToJPG(90));
                }
            }

            capturingClip = true;
            HandMode(true);
            IEnumerator PressWithIndex(Vector3 surface,Vector3 normal,Vector3 side,int frames)
            {
                for (int i=0;i<frames;i++)
                {
                    float t=(float)i/(frames-1);
                    UpdateFinger(0,surface+normal*Mathf.Lerp(.053f,-.004f,t)+side*(.028f*(1-t)),null);
                    yield return Capture(1);
                }
            }
            IEnumerator TouchMenu(Command id)
            {
                var center=menuKeys.Find(k=>k.command==id).bounds.center;
                var surface=panel.TransformPoint(new Vector3(center.x,center.y,PanelTop));
                yield return PressWithIndex(surface,-panel.forward,panel.right,14);
            }

            save.Complete(0);
            Show(ScreenId.Home);
            yield return Capture(15);
            yield return TouchMenu(Command.Start);
            Require(screen==ScreenId.Play && levelIndex==1,"Index start");
            yield return Capture(19);
            var origin=portal.position;
            var destination=board.TransformPoint(Point(level.Sockets[0]));
            void Pose(Vector3 p,bool closed) =>
                UpdatePinch(0,p,p+Vector3.right*(closed?.010f:.050f));
            Pose(origin,false);
            Pose(origin,true);
            for (int i=0;i<=19;i++)
            {
                float t=i/19f;
                Pose(Vector3.Lerp(origin,destination,t)+Vector3.up*(Mathf.Sin(t*Mathf.PI)*.088f),true);
                yield return Capture(1);
            }
            Pose(destination,false);
            Cancel(0);
            Require(slot==0,"Clip drop");
            yield return Capture(15);
            Activate(10);
            Require(locked && rays[0].Jump>0,"Clip reverse route");
            yield return Capture(63);
            UnloadLevel();
            for (int i=1;i<15;i++) save.Complete(i);
            levelIndex=15;
            LoadLevel();
            var moves=RouteGuide.Solve(level);
            foreach (int action in moves[0])
            {
                Activate(action);
                yield return Capture(5);
            }
            var pause=keys.Find(k=>k.action==8).face.parent;
            yield return PressWithIndex(pause.TransformPoint(Vector3.up*KeyTop),pause.up,pause.right,15);
            Require(locked && robot.localScale.x<1 && screen==ScreenId.Pause,"Index pause during teleport");
            yield return Capture(18);
            yield return TouchMenu(Command.Resume);
            Require(screen==ScreenId.Play,"Index resume");
            yield return Capture(39);
            Require(!locked && stage==1,"Clip checkpoint");
            foreach (int action in moves[1])
            {
                Activate(action);
                yield return Capture(8);
            }
            yield return Capture(47);
            RenderTexture.ReleaseTemporary(target);
            Destroy(pixels);
            save.ResetProgress();
            Debug.Log($"Portal Shift CLIP PASS: {frame} frames at {fps} fps.");
            Application.Quit(0);
        }
    }
}
#endif
