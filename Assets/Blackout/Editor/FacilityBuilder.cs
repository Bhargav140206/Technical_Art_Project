using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using static Blackout.Editor.FacilityAssets;
using Object=UnityEngine.Object;

namespace Blackout.Editor
{
    [Serializable] public class PlanPoint { public int x,z; public Vector2Int Cell=>new Vector2Int(x/4,z/4); }
    [Serializable] public class Room : PlanPoint { public int w,d; }
    [Serializable] public class Placement { public string model; public float x,y,z,yaw; }
    [Serializable] public class View { public float x,z,y,tx,tz,ty; }
    [Serializable] public class Zone { public string name; public float height; public PlanPoint[] points; public Room[] rooms; public Placement[] props; public View[] views; }
    [Serializable] public class FacilityPlan { public Zone[] zones; }

    public static class FacilityBuilder
    {
        public const string ScenePath=Root+"Scenes/Blackout_Facility.unity";
        public const string Evidence="Blackout_Evidence";
        public static FacilityPlan Plan=>JsonUtility.FromJson<FacilityPlan>(File.ReadAllText(Root+"Editor/FacilityLayout.json"));
        static readonly Vector2Int[] Sides={Vector2Int.up,Vector2Int.right,Vector2Int.down,Vector2Int.left};
        static readonly Dictionary<Vector2Int,int> cells=new Dictionary<Vector2Int,int>();
        static readonly List<Vector2Int>[] paths=new List<Vector2Int>[4];
        static readonly Color[] Hues=new[]{"FFE5BE","DCEAE1","FFD49C","D3E9EA","F3D8B9","BBE0DE","CBE2DC","F5DBAA"}.Select(ColorOf).ToArray();
        static Transform facility,volumes,waypoints,capture;
        static readonly string[] RoomNames={"Clock room","Freight bay","Sample room","Repair shop"};
        static readonly string[] WorkAreas={"Shift desk and lockers","Receiving and dispatch","Observation glass and benches","Service bench and spares"};
        static FacilityPlan plan;

        static Transform Group(string name,Transform parent=null)
        {
            var t=new GameObject(name).transform;t.SetParent(parent,false);return t;
        }
        static Vector3 V(Vector2Int cell,float y=0)=>new Vector3(4*cell.x,y,4*cell.y);
        static Quaternion Y(float yaw)=>Quaternion.Euler(0,yaw,0);
        static void Fill(Vector2Int a,Vector2Int b,int zone,List<Vector2Int> route=null)
        {
            var d=b-a;var step=new Vector2Int(System.Math.Sign(d.x),System.Math.Sign(d.y));
            if(d.x!=0 && d.y!=0)throw new ArgumentException("Use orthogonal route legs.");
            for(var c=a;;c+=step)
            {
                cells[c]=zone;if(route!=null && (route.Count==0 || route[route.Count-1]!=c))route.Add(c);
                if(c==b)break;
            }
        }
        static void Layout()
        {
            cells.Clear();plan=Plan;
            for(int z=0;z<plan.zones.Length;z++)
            {
                var zone=plan.zones[z];paths[z]=new List<Vector2Int>();
                foreach(var room in zone.rooms)
                    for(int x=-room.w;x<=room.w;x++)for(int y=-room.d;y<=room.d;y++)
                        cells[room.Cell+new Vector2Int(x,y)]=z;
                for(int n=1;n<zone.points.Length;n++)Fill(zone.points[n-1].Cell,zone.points[n].Cell,z,paths[z]);
            }
        }

        static GameObject Place(string model,Transform group,Vector3 pos,Quaternion rotation,Vector3? scale=null)
        {
            var g=(GameObject)PrefabUtility.InstantiatePrefab(Kit[model]);
            g.transform.SetParent(group,false);g.transform.SetPositionAndRotation(pos,rotation);
            if(scale.HasValue)g.transform.localScale=scale.Value;
            GameObjectUtility.SetStaticEditorFlags(g,StaticEditorFlags.BatchingStatic|StaticEditorFlags.ReflectionProbeStatic);
            return g;
        }

        [MenuItem("Blackout/Rebuild facility")]
        public static void Build()
        {
            if(!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            Directory.CreateDirectory(Evidence);Layout();Prepare();
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            Whitebox();
            facility=Group("Blackout Facility");
            volumes=Group("Environmental grading");
            var reference=Group("Level reference");
            waypoints=Group("Walkthrough route",reference);capture=Group("Photo positions",reference);
            Ambient();
            for(int i=0;i<plan.zones.Length;i++)BuildZone(i);

            Player();Profiles();
            EditorSceneManager.MarkSceneDirty(scene);
            if(!EditorSceneManager.SaveScene(scene,ScenePath))throw new IOException(ScenePath);
            EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(ScenePath,true)};
            AssetDatabase.SaveAssets();
            Debug.Log("BLACKOUT SAVED "+ScenePath+" | "+cells.Count+" shell modules | "+Kit.Count+" modeled prefabs");
        }

        static void Whitebox()
        {
            var root=Group("CA - ProBuilder circulation study");
            var material=Asset("Materials/Whitebox.asset",()=>new Material(Shader.Find("Universal Render Pipeline/Lit")));
            for(int i=0;i<plan.zones.Length;i++)
            {
                var group=Group((i+1).ToString("00")+" "+plan.zones[i].name,root);
                var points=plan.zones[i].points;
                for(int j=1;j<points.Length;j++)
                {
                    var a=V(points[j-1].Cell);var b=V(points[j].Cell);var d=b-a;
                    var block=ShapeGenerator.GenerateCube(PivotLocation.Center,new Vector3(Mathf.Abs(d.x)+4,.32f,Mathf.Abs(d.z)+4));
                    block.name="Route slab "+j;block.transform.SetParent(group,false);block.transform.position=(a+b)*.5f-Vector3.up*.16f;
                    block.GetComponent<Renderer>().sharedMaterial=material;
                }
            }
            PrefabUtility.SaveAsPrefabAsset(root.gameObject,Root+"Prefabs/CA_Circulation.prefab");
            Object.DestroyImmediate(root.gameObject);
        }

        static void Ambient()
        {
            RenderSettings.skybox=null;RenderSettings.ambientMode=AmbientMode.Flat;
            RenderSettings.ambientLight=ColorOf("A5B5B7")*.83f;
            RenderSettings.fog=true;RenderSettings.fogMode=FogMode.ExponentialSquared;
            RenderSettings.fogDensity=.046f;RenderSettings.fogColor=ColorOf("718381");
            RenderSettings.reflectionIntensity=.48f;
        }

        static void BuildZone(int z)
        {
            var zone=plan.zones[z];string label=(z+1).ToString("00")+" "+zone.name;
            var room=Group(RoomNames[z],facility);
            var shell=Group("Structure",room);var dressing=Group(WorkAreas[z],room);
            var practical=Group("Lighting and services",room);var roof=Group("Ceiling and overhead services",room);
            var effects=practical;var route=Group(label,waypoints);
            var points=new HashSet<Vector2Int>(paths[z]);float h=zone.height;
            foreach(var pair in cells.Where(k=>k.Value==z).OrderBy(k=>k.Key.y).ThenBy(k=>k.Key.x))
            {
                var c=pair.Key;var p=V(c);
                Place(z==3?"ServiceSlab":"Slab",shell,p,Quaternion.identity);
                Place("RoofCassette",roof,p+Vector3.up*h,Quaternion.identity);
                for(int i=0;i<4;i++)
                {
                    var side=Sides[i];var edge=p+V(side)*.5f;
                    if(cells.TryGetValue(c+side,out int adjacent))
                    {
                        float difference=h-plan.zones[adjacent].height;
                        if(difference>.01f)Place("LinerPanel",shell,edge+Vector3.up*(h-difference),Y(i*90),new Vector3(1,difference/4.8f,1));
                        continue;
                    }
                    Place("LinerPanel",shell,edge,Y(i*90),new Vector3(1,h/4.8f,1));
                }
                bool laneX=points.Contains(c+Vector2Int.right)||points.Contains(c+Vector2Int.left);
                if(points.Contains(c))
                {
                    var rot=Y(laneX?90:0);
                    Place(z==3?"TwinPipe":(z==2?"CableTray":"Duct"),roof,
                        p+rot*new Vector3(-1.18f,h-.45f,0),rot);
                }
            }
            var track=paths[z];
            for(int i=0;i<track.Count;i++)
            {
                var c=track[i];var dir=i+1<track.Count?track[i+1]-c:c-track[i-1];
                var rot=Quaternion.LookRotation(V(dir));
                if(i<track.Count-1) Walkway(shell,V(c,.036f),rot);
                if(i%3==1)Fixture(practical,V(c),h,Hues[z],rot,z==1?17:13);
                if(i%5==3 && !cells.ContainsKey(c+new Vector2Int(dir.y,-dir.x)) && !cells.ContainsKey(c+new Vector2Int(-dir.y,dir.x)))
                    Place("PortalFrame",shell,V(c),rot,new Vector3(1,h/4.45f,1));
            }
            for(int n=0;n<zone.points.Length;n++)
            {
                var c=zone.points[n].Cell;var t=Group(n.ToString("00"),route);t.position=V(c);
            }
            foreach(var a in zone.props)
            {
                var prop=Place(a.model,dressing,new Vector3(a.x,a.y,a.z),Y(a.model=="LiftDoors"?-90:a.yaw));
                prop.name=ObjectNames.NicifyVariableName(a.model);
            }
            foreach(var v in zone.views)
            {
                var cam=Group(label+" view",capture);
                cam.position=new Vector3(v.x,v.y+1.68f,v.z);cam.LookAt(new Vector3(v.tx,v.ty,v.tz));cam.name=label+" "+capture.childCount.ToString("00");
            }
            Inspections(z,effects,practical,dressing);
        }

        static void Fixture(Transform parent,Vector3 floor,float height,Color hue,Quaternion rot,float range)
        {
            Place("StripLuminaire",parent,floor+Vector3.up*(height-.22f),rot);
            var t=Group("Practical pool",parent);t.position=floor+Vector3.up*(height-.54f);
            var light=t.gameObject.AddComponent<Light>();light.type=LightType.Point;light.color=hue;
            light.range=range;light.intensity=height*height*.39f;light.shadows=LightShadows.None;
            light.lightmapBakeType=LightmapBakeType.Mixed;
        }
        static void Walkway(Transform parent,Vector3 position,Quaternion rotation)
        {
            var line=(GameObject)PrefabUtility.InstantiatePrefab(GetPaintPrefab("Safety"),parent);
            line.name="Pedestrian line";
            line.transform.SetPositionAndRotation(position+rotation*Vector3.right*.85f,rotation*Quaternion.Euler(90,0,0));
            line.transform.localScale=new Vector3(.11f,3.84f,1);
        }

        internal static GameObject GetPaintPrefab(string finish)
        {
            var file=finish=="Safety"?"WalkwayStripe":"ChevronStroke";
            var path=Root+"Prefabs/"+file+".prefab";
            var existing=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if(existing)return existing;
            var quad=GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name=file;
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.GetComponent<Renderer>().sharedMaterial=Load<Material>("Materials/"+finish+".mat");
            quad.transform.rotation=Quaternion.Euler(90,0,0);
            quad.transform.localScale=finish=="Safety"?new Vector3(.11f,3.84f,1):new Vector3(.09f,.46f,1);
            var prefab=PrefabUtility.SaveAsPrefabAsset(quad,path);
            Object.DestroyImmediate(quad);
            return prefab;
        }

        static void Inspections(int z,Transform effect,Transform practical,Transform dressing)
        {
            var room=plan.zones[z].rooms[0];var p=new Vector3(room.x,0,room.z);
            var probe=Group("Service light probes",practical);probe.position=p;
            probe.gameObject.AddComponent<LightProbeGroup>().probePositions=new[]{new Vector3(-2,1,-2),new Vector3(2,1,-2),new Vector3(0,1,2),new Vector3(0,3.6f,0)};
            if(z==1)Atmosphere.Particles(effect,"Dust",new Vector3(-1.8f,3.2f,27));
            if(z==2)Atmosphere.Particles(effect,"Specimen floor mist",new Vector3(23.7f,.18f,26.5f));
            if(z==3)Atmosphere.Particles(effect,"Workbench dust",new Vector3(23.8f,1.8f,.1f));
            if(z==0)Atmosphere.VentFlecks(effect);
            if(z==1)Atmosphere.ShutterDrips(effect);
            if(z==3)Atmosphere.Particles(effect,"Sparks",new Vector3(24.05f,1.09f,-.76f));
            var focus=new[]{new Vector3(0,3.6f,-.8f),new Vector3(0,4.8f,27),new Vector3(25,3.3f,27),new Vector3(24,2.7f,.1f)}[z];
            focus.y=plan.zones[z].height-.22f;
            var tint=new[]{"FFE0A5","FFD49F","B3E4DA","FFE1AF"}[z];
            var fixture=Place("StripLuminaire",practical,focus,Quaternion.identity);
            Atmosphere.Accent(practical,fixture.transform.position+Vector3.down*.25f,ColorOf(tint),7,3);
            AddPractical(z,practical);
            var sideBay=p+new[]{new Vector3(-3,0,1),new Vector3(-4,0,-2),new Vector3(3,0,-3),new Vector3(3,0,2)}[z];
            Fixture(practical,sideBay,plan.zones[z].height,ColorOf(new[]{"FFE1BD","FFD698","D4EBF4","E8E5CD"}[z]),Y(90),7);
            if(z==2)Atmosphere.Bubbles(effect,new Vector3(24.35f,.63f,27.62f));
        }
        static void AddPractical(int zone,Transform parent)
        {
            var names=new[]{"Clock face wash","Shutter warning beacon","Specimen underlight","Inspection lamp beam"};
            var origins=new[]{new Vector3(0,4.15f,-.8f),new Vector3(2.2f,2.65f,29.36f),new Vector3(24,.56f,27.2f),new Vector3(23.3f,1.29f,-.64f)};
            var targets=new[]{new Vector3(0,2.65f,-1.84f),Vector3.zero,new Vector3(24,2.25f,27.6f),new Vector3(24.05f,1.055f,-.76f)};
            if(zone==1)Place("Beacon",parent,new Vector3(2.2f,2.46f,29.6f),Quaternion.identity);
            var t=Group(names[zone],parent);t.position=origins[zone];
            var lamp=t.gameObject.AddComponent<Light>();
            lamp.color=ColorOf(new[]{"FFE1A3","FF993F","8CDDD7","FFF1CE"}[zone]);
            lamp.intensity=new[]{3.2f,2.1f,1.65f,2.2f}[zone];
            lamp.range=new[]{4f,4.5f,3.3f,3.5f}[zone];
            lamp.shadows=LightShadows.None;
            var shaft=t.gameObject.AddComponent<VolumetricAdditionalLight>();
            shaft.Scattering=new[]{3.5f,1.4f,3.2f,2.6f}[zone];
            shaft.Radius=.28f;
            if(zone==1){lamp.type=LightType.Point;return;}
            t.LookAt(targets[zone]);lamp.type=LightType.Spot;
            lamp.spotAngle=new[]{62f,0,76f,54f}[zone];lamp.innerSpotAngle=lamp.spotAngle*.55f;
        }
        static void Player()
        {
            var player=Group("Player");player.position=new Vector3(0,.08f,4);
            var cc=player.gameObject.AddComponent<CharacterController>();cc.height=1.8f;cc.radius=.31f;
            cc.center=Vector3.up*.9f;cc.stepOffset=.32f;cc.slopeLimit=48;cc.skinWidth=.035f;
            var eye=Group("First-person camera",player);eye.localPosition=Vector3.up*1.68f;eye.tag="MainCamera";
            var cam=eye.gameObject.AddComponent<Camera>();cam.nearClipPlane=.05f;cam.farClipPlane=120;cam.fieldOfView=69;
            cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=ColorOf("424E4F");cam.allowHDR=true;
            var urp=cam.GetUniversalAdditionalCameraData();urp.renderPostProcessing=true;urp.volumeLayerMask=1;
            eye.gameObject.AddComponent<AudioListener>();var walker=player.gameObject.AddComponent<FacilityWalker>();walker.eyes=eye;
            var footsteps=player.gameObject.AddComponent<AudioSource>();
            footsteps.playOnAwake=false;
            walker.bootSteps=new AudioClip[4];
            for(int i=0;i<walker.bootSteps.Length;i++)walker.bootSteps[i]=Load<AudioClip>("Audio/Boot"+i+".wav");

        }
        static void Profiles()
        {
            var g=Group("Facility grade",volumes).gameObject.AddComponent<Volume>();g.isGlobal=true;
            g.sharedProfile=Profile("Service loop grade",p=>{
                var tone=p.Add<Tonemapping>();tone.mode.Override(TonemappingMode.ACES);
                var bloom=p.Add<Bloom>();bloom.intensity.Override(.24f);bloom.threshold.Override(1.18f);
                var color=p.Add<ColorAdjustments>();color.contrast.Override(5);color.saturation.Override(-8);
                var grain=p.Add<FilmGrain>();grain.intensity.Override(.065f);grain.response.Override(.85f);
                var vignette=p.Add<Vignette>();vignette.intensity.Override(.13f);vignette.smoothness.Override(.52f);
            });
            var grade=g.sharedProfile;
            if(!grade.TryGet<VolumetricFogVolumeComponent>(out var fog))
            {
                fog=grade.Add<VolumetricFogVolumeComponent>();
                fog.hideFlags=HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(fog,grade);
            }
            fog.enabled.Override(true);
            fog.enableAdditionalLightsContribution.Override(true);
            fog.distance.Override(28f);
            fog.density.Override(.32f);
            fog.attenuationDistance.Override(36f);
            fog.maximumHeight.Override(7f);
            fog.maxSteps.Override(48);
            fog.blurIterations.Override(2);
            EditorUtility.SetDirty(fog);
            if(!grade.TryGet<SplitToning>(out var split))
            {
                split=grade.Add<SplitToning>();split.hideFlags=HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(split,grade);
            }
            split.shadows.Override(ColorOf("798285"));split.highlights.Override(ColorOf("898279"));split.balance.Override(-8);
            if(grade.TryGet<Bloom>(out var bloomEffect)){bloomEffect.intensity.Override(.39f);bloomEffect.threshold.Override(1.16f);bloomEffect.scatter.Override(.56f);EditorUtility.SetDirty(bloomEffect);}
            if(grade.TryGet<FilmGrain>(out var grainEffect)){grainEffect.intensity.Override(.048f);EditorUtility.SetDirty(grainEffect);}
            EditorUtility.SetDirty(split);EditorUtility.SetDirty(grade);
            Local("Freight tungsten",new Vector3(0,3,24),new Vector3(9,6,9),ColorOf("FFF3E4"));
            Local("Sample daylight",new Vector3(24,2.5f,24),new Vector3(9,5,9),ColorOf("E9F9F6"));
        }
        static void Local(string label,Vector3 position,Vector3 size,Color tint)
        {
            var t=Group(label,volumes);t.position=position;
            var collider=t.gameObject.AddComponent<BoxCollider>();collider.isTrigger=true;collider.size=size;
            var v=t.gameObject.AddComponent<Volume>();v.isGlobal=false;v.blendDistance=4;v.priority=5;
            v.sharedProfile=Profile(label,p=>p.Add<ColorAdjustments>().colorFilter.Override(tint));
        }
    }
}






