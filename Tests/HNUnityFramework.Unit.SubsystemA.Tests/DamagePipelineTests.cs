using System;
using System.Collections.Generic;
using FixedMathSharp;
using NUnit.Framework;
using HN.Framework.Core.Level.Logic.Combat;

namespace HN.FrameworkTest.Tests.Unit.SubsystemA
{
    /// <summary>
    /// 伤害管线测试：四阶段、公式替换、自定义 ApplyDamage 与事件。
    /// </summary>
    [TestFixture]
    public class DamagePipelineTests
    {
        private AttributeSet<int> _attacker;
        private AttributeSet<int> _defender;
        private AttributeType _hp;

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

            _attacker = new AttributeSet<int>();
            _attacker.InitializeFromDefinitions(definitions);
            _defender = new AttributeSet<int>();
            _defender.InitializeFromDefinitions(definitions);
        }

        [Test]
        public void DealDamage_Default_ReducesDefenderHp()
        {
            var pipeline = new DamagePipeline<int>();

            Fixed64 dealt = pipeline.DealDamage(0, 1, (Fixed64)30, _attacker, _defender);

            Assert.That(dealt, Is.EqualTo((Fixed64)30));
            Assert.That(_defender.GetFinalValue(_hp), Is.EqualTo((Fixed64)70));
        }

        [Test]
        public void DealDamage_ClampsHpAtZero()
        {
            var pipeline = new DamagePipeline<int>();

            pipeline.DealDamage(0, 1, (Fixed64)500, _attacker, _defender);

            Assert.That(_defender.GetFinalValue(_hp), Is.EqualTo(Fixed64.Zero));
        }

        [Test]
        public void PreMigration_CanAdjustDamage()
        {
            var pipeline = new DamagePipeline<int>();
            pipeline.OnPreMigration = (ref DamageContext<int> context) => context.BaseDamage *= (Fixed64)2;

            Fixed64 dealt = pipeline.DealDamage(0, 1, (Fixed64)10, _attacker, _defender);

            Assert.That(dealt, Is.EqualTo((Fixed64)20));
            Assert.That(_defender.GetFinalValue(_hp), Is.EqualTo((Fixed64)80));
        }

        [Test]
        public void PostMigration_CanReduceFinalDamage()
        {
            var pipeline = new DamagePipeline<int>();
            pipeline.OnPostMigration = (ref DamageContext<int> context) => context.FinalDamage *= (Fixed64)0.5m;

            Fixed64 dealt = pipeline.DealDamage(0, 1, (Fixed64)40, _attacker, _defender);

            Assert.That(dealt, Is.EqualTo((Fixed64)20));
        }

        [Test]
        public void CustomFormula_OverridesDefault()
        {
            var pipeline = new DamagePipeline<int>(new ConstantFormula(42));

            Fixed64 dealt = pipeline.DealDamage(0, 1, (Fixed64)10, _attacker, _defender);

            Assert.That(dealt, Is.EqualTo((Fixed64)42));
            Assert.That(_defender.GetFinalValue(_hp), Is.EqualTo((Fixed64)58));
        }

        [Test]
        public void CustomApplyDamage_SkipsDefaultHpReduction()
        {
            var pipeline = new DamagePipeline<int>();
            bool? handled = null;
            pipeline.OnApplyDamage = (ref DamageContext<int> context) => context.CustomData = new Dictionary<string, object> { { "hit", true } };
            pipeline.OnDamageProcessed += (ctx, isHandled) => handled = isHandled;

            pipeline.DealDamage(0, 1, (Fixed64)30, _attacker, _defender);

            Assert.That(handled, Is.True);
            Assert.That(_defender.GetFinalValue(_hp), Is.EqualTo((Fixed64)100));
        }

        [Test]
        public void OnDamageProcessed_FalseWithoutDefenderAttributes()
        {
            var pipeline = new DamagePipeline<int>();
            bool? handled = null;
            pipeline.OnDamageProcessed += (_, isHandled) => handled = isHandled;

            var context = CreateContext(null);
            pipeline.Process(ref context);

            Assert.That(handled, Is.False);
        }

        [Test]
        public void NegativeBaseDamage_ClampsToZero()
        {
            var pipeline = new DamagePipeline<int>();

            Fixed64 dealt = pipeline.DealDamage(0, 1, (Fixed64)(-5), _attacker, _defender);

            Assert.That(dealt, Is.EqualTo(Fixed64.Zero));
            Assert.That(_defender.GetFinalValue(_hp), Is.EqualTo((Fixed64)100));
        }

        [Test]
        public void Process_HonoursExplicitTargetHpAttribute()
        {
            var pipeline = new DamagePipeline<int>();
            var context = CreateContext(_defender);
            context.BaseDamage = (Fixed64)10;

            pipeline.Process(ref context, _hp);

            Assert.That(_defender.GetFinalValue(_hp), Is.EqualTo((Fixed64)90));
        }

        private DamageContext<int> CreateContext(AttributeSet<int> defender)
        {
            return new DamageContext<int>
            {
                AttackerId = 0,
                DefenderId = 1,
                BaseDamage = (Fixed64)10,
                AttackerAttributes = _attacker,
                DefenderAttributes = defender,
            };
        }

        private sealed class ConstantFormula : IDamageFormula<int>
        {
            private readonly Fixed64 _value;

            public ConstantFormula(int value)
            {
                _value = (Fixed64)value;
            }

            public Fixed64 Calculate(ref DamageContext<int> context) => _value;
        }
    }
}
