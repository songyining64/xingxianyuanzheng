using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace XingXian.EditorTools
{
    public static class BuildGame
    {
        public static void Build()
        {
            // 打包时按本机屏幕计算窗口尺寸（9:16，逻辑像素，留足标题栏/程序坞余量）
            var res = Screen.currentResolution;
            // Retina 2x：物理分辨率转逻辑
            float scale = res.height > 2000 ? 2f : 1f;
            int logicalH = Mathf.RoundToInt(res.height / scale);
            int logicalW = Mathf.RoundToInt(res.width / scale);
            int h = Mathf.Min(860, logicalH - 140);
            if (h < 600) h = 600;
            int w = h * 9 / 16;
            PlayerSettings.defaultScreenWidth = w;
            PlayerSettings.defaultScreenHeight = h;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultIsNativeResolution = false; // 关键：否则 macOS 强制原生分辨率
            PlayerSettings.runInBackground = true;
            PlayerSettings.resizableWindow = true;
            Debug.Log($"[BUILD] 屏幕={res.width}x{res.height} 逻辑={logicalW}x{logicalH} 窗口={w}x{h}");

            var opts = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/Main.unity" },
                locationPathName = "/Users/mac/Desktop/星弦远征.app",
                target = BuildTarget.StandaloneOSX,
                options = BuildOptions.None, // 正式包：去掉 Development Build 水印与调试开销
            };
            var report = BuildPipeline.BuildPlayer(opts);
            Debug.Log($"[BUILD] result={report.summary.result} errors={report.summary.totalErrors}");
            EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
        }
    }
}
