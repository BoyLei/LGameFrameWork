using System;
using System.Reflection;
using LGame.Game.Entities;
using NUnit.Framework;

namespace LGame.Game.Tests
{
    /// <summary>验证客户端本地实体 ID 连续为负数并在边界处明确失败。</summary>
    public sealed class ClientEntityIdAllocatorTests
    {
        [Test]
        public void AllocatesSequentialNegativeIds()
        {
            var allocator = new ClientEntityIdAllocator();

            Assert.That(allocator.Allocate(), Is.EqualTo(-1));
            Assert.That(allocator.Allocate(), Is.EqualTo(-2));
            Assert.That(allocator.Allocate(), Is.EqualTo(-3));
        }

        [Test]
        public void FailsAtBoundaryWithoutWrappingToZeroOrPositive()
        {
            var allocator = new ClientEntityIdAllocator();
            FieldInfo nextEntityId = typeof(ClientEntityIdAllocator).GetField(
                "nextEntityId", BindingFlags.Instance | BindingFlags.NonPublic);
            nextEntityId.SetValue(allocator, long.MinValue);

            Assert.That(allocator.Allocate(), Is.EqualTo(long.MinValue));
            Assert.Throws<InvalidOperationException>(() => allocator.Allocate());
            Assert.Throws<InvalidOperationException>(() => allocator.Allocate());
        }
    }
}
