using System;
using LGame.Game.Entities;
using NUnit.Framework;

namespace LGame.Game.Tests
{
    /// <summary>验证实体表现地址清单、按类型保底和校验开关。</summary>
    public sealed class EntityViewAddressTests
    {
        [Test]
        public void UsesFallbackConfiguredByEntityType()
        {
            var catalog = new EntityViewAddressCatalog(true, new[] { "fallback/view" });
            var fallbacks = new EntityViewFallbackTable();
            fallbacks.Register(typeof(TestEntity), "fallback/view");
            var resolver = new EntityViewAddressResolver(catalog, fallbacks);

            Assert.That(resolver.Resolve(typeof(TestEntity), "missing/view"), Is.EqualTo("fallback/view"));
        }

        [Test]
        public void ThrowsWhenPrimaryAndFallbackAreMissing()
        {
            var catalog = new EntityViewAddressCatalog(true, Array.Empty<string>());
            var fallbacks = new EntityViewFallbackTable();
            var resolver = new EntityViewAddressResolver(catalog, fallbacks);

            Assert.Throws<InvalidOperationException>(
                () => resolver.Resolve(typeof(TestEntity), "missing/view"));
        }

        [Test]
        public void DisabledCatalogSkipsValidation()
        {
            var catalog = new EntityViewAddressCatalog(false, Array.Empty<string>());
            var resolver = new EntityViewAddressResolver(catalog);

            Assert.That(resolver.Resolve(typeof(TestEntity), "missing/view"), Is.EqualTo("missing/view"));
        }

        [Test]
        public void UsesPrimaryWhenPresent()
        {
            var catalog = new EntityViewAddressCatalog(true, new[] { "primary/view" });
            var resolver = new EntityViewAddressResolver(catalog);

            Assert.That(resolver.Resolve(typeof(TestEntity), "primary/view"), Is.EqualTo("primary/view"));
        }

        private sealed class TestEntity : Entity
        {
            protected internal override void OnRelease()
            {
            }
        }
    }
}
