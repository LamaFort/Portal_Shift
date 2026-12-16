using UnityEngine;

namespace PortalShift
{
    public sealed partial class Prototype
    {
        Texture2D opticalViews;
        Material liftBlue, liftAmber;

        void BindOptics()
        {
            var next = Resources.Load<Texture2D>($"ChamberViews/{levelIndex+1:D2}");
            foreach (var field in new[] { fieldBlue,fieldAmber })
            {
                field.SetTexture("_Views",next);
                field.SetFloat("_Back",backEdge);
            }
            chamberFinish.SetTexture("_ReflectionAtlas",next);
            chamberFinish.SetFloat("_HasReflection",next?1:0);
            chamberFinish.SetFloat("_Back",backEdge);
            chamberFinish.SetVector("_ProbeCentre",Point(level.PortalExit));
            if (opticalViews && next!=opticalViews) Resources.UnloadAsset(opticalViews);
            opticalViews=next;
            fieldBlue.SetFloat("_Yaw",1);
            fieldAmber.SetFloat("_Yaw",-1);
        }

        void AlignOptics()
        {
            // Both fields go dark together while the movable lens is off its socket.
            // A cancelled drag snaps it back and restores the same pair of views.
            bool linked=opticalViews && !(grabOwner>=0 && pending[grabOwner]==1);
            fieldBlue.SetFloat("_HasView",linked?1:0);
            fieldAmber.SetFloat("_HasView",linked?1:0);
            if (!linked) return;
            var exit=Point(level.PortalExit);
            var entry=portal.localPosition;
            fieldBlue.SetVector("_Entry",entry);
            fieldBlue.SetVector("_Remote",exit);
            fieldBlue.SetFloat("_ViewIndex",0);
            fieldAmber.SetVector("_Entry",exit);
            fieldAmber.SetVector("_Remote",entry);
            fieldAmber.SetFloat("_ViewIndex",slot+1);
        }

#if UNITY_EDITOR
        // Used in an isolated editor preview scene. Only fixed geometry is
        // photographed: the optics keep a valid static view after a puzzle edit.
        public void CreateOpticsBakeRoom(int index)
        {
            levelIndex=index;
            level=Campaign.Levels[index];
            desktop=false;
            PrepareArt();
            layout=Group("Optics bake room",transform,Vector3.zero);
            BuildChassis();
            BuildCircuits(true);
            MakeExitFrame();
            foreach (var socket in level.Sockets) MakeSocket(socket,false);
            foreach (var socket in level.CubeSlots) MakeSocket(socket,true);
            chamberLighting.SetStaticOptics(level);
            chamberFinish.SetMatrix("_ChamberFromWorld",layout.worldToLocalMatrix);
            LightChamber();
            // The desktop/MR model is cut away on the observer's side. Close
            // that section for the view from inside a lens, including the roof.
            Model("Camera-only enclosure",layout,Vector3.zero,m =>
            {
                for (int i=0;i<6;i++)
                {
                    float x=-.044f+i*.176f;
                    m.Box(new(x,.155f,-.121f),new(.173f,.319f,.018f),i==0||i==4?Gunmetal:Bone,.002f,.002f);
                    m.Box(new(x,.233f,-.110f),new(.144f,.010f,.005f),Ice,emission:.92f);
                }
                for (int i=0;i<5;i++)
                {
                    float step=(backEdge+.13f)/5, z=-.12f+step*(i+.5f);
                    m.Box(new(.940f,.158f,z),new(.020f,.323f,step-.003f),
                        i==1||i==3?Gunmetal:Bone,.002f,.002f);
                    m.Box(new(-.155f,.161f,z),new(.022f,.328f,step-.003f),Bone,.002f,.002f);
                    m.Box(new(.926f,.203f,z),new(.007f,.007f,step*.86f),Ice,emission:.88f);
                }
                m.Box(new(.39f,.361f,(backEdge-.12f)*.5f),new(1.11f,.025f,backEdge+.16f),Gunmetal);
                for (int i=0;i<4;i++)
                {
                    float x=.003f+i*.233f;
                    m.Box(new(x,.345f,(backEdge-.12f)*.5f),new(.036f,.009f,backEdge+.09f),Ice,emission:.9f);
                }
            });
        }
#endif
    }
}
