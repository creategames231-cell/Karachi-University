// Keeps the game smooth on laptop graphics: lowers the render resolution a little when the frame rate
// drops below the target and raises it again when there is headroom.
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace KU
{
    public class KUQuality : MonoBehaviour
    {
        public float targetFps = 40f;
        public float minScale = 0.55f, maxScale = 1f;
        public float Scale { get; private set; } = 1f;
        public float Fps { get; private set; } = 60f;
        float timer;

        void Start()
        {
            Application.targetFrameRate = 60;
            // Big screens start lower: about 1080 rendered lines is plenty for this art style.
            Scale = Mathf.Clamp(1080f / Mathf.Max(720, Screen.height), minScale, maxScale);
            Apply();
        }

        void Update()
        {
            Fps = Mathf.Lerp(Fps, 1f / Mathf.Max(0.001f, Time.unscaledDeltaTime), 0.05f);
            timer += Time.unscaledDeltaTime;
            if (timer < 1.5f) return;
            timer = 0;
            if (Fps < targetFps - 4f && Scale > minScale) { Scale = Mathf.Max(minScale, Scale - 0.08f); Apply(); }
            else if (Fps > targetFps + 15f && Scale < maxScale) { Scale = Mathf.Min(maxScale, Scale + 0.05f); Apply(); }
        }

        void Apply()
        {
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp) urp.renderScale = Scale;
        }

        void OnDestroy()
        {
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp) urp.renderScale = 1f;
        }
    }
}
