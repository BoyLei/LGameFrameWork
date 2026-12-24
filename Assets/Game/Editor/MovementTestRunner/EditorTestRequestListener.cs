using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace LGame.Game.Editor.MovementTestRunner
{
    /// <summary>
    /// 在已打开的 Editor 内监听测试请求文件，调用 Test Runner API 执行 EditMode 测试。
    /// 外部脚本写入请求后轮询结果，不需要启动第二个 Unity 实例，也不需要关闭当前 Editor。
    /// 请求/结果文件位于项目 Temp 目录，不进入版本控制。
    /// </summary>
    [InitializeOnLoad]
    public static class EditorTestRequestListener
    {
        private const string RequestPath = "Temp/unity-test-request.json";
        private const string RunningPath = "Temp/unity-test-request.running";
        private const string ResultPath = "Temp/unity-test-result.json";
        private const string ReadyPath = "Temp/unity-test-listener.ready";
        private const double CheckIntervalSeconds = 0.5d;
        private const double TestTimeoutSeconds = 600d;

        private static double nextCheckTime;
        private static double testStartedAt;
        private static TestRunnerApi api;
        private static TestCallbacks callbacks;

        static EditorTestRequestListener()
        {
            EditorApplication.update += Update;
            try
            {
                File.WriteAllText(ReadyPath, DateTime.Now.ToString("O"));
            }
            catch (Exception exception)
            {
                Debug.LogWarning("写入测试监听器就绪标记失败：" + exception.Message);
            }
        }

        private static void Update()
        {
            if (EditorApplication.timeSinceStartup < nextCheckTime)
            {
                return;
            }

            nextCheckTime = EditorApplication.timeSinceStartup + CheckIntervalSeconds;

            if (callbacks != null)
            {
                if (!callbacks.IsTimedOut && EditorApplication.timeSinceStartup - testStartedAt > TestTimeoutSeconds)
                {
                    // Test Runner 1.1 的回调是全局的。运行实际结束前保留占用，避免旧结果交给后一个请求。
                    callbacks.IsTimedOut = true;
                    WriteResult(false, 0, 0, 0, "测试超时，等待 Unity Test Runner 结束", callbacks.RequestId);
                }

                return;
            }

            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                return;
            }

            if (!File.Exists(RequestPath))
            {
                return;
            }

            try
            {
                File.Move(RequestPath, RunningPath);
            }
            catch (IOException exception)
            {
                Debug.LogWarning("无法领取测试请求：" + exception.Message);
                return;
            }

            TestRequest request = null;
            try
            {
                request = JsonUtility.FromJson<TestRequest>(File.ReadAllText(RunningPath));
                if (request == null || string.IsNullOrWhiteSpace(request.id) || string.IsNullOrWhiteSpace(request.filter))
                {
                    throw new InvalidDataException("请求缺少 id 或 filter");
                }

                api ??= ScriptableObject.CreateInstance<TestRunnerApi>();
                callbacks = new TestCallbacks(request.id);
                testStartedAt = EditorApplication.timeSinceStartup;
                api.RegisterCallbacks(callbacks);

                var filter = new Filter
                {
                    testMode = TestMode.EditMode,
                    testNames = new[] { request.filter }
                };
                api.Execute(new ExecutionSettings(filter));
            }
            catch (Exception exception)
            {
                if (callbacks != null)
                {
                    FinishRequest(callbacks, false, 0, 0, 0, exception.ToString());
                }
                else
                {
                    DeleteRunningMarker();
                    WriteResult(false, 0, 0, 0, exception.ToString(), request?.id);
                }
            }
        }

        private static void FinishRequest(TestCallbacks owner, bool success, int pass, int fail, int skip, string message)
        {
            if (!ReferenceEquals(callbacks, owner))
            {
                return;
            }

            try
            {
                api.UnregisterCallbacks(owner);
            }
            finally
            {
                callbacks = null;
                DeleteRunningMarker();
                if (!owner.IsTimedOut)
                {
                    WriteResult(success, pass, fail, skip, message, owner.RequestId);
                }
            }
        }

        private static void DeleteRunningMarker()
        {
            try
            {
                File.Delete(RunningPath);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        private static void WriteResult(bool success, int pass, int fail, int skip, string message, string id)
        {
            var result = new TestResult
            {
                id = id ?? string.Empty,
                success = success,
                pass = pass,
                fail = fail,
                skip = skip,
                message = message ?? string.Empty,
                finishedAt = DateTime.Now.ToString("O")
            };
            try
            {
                File.WriteAllText(ResultPath, JsonUtility.ToJson(result, true));
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        [Serializable]
        private sealed class TestRequest
        {
            public string id = string.Empty;
            public string filter = string.Empty;
        }

        [Serializable]
        private sealed class TestResult
        {
            public string id;
            public bool success;
            public int pass;
            public int fail;
            public int skip;
            public string message;
            public string finishedAt;
        }

        /// <summary>记录单个请求的归属；超时后的回调只负责释放该次运行。</summary>
        private sealed class TestCallbacks : IErrorCallbacks
        {
            public TestCallbacks(string requestId)
            {
                RequestId = requestId;
            }

            public string RequestId { get; }

            public bool IsTimedOut { get; set; }

            public void RunStarted(ITestAdaptor testsToRun)
            {
            }

            public void RunFinished(ITestResultAdaptor result)
            {
                if (IsTimedOut)
                {
                    FinishRequest(this, false, 0, 0, 0, null);
                    return;
                }

                string message;
                try
                {
                    var failures = new List<string>();
                    CollectFailures(result, failures);
                    message = string.Join("\n", failures);
                }
                catch (Exception exception)
                {
                    OnError(exception.ToString());
                    return;
                }

                bool success = result.FailCount == 0 && result.PassCount > 0;
                FinishRequest(this, success, result.PassCount, result.FailCount, result.SkipCount, message);
            }

            public void OnError(string message) => FinishRequest(this, false, 0, 0, 0, message);

            public void TestStarted(ITestAdaptor test)
            {
            }

            public void TestFinished(ITestResultAdaptor result)
            {
            }

            private static void CollectFailures(ITestResultAdaptor node, List<string> failures)
            {
                if (failures.Count >= 5 || node.Children == null)
                {
                    return;
                }

                foreach (ITestResultAdaptor child in node.Children)
                {
                    if (child.FailCount == 0)
                    {
                        continue;
                    }

                    if (child.Children == null || !HasFailingChild(child))
                    {
                        failures.Add(child.Name + ": " + child.Message);
                    }
                    else
                    {
                        CollectFailures(child, failures);
                    }

                    if (failures.Count >= 5)
                    {
                        return;
                    }
                }
            }

            private static bool HasFailingChild(ITestResultAdaptor node)
            {
                if (node.Children == null)
                {
                    return false;
                }

                foreach (ITestResultAdaptor child in node.Children)
                {
                    if (child.FailCount > 0)
                    {
                        return true;
                    }
                }

                return false;
            }
        }
    }
}
