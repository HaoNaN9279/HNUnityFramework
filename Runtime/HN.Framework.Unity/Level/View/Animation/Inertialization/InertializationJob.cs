using HN.Framework.Core.Level.Logic.Animation;
using HN.Framework.Core.Level.Logic.Animation.Transition;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Animations;

namespace HN.Framework.Unity.Level.View.Animation.Inertialization
{
    /// <summary>
    /// 惯性化后处理 Job（P2.6）：把骨骼偏移按权重叠加到当前姿态。
    /// </summary>
    /// <remarks>
    /// 偏移与速度由 <see cref="InertializationBlender"/> 用临界阻尼解析解积分得出，
    /// Job 只做无分支的叠加，保证 Burst 友好且不干扰逻辑层确定性。
    /// </remarks>
    public struct InertializationJob : IAnimationJob
    {
        /// <summary>受影响骨骼的 Stream 句柄。</summary>
        public NativeArray<TransformStreamHandle> Bones;

        /// <summary>局部空间平移偏移（米）。</summary>
        public NativeArray<Vector3> PositionOffsets;

        /// <summary>局部空间旋转偏移（四元数）。</summary>
        public NativeArray<Quaternion> RotationOffsets;

        /// <summary>每骨骼权重（0~1）。</summary>
        public NativeArray<float> Weights;

        /// <inheritdoc />
        public void ProcessRootMotion(AnimationStream stream)
        {
        }

        /// <inheritdoc />
        public void ProcessAnimation(AnimationStream stream)
        {
            int count = Bones.Length;
            for (int i = 0; i < count; i++)
            {
                float weight = Weights[i];
                if (weight <= 0f)
                {
                    continue;
                }

                TransformStreamHandle handle = Bones[i];
                if (!handle.IsValid(stream))
                {
                    continue;
                }

                Vector3 position = handle.GetLocalPosition(stream) + (PositionOffsets[i] * weight);
                handle.SetLocalPosition(stream, position);

                Quaternion rotation = handle.GetLocalRotation(stream);
                Quaternion offset = Quaternion.Slerp(Quaternion.identity, RotationOffsets[i], weight);
                handle.SetLocalRotation(stream, rotation * offset);
            }
        }
    }

    /// <summary>
    /// 惯性化混合器：维护每骨骼的偏移/速度，并按文档 07 的临界阻尼曲线衰减。
    /// </summary>
    /// <remarks>
    /// <c>x(t) = (x0 + (v0 + ω·x0)·t)·e^(−ω·t)</c>，<c>ω = 2π / period</c>。
    /// 旋转偏移以轴角向量（axis · radians）表示，保证插值稳定。
    /// </remarks>
    public sealed class InertializationBlender
    {
        private AnimationVector[] _positionOffsets = new AnimationVector[0];
        private AnimationVector[] _positionVelocities = new AnimationVector[0];
        private AnimationVector[] _rotationOffsets = new AnimationVector[0];
        private AnimationVector[] _rotationVelocities = new AnimationVector[0];
        private double _period;
        private double _elapsed;
        private bool _active;

        /// <summary>是否处于混合中。</summary>
        public bool IsActive
        {
            get { return _active; }
        }

        /// <summary>骨骼数量。</summary>
        public int BoneCount
        {
            get { return _positionOffsets.Length; }
        }

        /// <summary>归一化进度 [0,1]。</summary>
        public double Progress
        {
            get { return _period <= 0d ? 1d : System.Math.Min(1d, _elapsed / _period); }
        }

        /// <summary>
        /// 开始一次惯性化。
        /// </summary>
        /// <param name="positionOffsets">上帧姿态相对目标首帧的平移差。</param>
        /// <param name="positionVelocities">平移速度（差分/dt）。</param>
        /// <param name="rotationOffsets">旋转差（轴角向量）。</param>
        /// <param name="rotationVelocities">旋转速度。</param>
        /// <param name="basePeriod">基础周期（秒）。</param>
        /// <param name="maxDeltaMagnitude">最大差值幅度（用于自适应周期）。</param>
        public void Begin(AnimationVector[] positionOffsets, AnimationVector[] positionVelocities, AnimationVector[] rotationOffsets, AnimationVector[] rotationVelocities, double basePeriod, double maxDeltaMagnitude)
        {
            int count = positionOffsets == null ? 0 : positionOffsets.Length;
            EnsureCapacity(count);

            for (int i = 0; i < count; i++)
            {
                _positionOffsets[i] = positionOffsets[i];
                _positionVelocities[i] = positionVelocities != null && i < positionVelocities.Length ? positionVelocities[i] : AnimationVector.Zero;
                _rotationOffsets[i] = rotationOffsets != null && i < rotationOffsets.Length ? rotationOffsets[i] : AnimationVector.Zero;
                _rotationVelocities[i] = rotationVelocities != null && i < rotationVelocities.Length ? rotationVelocities[i] : AnimationVector.Zero;
            }

            _period = InertializationCurve.ResolvePeriod(basePeriod, maxDeltaMagnitude, 0.05d, 0.5d, 0.5d);
            _elapsed = 0d;
            _active = count > 0 && _period > 0d;
        }

        /// <summary>
        /// 推进混合。
        /// </summary>
        /// <param name="deltaTime">时间增量（秒）。</param>
        public void Tick(double deltaTime)
        {
            if (!_active)
            {
                return;
            }

            _elapsed += deltaTime;
            if (_elapsed >= _period)
            {
                Cancel();
            }
        }

        /// <summary>
        /// 采样指定骨骼的当前偏移（已按临界阻尼曲线衰减）。
        /// </summary>
        /// <param name="boneIndex">骨骼索引。</param>
        /// <param name="positionOffset">输出的平移偏移。</param>
        /// <param name="rotationOffset">输出的旋转偏移（轴角向量）。</param>
        /// <returns>该骨骼存在有效偏移返回 <c>true</c>。</returns>
        public bool Sample(int boneIndex, out AnimationVector positionOffset, out AnimationVector rotationOffset)
        {
            if (!_active || boneIndex < 0 || boneIndex >= _positionOffsets.Length)
            {
                positionOffset = AnimationVector.Zero;
                rotationOffset = AnimationVector.Zero;
                return false;
            }

            AnimationVector p0 = _positionOffsets[boneIndex];
            AnimationVector v0 = _positionVelocities[boneIndex];
            positionOffset = new AnimationVector(
                InertializationCurve.Evaluate(p0.X, v0.X, _period, _elapsed),
                InertializationCurve.Evaluate(p0.Y, v0.Y, _period, _elapsed),
                InertializationCurve.Evaluate(p0.Z, v0.Z, _period, _elapsed));

            AnimationVector r0 = _rotationOffsets[boneIndex];
            AnimationVector rv0 = _rotationVelocities[boneIndex];
            rotationOffset = new AnimationVector(
                InertializationCurve.Evaluate(r0.X, rv0.X, _period, _elapsed),
                InertializationCurve.Evaluate(r0.Y, rv0.Y, _period, _elapsed),
                InertializationCurve.Evaluate(r0.Z, rv0.Z, _period, _elapsed));
            return true;
        }

        /// <summary>
        /// 权重（整体进度剩余量），用于写入 Job。
        /// </summary>
        public float Weight
        {
            get { return _active ? (float)(1d - Progress) : 0f; }
        }

        /// <summary>
        /// 立即结束混合。
        /// </summary>
        public void Cancel()
        {
            _active = false;
            _elapsed = 0d;
        }

        private void EnsureCapacity(int count)
        {
            if (_positionOffsets.Length == count)
            {
                return;
            }

            _positionOffsets = new AnimationVector[count];
            _positionVelocities = new AnimationVector[count];
            _rotationOffsets = new AnimationVector[count];
            _rotationVelocities = new AnimationVector[count];
        }
    }
}
