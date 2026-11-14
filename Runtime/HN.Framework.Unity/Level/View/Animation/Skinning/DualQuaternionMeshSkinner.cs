using HN.Framework.Core.Level.Logic.Animation;
using HN.Framework.Core.Level.Logic.Animation.Additive;
using HN.Framework.Core.Level.Logic.Animation.Skinning;
using UnityEngine;

namespace HN.Framework.Unity.Level.View.Animation.Skinning
{
    /// <summary>
    /// 自研 DQ（对偶四元数）蒙皮：Unity 内置 <see cref="SkinnedMeshRenderer"/> 仅支持 LBS，
    /// 需要 DQ 时用本组件把蒙皮结果直接写回 <see cref="Mesh"/>（文档 05 路径 B/C 的 CPU 版本）。
    /// </summary>
    /// <remarks>
    /// 顶点影响上限 4（与 <see cref="AnimationSkinner.MaxInfluences"/> 一致）。
    /// 大顶点数场景应改走 Compute Shader；本实现用于中等顶点数与降级路径。
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class DualQuaternionMeshSkinner : MonoBehaviour
    {
        private const int MaxInfluences = AnimationSkinner.MaxInfluences;

        [SerializeField]
        private SkinnedMeshRenderer _source;

        [SerializeField]
        private bool _useDualQuaternion = true;

        private Mesh _mesh;
        private Vector3[] _restVertices;
        private Vector3[] _restNormals;
        private Matrix4x4[] _bindposes;
        private Transform[] _bones;
        private int[] _boneIndices;
        private double[] _weights;
        private AnimationVector[] _restPositions;
        private AnimationVector[] _restNormalsBuffer;
        private AnimationVector[] _positions;
        private AnimationVector[] _normals;
        private AnimationQuaternion[] _rotations;
        private AnimationVector[] _translations;
        private Vector3[] _outputVertices;
        private Vector3[] _outputNormals;
        private bool _ready;

        /// <summary>是否使用 DQ（否则走 LBS 对比路径）。</summary>
        public bool UseDualQuaternion
        {
            get { return _useDualQuaternion; }
            set { _useDualQuaternion = value; }
        }

        /// <summary>源渲染器。</summary>
        public SkinnedMeshRenderer Source
        {
            get { return _source; }
            set { _source = value; }
        }

        /// <summary>顶点数。</summary>
        public int VertexCount
        {
            get { return _restVertices != null ? _restVertices.Length : 0; }
        }

        /// <summary>
        /// 缓存网格与骨骼数据。须在 <see cref="SkinnedMeshRenderer.sharedMesh"/> 变化后重新调用。
        /// </summary>
        public void Bake()
        {
            if (_source == null)
            {
                _source = GetComponent<SkinnedMeshRenderer>();
            }

            if (_source == null || _source.sharedMesh == null)
            {
                _ready = false;
                return;
            }

            _mesh = Instantiate(_source.sharedMesh);
            _mesh.name = _source.sharedMesh.name + " (DQ)";
            MeshFilter filter = GetComponent<MeshFilter>();
            if (filter == null)
            {
                filter = gameObject.AddComponent<MeshFilter>();
            }

            filter.sharedMesh = _mesh;
            _source.enabled = false;

            _restVertices = _mesh.vertices;
            _restNormals = _mesh.normals;
            _bindposes = _mesh.bindposes;
            _bones = _source.bones;

            int vertexCount = _restVertices.Length;
            BoneWeight[] boneWeights = _mesh.boneWeights;

            _boneIndices = new int[vertexCount * MaxInfluences];
            _weights = new double[vertexCount * MaxInfluences];
            for (int v = 0; v < vertexCount; v++)
            {
                BoneWeight weight = v < boneWeights.Length ? boneWeights[v] : new BoneWeight();
                int start = v * MaxInfluences;
                _boneIndices[start] = weight.boneIndex0;
                _boneIndices[start + 1] = weight.boneIndex1;
                _boneIndices[start + 2] = weight.boneIndex2;
                _boneIndices[start + 3] = weight.boneIndex3;
                _weights[start] = weight.weight0;
                _weights[start + 1] = weight.weight1;
                _weights[start + 2] = weight.weight2;
                _weights[start + 3] = weight.weight3;
            }

            _restPositions = new AnimationVector[vertexCount];
            _restNormalsBuffer = new AnimationVector[vertexCount];
            for (int v = 0; v < vertexCount; v++)
            {
                _restPositions[v] = ToAnimationVector(_restVertices[v]);
                _restNormalsBuffer[v] = ToAnimationVector(_restNormals.Length > v ? _restNormals[v] : Vector3.up);
            }

            _positions = new AnimationVector[vertexCount];
            _normals = new AnimationVector[vertexCount];
            _outputVertices = new Vector3[vertexCount];
            _outputNormals = new Vector3[vertexCount];
            _rotations = new AnimationQuaternion[_bones.Length];
            _translations = new AnimationVector[_bones.Length];

            _ready = true;
        }

        private void LateUpdate()
        {
            if (ExternallyDriven)
            {
                return;
            }

            Apply();
        }

        /// <summary>是否由外部驱动（由 <see cref="AnimationDeformationDriver"/> 开启，避免重复蒙皮）。</summary>
        public bool ExternallyDriven { get; set; }

        /// <summary>
        /// 执行一次蒙皮（P7）：采集骨骼变换 → LBS/DQ 蒙皮 → 写回网格。
        /// </summary>
        public void Apply()
        {
            if (!_ready)
            {
                return;
            }

            if (!CollectBoneTransforms())
            {
                return;
            }

            if (_useDualQuaternion)
            {
                AnimationSkinner.SkinDualQuaternion(
                    _restPositions,
                    _restNormalsBuffer,
                    _boneIndices,
                    _weights,
                    MaxInfluences,
                    _rotations,
                    _translations,
                    _positions,
                    _normals);
            }
            else
            {
                AnimationSkinner.SkinLbs(
                    _restPositions,
                    _restNormalsBuffer,
                    _boneIndices,
                    _weights,
                    MaxInfluences,
                    _rotations,
                    _translations,
                    _positions,
                    _normals);
            }

            for (int v = 0; v < _positions.Length; v++)
            {
                _outputVertices[v] = ToVector3(_positions[v]);
                _outputNormals[v] = ToVector3(_normals[v]);
            }

            _mesh.vertices = _outputVertices;
            _mesh.normals = _outputNormals;
        }

        /// <summary>
        /// 采集骨骼蒙皮变换：<c>M = boneLocalToWorld · bindpose</c>（bindpose 负责网格空间 → 骨骼空间）。
        /// </summary>
        public bool CollectBoneTransforms()
        {
            if (_bones == null || _bindposes == null || _rotations == null)
            {
                return false;
            }

            int count = Mathf.Min(_bones.Length, _bindposes.Length);
            for (int i = 0; i < count; i++)
            {
                Transform bone = _bones[i];
                if (bone == null)
                {
                    _rotations[i] = AnimationQuaternion.Identity;
                    _translations[i] = AnimationVector.Zero;
                    continue;
                }

                Matrix4x4 matrix = bone.localToWorldMatrix * _bindposes[i];
                _rotations[i] = new AnimationQuaternion(matrix.rotation.x, matrix.rotation.y, matrix.rotation.z, matrix.rotation.w);
                Vector3 position = matrix.GetColumn(3);
                _translations[i] = new AnimationVector(position.x, position.y, position.z);
            }

            return count > 0;
        }

        private static AnimationVector ToAnimationVector(Vector3 value)
        {
            return new AnimationVector(value.x, value.y, value.z);
        }

        private static Vector3 ToVector3(AnimationVector value)
        {
            return new Vector3((float)value.X, (float)value.Y, (float)value.Z);
        }
    }
}
