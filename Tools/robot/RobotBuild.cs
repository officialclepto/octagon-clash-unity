// TEST COPY ONLY, never part of the game: builds the Windows program the robot plays.
using System;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class RobotBuild
{
    public static void Build()
    {
        var pc = NamedBuildTarget.Standalone;
        PlayerSettings.productName = "Octagon Clash CI2"; // its own settings, not the owner's
        PlayerSettings.bundleVersion = "0.7.0";
        PlayerSettings.SetScriptingBackend(pc, ScriptingImplementation.Mono2x);
        PlayerSettings.SetManagedStrippingLevel(pc, ManagedStrippingLevel.Low);
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
        bool twelve = Environment.GetEnvironmentVariable("ROBOT_API") == "d3d12"; // robot.py --api d3d12; one is enough for the robot
        PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { twelve ? UnityEngine.Rendering.GraphicsDeviceType.Direct3D12 : UnityEngine.Rendering.GraphicsDeviceType.Direct3D11 });
        PlayerSettings.runInBackground = true;
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 1734; PlayerSettings.defaultScreenHeight = 800;
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/OctagonNative.unity" }, target = BuildTarget.StandaloneWindows64,
            locationPathName = "Builds/Robot/OctagonRobot.exe",
            options = Environment.GetEnvironmentVariable("ROBOT_WHY") == "1" ? BuildOptions.Development : BuildOptions.None // robot.py --why
        });
        Debug.Log("Robot build: " + report.summary.result + ", errors " + report.summary.totalErrors + ", " + report.summary.totalTime);
        if (report.summary.result != BuildResult.Succeeded) throw new Exception("Robot build failed");
    }
}
