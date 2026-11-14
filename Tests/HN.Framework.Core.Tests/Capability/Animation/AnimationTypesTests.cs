using NUnit.Framework;
using HN.Framework.Core.Level.Logic.Animation;

namespace HN.Framework.Core.Tests.Capability.Animation
{
    /// <summary>
    /// 动画基础类型与请求缓冲的单元测试。
    /// </summary>
    [TestFixture]
    public class AnimationTypesTests
    {
        #region AnimationHash

        [Test]
        public void Hash_Compute_SameString_ReturnsSameValue()
        {
            Assert.That(AnimationHash.Compute("locomotion/idle"), Is.EqualTo(AnimationHash.Compute("locomotion/idle")));
        }

        [Test]
        public void Hash_Compute_DifferentStrings_ReturnsDifferentValues()
        {
            Assert.That(AnimationHash.Compute("idle"), Is.Not.EqualTo(AnimationHash.Compute("walk")));
        }

        [Test]
        public void Hash_Compute_NeverReturnsEmpty()
        {
            // 空字符串/空引用语义上就是「无状态」，映射为 Empty。
            Assert.That(AnimationHash.Compute(null), Is.EqualTo(AnimationHash.Empty));
            Assert.That(AnimationHash.Compute(string.Empty), Is.EqualTo(AnimationHash.Empty));

            string[] inputs = { "a", "0", "null", "animation", "locomotion/idle" };
            for (int i = 0; i < inputs.Length; i++)
            {
                Assert.That(AnimationHash.Compute(inputs[i]), Is.Not.EqualTo(AnimationHash.Empty));
            }
        }

        #endregion

        #region AnimationVector

        [Test]
        public void Vector_Magnitude_MatchesEuclideanLength()
        {
            var v = new AnimationVector(3d, 4d, 0d);

            Assert.That(v.Magnitude, Is.EqualTo(5d).Within(1e-9d));
            Assert.That(v.SqrMagnitude, Is.EqualTo(25d).Within(1e-9d));
        }

        [Test]
        public void Vector_PlanarMagnitude_IgnoresVertical()
        {
            var v = new AnimationVector(3d, 10d, 4d);

            Assert.That(v.PlanarMagnitude, Is.EqualTo(5d).Within(1e-9d));
            Assert.That(v.Planar.Y, Is.EqualTo(0d).Within(1e-9d));
        }

        [Test]
        public void Vector_Normalized_ZeroVector_ReturnsZero()
        {
            Assert.That(AnimationVector.Zero.Normalized, Is.EqualTo(AnimationVector.Zero));
        }

        [Test]
        public void Vector_Normalized_HasUnitLength()
        {
            var v = new AnimationVector(1d, 2d, 3d);

            Assert.That(v.Normalized.Magnitude, Is.EqualTo(1d).Within(1e-9d));
        }

        [Test]
        public void Vector_Dot_OrthogonalIsZero()
        {
            Assert.That(AnimationVector.Dot(AnimationVector.Forward, AnimationVector.Up), Is.EqualTo(0d).Within(1e-9d));
        }

        [Test]
        public void Vector_Arithmetic_Composes()
        {
            var a = new AnimationVector(1d, 2d, 3d);
            var b = new AnimationVector(4d, 5d, 6d);

            Assert.That((a + b).X, Is.EqualTo(5d).Within(1e-9d));
            Assert.That((b - a).Z, Is.EqualTo(3d).Within(1e-9d));
            Assert.That((a * 2d).Y, Is.EqualTo(4d).Within(1e-9d));
        }

        #endregion

        #region AnimationRequestBuffer

        [Test]
        public void RequestBuffer_Dequeue_ReturnsHighestPriority()
        {
            var buffer = new AnimationRequestBuffer();

            buffer.Submit(AnimationRequest.Create(1, 1));
            buffer.Submit(AnimationRequest.Create(2, 5));
            buffer.Submit(AnimationRequest.Create(3, 3));
            buffer.Swap();

            AnimationRequest request;
            Assert.That(buffer.TryDequeueHighest(out request), Is.True);
            Assert.That(request.StateHash, Is.EqualTo(2));
        }

        [Test]
        public void RequestBuffer_SamePriority_KeepsSubmissionOrder()
        {
            var buffer = new AnimationRequestBuffer();

            buffer.Submit(AnimationRequest.Create(1, 2));
            buffer.Submit(AnimationRequest.Create(2, 2));
            buffer.Swap();

            AnimationRequest request;
            buffer.TryDequeueHighest(out request);
            Assert.That(request.StateHash, Is.EqualTo(1));
        }

        [Test]
        public void RequestBuffer_Submit_WithoutSwap_IsNotVisibleToProcessing()
        {
            var buffer = new AnimationRequestBuffer();

            buffer.Submit(AnimationRequest.Create(1, 1));

            Assert.That(buffer.PendingCount, Is.EqualTo(1));
            Assert.That(buffer.ProcessingCount, Is.EqualTo(0));
        }

        [Test]
        public void RequestBuffer_Swap_MovesPendingToProcessing()
        {
            var buffer = new AnimationRequestBuffer();
            buffer.Submit(AnimationRequest.Create(1, 1));

            buffer.Swap();

            Assert.That(buffer.PendingCount, Is.EqualTo(0));
            Assert.That(buffer.ProcessingCount, Is.EqualTo(1));
        }

        [Test]
        public void RequestBuffer_TryDequeue_OnEmpty_ReturnsFalse()
        {
            var buffer = new AnimationRequestBuffer();

            AnimationRequest request;
            Assert.That(buffer.TryDequeueHighest(out request), Is.False);
        }

        #endregion

        #region AnimationConditionEvaluator

        [Test]
        public void Condition_Always_IsTrue()
        {
            Assert.That(AnimationConditionEvaluator.Evaluate(AnimationCondition.Always, AnimationWorldSnapshot.Idle, 0d, false), Is.True);
        }

        [Test]
        public void Condition_Grounded_ReflectsSnapshot()
        {
            AnimationWorldSnapshot airborne = AnimationWorldSnapshot.Idle;
            airborne.Grounded = false;

            Assert.That(AnimationConditionEvaluator.Evaluate(AnimationCondition.Value(AnimationConditionKind.Grounded, 0d), AnimationWorldSnapshot.Idle, 0d, false), Is.True);
            Assert.That(AnimationConditionEvaluator.Evaluate(AnimationCondition.Value(AnimationConditionKind.Airborne, 0d), airborne, 0d, false), Is.True);
        }

        [Test]
        public void Condition_SpeedAbove_UsesPlanarSpeed()
        {
            AnimationWorldSnapshot moving = AnimationWorldSnapshot.Idle;
            moving.Velocity = new AnimationVector(6d, -9.8d, 0d);

            Assert.That(AnimationConditionEvaluator.Evaluate(AnimationCondition.Value(AnimationConditionKind.SpeedAbove, 5d), moving, 0d, false), Is.True);
            Assert.That(AnimationConditionEvaluator.Evaluate(AnimationCondition.Value(AnimationConditionKind.SpeedBelow, 5d), moving, 0d, false), Is.False);
        }

        [Test]
        public void Condition_MoveInputAbove_UsesInputStrength()
        {
            AnimationWorldSnapshot input = AnimationWorldSnapshot.Idle;
            input.MoveInput = new AnimationVector(0d, 0d, 0.5d);

            Assert.That(AnimationConditionEvaluator.Evaluate(AnimationCondition.Value(AnimationConditionKind.MoveInputAbove, 0.4d), input, 0d, false), Is.True);
            Assert.That(AnimationConditionEvaluator.Evaluate(AnimationCondition.Value(AnimationConditionKind.MoveInputAbove, 0.6d), input, 0d, false), Is.False);
        }

        [Test]
        public void Condition_NormalizedTimeAbove_ComparesPhase()
        {
            AnimationCondition condition = AnimationCondition.Value(AnimationConditionKind.NormalizedTimeAbove, 0.5d);

            Assert.That(AnimationConditionEvaluator.Evaluate(condition, AnimationWorldSnapshot.Idle, 0.6d, false), Is.True);
            Assert.That(AnimationConditionEvaluator.Evaluate(condition, AnimationWorldSnapshot.Idle, 0.4d, false), Is.False);
        }

        [Test]
        public void Condition_StateFinished_ReflectsFlag()
        {
            AnimationCondition condition = AnimationCondition.Value(AnimationConditionKind.StateFinished, 0d);

            Assert.That(AnimationConditionEvaluator.Evaluate(condition, AnimationWorldSnapshot.Idle, 1d, true), Is.True);
            Assert.That(AnimationConditionEvaluator.Evaluate(condition, AnimationWorldSnapshot.Idle, 1d, false), Is.False);
        }

        [Test]
        public void Condition_TagWithoutContainer_IsFalse()
        {
            AnimationCondition condition = AnimationCondition.Tag(AnimationConditionKind.HasTag, 3);

            Assert.That(AnimationConditionEvaluator.Evaluate(condition, AnimationWorldSnapshot.Idle, 0d, false), Is.False);
            Assert.That(AnimationConditionEvaluator.Evaluate(AnimationCondition.Tag(AnimationConditionKind.MissingTag, 3), AnimationWorldSnapshot.Idle, 0d, false), Is.True);
        }

        #endregion
    }
}
