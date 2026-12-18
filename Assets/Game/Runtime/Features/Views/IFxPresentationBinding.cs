using System;
using UnityEngine;

namespace LGame.Game.Views
{
    /// <summary>描述槽位与瞄准来源当前能否提供本次表现姿态。</summary>
    internal enum FxPoseState
    {
        NotReady = 0,
        Ready,
        MissingAimTarget,
        AimTargetRemoved,
        WaitingForModel,
        ModelLoadFailed
    }

    /// <summary>一次读取的姿态、体型及显隐输入，不持有播放记录或租约。</summary>
    internal readonly struct FxBindingSnapshot
    {
        internal readonly FxPoseState PoseState;
        internal readonly bool UsesActivePose;
        internal readonly Vector3 WorldPosition;
        internal readonly Quaternion WorldRotation;
        internal readonly Vector3 BodyScale;
        internal readonly bool IsAoiVisible;
        internal readonly bool IsSourceVisible;

        internal FxBindingSnapshot(
            FxPoseState poseState, bool usesActivePose, Vector3 worldPosition, Quaternion worldRotation,
            Vector3 bodyScale, bool isAoiVisible, bool isSourceVisible)
        {
            PoseState = poseState;
            UsesActivePose = usesActivePose;
            WorldPosition = worldPosition;
            WorldRotation = worldRotation;
            BodyScale = bodyScale;
            IsAoiVisible = isAoiVisible;
            IsSourceVisible = isSourceVisible;
        }
    }

    /// <summary>为一次播放提供位置、朝向与显隐；不负责播放器、渲染或资源回收。</summary>
    internal interface IFxPresentationBinding
    {
        /// <summary>只在 Play 接受请求前查询一次；不是运行期显隐。</summary>
        bool IsAudienceAllowedAtPlay { get; }

        /// <summary>主线程读取当前配置结果和缓存来源，不触发渲染、通知或回收。</summary>
        FxBindingSnapshot Read();

        /// <summary>主线程绑定外层挂点并登记变化；不在首次 Attach 中调用通知，凭证可重复解绑。</summary>
        IDisposable Attach(Transform outerAnchor, Action<FxBindingSnapshot> onChanged);
    }
}
