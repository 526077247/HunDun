using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace HunDun.BundleEditor
{
    /// <summary>
    /// bundle 定义：一个包 = 一份文件夹列表 + 三个开关。纯 BCL，编辑器插件与
    /// Tools/BuildPack CLI 共用同一份文件，保证「面板所见」==「构建所读」。
    /// 本文件不含任何 Godot/Editor API，因此不需要 #if TOOLS。
    /// </summary>
    public sealed class BundleDef
    {
        [JsonPropertyName("name")]
        public string Name { get; set; } = "";

        [JsonPropertyName("folders")]
        public List<string> Folders { get; set; } = new List<string>();

        /// <summary>首包是否已内置该组资源的基线；true 且 hash 变化 → 挂补丁 pck 覆盖。</summary>
        [JsonPropertyName("builtin")]
        public bool Builtin { get; set; } = true;

        /// <summary>按需包，允许不下载。</summary>
        [JsonPropertyName("optional")]
        public bool Optional { get; set; }

        public override string ToString()
        {
            return $"{Name} ({Folders.Count} folders)";
        }
    }

    public sealed class BundleConfigDoc
    {
        [JsonPropertyName("version")]
        public int Version { get; set; } = 1;

        [JsonPropertyName("channel")]
        public string Channel { get; set; } = "googleplay";

        [JsonPropertyName("bundles")]
        public List<BundleDef> Bundles { get; set; } = new List<BundleDef>();
    }

    public sealed class VerifyIssue
    {
        [JsonPropertyName("level")]
        public string Level { get; set; } = "error";

        [JsonPropertyName("message")]
        public string Message { get; set; } = "";

        public VerifyIssue() { }

        public VerifyIssue(string level, string message)
        {
            Level = level;
            Message = message;
        }

        public override string ToString()
        {
            return Level == "error" ? "[错误] " + Message : "[提示] " + Message;
        }
    }

    /// <summary>某个 bundle 展开后的文件集合。</summary>
    public sealed class BundleExpandResult
    {
        /// <summary>Godot 资源（.tscn/.tres/.png...），走 customized_files 的 keep。</summary>
        public List<string> ResourceFiles = new List<string>();

        /// <summary>非资源文件（.bytes/.dll/.pdb/.json...），customized 会跳过 TextFile，只能走 include_filter。</summary>
        public List<string> RawFiles = new List<string>();

        public long TotalBytes;

        public int Count => ResourceFiles.Count + RawFiles.Count;
    }

    public static class BundleConfigStore
    {
        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true,
        };

        public static BundleConfigDoc Load(string path)
        {
            string json = File.ReadAllText(path, Encoding.UTF8);
            BundleConfigDoc doc = JsonSerializer.Deserialize<BundleConfigDoc>(json, Options);
            if (doc == null || doc.Bundles == null)
            {
                throw new InvalidDataException("bundles.json 格式错误: " + path);
            }
            return doc;
        }

        public static void Save(string path, BundleConfigDoc doc)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            string json = JsonSerializer.Serialize(doc, Options);
            File.WriteAllText(path, json, new UTF8Encoding(false));
        }
    }

    public static class BundleCollector
    {
        /// <summary>customized 收集阶段会 continue 掉的非资源扩展名，必须改走 include_filter。</summary>
        private static readonly HashSet<string> RawExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".bytes", ".dll", ".pdb", ".json", ".cfg", ".txt", ".index", ".md"
        };

        private static readonly HashSet<string> IgnoredExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".import"
        };

        /// <summary>res://AssetsPackage/Config → {projectRoot}/AssetsPackage/Config</summary>
        public static string ToAbsolute(string projectRoot, string resPath)
        {
            string p = resPath.Replace('\\', '/');
            if (p.StartsWith("res://", StringComparison.Ordinal))
            {
                p = p.Substring("res://".Length);
            }
            return Path.GetFullPath(Path.Combine(projectRoot, p.Replace('/', Path.DirectorySeparatorChar)));
        }

        public static string ToResPath(string projectRoot, string absolutePath)
        {
            string full = Path.GetFullPath(absolutePath).Replace('\\', '/');
            string root = Path.GetFullPath(projectRoot).Replace('\\', '/').TrimEnd('/');
            if (!full.StartsWith(root + "/", StringComparison.OrdinalIgnoreCase))
            {
                return "";
            }
            return "res://" + full.Substring(root.Length + 1);
        }

        public static BundleExpandResult Expand(string projectRoot, IEnumerable<string> folders)
        {
            BundleExpandResult result = new BundleExpandResult();
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);

            foreach (string folder in folders)
            {
                string abs = ToAbsolute(projectRoot, folder);
                if (!Directory.Exists(abs))
                {
                    continue;
                }
                foreach (string file in Directory.GetFiles(abs, "*", SearchOption.AllDirectories))
                {
                    string ext = Path.GetExtension(file);
                    if (IgnoredExtensions.Contains(ext))
                    {
                        continue;
                    }
                    string res = ToResPath(projectRoot, file);
                    if (res.Length == 0 || !seen.Add(res))
                    {
                        continue;
                    }
                    if (RawExtensions.Contains(ext))
                    {
                        result.RawFiles.Add(res);
                    }
                    else
                    {
                        result.ResourceFiles.Add(res);
                    }
                    try
                    {
                        result.TotalBytes += new FileInfo(file).Length;
                    }
                    catch (IOException)
                    {
                        // 体积只用于预览，读不到不影响构建
                    }
                }
            }

            result.ResourceFiles.Sort(StringComparer.Ordinal);
            result.RawFiles.Sort(StringComparer.Ordinal);
            return result;
        }

        /// <summary>
        /// 把 raw 文件转成「该包专属」的 include_filter glob。
        /// 必须写全路径前缀：_edit_files_with_filter 遍历整个项目真实目录，
        /// *.dll 这类裸 glob 会把无关 dll 串进每个 pck。
        /// res://AssetsPackage/Config/Chinese.bytes → AssetsPackage/Config/*.bytes
        /// </summary>
        public static string BuildIncludeFilter(IEnumerable<string> rawResPaths)
        {
            HashSet<string> filters = new HashSet<string>(StringComparer.Ordinal);
            foreach (string res in rawResPaths)
            {
                string p = res.StartsWith("res://", StringComparison.Ordinal) ? res.Substring(6) : res;
                string dir = Path.GetDirectoryName(p.Replace('/', Path.DirectorySeparatorChar)) ?? "";
                dir = dir.Replace('\\', '/');
                string ext = Path.GetExtension(p);
                filters.Add((dir.Length > 0 ? dir + "/" : "") + "*" + ext);
            }
            return string.Join(",", filters.OrderBy(x => x, StringComparer.Ordinal));
        }

        /// <summary>生成 cfg 里 customized_files 的 Dictionary 字面量（单行，根必须 remove）。</summary>
        public static string BuildCustomizedFiles(IEnumerable<string> resourceResPaths)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("{\"res://\": \"remove\"");
            foreach (string res in resourceResPaths)
            {
                sb.Append(", \"").Append(res.Replace("\\", "\\\\").Replace("\"", "\\\"")).Append("\": \"keep\"");
            }
            sb.Append('}');
            return sb.ToString();
        }
    }

    public static class BundleValidator
    {
        private static readonly Regex NameRegex = new Regex("^[a-z][a-z0-9_]*$", RegexOptions.Compiled);
        private static readonly Regex ExtResourceRegex =
            new Regex("path=\"(res://[^\"]+)\"", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        public const string InitSceneRel = "AssetsPackage/Scenes/InitScene/Init.tscn";
        public const string UpdateUiFolder = "AssetsPackage/UI/UIUpdate";
        public const string CodeFolder = "AssetsPackage/Code/Hotfix";

        public static List<VerifyIssue> Verify(BundleConfigDoc doc, string projectRoot)
        {
            List<VerifyIssue> issues = new List<VerifyIssue>();
            if (doc.Bundles.Count == 0)
            {
                issues.Add(new VerifyIssue("error", "至少需要一个 bundle"));
                return issues;
            }

            // 1. 名称合法且唯一
            HashSet<string> names = new HashSet<string>(StringComparer.Ordinal);
            foreach (BundleDef b in doc.Bundles)
            {
                if (string.IsNullOrWhiteSpace(b.Name) || !NameRegex.IsMatch(b.Name))
                {
                    issues.Add(new VerifyIssue("error", $"bundle 名称非法（需小写字母/数字/下划线）: '{b.Name}'"));
                }
                else if (!names.Add(b.Name))
                {
                    issues.Add(new VerifyIssue("error", $"bundle 名称重复: {b.Name}"));
                }
            }

            // 2. 展开 + 唯一归属 + 文件夹存在
            Dictionary<string, BundleExpandResult> expanded = new Dictionary<string, BundleExpandResult>();
            Dictionary<string, string> owner = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (BundleDef b in doc.Bundles)
            {
                if (b.Folders.Count == 0)
                {
                    issues.Add(new VerifyIssue("error", $"{b.Name}: 文件夹列表为空"));
                }
                foreach (string folder in b.Folders)
                {
                    string abs = BundleCollector.ToAbsolute(projectRoot, folder);
                    if (!Directory.Exists(abs))
                    {
                        issues.Add(new VerifyIssue("error", $"{b.Name}: 文件夹不存在 {folder}"));
                    }
                }
                BundleExpandResult ex = BundleCollector.Expand(projectRoot, b.Folders);
                expanded[b.Name] = ex;
                if (ex.Count == 0)
                {
                    issues.Add(new VerifyIssue("error", $"{b.Name}: 展开后无文件"));
                }
                foreach (string res in ex.ResourceFiles.Concat(ex.RawFiles))
                {
                    if (owner.TryGetValue(res, out string other))
                    {
                        issues.Add(new VerifyIssue("error", $"路径归属冲突: {res} 同时属于 {other} 与 {b.Name}"));
                    }
                    else
                    {
                        owner[res] = b.Name;
                    }
                }
            }

            // 3. Init.tscn 不得进任何 bundle（主场景在挂载前已实例化）
            string initRes = "res://" + InitSceneRel;
            if (owner.ContainsKey(initRes))
            {
                issues.Add(new VerifyIssue("error", $"Init.tscn 不得出现在任何 bundle（当前: {owner[initRes]}）"));
            }

            // 4. 更新 UI 允许热更，但首包必须有可运行基线，且必须与 Code.dll 同包（原子更新）
            string updateUiRes = "res://" + UpdateUiFolder;
            string codeRes = "res://" + CodeFolder;
            string updateOwner = FindOwner(owner, updateUiRes);
            string codeOwner = FindOwner(owner, codeRes);
            if (string.IsNullOrEmpty(updateOwner))
            {
                issues.Add(new VerifyIssue("error", "更新 UI 文件夹必须被某个 bundle 覆盖（当前无）"));
            }
            else
            {
                BundleDef uiBundle = doc.Bundles.FirstOrDefault(x => x.Name == updateOwner);
                if (uiBundle != null && !uiBundle.Builtin)
                {
                    issues.Add(new VerifyIssue("error", $"更新 UI 所在包 {updateOwner} 必须 builtin=true（首包要有可运行基线）"));
                }
                if (!string.IsNullOrEmpty(codeOwner) && codeOwner != updateOwner)
                {
                    issues.Add(new VerifyIssue("warning",
                        $"更新 UI({updateOwner}) 与 Code.dll({codeOwner}) 不同包，需标记原子更新组；建议配进同一个包"));
                }
                if (string.IsNullOrEmpty(codeOwner))
                {
                    issues.Add(new VerifyIssue("error", "Code/Hotfix 必须被某个 builtin=true 的 bundle 覆盖"));
                }
            }

            // 5. Config 名单 == LangType 枚举 ∪ [Config] 类名（运行时反射名单的构建期断言）
            string repoRoot = Path.GetFullPath(Path.Combine(projectRoot, ".."));
            VerifyConfigNames(repoRoot, projectRoot, issues);

            // 6. 依赖图：ext_resource 目标必须落在某个包或首包，且非 optional 不能依赖 optional
            Dictionary<string, HashSet<string>> deps = new Dictionary<string, HashSet<string>>();
            foreach (KeyValuePair<string, string> kv in owner)
            {
                string res = kv.Key;
                string ext = Path.GetExtension(res).ToLowerInvariant();
                if (ext != ".tscn" && ext != ".tres")
                {
                    continue;
                }
                string abs = BundleCollector.ToAbsolute(projectRoot, res);
                if (!File.Exists(abs))
                {
                    continue;
                }
                foreach (Match m in ExtResourceRegex.Matches(File.ReadAllText(abs)))
                {
                    string target = m.Groups[1].Value.Replace('\\', '/');
                    if (!owner.TryGetValue(target, out string targetOwner))
                    {
                        // 宿主脚本（Scripts/Mono/*.cs）、project.godot 等不归属任何 bundle，属正常
                        if (!target.Contains("/Scripts/Mono/"))
                        {
                            issues.Add(new VerifyIssue("warning", $"{res} 引用了未归属资源: {target}"));
                        }
                        continue;
                    }
                    if (targetOwner == kv.Value)
                    {
                        continue;
                    }
                    if (!deps.ContainsKey(kv.Value))
                    {
                        deps[kv.Value] = new HashSet<string>(StringComparer.Ordinal);
                    }
                    deps[kv.Value].Add(targetOwner);
                }
            }
            foreach (KeyValuePair<string, HashSet<string>> kv in deps)
            {
                BundleDef from = doc.Bundles.FirstOrDefault(x => x.Name == kv.Key);
                foreach (string to in kv.Value)
                {
                    BundleDef target = doc.Bundles.FirstOrDefault(x => x.Name == to);
                    if (from != null && target != null && !from.Optional && target.Optional)
                    {
                        issues.Add(new VerifyIssue("error", $"必下包 {from.Name} 依赖了可选包 {to}"));
                    }
                }
            }
            foreach (string a in deps.Keys)
            {
                if (deps.TryGetValue(a, out HashSet<string> outs))
                {
                    foreach (string b in outs)
                    {
                        if (deps.TryGetValue(b, out HashSet<string> back) && back.Contains(a))
                        {
                            issues.Add(new VerifyIssue("warning", $"存在互相依赖 {a} ↔ {b}，建议把共享资源下沉到同一包"));
                        }
                    }
                }
            }

            return issues;
        }

        private static string FindOwner(Dictionary<string, string> owner, string folder)
        {
            foreach (KeyValuePair<string, string> kv in owner)
            {
                if (kv.Key.StartsWith(folder + "/", StringComparison.Ordinal))
                {
                    return kv.Value;
                }
            }
            return "";
        }

        private static void VerifyConfigNames(string repoRoot, string projectRoot, List<VerifyIssue> issues)
        {
            string langFile = Path.Combine(repoRoot, "Code", "Module", "Const", "LangType.cs");
            string configDir = Path.Combine(projectRoot, "AssetsPackage", "Config");
            if (!File.Exists(langFile) || !Directory.Exists(configDir))
            {
                return;
            }

            HashSet<string> expected = new HashSet<string>(StringComparer.Ordinal);
            string langSrc = File.ReadAllText(langFile);
            int bodyStart = langSrc.IndexOf('{');
            int bodyEnd = langSrc.LastIndexOf('}');
            if (bodyStart >= 0 && bodyEnd > bodyStart)
            {
                foreach (Match m in Regex.Matches(langSrc.Substring(bodyStart, bodyEnd - bodyStart),
                             @"^\s*([A-Za-z_][A-Za-z0-9_]*)\s*(?:=[^,]*)?[,]?\s*$", RegexOptions.Multiline))
                {
                    expected.Add(m.Groups[1].Value);
                }
            }

            string genDir = Path.Combine(repoRoot, "Code", "Module", "Generate", "Config");
            if (Directory.Exists(genDir))
            {
                foreach (string cs in Directory.GetFiles(genDir, "*.cs"))
                {
                    string src = File.ReadAllText(cs);
                    foreach (Match m in Regex.Matches(src,
                                 @"\[Config\]\s*(?:\r?\n|\s)*public\s+partial\s+class\s+([A-Za-z_][A-Za-z0-9_]*)"))
                    {
                        expected.Add(m.Groups[1].Value);
                    }
                }
            }

            HashSet<string> actual = new HashSet<string>(
                Directory.GetFiles(configDir, "*.bytes").Select(Path.GetFileNameWithoutExtension),
                StringComparer.Ordinal);

            foreach (string miss in actual.Except(expected).OrderBy(x => x, StringComparer.Ordinal))
            {
                issues.Add(new VerifyIssue("warning", $"Config/{miss}.bytes 没有对应的 LangType 枚举值或 [Config] 类"));
            }
            foreach (string miss in expected.Except(actual).OrderBy(x => x, StringComparer.Ordinal))
            {
                issues.Add(new VerifyIssue("warning", $"配置名单中的 {miss} 缺少 .bytes 文件（导表未跑？）"));
            }
        }

        /// <summary>预览用：每个包的展开文件数与体积。</summary>
        public static string BuildSummary(BundleConfigDoc doc, string projectRoot)
        {
            StringBuilder sb = new StringBuilder();
            foreach (BundleDef b in doc.Bundles)
            {
                BundleExpandResult ex = BundleCollector.Expand(projectRoot, b.Folders);
                sb.AppendLine($"{b.Name,-16} 资源 {ex.ResourceFiles.Count,4}  原始 {ex.RawFiles.Count,4}  约 {ex.TotalBytes / 1024.0,9:F1} KB");
            }
            return sb.ToString();
        }
    }
}
