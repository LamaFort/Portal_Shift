using UnityEngine;

namespace PortalShift
{
    // A compact plan-space light map gives the small-scale fixtures soft
    // contact and penumbra even on the headset, where the sun has no shadow map.
    sealed class ChamberLighting
    {
        const int Resolution = 144;
        const float Left = -.18f;
        const float Front = -.27f;
        const float Width = 1.16f;
        readonly Color32[] shell = new Color32[Resolution*Resolution];
        readonly Color32[] lighting = new Color32[Resolution*Resolution];
        readonly Texture2D texture;
        float length;

        public Texture2D Texture => texture;
        public Vector4 Projection => new(Left,Front,1f/Width,1f/length);

        public ChamberLighting()
        {
            texture = new Texture2D(Resolution,Resolution,TextureFormat.RGBA32,false,true)
            {
                name = "Chamber irradiance",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
        }

        public void SetArchitecture(float back)
        {
            length = back+.10f-Front;
            for (int j=0;j<Resolution;j++)
            for (int i=0;i<Resolution;i++)
            {
                float x=Left+(i+.5f)*Width/Resolution, z=Front+(j+.5f)*length/Resolution;
                float toBack = Mathf.Max(0,back-z);
                float toLeft = Mathf.Max(0,x+.100f);
                float ambient = 1-.27f*Mathf.Exp(-toBack*18)-.21f*Mathf.Exp(-toLeft*22);
                float beam = Mathf.Exp(-Mathf.Pow((x-.27f)/.30f,4)-Mathf.Pow((z-back+.06f)/.12f,2));
                float shade = 1-.44f*(1-Mathf.SmoothStep(0,1,Mathf.Clamp01(toBack/.13f)));
                shell[j*Resolution+i] = new Color(ambient,shade,beam,1);
            }
        }

        void StampCircuits(Level level)
        {
            System.Array.Copy(shell,lighting,shell.Length);
            for (int i=0;i<level.Sources;i++) Stamp(level.Circuits[i].Source,.060f,.12f);
            foreach (var device in level.Circuits) Stamp(device.Sensor,.062f,.13f);
        }

        public void SetDevices(Level level, int slot, int cubeSlot, bool open)
        {
            StampCircuits(level);
            if (slot >= 0) Stamp(level.Sockets[slot],.058f,.14f);
            Stamp(level.PortalExit,.061f,.14f);
            foreach (var mirror in level.Mirrors) Stamp(mirror,.056f,.13f);
            if (cubeSlot >= 0 && level.CubeSlots.Length>0) Stamp(level.CubeSlots[cubeSlot],.061f,.12f);
            if (!open) Stamp(level.DoorApproach,.057f,.14f);
            texture.SetPixels32(lighting);
            texture.Apply(false);
        }

        public void SetStaticOptics(Level level)
        {
            StampCircuits(level);
            texture.SetPixels32(lighting);
            texture.Apply(false);
        }

        void Stamp(Vector2Int cell, float radius, float height)
        {
            var centre = new Vector2(cell.x*.16f,cell.y*.16f);
            var offset = new Vector2(-.49f,-.35f)*height;
            float radiusSquared=radius*radius;
            float extent=radius*1.6f+offset.magnitude;
            int x0=Mathf.Clamp(Mathf.FloorToInt((centre.x-extent-Left)*Resolution/Width),0,Resolution-1);
            int x1=Mathf.Clamp(Mathf.CeilToInt((centre.x+extent-Left)*Resolution/Width),0,Resolution-1);
            int y0=Mathf.Clamp(Mathf.FloorToInt((centre.y-extent-Front)*Resolution/length),0,Resolution-1);
            int y1=Mathf.Clamp(Mathf.CeilToInt((centre.y+extent-Front)*Resolution/length),0,Resolution-1);
            for (int y=y0;y<=y1;y++)
            for (int x=x0;x<=x1;x++)
            {
                var delta = new Vector2(Left+(x+.5f)*Width/Resolution,Front+(y+.5f)*length/Resolution)-centre;
                float along = Mathf.Clamp01(Vector2.Dot(delta,offset)/offset.sqrMagnitude);
                float contact = Mathf.Clamp01(1-delta.sqrMagnitude/(radiusSquared*2.35f));
                float cast = Mathf.Clamp01(1-(delta-offset*along).sqrMagnitude/(radiusSquared*1.8f));
                int index = y*Resolution+x;
                Color32 light = lighting[index];
                light.r = (byte)Mathf.Min(light.r,255*(1-.46f*contact));
                light.g = (byte)Mathf.Min(light.g,255*(1-.74f*cast*(1-.30f*along)));
                lighting[index] = light;
            }
        }

        public void Dispose()
        {
            if (Application.isPlaying) Object.Destroy(texture);
            else Object.DestroyImmediate(texture);
        }
    }
}
