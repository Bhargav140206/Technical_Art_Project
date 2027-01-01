using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace Blackout.Editor
{
    internal static class FacilityAssets
    {
        internal const string Root="Assets/Blackout/";
        internal static readonly Dictionary<string,Material> Finishes=new Dictionary<string,Material>();
        internal static readonly Dictionary<string,GameObject> Kit=new Dictionary<string,GameObject>();
        internal static T Load<T>(string path) where T:UnityEngine.Object => AssetDatabase.LoadAssetAtPath<T>(Root+path);
        internal static T Asset<T>(string path,Func<T> create) where T:UnityEngine.Object
        {
            var a=Load<T>(path);if(a)return a;
            a=create();AssetDatabase.CreateAsset(a,Root+path);return a;
        }
        internal static Color ColorOf(string hex){ColorUtility.TryParseHtmlString("#"+hex,out var c);return c;}
        static Texture2D Tex(string name)=>Load<Texture2D>("Textures/"+name+".png");
        static Material Finish(string name,Shader shader)
        {
            if(!shader || ShaderUtil.ShaderHasError(shader))throw new Exception("Shader import failed for "+name);
            var mat=Asset("Materials/"+name+".mat",()=>new Material(shader));
            mat.shader=shader;mat.enableInstancing=true;Finishes[name]=mat;EditorUtility.SetDirty(mat);return mat;
        }
        internal static void Prepare()
        {
            Kit.Clear();Finishes.Clear();
            var lit=Shader.Find("Universal Render Pipeline/Lit");
            var palette=new Dictionary<string,string>{
                {"Concrete","A5A39B"},{"Aggregate","888B83"},{"Paint","53716B"},{"Steel","85928D"},
                {"Iron","4D5555"},{"Void","222A2A"},{"Safety","C79B4C"},{"Wood","987D60"},
                {"Rubber","383F3C"},{"Oxide","966C54"},{"Ivory","C4C4B5"},{"Screen","244942"},
                {"Glass","94BCBD"},{"Phosphor","91C9AE"},{"Amber","FFBC61"},{"Lamp","F8DFB3"},{"Core","60CBCB"}};
            foreach(var p in palette)
            {
                var c=ColorOf(p.Value);var name=p.Key;
                if(name=="Amber" || name=="Phosphor")
                {
                    var file=name=="Amber"?"BeaconLens":"SpecimenBands";
                    var finish=Finish(name,Load<Shader>("Shaders/"+file+".shader"));
                    finish.SetColor("_Tint",c*(name=="Amber"?2.4f:1.8f));
                    finish.SetFloat("_Rate",name=="Amber"?.48f:1.15f);
                    continue;
                }
                if(name=="Lamp" || name=="Core")
                {
                    var m=Finish(name,lit);m.SetColor("_BaseColor",c);
                    m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",c*(name=="Lamp"?2.1f:1.2f));continue;
                }
                if(name=="Aggregate")
                {
                    var m=Finish(name,lit);m.SetColor("_BaseColor",c);
                    m.SetTexture("_BaseMap",Tex("Aggregate_Albedo"));m.SetTexture("_BumpMap",Tex("Aggregate_Normal"));
                    m.EnableKeyword("_NORMALMAP");m.SetFloat("_Smoothness",.32f);continue;
                }
                if(name=="Steel" || name=="Iron" || name=="Oxide" || name=="Paint" || name=="Safety")
                {
                    var m=Finish(name,lit);m.SetColor("_BaseColor",c);m.EnableKeyword("_NORMALMAP");
                    m.SetFloat("_Metallic",name=="Paint"?.16f:.46f);m.SetFloat("_Smoothness",.36f);
                    m.SetTexture("_BaseMap",Tex("Steel_Albedo"));m.SetTexture("_BumpMap",Tex("Steel_Normal"));continue;
                }
                var material=Finish(name,lit);material.SetColor("_BaseColor",c);material.SetFloat("_Smoothness",name=="Glass"?.68f:.24f);
                if(name=="Glass")
                {
                    c.a=.29f;material.SetColor("_BaseColor",c);material.SetFloat("_Surface",1);
                    material.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);material.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
                    material.SetFloat("_ZWrite",0);material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");material.renderQueue=3000;
                }
                else
                {
                    material.SetTexture("_BaseMap",Tex("Concrete_Albedo"));material.SetTexture("_BumpMap",Tex("Concrete_Normal"));
                    material.EnableKeyword("_NORMALMAP");material.SetFloat("_BumpScale",.55f);
                }
            }
            for(int i=1;i<=8;i++)
            {
                var mat=Finish("Plate"+i,lit);var tex=Tex("Plate"+i);
                mat.SetTexture("_BaseMap",tex);mat.SetColor("_BaseColor",Color.white);
                mat.EnableKeyword("_EMISSION");mat.SetTexture("_EmissionMap",tex);mat.SetColor("_EmissionColor",Color.white*.21f);
                mat.SetFloat("_Smoothness",.25f);
            }
            foreach(string path in Directory.GetFiles(Root+"Models","*.obj"))
            {
                var source=AssetDatabase.LoadAssetAtPath<GameObject>(path.Replace('\\','/'));
                if(!source)throw new InvalidDataException(path);
                var name=Path.GetFileNameWithoutExtension(path);
                var parent=new GameObject(name);
                var instance=(GameObject)PrefabUtility.InstantiatePrefab(source);
                instance.name="Modeled mesh";instance.transform.SetParent(parent.transform,false);
                Bounds bounds=new Bounds();bool first=true;
                foreach(var renderer in instance.GetComponentsInChildren<MeshRenderer>())
                {
                    var slots=renderer.sharedMaterials;
                    for(int i=0;i<slots.Length;i++)
                    {
                        string key=slots[i]?slots[i].name:"(empty)";
                        if(!Finishes.TryGetValue(key,out var mat))throw new Exception(name+" includes unknown material slot "+key);
                        slots[i]=mat;
                    }
                    renderer.sharedMaterials=slots;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                    if(first){bounds=renderer.bounds;first=false;}else bounds.Encapsulate(renderer.bounds);
                }
                if(first)throw new Exception("No visible geometry in "+path);
                if(name=="Slab" && Mathf.Abs(bounds.size.x-4)>.05f)throw new Exception("Model unit error "+bounds);
                switch(name)
                {
                    case "TwinPipe":case "Duct":case "CableTray":case "Beacon":case "PortalFrame":
                    case "StripLuminaire":case "RoofCassette":case "ServiceStair":break;
                    default:var col=parent.AddComponent<BoxCollider>();col.center=bounds.center;col.size=bounds.size;break;
                }
                var prefab=PrefabUtility.SaveAsPrefabAsset(parent,Root+"Prefabs/"+name+".prefab");
                UnityEngine.Object.DestroyImmediate(parent);Kit[name]=prefab;
            }
            AssetDatabase.SaveAssets();
        }

        internal static VolumeProfile Profile(string name,Action<VolumeProfile> configure)
        {
            var profile=Asset("Lighting/"+name+".asset",ScriptableObject.CreateInstance<VolumeProfile>);
            if(profile.components.Count==0)
            {
                configure(profile);
                foreach(var c in profile.components){c.hideFlags=HideFlags.HideInHierarchy;AssetDatabase.AddObjectToAsset(c,profile);}
                EditorUtility.SetDirty(profile);
            }
            return profile;
        }
        internal static PanelSettings Panel()
        {
            var p=Asset("UI/FieldTerminalPanel.asset",ScriptableObject.CreateInstance<PanelSettings>);
            p.scaleMode=PanelScaleMode.ScaleWithScreenSize;p.referenceResolution=new Vector2Int(1366,768);
            p.screenMatchMode=PanelScreenMatchMode.MatchWidthOrHeight;p.match=.8f;
            if(!p.themeStyleSheet)
            {
                string id=Array.Find(AssetDatabase.FindAssets("t:ThemeStyleSheet"),s=>AssetDatabase.GUIDToAssetPath(s).Contains("Default"));
                if(id!=null)p.themeStyleSheet=AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(AssetDatabase.GUIDToAssetPath(id));
            }
            EditorUtility.SetDirty(p);return p;
        }
    }
}
