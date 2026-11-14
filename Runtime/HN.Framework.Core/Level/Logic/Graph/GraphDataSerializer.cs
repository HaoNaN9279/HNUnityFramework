using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace HN.Framework.Core.Level.Logic.Graph
{
    /// <summary>
    /// 图数据二进制序列化器。
    /// <para>
    /// 自带极简二进制格式（魔数 <c>HNG1</c>），不依赖任何外部序列化库，
    /// 因此不要求 MemoryPack 源生成器即可在 Unity 工程中保存/加载 <see cref="GraphData"/>。
    /// 领域派生图（如 ControlRig）通过重写 <see cref="GraphData.WriteExtra"/> /
    /// <see cref="GraphData.ReadExtra"/> 扩展自有字段。
    /// </para>
    /// </summary>
    public static class GraphDataSerializer
    {
        /// <summary>文件魔数。</summary>
        public const uint Magic = 0x484E4731u;

        /// <summary>当前格式版本。</summary>
        public const byte Version = 1;

        /// <summary>
        /// 序列化图数据。
        /// </summary>
        /// <param name="graph">图数据；为 <c>null</c> 时返回空数组。</param>
        /// <returns>二进制负载。</returns>
        public static byte[] Serialize(GraphData graph)
        {
            if (graph == null)
            {
                return Array.Empty<byte>();
            }

            using (var stream = new MemoryStream(256))
            using (var writer = new BinaryWriter(stream, Encoding.UTF8))
            {
                writer.Write(Magic);
                writer.Write(Version);

                writer.Write(graph.Id ?? string.Empty);
                writer.Write(graph.Name ?? string.Empty);

                WriteNodes(writer, graph.Nodes);
                WriteEdges(writer, graph.Edges);
                WriteGroups(writer, graph.Groups);

                graph.WriteExtra(writer);
                writer.Flush();

                return stream.ToArray();
            }
        }

        /// <summary>
        /// 反序列化图数据。
        /// </summary>
        /// <param name="data">二进制负载。</param>
        /// <param name="typeName">图类型程序集限定名；为空或无法解析时使用 <see cref="GraphData"/>。</param>
        /// <returns>图数据；负载无效时返回 <c>null</c>。</returns>
        public static GraphData Deserialize(byte[] data, string typeName = null)
        {
            if (data == null || data.Length < 5)
            {
                return null;
            }

            try
            {
                using (var stream = new MemoryStream(data, false))
                using (var reader = new BinaryReader(stream, Encoding.UTF8))
                {
                    if (reader.ReadUInt32() != Magic || reader.ReadByte() != Version)
                    {
                        return null;
                    }

                    GraphData graph = CreateGraph(typeName);
                    graph.Id = reader.ReadString();
                    graph.Name = reader.ReadString();

                    ReadNodes(reader, graph.Nodes);
                    ReadEdges(reader, graph.Edges);
                    ReadGroups(reader, graph.Groups);

                    graph.ReadExtra(reader);
                    return graph;
                }
            }
            catch (Exception)
            {
                // 截断或损坏的负载按“无数据”处理，避免编辑器资产加载阶段抛异常。
                return null;
            }
        }

        /// <summary>
        /// 按类型名创建图实例，失败时回退到 <see cref="GraphData"/>。
        /// </summary>
        /// <param name="typeName">类型程序集限定名。</param>
        /// <returns>图实例。</returns>
        public static GraphData CreateGraph(string typeName)
        {
            if (!string.IsNullOrEmpty(typeName))
            {
                Type type = Type.GetType(typeName);
                if (type != null && typeof(GraphData).IsAssignableFrom(type) && !type.IsAbstract)
                {
                    try
                    {
                        return (GraphData)Activator.CreateInstance(type);
                    }
                    catch (Exception)
                    {
                        // 派生类型缺少无参构造，回退基类实例。
                    }
                }
            }

            return new GraphData();
        }

        private static void WriteNodes(BinaryWriter writer, List<GraphNode> nodes)
        {
            writer.Write(nodes.Count);
            for (int i = 0; i < nodes.Count; i++)
            {
                GraphNode node = nodes[i];
                writer.Write(node.Id ?? string.Empty);
                writer.Write(node.Type ?? string.Empty);
                writer.Write(node.Title != null);
                if (node.Title != null)
                {
                    writer.Write(node.Title);
                }

                writer.Write(node.Position.X);
                writer.Write(node.Position.Y);

                writer.Write(node.Ports.Count);
                for (int p = 0; p < node.Ports.Count; p++)
                {
                    GraphPort port = node.Ports[p];
                    writer.Write(port.Name ?? string.Empty);
                    writer.Write((byte)port.Direction);
                    writer.Write(port.Type ?? string.Empty);
                }

                writer.Write(node.Properties.Count);
                foreach (KeyValuePair<string, string> pair in node.Properties)
                {
                    writer.Write(pair.Key ?? string.Empty);
                    writer.Write(pair.Value ?? string.Empty);
                }
            }
        }

        private static void ReadNodes(BinaryReader reader, List<GraphNode> nodes)
        {
            int count = reader.ReadInt32();
            for (int i = 0; i < count; i++)
            {
                var node = new GraphNode
                {
                    Id = reader.ReadString(),
                    Type = reader.ReadString(),
                };

                if (reader.ReadBoolean())
                {
                    node.Title = reader.ReadString();
                }

                node.Position = new GraphVector2(reader.ReadSingle(), reader.ReadSingle());

                int portCount = reader.ReadInt32();
                for (int p = 0; p < portCount; p++)
                {
                    node.Ports.Add(new GraphPort(
                        reader.ReadString(),
                        (GraphPortDirection)reader.ReadByte(),
                        reader.ReadString()));
                }

                int propertyCount = reader.ReadInt32();
                for (int p = 0; p < propertyCount; p++)
                {
                    node.Properties[reader.ReadString()] = reader.ReadString();
                }

                nodes.Add(node);
            }
        }

        private static void WriteEdges(BinaryWriter writer, List<GraphEdge> edges)
        {
            writer.Write(edges.Count);
            for (int i = 0; i < edges.Count; i++)
            {
                GraphEdge edge = edges[i];
                writer.Write(edge.Id ?? string.Empty);
                writer.Write(edge.SourceNodeId ?? string.Empty);
                writer.Write(edge.SourcePort ?? string.Empty);
                writer.Write(edge.TargetNodeId ?? string.Empty);
                writer.Write(edge.TargetPort ?? string.Empty);
            }
        }

        private static void ReadEdges(BinaryReader reader, List<GraphEdge> edges)
        {
            int count = reader.ReadInt32();
            for (int i = 0; i < count; i++)
            {
                string id = reader.ReadString();
                string sourceNodeId = reader.ReadString();
                string sourcePort = reader.ReadString();
                string targetNodeId = reader.ReadString();
                string targetPort = reader.ReadString();

                edges.Add(new GraphEdge(sourceNodeId, sourcePort, targetNodeId, targetPort, id));
            }
        }

        private static void WriteGroups(BinaryWriter writer, List<GraphGroup> groups)
        {
            writer.Write(groups.Count);
            for (int i = 0; i < groups.Count; i++)
            {
                GraphGroup group = groups[i];
                writer.Write(group.Id ?? string.Empty);
                writer.Write(group.Title ?? string.Empty);

                writer.Write(group.NodeIds.Count);
                for (int n = 0; n < group.NodeIds.Count; n++)
                {
                    writer.Write(group.NodeIds[n] ?? string.Empty);
                }

                writer.Write(group.Position.X);
                writer.Write(group.Position.Y);
                writer.Write(group.Size.X);
                writer.Write(group.Size.Y);
            }
        }

        private static void ReadGroups(BinaryReader reader, List<GraphGroup> groups)
        {
            int count = reader.ReadInt32();
            for (int i = 0; i < count; i++)
            {
                var group = new GraphGroup
                {
                    Id = reader.ReadString(),
                    Title = reader.ReadString(),
                };

                int nodeCount = reader.ReadInt32();
                for (int n = 0; n < nodeCount; n++)
                {
                    group.NodeIds.Add(reader.ReadString());
                }

                group.Position = new GraphVector2(reader.ReadSingle(), reader.ReadSingle());
                group.Size = new GraphVector2(reader.ReadSingle(), reader.ReadSingle());

                groups.Add(group);
            }
        }
    }
}
