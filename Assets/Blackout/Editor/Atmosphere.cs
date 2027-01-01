using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static Blackout.Editor.FacilityAssets;
namespace Blackout.Editor
{
    internal static class Atmosphere
    {
        internal static void Accent(Transform parent,Vector3 pos,Color c,float range,float strength)
        {
            var g=new GameObject("Equipment work light");g.transform.SetParent(parent,false);g.transform.position=pos;
            var l=g.AddComponent<Light>();l.color=c;l.range=range;l.intensity=strength;
            ConfigureWorkLight(l);
        }
        internal static void ConfigureWorkLight(Light light)
        {
            light.type=LightType.Spot;
            light.transform.rotation=Quaternion.Euler(90,0,0);
            light.spotAngle=120;light.innerSpotAngle=85;
            light.shadows=LightShadows.Soft;light.shadowStrength=.55f;
            var settings=new SerializedObject(light.GetUniversalAdditionalLightData());
            settings.FindProperty("m_AdditionalLightsShadowResolutionTier").intValue=UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierLow;
            settings.ApplyModifiedPropertiesWithoutUndo();
        }
        internal static void Bubbles(Transform parent,Vector3 pos)
        {
            var g=new GameObject("Specimen aerator");g.transform.SetParent(parent,false);g.transform.position=pos;
            var ps=g.AddComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=ps.main;main.startSize=new ParticleSystem.MinMaxCurve(.018f,.045f);main.startLifetime=3.4f;
            main.startSpeed=0;main.maxParticles=16;main.prewarm=true;
            var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Box;shape.scale=new Vector3(.12f,.02f,.08f);
            var emission=ps.emission;emission.rateOverTime=2.6f;
            var drift=ps.velocityOverLifetime;drift.enabled=true;drift.y=.45f;
            var r=ps.GetComponent<ParticleSystemRenderer>();r.renderMode=ParticleSystemRenderMode.Mesh;
            r.mesh=Resources.GetBuiltinResource<Mesh>("Sphere.fbx");r.sharedMaterial=Finishes["Glass"];
        }
        internal static void VentFlecks(Transform parent)
        {
            var ps = LocalEmitter(parent, "Loose paper from vent", new Vector3(-1.18f, 4f, 9f));
            var main = ps.main;
            main.startLifetime = 4f;
            main.startSize3D = true;
            main.startSizeX = .035f;
            main.startSizeY = .016f;
            main.startSizeZ = .004f;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI);
            var emission = ps.emission;
            emission.rateOverTime = .8f;
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.x = .32f;
            velocity.y = -.56f;
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = .20f;
            noise.frequency = .7f;
            var spin = ps.rotationOverLifetime;
            spin.enabled = true;
            spin.z = 1.8f;
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            renderer.sharedMaterial = Asset("VFX/Paper flecks.mat", () =>
                new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(.74f, .69f, .54f) });
        }

        internal static void ShutterDrips(Transform parent)
        {
            var ps = LocalEmitter(parent, "Shutter seam drips", new Vector3(-.85f, 3.56f, 29.48f));
            var main = ps.main;
            main.startLifetime = .82f;
            main.startSize = .035f;
            main.gravityModifier = 1f;
            main.startColor = new Color(.70f, .85f, 1f, .85f);
            var emission = ps.emission;
            emission.rateOverTime = 2f;
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = Load<Material>("VFX/Atmospheric sprite.mat");
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = .015f;
            renderer.lengthScale = 1.6f;
        }

        static ParticleSystem LocalEmitter(Transform parent, string name, Vector3 position)
        {
            var source = new GameObject(name);
            source.transform.SetParent(parent, false);
            source.transform.position = position;
            var ps = source.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.startSpeed = 0f;
            main.maxParticles = 8;
            main.prewarm = true;
            var shape = ps.shape;
            shape.enabled = false;
            return ps;
        }
        internal static void Particles(Transform parent,string kind,Vector3 pos)
        {
            var g=new GameObject(kind);g.transform.SetParent(parent,false);g.transform.position=pos;
            var ps=g.AddComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            bool spark=kind=="Sparks",steam=kind=="Steam";
            var main=ps.main;main.loop=true;main.playOnAwake=true;main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.startLifetime=spark?.48f:steam?2.5f:5;main.startSpeed=spark?2.8f:steam?.55f:.09f;
            main.startSize=spark?.026f:steam?.38f:.019f;main.maxParticles=steam?42:70;
            main.gravityModifier=spark?.65f:0;main.startColor=spark?new Color(1,.64f,.22f,.95f):new Color(.83f,.86f,.79f,steam?.18f:.46f);
            var emission=ps.emission;emission.rateOverTime=spark?0:steam?9:5;
            if(spark)emission.SetBursts(new[]{new ParticleSystem.Burst(.65f,4,7,1,2)});
            main.duration=spark?6.8f:6;
            var shape=ps.shape;shape.shapeType=steam || spark?ParticleSystemShapeType.Cone:ParticleSystemShapeType.Box;
            shape.angle=spark?32:14;shape.radius=steam?.11f:.05f;shape.rotation=new Vector3(-85,0,0);
            if(!spark && !steam)
            {
                shape.scale=new Vector3(3,.7f,2.5f);
                main.prewarm=true;main.startSize=new ParticleSystem.MinMaxCurve(.013f,.034f);
                var noise=ps.noise;noise.enabled=true;noise.strength=.10f;noise.frequency=.32f;noise.octaveCount=1;
            }
            if(kind=="Specimen floor mist")
            {
                shape.scale=new Vector3(1.5f,.08f,.45f);
                main.startSize=new ParticleSystem.MinMaxCurve(.45f,.85f);
                main.startColor=new Color(.62f,.81f,.80f,.17f);
                main.maxParticles=20;
                emission.rateOverTime=3f;
                var drift=ps.velocityOverLifetime;drift.enabled=true;drift.x=.18f;
            }
            var life=ps.sizeOverLifetime;life.enabled=true;life.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,.4f,1,steam?2.6f:.65f));
            var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(1,.2f),new GradientAlphaKey(0,1)});
            var color=ps.colorOverLifetime;color.enabled=true;color.color=gradient;
            var mat=Asset("VFX/Atmospheric sprite.mat",()=>{
                var m=new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                m.SetFloat("_Surface",1);m.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);m.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite",0);m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");m.renderQueue=3000;
                m.SetTexture("_BaseMap",Load<Texture2D>("Textures/Vapour.png"));return m;
            });
            var r=ps.GetComponent<ParticleSystemRenderer>();r.sharedMaterial=mat;r.renderMode=spark?ParticleSystemRenderMode.Stretch:ParticleSystemRenderMode.Billboard;
            if(spark){r.velocityScale=.08f;r.lengthScale=1.4f;}
        }
    }
}

