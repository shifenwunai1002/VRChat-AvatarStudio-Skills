using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using U=UnityEngine.Object;

namespace AvatarStudioEdit {
public static partial class Fit {
    [Serializable] public class Difference {
        public string path,status;
        public float localMeters,angleDegrees,scaleError,matrixError;
    }
    [Serializable] public class Slot {
        public int originalIndex,newIndex,baseArrayIndex;
        public string source,target;
    }
    [Serializable] public class Plan {
        public float positionMeters=Pos,rotationDegrees=Deg,matrixTolerance=Mat,weightSumTolerance=Sum;
        public string status,sourceArrayHash,targetArrayHash,originalRoot,targetRoot;
        public string action="Keep source slot order. Replace Transform references only. Reuse immutable mesh and all bindposes.";
        public List<Difference> deviations=new List<Difference>();
        public List<Slot> remap=new List<Slot>();
    }
    static string ArrayHash(string file,string[] paths){
        return Hash(w=>{w.Write(Key(AssetDatabase.LoadAssetAtPath<GameObject>(file)));
            for(int i=0;i<paths.Length;i++){w.Write(i);w.Write(paths[i]);}});
    }
    static Plan Match(Snapshot a,Snapshot b,SurfaceInfo original,SurfaceInfo destination,string targetFile,string record){
        var p=new Plan{originalRoot=original.root,targetRoot=destination.root};
        bool ok=a.skeleton.Count==b.skeleton.Count;
        foreach(var x in b.skeleton){
            var ys=a.skeleton.Where(y=>y.path==x.path && y.parent==x.parent).ToArray();
            if(ys.Length!=1){ok=false;p.deviations.Add(new Difference{path=x.path,status="UNKNOWN"});continue;}
            var y=ys[0];
            var delta=new Difference{path=x.path,localMeters=Vector3.Distance(x.position,y.position),
                angleDegrees=Angle(x.rotation,y.rotation),scaleError=Vector3.Distance(x.scale,y.scale),
                matrixError=Error(x.matrix,y.matrix)};
            if(!(delta.localMeters<=Pos && delta.angleDegrees<=Deg && delta.scaleError<=Mat && delta.matrixError<=Mat)){
                delta.status="BLOCKED";ok=false;
            }else if(delta.localMeters>0 || delta.angleDegrees>0 || delta.scaleError>0 || delta.matrixError>0){
                delta.status="CONDITIONAL";conditional=true;
            }else delta.status="PASS";
            p.deviations.Add(delta);
        }
        ok &= original.root==destination.root && original.root==a.surfaces[0].root &&
              original.slots.SequenceEqual(destination.slots);
        for(int i=0;i<original.slots.Length;i++){
            string path=original.slots[i];
            int target=Array.IndexOf(a.surfaces[0].slots,path);
            ok &= target>=0 && a.skeleton.Count(y=>y.path==path)==1;
            p.remap.Add(new Slot{source=ShirtFile+"#"+path,target=targetFile+"#"+path,
                originalIndex=i,newIndex=i,baseArrayIndex=target});
        }
        p.sourceArrayHash=ArrayHash(ShirtFile,original.slots);
        p.targetArrayHash=ArrayHash(targetFile,destination.slots);
        p.status=ok?(conditional?"CONDITIONAL":"PASS"):"BLOCKED";
        Write(record,p);
        Check(ok,"mapping");
        return p;
    }
    static void Exact(SurfaceInfo a,SurfaceInfo b){
        Check(a.path==b.path && a.root==b.root && a.slots.SequenceEqual(b.slots),"slot equality");
        Check(a.mesh==b.mesh && a.material==b.material && a.texture==b.texture && a.texturePixels==b.texturePixels,"resources");
        Check(a.weights==b.weights && a.geometry==b.geometry && a.bindposes==b.bindposes &&
              a.shapeDigest==b.shapeDigest && a.triangles==b.triangles && a.vertices==b.vertices,"exact content");
    }
    static GameObject Copy(string path){
        var src=AssetDatabase.LoadAssetAtPath<GameObject>(path);
        Check(src,"missing prefab");
        var clone=U.Instantiate(src);
        clone.name=src.name;
        return clone;
    }
    static void CheckOutput(GameObject result,Snapshot body,Snapshot shirt){
        var c=Analyze(result,Output,"assembled");
        Check(c.surfaces.Count==2 && c.objects==body.objects+1 && c.components==body.components+2,"counts");
        var top=c.surfaces.Single(x=>x.path==shirt.surfaces.Single().path);
        Exact(body.surfaces.Single(),c.surfaces.Single(x=>x!=top));
        Exact(shirt.surfaces.Single(),top);
        Check(!c.dependencies.Contains(BodyFile) && !c.dependencies.Contains(ShirtFile),"nested input");
        Match(c,shirt,shirt.surfaces.Single(),top,Output,"verified-map");
        var rs=result.GetComponentsInChildren<SkinnedMeshRenderer>();
        var cloth=rs.Single(r=>r.name==top.path);
        var bodyRenderer=rs.Single(r=>r!=cloth);
        Check(cloth.rootBone==bodyRenderer.rootBone,"root remap");
        for(int i=0;i<cloth.bones.Length;i++)
            Check(cloth.bones[i]==result.transform.Find(top.slots[i]) && bodyRenderer.bones.Contains(cloth.bones[i]),"foreign slot");
        Check(c.skeleton.Count==body.skeleton.Count && c.skeleton.All(r=>body.skeleton.Any(
            t=>t.path==r.path && Error(t.matrix,r.matrix)<=Mat)),"body skeleton");
    }
    public static void Preview(){Build(false);}
    public static void Assemble(){Build(true);}
    static void Build(bool save){
        Guard();
        Check(!File.Exists(Output) && !File.Exists(Output+".meta"),"new output only");
        var body=Copy(BodyFile);
        var shirt=Copy(ShirtFile);
        try {
            var a=Analyze(body,BodyFile,"base");
            var b=Analyze(shirt,ShirtFile,"part");
            var original=b.surfaces.Single();
            var plan=Match(a,b,original,original,BodyFile,"plan");
            var source=shirt.GetComponentInChildren<SkinnedMeshRenderer>();
            var target=body.GetComponentInChildren<SkinnedMeshRenderer>();
            Check(!source.bones.Intersect(target.bones).Any() && source.sharedMesh!=target.sharedMesh,
                "independent sources");
            Check(source.transform.parent==shirt.transform && source.transform.childCount==0 &&
                !body.transform.Find(source.name) && target.transform.parent==body.transform && target.transform.childCount==0,
                "surface structure or name collision");
            var mapped=plan.remap.Select(s=>target.bones[s.baseArrayIndex]).ToArray();
            var proposed=body.transform.localToWorldMatrix*shirt.transform.worldToLocalMatrix*source.transform.localToWorldMatrix;
            var poses=source.sharedMesh.bindposes;
            for(int i=0;i<mapped.Length;i++){
                float err=Error(poses[i],mapped[i].worldToLocalMatrix*proposed);
                Check(err<=Mat,"target bindpose");
                conditional|=err>0;
            }
            plan.status=conditional?"CONDITIONAL":"PASS";
            Write("compatibility",plan);
            if(!save){
                Debug.Log("FIT_OK Preview "+plan.status);
                return;
            }
            Check(File.ReadAllText(Path.Combine(Arg("PREVIEW"),"compatibility.json"))==
                File.ReadAllText(Path.Combine(Out,"compatibility.json")),"plan changed");
            var top=U.Instantiate(source,body.transform,false);
            top.name=source.name;
            top.bones=mapped;
            top.rootBone=target.rootBone;
            body.name="Assembled";
            Check(top.bones.SequenceEqual(mapped) && top.sharedMesh==source.sharedMesh &&
                  top.sharedMaterial==source.sharedMaterial,"pre-save");
            Check(!File.Exists(Output) && !File.Exists(Output+".meta"),"output appeared");
            Check(PrefabUtility.SaveAsPrefabAsset(body,Output)!=null,"output save");

        } finally {U.DestroyImmediate(body);U.DestroyImmediate(shirt);}
        Debug.Log("FIT_OK Assemble "+(conditional?"CONDITIONAL":"PASS"));
    }
    public static void Reload(){
        Guard();
        AssetDatabase.ImportAsset(Output,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);
        var body=Copy(BodyFile);
        var shirt=Copy(ShirtFile);
        var result=PrefabUtility.LoadPrefabContents(Output);
        try{
            CheckOutput(result,Analyze(body,BodyFile,"base"),Analyze(shirt,ShirtFile,"part"));
        }finally{
            PrefabUtility.UnloadPrefabContents(result);
            U.DestroyImmediate(body);U.DestroyImmediate(shirt);
        }
        Debug.Log("FIT_OK Reload "+(conditional?"CONDITIONAL":"PASS"));
    }
}
}