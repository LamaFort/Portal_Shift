using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace PortalShift
{
    sealed class CampaignWindow : EditorWindow
    {
        readonly BeamPath[] rays = {new(),new(),new()};
        readonly List<Vector2Int> route = new();
        int stage;
        int index, mirrors, slot, cube;
        Vector2 scroll;

        [MenuItem("Portal Shift/Campaign preview")]
        static void Open() => GetWindow<CampaignWindow>("Portal Shift Campaign");

        void OnEnable() => ResetBoard(Campaign.Levels[index]);

        void ResetBoard(Level level)
        {
            stage = 0;
            mirrors = level.InitialMirrors;
            slot = level.Sockets.Length - 1;
            cube = 0;
        }

        static string DeviceName(Power device) => device switch
        {
            Power.Lock => "Дверь",
            Power.Bridge => "Мост",
            Power.Link => "Портал",
            _ => "Нет"
        };

        void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            int pick = EditorGUILayout.Popup("Камера",index,Campaign.Levels.Select((l,i)=>$"{i+1:D2}  {l.Name}").ToArray());
            var level = Campaign.Levels[pick];
            if (pick != index) ResetBoard(level);
            index = pick;
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Сброс")) ResetBoard(level);
                if (!level.Staged && GUILayout.Button("Решение"))
                {
                    mirrors=level.Solution;
                    slot=0;
                    cube=level.ClearDock;
                }
                foreach (var c in level.Circuits)
                    if (!level.Staged && GUILayout.Button(DeviceName(c.Target)))
                        mirrors ^= (level.InitialMirrors ^ level.Solution) & c.MirrorMask;
            }
            var power=Puzzle.Evaluate(level,mirrors,slot,cube,rays);
            if(level.Staged) stage=GUILayout.Toolbar(stage,new[]{"Портал","Мост","Дверь"});
            bool ready=Puzzle.FindRoute(level,power,route,stage);
            EditorGUILayout.LabelField("Питание",power==Power.None ? "Нет" : string.Join(", ",
                level.Circuits.Where(c=>(power & c.Target)!=0).Select(c=>DeviceName(c.Target))));
            EditorGUILayout.LabelField("PIP-01",ready ? "Путь открыт" : "Ожидание");
            for (int i=0;i<level.Sources;i++)
            {
                var ray=rays[i];
                string path=ray.Jump<0 ? "Без перехода" :
                    ray.Cells[ray.Jump-1]==level.PortalExit ? "Оранжевый → синий" : "Синий → оранжевый";
                EditorGUILayout.LabelField($"Луч {i+1}",$"{path}   /   Приёмник — {DeviceName(ray.Hit)}");
            }
            for (int row=level.Exit.y;row>=0;row--)
            {
                using var line = new EditorGUILayout.HorizontalScope();
                for (int x=0;x<6;x++)
                {
                    var cell=new Vector2Int(x,row);
                    int turn=System.Array.IndexOf(level.Mirrors,cell);
                    int pad=System.Array.IndexOf(level.Sockets,cell);
                    int dock=System.Array.IndexOf(level.CubeSlots,cell);
                    string text="";
                    for (int i=0;i<level.Circuits.Length;i++)
                    {
                        var device=level.Circuits[i];
                        if (i<level.Sources && cell==device.Source) text+=" E"+(i+1);
                        if (cell==device.Sensor) text+=" "+DeviceName(device.Target);
                        if (i<level.Sources && rays[i].Cells.Contains(cell)) text+=" *"+(i+1);
                    }
                    if (cell==level.PortalExit) text+=" Оранж.";
                    if (pad>=0) text+=pad==slot?" Синий":" o";
                    if (dock>=0) text+=dock==cube?" C":" c";
                    if (turn>=0) text+=(mirrors & 1<<turn)==0?" /":" \\";
                    if (cell==level.Start) text+=" PIP";
                    if (cell==level.DoorApproach) text+=" Проход";
                    if (cell==level.Exit) text+=" Шлюз";
                    if (row==level.WalkRow && level.Gap(x))
                        text+=level.UsesRobotPortal && x==2?" Переход":" Настил";
                    if (route.Contains(cell)) text+=" +";
                    if (!GUILayout.Button($"{x},{row}{text}",GUILayout.MinWidth(100),GUILayout.MinHeight(32))) continue;
                    if (turn>=0) mirrors ^= level.Linked(1<<turn);
                    if (pad>=0) slot=pad;
                    if (dock>=0) cube=dock;
                }
            }
            EditorGUILayout.HelpBox("Нажмите на зеркало, гнездо синего портала (o) или площадку куба (c). Звёздочкой отмечены лучи, плюсом — путь робота.",MessageType.None);
            if (GUILayout.Button("Проверить кампанию")) PrototypeSetup.Verify();
            EditorGUILayout.EndScrollView();
        }
    }
}
