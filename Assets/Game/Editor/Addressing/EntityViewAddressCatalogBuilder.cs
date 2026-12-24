using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.AddressableAssets.Settings.GroupSchemas;
using UnityEngine;

namespace LGame.Game.Editor
{
    /// <summary>从 Addressables 配置生成实体表现地址清单。</summary>
    public static class EntityViewAddressCatalogBuilder
    {
        private const string OutputPath =
            "Assets/Game/Runtime/Features/Entities/Addressing/EntityViewAddresses.Generated.cs";

        /// <summary>扫描构建中的 Addressables 条目（含文件夹子项），收录参与构建且地址进入目录的 Prefab，不要求预挂组件。</summary>
        [MenuItem("Tools/Entities/Rebuild View Address Catalog")]
        public static void Rebuild()
        {
            AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.Settings;
            if (settings == null)
            {
                Debug.LogWarning("Addressables settings not found; generated an empty view address catalog.");
                Write(Array.Empty<string>());
                return;
            }

            var addresses = new HashSet<string>(StringComparer.Ordinal);
            var entries = new List<AddressableAssetEntry>();
            settings.GetAllAssets(entries, false, group =>
            {
                BundledAssetGroupSchema schema = group.GetSchema<BundledAssetGroupSchema>();
                return schema != null && schema.IncludeInBuild && schema.IncludeAddressInCatalog;
            });

            foreach (AddressableAssetEntry entry in entries)
            {
                if (string.IsNullOrWhiteSpace(entry.address)
                    || !entry.AssetPath.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(entry.AssetPath);
                if (prefab != null)
                {
                    addresses.Add(entry.address);
                }
            }

            string[] sorted = addresses.OrderBy(address => address, StringComparer.Ordinal).ToArray();
            Write(sorted);
            Debug.Log("View address catalog rebuilt: " + sorted.Length + " entries.");
        }

        private static void Write(IReadOnlyList<string> addresses)
        {
            var builder = new StringBuilder();
            builder.AppendLine("namespace LGame.Game.Entities");
            builder.AppendLine("{");
            builder.AppendLine("    /// <summary>由编辑器生成的可加载地址清单；内容来自 Addressables 配置。</summary>");
            builder.AppendLine("    public static class EntityViewAddresses");
            builder.AppendLine("    {");
            builder.AppendLine("        /// <summary>当前可用于实体表现的稳定地址。</summary>");
            builder.AppendLine("        public static readonly string[] All =");
            builder.AppendLine("        {");
            foreach (string address in addresses)
            {
                builder.Append("            \"");
                foreach (char character in address)
                {
                    if (character == '"' || character == '\\')
                    {
                        builder.Append('\\').Append(character);
                    }
                    else if (char.IsControl(character) || character == '\u2028' || character == '\u2029')
                    {
                        builder.Append("\\u").Append(((int)character).ToString("x4"));
                    }
                    else
                    {
                        builder.Append(character);
                    }
                }

                builder.AppendLine("\",");
            }

            builder.AppendLine("        };");
            builder.AppendLine("    }");
            builder.AppendLine("}");

            string directory = Path.GetDirectoryName(Path.GetFullPath(OutputPath));
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(OutputPath, builder.ToString().Replace("\r\n", "\n"), new UTF8Encoding(false));
            AssetDatabase.Refresh();
        }
    }
}
