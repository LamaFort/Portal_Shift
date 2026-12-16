using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PortalShift
{
    // A wall, floor or device uses one vertex-coloured mesh. Small fasteners,
    // cut lines and emissive insets share the draw call with their housing.
    sealed class ChamberMesh
    {
        readonly List<Vector3> vertices = new();
        readonly List<Vector3> normals = new();
        readonly List<Color32> colors = new();
        readonly List<Vector2> coatingUV = new();
        readonly List<Vector2> finish = new();
        readonly List<int> indices = new();
        public int VertexCount => vertices.Count;

        public Mesh Bake(string name)
        {
            var mesh = new Mesh { name = name };
            if (vertices.Count > ushort.MaxValue) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetUVs(0, coatingUV);
            mesh.SetUVs(1, finish);
            mesh.SetTriangles(indices, 0);
            mesh.UploadMeshData(true);
            return mesh;
        }

        public void TransformFrom(int first, Vector3 position, Quaternion rotation)
        {
            for (int i = first; i < vertices.Count; i++)
            {
                vertices[i] = position + rotation * vertices[i];
                normals[i] = rotation * normals[i];
            }
        }

        int Vertex(Vector3 p, Vector3 n, Color32 color, Vector2 surface)
        {
            int index = vertices.Count;
            vertices.Add(p);
            normals.Add(n);
            colors.Add(color);
            finish.Add(surface);
            var axes = new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z));
            var uv = axes.y >= axes.x && axes.y >= axes.z ? new Vector2(p.x,p.z) :
                axes.z >= axes.x ? new Vector2(p.x,p.y) : new Vector2(p.z,p.y);
            coatingUV.Add(uv * 2.8f);
            return index;
        }

        void Triangle(int a, int b, int c, bool flip)
        {
            indices.Add(a);
            indices.Add(flip ? c : b);
            indices.Add(flip ? b : c);
        }

        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, Color32 color, Vector2 surface)
        {
            var normal = Vector3.Cross(b - a, c - a);
            float area = normal.magnitude;
            if (area < 1e-12f) return;
            normal /= area;
            bool flip = Vector3.Dot(normal, outward) < 0;
            if (flip) normal = -normal;
            int first = Vertex(a, normal, color, surface);
            Vertex(b, normal, color, surface);
            Vertex(c, normal, color, surface);
            Vertex(d, normal, color, surface);
            Triangle(first, first+1, first+2, flip);
            Triangle(first, first+2, first+3, flip);
        }

        // Chamfer the plan corners and bevel the top and bottom lips independently.
        public void Box(Vector3 center, Vector3 size, Color32 color, float corner = 0,
            float bevel = 0, float polish = .22f, float emission = 0, Quaternion? rotation = null)
        {
            int first = VertexCount;
            float x = size.x * .5f, y = size.y * .5f, z = size.z * .5f;
            float clip = Mathf.Min(corner, Mathf.Min(x,z)*.75f);
            bevel = Mathf.Min(bevel, Mathf.Min(y*.8f, Mathf.Min(x,z)*.4f));
            var surface = new Vector2(polish, emission);
            Vector2[] outline = clip > 0 ? new Vector2[] {
                new(-x+clip,-z), new(x-clip,-z), new(x,-z+clip), new(x,z-clip),
                new(x-clip,z), new(-x+clip,z), new(-x,z-clip), new(-x,-z+clip)
            } : new Vector2[] { new(-x,-z), new(x,-z), new(x,z), new(-x,z) };

            Vector3 Point(int i, float h, float inset)
            {
                var point = outline[i];
                return new Vector3(point.x * (1 - inset / x), h, point.y * (1 - inset / z));
            }

            int count = outline.Length;
            for (int i=0; i<count; i++)
            {
                int j = (i+1) % count;
                var outward = Point(i,0,0) + Point(j,0,0);
                Quad(Point(i,-y+bevel,0), Point(j,-y+bevel,0), Point(j,y-bevel,0),
                    Point(i,y-bevel,0), outward, color, surface);
                if (bevel <= 0) continue;
                Quad(Point(i,y-bevel,0), Point(j,y-bevel,0), Point(j,y,bevel),
                    Point(i,y,bevel), outward.normalized + Vector3.up, color, surface);
                Quad(Point(i,-y,bevel), Point(j,-y,bevel), Point(j,-y+bevel,0),
                    Point(i,-y+bevel,0), outward.normalized + Vector3.down, color, surface);
            }
            int top = VertexCount;
            for (int i=0; i<count; i++) Vertex(Point(i,y,bevel), Vector3.up, color, surface);
            int bottom = VertexCount;
            for (int i=0; i<count; i++) Vertex(Point(i,-y,bevel), Vector3.down, color, surface);
            for (int i=1; i<count-1; i++)
            {
                Triangle(top, top+i, top+i+1, true);
                Triangle(bottom, bottom+i, bottom+i+1, false);
            }
            TransformFrom(first, center, rotation ?? Quaternion.identity);
        }

        public void Strut(Vector3 from, Vector3 to, float width, float height, Color32 color)
        {
            var delta = to - from;
            var up = Mathf.Abs(delta.normalized.y) > .98f ? Vector3.forward : Vector3.up;
            Box((from+to)*.5f, new Vector3(width,height,delta.magnitude), color,
                rotation: Quaternion.LookRotation(delta, up));
        }

        // Closed cylinder or frustum with a smooth machined outer wall.
        public void Barrel(Vector3 from, Vector3 to, float radius, Color32 color,
            float polish = .45f, int sides = 24, float endRadius = -1, float emission = 0)
        {
            if (endRadius < 0) endRadius = radius;
            var axis = (to-from).normalized;
            var basis = Quaternion.FromToRotation(Vector3.forward, axis);
            var surface = new Vector2(polish, emission);
            int a = Vertex(from, -axis, color, surface);
            int b = Vertex(to, axis, color, surface);
            for (int i=0; i<=sides; i++)
            {
                float angle = 2*Mathf.PI*i/sides;
                var radial = basis * new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0);
                var p = from + radius*radial;
                var q = to + endRadius*radial;
                var normal = (radial + axis * ((radius-endRadius)/(to-from).magnitude)).normalized;
                int v = Vertex(p,normal,color,surface);
                Vertex(q,normal,color,surface);
                Vertex(p,-axis,color,surface);
                Vertex(q,axis,color,surface);
                if (i == 0) continue;
                Triangle(v-4,v,v+1,false);
                Triangle(v-4,v+1,v-3,false);
                Triangle(a,v-2,v+2,true);
                Triangle(b,v-1,v+3,false);
            }
        }

        // Axis is local +Z. The front and rear bevels catch different highlights
        // as the player walks around an aperture.
        public void Ring(Vector3 center, Quaternion rotation, Vector2 radii, float band,
            float depth, Color32 color, float polish = .55f, float emission = 0,
            int sides = 40, float start = 0, float sweep = 360)
        {
            int first = VertexCount;
            var surface = new Vector2(polish, emission);
            float h = depth*.5f, edge = Mathf.Min(band*.23f,h*.65f);
            Vector3 At(float cos, float sin, float inset, float axial) =>
                new((radii.x-inset)*cos,(radii.y-inset)*sin,axial);
            for (int i=0; i<sides; i++)
            {
                float a=(start+sweep*i/sides)*Mathf.Deg2Rad;
                float b=(start+sweep*(i+1)/sides)*Mathf.Deg2Rad;
                float ca=Mathf.Cos(a), sa=Mathf.Sin(a), cb=Mathf.Cos(b), sb=Mathf.Sin(b);
                var outwards = new Vector3(ca+cb,sa+sb,0).normalized;
                void Strip(float r0, float z0, float r1, float z1, Vector3 normal)
                {
                    Quad(At(ca,sa,r0,z0), At(cb,sb,r0,z0), At(cb,sb,r1,z1),
                        At(ca,sa,r1,z1), normal, color, surface);
                }
                Strip(0,-h+edge,0,h-edge,outwards);
                Strip(0,h-edge,edge,h,outwards + Vector3.forward);
                Strip(edge,h,band,h,Vector3.forward);
                Strip(band,h,band,-h,-outwards);
                Strip(band,-h,edge,-h,Vector3.back);
                Strip(edge,-h,0,-h+edge,outwards + Vector3.back);
                if (sweep < 360 && (i == 0 || i == sides-1))
                {
                    float c=i==0?ca:cb, s=i==0?sa:sb;
                    Quad(At(c,s,0,-h+edge),At(c,s,band,-h),At(c,s,band,h),At(c,s,0,h-edge),
                        new Vector3(-s,c,0)*(i==0?-1:1),color,surface);
                }
            }
            TransformFrom(first, center, rotation);
        }
    }
}
