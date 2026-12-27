using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Security.Cryptography;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using U=UnityEngine.Object;

namespace AvatarStudioEdit {
public static partial class Fit {
    const float Pos=1e-5f, Deg=.001f, Mat=1e-5f, Sum=1e-6f;
    static string Out;
    static bool conditional;
    static string BodyFile,ShirtFile,Output;
    static string Arg(string key){
        string s=Environment.GetEnvironmentVariable("AVEDIT_"+key);
        Check(!String.IsNullOrWhiteSpace(s),"missing "+key);return s;
    }
    static string Asset(string key){
        var s=Arg(key);
        Check(s.StartsWith("Assets/",StringComparison.Ordinal) && s.EndsWith(".prefab",StringComparison.OrdinalIgnoreCase)
            && !s.Contains("\\") && !s.Contains(":") && s.Split('/').All(x=>x!="" && x!=".." && x!="."),"asset path");
        return s;
    }
    static void Guard(){
        Check(Application.isBatchMode && Application.unityVersion==Arg("VERSION") &&
            String.Equals(Path.GetFullPath(Application.dataPath),Path.GetFullPath(Arg("ASSETS")),StringComparison.OrdinalIgnoreCase),"scope");
        BodyFile=Asset("BASE");ShirtFile=Asset("PART");Output=Asset("OUTPUT");
        Check(new[]{BodyFile,ShirtFile,Output}.Distinct(StringComparer.OrdinalIgnoreCase).Count()==3,"duplicate");
        Out=Arg("REPORT");
        conditional=false;
    }
    static void Check(bool ok,string msg){if(!ok)throw new InvalidOperationException("BLOCKED "+msg);}
    static void Write(string name,object obj){
        var p=Path.Combine(Out,name+".json");
        Check(!File.Exists(p),"record exists");
        File.WriteAllText(p,JsonUtility.ToJson(obj,true));
    }
    static string Hash(Action<BinaryWriter> emit){
        using(var stream=new MemoryStream())using(var w=new BinaryWriter(stream)){
            emit(w);w.Flush();
            using(var alg=SHA256.Create())return BitConverter.ToString(alg.ComputeHash(stream.ToArray())).Replace("-","");
        }
    }
    static void Vector(BinaryWriter w,Vector3 v){w.Write(v.x);w.Write(v.y);w.Write(v.z);}
    static string Key(U obj){
        Check(obj,"missing asset");
        string guid;long local;
        Check(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(obj,out guid,out local),"identity");
        return AssetDatabase.GetAssetPath(obj)+"|"+guid+"|"+local;
    }
    static string PathOf(Transform t,Transform root){
        Check(t && (t==root || t.IsChildOf(root)),"foreign transform");
        return AnimationUtility.CalculateTransformPath(t,root);
    }
    static float Error(Matrix4x4 a,Matrix4x4 b){
        float v=0;
        for(int i=0;i<16;i++){float d=Math.Abs(a[i]-b[i]);Check(!float.IsNaN(d),"NaN");v=Math.Max(v,d);}
        return v;
    }
    static float Angle(Quaternion a,Quaternion b){
        var q=Quaternion.Inverse(a)*b;
        return 2*Mathf.Rad2Deg*Mathf.Atan2(new Vector3(q.x,q.y,q.z).magnitude,Mathf.Abs(q.w));
    }
    [Serializable] public class Rest {
        public string path,parent;
        public Vector3 position,scale;
        public Quaternion rotation;
        public Matrix4x4 matrix;
    }
    [Serializable] public class Shape {
        public string name;
        public int index,frame;
        public float frameWeight,current;
        public string deltas;
        public float maxDelta;
    }
    [Serializable] public class SurfaceInfo {
        public string path,root,mesh,material,texture,weights,bindposes,geometry,shapeDigest,texturePixels;
        public string[] slots;
        public int vertices,triangles,submeshes,influences,blended;
        public string motionProbe,shapeProbe,probeBone;
        public float maxSumError,maxBindError,bakedMotion,bakedShape;
        public List<Shape> frames=new List<Shape>();
    }
    [Serializable] public class Snapshot {
        public string prefab;
        public string[] dependencies;
        public int objects,components;
        public List<Rest> skeleton=new List<Rest>();
        public List<SurfaceInfo> surfaces=new List<SurfaceInfo>();
    }
    static Snapshot Analyze(GameObject go,string file,string name){
        var root=go.transform;
        var result=new Snapshot{prefab=Key(AssetDatabase.LoadAssetAtPath<GameObject>(file)),
            dependencies=AssetDatabase.GetDependencies(file,true)};
        foreach(var t in go.GetComponentsInChildren<Transform>(true)){
            Check(++result.objects<=512 && !t.name.Contains("/") && t.name.Length>0,"hierarchy");
            if(t==root) Check(t.localPosition.Equals(Vector3.zero) && t.localRotation.Equals(Quaternion.identity)
                && t.localScale.Equals(Vector3.one),"nonidentity root");
            foreach(var c in t.GetComponents<Component>()){
                Check(c && (c is Transform || c is SkinnedMeshRenderer),"unknown or missing component");
                result.components++;
                using var serialized=new SerializedObject(c);
                var it=serialized.GetIterator();
                while(it.Next(true))
                    if(it.propertyType==SerializedPropertyType.ObjectReference && !it.objectReferenceValue)
                        Check(it.objectReferenceInstanceIDValue==0,"missing reference "+it.propertyPath);
            }
            if(t==root || t.GetComponent<SkinnedMeshRenderer>())continue;
            result.skeleton.Add(new Rest{path=PathOf(t,root),parent=PathOf(t.parent,root),
                position=t.localPosition,rotation=t.localRotation,scale=t.localScale,
                matrix=root.worldToLocalMatrix*t.localToWorldMatrix});
        }
        Check(result.skeleton.Select(x=>x.path).Distinct().Count()==result.skeleton.Count,"ambiguous skeleton");
        foreach(var r in go.GetComponentsInChildren<SkinnedMeshRenderer>(true)){
            Mesh m=r.sharedMesh;
            Check(r.enabled && r.gameObject.activeInHierarchy && m && m.isReadable && m.vertexCount>0 &&
                m.vertexCount<=4096 && m.subMeshCount==1 && r.sharedMaterials.Length==1 && r.sharedMaterial &&
                r.sharedMaterial.shader && r.sharedMaterial.mainTexture && r.rootBone,"renderer");
            var tex=(Texture2D)r.sharedMaterial.mainTexture;
            var bones=r.bones;
            var poses=m.bindposes;
            Check(bones.Length<=512 && m.GetIndexCount(0)<=1000000 && m.GetTopology(0)==MeshTopology.Triangles,"size/topology");
            var s=new SurfaceInfo{path=PathOf(r.transform,root),root=PathOf(r.rootBone,root),
                slots=bones.Select(t=>PathOf(t,root)).ToArray(),mesh=Key(m),material=Key(r.sharedMaterial),
                texture=Key(tex),vertices=m.vertexCount,triangles=m.triangles.Length/3,submeshes=m.subMeshCount};
            Check(bones.Length>0 && poses.Length==bones.Length && s.slots.Distinct().Count()==bones.Length,"slot table");
            Check(tex.isReadable && (long)tex.width*tex.height<=1048576,"texture readback budget");
            s.texturePixels=Hash(w=>{foreach(var p in tex.GetPixels32()){w.Write(p.r);w.Write(p.g);w.Write(p.b);w.Write(p.a);}});
            var vs=m.vertices;var ix=m.triangles;
            for(int i=0;i<ix.Length;i+=3)
                Check(Vector3.Cross(vs[ix[i+1]]-vs[ix[i]],vs[ix[i+2]]-vs[ix[i]]).sqrMagnitude>0,"degenerate");
            s.geometry=Hash(w=>{foreach(var p in m.vertices)Vector(w,p);foreach(int i in m.triangles){
                Check(i>=0 && i<m.vertexCount,"triangle");w.Write(i);}});
            s.bindposes=Hash(w=>{for(int i=0;i<bones.Length;i++){
                s.maxBindError=Math.Max(s.maxBindError,Error(poses[i],bones[i].worldToLocalMatrix*r.transform.localToWorldMatrix));
                for(int j=0;j<16;j++)w.Write(poses[i][j]);
            }});
            Check(s.maxBindError<=Mat,"bindpose");
            if(s.maxBindError>0)conditional=true;
            var counts=m.GetBonesPerVertex();var weights=m.GetAllBoneWeights();
            Check(counts.Length==m.vertexCount,"weight coverage");
            s.weights=Hash(w=>{
                int cur=0;
                for(int i=0;i<counts.Length;i++){
                    int n=counts[i];Check(n>0,"unweighted");if(n>1)s.blended++;
                    w.Write(n);float sum=0;
                    for(int j=0;j<n;j++){
                        var bw=weights[cur++];Check(bw.boneIndex>=0 && bw.boneIndex<bones.Length &&
                            bw.weight>0 && bw.weight<=1,"invalid weight");
                        w.Write(bw.boneIndex);w.Write(bw.weight);sum+=bw.weight;
                    }
                    Check(Math.Abs(sum-1)<=Sum,"sum");
                    s.maxSumError=Math.Max(s.maxSumError,Math.Abs(sum-1));
                }
                s.influences=cur;Check(cur==weights.Length,"influence coverage");
            });
            Check(m.blendShapeCount<=4096,"shape budget");
            long total=0;
            for(int i=0;i<m.blendShapeCount;i++){
                int count=m.GetBlendShapeFrameCount(i);
                total+=count;
                Check(count>0 && total<=4096 && total*m.vertexCount<=131072,"frame budget");
            }
            for(int i=0;i<m.blendShapeCount;i++)for(int j=0;j<m.GetBlendShapeFrameCount(i);j++){
                var v=new Vector3[m.vertexCount];var n=new Vector3[v.Length];var t=new Vector3[v.Length];
                m.GetBlendShapeFrameVertices(i,j,v,n,t);
                var sh=new Shape{index=i,frame=j,name=m.GetBlendShapeName(i),frameWeight=m.GetBlendShapeFrameWeight(i,j),
                    current=r.GetBlendShapeWeight(i),maxDelta=v.Max(x=>x.magnitude)};
                sh.deltas=Hash(w=>{foreach(var a in new[]{v,n,t})foreach(var p in a)Vector(w,p);});
                s.frames.Add(sh);
            }
            s.shapeDigest=Hash(w=>{foreach(var a in s.frames){
                w.Write(a.index);w.Write(a.frame);w.Write(a.name);w.Write(a.frameWeight);w.Write(a.current);w.Write(a.deltas);}});
            Check(s.frames.Count==total,"frames");
            Bake(r,s);
            result.surfaces.Add(s);
        }
        Write(name,result);return result;
    }
    static void Bake(SkinnedMeshRenderer r,SurfaceInfo s){
        var tmp=new Mesh();
        var weights=r.sharedMesh.GetAllBoneWeights();
        Transform joint=r.bones[weights[0].boneIndex];
        s.probeBone=joint.name;
        var rot=joint.localRotation;
        var sh=s.frames.OrderByDescending(x=>x.maxDelta).FirstOrDefault();
        try {
            r.BakeMesh(tmp);var rest=tmp.vertices;
            Check(rest.Length==s.vertices,"BakeMesh");
            joint.localRotation=rot*Quaternion.Euler(0,0,18);
            r.BakeMesh(tmp);
            s.bakedMotion=tmp.vertices.Zip(rest,Vector3.Distance).Max();
            joint.localRotation=rot;
            s.motionProbe=s.bakedMotion>1e-4f?"PASS":"UNKNOWN";
            if(s.motionProbe!="PASS")conditional=true;
            s.shapeProbe="UNTESTED";
            if(sh!=null){
                r.SetBlendShapeWeight(sh.index,sh.current==sh.frameWeight?0:sh.frameWeight);
                r.BakeMesh(tmp);
                s.bakedShape=tmp.vertices.Zip(rest,Vector3.Distance).Max();
                s.shapeProbe=s.bakedShape>1e-4f?"PASS":"UNKNOWN";
                if(s.shapeProbe!="PASS")conditional=true;
            }
        } finally {
            joint.localRotation=rot;
            if(sh!=null)r.SetBlendShapeWeight(sh.index,sh.current);
            U.DestroyImmediate(tmp);
        }
    }
}
}