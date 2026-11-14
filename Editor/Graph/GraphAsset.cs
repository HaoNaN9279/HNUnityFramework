using System;
using HN.Framework.Core.Level.Logic.Graph;
using UnityEngine;

namespace HN.Framework.Editor.Graph
{
    /// <summary>
    /// 图数据资产。以 <see cref="GraphDataSerializer"/> 的二进制负载持久化 <see cref="GraphData"/>，
    /// 支持领域派生的图类型（派生字段通过 <see cref="GraphData.WriteExtra"/> / <see cref="GraphData.ReadExtra"/> 扩展）。
    /// <para>
    /// 该实现不依赖 MemoryPack 源生成器，可在仅引用 <c>MemoryPack.Core.dll</c> 的工程中正常工作。
    /// </para>
    /// </summary>
    public class GraphAsset : ScriptableObject
    {
        [SerializeField]
        private byte[] _payload;

        [SerializeField]
        private string _graphTypeName;

        /// <summary>是否包含有效负载。</summary>
        public bool HasPayload => _payload != null && _payload.Length > 0;

        /// <summary>图数据的类型名（程序集限定名）。</summary>
        public string GraphTypeName => _graphTypeName;

        /// <summary>
        /// 读取图中的数据。
        /// </summary>
        /// <returns>反序列化后的图数据；无负载时返回已初始化的空图。</returns>
        public GraphData Load()
        {
            if (!HasPayload)
            {
                return GraphDataSerializer.CreateGraph(_graphTypeName);
            }

            GraphData graph = GraphDataSerializer.Deserialize(_payload, _graphTypeName);
            return graph ?? GraphDataSerializer.CreateGraph(_graphTypeName);
        }

        /// <summary>
        /// 写入图数据。
        /// </summary>
        /// <param name="graph">要写入的图数据。</param>
        public void SetGraph(GraphData graph)
        {
            if (graph == null)
            {
                _payload = null;
                _graphTypeName = null;
                return;
            }

            _graphTypeName = graph.GetType().AssemblyQualifiedName;
            _payload = GraphDataSerializer.Serialize(graph);
        }

        /// <summary>
        /// 图数据类型的显示名（去掉程序集信息，供编辑器展示）。
        /// </summary>
        public string GraphTypeShortName
        {
            get
            {
                if (string.IsNullOrEmpty(_graphTypeName))
                {
                    return nameof(GraphData);
                }

                var type = Type.GetType(_graphTypeName);
                return type != null ? type.Name : _graphTypeName;
            }
        }
    }
}
