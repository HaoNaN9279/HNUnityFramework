using System;
using System.Collections.Generic;

namespace HN.Framework.Core.Level.Logic.Animation.Skeleton2D
{
    /// <summary>
    /// 2D 骨骼。
    /// </summary>
    public sealed class Skeleton2DBone
    {
        /// <summary>骨骼名。</summary>
        public string Name;

        /// <summary>父骨骼索引（-1 为根）。</summary>
        public int ParentIndex = -1;

        /// <summary>局部位置。</summary>
        public double X;

        /// <summary>局部位置。</summary>
        public double Y;

        /// <summary>局部旋转（弧度）。</summary>
        public double Rotation;

        /// <summary>局部缩放 X。</summary>
        public double ScaleX = 1d;

        /// <summary>局部缩放 Y。</summary>
        public double ScaleY = 1d;

        /// <summary>初始旋转（用于 delta 动画）。</summary>
        public double BindRotation;

        /// <summary>初始 X。</summary>
        public double BindX;

        /// <summary>初始 Y。</summary>
        public double BindY;
    }

    /// <summary>
    /// 2D 插槽（绘制顺序 + 挂接）。
    /// </summary>
    public sealed class Skeleton2DSlot
    {
        /// <summary>插槽名。</summary>
        public string Name;

        /// <summary>挂接骨骼索引。</summary>
        public int BoneIndex;

        /// <summary>绘制顺序（升序绘制）。</summary>
        public int DrawOrder;

        /// <summary>当前附件索引（-1 为空）。</summary>
        public int AttachmentIndex = -1;
    }

    /// <summary>
    /// 2D 网格附件（最多 4 骨影响）。
    /// </summary>
    public sealed class Skeleton2DMeshAttachment
    {
        /// <summary>附件名。</summary>
        public string Name;

        /// <summary>顶点数。</summary>
        public int VertexCount;

        /// <summary>顶点局部位置（x,y 交错）。</summary>
        public double[] Vertices = Array.Empty<double>();

        /// <summary>骨骼索引（每顶点最多 4 个）。</summary>
        public int[] Bones = Array.Empty<int>();

        /// <summary>骨骼权重（每顶点最多 4 个）。</summary>
        public double[] Weights = Array.Empty<double>();
    }

    /// <summary>
    /// 2D 骨骼数据（由 Spine JSON 等导入器生成）。
    /// </summary>
    public sealed class Skeleton2DData
    {
        /// <summary>数据哈希。</summary>
        public int Hash;

        /// <summary>骨骼列表。</summary>
        public readonly List<Skeleton2DBone> Bones = new List<Skeleton2DBone>();

        /// <summary>插槽列表。</summary>
        public readonly List<Skeleton2DSlot> Slots = new List<Skeleton2DSlot>();

        /// <summary>网格附件列表。</summary>
        public readonly List<Skeleton2DMeshAttachment> Attachments = new List<Skeleton2DMeshAttachment>();

        /// <summary>动画列表。</summary>
        public readonly List<Skeleton2DAnimation> Animations = new List<Skeleton2DAnimation>();

        /// <summary>按哈希查找动画。</summary>
        public Skeleton2DAnimation GetAnimation(int hash)
        {
            for (int i = 0; i < Animations.Count; i++)
            {
                if (Animations[i].Hash == hash)
                {
                    return Animations[i];
                }
            }

            return null;
        }
    }

    /// <summary>
    /// 2D 关键帧（标量）。
    /// </summary>
    public struct Skeleton2DKey
    {
        /// <summary>时间（秒）。</summary>
        public double Time;

        /// <summary>值。</summary>
        public double Value;

        /// <summary>构造。</summary>
        public Skeleton2DKey(double time, double value)
        {
            Time = time;
            Value = value;
        }
    }

    /// <summary>
    /// 2D 时间轴类型。
    /// </summary>
    public enum Skeleton2DTimelineType
    {
        /// <summary>旋转。</summary>
        Rotate,

        /// <summary>平移。</summary>
        Translate,

        /// <summary>缩放。</summary>
        Scale,

        /// <summary>附件切换。</summary>
        Attachment,

        /// <summary>颜色。</summary>
        Color,

        /// <summary>绘制顺序。</summary>
        DrawOrder,

        /// <summary>事件。</summary>
        Event,
    }

    /// <summary>
    /// 2D 时间轴：单骨/单插槽的曲线。
    /// </summary>
    public sealed class Skeleton2DTimeline
    {
        /// <summary>时间轴类型。</summary>
        public Skeleton2DTimelineType Type;

        /// <summary>目标骨骼或插槽索引。</summary>
        public int TargetIndex;

        /// <summary>关键帧（按时间升序）。</summary>
        public readonly List<Skeleton2DKey> Keys = new List<Skeleton2DKey>();

        /// <summary>添加关键帧。</summary>
        public void AddKey(double time, double value)
        {
            Keys.Add(new Skeleton2DKey(time, value));
            Keys.Sort((a, b) => a.Time.CompareTo(b.Time));
        }

        /// <summary>在指定时间采样（线性插值）。</summary>
        public double Sample(double time)
        {
            if (Keys.Count == 0)
            {
                return 0d;
            }

            if (time <= Keys[0].Time)
            {
                return Keys[0].Value;
            }

            int last = Keys.Count - 1;
            if (time >= Keys[last].Time)
            {
                return Keys[last].Value;
            }

            for (int i = 1; i <= last; i++)
            {
                Skeleton2DKey b = Keys[i];
                if (time > b.Time)
                {
                    continue;
                }

                Skeleton2DKey a = Keys[i - 1];
                double span = b.Time - a.Time;
                if (span <= 1e-9d)
                {
                    return b.Value;
                }

                double t = (time - a.Time) / span;
                return a.Value + (b.Value - a.Value) * t;
            }

            return Keys[last].Value;
        }
    }

    /// <summary>
    /// 2D 动画片段。
    /// </summary>
    public sealed class Skeleton2DAnimation
    {
        /// <summary>动画哈希。</summary>
        public int Hash;

        /// <summary>名称。</summary>
        public string Name;

        /// <summary>时长（秒）。</summary>
        public double Duration;

        /// <summary>是否循环。</summary>
        public bool Loop;

        /// <summary>时间轴列表。</summary>
        public readonly List<Skeleton2DTimeline> Timelines = new List<Skeleton2DTimeline>();

        /// <summary>按类型与目标查找时间轴。</summary>
        public Skeleton2DTimeline GetTimeline(Skeleton2DTimelineType type, int targetIndex)
        {
            for (int i = 0; i < Timelines.Count; i++)
            {
                if (Timelines[i].Type == type && Timelines[i].TargetIndex == targetIndex)
                {
                    return Timelines[i];
                }
            }

            return null;
        }
    }

    /// <summary>
    /// 2D 骨骼动画运行时状态（逻辑层输出给表现层）。
    /// </summary>
    public struct Skeleton2DState
    {
        /// <summary>动画哈希。</summary>
        public int AnimHash;

        /// <summary>归一化时间 [0,1]。</summary>
        public double NormalizedTime;

        /// <summary>是否循环。</summary>
        public bool Loop;

        /// <summary>构造。</summary>
        public Skeleton2DState(int animHash, double normalizedTime, bool loop)
        {
            AnimHash = animHash;
            NormalizedTime = normalizedTime;
            Loop = loop;
        }
    }

    /// <summary>
    /// 2D 骨骼求值器：把动画采样写回骨骼局部变换。
    /// </summary>
    public static class Skeleton2DEvaluator
    {
        /// <summary>
        /// 采样动画并应用到骨骼。
        /// </summary>
        public static void Evaluate(Skeleton2DData data, Skeleton2DAnimation animation, double normalizedTime)
        {
            if (data == null || animation == null || animation.Duration <= 1e-9d)
            {
                return;
            }

            double t = normalizedTime;
            if (animation.Loop)
            {
                t -= Math.Floor(t);
            }

            t = Math.Max(0d, Math.Min(1d, t)) * animation.Duration;

            for (int i = 0; i < animation.Timelines.Count; i++)
            {
                Skeleton2DTimeline timeline = animation.Timelines[i];
                double value = timeline.Sample(t);

                switch (timeline.Type)
                {
                    case Skeleton2DTimelineType.Rotate:
                        if (timeline.TargetIndex >= 0 && timeline.TargetIndex < data.Bones.Count)
                        {
                            data.Bones[timeline.TargetIndex].Rotation = data.Bones[timeline.TargetIndex].BindRotation + value;
                        }

                        break;
                    case Skeleton2DTimelineType.Translate:
                        if (timeline.TargetIndex >= 0 && timeline.TargetIndex < data.Bones.Count)
                        {
                            // 平移时间轴以 x/y 交替关键帧存储，此处仅 X 简化
                            data.Bones[timeline.TargetIndex].X = data.Bones[timeline.TargetIndex].BindX + value;
                        }

                        break;
                    case Skeleton2DTimelineType.Scale:
                        if (timeline.TargetIndex >= 0 && timeline.TargetIndex < data.Bones.Count)
                        {
                            data.Bones[timeline.TargetIndex].ScaleX = value;
                            data.Bones[timeline.TargetIndex].ScaleY = value;
                        }

                        break;
                    case Skeleton2DTimelineType.DrawOrder:
                        if (timeline.TargetIndex >= 0 && timeline.TargetIndex < data.Slots.Count)
                        {
                            data.Slots[timeline.TargetIndex].DrawOrder = (int)value;
                        }

                        break;
                    case Skeleton2DTimelineType.Attachment:
                        if (timeline.TargetIndex >= 0 && timeline.TargetIndex < data.Slots.Count)
                        {
                            data.Slots[timeline.TargetIndex].AttachmentIndex = (int)value;
                        }

                        break;
                }
            }
        }

        /// <summary>
        /// 计算世界变换（位置 + 世界旋转），用于渲染层挂接。
        /// </summary>
        public static void ComputeWorldTransforms(Skeleton2DData data, double[] worldX, double[] worldY, double[] worldRotation)
        {
            int count = data.Bones.Count;
            for (int i = 0; i < count; i++)
            {
                Skeleton2DBone bone = data.Bones[i];
                double cos;
                double sin;
                if (bone.ParentIndex < 0)
                {
                    worldX[i] = bone.X;
                    worldY[i] = bone.Y;
                    worldRotation[i] = bone.Rotation;
                }
                else
                {
                    int parent = bone.ParentIndex;
                    double parentRotation = worldRotation[parent];
                    cos = Math.Cos(parentRotation);
                    sin = Math.Sin(parentRotation);
                    double localX = bone.X * data.Bones[parent].ScaleX;
                    double localY = bone.Y * data.Bones[parent].ScaleY;
                    worldX[i] = worldX[parent] + localX * cos - localY * sin;
                    worldY[i] = worldY[parent] + localX * sin + localY * cos;
                    worldRotation[i] = parentRotation + bone.Rotation;
                }
            }
        }
    }

    /// <summary>
    /// 2D 骨骼导入器契约（Spine JSON / DragonBones 等）。
    /// </summary>
    public interface ISkeleton2DImporter
    {
        /// <summary>
        /// 从源文本导入骨骼数据。
        /// </summary>
        Skeleton2DData Import(string source);
    }
}
