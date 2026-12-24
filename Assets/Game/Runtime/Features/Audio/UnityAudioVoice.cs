using UnityEngine;

namespace LGame.Game.Audio
{
    [AddComponentMenu("")]
    [RequireComponent(typeof(AudioSource))]
    internal sealed class UnityAudioVoice : MonoBehaviour, IAudioPlayback
    {
        private AudioSource source;
        private bool active;

        internal bool StartPlayback(AudioClip clip)
        {
            source = GetComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f;
            source.clip = clip;
            source.Play();
            active = source.isPlaying;
            if (!active) Release();
            return active;
        }

        bool IAudioPlayback.TryStop()
        {
            // An AudioHandle can outlive the Unity object or its owning scene.
            if (this == null || !active || (!source.isPlaying && !AudioListener.pause)) return false;
            Release();
            return true;
        }

        private void Update()
        {
            if (active && !AudioListener.pause && !source.isPlaying) Release();
        }

        private void OnDisable()
        {
            if (active) Release();
        }

        private void Release()
        {
            active = false;
            if (source != null)
            {
                source.Stop();
                source.clip = null;
            }
            Destroy(gameObject);
        }
    }
}
