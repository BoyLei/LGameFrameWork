using System;

namespace LGame.Game.Audio
{
    public readonly struct AudioRequest
    {
        public string Cue { get; }
        // Application-owned emitter key; null means non-spatial playback.
        public string Emitter { get; }
        public AudioRequest(string cue, string emitter = null) { Cue = cue; Emitter = emitter; }
    }

    public enum AudioPlayStatus { InvalidRequest, Started, UnknownCue, Unavailable, Unsupported }

    public interface IAudioPlayback
    {
        // True only if this exact active playback accepted the stop.
        // Natural completion and prior successful stops must make subsequent calls return false.
        bool TryStop();
    }

    public interface IAudioBackend
    {
        // A successful non-stoppable playback returns null. Implementations translate expected SDK
        // failures to status values and own all engine callback/token cleanup.
        AudioPlayStatus Play(AudioRequest request, out IAudioPlayback stoppable);
    }

    public readonly struct AudioHandle
    {
        private readonly AudioPlayer owner;
        private readonly IAudioPlayback playback;
        internal AudioHandle(AudioPlayer owner, IAudioPlayback playback)
        { this.owner = owner; this.playback = playback; }
        // Indicates a stop capability was issued, not that the sound is still active.
        public bool CanStop => playback != null;
        internal bool TryStop(AudioPlayer requester) => ReferenceEquals(owner, requester) && playback != null && playback.TryStop();
    }

    public sealed class AudioPlayer
    {
        private readonly IAudioBackend backend;
        public AudioPlayer(IAudioBackend backend)
        { this.backend = backend ?? throw new ArgumentNullException(nameof(backend)); }

        public AudioPlayStatus Play(AudioRequest request, out AudioHandle handle)
        {
            handle = default;
            if (string.IsNullOrWhiteSpace(request.Cue) ||
                (request.Emitter != null && string.IsNullOrWhiteSpace(request.Emitter)))
                return AudioPlayStatus.InvalidRequest;
            var status = backend.Play(request, out var playback);
            if (status == AudioPlayStatus.Started && playback != null)
                handle = new AudioHandle(this, playback);
            return status;
        }

        public bool Stop(AudioHandle handle) => handle.TryStop(this);
    }
}
