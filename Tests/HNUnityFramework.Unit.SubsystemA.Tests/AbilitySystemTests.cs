using System;
using System.Collections.Generic;
using FixedMathSharp;
using NUnit.Framework;
using HN.Framework.Core.Level.Logic.Combat;

namespace HN.FrameworkTest.Tests.Unit.SubsystemA
{
    /// <summary>
    /// 技能系统测试：注册、冷却、消耗与激活事件。
    /// </summary>
    [TestFixture]
    public class AbilitySystemTests
    {
        private AttributeSet<int> _ownerAttributes;
        private AttributeSet<int> _targetAttributes;
        private AbilitySystem<int> _abilities;
        private EffectPipeline<int> _effects;
        private AttributeType _mp;
        private AttributeType _hp;

        [SetUp]
        public void SetUp()
        {
            var definitions = new List<AttributeDefinition>
            {
                new AttributeDefinition { Id = 1, Name = "MP", InitialValue = (Fixed64)100 },
                new AttributeDefinition { Id = 2, Name = "HP", InitialValue = (Fixed64)100 },
            };
            var manager = new AttributeTypeManager();
            manager.LoadFromDefinitions(definitions);
            _mp = manager.GetType("MP");
            _hp = manager.GetType("HP");

            _ownerAttributes = new AttributeSet<int>();
            _ownerAttributes.InitializeFromDefinitions(definitions);
            _targetAttributes = new AttributeSet<int>();
            _targetAttributes.InitializeFromDefinitions(definitions);

            _abilities = new AbilitySystem<int>();
            _effects = new EffectPipeline<int>();
        }

        private AbilitySpec<int> CreateSpec(int id = 1)
        {
            return new AbilitySpec<int>
            {
                AbilityId = id,
                Cooldown = (Fixed64)5,
                Cost = new Dictionary<AttributeType, Fixed64> { { _mp, (Fixed64)30 } },
            };
        }

        [Test]
        public void RegisterAbility_Null_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => _abilities.RegisterAbility(null));
        }

        [Test]
        public void RegisterAbility_RetrievableById()
        {
            var spec = CreateSpec();
            _abilities.RegisterAbility(spec);

            Assert.That(_abilities.GetAbility(1), Is.SameAs(spec));
            Assert.That(_abilities.GetAbility(99), Is.Null);
        }

        [Test]
        public void CanActivate_NoCostNoCooldown_ReturnsTrue()
        {
            var spec = new AbilitySpec<int> { AbilityId = 1 };

            Assert.That(_abilities.CanActivate(spec, 0, _ownerAttributes), Is.True);
        }

        [Test]
        public void CanActivate_InsufficientCost_ReturnsFalse()
        {
            var spec = new AbilitySpec<int>
            {
                AbilityId = 1,
                Cost = new Dictionary<AttributeType, Fixed64> { { _mp, (Fixed64)150 } },
            };

            Assert.That(_abilities.CanActivate(spec, 0, _ownerAttributes), Is.False);
        }

        [Test]
        public void TryActivateAbility_DeductsCostAndSetsCooldown()
        {
            var spec = CreateSpec();
            _abilities.RegisterAbility(spec);

            Assert.That(_abilities.TryActivateAbility(spec, 0, 1, _ownerAttributes, _targetAttributes, _effects), Is.True);
            Assert.That(_ownerAttributes.GetBaseValue(_mp), Is.EqualTo((Fixed64)70));
            Assert.That(_abilities.GetCooldownRemaining(1, 0), Is.EqualTo((Fixed64)5));
            Assert.That(_abilities.CanActivate(spec, 0, _ownerAttributes), Is.False);
        }

        [Test]
        public void TryActivateAbility_WhileOnCooldown_FailsAndFiresFalse()
        {
            var spec = CreateSpec();
            _abilities.RegisterAbility(spec);
            _abilities.TryActivateAbility(spec, 0, 1, _ownerAttributes, _targetAttributes, _effects);

            bool? result = null;
            _abilities.OnAbilityActivated += (_, _, _, ok) => result = ok;

            Assert.That(_abilities.TryActivateAbility(spec, 0, 1, _ownerAttributes, _targetAttributes, _effects), Is.False);
            Assert.That(result, Is.False);
        }

        [Test]
        public void Tick_ReducesCooldownUntilAvailable()
        {
            var spec = CreateSpec();
            _abilities.RegisterAbility(spec);
            _abilities.TryActivateAbility(spec, 0, 1, _ownerAttributes, _targetAttributes, _effects);

            _abilities.Tick((Fixed64)2);
            Assert.That(_abilities.GetCooldownRemaining(1, 0), Is.EqualTo((Fixed64)3));
            Assert.That(_abilities.CanActivate(spec, 0, _ownerAttributes), Is.False);

            _abilities.Tick((Fixed64)3);
            Assert.That(_abilities.GetCooldownRemaining(1, 0), Is.EqualTo(Fixed64.Zero));
            Assert.That(_abilities.CanActivate(spec, 0, _ownerAttributes), Is.True);
            Assert.That(_abilities.CooldownCount, Is.EqualTo(0));
        }

        [Test]
        public void Tick_ZeroOrNegative_DoesNothing()
        {
            var spec = CreateSpec();
            _abilities.RegisterAbility(spec);
            _abilities.TryActivateAbility(spec, 0, 1, _ownerAttributes, _targetAttributes, _effects);

            _abilities.Tick(Fixed64.Zero);
            _abilities.Tick((Fixed64)(-1));

            Assert.That(_abilities.GetCooldownRemaining(1, 0), Is.EqualTo((Fixed64)5));
        }

        [Test]
        public void Cooldown_IsPerOwner()
        {
            var spec = CreateSpec();
            _abilities.RegisterAbility(spec);

            Assert.That(_abilities.TryActivateAbility(spec, 0, 0, _ownerAttributes, _targetAttributes, _effects), Is.True);
            Assert.That(_abilities.GetCooldownRemaining(1, 0), Is.EqualTo((Fixed64)5));
            Assert.That(_abilities.GetCooldownRemaining(1, 1), Is.EqualTo(Fixed64.Zero));
        }

        [Test]
        public void TryActivateAbility_AppliesEffectToTargetAttributes()
        {
            var spec = CreateSpec();
            spec.Effects.Add(new EffectSpec<int>
            {
                EffectId = 1,
                Type = EffectType.Duration,
                Duration = (Fixed64)10,
                AttributeModifiers = new List<AttributeModifier<int>>
                {
                    new AttributeModifier<int>(_hp, new Modifier<int>(1, ModifierOp.Add, (Fixed64)20, 0)),
                },
            });
            _abilities.RegisterAbility(spec);

            _abilities.TryActivateAbility(spec, 0, 1, _ownerAttributes, _targetAttributes, _effects);

            Assert.That(_targetAttributes.GetFinalValue(_hp), Is.EqualTo((Fixed64)120));
            Assert.That(_effects.ActiveCount, Is.EqualTo(1));
        }

        [Test]
        public void TryActivateAbility_FiresEventWithTrue()
        {
            var spec = CreateSpec();
            spec.Cost = null;
            bool fired = false;
            _abilities.OnAbilityActivated += (_, _, _, ok) => fired = ok;

            _abilities.TryActivateAbility(spec, 0, 1, _ownerAttributes, _targetAttributes, _effects);

            Assert.That(fired, Is.True);
        }

        [Test]
        public void CanActivate_NullSpec_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => _abilities.CanActivate(null, 0, _ownerAttributes));
        }

        [Test]
        public void TryActivateAbility_NullSpec_Throws()
        {
            Assert.Throws<ArgumentNullException>(
                () => _abilities.TryActivateAbility(null, 0, 1, _ownerAttributes, _targetAttributes, _effects));
        }
    }
}
