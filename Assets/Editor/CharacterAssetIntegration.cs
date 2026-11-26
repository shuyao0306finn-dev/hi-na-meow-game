using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using System.Collections.Generic;

public static class CharacterAssetIntegration
{
    public static readonly string[] Keys = { "Cow", "Tabby", "OrangeWhite", "Siamese", "Monday", "Chef", "Hungry" };
    const string Art = "Assets/Art/Characters/";
    static string ReportDirectory {
        get { var path=Path.GetFullPath("Temp/CharacterIntegration");Directory.CreateDirectory(path);return path; }
    }

    public static void Inspect()
    {
        AssetDatabase.Refresh();
        var text = new StringBuilder();
        InspectOne("Baseline", AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Cat/SceneCat.prefab"), text);
        foreach (string key in Keys)
        {
            string path = Art + key + "/" + key + ".fbx";
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            importer.animationType = ModelImporterAnimationType.Legacy;
            importer.importAnimation = false;
            importer.optimizeGameObjects = false;
            importer.isReadable = true;
            importer.SaveAndReimport();
            InspectOne(key, AssetDatabase.LoadAssetAtPath<GameObject>(path), text);
        }
        File.WriteAllText(Path.Combine(ReportDirectory,"unity-models.txt"), text.ToString());
        Debug.Log("CHARACTER_INSPECTION_PASS");
    }

    // Keep Pan's approved animation rig. Rebind delivered weighted geometry to that rig
    // in its idle pose; incoming FBX object scales and Max/Blender bone spellings vary.
    public static void Build()
    {
        AssetDatabase.Refresh();
        Directory.CreateDirectory("Assets/Resources/Characters");
        var reference=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Cat/SceneCat.prefab"));
        var animation=reference.GetComponentInChildren<Animation>(true);
        var idle=AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Resources/Cat/Animations/Idle.anim");
        idle.SampleAnimation(animation.gameObject,0f);
        var referenceMesh=reference.GetComponentInChildren<SkinnedMeshRenderer>();
        Bounds targetBounds=BoundsOf(SkinVertices(referenceMesh));
        var log=new StringBuilder();log.AppendLine("Target idle geometry: "+targetBounds);
        foreach(string key in Keys)
        {
            var delivered=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Art+key+"/"+key+".fbx"));
            var source=delivered.GetComponentInChildren<SkinnedMeshRenderer>();
            var prefab=UnityEngine.Object.Instantiate(reference);
            prefab.name=key;
            var target=prefab.GetComponentInChildren<SkinnedMeshRenderer>();
            var canonical=prefab.GetComponentsInChildren<Transform>(true).GroupBy(t=>BoneKey(t.name)).ToDictionary(g=>g.Key,g=>g.First());
            var bones=source.bones.Select(b=>canonical.TryGetValue(BoneKey(b.name),out var bone) ? bone : throw new InvalidOperationException(key+" missing bone "+b.name)).ToArray();
            var points=SkinVertices(source);
            var left=source.bones.First(b=>BoneKey(b.name)=="shoulder_L");
            var right=source.bones.First(b=>BoneKey(b.name)=="shoulder_R");
            Vector3 side=right.position-left.position;side.y=0;
            Vector3 targetSide=canonical["shoulder_R"].position-canonical["shoulder_L"].position;targetSide.y=0;
            Quaternion yaw=Quaternion.FromToRotation(side.normalized,targetSide.normalized);
            for(int i=0;i<points.Length;i++)points[i]=yaw*points[i];
            Bounds bounds=BoundsOf(points);float scale=targetBounds.size.y/bounds.size.y;
            Vector3 offset=new Vector3(targetBounds.center.x, targetBounds.min.y, targetBounds.center.z)-new Vector3(bounds.center.x,bounds.min.y,bounds.center.z)*scale;
            for(int i=0;i<points.Length;i++)points[i]=target.transform.InverseTransformPoint(points[i]*scale+offset);
            var mesh=UnityEngine.Object.Instantiate(source.sharedMesh);mesh.name=key+"_AnimatedGeometry";mesh.vertices=points;
            mesh.bindposes=bones.Select(b=>b.worldToLocalMatrix*target.localToWorldMatrix).ToArray();
            mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();
            string meshPath=Art+key+"/"+key+"_AnimatedGeometry.asset";
            if(AssetDatabase.LoadAssetAtPath<Mesh>(meshPath))EditorUtility.CopySerialized(mesh,AssetDatabase.LoadAssetAtPath<Mesh>(meshPath));else AssetDatabase.CreateAsset(mesh,meshPath);
            target.sharedMesh=AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);target.bones=bones;
            target.rootBone=canonical["spine"];target.updateWhenOffscreen=true;
            target.localBounds=mesh.bounds;
            var material=MaterialFor(key,false);
            target.sharedMaterials=source.sharedMaterials.Select((m,i)=>key=="OrangeWhite" && i!=1 ? MaterialFor(key,true) : material).ToArray();
            var identity=prefab.AddComponent<MeowKitchen.CatIdentity>();identity.assetKey=key;
            int handIndex=Array.FindIndex(source.bones,b=>BoneKey(b.name)=="hand_R");
            Vector3 palm=Vector3.zero;float weight=0;
            var skinWeights=mesh.boneWeights;
            float maximum=skinWeights.Max(w=>HandInfluence(w,handIndex));
            for(int i=0;i<points.Length;i++){
                var w=skinWeights[i];
                float influence=HandInfluence(w,handIndex);
                if(influence<maximum*.8f || influence<.01f)continue;
                palm+=target.transform.TransformPoint(points[i])*influence;weight+=influence;
            }
            if(weight<1)throw new InvalidOperationException("Cannot locate delivered right paw: "+key);
            identity.handGrip=new GameObject("Held item grip").transform;
            identity.handGrip.position=palm/weight;
            identity.handGrip.rotation=Quaternion.identity;
            identity.handGrip.SetParent(canonical["hand_R_end"],true);
            PrefabUtility.SaveAsPrefabAsset(prefab,"Assets/Resources/Characters/"+key+".prefab");
            log.AppendLine(key+" vertices="+mesh.vertexCount+" bones="+bones.Length+" normalization="+scale+" yaw="+yaw.eulerAngles);
            UnityEngine.Object.DestroyImmediate(delivered);UnityEngine.Object.DestroyImmediate(prefab);
        }
        UnityEngine.Object.DestroyImmediate(reference);AssetDatabase.SaveAssets();AssetDatabase.Refresh();
        File.WriteAllText(Path.Combine(ReportDirectory,"integration.txt"),log.ToString());
        Debug.Log("CHARACTER_BUILD_PASS");
    }

    static string BoneKey(string name)=>name.Replace('.', '_');
    static float HandInfluence(BoneWeight w,int hand)=>(w.boneIndex0==hand?w.weight0:0)+(w.boneIndex1==hand?w.weight1:0)+(w.boneIndex2==hand?w.weight2:0)+(w.boneIndex3==hand?w.weight3:0);
    static Bounds BoundsOf(Vector3[] points){var b=new Bounds(points[0],Vector3.zero);foreach(var p in points)b.Encapsulate(p);return b;}
    static Vector3[] SkinVertices(SkinnedMeshRenderer renderer)
    {
        var mesh=renderer.sharedMesh;var points=mesh.vertices;var weights=mesh.boneWeights;
        var matrices=renderer.bones.Select((bone,i)=>bone.localToWorldMatrix*mesh.bindposes[i]).ToArray();
        for(int i=0;i<points.Length;i++){
            var v=points[i];var w=weights[i];
            points[i]=matrices[w.boneIndex0].MultiplyPoint3x4(v)*w.weight0+matrices[w.boneIndex1].MultiplyPoint3x4(v)*w.weight1+matrices[w.boneIndex2].MultiplyPoint3x4(v)*w.weight2+matrices[w.boneIndex3].MultiplyPoint3x4(v)*w.weight3;
        }
        return points;
    }
    static Material MaterialFor(string key,bool paw)
    {
        string suffix=paw ? "_Paw" : "";
        string path=Art+key+"/"+key+suffix+".mat";
        var material=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!material || !material.shader || !material.mainTexture)
            throw new InvalidOperationException("Missing delivered character material or texture: "+path);
        return material;
    }

    static void InspectOne(string key, GameObject source, StringBuilder text)
    {
        var root = UnityEngine.Object.Instantiate(source);
        text.AppendLine("CHARACTER " + key);
        foreach (var renderer in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            text.AppendLine("MESH " + renderer.name + " vertices=" + renderer.sharedMesh.vertexCount + " bounds=" + renderer.bounds + " materials=" + string.Join(",", renderer.sharedMaterials.Select(m=>m ? m.name : "NULL")) + " bones=" + renderer.bones.Length);
            var bind = renderer.sharedMesh.bindposes;
            for(int i=0;i<renderer.bones.Length;i++)
                text.AppendLine("BIND " + renderer.bones[i].name + " world=" + (renderer.localToWorldMatrix*bind[i].inverse).GetColumn(3).ToString("F4") + " actual=" + renderer.bones[i].position.ToString("F4"));
            var baked=new Mesh();renderer.BakeMesh(baked); text.AppendLine("BAKED " + baked.bounds);UnityEngine.Object.DestroyImmediate(baked);
        }
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            text.AppendLine("NODE " + AnimationUtility.CalculateTransformPath(t, root.transform) + " pos=" + t.localPosition.ToString("F4") + " rot=" + t.localRotation.ToString("F4") + " scale=" + t.localScale.ToString("F4"));
        UnityEngine.Object.DestroyImmediate(root);
    }
}
