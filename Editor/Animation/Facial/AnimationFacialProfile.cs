using System;
using System.Collections.Generic;
using HN.Framework.Core.Level.Logic.Animation;
using HN.Framework.Core.Level.Logic.Animation.Facial;
using UnityEngine;

namespace HN.Framework.Editor.Animation.Facial
{
    /// <summary>
    /// 面部配置资产：表情、viseme 映射与音频标注的编辑器侧可序列化镜像。
    /// 说明：Core 的 <see cref="FacialExpression"/> 与 <see cref="VisemeMap"/> 使用只读字典，
    /// Unity 无法直接序列化，故编辑器侧保存名字/权重对，构建时再转成运行时结构。
    /// </summary>
    [CreateAssetMenu(menuName = "HN/Animation/面部配置", fileName = "AnimationFacialProfile")]
    public sealed class AnimationFacialProfile : ScriptableObject
    {
        /// <summary>表情条目。</summary>
        [Serializable]
        public sealed class ExpressionEntry
        {
            public string Name = "Smile";
            public string[] BlendShapeNames = Array.Empty<string>();
            public float[] Weights = Array.Empty<float>();
        }

        /// <summary>viseme 映射条目。</summary>
        [Serializable]
        public sealed class VisemeEntry
        {
            public Viseme Viseme = Viseme.Aa;
            public string BlendShapeName = "Mouth_A";
            public float Weight = 1f;
        }

        /// <summary>音频标注条目。</summary>
        [Serializable]
        public sealed class AnnotationEntry
        {
            public float Time;
            public Viseme Viseme = Viseme.Aa;
            public float Weight = 1f;
        }

        [SerializeField] private string _rigName = "Facial";
        [SerializeField] private ExpressionEntry[] _expressions = Array.Empty<ExpressionEntry>();
        [SerializeField] private VisemeEntry[] _visemes = Array.Empty<VisemeEntry>();
        [SerializeField] private AnnotationEntry[] _annotations = Array.Empty<AnnotationEntry>();

        /// <summary>Rig 名称。</summary>
        public string RigName
        {
            get => _rigName;
            set => _rigName = value;
        }

        /// <summary>表情列表。</summary>
        public IReadOnlyList<ExpressionEntry> Expressions => _expressions;

        /// <summary>viseme 映射列表。</summary>
        public IReadOnlyList<VisemeEntry> Visemes => _visemes;

        /// <summary>音频标注列表。</summary>
        public IReadOnlyList<AnnotationEntry> Annotations => _annotations;

        /// <summary>是否可构建表达式。</summary>
        public bool CanBuildExpressions =>
            _expressions != null && _expressions.Length > 0 &&
            !string.IsNullOrEmpty(_rigName);

        /// <summary>用名称构建表达式（BlendShape 名为空或重复权重按序丢弃）。</summary>
        public List<FacialExpression> BuildExpressions(IReadOnlyDictionary<string, int> blendShapeIndices)
        {
            var result = new List<FacialExpression>();
            if (_expressions == null)
            {
                return result;
            }

            for (int i = 0; i < _expressions.Length; i++)
            {
                ExpressionEntry entry = _expressions[i];
                if (entry == null || string.IsNullOrEmpty(entry.Name))
                {
                    continue;
                }

                var expression = new FacialExpression
                {
                    Hash = AnimationHash.Compute(entry.Name),
                    Name = entry.Name,
                };

                int count = System.Math.Min(
                    entry.BlendShapeNames?.Length ?? 0,
                    entry.Weights?.Length ?? 0);
                for (int k = 0; k < count; k++)
                {
                    string shapeName = entry.BlendShapeNames[k];
                    if (string.IsNullOrEmpty(shapeName) ||
                        blendShapeIndices == null ||
                        !blendShapeIndices.TryGetValue(shapeName, out int index))
                    {
                        continue;
                    }

                    expression.Set(index, entry.Weights[k]);
                }

                result.Add(expression);
            }

            return result;
        }

        /// <summary>构建 viseme 映射。</summary>
        public VisemeMap BuildVisemeMap(IReadOnlyDictionary<string, int> blendShapeIndices)
        {
            var map = new VisemeMap();
            if (_visemes == null)
            {
                return map;
            }

            for (int i = 0; i < _visemes.Length; i++)
            {
                VisemeEntry entry = _visemes[i];
                if (entry == null || string.IsNullOrEmpty(entry.BlendShapeName) ||
                    blendShapeIndices == null ||
                    !blendShapeIndices.TryGetValue(entry.BlendShapeName, out int index))
                {
                    continue;
                }

                map.Set(entry.Viseme, index, entry.Weight);
            }

            return map;
        }

        /// <summary>构建音频标注事件（按时间升序）。</summary>
        public List<VisemeEvent> BuildVisemeEvents()
        {
            var events = new List<VisemeEvent>();
            if (_annotations == null)
            {
                return events;
            }

            for (int i = 0; i < _annotations.Length; i++)
            {
                AnnotationEntry entry = _annotations[i];
                if (entry == null || entry.Time < 0f)
                {
                    continue;
                }

                events.Add(new VisemeEvent
                {
                    Time = entry.Time,
                    Viseme = entry.Viseme,
                    Weight = entry.Weight,
                });
            }

            events.Sort((a, b) => a.Time.CompareTo(b.Time));
            return events;
        }

        /// <summary>添加表情。</summary>
        public ExpressionEntry AddExpression(string name)
        {
            var entry = new ExpressionEntry { Name = name };
            var list = new List<ExpressionEntry>(_expressions ?? Array.Empty<ExpressionEntry>())
            {
                entry,
            };
            _expressions = list.ToArray();
            return entry;
        }

        /// <summary>移除表情。</summary>
        public bool RemoveExpression(int index)
        {
            if (_expressions == null || index < 0 || index >= _expressions.Length)
            {
                return false;
            }

            var list = new List<ExpressionEntry>(_expressions);
            list.RemoveAt(index);
            _expressions = list.ToArray();
            return true;
        }

        /// <summary>添加 viseme。</summary>
        public void AddViseme()
        {
            var list = new List<VisemeEntry>(_visemes ?? Array.Empty<VisemeEntry>())
            {
                new VisemeEntry(),
            };
            _visemes = list.ToArray();
        }

        /// <summary>添加标注。</summary>
        public void AddAnnotation()
        {
            var list = new List<AnnotationEntry>(_annotations ?? Array.Empty<AnnotationEntry>())
            {
                new AnnotationEntry(),
            };
            _annotations = list.ToArray();
        }

        /// <summary>校验配置，返回问题列表。</summary>
        public List<string> Validate()
        {
            var issues = new List<string>();
            if (string.IsNullOrEmpty(_rigName) || _rigName.Trim().Length == 0)
            {
                issues.Add("Rig 名称为空");
            }

            var names = new HashSet<string>(StringComparer.Ordinal);
            if (_expressions != null)
            {
                for (int i = 0; i < _expressions.Length; i++)
                {
                    ExpressionEntry entry = _expressions[i];
                    if (entry == null || string.IsNullOrEmpty(entry.Name))
                    {
                        issues.Add($"表达式 #{i} 名称为空");
                        continue;
                    }

                    if (!names.Add(entry.Name))
                    {
                        issues.Add($"表达式重名：{entry.Name}");
                    }

                    if ((entry.BlendShapeNames?.Length ?? 0) != (entry.Weights?.Length ?? 0))
                    {
                        issues.Add($"表达式 {entry.Name} 的通道名与权重数量不一致");
                    }
                }
            }

            var visemes = new HashSet<Viseme>();
            if (_visemes != null)
            {
                for (int i = 0; i < _visemes.Length; i++)
                {
                    VisemeEntry entry = _visemes[i];
                    if (entry == null)
                    {
                        continue;
                    }

                    if (string.IsNullOrEmpty(entry.BlendShapeName))
                    {
                        issues.Add($"viseme 项 #{i} 未指定 BlendShape");
                    }

                    if (entry.Weight < 0f || entry.Weight > 1f)
                    {
                        issues.Add($"viseme 项 #{i} 权重越界：{entry.Weight}");
                    }

                    if (!visemes.Add(entry.Viseme))
                    {
                        issues.Add($"viseme 重复配置：{entry.Viseme}");
                    }
                }
            }

            if (_annotations != null)
            {
                for (int i = 0; i < _annotations.Length; i++)
                {
                    AnnotationEntry entry = _annotations[i];
                    if (entry == null)
                    {
                        continue;
                    }

                    if (entry.Time < 0f)
                    {
                        issues.Add($"标注 #{i} 时间为负");
                    }

                    if (entry.Weight < 0f || entry.Weight > 1f)
                    {
                        issues.Add($"标注 #{i} 权重越界：{entry.Weight}");
                    }
                }
            }

            return issues;
        }
    }
}
