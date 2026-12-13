using System.Collections;
using LGameFramework.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LGame.Game.Tests
{
    /// <summary>验证 Unity 在应用宿主的 LateUpdate 才将待回收对象归入空闲池。</summary>
    public sealed class RecycleFrameDriverTests
    {
        [UnityTest]
        public IEnumerator PendingObjectIsNotBorrowableUntilUnityDrivesLateUpdate()
        {
            var host = new GameObject("Recycle frame driver PlayMode host");
            RecycleFactory factory = RecycleFactory.Init(host.transform);
            try
            {
                var first = factory.Create<TestItem>();
                factory.Recycle(first);
                Assert.That(first.IsInUse, Is.False);
                Assert.That(first.Recycled, Is.False);
                Assert.That(factory.Create<TestItem>(), Is.Not.SameAs(first));

                yield return null;

                Assert.That(first.Recycled, Is.True);
                Assert.That(factory.Create<TestItem>(), Is.SameAs(first));
            }
            finally
            {
                factory.Release();
                Object.Destroy(host);
            }
        }

        public sealed class TestItem : Recyclable
        {
            public bool Recycled { get; private set; }

            protected override void OnRecycle()
            {
                Recycled = true;
            }
        }
    }
}
