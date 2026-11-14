using System;
using HN.Framework.Core.Level.Logic.Animation.ControlRig;
using HN.Framework.Core.Level.Logic.Graph;
using HN.Framework.Editor.Graph;
using UnityEditor;

namespace HN.Framework.Editor.Animation.ControlRig
{
    /// <summary>
    /// ControlRig 节点图编辑器（复用 E2 图编辑器：工具栏、保存加载、JSON 导入导出、校验）。
    /// 画布展示节点与连线；控制点列表由 <see cref="AnimationControlRigWindow"/> 维护，
    /// 两者共用同一份 <see cref="ControlRigGraph"/> 数据的持久化格式。
    /// </summary>
    public class ControlRigGraphWindow : GraphEditorWindow
    {
        /// <summary>打开窗口。</summary>
        [MenuItem("HN/Framework/Animation/ControlRig 图")]
        public static void Open()
        {
            Open<ControlRigGraphWindow>("ControlRig 图");
        }

        /// <inheritdoc />
        protected override string GraphDisplayName => "ControlRig";

        /// <inheritdoc />
        protected override string CategoryFilter => "ControlRig";

        /// <inheritdoc />
        protected override GraphData CreateDefaultGraph()
        {
            return new ControlRigGraph(Guid.NewGuid().ToString("N"), GraphDisplayName);
        }
    }
}
