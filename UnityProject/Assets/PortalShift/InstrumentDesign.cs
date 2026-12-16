using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PortalShift
{
    public sealed partial class Prototype
    {
        static readonly Color32 Porcelain = new(224,225,216,255);
        static readonly Color32 Bone = new(196,202,198,255);
        static readonly Color32 Gunmetal = new(55,66,73,255);
        static readonly Color32 Graphite = new(32,40,47,255);
        static readonly Color32 Recess = new(15,22,28,255);
        static readonly Color32 Aluminium = new(142,156,163,255);
        static readonly Color32 Ochre = new(225,151,55,255);
        static readonly Color32 Cyan = new(65,197,245,255);
        static readonly Color32 Orange = new(255,132,48,255);
        static readonly Color32 Ice = new(206,242,250,255);
        static readonly Color32 LaserRed = new(255,43,6,255);
        static readonly Quaternion FloorFacing = Quaternion.Euler(90,0,0);
        static readonly Quaternion WallFacing = Quaternion.Euler(-90,0,0);

        readonly Dictionary<string,Mesh> deviceMeshes = new();
        readonly List<Mesh> chamberMeshes = new();
        readonly List<Material> artMaterials = new();
        Material chamberFinish, bridgeFinish, circuitFinish, linkFinish, fieldBlue, fieldAmber, lettering;
        Material laserLight;
        Material railGlass, contactInk, blueSpill, amberSpill, stageFinish, windowGlass, strikeInk;
        readonly List<(Transform back, Transform front)> reflectionSpots = new();
        Font chamberFont;
        Mesh card;
        ChamberLighting chamberLighting;
        Matrix4x4 lastWorldToChamber;
        Transform rearWall, sideWall, nextKey;
        float backEdge = .902f, framedAspect, previousShadowDistance;
        bool shadowDistanceChanged;
        TextMesh actionHint;
        Transform stageGuide;
        TextMesh stageNumber, stageInstruction;
        string lastHint;
        MaterialPropertyBlock keyTint;
        const int TypeSize = 88;

        void PrepareArt()
        {
            keyTint = new MaterialPropertyBlock();
            var finishMap = Resources.Load<Texture2D>("PanelFinish");
            chamberFinish = MaterialFor("Instrument");
            chamberFinish.SetTexture("_FinishMap",finishMap);
            chamberLighting = new ChamberLighting();
            chamberFinish.SetTexture("_Irradiance",chamberLighting.Texture);
            circuitFinish = new Material(chamberFinish);
            artMaterials.Add(circuitFinish);
            bridgeFinish = new Material(chamberFinish);
            artMaterials.Add(bridgeFinish);
            linkFinish = new Material(chamberFinish);
            artMaterials.Add(linkFinish);
            fieldBlue = MaterialFor("TransferField");
            fieldBlue.SetColor("_Tint",new Color(.025f,.60f,1f));
            fieldAmber = MaterialFor("TransferField");
            fieldAmber.SetColor("_Tint",new Color(1f,.42f,.055f));
            liftBlue = new Material(fieldBlue);
            liftAmber = new Material(fieldAmber);
            artMaterials.Add(liftBlue);
            artMaterials.Add(liftAmber);
            laserLight = MaterialFor("ChamberBeam");
            laserLight.SetColor("_Tint",LaserRed);
            windowGlass = MaterialFor("ObservationGlass");
            railGlass=MaterialFor("ObservationGlass");
            railGlass.SetFloat("_Rail",1);
            contactInk = MaterialFor("ChamberDecal");
            contactInk.color = new Color(.038f,.050f,.063f,.58f);
            strikeInk = MaterialFor("ChamberDecal");
            strikeInk.color = LaserRed;
            strikeInk.SetFloat("_Hot",1f);
            blueSpill = MaterialFor("ChamberDecal");
            blueSpill.color = new Color(.12f,.72f,1f,.33f);
            amberSpill = MaterialFor("ChamberDecal");
            amberSpill.color = new Color(1f,.45f,.09f,.29f);
            if (desktop)
            {
                stageFinish = MaterialFor("ChamberStage");
                stageFinish.SetTexture("_FinishMap",finishMap);
            }
            chamberFont = Resources.Load<Font>("ChamberType/PTSans");
            lettering = MaterialFor("ChamberLettering");
            Font.textureRebuilt += UpdateLetterAtlas;
            chamberFont.RequestCharactersInTexture("АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюя+°ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 /.-",TypeSize);
            UpdateLetterAtlas(chamberFont);
            card = new Mesh { name = "Optical surface" };
            card.vertices = new Vector3[] { new(-1,-1,0), new(1,-1,0), new(1,1,0), new(-1,1,0) };
            card.uv = new Vector2[] { new(0,0), new(1,0), new(1,1), new(0,1) };
            card.triangles = new[] { 0,2,1,0,3,2 };
            card.UploadMeshData(true);
        }

        Material MaterialFor(string resource)
        {
            var material = new Material(Resources.Load<Shader>(resource));
            artMaterials.Add(material);
            return material;
        }

        void UpdateLetterAtlas(Font changed)
        {
            if (changed == chamberFont && lettering) lettering.mainTexture = changed.material.mainTexture;
        }

        static Transform Group(string title, Transform parent, Vector3 position)
        {
            var group = new GameObject(title).transform;
            group.SetParent(parent,false);
            group.localPosition = position;
            return group;
        }

        static void RenderMesh(Transform node, Mesh mesh, Material material, bool shadows = true)
        {
            node.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = node.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            renderer.receiveShadows = shadows;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        // Repeated devices share a mesh across all levels. Architecture depends
        // on the current grid and is released on transition.
        Transform Model(string label, Transform parent, Vector3 position, Action<ChamberMesh> draw,
            string template = null, Material material = null)
        {
            var node = Group(label,parent,position);
            Mesh mesh = null;
            if (template != null) deviceMeshes.TryGetValue(template,out mesh);
            if (!mesh)
            {
                var geometry = new ChamberMesh();
                draw(geometry);
                mesh = geometry.Bake(label);
                if (template == null) chamberMeshes.Add(mesh);
                else deviceMeshes.Add(template,mesh);
            }
            RenderMesh(node,mesh,material ? material : chamberFinish);
            return node;
        }

        Transform Card(string label, Transform parent, Vector3 position, Quaternion rotation,
            Vector2 radii, Material material)
        {
            var node = Group(label,parent,position);
            node.localRotation = rotation;
            node.localScale = new Vector3(radii.x,radii.y,1);
            RenderMesh(node,card,material,false);
            return node;
        }

        static void Target(Transform root, Vector3 size, Vector3 center = default)
        {
            var hit = root.gameObject.AddComponent<BoxCollider>();
            hit.center = center;
            hit.size = size;
        }

        TextMesh Print(string name, string value, Transform parent, Vector3 position,
            Quaternion rotation, float height, Color32 color, TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            var node = Group(name,parent,position);
            node.localRotation = rotation;
            var type = node.gameObject.AddComponent<TextMesh>();
            type.font = chamberFont;
            type.fontSize = TypeSize;
            chamberFont.GetCharacterInfo('H',out var cap,TypeSize);
            type.characterSize = height * 10 / Mathf.Max(cap.glyphHeight,1);
            type.anchor = anchor;
            type.color = color;
            type.text = value;
            var renderer = type.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = lettering;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return type;
        }

        void BuildStageGuide()
        {
            stageGuide = Model("Stage guide",rearWall,new(.277f,.183f,-.044f),m =>
            {
                Plate(m,0,0,0,544,120,14,Gunmetal,7,.2f);
                Plate(m,0,0,-7,534,110,4,Recess,5);
                Plate(m,-176,0,-10,2,70,2,Turquoise,0,.9f);
            },"Stage guide");
            stageNumber = Print("Step","",stageGuide,Mm(-221,0,-12),Quaternion.identity,
                .026f,Turquoise,TextAnchor.MiddleCenter);
            Print("Objective","Открывайте путь поэтапно",stageGuide,Mm(-155,21,-12),
                Quaternion.identity,.020f,Ice);
            stageInstruction = Print("Next target","",stageGuide,Mm(-155,-20,-12),
                Quaternion.identity,.0155f,Amber);
        }

        void UpdateStageGuide()
        {
            if (!stageGuide) return;
            stageGuide.gameObject.SetActive(save.Hints && !locked);
            if (!stageGuide.gameObject.activeSelf) return;
            stageNumber.text = stage==0 ? "1/3" : stage==1 ? "2/3" : "3/3";
            stageInstruction.text = stage switch
            {
                0 => "Сначала направьте луч на портал",
                1 => "Перенаправьте тот же луч на мост",
                _ => "Тем же лучом откройте дверь"
            };
        }

        void BuildControlDesk()
        {
            stageGuide = null;
            if (level.Staged) BuildStageGuide();
            var desk = Group("Operator controls",layout,new Vector3(.4f,-.020f,-.163f));
            desk.localRotation = Quaternion.Euler(-14,0,0);
            Model("Recessed console",desk,Vector3.zero,m =>
            {
                m.Box(Vector3.zero,new(1.0f,.038f,.144f),Gunmetal,.012f,.004f,.47f);
                m.Box(new(-.305f,.021f,0),new(.357f,.012f,.109f),Recess,.006f,.002f);
                m.Box(new(-.468f,.029f,0),new(.003f,.002f,.072f),Aluminium);
                for (int i=0;i<4;i++)
                {
                    float x=i%2==0?-.491f:.491f, z=i<2?-.056f:.056f;
                    m.Barrel(new(x,.019f,z),new(x,.021f,z),.003f,Aluminium,.5f,8);
                }
            },"Operator console");
            Model("Circuit lamp",desk,new(-.452f,.030f,.017f),m =>
                m.Box(Vector3.zero,new(.010f,.002f,.012f),Color.white,.002f,0,.2f,.9f),
                "Console lamp",circuitFinish);
            status = Print("Route locked","Receiver unpowered",desk,new(-.438f,.030f,.021f),
                FloorFacing,.014f,Ice);
            actionHint = Print("Interaction hint","",desk,new(-.452f,.030f,-.023f),
                FloorFacing,.0085f,Bone);
            lastHint=null;
            SetActionHint(-1);

            // Kept below the display and away from the push-button row.
            var grip = Model("Board grip",desk,new(-.305f,.003f,-.092f),m =>
            {
                foreach (float x in new[] { -.094f, .094f })
                    m.Box(new(x,0,.012f),new(.023f,.031f,.050f),Gunmetal,.004f,.003f);
                m.Box(Vector3.zero,new(.208f,.029f,.030f),Graphite,.006f,.003f,.48f);
                m.Box(new(0,.015f,0),new(.132f,.002f,.011f),Ochre,.003f,.0005f,.2f,.7f);
                for (int i=-2;i<=2;i++)
                    m.Box(new(i*.012f,.016f,0),new(.003f,.002f,.011f),Gunmetal);
            },"Board grip");
            Target(grip,new(.19f,.04f,.04f));
            controls.Add(grip,9);
            keys.Clear();
            ConsoleKey(desk,"Place",2,-.073f);
            ConsoleKey(desk,"Scale",3,.026f);
            ConsoleKey(desk,"Turn",4,.125f);
            ConsoleKey(desk,"Reset",5,.224f);
            ConsoleKey(desk,"Pause",8,.323f);
            nextKey=ConsoleKey(desk,"Next",7,.422f);
        }

        sealed class Keycap
        {
            public Transform face;
            public Renderer finish;
            public TextMesh label;
            public int action;
            public float travel, glow;
        }

        readonly List<Keycap> keys=new(6);
        readonly int[] hover={-1,-1};
        int pulse=-1;
        float pulseEnd;

        Transform ConsoleKey(Transform parent,string title,int action,float x)
        {
            const float width=.094f;
            var key=Model(title,parent,new Vector3(x,.027f,0),m=>
                m.Box(new(0,-.006f,0),new(width,.012f,.088f),Recess,.007f,.002f),"Key socket");
            Target(key,new Vector3(width,.035f,.09f));
            controls.Add(key,action);
            var face=Model(title+" cap",key,Vector3.zero,m=>
            {
                m.Box(new(0,.005f,0),new(width-.008f,.016f,.079f),Gunmetal,.005f,.002f,.52f);
                DrawKeySymbol(m,action,new(0,.0145f,.014f));
            });
            var label=Print(title+" lettering",action switch {2=>"ЦЕНТР",3=>"МАСШТАБ",4=>"ПОВОРОТ",5=>"СБРОС",8=>"ПАУЗА",_=>"ДАЛЕЕ"},
                face,new(0,.014f,-.017f),FloorFacing,.011f,Ice,TextAnchor.MiddleCenter);
            keys.Add(new Keycap{face=face,finish=face.GetComponent<Renderer>(),label=label,action=action});
            return key;
        }

        static void DrawKeySymbol(ChamberMesh mesh,int action,Vector3 centre)
        {
            Color32 ink=action==5?Ochre:Ice;
            Vector3 At(float x,float z)=>centre+new Vector3(x,0,z)*.011f;
            void Line(float a,float b,float c,float d)=>mesh.Strut(At(a,b),At(c,d),.0025f,.0012f,ink);
            if(action==2)
            {
                mesh.Ring(centre,FloorFacing,new(.009f,.009f),.002f,.0012f,ink);
                for(int sign=-1;sign<=1;sign+=2)
                {
                    Line(.54f*sign,0,1.18f*sign,0);
                    Line(0,.54f*sign,0,1.18f*sign);
                }
            }
            else if(action==3)
            {
                Line(-.94f,-.94f,.94f,.94f);
                foreach(int sign in new[]{-1,1})
                {
                    Line(sign,sign,sign*.15f,sign);
                    Line(sign,sign,sign,sign*.15f);
                }
            }
            else if(action==5)
            {
                // Return to the starting position: a left arrow against a stop bar.
                Line(-1,-.83f,-1,.83f);
                Line(1,0,-.58f,0);
                Line(.08f,.66f,-.58f,0);
                Line(.08f,-.66f,-.58f,0);
            }
            else if(action==8)
            {
                foreach (float x in new[] { -.48f, .48f })
                    mesh.Box(At(x,0),new(.005f,.0012f,.021f),ink);
            }
            else if(action==7)
            {
                Line(-.8f,.9f,.2f,0);
                Line(-.8f,-.9f,.2f,0);
                Line(.65f,-1,.65f,1);
            }
            else
            {
                // Both heads meet the end of the same 270 degree arc, along its tangent.
                float sign=action==4?1:-1;
                mesh.Ring(centre,FloorFacing,new(.011f,.011f),.0025f,.0012f,ink,sides:42,
                    start:sign>0?90:180,sweep:270);
                Line(-.05f*sign,.88f,.36f*sign,.88f);
                Line(-.14f*sign,1.39f,.42f*sign,.88f);
                Line(-.14f*sign,.37f,.42f*sign,.88f);
            }
        }

        void AnimateKeys()
        {
            foreach(var key in keys)
            {
                int id=key.action;
                bool enabled=id!=7 || completed;
                bool hot=enabled && (hover[0]==id || hover[1]==id);
                bool down=enabled && ((pulse==id && Time.unscaledTime<pulseEnd) ||
                    (hover[0]==id && pending[0]==id) || (hover[1]==id && pending[1]==id));
                float glow=down?2:hot?1:enabled?0:-1;
                float stroke=enabled ? Stroke(id) : 0;
                float travel=Mathf.MoveTowards(key.travel,down?1:stroke,Time.unscaledDeltaTime*(down||stroke>0?22:8));
                if(key.travel==travel && key.glow==glow)continue;
                key.travel=travel;
                key.glow=glow;
                key.face.localPosition=Vector3.down*(.008f*Mathf.SmoothStep(0,1,travel));
                Color tint=id==5?new Color(1.75f,1.18f,.57f):new Color(.62f,1.24f,1.62f);
                keyTint.SetColor("_Color",!enabled?Color.gray:Color.Lerp(Color.white,tint,Mathf.Max(travel,hot?.56f:0)));
                key.finish.SetPropertyBlock(keyTint);
                key.label.color=!enabled?Color.gray:hot||down?Color.white:Ice;
            }
        }

        void SetNextReady(bool ready)
        {
            if (!nextKey) return;

            nextKey.GetComponent<BoxCollider>().enabled = ready;
        }

        void SetActionHint(int action)
        {
            if (!actionHint) return;
            string message;
            if (save == null || !save.Hints) message = "";
            else if (action == 9) message = desktop && !simulateHand ? "M · захват ручки" : "Щипок · потяните за ручку";
            else if (DeskButton(action)) message = simulateHand ? "ЛКМ · нажать пальцем" : desktop ? "Нажмите кнопку" : "Нажмите указательным пальцем";
            else if (simulateHand) message = grabOwner>=0?"ЛКМ отпустить · ПКМ отменить":"ЛКМ · щипок    M · выход";
            else if (locked) message = completed ? "Робот внутри" : "Путь свободен";
            else if (action >= 200 || action == 6) message = "Переместить куб";
            else if (grabOwner >= 0) message = "Вне кольца — отмена";
            else if (action >= 100 || action == 1) message = "Переместить портал";
            else if (action >= 10) message = action-10<level.Pairs*2 && action%2==0 ? "Повернуть оба зеркала пары" : "Повернуть зеркало на 90°";
            else if (level.Staged) message = stage==0?"Один луч на весь путь":stage==1?"Робот прошёл портал":"Робот перешёл мост";
            else if (levelIndex == 0) message = desktop ? "Клик по зеркалу или слоту" : "Щипок · переносите в кольцо";
            else if (levelIndex == 1) message = "Вход через оранжевый портал";
            else if (level.Pairs>0 && levelIndex<8) message="А+ вращает пару, А только себя";
            else if (level.UsesBridge && (power & Power.Bridge)==0) message = "Направьте луч на приёмник «МОСТ»";
            else if (level.UsesRobotPortal && (power & Power.Link)==0) message = "Включите ПОРТАЛ";
            else if (level.Circuits.Length > 1) message = "Подайте питание на ДВЕРЬ";
            else message = level.CubeSlots.Length > 0 ? "Освободите путь лучу" : "Направьте луч на приёмник";
            if (lastHint == message) return;
            lastHint = message;
            actionHint.text = message;
        }

        void LightChamber()
        {
            var lamp = Group("Chamber key light",transform,Vector3.zero);
            lamp.rotation = Quaternion.LookRotation(new Vector3(-.49f,-1f,-.35f));
            var sun = lamp.gameObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f,.96f,.9f);
            sun.intensity = 1.05f;
            if (desktop)
            {
                sun.shadows = LightShadows.Soft;
                sun.shadowStrength = .83f;
                sun.shadowNormalBias = .12f;
                sun.shadowBias = .025f;
                sun.shadowNearPlane = .03f;
                sun.shadowCustomResolution = 2048;
                previousShadowDistance = QualitySettings.shadowDistance;
                QualitySettings.shadowDistance = 4;
                shadowDistanceChanged = true;
            }
        }

        void FrameDesktop()
        {
            // Frame the actual cutaway, including the raised rear wall, at the
            // current aspect ratio. Keep the centre fixed when the table turns.
            framedAspect = Mathf.Max(.2f,view.aspect);
            if(eyeView)
            {
                // In the desktop headset preview, look down at the lower console during play.
                bool playing = screen == ScreenId.Play, placing = screen == ScreenId.Placement;
                float pitch = placing ? 30f : playing ? 35f : 23f;
                float angle = placing ? 86f : playing ? 71f : 67f;
                view.fieldOfView=Mathf.Max(angle,2*Mathf.Atan(1.02f/framedAspect)*Mathf.Rad2Deg);
                view.transform.SetPositionAndRotation(Vector3.zero,Quaternion.Euler(pitch,0,0));
                return;
            }
            view.fieldOfView=30f;
            var focus = new Vector3(.39f,.046f,(backEdge-.22f)*.49f);
            // A shallow view hid rear docks behind the preceding row of mirrors.
            var direction = new Vector3(.72f,1.94f,-1.16f).normalized;
            var rotation = Quaternion.LookRotation(-direction,Vector3.up);
            var inverse = Quaternion.Inverse(rotation);
            float slope = Mathf.Tan(view.fieldOfView*Mathf.Deg2Rad*.5f);
            float distance = .5f;
            foreach (float x in new[] { -.171f,.966f })
            foreach (float z in new[] { -.254f,backEdge+.093f })
            foreach (float y in new[] { -.13f,z<0 ? .035f : .346f })
            {
                var projected = inverse*(new Vector3(x,y,z)+DesktopOffset-focus);
                distance = Mathf.Max(distance,Mathf.Abs(projected.x)*1.05f/(framedAspect*slope)-projected.z,
                    Mathf.Abs(projected.y)*1.05f/slope-projected.z);
            }
            view.transform.SetPositionAndRotation(focus+direction*distance,rotation);
        }

        readonly List<Transform> highlights = new();

        void BuildHighlights()
        {
            foreach (var mirror in mirrors)
            {
                var ring = Model("Drive highlight",layout,mirror.localPosition-Vector3.up*.067f,
                    m=>m.Ring(Vector3.zero,FloorFacing,new(.074f,.074f),.004f,.003f,Cyan,emission:.92f),
                    "Focus ring");
                ring.gameObject.SetActive(false);
                highlights.Add(ring);
            }
        }

        void UpdateHighlights()
        {
            int mask = 0;
            if (screen == ScreenId.Play && !locked && grabOwner < 0)
                foreach (int action in hover)
                    if (action >= 10 && action < 10 + mirrors.Count)
                        mask |= level.Linked(1 << (action-10));
            for (int i=0;i<highlights.Count;i++)
            {
                var ring = highlights[i].gameObject;
                bool lit = (mask & 1<<i) != 0;
                if (ring.activeSelf != lit) ring.SetActive(lit);
            }
        }

        void LateUpdate()
        {
            if (!view) return;
            if (desktop && Mathf.Abs(framedAspect-view.aspect)>.001f)
            {
                FrameDesktop();
                if (panel) PlacePanel();
            }
            if (panel) AnimateMenu();
            if (!layout) return;
            UpdateHighlights();
            if (!desktop && !panel) SetActionHint(hover[1]>=0 ? hover[1] : hover[0]);
            AnimateKeys();
            var worldToChamber = layout.worldToLocalMatrix;
            if (worldToChamber != lastWorldToChamber)
            {
                chamberFinish.SetMatrix("_ChamberFromWorld",worldToChamber);
                bridgeFinish.SetMatrix("_ChamberFromWorld",worldToChamber);
                linkFinish.SetMatrix("_ChamberFromWorld",worldToChamber);
                circuitFinish.SetMatrix("_ChamberFromWorld",worldToChamber);
                fieldBlue.SetMatrix("_ChamberFromWorld",worldToChamber);
                fieldAmber.SetMatrix("_ChamberFromWorld",worldToChamber);
                lastWorldToChamber = worldToChamber;
            }
            var observer = layout.InverseTransformPoint(view.transform.position);
            bool showRear = observer.z < backEdge+.035f;
            bool showSide = observer.x > -.118f;
            if (rearWall && rearWall.gameObject.activeSelf!=showRear) rearWall.gameObject.SetActive(showRear);
            if (sideWall && sideWall.gameObject.activeSelf!=showSide) sideWall.gameObject.SetActive(showSide);
        }

        static void ReleaseArtObject(UnityEngine.Object asset)
        {
            if (!asset) return;
            if (Application.isPlaying) Destroy(asset);
            else DestroyImmediate(asset);
        }

        void ReleaseArt()
        {
            Font.textureRebuilt -= UpdateLetterAtlas;
            if (shadowDistanceChanged) QualitySettings.shadowDistance = previousShadowDistance;
            foreach (var mesh in chamberMeshes) ReleaseArtObject(mesh);
            foreach (var mesh in deviceMeshes.Values) ReleaseArtObject(mesh);
            foreach (var material in artMaterials) ReleaseArtObject(material);
            chamberLighting?.Dispose();
            ReleaseArtObject(card);
        }
    }
}
