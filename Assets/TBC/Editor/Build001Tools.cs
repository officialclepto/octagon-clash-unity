using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TBC.Preview.Editor
{
    public static class Build001Tools
    {
        const string ScenePath="Assets/Scenes/Build001.unity";
        [MenuItem("TBC Tools/Open Build 001",priority=1)]
        public static void Open(){
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            if(EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())EditorSceneManager.OpenScene(ScenePath);
        }
        [MenuItem("TBC Tools/Validate Build 001",priority=2)]
        public static void Validate(){
            if(AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath)==null)throw new System.Exception("Missing Build 001 scene.");
            if(Resources.Load<Material>("PreviewSurface")==null)throw new System.Exception("Missing preview material.");
            Debug.Log("Build 001 scene and material are present. Open the scene and press Play to test runtime.");
        }
        [MenuItem("TBC Tools/Build Android test APK",priority=20)]
        public static void Android(){Build(BuildTarget.Android,"Builds/Build001/Build001.apk");}
        [MenuItem("TBC Tools/Export iOS Xcode project",priority=21)]
        public static void IOS(){Build(BuildTarget.iOS,"Builds/Build001/iOS");}
        static void Build(BuildTarget target,string output){
            Validate();
            if(!BuildPipeline.IsBuildTargetSupported(BuildPipeline.GetBuildTargetGroup(target),target))throw new System.Exception("Install the "+target+" build module in Unity Hub.");
            if(EditorUserBuildSettings.activeBuildTarget!=target){
                if(Application.isBatchMode)throw new System.Exception("Run Unity with -buildTarget "+target+" before using executeMethod.");
                EditorUtility.DisplayDialog("Switch build target","In Build Profiles switch to "+target+", then run this menu again.","OK");return;
            }
            // Keep preview identity separate without committing the entire PlayerSettings template.
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.FromBuildTargetGroup(BuildPipeline.GetBuildTargetGroup(target)), "com.christopherhoffmanfilms.octagonclash.unitypreview");
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            if(target==BuildTarget.Android)EditorUserBuildSettings.buildAppBundle=false;
            var opts=new BuildPlayerOptions{scenes=new[]{ScenePath},target=target,locationPathName=output,options=BuildOptions.Development};
            var report=BuildPipeline.BuildPlayer(opts);
            if(report.summary.result!=BuildResult.Succeeded)throw new System.Exception("Build failed: "+report.summary.result);
            Debug.Log("Build succeeded: "+Path.GetFullPath(output)+" ("+report.summary.totalSize+" bytes)");
        }
        [MenuItem("TBC Tools/Assets/Save selected prefab as Clepto")]
        static void SaveClepto()=>SaveSlot("Characters/Clepto");
        [MenuItem("TBC Tools/Assets/Save selected prefab as TP")]
        static void SaveTP()=>SaveSlot("Characters/TP");
        [MenuItem("TBC Tools/Assets/Save selected prefab as Coupe")]
        static void SaveCoupe()=>SaveSlot("Vehicles/Coupe");
        [MenuItem("TBC Tools/Assets/Save selected prefab as Civilian 1")]
        static void SaveCivilian()=>SaveSlot("Characters/Civilian1");
        static void SaveSlot(string slot){
            var selected=Selection.activeGameObject;
            if(selected==null){EditorUtility.DisplayDialog("Select imported model","Select a calibrated model or prefab in the Hierarchy (root at feet, facing +Z).","OK");return;}
            string path="Assets/TBC/Resources/"+slot+".prefab";
            if(File.Exists(path)&&!EditorUtility.DisplayDialog("Replace preview asset?",path,"Replace","Cancel"))return;
            Directory.CreateDirectory(Path.GetDirectoryName(path));AssetDatabase.Refresh();
            var temp=Object.Instantiate(selected);temp.name=Path.GetFileNameWithoutExtension(path);temp.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            try{PrefabUtility.SaveAsPrefabAsset(temp,path);}finally{Object.DestroyImmediate(temp);}
            AssetDatabase.SaveAssets();Debug.Log("Saved preview asset to "+path+". Configure imported Animator parameters before gameplay.");
        }
    }
}
