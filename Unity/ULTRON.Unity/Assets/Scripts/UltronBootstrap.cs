using System;
using Ultron.Application.Orchestration;
using Ultron.Domain.Tasks;
using UnityEngine;

namespace Ultron.Unity
{
    /// <summary>
    /// Unity migration shell with compile-time and runtime checks against the portable
    /// Domain and Application assemblies. Runtime service composition remains a separate step.
    /// </summary>
    public sealed class UltronBootstrap : MonoBehaviour
    {
        private WorkItem _contractProbe;

        private void Awake()
        {
            _contractProbe = new WorkItem(
                Guid.NewGuid(),
                "Portable contract probe",
                "Confirms the Unity player loaded Ultron.Domain.",
                "unity-bootstrap",
                DateTimeOffset.UtcNow);

            // Keep an explicit reference so a missing Application plugin fails visibly
            // during compilation instead of silently shipping a disconnected shell.
            _ = typeof(TaskOrchestrationService);
        }

        private void OnGUI()
        {
            const int width = 600;
            const int height = 260;
            var rect = new Rect((Screen.width - width) / 2f, (Screen.height - height) / 2f, width, height);
            GUI.Box(rect, "ULTRON — Unity 6.7 portable integration");
            GUILayout.BeginArea(new Rect(rect.x + 24, rect.y + 42, rect.width - 48, rect.height - 60));
            GUILayout.Label("Unity Windows player smoke test");
            GUILayout.Label("Domain assembly: LOADED — task contract " + _contractProbe.Status);
            GUILayout.Label("Application assembly: LOADED — " + typeof(TaskOrchestrationService).Name);
            GUILayout.Label("Runtime composition: NOT YET WIRED");
            GUILayout.Space(12);
            GUILayout.Label("Runtime: " + Application.unityVersion);
            GUILayout.Label("Platform: " + Application.platform);
            GUILayout.EndArea();
        }
    }
}