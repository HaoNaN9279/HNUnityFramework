using HN.Framework.Core.Level.Logic.Animation;
using HN.Framework.Unity.Driver.Platform;
using HN.Framework.Unity.Level.View.Animation.Lod;
using UnityEngine;

namespace HN.Framework.Unity.Level.View.Animation
{
    /// <summary>
    /// 动画逻辑实例的 MonoBehaviour 桥接组件。
    /// </summary>
    /// <remarks>
    /// 与 <c>AIAgentComponent</c> 同构：创建 <see cref="AnimationLogicInstance"/> 并注册到
    /// <c>GameWorld.AnimationLogicSystem</c>，由 GameWorld 统一 Tick（逻辑时间基准）；
    /// 表现层只在 LateUpdate 消费快照，不参与状态决策。
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class AnimationLogicAgent : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("表现层代表，为空时自动从当前节点获取。")]
        private AnimationRepresentation _representation;

        [SerializeField]
        [Tooltip("LOD 驱动，为空时自动从当前节点获取。")]
        private AnimationLodDriver _lodDriver;

        [SerializeField]
        [Tooltip("用于读取速度/着地状态的刚体，可空。")]
        private Rigidbody _body;

        [SerializeField]
        [Tooltip("用于读取着地状态的 CharacterController，可空。")]
        private CharacterController _controller;

        private GameWorldDriver _driver;
        private AnimationLogicInstance _instance;

        /// <summary>逻辑实例（未初始化时为 <c>null</c>）。</summary>
        public AnimationLogicInstance Instance
        {
            get { return _instance; }
        }

        /// <summary>表现层代表。</summary>
        public AnimationRepresentation Representation
        {
            get { return _representation; }
        }

        private void Awake()
        {
            if (_representation == null)
            {
                _representation = GetComponent<AnimationRepresentation>();
            }

            if (_lodDriver == null)
            {
                _lodDriver = GetComponent<AnimationLodDriver>();
            }

            if (_body == null)
            {
                _body = GetComponent<Rigidbody>();
            }

            if (_controller == null)
            {
                _controller = GetComponent<CharacterController>();
            }

            _driver = FindFirstObjectByType<GameWorldDriver>();
        }

        /// <summary>
        /// 以指定状态机定义创建并注册逻辑实例。
        /// </summary>
        /// <param name="definition">状态机定义。</param>
        /// <returns>成功创建返回 <c>true</c>。</returns>
        public bool Initialize(AnimationStateMachineDef definition)
        {
            if (definition == null)
            {
                return false;
            }

            AnimationLogicSystem system = _driver != null ? _driver.World?.AnimationLogicSystem : null;
            if (system == null)
            {
                return false;
            }

            if (_instance != null)
            {
                system.Unregister(_instance);
            }

            _instance = system.Create(definition);
            return true;
        }

        private void LateUpdate()
        {
            if (_instance == null)
            {
                return;
            }

            PushWorldSnapshot(_instance);
            _lodDriver?.TickLod(_instance, _representation);
            _representation?.ApplySnapshot(_instance.Snapshot);
        }

        private void PushWorldSnapshot(AnimationLogicInstance instance)
        {
            AnimationWorldSnapshot world = AnimationWorldSnapshot.Idle;

            if (_body != null)
            {
                Vector3 velocity = _body.velocity;
                world.Velocity = new AnimationVector(velocity.x, velocity.y, velocity.z);
            }
            else if (_controller != null)
            {
                Vector3 velocity = _controller.velocity;
                world.Velocity = new AnimationVector(velocity.x, velocity.y, velocity.z);
            }

            if (_controller != null)
            {
                world.Grounded = _controller.isGrounded;
            }

            instance.World = world;
        }

        private void OnDestroy()
        {
            _driver?.World?.AnimationLogicSystem?.Unregister(_instance);
            _instance = null;
        }
    }
}
