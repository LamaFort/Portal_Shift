using UnityEngine;

namespace PortalShift
{
    public sealed partial class Prototype
    {
        void BuildChassis()
        {
            int rows = Mathf.Max(4,level.WalkRow)+1;
            backEdge = (rows-1)*CellSize + .102f;
            chamberLighting.SetArchitecture(backEdge);
            chamberFinish.SetVector("_Plan",chamberLighting.Projection);
            bridgeFinish.SetVector("_Plan",chamberLighting.Projection);
            linkFinish.SetVector("_Plan",chamberLighting.Projection);
            circuitFinish.SetVector("_Plan",chamberLighting.Projection);
            float near = -.246f;
            float middle = (near+backEdge)*.5f;
            float length = backEdge-near;

            Model("Sectioned foundation",layout,Vector3.zero,m =>
            {
                // Cut every route gap through all slabs. Keep the landing between
                // the portal shaft and the retractable bridge on solid ground.
                void Layer(float y, Vector3 size, Color32 color, float corner, float bevel, float polish)
                {
                    float start = .4f-size.x*.5f;
                    void SolidTo(float end)
                    {
                        if (end > start)
                            m.Box(new((start+end)*.5f,y,middle),new(end-start,size.y,size.z),color,corner,bevel,polish);
                    }
                    for (int x=0;x<=level.DoorApproach.x;x++)
                    {
                        if (!level.Gap(x)) continue;
                        SolidTo((x-.5f)*CellSize);
                        start = (x+.5f)*CellSize;
                        for (int side=-1;side<=1;side+=2)
                        {
                            float end = middle + side*size.z*.5f;
                            float edge = (level.WalkRow+side*.5f)*CellSize;
                            m.Box(new(x*CellSize,y,(end+edge)*.5f),new(CellSize,size.y,Mathf.Abs(end-edge)),
                                color,0,bevel,polish);
                        }
                    }
                    SolidTo(.4f+size.x*.5f);
                }
                Layer(-.101f,new(1.09f,.048f,length+.045f),Graphite,.027f,.007f,.34f);
                Layer(-.067f,new(1.068f,.050f,length+.026f),Recess,.018f,.004f,.22f);
                Layer(-.038f,new(1.046f,.024f,length+.014f),Gunmetal,.012f,.004f,.47f);
                // Open service channel along the visible sill. The bright rods
                // run behind the structural ribs rather than across the puzzle.
                float front = near-.013f;
                m.Barrel(new(-.08f,-.070f,front),new(.88f,-.070f,front),.008f,Aluminium,.72f,16);
                for (int i=0;i<8;i++)
                {
                    float x=-.104f+i*.145f;
                    m.Box(new(x,-.067f,front),new(.039f,.055f,.018f),Gunmetal,.004f,.002f,.52f);
                    if (i==1 || i==6) m.Box(new(x,-.065f,front-.010f),new(.034f,.009f,.003f),Ochre);
                }
                for (int i=0;i<7;i++)
                {
                    float z=near+.046f+i*(length-.075f)/6;
                    m.Strut(new(.935f,-.087f,z),new(.935f,-.045f,z+.038f),.012f,.010f,Aluminium);
                }
                m.Box(new(.916f,-.014f,middle),new(.024f,.023f,length),Aluminium,.005f,.003f,.66f);
                m.Box(new(-.115f,-.012f,middle),new(.020f,.026f,length),Gunmetal,.003f,.002f);
                m.Box(new(.4f,-.008f,-.087f),new(1.026f,.022f,.012f),Aluminium,.002f,.002f,.61f);
                for (int z=0;z<rows;z++)
                {
                    if (z==level.WalkRow) DrawRunway(m,z);
                    else DrawFloorCourse(m,z,rows);
                }
            });
            if (level.UsesBridge)
                Model("Bridge well",layout,Point(level.Crossing,0),m=>DrawWell(m,false),"Bridge banks");
            if (level.UsesRobotPortal)
                Model("Portal well",layout,Point(level.PortalGap,0),m=>DrawWell(m,true),"Portal banks");
            rearWall = BuildRearWall();
            sideWall = BuildSideWall();
            if (desktop)
            {
                stageFinish.SetFloat("_Back",backEdge);
                Card("Preview floor",layout,new(.4f,-.132f,0),FloorFacing,new(8,8),stageFinish);
            }
        }

        void DrawFloorCourse(ChamberMesh m, int row, int rows)
        {
            for (int x=0;x<6;)
            {
                int span = (x+row)%3 != 1 && x<5 ? 2 : 1;
                float px=(x+(span-1)*.5f)*CellSize, pz=row*CellSize;
                float width=CellSize*span-.0024f;
                float shade = ((x*13+row*7+levelIndex)%7)*.035f;
                var enamel = (Color32)Color.Lerp(Porcelain,Bone,shade+(row==rows-1?.20f:0));
                bool service = (row==rows-1 && x==0) || (row==0 && x>=4);
                if (service) enamel = new Color32(126,138,143,255);
                m.Box(new(px,-.009f,pz),new(width,.018f,.1578f),enamel,.0035f,.0016f,.19f);
                float left=px-width*.5f+.009f;
                m.Barrel(new(left,.0001f,pz-.067f),new(left,.0008f,pz-.067f),.0019f,Gunmetal,.18f,8);
                if (service)
                {
                    for (int j=0;j<7;j++)
                        m.Box(new(left+.018f+j*.013f,.0009f,pz+.052f),new(.004f,.0011f,.025f),Gunmetal,.001f);
                }
                x+=span;
            }
        }

        void DrawRunway(ChamberMesh m, int row)
        {
            float z=row*CellSize;
            for (int x=0;x<6;x++)
            {
                float px=x*CellSize;
                if (level.Gap(x)) continue;
                m.Box(new(px,-.007f,z),new(.157f,.014f,.157f),Gunmetal,.0035f,.0016f,.40f);
                m.Box(new(px,.0005f,z),new(.145f,.002f,.110f),new Color32(112,124,127,255),.004f);
                for (int j=0;j<5;j++)
                    m.Box(new(px-.053f+j*.027f,.0017f,z+.045f),new(.012f,.001f,.005f),Graphite);
                for (int side=-1;side<=1;side+=2)
                    m.Box(new(px,.001f,z+side*.070f),new(.130f,.002f,.003f),Aluminium);
            }
            // Painted directional marks distinguish the robot's track from
            // optical sockets, including where both share the same grid.
            for (int x=0;x<level.DoorApproach.x;x++)
            {
                float px=x*CellSize+.076f;
                if (level.Gap(x) || level.Gap(x+1)) continue;
                m.Strut(new(px-.009f,.0027f,z-.016f),new(px+.006f,.0027f,z),.004f,.0014f,Bone);
                m.Strut(new(px+.006f,.0027f,z),new(px-.009f,.0027f,z+.016f),.004f,.0014f,Bone);
            }
        }

        Transform BuildRearWall()
        {
            var wall = Model("Observation gallery",layout,new(0,0,backEdge),m =>
            {
                // All dimensions here are in rear-wall coordinates. The window
                // is a recessed room with a lit ceiling, desk and glazing.
                float exitX = level.DoorApproach.x * CellSize;
                // End both the wall core and its tiles halfway through the lining.
                // Matching the inner face exactly caused stereo depth flicker.
                float clearance = ExitHalfWidth + ExitLining*.5f;
                float leftJamb = exitX - clearance, rightJamb = exitX + clearance;
                m.Box(new((-.144f+leftJamb)*.5f,.057f,.080f),new(leftJamb+.144f,.228f,.062f),Graphite,.006f,.003f,.25f);
                m.Box(new((.944f+rightJamb)*.5f,.057f,.080f),new(.944f-rightJamb,.228f,.062f),Graphite,.006f,.003f,.25f);
                m.Box(new(.4f,.237f,.080f),new(1.088f,.132f,.062f),Graphite,.006f,.003f,.25f);
                m.Box(new(.4f,.316f,.027f),new(1.098f,.040f,.117f),Gunmetal,.009f,.004f,.48f);
                for (int i=0;i<5;i++)
                {
                    float x=-.041f+i*.219f;
                    m.Box(new(x,.338f,.033f),new(.213f,.011f,.105f),Bone,.004f,.002f,.34f);
                    if (i==1 || i==3)
                    {
                        m.Box(new(x,.344f,.04f),new(.154f,.002f,.047f),Graphite,.004f);
                        for (int slat=0;slat<10;slat++)
                            m.Box(new(x-.066f+slat*.0145f,.346f,.04f),new(.007f,.004f,.043f),
                                Aluminium,.001f,.0008f,.58f);
                    }
                }
                m.Box(new(.4f,.291f,-.023f),new(1.069f,.014f,.037f),Graphite,.003f,.002f);
                m.Box(new(.285f,.289f,-.043f),new(.572f,.007f,.006f),Ice,emission:1);
                for (int i=0;i<4;i++)
                {
                    float x=-.044f+i*.213f;
                    m.Box(new(x,.350f,.071f),new(.018f,.024f,.046f),Graphite,.003f,.0015f);
                }
                for (int i=0;i<2;i++)
                    m.Barrel(new(-.066f,.359f,.060f+i*.020f),new(.610f,.359f,.060f+i*.020f),.0055f,
                        i==0?Aluminium:Gunmetal,.66f,16);
                for (int i=0;i<6;i++)
                {
                    float x=-.042f+i*.176f;
                    var paint=i==0 || i==5 ? Bone : Porcelain;
                    float left=x-.0862f, right=x+.0862f;
                    if (x<exitX) right=Mathf.Min(right,leftJamb);
                    else left=Mathf.Max(left,rightJamb);
                    if (right<=left) continue;
                    float mid=(left+right)*.5f;
                    bool byDoor = right>exitX-.17f;
                    m.Box(new(mid,.044f,byDoor ? .022f : .017f),new(right-left,.078f,byDoor ? .060f : .070f),
                        paint,.002f,.0028f,.22f);
                    if (!byDoor) m.Box(new(mid,.011f,-.020f),new((right-left)*.9f,.006f,.004f),Graphite);
                }
                // Bolt-on ventilation tower at the left of the observation bay.
                m.Box(new(-.079f,.180f,.010f),new(.100f,.211f,.070f),Gunmetal,.005f,.004f);
                for (int i=0;i<12;i++)
                    m.Box(new(-.078f,.103f+i*.014f,-.030f),new(.080f,.006f,.013f),
                        Aluminium,.001f,.001f,.63f,rotation:Quaternion.Euler(-18,0,0));
                const float cx=.278f;
                m.Box(new(cx,.172f,.058f),new(.577f,.204f,.016f),new Color32(81,108,119,255));
                m.Box(new(cx,.103f,.018f),new(.582f,.014f,.098f),Graphite,.006f,.002f,.55f);
                m.Box(new(cx,.265f,.025f),new(.58f,.019f,.084f),Aluminium,.003f,.002f,.48f);
                // A pair of continuous ceiling fixtures lights the room beyond the glass.
                for (int i=0;i<2;i++)
                {
                    float z=.015f+i*.032f;
                    m.Box(new(cx,.249f,z),new(.536f,.006f,.011f),Ice,emission:.95f);
                }
                m.Box(new(.289f,.153f,.031f),new(.535f,.008f,.042f),Gunmetal,.0015f,.001f,.64f);
                for (int i=0;i<3;i++)
                {
                    float x=.073f+i*.161f;
                    m.Box(new(x,.133f,.043f),new(.019f,.042f,.025f),Graphite);
                    m.Box(new(x,.166f,.036f),new(.010f,.021f,.014f),Gunmetal);
                    m.Box(new(x,.181f,.030f),new(.057f,.032f,.009f),Recess,.002f,.001f);
                    m.Box(new(x,.181f,.024f),new(.049f,.024f,.003f),new Color32(91,158,177,255),emission:.42f);
                    m.Box(new(x,.219f,.049f),new(.124f,.002f,.005f),new Color32(109,165,181,255));
                }
                // Suspended cable tray and the illuminated instrument rack inside the booth.
                m.Box(new(.446f,.222f,.047f),new(.206f,.046f,.008f),Graphite,.002f,.001f);
                for (int i=0;i<6;i++)
                {
                    float x=.358f+i*.031f;
                    m.Box(new(x,.222f,.041f),new(.021f,.031f,.005f),Aluminium,.002f,.001f);
                    m.Box(new(x,.229f,.037f),new(.015f,.005f,.002f),i==5?Ochre:Ice,emission:.85f);
                }
                m.Barrel(new(.007f,.240f,.043f),new(.298f,.240f,.043f),.003f,Ochre,.45f,12);
                for (int i=0;i<4;i++)
                    m.Box(new(-.016f+i*.195f,.182f,-.016f),new(.014f,.175f,.037f),Graphite,.002f,.0015f,.61f);
                m.Box(new(cx,.092f,-.012f),new(.609f,.022f,.080f),Bone,.005f,.003f,.48f);
                m.Box(new(cx,.271f,-.014f),new(.609f,.022f,.060f),Porcelain,.003f,.0025f,.40f);
                // The ceramic chamber number now sits across the lintel.
                m.Box(new(.756f,.238f,.005f),new(.326f,.113f,.069f),Gunmetal,.005f,.004f);
                m.Box(new(.757f,.238f,-.033f),new(.299f,.100f,.012f),Porcelain,.003f,.002f,.17f,.44f);
                m.Box(new(.618f,.238f,-.040f),new(.006f,.087f,.002f),Ochre);
                m.Box(new(.761f,.197f,-.040f),new(.241f,.003f,.002f),Aluminium);
                float filled=.241f*(levelIndex+1)/Campaign.Levels.Length;
                m.Box(new(.6405f+filled*.5f,.197f,-.041f),new(filled,.003f,.002f),Ochre);
                for (int i=0;i<4;i++)
                {
                    float x=i%2==0?.608f:.905f, y=i<2?.188f:.283f;
                    m.Barrel(new(x,y,-.030f),new(x,y,-.035f),.003f,Aluminium,.62f,10);
                }
                for (int i=0;i<2;i++)
                {
                    float y=.025f+i*.017f;
                    m.Barrel(new(-.084f,y,-.033f),new(.565f,y,-.033f),.0046f,
                        i==0?Aluminium:Gunmetal,.65f,14);
                }
                for (int i=0;i<4;i++)
                    m.Box(new(.005f+i*.163f,.034f,-.034f),new(.009f,.035f,.014f),Graphite,.002f,.001f);
            });
            Card("Gallery luminaire spill",wall,new(.285f,.287f,-.047f),Quaternion.identity,
                new(.335f,.022f),blueSpill);
            var glass = Card("Gallery glass",wall,new(.277f,.183f,-.013f),Quaternion.identity,
                new(.282f,.074f),windowGlass);
            glass.GetComponent<Renderer>().sortingOrder = -1;
            Print("Chamber number",$"{levelIndex+1:D2}",wall,new(.632f,.244f,-.042f),
                Quaternion.identity,.061f,Graphite);
            Print("Chamber count",$"/ {Campaign.Levels.Length}",wall,new(.891f,.265f,-.042f),
                Quaternion.identity,.014f,Gunmetal,TextAnchor.MiddleRight);
            Print("Chamber name",level.Name.ToUpperInvariant(),wall,new(.725f,.229f,-.042f),
                Quaternion.identity,.014f,Graphite);
            return wall;
        }

        Transform BuildSideWall()
        {
            return Model("Stepped service wall",layout,new(-.113f,0,0),m =>
            {
                float start=-.073f;
                float segment=(backEdge-start)/5;
                for (int i=0;i<5;i++)
                {
                    float z=start+(i+.5f)*segment;
                    float h=i<2 ? .074f : i==2 ? .145f : i==3 ? .218f : .308f;
                    m.Box(new(-.021f,h*.5f-.008f,z),new(.059f,h+.010f,segment-.0016f),
                        Graphite,.002f,.002f,.37f);
                    m.Box(new(.012f,h*.50f,z),new(.014f,h-.009f,segment-.008f),
                        i==3?Gunmetal:Bone,.002f,.002f,.25f);
                    m.Box(new(-.019f,h+.004f,z),new(.085f,.014f,segment-.002f),Porcelain,.006f,.002f,.35f);
                    if (i>=2)
                    {
                        m.Box(new(.022f,h*.76f,z),new(.004f,.006f,segment-.025f),Graphite);
                        m.Box(new(.025f,h*.76f,z),new(.003f,.0025f,segment-.043f),Ice,emission:.8f);
                    }
                    if (i==3)
                    {
                        for (int j=0;j<7;j++)
                            m.Box(new(.023f,.081f,z-segment*.36f+j*.018f),new(.004f,.056f,.007f),Recess);
                    }
                    if (i==4)
                    {
                        // Paired pneumatic lines and their clamped return elbows.
                        for (int j=0;j<2;j++)
                        {
                            float p=z-.050f+j*.050f;
                            m.Barrel(new(.027f,.008f,p),new(.027f,.199f,p),.008f,Aluminium,.70f,20);
                            m.Barrel(new(.027f,.053f,p),new(.027f,.121f,p),.012f,
                                j==0?Ochre:Gunmetal,.46f,20);
                            m.Barrel(new(.027f,.199f,p),new(.027f,.213f,p+.015f),.008f,Aluminium,.70f,18);
                            m.Barrel(new(.027f,.213f,p+.015f),new(.027f,.213f,p+.044f),.008f,Aluminium,.70f,18);
                            m.Box(new(.028f,.144f,p),new(.022f,.009f,.028f),Graphite,.002f,.001f);
                        }
                    }
                }
            });
        }
    }
}
