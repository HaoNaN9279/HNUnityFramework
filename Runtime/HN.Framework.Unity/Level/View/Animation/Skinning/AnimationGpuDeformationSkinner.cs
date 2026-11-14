using System.Collections.Generic;
using HN.Framework.Core.Level.Logic.Animation;
using HN.Framework.Core.Level.Logic.Animation.Additive;
using HN.Framework.Core.Level.Logic.Animation.Lod;
using HN.Framework.Core.Level.Logic.Animation.Skinning;
using UnityEngine;
using UnityEngine.Rendering;

namespace HN.Framework.Unity.Level.View.Animation.Skinning
{
    /// <summary>
    /// DQ 蒙皮的 GPU 路径（文档 05 路径 B/C）。
    /// <para>
    /// 每角色一组的 SoA 缓冲（rest 顶点 / 法线 / 骨骼索引 / 权重 / 双四元数）通过 Compute Shader 变形，
    /// 结果写入 <see cref="Positions"/>/<see cref="Normals"/> 图形缓冲，供渲染后端（BRG / DOTS Deformation /
    /// 自研间接绘制）直接消费。设备不支持 Compute 或档位超过 <see cref="MaxGpuLevel"/> 时回退 CPU DQ 蒙皮，
    /// 保证表现一致；<see cref="AnimationLodLevel.Culled"/> 直接跳过（逐角色剔除）。
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AnimationGpuDeformationSkinner : MonoBehaviour
    {
        [SerializeField]
        private ComputeShader _compute;

        [SerializeField]
        private SkinnedMeshRenderer _source;

        [SerializeField]
        private AnimationLodLevel _maxGpuLevel = AnimationLodLevel.Reduced;

        [SerializeField]
        private bool _readbackGpuResults;

        private Mesh _mesh;
        private MeshFilter _filter;
        private bool _ready;

        private int _vertexCount;
        private int _boneCount;
        private int _kernel;

        private GraphicsBuffer _restPositions;
        private GraphicsBuffer _restNormals;
        private GraphicsBuffer _boneIndices;
        private GraphicsBuffer _weights;
        private GraphicsBuffer _dualQuaternions;
        private GraphicsBuffer _outPositions;
        private GraphicsBuffer _outNormals;

        private Vector4[] _restPositionData;
        private Vector4[] _restNormalData;
        private Vector4[] _outPositionData;
        private Vector4[] _outNormalData;
        private uint[] _boneIndexData;
        private int[] _boneIndexIntData;
        private float[] _weightData;
        private float[] _rawWeightData;
        private float[] _maskedWeightData;
        private float[] _dualQuaternionData;
        private bool _weightsMasked;
        private bool[] _boneEnabled;

        private readonly List<AnimationVector> _restPositionsCpu = new List<AnimationVector>();
        private readonly List<AnimationVector> _restNormalsCpu = new List<AnimationVector>();
        private AnimationQuaternion[] _boneRotations = new AnimationQuaternion[0];
        private AnimationVector[] _boneTranslations = new AnimationVector[0];

        /// <summary>当前 LOD 档位。</summary>
        public AnimationLodLevel Level { get; private set; } = AnimationLodLevel.Full;

        /// <summary>骨骼 LOD（非空时按档位屏蔽被剔除骨骼的权重）。</summary>
        public AnimationSkeletonLod SkeletonLod { get; set; }

        /// <summary>是否已完成缓冲烘焙。</summary>
        public bool IsReady => _ready;

        /// <summary>设备是否支持 Compute Shader。</summary>
        public bool SupportsCompute => SystemInfo.supportsComputeShaders && _compute != null;

        /// <summary>已烘焙的顶点数。</summary>
        public int VertexCount => _vertexCount;

        /// <summary>已烘焙的骨骼数。</summary>
        public int BoneCount => _boneCount;

        /// <summary>变形后的顶点缓冲（GPU 路径）。</summary>
        public GraphicsBuffer Positions => _outPositions;

        /// <summary>变形后的法线缓冲（GPU 路径）。</summary>
        public GraphicsBuffer Normals => _outNormals;

        /// <summary>允许上 GPU 的最高档位。</summary>
        public AnimationLodLevel MaxGpuLevel
        {
            get { return _maxGpuLevel; }
            set { _maxGpuLevel = value; }
        }

        /// <summary>源渲染器。</summary>
        public SkinnedMeshRenderer Source
        {
            get { return _source; }
            set { _source = value; }
        }

        /// <summary>Compute Shader（为空时 Awake 尝试 Resources 加载）。</summary>
        public ComputeShader Compute
        {
            get { return _compute; }
            set { _compute = value; }
        }

        /// <summary>是否把结果读回网格（调试 / 非 BRG 渲染路径）。</summary>
        public bool ReadbackToMesh
        {
            get { return _readbackGpuResults; }
            set { _readbackGpuResults = value; }
        }

        /// <summary>设置 LOD 档位（由 <see cref="AnimationLodDriver"/> 或表现层调度驱动）。</summary>
        /// <param name="level">LOD 档位。</param>
        public void SetLod(AnimationLodLevel level)
        {
            Level = level;
        }

        private void Awake()
        {
            if (_source == null)
            {
                _source = GetComponent<SkinnedMeshRenderer>();
            }

            Bake();
        }

        /// <summary>
        /// 烘焙静态数据（rest 顶点、骨骼索引、权重）。源网格或骨骼变化后需重新调用。
        /// </summary>
        public void Bake()
        {
            Release();
            _ready = false;

            if (_source == null || _source.sharedMesh == null)
            {
                return;
            }

            _mesh = Instantiate(_source.sharedMesh);
            _mesh.name = _source.sharedMesh.name + " (DQ-GPU)";

            _filter = GetComponent<MeshFilter>();
            if (_filter == null)
            {
                _filter = gameObject.AddComponent<MeshFilter>();
            }

            _filter.sharedMesh = _mesh;

            if (_compute == null)
            {
                _compute = Resources.Load<ComputeShader>("AnimationDualQuaternionSkinning");
            }

            _vertexCount = _mesh.vertexCount;
            _boneCount = _source.bones.Length;
            if (_vertexCount == 0 || _boneCount == 0 || _compute == null)
            {
                return;
            }

            _kernel = _compute.FindKernel(AnimationGpuSkinning.SkinKernel);

            string pipelineTypeName = GraphicsSettings.currentRenderPipeline != null
                ? GraphicsSettings.currentRenderPipeline.GetType().Name
                : null;
            _compute.EnableKeyword(AnimationGpuSkinning.GetPipelineVariant(pipelineTypeName));

            Vector3[] vertices = _mesh.vertices;
            Vector3[] normals = _mesh.normals;
            BoneWeight[] boneWeights = _mesh.boneWeights;

            _restPositionData = new Vector4[_vertexCount];
            _restNormalData = new Vector4[_vertexCount];
            _outPositionData = new Vector4[_vertexCount];
            _outNormalData = new Vector4[_vertexCount];
            _boneIndexData = new uint[_vertexCount * AnimationGpuSkinning.IndicesPerVertex];
            _boneIndexIntData = new int[_vertexCount * AnimationGpuSkinning.IndicesPerVertex];
            _weightData = new float[_vertexCount * AnimationGpuSkinning.WeightsPerVertex];
            _maskedWeightData = new float[_vertexCount * AnimationGpuSkinning.WeightsPerVertex];
            _dualQuaternionData = new float[_boneCount * AnimationGpuSkinning.FloatsPerDualQuaternion];

            _restPositionsCpu.Clear();
            _restNormalsCpu.Clear();

            for (int i = 0; i < _vertexCount; i++)
            {
                Vector3 position = vertices[i];
                Vector3 normal = normals.Length > i ? normals[i] : Vector3.up;
                _restPositionData[i] = new Vector4(position.x, position.y, position.z, 1f);
                _restNormalData[i] = new Vector4(normal.x, normal.y, normal.z, 0f);
                _restPositionsCpu.Add(new AnimationVector(position.x, position.y, position.z));
                _restNormalsCpu.Add(new AnimationVector(normal.x, normal.y, normal.z));

                BoneWeight weight = boneWeights.Length > i ? boneWeights[i] : default;
                int baseIndex = i * AnimationGpuSkinning.InfluencesPerVertex;
                _boneIndexData[baseIndex] = (uint)weight.boneIndex0;
                _boneIndexData[baseIndex + 1] = (uint)weight.boneIndex1;
                _boneIndexData[baseIndex + 2] = (uint)weight.boneIndex2;
                _boneIndexData[baseIndex + 3] = (uint)weight.boneIndex3;
                _weightData[baseIndex] = weight.weight0;
                _weightData[baseIndex + 1] = weight.weight1;
                _weightData[baseIndex + 2] = weight.weight2;
                _weightData[baseIndex + 3] = weight.weight3;

                _boneIndexIntData[baseIndex] = weight.boneIndex0;
                _boneIndexIntData[baseIndex + 1] = weight.boneIndex1;
                _boneIndexIntData[baseIndex + 2] = weight.boneIndex2;
                _boneIndexIntData[baseIndex + 3] = weight.boneIndex3;
            }

            _rawWeightData = (float[])_weightData.Clone();
            _weightsMasked = false;

            _boneRotations = new AnimationQuaternion[_boneCount];
            _boneTranslations = new AnimationVector[_boneCount];

            CreateBuffers();
            _ready = true;
        }

        private void CreateBuffers()
        {
            _restPositions = new GraphicsBuffer(GraphicsBuffer.Target.Structured, _vertexCount, sizeof(float) * 4);
            _restNormals = new GraphicsBuffer(GraphicsBuffer.Target.Structured, _vertexCount, sizeof(float) * 4);
            _boneIndices = new GraphicsBuffer(GraphicsBuffer.Target.Structured,
                _vertexCount * AnimationGpuSkinning.IndicesPerVertex, sizeof(uint));
            _weights = new GraphicsBuffer(GraphicsBuffer.Target.Structured,
                _vertexCount * AnimationGpuSkinning.WeightsPerVertex, sizeof(float));
            _dualQuaternions = new GraphicsBuffer(GraphicsBuffer.Target.Structured,
                _boneCount * AnimationGpuSkinning.FloatsPerDualQuaternion, sizeof(float));
            _outPositions = new GraphicsBuffer(GraphicsBuffer.Target.Structured, _vertexCount, sizeof(float) * 4);
            _outNormals = new GraphicsBuffer(GraphicsBuffer.Target.Structured, _vertexCount, sizeof(float) * 4);

            _restPositions.SetData(_restPositionData);
            _restNormals.SetData(_restNormalData);
            _boneIndices.SetData(_boneIndexData);
            _weights.SetData(_weightData);

            _compute.SetInt("_VertexCount", _vertexCount);
            _compute.SetInt("_InfluenceCount", _vertexCount * AnimationGpuSkinning.InfluencesPerVertex);
            _compute.SetBuffer(_kernel, "_RestPositions", _restPositions);
            _compute.SetBuffer(_kernel, "_RestNormals", _restNormals);
            _compute.SetBuffer(_kernel, "_BoneIndices", _boneIndices);
            _compute.SetBuffer(_kernel, "_Weights", _weights);
            _compute.SetBuffer(_kernel, "_DualQuaternions", _dualQuaternions);
            _compute.SetBuffer(_kernel, "_OutPositions", _outPositions);
            _compute.SetBuffer(_kernel, "_OutNormals", _outNormals);
        }

        private void LateUpdate()
        {
            Apply();
        }

        /// <summary>
        /// 执行一帧变形（GPU 路径派发 Compute，或将 CPU 回退结果写回网格）。
        /// </summary>
        public void Apply()
        {
            if (!_ready)
            {
                return;
            }

            if (!AnimationGpuSkinning.ShouldDeform(Level, _maxGpuLevel, SupportsCompute))
            {
                if (AnimationGpuSkinning.ShouldFallbackToCpu(Level, _maxGpuLevel, SupportsCompute))
                {
                    SkinCpu();
                }

                return;
            }

            ApplySkeletonLod();
            CollectBoneTransforms();
            AnimationGpuSkinning.PackDualQuaternions(_boneRotations, _boneTranslations,
                _dualQuaternionData, _boneCount);
            _dualQuaternions.SetData(_dualQuaternionData);

            int groups = (_vertexCount + 63) / 64;
            _compute.Dispatch(_kernel, groups, 1, 1);

            if (_readbackGpuResults)
            {
                ReadbackGpuResults();
            }
        }

        /// <summary>
        /// 按骨骼 LOD 屏蔽被剔除骨骼的权重（Full 档恢复原始权重）。
        /// </summary>
        private void ApplySkeletonLod()
        {
            if (_rawWeightData == null || _maskedWeightData == null || _weights == null)
            {
                return;
            }

            bool restore = SkeletonLod == null
                || SkeletonLod.BoneCount != _boneCount
                || Level == AnimationLodLevel.Full;

            if (restore)
            {
                if (_weightsMasked)
                {
                    RestoreRawWeights();
                }

                return;
            }

            if (_boneEnabled == null || _boneEnabled.Length != _boneCount)
            {
                _boneEnabled = new bool[_boneCount];
            }

            for (int i = 0; i < _boneCount; i++)
            {
                _boneEnabled[i] = SkeletonLod.IsBoneEnabled(i, Level);
            }

            int masked = AnimationGpuSkinning.MaskDisabledBones(
                _boneIndexIntData,
                _rawWeightData,
                _boneEnabled,
                _vertexCount,
                _maskedWeightData);

            System.Array.Copy(_maskedWeightData, _weightData, _weightData.Length);
            _weights.SetData(_weightData);
            _weightsMasked = masked > 0;
        }

        private void RestoreRawWeights()
        {
            System.Array.Copy(_rawWeightData, _weightData, _weightData.Length);
            _weights.SetData(_weightData);
            _weightsMasked = false;
        }

        private void CollectBoneTransforms()
        {
            Transform[] bones = _source.bones;
            Matrix4x4[] bindposes = _source.sharedMesh.bindposes;

            for (int i = 0; i < _boneCount; i++)
            {
                if (bones[i] == null || bindposes.Length <= i)
                {
                    _boneRotations[i] = AnimationQuaternion.Identity;
                    _boneTranslations[i] = AnimationVector.Zero;
                    continue;
                }

                Matrix4x4 matrix = bones[i].localToWorldMatrix * bindposes[i];
                Quaternion rotation = matrix.rotation;
                Vector3 translation = matrix.GetColumn(3);

                _boneRotations[i] = new AnimationQuaternion(rotation.x, rotation.y, rotation.z, rotation.w);
                _boneTranslations[i] = new AnimationVector(translation.x, translation.y, translation.z);
            }
        }

        private void SkinCpu()
        {
            if (!_ready)
            {
                return;
            }

            CollectBoneTransforms();

            var positions = new AnimationVector[_vertexCount];
            var normals = new AnimationVector[_vertexCount];

            AnimationSkinner.SkinDualQuaternion(
                _restPositionsCpu.ToArray(),
                _restNormalsCpu.ToArray(),
                ToIntArray(_boneIndexData),
                ToDoubleArray(_weightData),
                AnimationGpuSkinning.InfluencesPerVertex,
                _boneRotations,
                _boneTranslations,
                positions,
                normals);

            var vertices = new Vector3[_vertexCount];
            var meshNormals = new Vector3[_vertexCount];
            for (int i = 0; i < _vertexCount; i++)
            {
                vertices[i] = new Vector3((float)positions[i].X, (float)positions[i].Y, (float)positions[i].Z);
                meshNormals[i] = new Vector3((float)normals[i].X, (float)normals[i].Y, (float)normals[i].Z);
            }

            _mesh.vertices = vertices;
            _mesh.normals = meshNormals;
        }

        private void ReadbackGpuResults()
        {
            _outPositions.GetData(_outPositionData);
            _outNormals.GetData(_outNormalData);

            var vertices = new Vector3[_vertexCount];
            var normals = new Vector3[_vertexCount];
            for (int i = 0; i < _vertexCount; i++)
            {
                vertices[i] = new Vector3(_outPositionData[i].x, _outPositionData[i].y, _outPositionData[i].z);
                normals[i] = new Vector3(_outNormalData[i].x, _outNormalData[i].y, _outNormalData[i].z);
            }

            _mesh.vertices = vertices;
            _mesh.normals = normals;
        }

        private static int[] ToIntArray(uint[] values)
        {
            var result = new int[values.Length];
            for (int i = 0; i < values.Length; i++)
            {
                result[i] = (int)values[i];
            }

            return result;
        }

        private static double[] ToDoubleArray(float[] values)
        {
            var result = new double[values.Length];
            for (int i = 0; i < values.Length; i++)
            {
                result[i] = values[i];
            }

            return result;
        }

        /// <summary>
        /// 释放动态网格与图形缓冲。
        /// </summary>
        public void Release()
        {
            if (_mesh != null)
            {
                DestroyImmediate(_mesh);
                _mesh = null;
            }

            _restPositions?.Release();
            _restNormals?.Release();
            _boneIndices?.Release();
            _weights?.Release();
            _dualQuaternions?.Release();
            _outPositions?.Release();
            _outNormals?.Release();

            _restPositions = null;
            _restNormals = null;
            _boneIndices = null;
            _weights = null;
            _dualQuaternions = null;
            _outPositions = null;
            _outNormals = null;
            _ready = false;
        }

        private void OnDestroy()
        {
            Release();
        }
    }
}
