using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using HN.Framework.Core.Level.Logic.Animation;
using HN.Framework.Core.Level.Logic.Animation.Skeleton2D;

namespace HN.Framework.Editor.Animation.Skeleton2D
{
    /// <summary>
    /// Spine JSON 导入器：把 Spine 导出的骨骼 / 插槽 / 网格附件 / 骨骼时间轴转换为 <see cref="Skeleton2DData"/>。
    /// </summary>
    /// <remarks>
    /// 覆盖范围（首版）：
    /// 1. `bones`（含父子关系、初始 x/y/rotation/scale，写入绑定值）；
    /// 2. `skins → attachments` 中的 `mesh` 型附件（三角形列表 + 刚性绑定到所属插槽骨骼）；
    /// 3. `slots`（按数组顺序写入 DrawOrder）；
    /// 4. `animations → bones` 的 `rotate` / `translate` / `scale` 时间轴（线性采样）。
    /// 已知限制：加权网格（`vertices` 长度大于顶点数×2）按刚性网格导入；`translate` / `scale` 只保留 X 分量（
    /// <see cref="Skeleton2DKey"/> 单值契约）；`slots` 的 attachment / color 时间轴与 `events` 不导入。
    /// </remarks>
    public sealed class SpineJsonImporter : ISkeleton2DImporter
    {
        /// <inheritdoc />
        public Skeleton2DData Import(string source)
        {
            return Import(source, 0);
        }

        /// <summary>
        /// 导入 Spine JSON。
        /// </summary>
        /// <param name="source">Spine JSON 文本。</param>
        /// <param name="hash">数据哈希，传 0 时由源文本长度与内容计算。</param>
        public Skeleton2DData Import(string source, int hash)
        {
            if (string.IsNullOrEmpty(source))
            {
                throw new ArgumentException("Spine JSON 文本为空。", nameof(source));
            }

            if (!(SpineMiniJson.Parse(source) is Dictionary<string, object> root))
            {
                throw new FormatException("Spine JSON 根节点必须是对象。");
            }

            var data = new Skeleton2DData
            {
                Hash = hash != 0 ? hash : AnimationHash.Compute(source),
            };

            var boneIndices = new Dictionary<string, int>(StringComparer.Ordinal);
            ImportBones(root, data, boneIndices);

            Dictionary<string, Dictionary<string, object>> attachments = CollectAttachments(root);
            ImportSlots(root, data, boneIndices, attachments);
            ImportAnimations(root, data, boneIndices);
            return data;
        }

        #region 骨骼

        private static void ImportBones(Dictionary<string, object> root, Skeleton2DData data,
            Dictionary<string, int> boneIndices)
        {
            if (!root.TryGetValue("bones", out object value) || !(value is List<object> bones))
            {
                return;
            }

            for (int i = 0; i < bones.Count; i++)
            {
                if (!(bones[i] is Dictionary<string, object> bone))
                {
                    continue;
                }

                string name = SpineMiniJson.GetString(bone, "name", string.Empty);
                if (string.IsNullOrEmpty(name))
                {
                    continue;
                }

                double x = SpineMiniJson.GetDouble(bone, "x", 0d);
                double y = SpineMiniJson.GetDouble(bone, "y", 0d);
                double rotation = SpineMiniJson.GetDouble(bone, "rotation", 0d);

                var def = new Skeleton2DBone
                {
                    Name = name,
                    X = x,
                    Y = y,
                    Rotation = rotation,
                    ScaleX = SpineMiniJson.GetDouble(bone, "scaleX", 1d),
                    ScaleY = SpineMiniJson.GetDouble(bone, "scaleY", 1d),
                    BindX = x,
                    BindY = y,
                    BindRotation = rotation,
                };

                string parentName = SpineMiniJson.GetString(bone, "parent", null);
                if (!string.IsNullOrEmpty(parentName) && boneIndices.TryGetValue(parentName, out int parentIndex))
                {
                    def.ParentIndex = parentIndex;
                }

                boneIndices[name] = data.Bones.Count;
                data.Bones.Add(def);
            }
        }

        #endregion

        #region 附件与插槽

        private static Dictionary<string, Dictionary<string, object>> CollectAttachments(Dictionary<string, object> root)
        {
            var result = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            if (!root.TryGetValue("skins", out object value))
            {
                return result;
            }

            IEnumerable<object> skins = value as List<object> ?? new List<object> { value };
            foreach (object skinEntry in skins)
            {
                if (!(skinEntry is Dictionary<string, object> skin))
                {
                    continue;
                }

                if (!skin.TryGetValue("attachments", out object attachmentValue) ||
                    !(attachmentValue is Dictionary<string, object> slots))
                {
                    continue;
                }

                foreach (KeyValuePair<string, object> slotEntry in slots)
                {
                    if (!(slotEntry.Value is Dictionary<string, object> slotAttachments))
                    {
                        continue;
                    }

                    foreach (KeyValuePair<string, object> attachmentEntry in slotAttachments)
                    {
                        if (attachmentEntry.Value is Dictionary<string, object> attachment)
                        {
                            result[slotEntry.Key + "/" + attachmentEntry.Key] = attachment;
                        }
                    }
                }
            }

            return result;
        }

        private static void ImportSlots(Dictionary<string, object> root, Skeleton2DData data,
            Dictionary<string, int> boneIndices, Dictionary<string, Dictionary<string, object>> attachments)
        {
            if (!root.TryGetValue("slots", out object value) || !(value is List<object> slots))
            {
                return;
            }

            for (int i = 0; i < slots.Count; i++)
            {
                if (!(slots[i] is Dictionary<string, object> slot))
                {
                    continue;
                }

                string slotName = SpineMiniJson.GetString(slot, "name", string.Empty);
                string boneName = SpineMiniJson.GetString(slot, "bone", string.Empty);
                if (string.IsNullOrEmpty(slotName) || !boneIndices.TryGetValue(boneName, out int boneIndex))
                {
                    continue;
                }

                var def = new Skeleton2DSlot
                {
                    Name = slotName,
                    BoneIndex = boneIndex,
                    DrawOrder = i,
                };

                string attachmentName = SpineMiniJson.GetString(slot, "attachment", null);
                if (!string.IsNullOrEmpty(attachmentName) &&
                    attachments.TryGetValue(slotName + "/" + attachmentName, out Dictionary<string, object> attachment))
                {
                    Skeleton2DMeshAttachment mesh = ImportMeshAttachment(attachment, attachmentName, boneIndex, boneIndices);
                    if (mesh != null)
                    {
                        def.AttachmentIndex = data.Attachments.Count;
                        data.Attachments.Add(mesh);
                    }
                }

                data.Slots.Add(def);
            }
        }

        private static Skeleton2DMeshAttachment ImportMeshAttachment(Dictionary<string, object> attachment,
            string name, int boneIndex, Dictionary<string, int> boneIndices)
        {
            string type = SpineMiniJson.GetString(attachment, "type", "region");
            if (!string.Equals(type, "mesh", StringComparison.Ordinal) &&
                !string.Equals(type, "linkedmesh", StringComparison.Ordinal))
            {
                return null;
            }

            if (!attachment.TryGetValue("vertices", out object vertexValue) || !(vertexValue is List<object> rawVertices))
            {
                return null;
            }

            int uvCount = 0;
            if (attachment.TryGetValue("uvs", out object uvValue) && uvValue is List<object> uvs)
            {
                uvCount = uvs.Count / 2;
            }

            // Spine 判定规则：顶点数组长度 > 2*UV顶点数 即为加权网格（每顶点「骨骼数 + (骨骼索引,权重)×n + x + y」）
            int rigidCount = rawVertices.Count / 2;
            bool weighted = uvCount > 0 && rawVertices.Count > uvCount * 2;

            if (!weighted)
            {
                int count = rigidCount;
                if (count <= 0)
                {
                    return null;
                }

                var vertices = new double[count * 2];
                for (int i = 0; i < vertices.Length; i++)
                {
                    vertices[i] = SpineMiniJson.ToDouble(rawVertices[i]);
                }

                var rigidBones = new int[count * 4];
                var rigidWeights = new double[count * 4];
                for (int i = 0; i < rigidBones.Length; i++)
                {
                    rigidBones[i] = -1;
                }

                // 刚性绑定：每顶点只用所属插槽骨骼、权重 1
                for (int i = 0; i < count; i++)
                {
                    rigidBones[i * 4] = boneIndex;
                    rigidWeights[i * 4] = 1d;
                }

                return new Skeleton2DMeshAttachment
                {
                    Name = name,
                    VertexCount = count,
                    Vertices = vertices,
                    Bones = rigidBones,
                    Weights = rigidWeights,
                };
            }

            int[] attachmentBones = ResolveAttachmentBones(attachment, boneIndices, boneIndex);
            var vertexList = new List<double>();
            var boneList = new List<int>();
            var weightList = new List<double>();

            int cursor = 0;
            while (cursor < rawVertices.Count)
            {
                int bonesPerVertex = (int)SpineMiniJson.ToDouble(rawVertices[cursor++]);
                if (bonesPerVertex < 0 || cursor + (bonesPerVertex * 2) + 2 > rawVertices.Count)
                {
                    break;
                }

                var localBones = new int[4] { -1, -1, -1, -1 };
                var localWeights = new double[4];
                for (int k = 0; k < bonesPerVertex && k < 4; k++)
                {
                    int boneSlot = (int)SpineMiniJson.ToDouble(rawVertices[cursor++]);
                    double weight = SpineMiniJson.ToDouble(rawVertices[cursor++]);
                    localBones[k] = boneSlot >= 0 && boneSlot < attachmentBones.Length
                        ? attachmentBones[boneSlot]
                        : boneIndex;
                    localWeights[k] = weight;
                }

                double x = SpineMiniJson.ToDouble(rawVertices[cursor++]);
                double y = SpineMiniJson.ToDouble(rawVertices[cursor++]);

                vertexList.Add(x);
                vertexList.Add(y);
                for (int k = 0; k < 4; k++)
                {
                    boneList.Add(localBones[k]);
                    weightList.Add(localWeights[k]);
                }
            }

            int vertexCount = vertexList.Count / 2;
            if (vertexCount <= 0)
            {
                return null;
            }

            return new Skeleton2DMeshAttachment
            {
                Name = name,
                VertexCount = vertexCount,
                Vertices = vertexList.ToArray(),
                Bones = boneList.ToArray(),
                Weights = weightList.ToArray(),
            };
        }

        /// <summary>
        /// 解析 mesh 附件自带的 <c>bones</c> 数组（骨骼名列表）；缺失时回退为插槽骨骼。
        /// </summary>
        private static int[] ResolveAttachmentBones(Dictionary<string, object> attachment,
            Dictionary<string, int> boneIndices, int fallbackBoneIndex)
        {
            if (attachment.TryGetValue("bones", out object value) && value is List<object> names && names.Count > 0)
            {
                var result = new int[names.Count];
                for (int i = 0; i < names.Count; i++)
                {
                    string boneName = names[i] as string;
                    result[i] = !string.IsNullOrEmpty(boneName) && boneIndices.TryGetValue(boneName, out int index)
                        ? index
                        : fallbackBoneIndex;
                }

                return result;
            }

            return new[] { fallbackBoneIndex };
        }

        #endregion

        #region 动画

        private static void ImportAnimations(Dictionary<string, object> root, Skeleton2DData data,
            Dictionary<string, int> boneIndices)
        {
            if (!root.TryGetValue("animations", out object value) ||
                !(value is Dictionary<string, object> animations))
            {
                return;
            }

            foreach (KeyValuePair<string, object> entry in animations)
            {
                if (!(entry.Value is Dictionary<string, object> animation))
                {
                    continue;
                }

                var def = new Skeleton2DAnimation
                {
                    Hash = AnimationHash.Compute(entry.Key),
                    Name = entry.Key,
                    Loop = true,
                };

                ImportBoneTimelines(animation, def, boneIndices);
                data.Animations.Add(def);
            }
        }

        private static void ImportBoneTimelines(Dictionary<string, object> animation, Skeleton2DAnimation def,
            Dictionary<string, int> boneIndices)
        {
            if (!animation.TryGetValue("bones", out object value) ||
                !(value is Dictionary<string, object> bones))
            {
                return;
            }

            foreach (KeyValuePair<string, object> boneEntry in bones)
            {
                if (!boneIndices.TryGetValue(boneEntry.Key, out int boneIndex) ||
                    !(boneEntry.Value is Dictionary<string, object> schedules))
                {
                    continue;
                }

                AddTimeline(schedules, "rotate", "angle", Skeleton2DTimelineType.Rotate, boneIndex, def);
                AddTimeline(schedules, "translate", "x", Skeleton2DTimelineType.Translate, boneIndex, def);
                AddTimeline(schedules, "scale", "x", Skeleton2DTimelineType.Scale, boneIndex, def);
            }
        }

        private static void AddTimeline(Dictionary<string, object> schedules, string key, string valueKey,
            Skeleton2DTimelineType type, int boneIndex, Skeleton2DAnimation def)
        {
            if (!schedules.TryGetValue(key, out object value) || !(value is List<object> keys) || keys.Count == 0)
            {
                return;
            }

            var timeline = new Skeleton2DTimeline { Type = type, TargetIndex = boneIndex };
            for (int i = 0; i < keys.Count; i++)
            {
                if (!(keys[i] is Dictionary<string, object> keyFrame))
                {
                    continue;
                }

                double time = SpineMiniJson.GetDouble(keyFrame, "time", 0d);
                double frameValue = SpineMiniJson.GetDouble(keyFrame, valueKey, 0d);
                timeline.AddKey(time, frameValue);
                if (time > def.Duration)
                {
                    def.Duration = time;
                }
            }

            if (timeline.Keys.Count > 0)
            {
                def.Timelines.Add(timeline);
            }
        }

        #endregion
    }

    /// <summary>
    /// Spine JSON 解析所需的最小 JSON 读取器（对象 → Dictionary，数组 → List，数字 → double）。
    /// </summary>
    internal static class SpineMiniJson
    {
        public static object Parse(string json)
        {
            int index = 0;
            object result = ParseValue(json, ref index);
            SkipWhitespace(json, ref index);
            return result;
        }

        public static string GetString(Dictionary<string, object> node, string key, string fallback)
        {
            return node.TryGetValue(key, out object value) && value is string text ? text : fallback;
        }

        public static double GetDouble(Dictionary<string, object> node, string key, double fallback)
        {
            return node.TryGetValue(key, out object value) ? ToDouble(value) : fallback;
        }

        public static double ToDouble(object value)
        {
            switch (value)
            {
                case double number:
                    return number;
                case string text when double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed):
                    return parsed;
                case bool flag:
                    return flag ? 1d : 0d;
                default:
                    return 0d;
            }
        }

        private static object ParseValue(string json, ref int index)
        {
            SkipWhitespace(json, ref index);
            if (index >= json.Length)
            {
                throw new FormatException("JSON 意外结束。");
            }

            char token = json[index];
            switch (token)
            {
                case '{':
                    return ParseObject(json, ref index);
                case '[':
                    return ParseArray(json, ref index);
                case '"':
                    return ParseString(json, ref index);
                case 't':
                    Expect(json, ref index, "true");
                    return true;
                case 'f':
                    Expect(json, ref index, "false");
                    return false;
                case 'n':
                    Expect(json, ref index, "null");
                    return null;
                default:
                    return ParseNumber(json, ref index);
            }
        }

        private static Dictionary<string, object> ParseObject(string json, ref int index)
        {
            var result = new Dictionary<string, object>(StringComparer.Ordinal);
            index++; // '{'
            SkipWhitespace(json, ref index);
            if (index < json.Length && json[index] == '}')
            {
                index++;
                return result;
            }

            while (true)
            {
                SkipWhitespace(json, ref index);
                string key = ParseString(json, ref index);
                SkipWhitespace(json, ref index);
                if (index >= json.Length || json[index] != ':')
                {
                    throw new FormatException("预期 ':'。");
                }

                index++;
                result[key] = ParseValue(json, ref index);

                SkipWhitespace(json, ref index);
                if (index >= json.Length)
                {
                    throw new FormatException("JSON 意外结束于对象。");
                }

                if (json[index] == ',')
                {
                    index++;
                    continue;
                }

                if (json[index] == '}')
                {
                    index++;
                    return result;
                }

                throw new FormatException("对象内出现意外字符。");
            }
        }

        private static List<object> ParseArray(string json, ref int index)
        {
            var result = new List<object>();
            index++; // '['
            SkipWhitespace(json, ref index);
            if (index < json.Length && json[index] == ']')
            {
                index++;
                return result;
            }

            while (true)
            {
                result.Add(ParseValue(json, ref index));
                SkipWhitespace(json, ref index);
                if (index >= json.Length)
                {
                    throw new FormatException("JSON 意外结束于数组。");
                }

                if (json[index] == ',')
                {
                    index++;
                    continue;
                }

                if (json[index] == ']')
                {
                    index++;
                    return result;
                }

                throw new FormatException("数组内出现意外字符。");
            }
        }

        private static string ParseString(string json, ref int index)
        {
            if (index >= json.Length || json[index] != '"')
            {
                throw new FormatException("预期字符串起始引号。");
            }

            index++;
            var builder = new StringBuilder();
            while (index < json.Length)
            {
                char current = json[index++];
                if (current == '"')
                {
                    return builder.ToString();
                }

                if (current != '\\')
                {
                    builder.Append(current);
                    continue;
                }

                if (index >= json.Length)
                {
                    break;
                }

                char escape = json[index++];
                switch (escape)
                {
                    case 'n':
                        builder.Append('\n');
                        break;
                    case 't':
                        builder.Append('\t');
                        break;
                    case 'r':
                        builder.Append('\r');
                        break;
                    case 'b':
                        builder.Append('\b');
                        break;
                    case 'f':
                        builder.Append('\f');
                        break;
                    case 'u':
                        if (index + 4 <= json.Length)
                        {
                            string hex = json.Substring(index, 4);
                            index += 4;
                            if (ushort.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ushort code))
                            {
                                builder.Append((char)code);
                            }
                        }

                        break;
                    default:
                        builder.Append(escape);
                        break;
                }
            }

            throw new FormatException("字符串未闭合。");
        }

        private static double ParseNumber(string json, ref int index)
        {
            int start = index;
            while (index < json.Length)
            {
                char current = json[index];
                if (current == '-' || current == '+' || current == '.' || current == 'e' || current == 'E' ||
                    (current >= '0' && current <= '9'))
                {
                    index++;
                    continue;
                }

                break;
            }

            string token = json.Substring(start, index - start);
            if (!double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out double number))
            {
                throw new FormatException("非法数字：" + token);
            }

            return number;
        }

        private static void Expect(string json, ref int index, string literal)
        {
            if (index + literal.Length > json.Length)
            {
                throw new FormatException("预期字面量：" + literal);
            }

            for (int i = 0; i < literal.Length; i++)
            {
                if (json[index + i] != literal[i])
                {
                    throw new FormatException("预期字面量：" + literal);
                }
            }

            index += literal.Length;
        }

        private static void SkipWhitespace(string json, ref int index)
        {
            while (index < json.Length)
            {
                char current = json[index];
                if (current == ' ' || current == '\t' || current == '\n' || current == '\r')
                {
                    index++;
                    continue;
                }

                break;
            }
        }
    }
}
