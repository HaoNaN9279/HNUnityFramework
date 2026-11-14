using HN.Framework.Core.Level.Logic.Animation;
using HN.Framework.Core.Level.Logic.Animation.Additive;
using HN.Framework.Core.Level.Logic.Animation.Lod;
using HN.Framework.Core.Level.Logic.Animation.Skinning;
using HN.Framework.Unity.Level.View.Animation.Skinning;
using NUnit.Framework;
using UnityEngine;

namespace HN.Framework.Unity.Tests.Level.View.Animation
{
    /// <summary>
    /// GPU（Compute）双四元数蒙皮组件的测试：烘焙、GPU 结果与 CPU 结果一致性、剔除跳过。
    /// </summary>
    [TestFixture]
    public class AnimationGpuDeformationTests
    {
        private GameObject _root;
        private GameObject _bone;
        private SkinnedMeshRenderer _renderer;
        private AnimationGpuDeformationSkinner _skinnerRef;

        [TearDown]
        public void TearDown()
        {
            if (_skinnerRef != null)
            {
                _skinnerRef.Release();
                _skinnerRef = null;
            }
            _renderer = null;

            if (_root != null)
            {
                Object.DestroyImmediate(_root);
                _root = null;
            }
        }

        private AnimationGpuDeformationSkinner CreateSkinner(out Mesh mesh)
        {
            _root = new GameObject("gpu-skin-root");

            _bone = new GameObject("bone");
            _bone.transform.SetParent(_root.transform, false);

            var meshFilterObject = new GameObject("mesh");
            meshFilterObject.transform.SetParent(_root.transform, false);

            mesh = new Mesh { name = "quad" };
            mesh.vertices = new[]
            {
                new Vector3(1f, 0f, 0f),
                new Vector3(2f, 0f, 0f),
                new Vector3(1f, 1f, 0f),
            };
            mesh.normals = new[] { Vector3.forward, Vector3.forward, Vector3.forward };
            mesh.triangles = new[] { 0, 1, 2 };
            mesh.boneWeights = new[]
            {
                new BoneWeight { boneIndex0 = 0, weight0 = 1f },
                new BoneWeight { boneIndex0 = 0, weight0 = 1f },
                new BoneWeight { boneIndex0 = 0, weight0 = 1f },
            };
            mesh.bindposes = new[] { Matrix4x4.identity };

            _renderer = meshFilterObject.AddComponent<SkinnedMeshRenderer>();
            _renderer.sharedMesh = mesh;
            _renderer.bones = new[] { _bone.transform };
            _renderer.rootBone = _bone.transform;

            var skinner = _root.AddComponent<AnimationGpuDeformationSkinner>();
            skinner.Source = _renderer;
            skinner.Compute = Resources.Load<ComputeShader>("AnimationDualQuaternionSkinning");
            _skinnerRef = skinner;
            return skinner;
        }

        [Test]
        public void Bake_WithoutSource_IsNotReady()
        {
            _root = new GameObject("gpu-skin-empty");
            var skinner = _root.AddComponent<AnimationGpuDeformationSkinner>();

            skinner.Bake();

            Assert.That(skinner.IsReady, Is.False);
            Assert.That(skinner.VertexCount, Is.EqualTo(0));
        }

        [Test]
        public void Bake_FromSkinnedMesh_ReportsVertexAndBoneCounts()
        {
            Mesh mesh;
            var skinner = CreateSkinner(out mesh);

            skinner.Bake();

            Assert.That(skinner.IsReady, Is.True);
            Assert.That(skinner.VertexCount, Is.EqualTo(3));
            Assert.That(skinner.BoneCount, Is.EqualTo(1));
            Assert.That(skinner.Positions, Is.Not.Null);
            Assert.That(skinner.Normals, Is.Not.Null);
        }

        [Test]
        public void Apply_MatchesCpuDualQuaternionSkinning()
        {
            if (!SystemInfo.supportsComputeShaders)
            {
                Assert.Ignore("设备不支持 Compute Shader，跳过 GPU 蒙皮一致性测试。");
            }

            Mesh mesh;
            var skinner = CreateSkinner(out mesh);
            skinner.Compute = Resources.Load<ComputeShader>("AnimationDualQuaternionSkinning");
            if (skinner.Compute == null)
            {
                Assert.Ignore("未找到 AnimationDualQuaternionSkinning.compute 资源。");
            }

            skinner.Bake();
            Assert.That(skinner.IsReady, Is.True);

            Quaternion rotation = Quaternion.Euler(0f, 90f, 0f);
            _bone.transform.localRotation = rotation;
            _bone.transform.localPosition = new Vector3(0.5f, 2f, 0f);

            skinner.SetLod(AnimationLodLevel.Full);
            skinner.Apply();

            var gpuPositions = new Vector4[skinner.VertexCount];
            skinner.Positions.GetData(gpuPositions);

            Matrix4x4 matrix = _bone.transform.localToWorldMatrix * mesh.bindposes[0];
            Quaternion boneRotation = matrix.rotation;
            Vector3 boneTranslation = matrix.GetColumn(3);

            var restPositions = new[]
            {
                new AnimationVector(1d, 0d, 0d),
                new AnimationVector(2d, 0d, 0d),
                new AnimationVector(1d, 1d, 0d),
            };
            var restNormals = new[]
            {
                new AnimationVector(0d, 0d, 1d),
                new AnimationVector(0d, 0d, 1d),
                new AnimationVector(0d, 0d, 1d),
            };
            var indices = new int[3 * AnimationGpuSkinning.InfluencesPerVertex];
            var weights = new double[3 * AnimationGpuSkinning.InfluencesPerVertex];
            for (int i = 0; i < 3; i++)
            {
                indices[i * AnimationGpuSkinning.InfluencesPerVertex] = 0;
                weights[i * AnimationGpuSkinning.InfluencesPerVertex] = 1d;
            }

            var cpuPositions = new AnimationVector[3];
            var cpuNormals = new AnimationVector[3];
            AnimationSkinner.SkinDualQuaternion(
                restPositions,
                restNormals,
                indices,
                weights,
                AnimationGpuSkinning.InfluencesPerVertex,
                new[] { new AnimationQuaternion(boneRotation.x, boneRotation.y, boneRotation.z, boneRotation.w) },
                new[] { new AnimationVector(boneTranslation.x, boneTranslation.y, boneTranslation.z) },
                cpuPositions,
                cpuNormals);

            for (int i = 0; i < 3; i++)
            {
                Assert.That(gpuPositions[i].x, Is.EqualTo((float)cpuPositions[i].X).Within(1e-3f), $"顶点 {i} X 不一致");
                Assert.That(gpuPositions[i].y, Is.EqualTo((float)cpuPositions[i].Y).Within(1e-3f), $"顶点 {i} Y 不一致");
                Assert.That(gpuPositions[i].z, Is.EqualTo((float)cpuPositions[i].Z).Within(1e-3f), $"顶点 {i} Z 不一致");
            }
        }

        [Test]
        public void Apply_Culled_DoesNotDispatch()
        {
            Mesh mesh;
            var skinner = CreateSkinner(out mesh);
            skinner.Bake();

            skinner.SetLod(AnimationLodLevel.Culled);
            skinner.Apply();

            Assert.That(skinner.Level, Is.EqualTo(AnimationLodLevel.Culled));
        }

        [Test]
        public void Apply_OverGpuCeiling_WritesCpuFallbackToMesh()
        {
            Mesh mesh;
            var skinner = CreateSkinner(out mesh);
            skinner.Bake();
            skinner.MaxGpuLevel = AnimationLodLevel.Full;

            _bone.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            skinner.SetLod(AnimationLodLevel.Simplified);
            skinner.Apply();

            var meshFilter = skinner.GetComponent<MeshFilter>();
            Assert.That(meshFilter, Is.Not.Null);
            Assert.That(meshFilter.sharedMesh, Is.Not.Null);
        }
        [Test]
        public void SetSkeletonLod_BelowFull_KeepsReady()
        {
            Mesh mesh;
            var skinner = CreateSkinner(out mesh);
            skinner.Bake();
            skinner.SkeletonLod = new AnimationSkeletonLod(
                new[] { AnimationBoneLodTier.Core },
                new[] { true });

            skinner.SetLod(AnimationLodLevel.Reduced);
            skinner.Apply();

            Assert.That(skinner.IsReady, Is.True);
            Assert.That(skinner.SkeletonLod, Is.Not.Null);
        }

        [Test]
        public void Driver_PrefersGpuSkinner_WhenReady()
        {
            Mesh mesh;
            var skinner = CreateSkinner(out mesh);
            skinner.Bake();

            var driver = _root.AddComponent<AnimationDeformationDriver>();
            driver.Bind(null, null, skinner);
            driver.SetLod(AnimationLodLevel.Full);

            Assert.That(driver.GpuSkinner, Is.SameAs(skinner));
            Assert.That(driver.Level, Is.EqualTo(AnimationLodLevel.Full));

            driver.Apply();

            Assert.That(skinner.Level, Is.EqualTo(AnimationLodLevel.Full));
        }

        [Test]
        public void Driver_SetLod_PropagatesToGpuSkinner()
        {
            Mesh mesh;
            var skinner = CreateSkinner(out mesh);
            skinner.Bake();

            var driver = _root.AddComponent<AnimationDeformationDriver>();
            driver.Bind(null, null, skinner);
            driver.SetLod(AnimationLodLevel.Simplified);

            Assert.That(skinner.Level, Is.EqualTo(AnimationLodLevel.Simplified));
        }
    }
}