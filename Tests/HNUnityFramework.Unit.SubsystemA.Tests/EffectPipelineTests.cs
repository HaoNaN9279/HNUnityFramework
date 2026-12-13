using System;
using System.Collections.Generic;
using FixedMathSharp;
using NUnit.Framework;
using HN.Framework.Core.Level.Logic.Combat;

namespace HN.FrameworkTest.Tests.Unit.SubsystemA
{
    /// <summary>
    /// 效果管线测试：Duration / Infinite 生命周期、到期回滚与事件。
    /// </summary>
    [TestFixture]
    public class EffectPipelineTests
    {
        private AttributeSet<int> _attributes;
        private AttributeType _hp;
        private EffectPipeline<int> _pipeline;

        [SetUp]
        public void SetUp()
        {
            var definitions = new List<AttributeDefinition>
            {
                new AttributeDefinition { Id = 1, Name = "HP", InitialValue = (Fixed64)100 },
            };
            var manager = new AttributeTypeManager();
            manager.LoadFromDefinitions(definitions);
            _hp = manager.GetType("HP");

            _attributes = new AttributeSet<int>();
            _attributes.InitializeFromDefinitions(definitions);
            _pipeline = new EffectPipeline<int>();
        }

        private EffectSpec<int> CreateSpec(EffectType type, Fixed64 duration = default)
        {
            return new EffectSpec<int>
            {
                EffectId = 1,
                Type = type,
                Duration = duration,
                AttributeModifiers = new List<AttributeModifier<int>>
                {
                    new AttributeModifier<int>(_hp, new Modifier<int>(1, ModifierOp.Add, (Fixed64)20, 0)),
                },
            };
        }

        [Test]
        public void Apply_Null_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => _pipeline.Apply(null, 0, 1, _attributes));
        }

        [Test]
        public void Apply_Instant_DoesNotRetainEffect()
        {
            var applied = 0;
            _pipeline.OnEffectApplied += (_, _, _) => applied++;

            _pipeline.Apply(CreateSpec(EffectType.Instant), 0, 1, _attributes);

            Assert.That(_pipeline.ActiveCount, Is.EqualTo(0));
            Assert.That(applied, Is.EqualTo(1));
            Assert.That(_attributes.GetFinalValue(_hp), Is.EqualTo((Fixed64)100));
        }

        [Test]
        public void Apply_Duration_AddsModifierAndRetainsEffect()
        {
            _pipeline.Apply(CreateSpec(EffectType.Duration, (Fixed64)5), 0, 1, _attributes);

            Assert.That(_pipeline.ActiveCount, Is.EqualTo(1));
            Assert.That(_attributes.GetFinalValue(_hp), Is.EqualTo((Fixed64)120));
        }

        [Test]
        public void RemoveEffect_RevertsModifierAndFiresEvent()
        {
            EffectHandle handle = _pipeline.Apply(CreateSpec(EffectType.Duration, (Fixed64)5), 0, 1, _attributes);
            bool? natural = null;
            _pipeline.OnEffectRemoved += (_, _, _, isNatural) => natural = isNatural;

            Assert.That(_pipeline.RemoveEffect(handle, _attributes), Is.True);
            Assert.That(_attributes.GetFinalValue(_hp), Is.EqualTo((Fixed64)100));
            Assert.That(_pipeline.ActiveCount, Is.EqualTo(0));
            Assert.That(natural, Is.False);
        }

        [Test]
        public void RemoveEffect_UnknownHandle_ReturnsFalse()
        {
            Assert.That(_pipeline.RemoveEffect(default(EffectHandle), _attributes), Is.False);
        }

        [Test]
        public void Tick_ExpiresDurationEffectAndReverts()
        {
            _pipeline.Apply(CreateSpec(EffectType.Duration, (Fixed64)3), 0, 1, _attributes);
            bool? natural = null;
            _pipeline.OnEffectRemoved += (_, _, _, isNatural) => natural = isNatural;

            _pipeline.Tick((Fixed64)3, _attributes);

            Assert.That(_pipeline.ActiveCount, Is.EqualTo(0));
            Assert.That(_attributes.GetFinalValue(_hp), Is.EqualTo((Fixed64)100));
            Assert.That(natural, Is.True);
        }

        [Test]
        public void Tick_PartialTime_KeepsEffectActive()
        {
            _pipeline.Apply(CreateSpec(EffectType.Duration, (Fixed64)3), 0, 1, _attributes);

            _pipeline.Tick((Fixed64)1, _attributes);

            Assert.That(_pipeline.ActiveCount, Is.EqualTo(1));
            Assert.That(_attributes.GetFinalValue(_hp), Is.EqualTo((Fixed64)120));
        }

        [Test]
        public void InfiniteEffect_NeverExpiresOnTick()
        {
            _pipeline.Apply(CreateSpec(EffectType.Infinite), 0, 1, _attributes);

            _pipeline.Tick((Fixed64)1000, _attributes);

            Assert.That(_pipeline.ActiveCount, Is.EqualTo(1));
            Assert.That(_attributes.GetFinalValue(_hp), Is.EqualTo((Fixed64)120));
        }

        [Test]
        public void Tick_ZeroOrNegative_DoesNothing()
        {
            _pipeline.Apply(CreateSpec(EffectType.Duration, (Fixed64)1), 0, 1, _attributes);

            _pipeline.Tick(Fixed64.Zero, _attributes);
            _pipeline.Tick((Fixed64)(-1), _attributes);

            Assert.That(_pipeline.ActiveCount, Is.EqualTo(1));
        }

        [Test]
        public void Tick_OtherTargetAttributes_DoesNotAdvanceEffect()
        {
            _pipeline.Apply(CreateSpec(EffectType.Duration, (Fixed64)1), 0, 1, _attributes);
            var other = new AttributeSet<int>();

            _pipeline.Tick((Fixed64)10, other);

            Assert.That(_pipeline.ActiveCount, Is.EqualTo(1));
        }

        [Test]
        public void RemoveEffect_Twice_SecondReturnsFalse()
        {
            EffectHandle handle = _pipeline.Apply(CreateSpec(EffectType.Duration, (Fixed64)5), 0, 1, _attributes);

            Assert.That(_pipeline.RemoveEffect(handle, _attributes), Is.True);
            Assert.That(_pipeline.RemoveEffect(handle, _attributes), Is.False);
        }
    }
}
