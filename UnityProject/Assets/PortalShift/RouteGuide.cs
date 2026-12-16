#if UNITY_EDITOR || UNITY_STANDALONE
using System;
using System.Collections.Generic;
namespace PortalShift
{
    // Test/preview only. BFS over the physical controls, including linked rotations.
    public static class RouteGuide
    {
        public static int[][] Solve(Level level)
        {
            if (TrySolve(level,out var steps)) return steps;
            throw new InvalidOperationException(level.Name);
        }

        public static bool TrySolve(Level level, out int[][] steps, bool allowReverse = true)
        {
            int stages=level.Staged ? 3 : 1;
            var rays=new BeamPath[]{new(),new(),new()};
            var queue=new Queue<(int m,int s,int c,int step)>();
            var prev=new Dictionary<(int,int,int,int),((int,int,int,int) from,int action)>();
            var start=(level.InitialMirrors,level.Sockets.Length-1,0,0);
            queue.Enqueue(start);
            prev[start]=(start,-1);
            while(queue.Count>0)
            {
                var node=queue.Dequeue();
                if(node.step==stages)
                {
                    var path=new List<int>[stages];
                    for(int i=0;i<stages;i++)path[i]=new List<int>();
                    while(node!=start)
                    {
                        var edge=prev[node];
                        path[edge.from.Item4].Insert(0,edge.action);
                        node=edge.from;
                    }
                    steps=Array.ConvertAll(path,x=>x.ToArray());
                    return true;
                }
                void Push(int m,int s,int c,int action)
                {
                    int step=node.step;
                    if(prev.ContainsKey((m,s,c,step)))return;
                    var goal=level.Staged ? Level.Goal(step) : level.Required;
                    if(Puzzle.Evaluate(level,m,s,c,rays,allowReverse)==goal)step++;
                    var next=(m,s,c,step);
                    if(prev.TryAdd(next,(node,action)))queue.Enqueue(next);
                }
                for(int i=0;i<level.Mirrors.Length;i++) Push(node.m^level.Linked(1<<i),node.s,node.c,10+i);
                for(int s=0;s<level.Sockets.Length;s++)Push(node.m,s,node.c,100+s);
                for(int c=0;c<=level.ClearDock;c++)Push(node.m,node.s,c,200+c);
            }
            steps=Array.Empty<int[]>();
            return false;
        }
    }
}
#endif
