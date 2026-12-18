using System;
using LGame.Game.Entities;
using NUnit.Framework;

namespace LGame.Game.Tests
{
    /// <summary>验证实体表现地址清单、按类型保底和校验开关。</summary>
    public sealed class EntityViewAddressTests
    {
        [Test]
        public void ReadsCurrentAppearanceByIdInsteadOfCachingByType()
        {
            string firstAddress = "first";
            var resolver = new EntityViewAddressResolver(id => id == 11 ? firstAddress : "second");

            Assert.That(resolver.Resolve(11, typeof(TestEntity)), Is.EqualTo("first"));
            Assert.That(resolver.Resolve(12, typeof(TestEntity)), Is.EqualTo("second"));
            firstAddress = "first-updated";
            Assert.That(resolver.Resolve(11, typeof(TestEntity)), Is.EqualTo("first-updated"));
        }

        [Test]
        public void UsesFallbackConfiguredByEntityType()
        {
            var catalog = new EntityViewAddressCatalog(true, new[] { "fallback/view" });
            var fallbacks = new EntityViewFallbackTable();
            fallbacks.Register(typeof(TestEntity), "fallback/view");
            var resolver = new EntityViewAddressResolver(_ => "missing/view", catalog, fallbacks);

            Assert.That(resolver.Resolve(11, typeof(TestEntity)), Is.EqualTo("fallback/view"));
        }

        [Test]
        public void ThrowsWhenPrimaryAndFallbackAreMissing()
        {
            var catalog = new EntityViewAddressCatalog(true, Array.Empty<string>());
            var fallbacks = new EntityViewFallbackTable();
            var resolver = new EntityViewAddressResolver(_ => "missing/view", catalog, fallbacks);

            Assert.Throws<InvalidOperationException>(
                () => resolver.Resolve(11, typeof(TestEntity)));
        }

        [Test]
        public void DisabledCatalogSkipsValidation()
        {
            var catalog = new EntityViewAddressCatalog(false, Array.Empty<string>());
            var resolver = new EntityViewAddressResolver(_ => "missing/view", catalog);

            Assert.That(resolver.Resolve(11, typeof(TestEntity)), Is.EqualTo("missing/view"));
        }

        [Test]
        public void UsesPrimaryWhenPresent()
        {
            var catalog = new EntityViewAddressCatalog(true, new[] { "primary/view" });
            var resolver = new EntityViewAddressResolver(_ => "primary/view", catalog);

            Assert.That(resolver.Resolve(11, typeof(TestEntity)), Is.EqualTo("primary/view"));
        }

        private sealed class TestEntity : Entity
        {
            protected override void OnRelease()
            {
            }
        }
    }
}
