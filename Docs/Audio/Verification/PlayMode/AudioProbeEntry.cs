using UnityEditor;
using UnityEngine;

internal static class AudioProbeEntry
{
    private const string ProbeKey = "IsolatedUnityAudioProbe";
    public static void Run()
    {
        SessionState.SetBool(ProbeKey, true);
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    private static void Register()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(ProbeKey, false)) return;
            SessionState.EraseBool(ProbeKey);
            new GameObject("Audio probe").AddComponent<AudioProbe>();
        };
    }
}
