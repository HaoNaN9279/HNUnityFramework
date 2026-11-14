using System;
using System.Collections.Generic;

namespace HN.Framework.Core.Level.Logic.Animation.Facial
{
    /// <summary>
    /// 表情定义：一组 BlendShape 权重。
    /// </summary>
    public sealed class FacialExpression
    {
        /// <summary>表情哈希。</summary>
        public int Hash;

        /// <summary>名称。</summary>
        public string Name;

        /// <summary>BlendShape 索引 → 权重。</summary>
        public readonly Dictionary<int, double> BlendShapeWeights = new Dictionary<int, double>();

        /// <summary>设置权重。</summary>
        public void Set(int blendShapeIndex, double weight)
        {
            BlendShapeWeights[blendShapeIndex] = weight;
        }
    }

    /// <summary>
    /// 口型（viseme）枚举。
    /// </summary>
    public enum Viseme
    {
        /// <summary>静默。</summary>
        Sil,

        /// <summary>a / 啊。</summary>
        Aa,

        /// <summary>e / 诶。</summary>
        Ee,

        /// <summary>i / 衣。</summary>
        Ih,

        /// <summary>o / 哦。</summary>
        Oh,

        /// <summary>u / 乌。</summary>
        Ou,

        /// <summary>闭唇（m/b/p）。</summary>
        Pp,

        /// <summary>齿唇（f/v）。</summary>
        Ff,

        /// <summary>t/d/n。</summary>
        Dd,

        /// <summary>k/g。</summary>
        Kk,

        /// <summary>ch/j/sh。</summary>
        Ch,

        /// <summary>s/z。</summary>
        Ss,

        /// <summary>th。</summary>
        Th,
    }

    /// <summary>
    /// 口型到 BlendShape 的映射。
    /// </summary>
    public sealed class VisemeMap
    {
        /// <summary>每个 viseme 对应的 BlendShape 索引与权重。</summary>
        public readonly Dictionary<Viseme, Dictionary<int, double>> Map = new Dictionary<Viseme, Dictionary<int, double>>();

        /// <summary>设置某个 viseme 的映射。</summary>
        public void Set(Viseme viseme, int blendShapeIndex, double weight)
        {
            if (!Map.TryGetValue(viseme, out Dictionary<int, double> weights))
            {
                weights = new Dictionary<int, double>();
                Map[viseme] = weights;
            }

            weights[blendShapeIndex] = weight;
        }
    }

    /// <summary>
    /// 口型事件。
    /// </summary>
    public struct VisemeEvent
    {
        /// <summary>时间（秒）。</summary>
        public double Time;

        /// <summary>口型。</summary>
        public Viseme Viseme;

        /// <summary>强度 [0,1]。</summary>
        public double Weight;
    }

    /// <summary>
    /// 语音分析器契约（离线/实时由外部实现）。
    /// </summary>
    public interface ILipSyncAnalyzer
    {
        /// <summary>
        /// 分析音频采样，填充口型事件序列。
        /// </summary>
        void Analyze(double[] samples, int sampleRate, List<VisemeEvent> events);
    }

    /// <summary>
    /// 面部混合器：表情与口型按权重叠加，输出 BlendShape 权重表。
    /// </summary>
    public sealed class FacialMixer
    {
        private readonly Dictionary<int, double> _weights = new Dictionary<int, double>();

        /// <summary>
        /// 叠加表情。
        /// </summary>
        public void AddExpression(FacialExpression expression, double weight)
        {
            if (expression == null || weight <= 0d)
            {
                return;
            }

            foreach (KeyValuePair<int, double> pair in expression.BlendShapeWeights)
            {
                _weights.TryGetValue(pair.Key, out double existing);
                _weights[pair.Key] = existing + pair.Value * weight;
            }
        }

        /// <summary>
        /// 叠加口型。
        /// </summary>
        public void AddViseme(VisemeMap map, Viseme viseme, double weight)
        {
            if (map == null || weight <= 0d)
            {
                return;
            }

            if (!map.Map.TryGetValue(viseme, out Dictionary<int, double> shapes))
            {
                return;
            }

            foreach (KeyValuePair<int, double> pair in shapes)
            {
                _weights.TryGetValue(pair.Key, out double existing);
                _weights[pair.Key] = existing + pair.Value * weight;
            }
        }

        /// <summary>
        /// 读取结果并清空（每帧调用一次）。
        /// </summary>
        public IReadOnlyDictionary<int, double> Consume()
        {
            // 复制到稳定字典后清空，避免调用方引用被后续帧修改
            var result = new Dictionary<int, double>(_weights);
            _weights.Clear();
            return result;
        }

        /// <summary>清空。</summary>
        public void Reset()
        {
            _weights.Clear();
        }
    }
}
