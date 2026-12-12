using System;
using UnityEngine;

namespace LGameFramework.Core
{
    /// <summary>统一报告业务边界已处理的异常，不决定调用方是否继续执行或重抛。</summary>
    /// <remarks>仅限 Unity 主线程。由宿主最先启动、最后关闭，不订阅全局日志事件。</remarks>
    public sealed class ExceptionService : ServiceModule<ExceptionService>
    {
        private Action<Exception> destination;
        private bool isReporting;

        /// <summary>为本次运行配置唯一的上报出口，默认写入 Unity 日志。</summary>
        public static ExceptionService Init(Action<Exception> destination = null)
        {
            ExceptionService service = Instance;
            service.destination = destination ?? Debug.LogException;
            return service;
        }

        /// <summary>只上报一次。未启动、关闭后或上报回调重入时不再转发。</summary>
        public void Report(Exception exception)
        {
            if (destination == null || isReporting || exception == null)
            {
                return;
            }

            isReporting = true;
            try
            {
                destination(exception);
            }
            catch (Exception reportError)
            {
                // 不再次调用故障出口，也不能让上报失败打断业务清理。
                System.Diagnostics.Trace.TraceError("异常上报失败：{0}；原异常：{1}", reportError, exception);
            }
            finally
            {
                isReporting = false;
            }
        }

        /// <summary>解除本次运行的上报出口；再次启动不会沿用旧回调。</summary>
        public override void Release()
        {
            destination = null;
        }
    }
}
