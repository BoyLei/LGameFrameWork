using System;
using LGame.Game.Audio;

internal static class Program
{
    private static int assertions;
    private static void Check(bool condition)
    {
        assertions++;
        if (!condition) throw new Exception("Assertion " + assertions);
    }

    private static AudioHandle Trigger(AudioPlayer player, bool canStop)
    {
        Check(player.Play(new AudioRequest("combat.swing", "actor:7"), out var handle) == AudioPlayStatus.Started);
        Check(handle.CanStop == canStop);
        return handle;
    }

    private static void Main()
    {
        var backend = new Stoppable();
        var a = new AudioPlayer(backend);
        var b = new AudioPlayer(backend);
        var first = Trigger(a, true);
        var second = Trigger(a, true);
        var latest = backend.Latest;
        Check(!b.Stop(first));
        Check(a.Stop(first));
        Check(latest.Active);
        Check(!a.Stop(first));
        latest.Active = false;
        Check(!a.Stop(second));
        Check(!a.Stop(default));
        Check(a.Play(new AudioRequest("missing"), out var missing) == AudioPlayStatus.UnknownCue && !missing.CanStop);
        Check(a.Play(default, out var bad) == AudioPlayStatus.InvalidRequest && !bad.CanStop);
        Check(a.Play(new AudioRequest("combat.swing", ""), out _) == AudioPlayStatus.InvalidRequest);
        var oneShot = new AudioPlayer(new FireAndForget());
        Check(!oneShot.Stop(Trigger(oneShot, false)));
        Check(oneShot.Play(new AudioRequest("offline"), out var offline) == AudioPlayStatus.Unavailable && !offline.CanStop);
        Console.WriteLine(assertions + " checks passed.");
    }

    private sealed class Playback : IAudioPlayback
    {
        public bool Active = true;
        public bool TryStop() { if (!Active) return false; Active = false; return true; }
    }

    private sealed class Stoppable : IAudioBackend
    {
        public Playback Latest;
        public AudioPlayStatus Play(AudioRequest request, out IAudioPlayback playback)
        {
            playback = null;
            if (request.Cue != "combat.swing") return AudioPlayStatus.UnknownCue;
            Check(request.Emitter == "actor:7");
            playback = Latest = new Playback();
            return AudioPlayStatus.Started;
        }
    }

    private sealed class FireAndForget : IAudioBackend
    {
        public AudioPlayStatus Play(AudioRequest request, out IAudioPlayback playback)
        {
            playback = null;
            return request.Cue == "combat.swing" ? AudioPlayStatus.Started : AudioPlayStatus.Unavailable;
        }
    }
}
