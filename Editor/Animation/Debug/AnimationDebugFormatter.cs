using System.Text;
using HN.Framework.Core.Level.Logic.Animation;

namespace HN.Framework.Editor.Animation.Debug
{
    /// <summary>
    /// 动画逻辑实例的可读文本描述（供调试窗口与日志复用，便于单元测试）。
    /// </summary>
    public static class AnimationDebugFormatter
    {
        /// <summary>
        /// 生成实例的调试描述。
        /// </summary>
        /// <param name="instance">目标实例。</param>
        public static string Describe(AnimationLogicInstance instance)
        {
            if (instance == null)
            {
                return "<null>";
            }

            var builder = new StringBuilder();
            AnimationStateSnapshot snapshot = instance.Snapshot;

            builder.Append("Instance #").Append(instance.Id).Append('\n');
            builder.Append("  State : ").Append(StateName(instance, instance.CurrentStateHash)).Append('\n');
            builder.Append("  Phase : ").Append(instance.NormalizedTime.ToString("F3")).Append('\n');
            builder.Append("  Speed : ").Append(instance.Speed.ToString("F2"))
                .Append("   LOD : ").Append(instance.LodLevel).Append('\n');

            if (snapshot != null)
            {
                builder.Append("  Transition : ")
                    .Append(snapshot.IsTransitioning ? snapshot.TransitionPolicy.ToString() : "none")
                    .Append('\n');

                for (int i = 0; i < snapshot.Layers.Count; i++)
                {
                    AnimationLayerSnapshot layer = snapshot.Layers[i];
                    builder.Append("  Layer ").Append(i).Append(" : ")
                        .Append(StateName(instance, layer.StateHash))
                        .Append("  w=").Append(layer.Weight.ToString("F2"))
                        .Append("  nt=").Append(layer.NormalizedTime.ToString("F3"))
                        .Append('\n');
                }

                for (int i = 0; i < snapshot.Montages.Count; i++)
                {
                    AnimationMontageLayerSnapshot montage = snapshot.Montages[i];
                    builder.Append("  Montage ").Append(i).Append(" : ")
                        .Append(montage.MontageHash)
                        .Append("  ").Append(montage.Slot)
                        .Append("  w=").Append(montage.Weight.ToString("F2"))
                        .Append("  nt=").Append(montage.NormalizedTime.ToString("F3"))
                        .Append('\n');
                }
            }

            return builder.ToString();
        }

        private static string StateName(AnimationLogicInstance instance, int stateHash)
        {
            if (stateHash == AnimationHash.Empty)
            {
                return "<none>";
            }

            AnimationStateDef state = instance.Definition?.GetState(stateHash);
            return state != null ? state.Name + " (" + stateHash + ")" : stateHash.ToString();
        }
    }
}
