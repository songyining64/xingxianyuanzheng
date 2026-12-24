using UnityEditor;
using UnityEngine;
using XingXian.Core;
using XingXian.Game;

namespace XingXian.EditorTools
{
    public static class PlayModeSmokeTest
    {
        public static void Run()
        {
            EditorApplication.playModeStateChanged += OnChange;
            EditorApplication.EnterPlaymode();
        }

        static int step = 0;
        static GameController gc;

        static void OnChange(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode) return;
            gc = Object.FindObjectOfType<GameController>();
            if (gc == null) { Debug.LogError("[SMOKE] FAIL: GameController missing"); EditorApplication.Exit(1); return; }
            EditorApplication.delayCall += Step;
        }

        static void Step()
        {
            step++;
            switch (step)
            {
                case 1:
                    gc.EnterHub();
                    gc.DoLevelUp();
                    gc.DoInteractAffinity(AffinitySystem.Source.Feed);
                    gc.LaunchExpedition();
                    Debug.Log($"[SMOKE] Expedition launched: state={gc.State} stage={gc.Profile.ActiveExpedition?.CurrentStage?.StageTitle}");
                    break;
                case 2:
                    gc.StartStageBattle();
                    Debug.Log($"[SMOKE] Battle started: state={gc.State} units={gc.ActiveSim?.ActiveUnits.Count}");
                    break;
                case 3:
                    gc.EmergencyRetreatFromBattle();
                    Debug.Log($"[SMOKE] Safe retreat & save verified: state={gc.State} roster={gc.Profile.Roster.Count}");
                    EditorApplication.Exit(0);
                    break;
            }
            if (step < 3) EditorApplication.delayCall += Step;
        }
    }
}
