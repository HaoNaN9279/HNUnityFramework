using HN.Framework.Core.Level.Logic.Animation;
using HN.Framework.Core.Level.Logic.Animation.Transition;

namespace HN.Framework.Core.Level.Logic.Animation.Rig
{
    /// <summary>
    /// 交互 IK 请求：由 Montage 通知或交互系统发起，表现层按权重驱动目标 IK Goal。
    /// </summary>
    public sealed class InteractionIKRequest
    {
        /// <summary>目标 IK Goal 哈希（对应 <see cref="IKGoalDef.Hash"/>）。</summary>
        public int GoalHash;

        /// <summary>世界空间目标位置。</summary>
        public AnimationVector TargetPosition;

        /// <summary>淡入时长（秒），0 表示立即生效。</summary>
        public double BlendInTime = 0.1d;

        /// <summary>保持时长（秒）。</summary>
        public double HoldTime;

        /// <summary>淡出时长（秒），0 表示结束即失效。</summary>
        public double BlendOutTime = 0.15d;

        /// <summary>创建请求。</summary>
        public static InteractionIKRequest Create(int goalHash, in AnimationVector targetPosition,
            double blendInTime = 0.1d, double holdTime = 0d, double blendOutTime = 0.15d)
        {
            return new InteractionIKRequest
            {
                GoalHash = goalHash,
                TargetPosition = targetPosition,
                BlendInTime = blendInTime < 0d ? 0d : blendInTime,
                HoldTime = holdTime < 0d ? 0d : holdTime,
                BlendOutTime = blendOutTime < 0d ? 0d : blendOutTime,
            };
        }

        /// <summary>总时长。</summary>
        public double TotalTime => BlendInTime + HoldTime + BlendOutTime;

        /// <summary>
        /// 解析 Montage 通知负载：<c>ik:&lt;goalHash&gt;:&lt;x&gt;,&lt;y&gt;,&lt;z&gt;[:in,hold,out]</c>。
        /// </summary>
        public static bool TryParse(string payload, out InteractionIKRequest request)
        {
            request = null;
            if (string.IsNullOrEmpty(payload))
            {
                return false;
            }

            string text = payload.Trim();
            const string Prefix = "ik:";
            if (!text.StartsWith(Prefix, System.StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            string[] parts = text.Substring(Prefix.Length).Split(':');
            if (parts.Length < 2)
            {
                return false;
            }

            if (!int.TryParse(parts[0], System.Globalization.NumberStyles.Integer,
                    System.Globalization.CultureInfo.InvariantCulture, out int goalHash))
            {
                return false;
            }

            string[] xyz = parts[1].Split(',');
            if (xyz.Length != 3)
            {
                return false;
            }

            if (!TryDouble(xyz[0], out double x) || !TryDouble(xyz[1], out double y) ||
                !TryDouble(xyz[2], out double z))
            {
                return false;
            }

            double blendIn = 0.1d;
            double hold = 0d;
            double blendOut = 0.15d;
            if (parts.Length >= 3)
            {
                string[] times = parts[2].Split(',');
                if (times.Length >= 1)
                {
                    TryDouble(times[0], out blendIn);
                }

                if (times.Length >= 2)
                {
                    TryDouble(times[1], out hold);
                }

                if (times.Length >= 3)
                {
                    TryDouble(times[2], out blendOut);
                }
            }

            request = Create(goalHash, new AnimationVector(x, y, z), blendIn, hold, blendOut);
            return true;
        }

        private static bool TryDouble(string text, out double value)
        {
            return double.TryParse(text, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out value);
        }
    }

    /// <summary>
    /// 交互 IK 导演：管理请求的淡入/保持/淡出，并作为 <see cref="IIKGoalProvider"/> 提供目标。
    /// 逻辑层持有时基推进，表现层只读取结果。
    /// </summary>
    public sealed class InteractionIKDirector : IIKGoalProvider
    {
        private readonly InteractionIKRequest _request = new InteractionIKRequest();
        private IIKGoalProvider _baseProvider;
        private double _elapsed;
        private bool _active;

        /// <summary>是否处于激活状态。</summary>
        public bool IsActive => _active;

        /// <summary>当前权重（0~1）。</summary>
        public double Weight { get; private set; }

        /// <summary>当前请求（未激活时为 null 语义，字段值仍保留）。</summary>
        public InteractionIKRequest Request => _request;

        /// <summary>当前目标 Goal 哈希。</summary>
        public int GoalHash => _request.GoalHash;

        /// <summary>已播放时长。</summary>
        public double Elapsed => _elapsed;

        /// <summary>绑定兜底 provider（本导演未激活时转发）。</summary>
        public void BindBaseProvider(IIKGoalProvider provider)
        {
            _baseProvider = provider;
        }

        /// <summary>开始一个交互请求（同 Goal 重复发起会重新计时）。</summary>
        public void Play(InteractionIKRequest request)
        {
            if (request == null)
            {
                return;
            }

            _request.GoalHash = request.GoalHash;
            _request.TargetPosition = request.TargetPosition;
            _request.BlendInTime = request.BlendInTime;
            _request.HoldTime = request.HoldTime;
            _request.BlendOutTime = request.BlendOutTime;
            _elapsed = 0d;
            Weight = _request.BlendInTime <= 0d ? 1d : 0d;
            _active = true;
        }

        /// <summary>立即取消（权重归零）。</summary>
        public void Cancel()
        {
            _active = false;
            Weight = 0d;
            _elapsed = 0d;
            _request.GoalHash = 0;
        }

        /// <summary>推进时间轴。</summary>
        public void Tick(double deltaTime)
        {
            if (!_active || deltaTime <= 0d)
            {
                return;
            }

            _elapsed += deltaTime;
            double total = _request.TotalTime;
            if (total <= 0d)
            {
                Weight = 1d;
                _active = false;
                return;
            }

            if (_elapsed <= _request.BlendInTime)
            {
                Weight = _request.BlendInTime <= 0d
                    ? 1d
                    : InertializationCurve.SmoothStep(_elapsed / _request.BlendInTime);
                return;
            }

            double holdEnd = _request.BlendInTime + _request.HoldTime;
            if (_elapsed <= holdEnd)
            {
                Weight = 1d;
                return;
            }

            if (_elapsed < total)
            {
                double fadeProgress = (_elapsed - holdEnd) / _request.BlendOutTime;
                Weight = 1d - InertializationCurve.SmoothStep(fadeProgress);
                return;
            }

            Weight = 0d;
            _active = false;
        }

        /// <summary>求目标；权重为 0 时返回 false 并回退到基础 provider。</summary>
        public bool TryGetGoal(int goalHash, out AnimationVector worldPosition, out double weight)
        {
            if (_active && _request.GoalHash == goalHash && Weight > 0d)
            {
                worldPosition = _request.TargetPosition;
                weight = Weight;
                return true;
            }

            if (_baseProvider != null)
            {
                return _baseProvider.TryGetGoal(goalHash, out worldPosition, out weight);
            }

            worldPosition = AnimationVector.Zero;
            weight = 0d;
            return false;
        }

        /// <summary>重置。</summary>
        public void Reset()
        {
            Cancel();
            _baseProvider = null;
        }
    }
}
