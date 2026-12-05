using UnityEngine;

namespace HomeAlone.Core
{
    /// <summary>
    /// Picks the lightweight "Mobile" quality level (index 0) in the browser, and trims a few
    /// expensive extras there so the WebGL build stays playable.
    /// </summary>
    public static class PlatformTuning
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            Application.targetFrameRate = 60;
            if (Application.platform == RuntimePlatform.WebGLPlayer)
            {
                QualitySettings.SetQualityLevel(0, true);
                QualitySettings.anisotropicFiltering = AnisotropicFiltering.Enable;
                QualitySettings.globalTextureMipmapLimit = 1; // halve texture memory
                QualitySettings.shadowDistance = 18f;
            }
        }
    }
}
