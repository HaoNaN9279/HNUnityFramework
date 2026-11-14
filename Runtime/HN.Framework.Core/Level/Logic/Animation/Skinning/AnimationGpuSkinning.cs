using System;
using HN.Framework.Core.Level.Logic.Animation.Additive;

namespace HN.Framework.Core.Level.Logic.Animation.Skinning
{
    /// <summary>
    /// GPU 蒙皮（双四元数）的共享约定：缓冲布局、双四元数打包、LOD 分流与渲染管线变体。
    /// <para>
    /// 布局与 Compute kernel 严格对应（见 <c>Runtime/HN.Framework.Unity/Level/View/Animation/Skinning/Shaders/AnimationDualQuaternionSkinning.compute</c>）：
    /// 每顶点 4 影响（索引 + 权重），每骨骼 8 个 float 的双四元数（实部 xyzw + 对偶部 xyzw）。
    /// </para>
    /// </summary>
    public static class AnimationGpuSkinning
    {
        /// <summary>每顶点影响数上限。</summary>
        public const int InfluencesPerVertex = 4;

        /// <summary>每顶点骨骼索引槽位数。</summary>
        public const int IndicesPerVertex = InfluencesPerVertex;

        /// <summary>每顶点权重槽位数。</summary>
        public const int WeightsPerVertex = InfluencesPerVertex;

        /// <summary>每骨骼双四元数的 float 数量（实部 4 + 对偶部 4）。</summary>
        public const int FloatsPerDualQuaternion = 8;

        /// <summary>Compute kernel 名称。</summary>
        public const string SkinKernel = "SkinVertices";

        /// <summary>Compute 线程组大小（与 .compute 中的 [numthreads] 一致）。</summary>
        public const int ThreadGroupSize = 64;

        /// <summary>URP 变体关键字（渲染管线适配，文档 05 路径 B）。</summary>
        public const string UrpPipelineKeyword = "HN_PIPELINE_URP";

        /// <summary>HDRP 变体关键字。</summary>
        public const string HdrpPipelineKeyword = "HN_PIPELINE_HDRP";

        /// <summary>内置管线关键字。</summary>
        public const string BuiltinPipelineKeyword = "HN_PIPELINE_BUILTIN";

        /// <summary>
        /// 当前档位是否走 GPU 变形：设备支持 Compute、档位不高于上限且未被剔除。
        /// </summary>
        /// <param name="level">当前档位。</param>
        /// <param name="maxGpuLevel">允许上 GPU 的最高档位。</param>
        /// <param name="supportsCompute">设备是否支持 Compute Shader。</param>
        /// <returns>是否派发 GPU 变形。</returns>
        public static bool ShouldDeform(AnimationLodLevel level, AnimationLodLevel maxGpuLevel, bool supportsCompute)
        {
            return supportsCompute && level != AnimationLodLevel.Culled && level <= maxGpuLevel;
        }

        /// <summary>
        /// 当前档位是否回退 CPU 蒙皮：档位未剔除但 GPU 不可用（设备不支持、档位超过上限或未烘焙）。
        /// </summary>
        /// <param name="level">当前档位。</param>
        /// <param name="maxGpuLevel">允许上 GPU 的最高档位。</param>
        /// <param name="supportsCompute">设备是否支持 Compute Shader。</param>
        /// <returns>是否回退 CPU。</returns>
        public static bool ShouldFallbackToCpu(AnimationLodLevel level, AnimationLodLevel maxGpuLevel, bool supportsCompute)
        {
            return level != AnimationLodLevel.Culled && !ShouldDeform(level, maxGpuLevel, supportsCompute);
        }

        /// <summary>
        /// 计算 Compute 派发的线程组数量。
        /// </summary>
        /// <param name="vertexCount">顶点数。</param>
        /// <returns>线程组数量（顶点数为 0 时返回 0）。</returns>
        public static int GetDispatchGroups(int vertexCount)
        {
            if (vertexCount <= 0)
            {
                return 0;
            }

            return (vertexCount + ThreadGroupSize - 1) / ThreadGroupSize;
        }

        /// <summary>
        /// 把骨骼旋转/平移打包成双四元数 SoA（每骨骼 8 个 float）。
        /// </summary>
        /// <param name="rotations">骨骼旋转。</param>
        /// <param name="translations">骨骼平移。</param>
        /// <param name="destination">目标数组，长度至少 <c>count * 8</c>。</param>
        /// <param name="count">骨骼数量。</param>
        /// <returns>是否成功写入。</returns>
        public static bool PackDualQuaternions(
            AnimationQuaternion[] rotations,
            AnimationVector[] translations,
            float[] destination,
            int count)
        {
            if (rotations == null || translations == null || destination == null)
            {
                return false;
            }

            if (count < 0 || rotations.Length < count || translations.Length < count
                || destination.Length < count * FloatsPerDualQuaternion)
            {
                return false;
            }

            for (int i = 0; i < count; i++)
            {
                AnimationDualQuaternion dualQuaternion = AnimationDualQuaternion.FromRotationTranslation(
                    rotations[i],
                    translations[i]);

                int offset = i * FloatsPerDualQuaternion;
                destination[offset] = (float)dualQuaternion.Real.X;
                destination[offset + 1] = (float)dualQuaternion.Real.Y;
                destination[offset + 2] = (float)dualQuaternion.Real.Z;
                destination[offset + 3] = (float)dualQuaternion.Real.W;
                destination[offset + 4] = (float)dualQuaternion.Dual.X;
                destination[offset + 5] = (float)dualQuaternion.Dual.Y;
                destination[offset + 6] = (float)dualQuaternion.Dual.Z;
                destination[offset + 7] = (float)dualQuaternion.Dual.W;
            }

            return true;
        }

        /// <summary>
        /// 把 Unity 的骨骼权重写入 SoA 缓冲（索引与权重各 4 槽，权重归一化，零权重槽索引置 0、权重 0）。
        /// </summary>
        /// <param name="boneIndex0">骨骼索引 0。</param>
        /// <param name="boneIndex1">骨骼索引 1。</param>
        /// <param name="boneIndex2">骨骼索引 2。</param>
        /// <param name="boneIndex3">骨骼索引 3。</param>
        /// <param name="weight0">权重 0。</param>
        /// <param name="weight1">权重 1。</param>
        /// <param name="weight2">权重 2。</param>
        /// <param name="weight3">权重 3。</param>
        /// <param name="indices">索引缓冲。</param>
        /// <param name="weights">权重缓冲。</param>
        /// <param name="vertexIndex">顶点索引。</param>
        /// <returns>归一化后的有效影响数。</returns>
        public static int WriteVertexInfluences(
            int boneIndex0,
            int boneIndex1,
            int boneIndex2,
            int boneIndex3,
            float weight0,
            float weight1,
            float weight2,
            float weight3,
            int[] indices,
            float[] weights,
            int vertexIndex)
        {
            if (indices == null || weights == null || vertexIndex < 0)
            {
                return 0;
            }

            int offset = vertexIndex * InfluencesPerVertex;
            if (offset + InfluencesPerVertex > indices.Length || offset + InfluencesPerVertex > weights.Length)
            {
                return 0;
            }

            double total = weight0 + weight1 + weight2 + weight3;
            if (total <= 0d)
            {
                for (int i = 0; i < InfluencesPerVertex; i++)
                {
                    indices[offset + i] = 0;
                    weights[offset + i] = 0f;
                }

                return 0;
            }

            indices[offset] = boneIndex0;
            indices[offset + 1] = boneIndex1;
            indices[offset + 2] = boneIndex2;
            indices[offset + 3] = boneIndex3;
            weights[offset] = (float)(weight0 / total);
            weights[offset + 1] = (float)(weight1 / total);
            weights[offset + 2] = (float)(weight2 / total);
            weights[offset + 3] = (float)(weight3 / total);

            int influenceCount = 0;
            if (weight0 > 0f)
            {
                influenceCount++;
            }

            if (weight1 > 0f)
            {
                influenceCount++;
            }

            if (weight2 > 0f)
            {
                influenceCount++;
            }

            if (weight3 > 0f)
            {
                influenceCount++;
            }

            return influenceCount;
        }

        /// <summary>
        /// 按骨骼 LOD 屏蔽被剔除骨骼的权重并重新归一（文档 04 骨骼 LOD 在 GPU 路径的落地）。
        /// <para>
        /// 被剔除骨骼的影响置 0；若某顶点全部影响都被剔除（只剩末端骨骼驱动），保留第一个有效影响并置 1，
        /// 避免顶点塌陷到原点。输出写入 <paramref name="outputWeights"/>，与 <paramref name="weights"/> 同布局。
        /// </para>
        /// </summary>
        /// <param name="indices">骨骼索引缓冲（每顶点 4 槽）。</param>
        /// <param name="weights">原始权重缓冲（每顶点 4 槽）。</param>
        /// <param name="boneEnabled">每骨骼是否启用，按 <see cref="AnimationSkeletonLod"/> 求得。</param>
        /// <param name="vertexCount">顶点数。</param>
        /// <param name="outputWeights">输出权重缓冲。</param>
        /// <returns>被屏蔽的影响数量。</returns>
        public static int MaskDisabledBones(
            int[] indices,
            float[] weights,
            bool[] boneEnabled,
            int vertexCount,
            float[] outputWeights)
        {
            if (indices == null || weights == null || boneEnabled == null || outputWeights == null
                || vertexCount < 0)
            {
                return 0;
            }

            int masked = 0;
            for (int vertex = 0; vertex < vertexCount; vertex++)
            {
                int offset = vertex * InfluencesPerVertex;
                if (offset + InfluencesPerVertex > indices.Length
                    || offset + InfluencesPerVertex > weights.Length
                    || offset + InfluencesPerVertex > outputWeights.Length)
                {
                    break;
                }

                double total = 0d;
                int firstValid = -1;
                int firstNonZero = -1;
                for (int i = 0; i < InfluencesPerVertex; i++)
                {
                    int bone = indices[offset + i];
                    float weight = weights[offset + i];
                    bool enabled = bone >= 0 && bone < boneEnabled.Length && boneEnabled[bone];

                    outputWeights[offset + i] = enabled ? weight : 0f;
                    if (!enabled && weight > 0f)
                    {
                        masked++;
                    }

                    if (weight > 0f && firstNonZero < 0)
                    {
                        firstNonZero = i;
                    }

                    if (enabled && weight > 0f && firstValid < 0)
                    {
                        firstValid = i;
                    }

                    total += outputWeights[offset + i];
                }

                if (total > 1e-9d)
                {
                    float inverse = (float)(1d / total);
                    for (int i = 0; i < InfluencesPerVertex; i++)
                    {
                        outputWeights[offset + i] *= inverse;
                    }

                    continue;
                }

                for (int i = 0; i < InfluencesPerVertex; i++)
                {
                    outputWeights[offset + i] = 0f;
                }

                if (firstValid >= 0)
                {
                    outputWeights[offset + firstValid] = 1f;
                }
                else if (firstNonZero >= 0)
                {
                    // 该顶点只剩被剔除骨骼驱动：退化为单骨骼刚性，避免塌陷到原点
                    outputWeights[offset + firstNonZero] = 1f;
                }
            }

            return masked;
        }

        /// <summary>
        /// 由当前渲染管线的资产类型名判定变体关键字（URP / HDRP / 内置）。
        /// </summary>
        /// <param name="renderPipelineAssetTypeName">`GraphicsSettings.currentRenderPipeline` 的类型名，可为空。</param>
        /// <returns>对应的关键字。</returns>
        public static string GetPipelineVariant(string renderPipelineAssetTypeName)
        {
            if (string.IsNullOrEmpty(renderPipelineAssetTypeName))
            {
                return BuiltinPipelineKeyword;
            }

            if (renderPipelineAssetTypeName.IndexOf("HDRenderPipeline", StringComparison.Ordinal) >= 0
                || renderPipelineAssetTypeName.IndexOf("HighDefinition", StringComparison.Ordinal) >= 0)
            {
                return HdrpPipelineKeyword;
            }

            if (renderPipelineAssetTypeName.IndexOf("UniversalRenderPipeline", StringComparison.Ordinal) >= 0
                || renderPipelineAssetTypeName.IndexOf("Universal", StringComparison.Ordinal) >= 0)
            {
                return UrpPipelineKeyword;
            }

            return BuiltinPipelineKeyword;
        }
    }
}
