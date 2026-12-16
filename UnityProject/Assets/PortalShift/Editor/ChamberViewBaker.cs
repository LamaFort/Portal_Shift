using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace PortalShift
{
    // One small octahedral atlas per level. Column zero looks out from the
    // fixed orange portal, subsequent columns from each blue socket. The runtime
    // needs one texture lookup per lens pixel and no portal render cameras.
    public static class ChamberViewBaker
    {
        const int Tile = 256;
        const int FaceSize = 160;
        const int Columns = 4;
        const string Folder = "Assets/PortalShift/Resources/ChamberViews";
        static readonly Quaternion[] Orientations =
        {
            Quaternion.LookRotation(Vector3.right,Vector3.up),
            Quaternion.LookRotation(Vector3.left,Vector3.up),
            Quaternion.LookRotation(Vector3.up,Vector3.back),
            Quaternion.LookRotation(Vector3.down,Vector3.forward),
            Quaternion.LookRotation(Vector3.forward,Vector3.up),
            Quaternion.LookRotation(Vector3.back,Vector3.up)
        };

        readonly struct Sample
        {
            public readonly int Face, Pixel;
            public readonly float U, V;

            public Sample(Vector3 direction)
            {
                var a=new Vector3(Mathf.Abs(direction.x),Mathf.Abs(direction.y),Mathf.Abs(direction.z));
                Face=a.x>=a.y && a.x>=a.z ? (direction.x>=0?0:1) :
                    a.y>=a.z ? (direction.y>=0?2:3) : (direction.z>=0?4:5);
                var local=Quaternion.Inverse(Orientations[Face])*direction;
                float px=Mathf.Clamp((local.x/local.z*.5f+.5f)*FaceSize-.5f,0,FaceSize-1.001f);
                float py=Mathf.Clamp((local.y/local.z*.5f+.5f)*FaceSize-.5f,0,FaceSize-1.001f);
                Pixel=(int)py*FaceSize+(int)px;
                U=px-(int)px;
                V=py-(int)py;
            }

            public Color32 Read(Color32[][] faces)
            {
                var f=faces[Face];
                return Color32.Lerp(Color32.Lerp(f[Pixel],f[Pixel+1],U),
                    Color32.Lerp(f[Pixel+FaceSize],f[Pixel+FaceSize+1],U),V);
            }
        }

        static Sample[] Directions()
        {
            var samples=new Sample[Tile*Tile];
            for (int y=0;y<Tile;y++)
            for (int x=0;x<Tile;x++)
            {
                float u=2f*x/(Tile-1)-1, v=2f*y/(Tile-1)-1;
                float w=1-Mathf.Abs(u)-Mathf.Abs(v);
                if (w<0)
                {
                    float oldU=u;
                    u=(1-Mathf.Abs(v))*Mathf.Sign(oldU);
                    v=(1-Mathf.Abs(oldU))*Mathf.Sign(v);
                }
                samples[y*Tile+x]=new Sample(new Vector3(u,v,w).normalized);
            }
            return samples;
        }

        [MenuItem("Portal Shift/Bake portal views")]
        public static void Bake()
        {
            if (EditorApplication.isPlaying)
                throw new InvalidOperationException("Run the optical bake in Edit Mode.");
            Directory.CreateDirectory(Folder);
            var samples=Directions();
            var target=new RenderTexture(FaceSize,FaceSize,24,RenderTextureFormat.ARGB32) { antiAliasing=2 };
            var readback=new Texture2D(FaceSize,FaceSize,TextureFormat.RGBA32,false);
            var previous=RenderTexture.active;
            try
            {
                for (int index=0;index<Campaign.Levels.Length;index++)
                {
                    var level=Campaign.Levels[index];
                    if (level.Sockets.Length+1>Columns)
                        throw new InvalidOperationException($"Too many sockets for the optical atlas of {level.Name}.");
                    if (!Application.isBatchMode)
                        EditorUtility.DisplayProgressBar("Baking portal views",level.Name,(float)index/Campaign.Levels.Length);
                    BakeRoom(index,level,target,readback,samples);
                }
            }
            finally
            {
                RenderTexture.active=previous;
                target.Release();
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(readback);
                if (!Application.isBatchMode) EditorUtility.ClearProgressBar();
            }

            AssetDatabase.Refresh();
            for (int i=0;i<Campaign.Levels.Length;i++)
            {
                var importer=(TextureImporter)AssetImporter.GetAtPath(PathFor(i));
                importer.wrapMode=TextureWrapMode.Clamp;
                importer.filterMode=FilterMode.Trilinear;
                importer.mipmapEnabled=true;
                importer.isReadable=false;
                importer.textureCompression=TextureImporterCompression.Compressed;
                importer.maxTextureSize=1024;
                importer.SaveAndReimport();
            }
            Debug.Log($"Portal Shift optics: baked {Campaign.Levels.Length} offline chamber atlases.");
        }

        static string PathFor(int index) => $"{Folder}/{index+1:D2}.png";

        static void BakeRoom(int index,Level level,RenderTexture target,Texture2D readback,Sample[] samples)
        {
            Scene preview=EditorSceneManager.NewPreviewScene();
            var atlas=new Texture2D(Columns*Tile,Tile,TextureFormat.RGBA32,false);
            try
            {
                var root=new GameObject("Optical bake");
                SceneManager.MoveGameObjectToScene(root,preview);
                root.AddComponent<Prototype>().CreateOpticsBakeRoom(index);
                var eye=new GameObject("Lens camera");
                SceneManager.MoveGameObjectToScene(eye,preview);
                var camera=eye.AddComponent<Camera>();
                camera.enabled=false;
                camera.scene=preview;
                camera.clearFlags=CameraClearFlags.SolidColor;
                camera.backgroundColor=new Color(.13f,.19f,.23f);
                camera.targetTexture=target;
                camera.nearClipPlane=.003f;
                camera.farClipPlane=3f;
                camera.aspect=1;
                camera.fieldOfView=90;
                camera.allowHDR=false;
                camera.useOcclusionCulling=false;
                var faces=new Color32[6][];
                var pixels=new Color32[Tile*Tile];
                for (int column=0;column<=level.Sockets.Length;column++)
                {
                    var cell=column==0?level.PortalExit:level.Sockets[column-1];
                    eye.transform.position=new Vector3(cell.x*.16f,.075f,cell.y*.16f);
                    for (int face=0;face<6;face++)
                    {
                        eye.transform.rotation=Orientations[face];
                        camera.Render();
                        RenderTexture.active=target;
                        readback.ReadPixels(new Rect(0,0,FaceSize,FaceSize),0,0,false);
                        faces[face]=readback.GetPixels32();
                    }
                    for (int i=0;i<pixels.Length;i++) pixels[i]=samples[i].Read(faces);
                    atlas.SetPixels32(column*Tile,0,Tile,Tile,pixels);
                }
                File.WriteAllBytes(PathFor(index),atlas.EncodeToPNG());
                camera.targetTexture=null;
            }
            finally
            {
                Object.DestroyImmediate(atlas);
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }
    }
}
