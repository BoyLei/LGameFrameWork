using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using LGameFramework.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LGameFramework.Tests
{
    /// <summary>验证异常上报出口、生命周期和故障隔离，独立于具体业务工厂。</summary>
    public sealed class ExceptionServiceTests
    {
        [TearDown]
        public void TearDown()
        {
            ExceptionService.Instance.Release();
        }

        [Test]
        public void DefaultDestinationLogsOnce()
        {
            ExceptionService service = ExceptionService.Init();
            LogAssert.Expect(LogType.Exception, new Regex("exception service default destination"));

            service.Report(new InvalidOperationException("exception service default destination"));

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void ReleaseDetachesDestinationAndRestartUsesOnlyNewDestination()
        {
            var first = new List<Exception>();
            var second = new List<Exception>();
            var failure = new InvalidOperationException("original failure");
            ExceptionService service = ExceptionService.Init(first.Add);
            service.Report(failure);
            service.Release();
            service.Release();
            service.Report(failure);

            Assert.That(ExceptionService.Init(second.Add), Is.SameAs(service));
            service.Report(failure);

            CollectionAssert.AreEqual(new[] { failure }, first);
            CollectionAssert.AreEqual(new[] { failure }, second);
        }

        [Test]
        public void ReentrantReportIsIgnoredWithoutBlockingLaterReports()
        {
            int count = 0;
            ExceptionService service = ExceptionService.Init(exception =>
            {
                count++;
                if (count == 1)
                {
                    ExceptionService.Instance.Report(exception);
                }
            });

            service.Report(new Exception("first"));
            service.Report(new Exception("next"));

            Assert.That(count, Is.EqualTo(2));
        }

        [Test]
        public void BrokenDestinationDoesNotInterruptCallerOrDisableLaterReports()
        {
            int count = 0;
            ExceptionService service = ExceptionService.Init(exception =>
            {
                if (++count == 1)
                {
                    throw new InvalidOperationException("destination failure");
                }
            });

            Assert.DoesNotThrow(() => service.Report(new Exception("first")));
            service.Report(new Exception("next"));

            Assert.That(count, Is.EqualTo(2));
        }
    }
}
