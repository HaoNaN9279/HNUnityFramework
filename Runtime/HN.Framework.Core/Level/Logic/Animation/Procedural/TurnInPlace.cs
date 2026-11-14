using System;

namespace HN.Framework.Core.Level.Logic.Animation.Procedural
{
    /// <summary>
    /// 原地转向动画选择参数。
    /// </summary>
    public sealed class TurnInPlaceConfig
    {
        /// <summary>90° 左转动画哈希。</summary>
        public int TurnLeft90;

        /// <summary>90° 右转动画哈希。</summary>
        public int TurnRight90;

        /// <summary>180° 左转动画哈希（可选）。</summary>
        public int TurnLeft180;

        /// <summary>180° 右转动画哈希（可选）。</summary>
        public int TurnRight180;

        /// <summary>触发转向的最小角度（度）。</summary>
        public double StartAngle = 45d;

        /// <summary>使用 180° 动画的角度阈值（度）。</summary>
        public double LargeTurnAngle = 135d;

        /// <summary>最小播放速率。</summary>
        public double MinPlayRate = 0.6d;

        /// <summary>最大播放速率。</summary>
        public double MaxPlayRate = 1.6d;
    }

    /// <summary>
    /// 原地转向控制器（文档 23）：按剩余偏航角选择 90°/180° 转向动画并缩放播放速率，
    /// 转向期间由调用方叠加 FootIK 与 Sync 组。
    /// </summary>
    public sealed class TurnInPlaceController
    {
        private readonly TurnInPlaceConfig _config;
        private bool _turning;
        private double _lastYawDelta;

        /// <summary>创建控制器。</summary>
        public TurnInPlaceController(TurnInPlaceConfig config = null)
        {
            _config = config ?? new TurnInPlaceConfig();
        }

        /// <summary>配置。</summary>
        public TurnInPlaceConfig Config => _config;

        /// <summary>是否正在转向。</summary>
        public bool IsTurning => _turning;

        /// <summary>最近一次评估的偏航角（度，正值向左）。</summary>
        public double LastYawDelta => _lastYawDelta;

        /// <summary>最近一次选择的动画哈希（0 表示无）。</summary>
        public int RequestedAnimation { get; private set; }

        /// <summary>最近一次的播放速率。</summary>
        public double PlayRate { get; private set; } = 1d;

        /// <summary>
        /// 评估转向需求。<paramref name="yawDelta"/> 为「目标朝向 − 当前朝向」的有符号角度。
        /// </summary>
        public bool Evaluate(double yawDelta)
        {
            _lastYawDelta = yawDelta;
            double abs = Math.Abs(yawDelta);

            if (abs < _config.StartAngle)
            {
                _turning = false;
                RequestedAnimation = 0;
                PlayRate = 1d;
                return false;
            }

            bool left = yawDelta > 0d;
            bool large = abs >= _config.LargeTurnAngle;
            int hash = 0;
            if (large)
            {
                hash = left ? _config.TurnLeft180 : _config.TurnRight180;
            }

            if (hash == 0)
            {
                hash = left ? _config.TurnLeft90 : _config.TurnRight90;
                if (hash == 0)
                {
                    _turning = false;
                    RequestedAnimation = 0;
                    PlayRate = 1d;
                    return false;
                }

                // 90° 动画按剩余角度缩放速率
                PlayRate = Clamp(abs / 90d, _config.MinPlayRate, _config.MaxPlayRate);
            }
            else
            {
                PlayRate = Clamp(abs / 180d, _config.MinPlayRate, _config.MaxPlayRate);
            }

            _turning = true;
            RequestedAnimation = hash;
            return true;
        }

        /// <summary>转向结束（动画播完或朝向对齐）。</summary>
        public void Complete()
        {
            _turning = false;
            RequestedAnimation = 0;
            PlayRate = 1d;
        }

        private static double Clamp(double value, double min, double max)
        {
            if (min > max)
            {
                double swap = min;
                min = max;
                max = swap;
            }

            if (value < min)
            {
                return min;
            }

            return value > max ? max : value;
        }
    }
}
