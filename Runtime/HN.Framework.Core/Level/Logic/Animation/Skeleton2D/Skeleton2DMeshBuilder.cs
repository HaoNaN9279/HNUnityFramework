using System;
using System.Collections.Generic;

namespace HN.Framework.Core.Level.Logic.Animation.Skeleton2D
{
    /// <summary>
    /// 2D 网格渲染输出（三角形列表，顶点在 XY 平面）。
    /// </summary>
    public sealed class Skeleton2DMeshOutput
    {
        /// <summary>顶点位置。</summary>
        public AnimationVector[] Vertices = Array.Empty<AnimationVector>();

        /// <summary>三角形索引（每 3 个构成一个三角形）。</summary>
        public int[] Indices = Array.Empty<int>();

        /// <summary>顶点数。</summary>
        public int VertexCount
        {
            get { return Vertices.Length; }
        }
    }

    /// <summary>
    /// 2D 骨骼网格构建（文档 06）：按 slot 的 DrawOrder 输出蒙皮后的三角形列表。
    /// </summary>
    /// <remarks>
    /// 附件顶点最多受 4 根骨骼影响，权重按骨骼世界位置/旋转做一次 2D 仿射蒙皮。
    /// 只处理 XY 平面（Z 恒为 0）；渲染层的材质/剔除由表现层负责。
    /// </remarks>
    public static class Skeleton2DMeshBuilder
    {
        /// <summary>
        /// 构建网格。
        /// </summary>
        /// <param name="data">骨骼数据。</param>
        /// <param name="worldX">骨骼世界 X（长度 ≥ 骨骼数）。</param>
        /// <param name="worldY">骨骼世界 Y。</param>
        /// <param name="worldRotation">骨骼世界旋转（弧度）。</param>
        public static Skeleton2DMeshOutput Build(Skeleton2DData data, double[] worldX, double[] worldY, double[] worldRotation)
        {
            var output = new Skeleton2DMeshOutput();
            if (data == null || worldX == null || worldY == null || worldRotation == null)
            {
                return output;
            }

            var slots = new List<Skeleton2DSlot>(data.Slots);
            slots.Sort((a, b) => a.DrawOrder.CompareTo(b.DrawOrder));

            var vertices = new List<AnimationVector>(64);
            var indices = new List<int>(96);

            for (int s = 0; s < slots.Count; s++)
            {
                Skeleton2DSlot slot = slots[s];
                if (slot.AttachmentIndex < 0 || slot.AttachmentIndex >= data.Attachments.Count)
                {
                    continue;
                }

                Skeleton2DMeshAttachment attachment = data.Attachments[slot.AttachmentIndex];
                if (attachment == null || attachment.VertexCount <= 0)
                {
                    continue;
                }

                int baseIndex = vertices.Count;
                int vertexCount = attachment.VertexCount;
                for (int v = 0; v < vertexCount; v++)
                {
                    double localX = v * 2 < attachment.Vertices.Length ? attachment.Vertices[v * 2] : 0d;
                    double localY = v * 2 + 1 < attachment.Vertices.Length ? attachment.Vertices[v * 2 + 1] : 0d;
                    vertices.Add(SkinVertex(attachment, v, localX, localY, worldX, worldY, worldRotation));
                }

                for (int v = 0; v + 2 < vertexCount; v += 3)
                {
                    indices.Add(baseIndex + v);
                    indices.Add(baseIndex + v + 1);
                    indices.Add(baseIndex + v + 2);
                }
            }

            output.Vertices = vertices.ToArray();
            output.Indices = indices.ToArray();
            return output;
        }

        private static AnimationVector SkinVertex(
            Skeleton2DMeshAttachment attachment,
            int vertexIndex,
            double localX,
            double localY,
            double[] worldX,
            double[] worldY,
            double[] worldRotation)
        {
            AnimationVector accumulated = AnimationVector.Zero;
            double totalWeight = 0d;
            int start = vertexIndex * 4;

            for (int i = 0; i < 4; i++)
            {
                int influence = start + i;
                if (attachment.Bones == null || attachment.Weights == null
                    || influence >= attachment.Bones.Length || influence >= attachment.Weights.Length)
                {
                    break;
                }

                int bone = attachment.Bones[influence];
                double weight = attachment.Weights[influence];
                if (bone < 0 || bone >= worldX.Length || bone >= worldY.Length || bone >= worldRotation.Length || weight <= 0d)
                {
                    continue;
                }

                double cos = Math.Cos(worldRotation[bone]);
                double sin = Math.Sin(worldRotation[bone]);
                accumulated += new AnimationVector(
                    worldX[bone] + localX * cos - localY * sin,
                    worldY[bone] + localX * sin + localY * cos,
                    0d) * weight;
                totalWeight += weight;
            }

            if (totalWeight <= 1e-9d)
            {
                return new AnimationVector(localX, localY, 0d);
            }

            return accumulated * (1d / totalWeight);
        }
    }
}
