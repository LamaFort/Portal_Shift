using UnityEngine;

namespace PortalShift
{
    public sealed partial class Prototype
    {
        sealed class MenuKey
        {
            public Command command;
            public Rect bounds;
            public Transform cap;
            public Renderer finish;
            public float depression, light;
        }

        static readonly Color32 Silver = new(167,189,199,255);
        static readonly Color32 Turquoise = new(85,216,239,255);
        static readonly Color32 Ink = new(16,30,39,255);
        static readonly Color32 Amber = new(255,172,80,255);
        static readonly Color32 PanelGray = new(51,66,77,255);

        // Cabinet dimensions and type sizes are specified in millimetres.
        static Vector3 Mm(float x,float y,float z) => new(x*.001f,y*.001f,z*.001f);

        static void Plate(ChamberMesh mesh,float x,float y,float z,float w,float h,float depth,
            Color32 color,float corner=0,float emission=.5f)
        {
            mesh.Box(Mm(x,y,z),Mm(w,depth,h),color,corner*.001f,.0009f,.32f,emission,WallFacing);
        }

        Transform PanelPart(string name, System.Action<ChamberMesh> draw)
        {
            var node = Group(name,panel,Vector3.zero);
            var shape = new ChamberMesh();
            draw(shape);
            var mesh = shape.Bake(name);
            menuMeshes.Add(mesh);
            RenderMesh(node,mesh,chamberFinish,false);
            return node;
        }

        TextMesh Caption(string text,float x,float y,float height,Color32 ink,
            TextAnchor anchor=TextAnchor.MiddleLeft,Transform parent=null)
        {
            return Print("Caption",text,parent ? parent : panel,Mm(x,y,parent ? -6 : -14),
                Quaternion.identity,height*.001f,ink,anchor);
        }

        void Button(Command command,string text,float y,float x=0,float width=394,float height=45,
            bool primary=false,string value=null,bool warn=false,float type=14)
        {
            bool enabled = command != Command.None;
            var fill = !enabled ? Graphite : primary ? Turquoise : PanelGray;
            var ink = !enabled ? Aluminium : primary ? Ink : warn ? Amber : Ice;
            var cap = PanelPart(text,m =>
            {
                Plate(m,0,0,0,width,height,8,fill,5,.72f);
                if (primary && value == null)
                {
                    m.Strut(Mm(width*.5f-25,6,-5),Mm(width*.5f-19,0,-5),.0026f,.0026f,ink);
                    m.Strut(Mm(width*.5f-25,-6,-5),Mm(width*.5f-19,0,-5),.0026f,.0026f,ink);
                }
            });
            cap.localPosition = Mm(x,y,-17);
            bool compact = width < 182 || text.Length == 1;
            Caption(text,compact ? 0 : -width*.5f+16,1,type,ink,
                compact ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft,cap);
            if (value != null)
                Caption(value,width*.5f-15,1,11,enabled ? Turquoise : Silver,TextAnchor.MiddleRight,cap);
            if (!enabled) return;
            menuKeys.Add(new MenuKey
            {
                command=command, cap=cap, finish=cap.GetComponent<Renderer>(),
                bounds=new Rect((x-width*.5f)*.001f,(y-height*.5f)*.001f,width*.001f,height*.001f)
            });
        }

        void AnimateMenu()
        {
            foreach (var key in menuKeys)
            {
                int id = (int)key.command;
                bool focused = hover[0] == id || hover[1] == id;
                bool down = focused && (pending[0] == id || pending[1] == id);
                float depression = Mathf.MoveTowards(key.depression,down ? 1 : Stroke(id),Time.unscaledDeltaTime*22);
                float light = Mathf.MoveTowards(key.light,down ? 1 : focused ? .65f : 0,Time.unscaledDeltaTime*12);
                if (light == key.light && depression == key.depression) continue;
                key.light = light;
                key.depression = depression;
                var p = key.cap.localPosition;
                p.z = -.017f + .003f * depression;
                key.cap.localPosition = p;
                keyTint.SetColor("_Color",Color.Lerp(Color.white,new Color(1.25f,1.66f,1.85f),light));
                key.finish.SetPropertyBlock(keyTint);
            }
        }

        void DrawPanel()
        {
            bool main = screen is ScreenId.Home or ScreenId.Finale;
            PanelPart("Enamel housing",m =>
            {
                Plate(m,0,0,6,448,370,19,Graphite,18,.1f);
                Plate(m,0,0,-2,444,366,11,Porcelain,16,.55f);
                Plate(m,0,-23,-8,414,284,6,Recess,9,.82f);
                Plate(m,-198,140,-9,6,36,3,Ink,1);
                Plate(m,-198,148,-11,6,20,2,Cyan,1);
                Plate(m,-198,129,-11,6,9,2,Orange,1);
                for (int i=0;i<4;i++)
                {
                    float x = i%2==0 ? -211 : 211, y = i<2 ? -170 : 170;
                    m.Barrel(Mm(x,y,-7),Mm(x,y,-9),.0032f,Gunmetal,.5f,12);
                    Plate(m,x,y,-10,3.8f,.8f,1,Recess);
                }
                for (int i=0;i<8;i++) Plate(m,120+10*i,-174,-9,5,4,2,Gunmetal,1);
                if (main) DrawDock(m);
            });

            string instruction = desktop && !simulateHand ? "МЫШЬ   /   M   РУКА   /   V   ВИД   /   ESC   ПАУЗА" :
                "НАЖИМАЙТЕ УКАЗАТЕЛЬНЫМ ПАЛЬЦЕМ";
            Caption(instruction,-192,-173,7.2f,Gunmetal);

            void Title(string text,string detail)
            {
                Caption(text,-182,141,22,Ink);
                Caption(detail,196,140,12,Gunmetal,TextAnchor.MiddleRight);
            }

            switch (screen)
            {
                case ScreenId.Home:
                case ScreenId.Finale:
                    bool final = screen == ScreenId.Finale;
                    Title(final ? "Маршрут завершён" : "PORTAL SHIFT   /   MR",$"{save.Cleared:D2}  /  20");
                    ShowPip(final);
                    if (save.Finished) Caption("Пройдены все камеры",-188,83,12,Turquoise);
                    else Caption($"{save.Cleared+1:D2}    {Campaign.Levels[save.Cleared].Name}",-188,83,12,Silver);
                    Button(final ? Command.Repeat : Command.Start,
                        final ? "Повторить финал" : save.Finished ? "С первой камеры" : save.Started ? "Продолжить" : "Начать игру",
                        39,-78,236,48,true);
                    Button(Command.Levels,"Выбор камеры",-17,-78,236);
                    Button(final ? Command.Credits : Command.Help,final ? "Титры" : "Как играть",-69,-78,236);
                    Button(final ? Command.Home : Command.Settings,final ? "Главное меню" : "Настройки",-121,-78,236);
                    break;
                case ScreenId.Pause:
                    Title("Пауза",$"КАМЕРА   {levelIndex+1:D2}");
                    Caption(level.Name + (replay ? "    /    Повтор" : ""),-188,82,14,Turquoise);
                    Button(Command.Resume,"Продолжить",37,primary:true);
                    Button(Command.Retry,"Начать камеру заново",-17);
                    Button(Command.Settings,"Настройки",-71);
                    Button(Command.Home,"Главное меню",-125);
                    break;
                case ScreenId.Levels:
                    Title("Выбор камеры",$"СТР.   {page+1}  /  4");
                    for (int i=0;i<PageSize;i++)
                    {
                        int n = page*PageSize+i;
                        bool cleared = n < save.Cleared;
                        var id = cleared ? (Command)((int)Command.Chamber+n) : Command.None;
                        Button(id,$"{n+1:D2}    {Campaign.Levels[n].Name}",87-44*i,height:39,
                            value:cleared ? "Пройдена" : n==save.Cleared ? "Текущая" : "Закрыта",type:13);
                    }
                    Button(Command.Back,"В меню",-135,-133,128,40);
                    Button(page > 0 ? Command.Prev : Command.None,"Назад",-135,0,120,40);
                    Button(page < 3 ? Command.Next : Command.None,"Далее",-135,133,128,40);
                    break;
                case ScreenId.Settings:
                    Title("Настройки","МАКЕТ   /   ЗВУК");
                    Caption($"Звук эффектов    {Mathf.RoundToInt(save.Volume*100)}%",-181,86,13,Ice);
                    Button(Command.Softer,"−",85,88,67,41);
                    Button(Command.Louder,"+",85,163,67,41);
                    Button(Command.Hints,"Подсказки",37,value:save.Hints ? "Вкл." : "Выкл.");
                    Button(Command.Scale,"Масштаб макета",-14,value:$"{Mathf.RoundToInt(board.localScale.x*100)}%");
                    Button(Command.Placement,"Положение поля",-65,-65,264);
                    Button(Command.Center,recentered ? "Готово" : "Центр",-65,136,121);
                    Button(Command.Back,"Назад",-126,-140,112);
                    Button(Command.Reset,"Сбросить прогресс",-126,61,270,warn:true);
                    break;
                case ScreenId.Placement:
                    Title("Положение поля",$"ШАГ   {CampaignSave.PositionStep} СМ");
                    DrawPlacement();
                    break;
                case ScreenId.Confirm:
                    Title("Сброс прогресса","КАМПАНИЯ");
                    Caption("Начать с первой камеры?",-180,65,17,Amber);
                    Caption("Пройденные камеры снова закроются.",-180,12,12,Ice);
                    Caption("Расстановка будет удалена.",-180,-21,12,Ice);
                    Caption("Настройки останутся.",-180,-54,12,Silver);
                    Button(Command.Back,"Отмена",-120,-102,189,49,true);
                    Button(Command.Erase,"Сбросить",-120,102,189,49,warn:true);
                    break;
                case ScreenId.Help:
                    Title("Как играть","PIP-01");
                    Caption("Откройте роботу путь к двери.",-185,82,14,Turquoise);
                    Caption("Щипок поворачивает зеркало на 90°.",-185,44,12,Ice);
                    Caption("Перенесите синий портал или куб в слот.",-185,13,12,Ice);
                    Caption("Отпустите вне слота, чтобы отменить ход.",-185,-18,12,Ice);
                    Caption("Луч входит в любой портал с лицевой стороны.",-185,-49,11,Silver);
                    Caption("Потяните за ручку под экраном щипком.",-185,-78,11,Silver);
                    Button(Command.Back,"Назад",-130,-135,122);
                    Button(Command.Credits,"Титры",-130,68,256);
                    break;
                case ScreenId.Credits:
                    Title("Титры","PORTAL SHIFT");
                    Caption("PORTAL SHIFT   /   MR",-182,74,18,Turquoise);
                    Caption("Проект   ·   LamaFort",-182,25,14,Ice);
                    Caption("Робот   ·   PIP-01",-182,-12,14,Ice);
                    Caption("Движок   ·   Unity 6",-182,-49,12,Silver);
                    Caption("Шрифт   ·   PT Sans   /   ParaType",-182,-80,12,Silver);
                    Button(Command.Back,"Назад",-130);
                    break;
            }
        }

        void DrawPlacement()
        {
            var cm = save.PositionCm;
            var min = CampaignSave.MinPosition;
            var max = CampaignSave.MaxPosition;
            void Pair(int y, Command less, string a, string reading, Command more, string b)
            {
                Button(less,a,y,-145,104,46,type:13);
                Caption(reading,0,y,12,Turquoise,TextAnchor.MiddleCenter);
                Button(more,b,y,145,104,46,type:13);
            }
            Pair(83,cm.y < max.y ? Command.Raise : Command.None,"Выше",$"{-cm.y} см ниже глаз",
                cm.y > min.y ? Command.Lower : Command.None,"Ниже");
            Pair(28,cm.z > min.z ? Command.Nearer : Command.None,"Ближе",$"{cm.z} см впереди",
                cm.z < max.z ? Command.Farther : Command.None,"Дальше");
            string side = cm.x == 0 ? "По центру" : $"{Mathf.Abs(cm.x)} см " + (cm.x < 0 ? "влево" : "вправо");
            Pair(-27,cm.x > min.x ? Command.Left : Command.None,"Влево",side,
                cm.x < max.x ? Command.Right : Command.None,"Вправо");
            bool preview = !desktop || eyeView;
            Caption(preview ? "Контур внизу показывает размер и место поля" : "Нажмите V, чтобы увидеть поле из шлема",
                0,-75,9.5f,Silver,TextAnchor.MiddleCenter);
            Button(Command.Back,"Готово",-126,-113,167,47,true);
            Button(Command.PositionDefaults,"По умолчанию",-126,88,217,47,type:13);
            if (!preview) return;

            // A single mesh with no colliders. It remains visible below the panel
            // even before the first chamber, without resuming paused gameplay.
            var guide = PanelPart("Board footprint",m =>
            {
                const float front = -.246f;
                float mid = (front+backEdge)*.5f;
                for (int s=-1;s<=1;s+=2)
                {
                    float x=.4f+s*.525f, z=s<0 ? front : backEdge;
                    m.Box(new(x,0,mid),new(.007f,.006f,backEdge-front),Turquoise,emission:.82f);
                    m.Box(new(.4f,0,z),new(1.05f,.006f,.007f),Turquoise,emission:.82f);
                    for (int i=0;i<6;i++)
                        m.Box(new(.4f+s*(.043f+i*.084f),0,0),new(.047f,.004f,.005f),Ice,emission:.72f);
                }
                int desk = m.VertexCount;
                m.Box(Vector3.zero,new(1f,.038f,.144f),PanelGray,.01f,.004f);
                for (int i=0;i<6;i++)
                    m.Box(new(-.073f+i*.099f,.027f,0),new(.094f,.020f,.088f),Turquoise,.009f,.003f,emission:.55f);
                m.Box(new(-.305f,.003f,-.092f),new(.208f,.029f,.030f),Orange,.006f,emission:.65f);
                m.TransformFrom(desk,new(.4f,-.020f,-.163f),Quaternion.Euler(-14,0,0));
            });
            guide.localScale = board.localScale;
            PlaceFromPanel(guide);
        }

        void DrawDock(ChamberMesh m)
        {
            Plate(m,122,-20,-12,142,234,3,Ink,6);
            for (int i=0;i<20;i++)
                Plate(m,-190+i*11.75f,103,-13,9,4,2,i<save.Cleared ? Turquoise : Gunmetal,1,.95f);
            var centre = Mm(122,0,-15);
            m.Ring(centre,Quaternion.identity,new(.062f,.077f),.002f,.003f,Gunmetal);
            m.Ring(centre,Quaternion.identity,new(.062f,.077f),.003f,.004f,Cyan,emission:.92f,start:26,sweep:145);
            m.Ring(centre,Quaternion.identity,new(.062f,.077f),.003f,.004f,Orange,emission:.92f,start:208,sweep:92);
            m.Barrel(Mm(122,-89,-59),Mm(122,-79,-59),.061f,Gunmetal,.6f,32,endRadius:.058f);
            m.Ring(Mm(122,-78,-59),FloorFacing,new(.055f,.055f),.003f,.002f,Cyan,emission:.9f);
        }

        void ShowPip(bool celebrate)
        {
            Caption("PIP-01",122,-119,12,Silver,TextAnchor.MiddleCenter);
            var prefab = Resources.Load<GameObject>("PIP-01");
            if (!prefab) return;
            var pip = Instantiate(prefab,panel).transform;
            pip.localPosition = Mm(122,-77,-63);
            pip.localRotation = Quaternion.Euler(0,200,0);
            pip.localScale = Vector3.one*.90f;
            if (celebrate) pip.GetComponentInChildren<Animator>()?.Play("Celebrate");
        }
    }
}
