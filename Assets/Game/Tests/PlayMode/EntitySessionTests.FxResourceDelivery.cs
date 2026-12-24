using System.Collections;
using AddressableResources;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LGame.Game.Tests
{
    public sealed partial class EntitySessionTests
    {
        [UnityTest]
        public IEnumerator InactiveFxBorrowDoesNotEnableColdOrPooledInstance()
        {
            var source = new GameObject("FX activation test source");
            source.transform.SetPositionAndRotation(new Vector3(1, 2, 3), Quaternion.Euler(11, 22, 33));
            source.transform.localScale = new Vector3(2, 3, 4);
            source.AddComponent<FxActivationProbe>();
            try
            {
                Result<SpawnedInstance> received = default;
                bool delivered = false;
                void Receive(Result<SpawnedInstance> result)
                {
                    received = result;
                    delivered = true;
                }

                resources.SpawnInactive(PendingAddress, Receive);
                yield return WaitFor(() => pendingProvider.HasPending, "Cold FX request did not reach provider.");
                pendingProvider.Deliver(source);
                yield return WaitFor(() => { resources.Tick(); return delivered; }, "Cold inactive delivery timed out.");

                Assert.That(received.Success, Is.True);
                GameObject instance = received.Value.GameObject;
                FxActivationProbe probe = instance.GetComponent<FxActivationProbe>();
                Assert.That(instance.activeSelf, Is.False);
                Assert.That(probe.EnableCount, Is.Zero);
                instance.SetActive(true);
                Assert.That(probe.EnableCount, Is.EqualTo(1));
                resources.Recycle(received.Value);

                delivered = false;
                resources.Spawn(PendingAddress, Receive);
                yield return WaitFor(() => { resources.Tick(); return delivered; }, "Cross-mode legacy delivery timed out.");
                Assert.That(received.Success, Is.True);
                Assert.That(received.Value.GameObject, Is.SameAs(instance));
                Assert.That(probe.EnableCount, Is.EqualTo(2));
                instance.transform.SetPositionAndRotation(Vector3.one * 9, Quaternion.identity);
                instance.transform.localScale = Vector3.one * 9;
                resources.Recycle(received.Value);

                delivered = false;
                resources.SpawnInactive(PendingAddress, Receive);
                yield return WaitFor(() => { resources.Tick(); return delivered; }, "Pool inactive delivery timed out.");
                Assert.That(received.Success, Is.True);
                Assert.That(received.Value.GameObject, Is.SameAs(instance));
                Assert.That(instance.activeSelf, Is.False);
                Assert.That(probe.EnableCount, Is.EqualTo(2));
                Assert.That(instance.transform.localPosition, Is.EqualTo(source.transform.localPosition));
                Assert.That(Quaternion.Angle(instance.transform.localRotation, source.transform.localRotation),
                    Is.LessThan(0.01f));
                Assert.That(instance.transform.localScale, Is.EqualTo(source.transform.localScale));
                resources.Recycle(received.Value);

                delivered = false;
                resources.Spawn(PendingAddress, Receive);
                yield return WaitFor(() => { resources.Tick(); return delivered; }, "Default delivery timed out.");
                Assert.That(received.Success, Is.True);
                Assert.That(received.Value.GameObject, Is.SameAs(instance));
                Assert.That(instance.activeSelf, Is.True);
                Assert.That(probe.EnableCount, Is.EqualTo(3));
                resources.Recycle(received.Value);
                Assert.That(resources.TrySpawn(PendingAddress, out SpawnedInstance synchronous), Is.True);
                Assert.That(synchronous.GameObject, Is.SameAs(instance));
                Assert.That(probe.EnableCount, Is.EqualTo(4));
                resources.Recycle(synchronous);
            }
            finally
            {
                Object.Destroy(source);
            }
        }
    }
}
