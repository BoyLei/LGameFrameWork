using System;
using System.Collections;
using LGame.Game.Audio;
using UnityEngine;

public sealed class AudioProbe : MonoBehaviour
{
    private static void Check(bool condition, string name)
    {
        if (!condition) throw new Exception(name);
        Debug.Log("AUDIO_PROBE PASS " + name);
    }

    private IEnumerator Start()
    {
        var checks = Run();
        while (true)
        {
            object current;
            try
            {
                if (!checks.MoveNext()) break;
                current = checks.Current;
            }
            catch (Exception ex)
            {
                Debug.LogError("AUDIO_PROBE FAIL " + ex);
                UnityEditor.EditorApplication.Exit(1);
                yield break;
            }
            yield return current;
        }
        Debug.Log("AUDIO_PROBE COMPLETE");
        UnityEditor.EditorApplication.Exit(0);
    }

    private IEnumerator Run()
    {
        gameObject.AddComponent<AudioListener>();
        int rate = AudioSettings.outputSampleRate;
        Check(rate > 0, "audio device configured");
        var clip = AudioClip.Create("Audio probe sine", rate / 2, 1, rate, false);
        var samples = new float[rate / 2];
        for (int i = 0; i < samples.Length; i++) samples[i] = 0.02f * Mathf.Sin(i * (2f * Mathf.PI * 440f / rate));
        Check(clip.SetData(samples, 0), "clip has samples");
        var player = new AudioPlayer(new UnityAudioBackend(transform, cue => cue == "test" ? clip : null));
        Check(player.Play(new AudioRequest("missing"), out _) == AudioPlayStatus.UnknownCue, "unknown cue");
        Check(player.Play(new AudioRequest("test", "actor:1"), out _) == AudioPlayStatus.Unsupported, "3D unsupported explicitly");
        Check(player.Play(new AudioRequest("test"), out var a) == AudioPlayStatus.Started && a.CanStop, "first source playing");
        Check(player.Play(new AudioRequest("test"), out var b) == AudioPlayStatus.Started && b.CanStop, "second source playing");
        Check(transform.childCount == 2, "same cue uses independent voices");
        var first = transform.GetChild(0).GetComponent<AudioSource>();
        var second = transform.GetChild(1).GetComponent<AudioSource>();
        Check(first.isPlaying && second.isPlaying && second.clip == clip && second.spatialBlend == 0, "configured actual 2D sources");
        Check(player.Stop(a) && !first.isPlaying && first.clip == null && second.isPlaying && !player.Stop(a), "stop affects only first source");
        yield return null;
        Check(transform.childCount == 1, "stopped voice destroyed");
        float timeout = Time.realtimeSinceStartup + 5f;
        while (transform.childCount > 0 && Time.realtimeSinceStartup < timeout) yield return null;
        Check(transform.childCount == 0 && second == null && !player.Stop(b), "voice completed and destroyed naturally");
        Destroy(clip);
    }
}
