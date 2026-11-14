using System;
using HN.Framework.Core.Level.Logic.Animation;
using HN.Framework.Core.Level.Logic.Animation.Skeleton2D;
using UnityEngine;

namespace HN.Framework.Unity.Level.View.Animation.Skeleton2D
{
    /// <summary>
    /// 2D 骨骼渲染组件：消费逻辑层的 <see cref="Skeleton2DState"/>，采样时间轴、计算世界变换并生成网格。
    /// </summary>
    /// <remarks>
    /// 网格按 slot 的 DrawOrder 生成三角形列表，顶点由 <see cref="Skeleton2DMeshBuilder"/> 完成仿射蒙皮；
    /// 顶点坐标位于组件本地空间，由 Transform 负责最终摆放。LOD 为 Culled 时跳过采样与网格重建。
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class Skeleton2DRenderer : MonoBehaviour
    {
        [SerializeField] private MeshFilter _meshFilter;
        [SerializeField] private MeshRenderer _meshRenderer;
        [SerializeField] private AnimationLodLevel _lod = AnimationLodLevel.Full;

        private Skeleton2DData _data;
        private Mesh _mesh;
        private Vector3[] _vertices = Array.Empty<Vector3>();
        private double[] _worldX = Array.Empty<double>();
        private double[] _worldY = Array.Empty<double>();
        private double[] _worldRotation = Array.Empty<double>();

        /// <summary>当前骨骼数据。</summary>
        public Skeleton2DData Data => _data;

        /// <summary>运行时生成的网格。</summary>
        public Mesh Mesh => _mesh;

        /// <summary>当前 LOD 档位。</summary>
        public AnimationLodLevel Lod => _lod;

        /// <summary>最近一次生成的顶点数量。</summary>
        public int VertexCount => _mesh != null ? _mesh.vertexCount : 0;

        /// <summary>设置骨骼数据并准备网格与缓冲。</summary>
        public void SetData(Skeleton2DData data)
        {
            _data = data;
            EnsureBuffers();
        }

        /// <summary>设置 LOD 档位。</summary>
        public void SetLod(AnimationLodLevel level)
        {
            _lod = level;
        }

        /// <summary>
        /// 应用一帧逻辑状态并重建网格。
        /// </summary>
        /// <returns>是否生成了有效网格（数据缺失、动画缺失或 LOD 剔除时返回 false）。</returns>
        public bool Apply(in Skeleton2DState state)
        {
            if (_data == null || _lod == AnimationLodLevel.Culled)
            {
                return false;
            }

            Skeleton2DAnimation animation = _data.GetAnimation(state.AnimHash);
            if (animation == null)
            {
                return false;
            }

            EnsureBuffers();

            Skeleton2DEvaluator.Evaluate(_data, animation, state.NormalizedTime);
            Skeleton2DEvaluator.ComputeWorldTransforms(_data, _worldX, _worldY, _worldRotation);

            Skeleton2DMeshOutput output = Skeleton2DMeshBuilder.Build(_data, _worldX, _worldY, _worldRotation);
            if (output.VertexCount == 0)
            {
                _mesh.Clear();
                return false;
            }

            if (_vertices.Length != output.VertexCount)
            {
                _vertices = new Vector3[output.VertexCount];
            }

            for (int i = 0; i < output.VertexCount; i++)
            {
                AnimationVector vertex = output.Vertices[i];
                _vertices[i] = new Vector3((float)vertex.X, (float)vertex.Y, 0f);
            }

            _mesh.Clear();
            _mesh.SetVertices(_vertices, 0, output.VertexCount);
            _mesh.SetTriangles(output.Indices, 0, true);
            _mesh.RecalculateBounds();
            return true;
        }

        private void EnsureBuffers()
        {
            if (_mesh == null)
            {
                _mesh = new Mesh { name = "Skeleton2D" };
                _mesh.MarkDynamic();
            }

            if (_meshFilter == null)
            {
                _meshFilter = GetComponent<MeshFilter>();
                if (_meshFilter == null)
                {
                    _meshFilter = gameObject.AddComponent<MeshFilter>();
                }
            }

            _meshFilter.sharedMesh = _mesh;

            if (_meshRenderer == null)
            {
                _meshRenderer = GetComponent<MeshRenderer>();
            }

            int boneCount = _data != null ? _data.Bones.Count : 0;
            if (_worldX.Length != boneCount)
            {
                _worldX = new double[boneCount];
                _worldY = new double[boneCount];
                _worldRotation = new double[boneCount];
            }
        }
    }
}
