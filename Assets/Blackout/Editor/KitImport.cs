using UnityEditor;
using UnityEngine;
namespace Blackout.Editor
{
    sealed class KitImport : AssetPostprocessor
    {
        void OnPreprocessModel()
        {
            if(!assetPath.StartsWith("Assets/Blackout/Models/"))return;
            var m=(ModelImporter)assetImporter;
            m.globalScale=1;m.importAnimation=false;m.importCameras=false;m.importLights=false;
            m.importNormals=ModelImporterNormals.Calculate;m.normalSmoothingAngle=38;
            m.materialImportMode=ModelImporterMaterialImportMode.ImportStandard;
            m.materialLocation=ModelImporterMaterialLocation.InPrefab;
            m.generateSecondaryUV=true;
        }
        void OnPreprocessTexture()
        {
            if(!assetPath.StartsWith("Assets/Blackout/Textures/"))return;
            var t=(TextureImporter)assetImporter;t.maxTextureSize=1024;t.anisoLevel=4;
            if(assetPath.Contains("_Normal"))t.textureType=TextureImporterType.NormalMap;
            if(assetPath.Contains("WetMask"))t.sRGBTexture=false;
            if(assetPath.Contains("/Plate"))t.wrapMode=TextureWrapMode.Clamp;
        }
    }
}
