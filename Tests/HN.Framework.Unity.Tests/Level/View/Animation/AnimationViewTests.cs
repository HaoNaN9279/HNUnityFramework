using NUnit.Framework;
using HN.Framework.Core.Level.Logic.Animation;
using HN.Framework.Unity.Level.View.Animation;
using HN.Framework.Unity.Level.View.Animation.Lod;
using UnityEngine;

namespace HN.Framework.Unity.Tests.Level.View.Animation
{
    /// <summary>
    /// 动画表现层（LOD 中枢与表现层代表）的 EditMode 单元测试。
    /// </summary>
    [TestFixture]
    public class AnimationViewTests
    {
        private sealed class FakeRepresentation : AnimationRepresentation
        {
            public AnimationStateSnapshot LastSnapshot;
            public AnimationLodLevel LastLod = AnimationLodLevel.Full;
            public int ApplyCount;

            public override void ApplySnapshot(AnimationStateSnapshot snapshot)
            {
                LastSnapshot = snapshot;
                ApplyCount++;
            }

            public override void SetLod(AnimationLodLevel level)
            {
                LastLod = level;
            }
        }

        private static AnimationStateMachineDef CreateSimpleMachine()
        {
            var idle = new AnimationStateDef
            {
                Hash = AnimationHash.Compute("idle"),
                Name = "idle",
                Duration = 1d,
                Loop = true,
            };

            var machine = new AnimationStateMachineDef
            {
                Hash = AnimationHash.Compute("lod_machine"),
                Name = "lod_machine",
            };
            machine.AddState(idle);
            machine.DefaultStateHash = idle.Hash;
            return machine;
        }

        [Test]
        public void ToLodCamera_ConvertsPerspective()
        {
            var go = new GameObject("lod_test_camera");
            try
            {
                Camera camera = go.AddComponent<Camera>();
                camera.fieldOfView = 60f;
                camera.nearClipPlane = 0.3f;
                camera.farClipPlane = 1000f;

                HN.Framework.Core.Level.Logic.Animation.Lod.AnimationLodCamera lodCamera = AnimationLodDriver.ToLodCamera(camera);
                Assert.That(lodCamera.Orthographic, Is.False);
                Assert.That(lodCamera.FieldOfView, Is.EqualTo(60d * Mathf.Deg2Rad).Within(1e-4d));
                Assert.That(lodCamera.NearClip, Is.EqualTo(0.3d).Within(1e-4d));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void ToLodCamera_ConvertsOrthographic()
        {
            var go = new GameObject("lod_test_ortho");
            try
            {
                Camera camera = go.AddComponent<Camera>();
                camera.orthographic = true;
                camera.orthographicSize = 5f;

                HN.Framework.Core.Level.Logic.Animation.Lod.AnimationLodCamera lodCamera = AnimationLodDriver.ToLodCamera(camera);

                Assert.That(lodCamera.Orthographic, Is.True);
                Assert.That(lodCamera.OrthographicSize, Is.EqualTo(5d).Within(1e-4d));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void TickLod_FarObject_IsCulled()
        {
            var cameraGo = new GameObject("lod_camera");
            var actorGo = new GameObject("lod_actor");
            try
            {
                Camera camera = cameraGo.AddComponent<Camera>();
                camera.transform.position = Vector3.zero;
                camera.transform.rotation = Quaternion.identity;
                camera.fieldOfView = 60f;

                actorGo.transform.position = new Vector3(0f, 0f, 500f);
                AnimationLodDriver driver = actorGo.AddComponent<AnimationLodDriver>();
                driver.Cameras = new[] { camera };
                driver.BoundsRadius = 0.5f;

                FakeRepresentation representation = actorGo.AddComponent<FakeRepresentation>();
                var system = new AnimationLogicSystem();
                AnimationLogicInstance instance = system.Create(CreateSimpleMachine());

                driver.TickLod(instance, representation);

                Assert.That(driver.CurrentLevel, Is.EqualTo(AnimationLodLevel.Culled));
                Assert.That(representation.LastLod, Is.EqualTo(AnimationLodLevel.Culled));
                Assert.That(instance.LodLevel, Is.EqualTo(AnimationLodLevel.Culled));
            }
            finally
            {
                Object.DestroyImmediate(cameraGo);
                Object.DestroyImmediate(actorGo);
            }
        }

        [Test]
        public void TickLod_NearObject_IsFullDetail()
        {
            var cameraGo = new GameObject("lod_camera_near");
            var actorGo = new GameObject("lod_actor_near");
            try
            {
                Camera camera = cameraGo.AddComponent<Camera>();
                camera.transform.position = Vector3.zero;
                camera.transform.rotation = Quaternion.identity;
                camera.fieldOfView = 60f;

                actorGo.transform.position = new Vector3(0f, 0f, 2f);
                AnimationLodDriver driver = actorGo.AddComponent<AnimationLodDriver>();
                driver.Cameras = new[] { camera };
                driver.BoundsRadius = 1f;

                FakeRepresentation representation = actorGo.AddComponent<FakeRepresentation>();
                var system = new AnimationLogicSystem();
                AnimationLogicInstance instance = system.Create(CreateSimpleMachine());

                driver.TickLod(instance, representation);

                Assert.That(driver.CurrentLevel, Is.EqualTo(AnimationLodLevel.Full));
                Assert.That(driver.LastScreenPercent, Is.GreaterThan(0.15d));
            }
            finally
            {
                Object.DestroyImmediate(cameraGo);
                Object.DestroyImmediate(actorGo);
            }
        }
    }
}
