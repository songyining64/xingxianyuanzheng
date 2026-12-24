using UnityEngine;

namespace XingXian.Game
{
    // ============ 入口：无场景依赖，一切代码生成 ============
    public class Bootstrap : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            if (FindObjectOfType<GameController>() != null) return;

            // 清理场景默认相机（UI 与战斗相机全部由代码创建）
            foreach (var cam in FindObjectsOfType<Camera>()) Destroy(cam.gameObject);
            foreach (var light in FindObjectsOfType<Light>()) Destroy(light.gameObject);

            // 事件系统（按钮点击必需）
            if (FindObjectOfType<UnityEngine.EventSystems.EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<UnityEngine.EventSystems.EventSystem>();
                es.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
            }

            var main = new GameObject("Main");
            Object.DontDestroyOnLoad(main);
            main.AddComponent<GameController>();

            var ui = new GameObject("UI");
            Object.DontDestroyOnLoad(ui);
            ui.AddComponent<UIController>();
        }
    }
}
