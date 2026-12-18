using System;
using UnityEngine;

namespace LGame.Game.Views
{
    /// <summary>在本次借用内管理普通粒子的模拟和渲染；归还前恢复实例原有配置。</summary>
    internal sealed class FxParticlePlayback
    {
        private readonly GameObject root;
        private readonly Renderer[] renderers;
        private readonly bool[] rendererDefaults;
        private readonly ParticleSystem[] particles;
        private readonly ParticleDefaults[] particleDefaults;
        private bool? rendered;

        internal FxParticlePlayback(GameObject root, FxPlaybackSettings settings)
        {
            this.root = root;
            renderers = root.GetComponentsInChildren<Renderer>(true);
            rendererDefaults = new bool[renderers.Length];
            for (int index = 0; index < renderers.Length; index++)
            {
                rendererDefaults[index] = renderers[index].enabled;
            }

            particles = root.GetComponentsInChildren<ParticleSystem>(true);
            particleDefaults = new ParticleDefaults[particles.Length];
            bool hasSubEmitters = false;
            for (int index = 0; index < particles.Length; index++)
            {
                ParticleSystem particle = particles[index];
                ParticleSystem.MainModule main = particle.main;
                particleDefaults[index] = new ParticleDefaults(main.playOnAwake, main.loop, main.simulationSpeed, main.stopAction);
                hasSubEmitters = hasSubEmitters || HasSubEmitterLink(particle);
            }

            bool particleOnlyMedia = root.GetComponentInChildren<Animator>(true) == null &&
                root.GetComponentInChildren<Animation>(true) == null &&
                root.GetComponentInChildren<TrailRenderer>(true) == null &&
                root.GetComponentInChildren<MonoBehaviour>(true) == null;

            // 逐节点重建会清掉父粒子触发出来的子粒子；不把该路径声明为精确补播。
            SupportsSeek = particleOnlyMedia && !hasSubEmitters;
            CanFinishOnParticles = particleOnlyMedia && particles.Length != 0;
            foreach (Renderer renderer in renderers)
            {
                if (!(renderer is ParticleSystemRenderer))
                {
                    CanFinishOnParticles = false;
                    break;
                }
            }

            try
            {
                SetVisible(false);
                for (int index = 0; index < particles.Length; index++)
                {
                    ParticleSystem.MainModule main = particles[index].main;
                    main.playOnAwake = false;
                    // 业务拥有归还权，不让实例在暂停、补播或自然收尾时自毁或自动禁用。
                    main.stopAction = ParticleSystemStopAction.None;
                    if (!settings.PreserveAuthoredLifetime)
                    {
                        main.loop = settings.Loop;
                    }
                    main.simulationSpeed = particleDefaults[index].Speed * settings.Speed;
                }
            }
            catch
            {
                Restore();
                throw;
            }
        }

        private static bool HasSubEmitterLink(ParticleSystem particle)
        {
            ParticleSystem.SubEmittersModule subEmitters = particle.subEmitters;
            for (int index = 0, count = subEmitters.enabled ? subEmitters.subEmittersCount : 0; index < count; index++)
            {
                if (subEmitters.GetSubEmitterSystem(index) != null)
                {
                    return true;
                }
            }

            return false;
        }

        internal bool HasParticles => particles.Length != 0;
        internal bool SupportsSeek { get; }
        internal bool CanFinishOnParticles { get; }

        internal void SetVisible(bool visible)
        {
            if (rendered == visible)
            {
                return;
            }

            rendered = visible;
            for (int index = 0; index < renderers.Length; index++)
            {
                if (renderers[index] != null)
                {
                    renderers[index].enabled = visible && rendererDefaults[index];
                }
            }
        }

        internal void StartParticles(float clipInSeconds, float elapsedGameSeconds)
        {
            for (int index = 0; index < particles.Length; index++)
            {
                ParticleSystem particle = particles[index];
                if (particle == null || !particle.gameObject.activeInHierarchy)
                {
                    continue;
                }

                // 先建立素材片内状态，之后只传实际经过时间，由原生粒子应用运行倍速。
                if (clipInSeconds > 0f)
                {
                    ParticleSystem.MainModule main = particle.main;
                    float speed = main.simulationSpeed;
                    try
                    {
                        main.simulationSpeed = 1f;
                        particle.Simulate(clipInSeconds, false, true, true);
                    }
                    finally
                    {
                        main.simulationSpeed = speed;
                    }
                }
                if (elapsedGameSeconds > 0f)
                {
                    particle.Simulate(elapsedGameSeconds, false, clipInSeconds == 0f, true);
                }
                else if (clipInSeconds == 0f)
                {
                    particle.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                }

                particle.Play(false);
            }
        }

        internal void PauseParticles()
        {
            foreach (ParticleSystem particle in particles)
            {
                if (particle != null && particle.gameObject.activeInHierarchy)
                {
                    particle.Pause(false);
                }
            }
        }

        internal void StopEmitting()
        {
            foreach (ParticleSystem particle in particles)
            {
                if (particle != null && particle.gameObject.activeInHierarchy)
                {
                    particle.Stop(false, ParticleSystemStopBehavior.StopEmitting);
                }
            }
        }

        internal bool HasLiveParticles()
        {
            foreach (ParticleSystem particle in particles)
            {
                if (particle != null && particle.gameObject.activeInHierarchy && particle.IsAlive(false))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>已摘除播放所有权之后停表现并恢复池中实例，不把当前 gate 留给下一次借用。</summary>
        internal void Restore()
        {
            if (root != null && root.activeSelf)
            {
                root.SetActive(false);
            }

            for (int index = 0; index < particles.Length; index++)
            {
                ParticleSystem particle = particles[index];
                if (particle == null)
                {
                    continue;
                }

                particle.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                ParticleSystem.MainModule main = particle.main;
                ParticleDefaults defaults = particleDefaults[index];
                main.playOnAwake = defaults.PlayOnAwake;
                main.loop = defaults.Loop;
                main.simulationSpeed = defaults.Speed;
                main.stopAction = defaults.StopAction;
            }

            SetVisible(true);
        }

        /// <summary>记录本次适配会改动的原始粒子字段。</summary>
        private readonly struct ParticleDefaults
        {
            internal readonly bool PlayOnAwake;
            internal readonly bool Loop;
            internal readonly float Speed;
            internal readonly ParticleSystemStopAction StopAction;

            internal ParticleDefaults(bool playOnAwake, bool loop, float speed, ParticleSystemStopAction stopAction)
            {
                PlayOnAwake = playOnAwake;
                Loop = loop;
                Speed = speed;
                StopAction = stopAction;
            }
        }
    }
}
