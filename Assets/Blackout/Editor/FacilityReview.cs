using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
namespace Blackout.Editor {
public static class FacilityReview {
    [MenuItem("Blackout/Capture facility views")]
    public static void Capture() {
        if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
        EditorSceneManager.OpenScene(FacilityBuilder.ScenePath);
        var cam=Camera.main;var path=FacilityBuilder.Evidence;Directory.CreateDirectory(path);
        var target=new RenderTexture(960,540,24);var previous=RenderTexture.active;
        try {
            foreach(Transform v in GameObject.Find("Level reference/Photo positions").transform) {
                cam.transform.SetPositionAndRotation(v.position,v.rotation);Save(cam,target,path+"/"+v.name+".png");
            }
            foreach(Transform room in GameObject.Find("Blackout Facility").transform)
                room.Find("Ceiling and overhead services").gameObject.SetActive(false);
            cam.transform.SetPositionAndRotation(new Vector3(12,60,14),Quaternion.Euler(90,0,0));
            cam.orthographic=true;cam.orthographicSize=20;cam.farClipPlane=220;RenderSettings.fog=false;
            Save(cam,target,path+"/Facility overhead.png");
        } finally { RenderTexture.active=previous;Object.DestroyImmediate(target);EditorSceneManager.OpenScene(FacilityBuilder.ScenePath); }
    }
    static void Save(Camera cam,RenderTexture target,string path) {
        var request=new UniversalRenderPipeline.SingleCameraRequest{destination=target};
        RenderPipeline.SubmitRenderRequest(cam,request);RenderTexture.active=target;
        var image=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
        image.ReadPixels(new Rect(0,0,target.width,target.height),0,0);image.Apply();File.WriteAllBytes(path,image.EncodeToPNG());Object.DestroyImmediate(image);
    }
}}
