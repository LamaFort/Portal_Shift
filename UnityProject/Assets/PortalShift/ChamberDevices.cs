using UnityEngine;

namespace PortalShift
{
    public sealed partial class Prototype
    {
        void BuildDevices()
        {
            BuildCircuits(false);
            Card("Safety glass",layout,new(.4f,.078f,level.WalkRow*CellSize-.079f),
                Quaternion.identity,new(.478f,.078f),railGlass);
            MakePortal("Exit portal",Point(level.PortalExit),false,90);
            for (int i=0;i<level.Sockets.Length;i++)
            {
                var socket = MakeSocket(level.Sockets[i],false);
                controls.Add(socket,100+i);
            }
            portal = MakePortal("Entry portal",Point(level.Sockets[slot]),true,0);
            Target(portal,new(.147f,.157f,.054f));
            controls.Add(portal,1);
            for (int i=0;i<level.Mirrors.Length;i++)
            {
                var mirror = Model("Mirror",layout,Point(level.Mirrors[i]),DrawMirror,"Rotary mirror");
                Footprint(mirror,.085f,.073f);
                Target(mirror,new(.147f,.128f,.059f),new(0,-.008f,0));
                Transform Spot(float z) => Card("Laser contact",mirror,new(0,0,z),Quaternion.identity,
                    new(.021f,.017f),strikeInk);
                reflectionSpots.Add((Spot(-.010f),Spot(.010f)));
                mirrors.Add(mirror);
                controls.Add(mirror,10+i);
                if(i<level.Pairs*2)
                {
                    string pair=((char)('А'+i/2)).ToString();
                    var tag=Model("Парный привод",layout,Point(level.Mirrors[i],.018f)+Vector3.back*.063f,
                        m=>m.Box(Vector3.zero,new(.070f,.009f,.034f),Recess,.004f,.001f),"Coupling plate");
                    tag.localRotation=Quaternion.Euler(-18,0,0);
                    Print("Coupling",pair+(i%2==0?" +":""),tag,new(0,.005f,0),
                        FloorFacing,.020f,i%2==0?Cyan:Ice,TextAnchor.MiddleCenter);
                }
            }
            cube = null;
            if (level.CubeSlots.Length>0)
            {
                for (int i=0;i<level.CubeSlots.Length;i++)
                    controls.Add(MakeSocket(level.CubeSlots[i],true),200+i);
                cube = Model("Cube",layout,Point(level.CubeSlots[cubeSlot]),DrawCube,"Shutter cube");
                Target(cube,new(.106f,.111f,.104f),new(0,-.012f,0));
                controls.Add(cube,6);
                Footprint(cube,.082f,.081f);
            }

            bridge = null;
            if (level.UsesBridge)
            {
                bridge = Model("Energy bridge",layout,Point(level.Crossing,0),DrawBridge,"Bridge surface");
                bridge.gameObject.SetActive(false);
            }
            if (level.UsesRobotPortal)
            {
                MakeLift(new Vector2Int(1,level.WalkRow),true);
                MakeLift(new Vector2Int(3,level.WalkRow),false);
            }
            var frame = MakeExitFrame();
            leftDoor = Model("Left exit leaf",frame,Vector3.zero,m => DrawExitLeaf(m,-1));
            rightDoor = Model("Right exit leaf",frame,Vector3.zero,m => DrawExitLeaf(m,1));
            SetDoorOpening(0);
            Model("Route indicators",layout,Vector3.zero,m =>
            {
                for (int i=0;i<=level.DoorApproach.x;i++)
                {
                    if (level.Gap(i)) continue;
                    float z=level.WalkRow*CellSize-.063f;
                    m.Box(new(i*CellSize,.0025f,z),new(.052f,.002f,.004f),Color.white,
                        .001f,0,.2f,.82f);
                }
            },material:circuitFinish);
        }

        void BuildCircuits(bool baking)
        {
            // Sources are interchangeable. Only a receiver has a mechanism assigned to it.
            for (int i=0;i<level.Sources;i++)
            {
                var source=level.Circuits[i];
                var emitter=Model("Laser emitter",layout,Point(source.Source),DrawEmitter,"Emitter");
                emitter.localRotation=FaceAlong(source.Direction);
                if (!baking) Footprint(emitter,.082f,.069f);
            }
            foreach (var circuit in level.Circuits)
            {
                var role = circuit.Target;
                var label = role == Power.Lock ? "ДВЕРЬ" : role == Power.Bridge ? "МОСТ" : "ПОРТАЛ";
                Color32 tint = role == Power.Lock ? Ice :
                    role == Power.Bridge ? Cyan : new Color32(255,202,44,255);
                var finish = role == Power.Lock ? circuitFinish : role == Power.Bridge ? bridgeFinish : linkFinish;
                var receiver=Model(label+" receiver",layout,Point(circuit.Sensor),DrawReceiver,"Receiver");
                receiver.localRotation=FaceAlong(circuit.Incoming);
                if (baking) continue;
                Model(label+" lamp",receiver,Vector3.zero,DrawReceiverLamp,"Receiver lamp",finish);
                Footprint(receiver,.078f,.070f);
                CollectorPlate(receiver,label,tint);
            }
        }

        static Quaternion FaceAlong(Vector2Int direction) =>
            Quaternion.LookRotation(new Vector3(-direction.y,0,direction.x),Vector3.up);

        void CollectorPlate(Transform device, string label, Color32 accent)
        {
            var plate = Model(label+" plate",layout,device.localPosition + new Vector3(0,-.045f,-.061f),m =>
            {
                m.Box(Vector3.zero,new(.126f,.008f,.041f),Recess,.004f,.001f);
                m.Box(new(-.055f,.004f,0),new(.005f,.002f,.030f),accent,emission:.8f);
            });
            plate.localRotation = Quaternion.Euler(-28,0,0);
            Print(label+" lettering",label,plate,new(.005f,.005f,0),FloorFacing,.019f,accent,TextAnchor.MiddleCenter);
        }

        void UpdateReflectionSpots()
        {
            for (int i=0;i<reflectionSpots.Count;i++)
            {
                // A shared reflector may be struck on both faces in the same frame.
                Vector3 normal=mirrors[i].localRotation*Vector3.forward;
                bool back=false, front=false;
                for (int j=0; j<level.Sources; j++)
                {
                    var beam = rays[j].Cells;
                    for (int hit=1;hit<beam.Count;hit++)
                    {
                        if (beam[hit]!=level.Mirrors[i]) continue;
                        var towardSource = beam[hit-1] - beam[hit];
                        if (towardSource.x*normal.x + towardSource.y*normal.z > 0) front=true;
                        else back=true;
                    }
                }
                reflectionSpots[i].back.gameObject.SetActive(back);
                reflectionSpots[i].front.gameObject.SetActive(front);
            }
        }

        void Footprint(Transform parent, float x, float z)
        {
            Card("Contact shadow",parent,new(.003f,-.071f,.004f),FloorFacing,new(x,z),contactInk);
        }

        static void DrawEmitter(ChamberMesh m)
        {
            m.Box(new(-.003f,-.065f,0),new(.123f,.019f,.103f),Gunmetal,.014f,.003f,.56f);
            m.Box(new(-.010f,-.047f,0),new(.068f,.026f,.073f),Bone,.011f,.004f);
            m.Barrel(new(-.057f,0,0),new(.029f,0,0),.044f,Porcelain,.35f,32,endRadius:.037f);
            m.Barrel(new(-.060f,0,0),new(-.049f,0,0),.044f,Gunmetal,.69f,32);
            for (int i=0;i<4;i++)
            {
                float x=.005f+i*.009f;
                m.Barrel(new(x,0,0),new(x+.004f,0,0),.040f-i*.002f,Graphite,.65f,32);
            }
            m.Barrel(new(.029f,0,0),new(.055f,0,0),.031f,Aluminium,.72f,32,endRadius:.024f);
            m.Barrel(new(.055f,0,0),new(.058f,0,0),.020f,Recess,.59f,28);
            m.Barrel(new(.017f,0,0),new(.023f,0,0),.039f,LaserRed,.33f,24,emission:.78f);
            m.Barrel(new(.058f,0,0),new(.060f,0,0),.012f,LaserRed,.30f,24,emission:.95f);
            m.Barrel(new(.060f,0,0),new(.061f,0,0),.005f,Color.white,.1f,16,emission:1);
            m.Box(new(-.018f,.040f,0),new(.050f,.009f,.020f),Graphite,.004f,.002f);
            m.Box(new(-.021f,.045f,0),new(.025f,.002f,.005f),LaserRed,emission:.85f);
            for (int side=-1;side<=1;side+=2)
            {
                float z=side*.040f;
                m.Barrel(new(-.040f,-.047f,z),new(-.040f,-.012f,z),.005f,Aluminium,.74f,12);
                m.Box(new(-.038f,-.048f,z),new(.029f,.014f,.014f),Gunmetal,.003f,.002f);
            }
        }

        static readonly Vector3 CollectorAxis = new Vector3(-.69f,.68f,-.24f).normalized;
        static void DrawReceiver(ChamberMesh m)
        {
            m.Box(new(0,-.065f,0),new(.121f,.018f,.110f),Graphite,.016f,.003f,.57f);
            m.Box(new(.012f,-.043f,0),new(.081f,.036f,.080f),Bone,.014f,.005f);
            var axis = CollectorAxis;
            var orientation = Quaternion.FromToRotation(Vector3.forward,axis);
            m.Barrel(-axis*.041f,axis*.011f,.030f,Porcelain,.39f,32,endRadius:.055f);
            m.Ring(axis*.012f,orientation,new(.057f,.057f),.012f,.026f,Gunmetal,.64f);
            m.Ring(axis*.026f,orientation,new(.056f,.056f),.005f,.006f,Aluminium,.78f);
            m.Barrel(axis*.007f,axis*.014f,.044f,Recess,.68f,32);
            m.Ring(axis*.018f,orientation,new(.038f,.038f),.003f,.004f,Bone,.65f);
            m.Barrel(axis*.013f,axis*.018f,.024f,new Color32(42,72,86,255),.83f,32);
        }

        static void DrawReceiverLamp(ChamberMesh m)
        {
            var axis=CollectorAxis;
            m.Barrel(axis*.019f,axis*.021f,.011f,Color.white,.2f,24,emission:.9f);
            m.Ring(axis*.021f,Quaternion.FromToRotation(Vector3.forward,axis),new(.029f,.029f),
                .0024f,.002f,Color.white,.3f,.82f,32);
        }

        Transform MakePortal(string title, Vector3 position, bool blue, float yaw)
        {
            Color32 ion = blue ? Cyan : Orange;
            // Blue faces -Z. Amber is rotated 90 degrees, so its +Z side faces +X.
            int workingSide = blue ? -1 : 1;
            var housing = Model(title,layout,position,m =>
            {
                m.Box(new(0,-.066f,0),new(.132f,.016f,.058f),Gunmetal,.010f,.003f,.55f);
                m.Ring(Vector3.zero,Quaternion.identity,new(.069f,.079f),.009f,.026f,Graphite,.72f);
                // Three independent ceramic clamps surround the coil, leaving
                // breaks at the contact points and a visible central membrane.
                for (int i=0;i<3;i++)
                    m.Ring(Vector3.zero,Quaternion.identity,new(.073f,.083f),.007f,.020f,
                        Porcelain,.43f,0,15,12+i*120,91);
                for (int side=-1;side<=1;side+=2)
                {
                    m.Ring(new(0,0,side*.014f),Quaternion.identity,new(.065f,.075f),.0038f,
                        .003f,ion,.25f,side == workingSide ? .96f : .25f,56);
                    m.Box(new(side*.054f,-.050f,0),new(.019f,.032f,.037f),Aluminium,.004f,.002f,.62f,
                        rotation:Quaternion.Euler(0,0,-side*24));
                }
            },blue?"Input aperture":"Output aperture");
            housing.localRotation = Quaternion.Euler(0,yaw,0);
            Card("Optical transfer surface",housing,Vector3.zero,Quaternion.identity,
                new(.064f,.074f),blue?fieldBlue:fieldAmber);
            Footprint(housing,.085f,.050f);
            Card("Light on ceramic",housing,new(0,-.067f,workingSide*.024f),FloorFacing,
                new(.108f,.084f),blue?blueSpill:amberSpill);
            return housing;
        }

        Transform MakeSocket(Vector2Int cell, bool forCube)
        {
            var socket = Model(forCube?"Cube socket":"Portal socket",layout,Point(cell,.015f),m =>
            {
                if (forCube)
                {
                    m.Box(new(0,-.011f,0),new(.126f,.008f,.126f),Gunmetal,.012f,.0015f,.45f);
                    m.Box(new(0,-.006f,0),new(.101f,.003f,.101f),Bone,.009f,.001f);
                    for (int side=-1;side<=1;side+=2)
                        m.Box(new(side*.054f,-.005f,0),new(.004f,.003f,.071f),Ochre);
                }
                else
                {
                    m.Barrel(new(0,-.014f,0),new(0,-.009f,0),.066f,Gunmetal,.43f,40);
                    m.Barrel(new(0,-.009f,0),new(0,-.007f,0),.047f,Bone,.32f,32);
                    for (int i=0;i<3;i++)
                        m.Ring(new(0,-.006f,0),FloorFacing,new(.060f,.060f),.004f,.002f,
                            Cyan,.25f,.68f,12,i*120+8,78);
                    m.Box(new(0,-.005f,0),new(.013f,.003f,.039f),Recess,.003f);
                }
            },forCube?"Shutter dock":"Transfer dock");
            Target(socket,new(.121f,.020f,.121f),new(0,-.008f,0));
            return socket;
        }

        static void DrawMirror(ChamberMesh m)
        {
            m.Barrel(new(0,-.074f,0),new(0,-.062f,0),.064f,Graphite,.58f,36);
            m.Barrel(new(0,-.061f,0),new(0,-.055f,0),.059f,Aluminium,.70f,36);
            m.Barrel(new(0,-.055f,0),new(0,-.044f,0),.050f,Porcelain,.38f,32,endRadius:.046f);
            for (int i=0;i<2;i++)
                m.Ring(new(0,-.053f,0),FloorFacing,new(.057f,.057f),.0032f,.002f,
                    Ochre,.35f,0,11,30+i*180,70);
            m.Box(new(0,-.033f,0),new(.040f,.026f,.036f),Gunmetal,.004f,.002f);
            m.Box(new(0,.006f,0),new(.127f,.013f,.093f),Graphite,.010f,.002f,.69f,rotation:WallFacing);
            for (int side=-1;side<=1;side+=2)
            {
                m.Box(new(0,.006f,side*.0075f),new(.115f,.003f,.079f),
                    new Color32(126,161,177,255),.0075f,.001f,.99f,rotation:WallFacing);
                m.Box(new(side*.059f,-.024f,0),new(.011f,.046f,.024f),Porcelain,.002f,.002f);
                m.Barrel(new(side*.052f,-.012f,0),new(side*.070f,-.012f,0),.014f,Aluminium,.72f,20);
                m.Barrel(new(side*.070f,-.012f,0),new(side*.072f,-.012f,0),.008f,Ochre,.44f,14);
            }
            m.Box(new(0,.054f,0),new(.077f,.004f,.011f),Aluminium,.001f,.0009f,.77f);
        }

        static void DrawCube(ChamberMesh m)
        {
            m.Box(new(0,-.014f,0),new(.098f,.100f,.099f),Graphite,.014f,.005f,.63f);
            for (int side=-1;side<=1;side+=2)
            {
                m.Box(new(side*.031f,-.014f,0),new(.043f,.107f,.104f),Porcelain,.009f,.004f,.36f);
                m.Box(new(side*.030f,.041f,0),new(.030f,.003f,.059f),Bone,.004f,.001f);
                m.Box(new(side*.031f,-.005f,-.052f),new(.024f,.008f,.003f),Ochre);
            }
            m.Box(new(0,.037f,0),new(.016f,.005f,.091f),Aluminium,.002f,.001f,.7f);
            m.Barrel(new(0,.039f,0),new(0,.044f,0),.018f,Gunmetal,.69f,20);
            m.Box(new(0,.045f,0),new(.021f,.002f,.005f),Ochre);
        }

        const float ExitHalfWidth = .080f;
        const float ExitLining = .012f;

        Transform MakeExitFrame()
        {
            var threshold = (Point(level.DoorApproach,0) + Point(level.Exit,0)) * .5f;
            var frame = Model("Exit doorway",layout,threshold, m =>
            {
                // A full-depth passage behind the leaves, with a floor, ceiling and rear bulkhead.
                m.Box(new(0,-.005f,.051f),new(.192f,.012f,.177f),Gunmetal,.004f,.0015f,.52f);
                m.Box(new(0,.172f,.054f),new(.202f,.015f,.175f),Graphite,.005f,.002f);
                m.Box(new(0,.083f,.146f),new(.197f,.178f,.012f),Recess,.004f,.002f);
                for (int side=-1;side<=1;side+=2)
                {
                    // The moving leaf spans z = -15.5 .. +8 mm, including its
                    // face trim. Leave a channel between the front post and liner.
                    m.Box(new(side*(ExitHalfWidth+ExitLining*.5f),.083f,.078f),
                        new(ExitLining,.170f,.133f),Gunmetal,.002f,.001f);
                    m.Box(new(side*.080f,.087f,.079f),new(.004f,.004f,.112f),Ice,emission:.68f);
                    m.Box(new(side*.111f,.083f,-.029f),new(.070f,.171f,.020f),Graphite,.004f,.002f,.54f);
                    m.Box(new(side*.154f,.082f,-.022f),new(.023f,.164f,.006f),Graphite,.001f);
                    m.Box(new(side*.164f,.082f,-.004f),new(.005f,.164f,.036f),Graphite,.001f);
                    m.Box(new(side*.113f,.083f,-.039f),new(.059f,.156f,.008f),Bone,.004f,.0018f,.34f);
                    m.Box(new(side*.087f,.096f,-.044f),new(.003f,.096f,.003f),Ice,emission:.73f);
                    for (int i=0;i<3;i++)
                        m.Box(new(side*.115f,.028f+i*.0065f,-.044f),new(.027f,.002f,.002f),Gunmetal);
                }
                m.Box(new(0,.173f,-.018f),new(.279f,.022f,.055f),Aluminium,.005f,.0025f,.66f);
                m.Box(new(0,.174f,-.047f),new(.123f,.019f,.004f),Graphite,.002f);
                m.Box(new(0,.144f,.137f),new(.112f,.004f,.004f),Ice,emission:.8f);
                m.Box(new(0,.002f,-.024f),new(.158f,.002f,.008f),Aluminium,.001f,polish:.63f);
            },"Exit vestibule");
            Print("Exit lintel","ВЫХОД",frame,new(0,.174f,-.050f),Quaternion.identity,.013f,Porcelain,TextAnchor.MiddleCenter);
            return frame;
        }

        static void DrawExitLeaf(ChamberMesh m, int side)
        {
            m.Box(new(0,.081f,0),new(ExitHalfWidth,.162f,.016f),Gunmetal,.0016f,.001f,.48f);
            m.Box(new(0,.081f,-.009f),new(.073f,.152f,.005f),Porcelain,.004f,.0015f,.30f);
            m.Box(new(0,.082f,-.012f),new(.074f,.029f,.002f),Graphite,.002f);
            m.Strut(new(-side*.010f,.091f,-.014f),new(side*.005f,.082f,-.014f),.003f,.002f,Ochre);
            m.Strut(new(side*.005f,.082f,-.014f),new(-side*.010f,.073f,-.014f),.003f,.002f,Ochre);
        }

        void SetDoorOpening(float fraction)
        {
            float distance = ExitHalfWidth * (.5f + fraction);
            leftDoor.localPosition = Vector3.left * distance;
            rightDoor.localPosition = Vector3.right * distance;
        }

        static void DrawWell(ChamberMesh m, bool betweenPortals)
        {
            // Closed at the bottom, even from under the MR table. The inner ribs
            // get darker with depth and never cross the void like a walkway.
            m.Box(new(0,-.118f,0),new(CellSize,.014f,CellSize),new Color32(4,8,12,255),polish:0);
            for (int side=-1;side<=1;side+=2)
            {
                float x=side*.073f;
                var rim = side < 0 ? Cyan : Orange;
                m.Box(new(side*.076f,-.057f,0),new(.011f,.114f,.16f),Recess,polish:.06f);
                m.Box(new(0,-.057f,side*.076f),new(.144f,.114f,.011f),Recess,polish:.06f);
                for (int i=0;i<3;i++)
                {
                    float y=-.015f-i*.031f;
                    var shade = i==0 ? Gunmetal : i==1 ? Graphite : new Color32(21,29,35,255);
                    m.Box(new(side*.070f,y,0),new(.006f,.009f,.140f),shade);
                    m.Box(new(0,y,side*.070f),new(.138f,.009f,.006f),shade);
                    var lamp = i==0 ? Cyan : i==1 ? new Color32(28,108,143,255) : new Color32(15,57,79,255);
                    if (betweenPortals) lamp = Color32.Lerp(rim,Recess,i*.36f);
                    m.Box(new(side*.057f,y,.066f),new(.008f,.004f,.003f),lamp,emission:.82f);
                }
                m.Box(new(x,0,0),new(.017f,.012f,.156f),Graphite,.002f,.0015f,.5f);
                m.Box(new(side*.064f,.001f,0),new(.003f,.006f,.142f),Aluminium,.001f);
                if (betweenPortals)
                {
                    // The two lips match their pads. Yellow stripes belong to the bridge only.
                    m.Box(new(x,.0064f,0),new(.006f,.001f,.126f),rim,.002f,emission:.82f);
                    continue;
                }
                for (int i=0;i<6;i++)
                    m.Box(new(x,.0064f,-.060f+i*.024f),new(.014f,.001f,.011f),
                        new Color32(255,176,41,255),emission:.54f,rotation:Quaternion.Euler(0,side*25,0));
            }
        }

        static void DrawBridge(ChamberMesh m)
        {
            for (int i=0;i<7;i++)
                m.Box(new(0,.001f,-.057f+i*.019f),new(.144f,.006f,.014f),
                    i==0||i==6?Ice:Cyan,.002f,.0013f,.66f,.61f);
        }

        void MakeLift(Vector2Int cell, bool entry)
        {
            var lift = Model(entry?"Robot portal A":"Robot portal B",layout,Point(cell,.005f),m =>
            {
                m.Ring(Vector3.zero,FloorFacing,new(.068f,.068f),.008f,.008f,Aluminium,.69f);
                m.Ring(new(0,.004f,0),FloorFacing,new(.060f,.060f),.0035f,.003f,
                    entry?Cyan:Orange,.3f,.88f);
            },entry?"Robot input":"Robot output");
            var well = Card("Transit well",lift,new(0,.003f,0),FloorFacing,new(.061f,.061f),entry?liftBlue:liftAmber);
            if (entry) entryPad = well;
            else exitPad = well;
        }

    }
}
