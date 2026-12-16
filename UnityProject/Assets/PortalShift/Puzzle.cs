using System;
using System.Collections.Generic;
using UnityEngine;

namespace PortalShift
{
    [Flags]
    public enum Power { None = 0, Lock = 1, Bridge = 2, Link = 4 }

    // The path definition supplies the layout and a test oracle. At runtime rays only
    // know geometry. Any beam that reaches a receiver from the front can power it.
    public readonly struct Circuit
    {
        public readonly Power Target;
        public readonly Vector2Int Source, Direction, Sensor, Incoming;
        public readonly int MirrorMask;

        public Circuit(Power target, Vector2Int source, Vector2Int direction,
            Vector2Int sensor, Vector2Int incoming, int mask)
        {
            Target = target;
            Source = source;
            Direction = direction;
            Sensor = sensor;
            Incoming = incoming;
            MirrorMask = mask;
        }
    }

    public sealed class Level
    {
        public string Name { get; }
        public Vector2Int[] Mirrors { get; }
        public Vector2Int[] Sockets { get; }
        public Vector2Int[] CubeSlots { get; }
        public Circuit[] Circuits { get; }
        public Power Required { get; }
        // The fixed orange face. Either face can emit or receive light.
        public Vector2Int PortalExit { get; }
        public int InitialMirrors { get; }
        public int Solution { get; }
        public bool Staged { get; }
        public int Sources => Staged ? 1 : Circuits.Length;
        public int RealCount { get; }
        public int SharedMask { get; }
        public int Pairs { get; }
        public int Mask => (1<<RealCount)-1;

        // A striped driver rotates its partner. The partner can also be adjusted alone.
        // Pairs are disjoint, so the same transform converts orientation deltas to clicks.
        public int Linked(int bits)
        {
            for (int i=0;i<2*Pairs;i+=2)
                if ((bits & 1<<i)!=0) bits ^= 2<<i;
            return bits;
        }
        public static Power Goal(int stage) => stage==0 ? Power.Link : stage==1 ? Power.Bridge : Power.Lock;
        public int ClearDock => Math.Max(0, CubeSlots.Length - 1);
        public bool UsesBridge => (Required & Power.Bridge) != 0;
        public bool UsesRobotPortal => (Required & Power.Link) != 0;
        public int WalkRow => 5;
        public Vector2Int Start => new(0, WalkRow);
        public Vector2Int PortalGap => new(2, WalkRow);
        public Vector2Int Crossing => new(UsesRobotPortal ? 4 : 2, WalkRow);
        public Vector2Int DoorApproach => new(5, WalkRow);
        public Vector2Int Exit => DoorApproach + Vector2Int.up;
        public bool Gap(int x) => (UsesBridge && x == Crossing.x) || (UsesRobotPortal && x == PortalGap.x);

        // Board authoring format. A waypoint between two segments is a real mirror.
        public Level(string name, string door, string sparePads, string cubeDocks = "",
            string bridge = "", string link = "", string aligned = "", string spare = "", int pairs = 0)
        {
            Name = name;
            var circuits = new List<Circuit>();
            var turns = new List<Vector2Int>();
            var occupied = new HashSet<Vector2Int>();
            var ready = Cells(aligned);
            var pads = new List<Vector2Int>();
            int solution = 0, initial = 0, sharedMask=0;
            Vector2Int exit = default;
            void Reserve(Vector2Int p)
            {
                if (!occupied.Add(p)) throw new ArgumentException($"{name}: overlapping device at {p}");
            }

            void Add(Power target, string path)
            {
                if (path.Length == 0) return;
                string[] halves = path.Split('>');
                if (halves.Length > 2) throw new ArgumentException(name);
                var first = Cells(halves[0]);
                var last = halves.Length == 1 ? first : Cells(halves[1]);
                Reserve(first[0]);
                Reserve(last[^1]);
                if (halves.Length == 2)
                {
                    var incoming = Heading(first[^2],first[^1]);
                    var outgoing = Heading(last[0],last[1]);
                    bool throughBlue = incoming == Vector2Int.up && outgoing == Vector2Int.right;
                    bool throughOrange = incoming == Vector2Int.left && outgoing == Vector2Int.down;
                    if (pads.Count != 0 || !(throughBlue || throughOrange))
                        throw new ArgumentException($"{name}: invalid portal crossing");
                    pads.Add(throughBlue ? first[^1] : last[0]);
                    exit = throughBlue ? last[0] : first[^1];
                    Reserve(exit);
                }
                int mask = 0;
                void PlaceMirrors(Vector2Int[] points)
                {
                    for (int i = 1; i < points.Length - 1; i++)
                    {
                        var p = points[i];

                        var incoming = Heading(points[i-1],p);
                        var outgoing = Heading(p,points[i+1]);
                        if (incoming.x * outgoing.x + incoming.y * outgoing.y != 0)
                            throw new ArgumentException($"{name}: invalid turn {p}");
                        int other=turns.IndexOf(p);
                        if(other>=0)
                        {
                            int shared=1<<other;
                            if (((solution&shared)!=0)!=(outgoing!=new Vector2Int(incoming.y,incoming.x)))
                                throw new ArgumentException("Incompatible shared reflector in "+name);
                            mask|=shared; sharedMask|=shared;
                            continue;
                        }
                        Reserve(p);
                        int bit = 1 << turns.Count;
                        turns.Add(p);
                        mask |= bit;
                        if (outgoing != new Vector2Int(incoming.y,incoming.x)) solution |= bit;
                        if (Array.IndexOf(ready,p) < 0) initial |= bit;
                    }
                }
                PlaceMirrors(first);
                if (halves.Length == 2) PlaceMirrors(last);
                circuits.Add(new Circuit(target, first[0], Heading(first[0],first[1]),
                    last[^1], Heading(last[^2],last[^1]), mask));
            }

            Add(Power.Lock,door);
            Add(Power.Bridge,bridge);
            Add(Power.Link,link);
            if (pads.Count != 1) throw new ArgumentException($"{name}: expected one portal pair");
            pads.AddRange(Cells(sparePads));
            Sockets = pads.ToArray();
            CubeSlots = Cells(cubeDocks);
            foreach (var p in Sockets) Reserve(p);
            foreach (var p in CubeSlots) Reserve(p);
            foreach (var p in ready) if (!turns.Contains(p)) throw new ArgumentException($"{name}: no mirror at {p}");
            if (Sockets.Length > 3 || Sockets.Length < 2 || turns.Count > 12) throw new ArgumentException(name);
            Circuits = circuits.ToArray();
            foreach (var circuit in Circuits) Required |= circuit.Target;
            PortalExit = exit;
            SharedMask=sharedMask; RealCount=turns.Count;
            Pairs=pairs;
            foreach (var p in Cells(spare)) { Reserve(p); turns.Add(p); }
            Mirrors = turns.ToArray();
            Solution = solution;
            InitialMirrors = solution ^ initial;
        }

        // Shared-source chambers store the actual hardware, never a prescribed beam path.
        // Sensors are listed in travel order. Direction codes describe the incoming ray.
        public Level(string name,string source,string exit,string mirrors,string pads,string docks,
            string sensors,int initial,int pairs)
        {
            Staged=true;
            Name=name;
            Required=Power.Link|Power.Bridge|Power.Lock;
            Mirrors=Cells(mirrors);
            RealCount=Mirrors.Length;
            Sockets=Cells(pads);
            CubeSlots=Cells(docks);
            PortalExit=Cells(exit)[0];
            InitialMirrors=initial;
            Pairs=pairs;
            var origin=Cells(source)[0];
            var inputs=sensors.Split(' ');
            Circuits=new Circuit[3];
            var occupied=new HashSet<Vector2Int>{origin,PortalExit};
            foreach (var set in new[]{Mirrors,Sockets,CubeSlots})
                foreach(var pos in set) if(!occupied.Add(pos)) throw new ArgumentException(name);
            for(int i=0;i<3;i++)
            {
                var cell=Cells(inputs[i].Substring(0,2))[0];
                if(!occupied.Add(cell)) throw new ArgumentException(name);
                var dir=inputs[i][2] switch { 'R'=>Vector2Int.right,'L'=>Vector2Int.left,
                    'U'=>Vector2Int.up,'D'=>Vector2Int.down,_=>throw new ArgumentException(name)};
                Circuits[i]=new Circuit(Goal(i),origin,Vector2Int.right,cell,dir,0);
            }
        }

        static Vector2Int[] Cells(string cells) =>
            Array.ConvertAll(cells.Split(' ', StringSplitOptions.RemoveEmptyEntries), pair =>
            {
                if (pair.Length != 2 || pair[0] < '0' || pair[0] > '5' || pair[1] < '0' || pair[1] > '4')
                    throw new ArgumentException(pair);
                return new Vector2Int(pair[0]-'0',pair[1]-'0');
            });

        static Vector2Int Heading(Vector2Int a,Vector2Int b)
        {
            var d = b-a;
            if ((d.x == 0) == (d.y == 0)) throw new ArgumentException($"Invalid segment {a} to {b}");
            return new Vector2Int(Math.Sign(d.x),Math.Sign(d.y));
        }
    }

    public sealed class BeamPath
    {
        public readonly List<Vector2Int> Cells = new(Puzzle.TraceLimit+2);
        internal readonly byte[] Visited = new byte[30];
        public int Jump { get; internal set; }
        public Vector2Int Tail { get; internal set; }
        public Power Hit { get; internal set; }
    }

    public static class Puzzle
    {
        public const int TraceLimit = 32;

        // No retained power state. Carrying a piece removes it from the optical grid.
        public static Power Evaluate(Level level, int mirrors, int slot, int cube, BeamPath[] rays,
            bool allowReverse = true)
        {
            Power power = Power.None;
            for (int i = 0; i < level.Sources; i++)
            {
                var emitter = level.Circuits[i];
                power |= Trace(level,emitter.Source,emitter.Direction,mirrors,slot,cube,rays[i],
                    allowReverse: allowReverse);
            }
            return power;
        }

        public static Power Trace(Level level, Vector2Int cell, Vector2Int direction, int mirrors,
            int slot, int cube, BeamPath ray, int limit = TraceLimit, bool allowReverse = true)
        {
            var cells = ray.Cells;
            cells.Clear();
            cells.Add(cell);
            Array.Clear(ray.Visited,0,ray.Visited.Length);
            ray.Hit = Power.None;
            ray.Jump = -1;
            ray.Tail = Vector2Int.zero;
            for (int step = 0; step < Math.Min(TraceLimit,limit); step++)
            {
                cell += direction;
                if (cell.x < 0 || cell.x > 5 || cell.y < 0 || cell.y > 4)
                {
                    ray.Tail = direction;
                    break;
                }
                int index = cell.x + 6 * cell.y;
                byte bit = (byte)(direction.x > 0 ? 1 : direction.x < 0 ? 2 : direction.y > 0 ? 4 : 8);
                if ((ray.Visited[index] & bit) != 0) break;
                ray.Visited[index] |= bit;
                cells.Add(cell);
                if (cube >= 0 && level.CubeSlots.Length > 0 && cell == level.CubeSlots[cube]) break;
                bool orange = cell == level.PortalExit;
                if (orange || (slot >= 0 && cell == level.Sockets[slot]))
                {
                    if (slot < 0 || ray.Jump >= 0 || (orange && !allowReverse)) break;
                    if (direction != (orange ? Vector2Int.left : Vector2Int.up)) break;
                    // Jump is the start of the second line, never draw across the gap.
                    ray.Jump = cells.Count;
                    cell = orange ? level.Sockets[slot] : level.PortalExit;
                    cells.Add(cell);
                    direction = orange ? Vector2Int.down : Vector2Int.right;
                    continue;
                }
                foreach (var device in level.Circuits)
                {
                    if (cell == device.Source) return Power.None;
                    if (cell == device.Sensor)
                    {
                        if (direction == device.Incoming) ray.Hit = device.Target;
                        return ray.Hit;
                    }
                }
                int mirror = Array.IndexOf(level.Mirrors,cell);
                if (mirror >= 0)
                {
                    var reflected = new Vector2Int(direction.y,direction.x);
                    direction = (mirrors & (1 << mirror)) == 0 ? reflected : -reflected;
                }
            }
            return Power.None;
        }

        // There is a single runway. In the finale it has two independent gaps.
        public static bool FindRoute(Level level, Power power, List<Vector2Int> route,int stage=0)
        {
            route.Clear();
            if(level.Staged)
            {
                if((power & Level.Goal(stage))==0)return false;
                if(stage==0) { route.Add(new Vector2Int(1,level.WalkRow)); route.Add(new Vector2Int(3,level.WalkRow)); }
                else if(stage==1) { route.Add(level.Crossing); route.Add(level.DoorApproach); }
                else route.Add(level.Exit);
                return true;
            }
            if ((power & Power.Lock) == 0) return false;
            for (int x=0; x<=level.DoorApproach.x; x++)
            {
                if (level.UsesRobotPortal && x==level.PortalGap.x && (power & Power.Link)!=0) continue;
                if (level.Gap(x) && !(level.UsesBridge && x==level.Crossing.x && (power & Power.Bridge)!=0))
                {
                    route.Clear();
                    return false;
                }
                route.Add(new Vector2Int(x,level.WalkRow));
            }
            route.Add(level.Exit);
            return true;
        }
    }
}
