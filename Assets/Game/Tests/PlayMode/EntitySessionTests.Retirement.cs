#if UNITY_EDITOR
using System;
using System.Collections;
using LGame.Game.Entities;
using LGame.Game.Views;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LGame.Game.Tests
{
    /// <summary>仅模拟外部回调重入，验证同一 ID 的新旧表现互不干扰；不是业务创建示例。</summary>
    public sealed partial class EntitySessionTests
    {
        [UnityTest]
        public IEnumerator RetireDoesNotCancelTheReplacementViewRequest()
        {
            const long id = 8501;
            ReentrantEntity previous = session.Create<ReentrantEntity>(id, Vector3.zero);
            SessionTestEntity replacement = null;
            previous.OnRetiring = () =>
            {
                replacement = session.Create<SessionTestEntity>(id, Vector3.one);
                modelAddresses[id] = ViewAddress;
                session.RequestView(id);
            };

            Assert.That(session.TryRelease(id), Is.True);
            Assert.That(session.TryGet(id, out Entity active), Is.True);
            Assert.That(active, Is.SameAs(replacement));
            yield return WaitForRetirementBinding(id);
            Assert.That(FindView(id).transform.position, Is.EqualTo(Vector3.one));
        }

        [UnityTest]
        public IEnumerator ReplacementCannotSeeTheRetiringEntityView()
        {
            const long id = 8502;
            ReentrantEntity previous = session.Create<ReentrantEntity>(id, Vector3.zero);
            modelAddresses[id] = ViewAddress;
            session.RequestView(id);
            yield return WaitForRetirementBinding(id);
            Assert.That(session.TryGetView(id, out PrefabView oldView), Is.True);
            previous.OnRetiring = () =>
            {
                session.Create<SessionTestEntity>(id, Vector3.one);
                Assert.That(session.TryGetView(id, out _), Is.False);
                Assert.That(oldView.IsBound, Is.True);
            };

            Assert.That(session.TryRelease(id), Is.True);
            Assert.That(oldView.IsInUse, Is.False);
        }

        private IEnumerator WaitForRetirementBinding(long id)
        {
            // 与宿主一致，等待上一次资源请求完成退出时仍需推进同地址的排队加载。
            return WaitFor(() =>
            {
                resources.Tick();
                return session.TryGetView(id, out _);
            }, "退役重入用例的主表现绑定超时");
        }

        /// <summary>在自身清理期间触发同 ID 的新一轮创建。</summary>
        public sealed class ReentrantEntity : Entity
        {
            public Action OnRetiring { get; set; }

            protected override void OnRelease()
            {
                Action action = OnRetiring;
                OnRetiring = null;
                action?.Invoke();
            }
        }
    }
}
#endif
