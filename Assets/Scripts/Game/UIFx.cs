using UnityEngine;

namespace XingXian.Game
{
    // ============ 程序化 UI 动画组件：浮动 / 呼吸脉动 / 淡入 / 爆发闪光 ============

    public class FloatAnim : MonoBehaviour
    {
        public float Amp = 3f;
        public float Speed = 2.5f;
        public float SwayDeg = 0f; // >0 时附带轻微左右摇摆（骨骼式待机摆动）
        Vector3 basePos;
        float phase;

        void Start()
        {
            phase = Random.value * 6.2831f;
            basePos = transform.localPosition;
        }

        void Update()
        {
            transform.localPosition = basePos + new Vector3(0, Mathf.Sin(Time.time * Speed + phase) * Amp, 0);
            if (SwayDeg > 0f)
                transform.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(Time.time * Speed * 0.72f + phase) * SwayDeg);
        }
    }

    public class PulseScale : MonoBehaviour
    {
        public float Amp = 0.05f;
        public float Speed = 2.2f;
        Vector3 baseScale;
        float phase;

        void Start()
        {
            phase = Random.value * 6.2831f;
            baseScale = transform.localScale;
        }

        void Update()
        {
            transform.localScale = baseScale * (1 + Mathf.Sin(Time.time * Speed + phase) * Amp);
        }
    }

    public class FadeIn : MonoBehaviour
    {
        CanvasGroup group;

        void Awake()
        {
            group = gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0;
            group.blocksRaycasts = false;
        }

        void Update()
        {
            group.alpha = Mathf.Min(1, group.alpha + Time.deltaTime * 5.0f);
            if (group.alpha >= 1) { group.blocksRaycasts = true; Destroy(this); }
        }
    }

    public class FlashOut : MonoBehaviour
    {
        public float Speed = 2.5f;
        CanvasGroup group;

        void Awake()
        {
            group = gameObject.AddComponent<CanvasGroup>();
            group.alpha = 1;
            group.interactable = false;
            group.blocksRaycasts = false;
        }

        void Update()
        {
            group.alpha -= Time.deltaTime * Speed;
            if (group.alpha <= 0) Destroy(gameObject);
        }
    }
}
