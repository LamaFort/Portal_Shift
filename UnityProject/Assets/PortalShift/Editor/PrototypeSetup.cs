using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PortalShift
{
    public static class PrototypeSetup
    {
        [MenuItem("Portal Shift/Create or open prototype")]
        public static void Create()
        {
            const string path = "Assets/PortalShift/Prototype.unity";
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null)
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                new GameObject("Portal Shift").AddComponent<Prototype>();
                EditorSceneManager.SaveScene(scene, path);
            }
            else EditorSceneManager.OpenScene(path);
            if (!EditorBuildSettings.scenes.Any(scene => scene.path == path))
                EditorBuildSettings.scenes = EditorBuildSettings.scenes
                    .Append(new EditorBuildSettingsScene(path, true)).ToArray();
            PlayerSettings.productName = "Portal Shift: MR";
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Portal Shift/Verify prototype logic")]
        public static void Verify()
        {
            BeamPath[] rays = {new(),new(),new()};
            var route = new List<Vector2Int>();
            if (Campaign.Levels.Length != 20) throw new InvalidOperationException("Expected 20 levels");
            VerifyTraceBounds();
            VerifyPortalPair();
            int count=0;
            foreach (var level in Campaign.Levels)
            {
                string name=level.Name;
                Power Read(int m,int s,int c) => Puzzle.Evaluate(level,m,s,c,rays);
                if (Read(level.InitialMirrors,level.Sockets.Length-1,0)!=Power.None)
                    throw new InvalidOperationException("Already powered: "+name);
                var combinations = new HashSet<Power>();
                int solutions=0;
                for (int m=0;m<1<<level.Mirrors.Length;m++)
                for (int s=0;s<level.Sockets.Length;s++)
                for (int c=0;c<=level.ClearDock;c++)
                {
                    count++;
                    var power=Read(m,s,c);
                    combinations.Add(power);
                    for (int i=0;i<level.Sources;i++)
                        VerifyBeam(level,rays[i],s);
                    if(level.Staged)
                    {
                        for(int step=0;step<3;step++)
                            if(Puzzle.FindRoute(level,power,route,step)!=(power==Level.Goal(step)))
                                throw new InvalidOperationException(name);
                        continue;
                    }
                    bool pass=Puzzle.FindRoute(level,power,route);
                    bool designed=((m^level.Solution)&level.Mask&~level.SharedMask)==0 && s==0 && c==level.ClearDock;
                    if ((designed && !pass) || pass!=(power==level.Required) || (!pass && route.Count!=0))
                        throw new InvalidOperationException($"Unsafe or unexpected solution in {name}: {m}/{s}/{c}");
                    if (!pass) continue;
                    solutions++;
                    for (int i=0;i<level.Circuits.Length;i++)
                    {
                        var ray=rays[i];
                        if (!level.Circuits.Any(d=>d.Target==ray.Hit && d.Sensor==ray.Cells[^1]))
                            throw new InvalidOperationException("Wrong receiver: "+name);
                    }
                    if (!rays.Take(level.Sources).Any(r=>r.Jump>=0) ||
                        route[0]!=level.Start || route[^2]!=level.DoorApproach ||
                        route[^1]!=level.Exit || (level.UsesBridge && !route.Contains(level.Crossing)) ||
                        route.Contains(new Vector2Int(2,level.WalkRow))==level.UsesRobotPortal)
                        throw new InvalidOperationException("Invalid exit: "+name);
                }
                var path=RouteGuide.Solve(level);
                Debug.Log($"Relay {name}: {string.Join("/",path.Select(a=>a.Length))} minimum moves");
                if (level == Campaign.Levels[1] || level == Campaign.Levels[8])
                {
                    if (RouteGuide.TrySolve(level,out _,allowReverse:false))
                        throw new InvalidOperationException("Orange entrance bypassed in "+name);
                    Debug.Log("Portal Shift REVERSE PASS: orange entrance required in "+name);
                }
                if(level.Staged)
                {
                    if(combinations.Count!=4 || path.Any(x=>x.Length==0))throw new InvalidOperationException(name);
                    continue;
                }
                if (solutions<(1<<(level.Mirrors.Length-level.RealCount+(level.SharedMask==0?0:1))) || combinations.Count!=(1<<level.Circuits.Length))
                    throw new InvalidOperationException("Missing independent state in "+name);
                foreach (var circuit in level.Circuits)
                {
                    int cut=level.Solution ^ ((level.InitialMirrors^level.Solution)&circuit.MirrorMask);
                    Power full=Read(level.Solution,0,level.ClearDock);
                    Power lost=Read(cut,0,level.ClearDock);
                    if (full!=level.Required || lost!=(full & ~circuit.Target) ||
                        Puzzle.FindRoute(level,lost,route) || Read(level.Solution,0,level.ClearDock)!=full)
                        throw new InvalidOperationException($"Stale {circuit.Target} in {name}");
                }
                if (Read(level.Solution,-1,level.ClearDock)==level.Required)
                    throw new InvalidOperationException("Portal pickup did not interrupt "+name);
                for (int dock=0;dock<level.ClearDock;dock++)
                    if (Read(level.Solution,0,dock)==level.Required)
                        throw new InvalidOperationException("Cube did not interrupt "+name);
            }
            Debug.Log($"Portal Shift PASS: {count} configurations, 20 chambers, decoys, live power and safe stages.");
        }

        static void VerifyBeam(Level level, BeamPath ray, int slot)
        {
            var cells = ray.Cells;
            int j = ray.Jump;
            if (cells.Count > Puzzle.TraceLimit + (j < 0 ? 1 : 2))
                throw new InvalidOperationException("Beam over budget in "+level.Name);
            if (j < 0) return;
            if (j < 2 || j >= cells.Count) throw new InvalidOperationException("Invalid split in "+level.Name);
            bool reverse = cells[j-1] == level.PortalExit;
            var incoming = cells[j-1] - cells[j-2];
            var outgoing = j+1 < cells.Count ? cells[j+1] - cells[j] : ray.Tail;
            if (cells[reverse ? j : j-1] != level.Sockets[slot] ||
                cells[reverse ? j-1 : j] != level.PortalExit ||
                incoming != (reverse ? Vector2Int.left : Vector2Int.up) ||
                outgoing != (reverse ? Vector2Int.down : Vector2Int.right))
                throw new InvalidOperationException("Invalid portal crossing in "+level.Name);
        }

        static void VerifyPortalPair()
        {
            // Orange -> blue -> mirror -> receiver. Trace the same path backwards
            // from the receiver to ensure both sides use reciprocal headings.
            var pair = new Level("Pair","53 13>32 30 40","22",cubeDocks:"31 12");
            var ray = new BeamPath();
            var emitter = pair.Circuits[0];
            Power Read(int slot, int dock) => Puzzle.Trace(pair,emitter.Source,emitter.Direction,
                pair.Solution,slot,dock,ray);
            if (Read(0,1)!=Power.Lock || ray.Jump!=5 || ray.Cells[^2]!=pair.Mirrors[0])
                throw new InvalidOperationException("Reverse beam missed the mirror or receiver");
            var expected = ray.Cells.AsEnumerable().Reverse().ToArray();
            Puzzle.Trace(pair,emitter.Sensor,-emitter.Incoming,pair.Solution,0,1,ray);
            if (ray.Jump!=4 || !ray.Cells.SequenceEqual(expected))
                throw new InvalidOperationException("Portal pair is not reciprocal");
            if (Puzzle.Trace(pair,emitter.Source,emitter.Direction,pair.Solution,0,1,ray,4)!=Power.None ||
                ray.Jump!=5 || ray.Cells.Count!=6 || ray.Cells[^1]!=pair.Sockets[0])
                throw new InvalidOperationException("Portal crossing reset the step budget");
            if (Read(0,0)!=Power.None || ray.Cells[^1]!=pair.CubeSlots[0] ||
                Read(-1,1)!=Power.None || ray.Jump>=0 || ray.Cells[^1]!=pair.PortalExit ||
                Read(0,1)!=Power.Lock)
                throw new InvalidOperationException("Blocked, lifted or restored reverse beam failed");
            if (Puzzle.Trace(pair,new Vector2Int(5,0),Vector2Int.left,pair.Solution,0,1,ray)!=Power.None)
                throw new InvalidOperationException("Receiver accepted light from the back");
            foreach (var face in new[] { pair.PortalExit, pair.Sockets[0] })
            foreach (var d in new[] { Vector2Int.left,Vector2Int.right,Vector2Int.up,Vector2Int.down })
            {
                if (d==(face==pair.PortalExit ? Vector2Int.left : Vector2Int.up)) continue;
                Puzzle.Trace(pair,face-d,d,pair.Solution,0,1,ray);
                if (ray.Jump>=0 || ray.Cells.Count!=2 || ray.Tail!=Vector2Int.zero)
                    throw new InvalidOperationException("Portal accepted a side or back hit");
            }

            // Two opposing emitters share the same cells and have independent jump budgets.
            var opposed = new Level("Duplex","21 23>04 54","13",bridge:"32 34 44");
            BeamPath[] beams = { new(), new() };
            if (Puzzle.Evaluate(opposed,opposed.Solution^1,0,0,beams)!=Power.None ||
                beams[0].Jump!=3 || beams[1].Jump!=6 ||
                !beams[0].Cells.SequenceEqual(beams[1].Cells.AsEnumerable().Reverse()))
                throw new InvalidOperationException("Simultaneous opposite beams interfered");
            Debug.Log("Portal Shift PAIR PASS: reciprocity, opposite rays, occlusion, pickup and faces.");
        }

        static void VerifyTraceBounds()
        {
            var ray = new BeamPath();
            // Start inside a closed four-mirror loop. The same cell and heading repeats.
            var loop = new Level("Loop","00 10 11 21 22 12 14>03 53","41");
            if (Puzzle.Trace(loop,Vector2Int.one,Vector2Int.right,10,0,0,ray)!=Power.None ||
                ray.Cells.Count!=5 || ray.Cells[^1]!=Vector2Int.one)
                throw new InvalidOperationException("Cycle did not stop");
            var level=Campaign.Levels[0];
            var source=level.Circuits[0];
            if (Puzzle.Trace(level,source.Source,source.Direction,level.Solution,0,0,ray,2)!=Power.None ||
                ray.Cells.Count!=3 || ray.Cells[^1]!=level.Mirrors[0])
                throw new InvalidOperationException("Trace exceeded its step budget");
            Debug.Log("Portal Shift TRACE PASS: reflections, cycle and per-emitter step budget.");
        }

        public static void SetupAndVerify()
        {
            Create();
            Verify();
        }
    }
}
