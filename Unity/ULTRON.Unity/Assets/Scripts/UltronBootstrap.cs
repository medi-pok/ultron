using UnityEngine;

namespace Ultron.Unity
{
    /// <summary>Minimal migration shell. UI state is intentionally honest until Core services are wired.</summary>
    public sealed class UltronBootstrap : MonoBehaviour
    {
        private void OnGUI()
        {
            const int width = 560;
            const int height = 220;
            var rect = new Rect((Screen.width - width) / 2f, (Screen.height - height) / 2f, width, height);
            GUI.Box(rect, "ULTRON — Unity 6.7 migration shell");
            GUILayout.BeginArea(new Rect(rect.x + 24, rect.y + 42, rect.width - 48, rect.height - 60));
            GUILayout.Label("Unity Windows player smoke test");
            GUILayout.Label("Portable Domain + Application foundation: integration in progress.");
            GUILayout.Label("No agent task is running in this shell.");
            GUILayout.Space(12);
            GUILayout.Label("Runtime: " + Application.unityVersion);
            GUILayout.Label("Platform: " + Application.platform);
            GUILayout.EndArea();
        }
    }
}