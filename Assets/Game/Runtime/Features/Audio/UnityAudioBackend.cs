using System;
using UnityEngine;

namespace LGame.Game.Audio
{
    /// <summary>2D one-shots using caller-owned, preloaded clips.</summary>
    public sealed class UnityAudioBackend : IAudioBackend
    {
        private readonly Transform voiceRoot;
        private readonly Func<string, AudioClip> resolveClip;

        public UnityAudioBackend(Transform voiceRoot, Func<string, AudioClip> resolveClip)
        {
            if (voiceRoot == null) throw new ArgumentNullException(nameof(voiceRoot));
            this.voiceRoot = voiceRoot;
            this.resolveClip = resolveClip ?? throw new ArgumentNullException(nameof(resolveClip));
        }

        public AudioPlayStatus Play(AudioRequest request, out IAudioPlayback stoppable)
        {
            stoppable = null;
            if (request.Emitter != null) return AudioPlayStatus.Unsupported;
            if (voiceRoot == null || !voiceRoot.gameObject.activeInHierarchy ||
                AudioListener.pause || AudioSettings.GetConfiguration().sampleRate <= 0)
                return AudioPlayStatus.Unavailable;

            var clip = resolveClip(request.Cue);
            if (clip == null) return AudioPlayStatus.UnknownCue;
            if (clip.loadState != AudioDataLoadState.Loaded) return AudioPlayStatus.Unavailable;

            var voiceObject = new GameObject("Audio Voice");
            voiceObject.transform.SetParent(voiceRoot, false);
            var voice = voiceObject.AddComponent<UnityAudioVoice>();
            if (!voice.StartPlayback(clip)) return AudioPlayStatus.Unavailable;
            stoppable = voice;
            return AudioPlayStatus.Started;
        }
    }
}
