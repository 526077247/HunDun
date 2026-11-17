using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using HunDun.BundleEditor;

namespace HunDun.BuildPack
{
    /// <summary>
    /// bundle 构建工具：读 bundles.json → 逐包生成临时导出预设 → --export-pack →
    /// sha256 内容寻址 → 生成 {v}.bytes / builtinBaseline / update_{platform}.list。
    ///
    /// 与编辑器面板共用 BundleConfig.cs，保证「面板所见 == 构建所读」。
    /// 面板不直接调用本工具导出（避免与编辑器抢 .godot 锁），由 CLI/CI 执行。
    ///
    /// 用法（仓库根目录）：
    ///   dotnet run --project Tools/BuildPack/BuildPack.csproj -- --dry-run
    ///   dotnet run --project Tools/BuildPack/BuildPack.csproj -- --godot "C:/Godot/godot.exe" --version 13
    /// </summary>
    internal static class Program
    {
        private const string TmpPrefix = "__HUNDUN_TMP_";
        // 本项目 --headless --export-pack 在 [ DONE ] savepack 之后不会自行退出（主场景/常驻异步循环），
        // 实测需 --quit-after 2 才能正常退出；超时兜底防止 CI 被无限挂起。
        private const string GodotQuitAfter = "2";
        private const int ExportTimeoutMs = 180000;

        // 「打整包」：用主预设在 bundle 导出之后额外打一份完整游戏（exe + 伴随 pck）。
        private const string FullPresetName = "Windows Desktop";
        private const string FullAppName = "HunDun";
        private const int FullExportTimeoutMs = 600000;

        private sealed class Options
        {
            public string Repo;
            public string Project;
            public string Config;
            public string Out;
            public string Godot;
            public string Channel;
            public string Platform = "pc";
            public int Version;
            public bool DryRun;
            public bool Full;
        }

        private static int Main(string[] args)
        {
            try
            {
                Options opt = ParseArgs(args);
                return Run(opt);
            }
            catch (Exception e)
            {
                Console.Error.WriteLine("[BuildPack] 失败: " + e);
                return 1;
            }
        }

        private static Options ParseArgs(string[] args)
        {
            Dictionary<string, string> kv = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            bool dryRun = false;
            bool full = false;
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (a == "--dry-run")
                {
                    dryRun = true;
                    continue;
                }
                if (a == "--full")
                {
                    full = true;
                    continue;
                }
                if (!a.StartsWith("--", StringComparison.Ordinal))
                {
                    continue;
                }
                string key = a.Substring(2);
                string value = i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal)
                    ? args[++i]
                    : "true";
                kv[key] = value;
            }

            string cwd = Directory.GetCurrentDirectory();
            string repo = Get(kv, "repo", cwd);
            Options opt = new Options
            {
                Repo = Path.GetFullPath(repo),
                Project = Path.GetFullPath(Get(kv, "project", Path.Combine(repo, "Engine"))),
                Config = Path.GetFullPath(Get(kv, "config", Path.Combine(repo, "Engine", "BundleConfig", "bundles.json"))),
                Out = Path.GetFullPath(Get(kv, "out", Path.Combine(repo, "Release", "CDN"))),
                Godot = Get(kv, "godot", ""),
                Channel = Get(kv, "channel", ""),
                Platform = Get(kv, "platform", "pc"),
                Version = int.TryParse(Get(kv, "version", ""), out int v) ? v : 0,
                DryRun = dryRun,
                Full = full,
            };
            return opt;
        }

        private static string Get(Dictionary<string, string> kv, string key, string fallback)
        {
            return kv.TryGetValue(key, out string v) && !string.IsNullOrEmpty(v) ? v : fallback;
        }

        private static int Run(Options opt)
        {
            if (!File.Exists(opt.Config))
            {
                throw new FileNotFoundException("bundles.json 不存在", opt.Config);
            }
            BundleConfigDoc doc = BundleConfigStore.Load(opt.Config);
            if (opt.Version > 0)
            {
                doc.Version = opt.Version;
            }
            if (!string.IsNullOrEmpty(opt.Channel))
            {
                doc.Channel = opt.Channel;
            }

            Console.WriteLine($"[BuildPack] project = {opt.Project}");
            Console.WriteLine($"[BuildPack] version = {doc.Version}  channel = {doc.Channel}  platform = {opt.Platform}");

            List<VerifyIssue> issues = BundleValidator.Verify(doc, opt.Project);
            foreach (VerifyIssue issue in issues)
            {
                Console.WriteLine("  " + issue);
            }
            int errors = issues.Count(x => x.Level == "error");
            if (errors > 0)
            {
                Console.Error.WriteLine($"[BuildPack] 校验未通过（{errors} 个错误），终止构建。");
                return 2;
            }

            Directory.CreateDirectory(opt.Out);
            string workDir = Path.Combine(opt.Out, "_work");
            Directory.CreateDirectory(workDir);

            // 1. 逐包展开 + 生成临时预设
            List<BundlePlan> plans = new List<BundlePlan>();
            foreach (BundleDef b in doc.Bundles)
            {
                BundleExpandResult ex = BundleCollector.Expand(opt.Project, b.Folders);
                plans.Add(new BundlePlan
                {
                    Def = b,
                    Expanded = ex,
                    IncludeFilter = BundleCollector.BuildIncludeFilter(ex.RawFiles),
                    CustomizedFiles = BundleCollector.BuildCustomizedFiles(ex.ResourceFiles),
                });
            }

            // 删 order 后的核心断言：包间路径集合必须两两不相交（含引擎自动写入的同名文件由 P3 实测）
            AssertDisjoint(plans);

            string presetsPath = Path.Combine(opt.Project, "export_presets.cfg");
            string backup = presetsPath + ".hundun_backup";
            // 上次构建若被强杀（SIGTERM/崩溃），finally 不会执行，临时预设会残留在工程里；
            // 这里做启动自愈，保证下次运行不会把临时预设当成基线再叠加一层。
            RecoverStaleBackup(presetsPath, backup);
            string originalCfg = File.ReadAllText(presetsPath);
            string patchedCfg = BuildPatchedCfg(originalCfg, plans);
            string presetPreview = Path.Combine(workDir, "export_presets.generated.cfg");
            File.WriteAllText(presetPreview, patchedCfg, new UTF8Encoding(false));
            Console.WriteLine($"[BuildPack] 预设预览: {presetPreview}");

            if (opt.DryRun)
            {
                // 用占位 hash 产出清单样例，便于在没有 godot.exe 的环境下校验 JSON 契约与格式。
                string previewDir = Path.Combine(workDir, "preview");
                Directory.CreateDirectory(previewDir);
                foreach (BundlePlan plan in plans)
                {
                    plan.Hash = "0000000000000000000000000000000000000000000000000000000000000000";
                }
                File.WriteAllText(Path.Combine(previewDir, doc.Version + ".bytes"),
                    BuildManifest(doc, plans), new UTF8Encoding(false));
                File.WriteAllText(Path.Combine(previewDir, "builtin_baseline.bytes"),
                    BuildBaseline(doc, plans), new UTF8Encoding(false));
                File.WriteAllText(Path.Combine(previewDir, "update_" + opt.Platform + ".list"),
                    BuildUpdateList(doc), new UTF8Encoding(false));
                File.WriteAllText(Path.Combine(workDir, "report.txt"), BuildReport(doc, plans, opt, false), new UTF8Encoding(false));
                Console.WriteLine("[BuildPack] dry-run 完成：未调用 godot；预设与清单样例见 _work/（hash 为占位值，不可发布）。");
                if (opt.Full)
                {
                    Console.WriteLine("[BuildPack] dry-run：已请求打整包(--full)，但 dry-run 不调用 godot，跳过 exe 导出。");
                }
                return 0;
            }

            if (string.IsNullOrEmpty(opt.Godot) || !File.Exists(opt.Godot))
            {
                Console.Error.WriteLine("[BuildPack] 需要 --godot <godot.exe 绝对路径>；本机 PATH 未发现 godot，也可用 --dry-run 验证。");
                return 3;
            }

            // 2. 备份 → 写临时预设 → 逐包导出 → 无论如何恢复
            File.Copy(presetsPath, backup, true);
            try
            {
                File.WriteAllText(presetsPath, patchedCfg, new UTF8Encoding(false));
                foreach (BundlePlan plan in plans)
                {
                    string tmpPck = Path.Combine(workDir, plan.Def.Name + ".pck");
                    ExportOne(opt, plan.Def.Name, tmpPck);
                    byte[] bytes = File.ReadAllBytes(tmpPck);
                    plan.Hash = Sha256Hex(bytes);
                    plan.Size = bytes.Length;
                    plan.PckPaths = ExtractPckPaths(bytes);
                }
            }
            finally
            {
                File.Copy(backup, presetsPath, true);
                File.Delete(backup);
                Console.WriteLine("[BuildPack] export_presets.cfg 已恢复。");
            }

            // 3. 真实 pck 内部的路径交集断言
            AssertPckDisjoint(plans);

            // 4. 发布产物
            string cdnDir = Path.Combine(opt.Out, doc.Channel + "_" + opt.Platform);
            Directory.CreateDirectory(cdnDir);
            foreach (BundlePlan plan in plans)
            {
                string src = Path.Combine(workDir, plan.Def.Name + ".pck");
                string dst = Path.Combine(cdnDir, plan.Hash); // 内容寻址，无扩展名
                File.Copy(src, dst, true);
            }

            string manifest = BuildManifest(doc, plans);
            File.WriteAllText(Path.Combine(cdnDir, doc.Version + ".bytes"), manifest, new UTF8Encoding(false));

            string baseline = BuildBaseline(doc, plans);
            // 用 .bytes 扩展名：现有 include_filter="*.bytes,*.dll,*.pdb" 已覆盖，无需改导出预设。
            // 写到 res://Resources/（与运行时 BundleSetting.BaselineResPath 一致）；
            // 该目录不属于任何 bundle，故基线只随首包内置、不进 CDN 补丁 pck。
            string baselinePath = Path.Combine(opt.Project, "Resources", "builtin_baseline.bytes");
            Directory.CreateDirectory(Path.GetDirectoryName(baselinePath));
            File.WriteAllText(baselinePath, baseline, new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(cdnDir, "builtin_baseline.bytes"), baseline, new UTF8Encoding(false));

            string list = BuildUpdateList(doc);
            File.WriteAllText(Path.Combine(opt.Out, "update_" + opt.Platform + ".list"), list, new UTF8Encoding(false));

            File.WriteAllText(Path.Combine(workDir, "report.txt"), BuildReport(doc, plans, opt, true), new UTF8Encoding(false));
            Console.WriteLine($"[BuildPack] 完成：{plans.Count} 个 bundle → {cdnDir}");

            // 「打整包」：在 CDN 资源导出之外，额外导出完整游戏 exe（不勾选则跳过，仅出 CDN 资源）。
            if (opt.Full)
            {
                ExportFullGame(opt, doc);
            }
            return 0;
        }

        private sealed class BundlePlan
        {
            public BundleDef Def;
            public BundleExpandResult Expanded;
            public string IncludeFilter;
            public string CustomizedFiles;
            public string Hash = "";
            public long Size;
            public HashSet<string> PckPaths = new HashSet<string>(StringComparer.Ordinal);
        }

        /// <summary>复制主预设的两个 section，逐包只改必要的键；options 段逐字一致。</summary>
        private static string BuildPatchedCfg(string original, List<BundlePlan> plans)
        {
            string mainSection = GetSection(original, "[preset.0]");
            string optionsSection = GetSection(original, "[preset.0.options]");
            if (string.IsNullOrEmpty(mainSection) || string.IsNullOrEmpty(optionsSection))
            {
                throw new InvalidDataException("export_presets.cfg 缺少 [preset.0] 或 [preset.0.options]");
            }

            StringBuilder sb = new StringBuilder();
            sb.Append(original.TrimEnd());
            sb.AppendLine().AppendLine();
            for (int i = 0; i < plans.Count; i++)
            {
                BundlePlan p = plans[i];
                int index = i + 1;
                string section = mainSection;
                section = ReplaceValue(section, "name", TmpPrefix + p.Def.Name);
                section = ReplaceValue(section, "runnable", "false");
                section = ReplaceValue(section, "export_filter", "customized");
                section = ReplaceValue(section, "include_filter", p.IncludeFilter);
                section = section.Replace("[preset.0]", "[preset." + index + "]");
                // customized_files 是 Dictionary 字面量；根必须 remove，否则 customized 会收进全项目资源。
                section += "customized_files=" + p.CustomizedFiles + "\n";
                sb.AppendLine(section.TrimEnd());
                sb.AppendLine();
                sb.AppendLine(optionsSection.Replace("[preset.0.options]", "[preset." + index + ".options]").TrimEnd());
                sb.AppendLine();
            }
            return sb.ToString();
        }

        private static string GetSection(string text, string header)
        {
            int start = text.IndexOf(header, StringComparison.Ordinal);
            if (start < 0)
            {
                return "";
            }
            int next = text.IndexOf("\n[", start + header.Length, StringComparison.Ordinal);
            return next < 0 ? text.Substring(start) : text.Substring(start, next - start);
        }

        private static string ReplaceValue(string section, string key, string value)
        {
            // runnable 等是 bool 字面量，不能加引号，否则 ConfigFile 读出的是 String。
            bool isBool = value == "true" || value == "false";
            string rendered = isBool ? value : "\"" + value.Replace("\"", "\\\"") + "\"";
            return Regex.Replace(section, @"(?m)^" + Regex.Escape(key) + @"=.*$", key + "=" + rendered);
        }

        private static void ExportOne(Options opt, string name, string outputPck)
        {
            if (File.Exists(outputPck))
            {
                File.Delete(outputPck);
            }

            ProcessStartInfo psi = new ProcessStartInfo
            {
                FileName = opt.Godot,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            psi.ArgumentList.Add("--headless");
            psi.ArgumentList.Add("--path");
            psi.ArgumentList.Add(opt.Project);
            psi.ArgumentList.Add("--export-pack");
            psi.ArgumentList.Add(TmpPrefix + name);
            psi.ArgumentList.Add(outputPck);
            // 没有这一句，Godot 在本项目 [ DONE ] savepack 后仍不退出（实测挂死至超时）。
            psi.ArgumentList.Add("--quit-after");
            psi.ArgumentList.Add(GodotQuitAfter);

            StringBuilder outSb = new StringBuilder();
            StringBuilder errSb = new StringBuilder();
            using (Process proc = Process.Start(psi) ?? throw new InvalidOperationException("无法启动 godot"))
            {
                proc.OutputDataReceived += (s, e) => { if (e.Data != null) { lock (outSb) { outSb.AppendLine(e.Data); } } };
                proc.ErrorDataReceived += (s, e) => { if (e.Data != null) { lock (errSb) { errSb.AppendLine(e.Data); } } };
                proc.BeginOutputReadLine();
                proc.BeginErrorReadLine();

                // 同步 ReadToEnd() 会在进程不退出时把构建线程一起挂死，必须异步读 + 超时。
                bool exited = proc.WaitForExit(ExportTimeoutMs);
                if (!exited)
                {
                    try { proc.Kill(true); } catch { /* 进程已自行退出 */ }
                    proc.WaitForExit(5000);
                }

                string stdout;
                string stderr;
                lock (outSb) { stdout = outSb.ToString(); }
                lock (errSb) { stderr = errSb.ToString(); }

                // pck 落盘且 GDPC 魔数正确 = savepack 完成的物理证据。
                // 不依赖 stdout 的 "[ DONE ] savepack"：Kill 进程后异步输出回调可能丢失尾部缓冲，
                // 导致明明 pck 已完整生成却误判失败（本项目 Godot 导出后不自行退出是已知行为）。
                bool packOk = IsCompletePck(outputPck);
                if (!exited)
                {
                    if (!packOk)
                    {
                        throw new TimeoutException($"导出 {name} 超时且未生成完整 pck\n{stdout}\n{stderr}");
                    }
                    Console.WriteLine($"[BuildPack] 警告：{name} 的 godot 未自行退出，已强制结束；pck 已完整生成。");
                }
                else if (proc.ExitCode != 0)
                {
                    throw new InvalidOperationException($"导出 {name} 失败 (exit {proc.ExitCode})\n{stdout}\n{stderr}");
                }

                Console.WriteLine($"[BuildPack] 导出 {name} → {outputPck}");
                if (!string.IsNullOrWhiteSpace(stderr))
                {
                    Console.WriteLine("  godot stderr: " + stderr.Trim());
                }
            }
            if (!File.Exists(outputPck) || new FileInfo(outputPck).Length == 0)
            {
                throw new FileNotFoundException("导出未产生有效 pck", outputPck);
            }
        }

        /// <summary>
        /// 轻量校验 pck 落盘完整：非空 + GDPC 魔数 + 长度够写 v4 头。
        /// 用于导出超时判定——进程不退出时 stdout 尾部缓冲可能丢失，pck 文件才是可靠证据。
        /// </summary>
        private static bool IsCompletePck(string path)
        {
            try
            {
                FileInfo fi = new FileInfo(path);
                if (!fi.Exists || fi.Length < 0x28)
                {
                    return false;
                }
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    byte[] head = new byte[4];
                    int n = fs.Read(head, 0, 4);
                    return n == 4 && head[0] == (byte)'G' && head[1] == (byte)'D'
                           && head[2] == (byte)'P' && head[3] == (byte)'C';
                }
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 「打整包」：用主预设（Windows Desktop）导出完整游戏（exe + 伴随 pck），
        /// 与 bundle/CDN 导出相互独立；仅在 --full 时为真实构建执行。
        /// 产物落在 Release/Full/{channel}_{platform}/。
        /// </summary>
        private static void ExportFullGame(Options opt, BundleConfigDoc doc)
        {
            // 前置检查：--export-release 出 exe 需要已安装导出模板（--export-pack 不需要）。
            if (!HasWindowsReleaseTemplate())
            {
                throw new InvalidOperationException(
                    "打整包失败：本机未安装 Godot 导出模板（--export-release 出 exe 必需，--export-pack 不需要）。\n" +
                    "解决：Godot 编辑器菜单「编辑器 > 管理导出模板…」下载并安装与本机同版本的模板，\n" +
                    "     预期文件示例：%APPDATA%/Godot/export_templates/<版本>.mono/windows_release_x86_64.exe。\n" +
                    "若只想打包 CDN 资源而不出 exe，请取消勾选「打整包」后重试。");
            }

            string fullDir = Path.Combine(opt.Repo, "Release", "Full", doc.Channel + "_" + opt.Platform);
            Directory.CreateDirectory(fullDir);
            string exePath = Path.Combine(fullDir, FullAppName + ".exe");

            Console.WriteLine($"[BuildPack] 打整包：导出完整游戏 → {exePath}");

            ProcessStartInfo psi = new ProcessStartInfo
            {
                FileName = opt.Godot,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            psi.ArgumentList.Add("--headless");
            psi.ArgumentList.Add("--path");
            psi.ArgumentList.Add(opt.Project);
            psi.ArgumentList.Add("--export-release");
            psi.ArgumentList.Add(FullPresetName);
            psi.ArgumentList.Add(exePath);
            psi.ArgumentList.Add("--quit-after");
            psi.ArgumentList.Add(GodotQuitAfter);

            StringBuilder outSb = new StringBuilder();
            StringBuilder errSb = new StringBuilder();
            using (Process proc = Process.Start(psi) ?? throw new InvalidOperationException("无法启动 godot（打整包）"))
            {
                proc.OutputDataReceived += (s, e) => { if (e.Data != null) { lock (outSb) { outSb.AppendLine(e.Data); } } };
                proc.ErrorDataReceived += (s, e) => { if (e.Data != null) { lock (errSb) { errSb.AppendLine(e.Data); } } };
                proc.BeginOutputReadLine();
                proc.BeginErrorReadLine();

                bool exited = proc.WaitForExit(FullExportTimeoutMs);
                if (!exited)
                {
                    try { proc.Kill(true); } catch { /* 进程已自行退出 */ }
                    proc.WaitForExit(5000);
                }

                string stdout;
                string stderr;
                lock (outSb) { stdout = outSb.ToString(); }
                lock (errSb) { stderr = errSb.ToString(); }

                bool exeOk = File.Exists(exePath) && new FileInfo(exePath).Length > 0;
                if (exited && proc.ExitCode != 0)
                {
                    throw new InvalidOperationException($"打整包导出失败 (exit {proc.ExitCode})\n{stdout}\n{stderr}");
                }
                if (!exeOk)
                {
                    throw new FileNotFoundException($"打整包导出未产生有效 exe\n{stdout}\n{stderr}", exePath);
                }
                if (!string.IsNullOrWhiteSpace(stderr))
                {
                    Console.WriteLine("  godot stderr: " + stderr.Trim());
                }
            }
            Console.WriteLine($"[BuildPack] 打整包完成 → {fullDir}");
        }

        /// <summary>检查是否已安装 Windows release 导出模板（跨版本目录名兼容，递归找文件名）。</summary>
        private static bool HasWindowsReleaseTemplate()
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string dir = Path.Combine(appData, "Godot", "export_templates");
            if (!Directory.Exists(dir))
            {
                return false;
            }
            try
            {
                return Directory.EnumerateFiles(dir, "windows_release_x86_64*", SearchOption.AllDirectories).Any();
            }
            catch
            {
                return false;
            }
        }

        /// <summary>上次构建被强杀时 finally 不执行，这里把残留的临时预设还原。</summary>
        private static void RecoverStaleBackup(string presetsPath, string backup)
        {
            if (!File.Exists(backup))
            {
                return;
            }
            if (File.ReadAllText(presetsPath).Contains(TmpPrefix))
            {
                File.Copy(backup, presetsPath, true);
                Console.WriteLine("[BuildPack] 检测到上次中断残留的临时预设，已从备份自动恢复。");
            }
            File.Delete(backup);
        }

        private static string Sha256Hex(byte[] data)
        {
            return Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();
        }

        /// <summary>
        /// 从 PCK 文件表读取真实路径集合。
        /// Godot 4.7 为 pack format v4：头部 0x20 是 uint64 目录偏移，目录内为
        /// uint32 count + N × [uint32 len, bytes path, uint64 offset, uint64 size, 16B md5, uint32 flags]，
        /// 路径不带 res:// 前缀；v1/v2 的目录紧跟在 0x60 处且无 flags。
        ///
        /// 旧实现用 ASCII 正则扫整个文件，会把 .scn/.remap 内容里的 ext_resource 字符串
        /// 当成文件（实测假报 addons/plugin.cfg、UICommon 资源跨包冲突），断言完全失真。
        /// 解析失败必须抛异常，不能静默返回空集让交集断言假通过。
        /// </summary>
        private static HashSet<string> ExtractPckPaths(byte[] data)
        {
            if (data.Length < 0x64 || ReadU32(data, 0) != 0x43504447u) // "GDPC"
            {
                throw new InvalidDataException("不是有效的 Godot PCK 文件");
            }
            uint version = ReadU32(data, 4);
            int off = version >= 3 ? checked((int)ReadU64(data, 0x20)) : 0x60;
            if (off <= 0 || off + 4 > data.Length)
            {
                throw new InvalidDataException($"PCK v{version} 目录偏移非法: {off}");
            }

            int count = checked((int)ReadU32(data, off));
            off += 4;
            HashSet<string> paths = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < count; i++)
            {
                int len = checked((int)ReadU32(data, off));
                off += 4;
                if (len <= 0 || off + len + (version >= 2 ? 36 : 32) > data.Length)
                {
                    throw new InvalidDataException($"PCK 第 {i} 条文件记录越界 (len={len})");
                }
                string path = Encoding.UTF8.GetString(data, off, len).TrimEnd('\0');
                off += len + 8 + 8 + 16;              // offset / size / md5
                if (version >= 2) { off += 4; }       // flags
                paths.Add(path.StartsWith("res://", StringComparison.Ordinal) ? path : "res://" + path);
            }
            return paths;
        }

        private static uint ReadU32(byte[] d, int off)
        {
            return (uint)(d[off] | (d[off + 1] << 8) | (d[off + 2] << 16) | (d[off + 3] << 24));
        }

        private static ulong ReadU64(byte[] d, int off)
        {
            return ReadU32(d, off) | ((ulong)ReadU32(d, off + 4) << 32);
        }

        private static void AssertDisjoint(List<BundlePlan> plans)
        {
            Dictionary<string, string> owner = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (BundlePlan p in plans)
            {
                foreach (string res in p.Expanded.ResourceFiles.Concat(p.Expanded.RawFiles))
                {
                    if (owner.TryGetValue(res, out string other))
                    {
                        throw new InvalidDataException($"展开路径冲突（删 order 后不允许）: {res} ∈ {other} / {p.Def.Name}");
                    }
                    owner[res] = p.Def.Name;
                }
            }
            Console.WriteLine($"[BuildPack] 断言通过：{owner.Count} 个 res:// 路径归属唯一，包间交集为空。");
        }

        private static void AssertPckDisjoint(List<BundlePlan> plans)
        {
            for (int i = 0; i < plans.Count; i++)
            {
                for (int j = i + 1; j < plans.Count; j++)
                {
                    string[] common = plans[i].PckPaths.Intersect(plans[j].PckPaths, StringComparer.Ordinal).ToArray();
                    if (common.Length > 0)
                    {
                        // 引擎自动写入的 project.binary / uid_cache.bin / global_script_class_cache.cfg
                        // 经核实对本项目无影响（uid 追加合并、project.binary 不重载、global class 表为空）。
                        string[] userFiles = common.Where(x => !IsEngineMetadata(x)).ToArray();
                        if (userFiles.Length > 0)
                        {
                            throw new InvalidDataException($"pck 内用户资源路径冲突 {plans[i].Def.Name}/{plans[j].Def.Name}: " +
                                                          string.Join(", ", userFiles.Take(5)));
                        }
                    }
                }
            }
            Console.WriteLine("[BuildPack] 断言通过：pck 内用户资源路径两两不相交（引擎元数据除外）。");
        }

        private static bool IsEngineMetadata(string path)
        {
            // 实测每个 pck 都会被引擎附带 res://icon.svg（项目图标），属引擎自动写入，不算用户资源冲突。
            return path.EndsWith("project.binary", StringComparison.Ordinal)
                   || path.EndsWith("uid_cache.bin", StringComparison.Ordinal)
                   || path.EndsWith("global_script_class_cache.cfg", StringComparison.Ordinal)
                   || path.EndsWith("icon.svg", StringComparison.Ordinal);
        }

        // 构建工具不受运行时基础库限制：JSON 用 System.Text.Json 强类型写出。
        // 字段名用 JsonPropertyName 精确锁定，与运行时 DTO（Big CamelCase）逐字一致。
        private static readonly JsonSerializerOptions JsonWriteOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        };

        /// <summary>{v}.bytes 清单：B 值写成 [hash, builtin, size] 异构三元组。</summary>
        private sealed class ManifestJson
        {
            [JsonPropertyName("V")] public int V { get; set; }
            [JsonPropertyName("B")] public Dictionary<string, object[]> B { get; set; }
            [JsonPropertyName("Ext")] public ManifestExtJson Ext { get; set; }
            [JsonPropertyName("Optional")] public List<string> Optional { get; set; }
        }

        private sealed class ManifestExtJson
        {
            [JsonPropertyName("HashAlgo")] public string HashAlgo { get; set; }
            [JsonPropertyName("Sig")] public string Sig { get; set; }
            [JsonPropertyName("SigAlgo")] public string SigAlgo { get; set; }
            [JsonPropertyName("KeyId")] public string KeyId { get; set; }
            [JsonPropertyName("Crypto")] public Dictionary<string, string> Crypto { get; set; }
        }

        /// <summary>builtin_baseline.bytes 首包内置半份清单。</summary>
        private sealed class BaselineJson
        {
            [JsonPropertyName("BuiltinVersion")] public int BuiltinVersion { get; set; }
            [JsonPropertyName("B")] public Dictionary<string, string> B { get; set; }
        }

        /// <summary>update_{platform}.list：保留 _t 字段标记，AppVer 的 key 为字符串形式的 App 版本。</summary>
        private sealed class UpdateListJson
        {
            [JsonPropertyName("_t")] public string T { get; set; }
            [JsonPropertyName("ResList")] public Dictionary<string, Dictionary<string, ResverJson>> ResList { get; set; }
            [JsonPropertyName("AppList")] public Dictionary<string, AppChannelJson> AppList { get; set; }
        }

        private sealed class ResverJson
        {
            [JsonPropertyName("_t")] public string T { get; set; }
            [JsonPropertyName("Channel")] public List<string> Channel { get; set; }
            [JsonPropertyName("UpdateTailNumber")] public List<string> UpdateTailNumber { get; set; }
            [JsonPropertyName("ForceUpdate")] public int ForceUpdate { get; set; }
        }

        private sealed class AppChannelJson
        {
            [JsonPropertyName("AppUrl")] public string AppUrl { get; set; }
            [JsonPropertyName("JumpChannel")] public string JumpChannel { get; set; }
            [JsonPropertyName("AppVer")] public Dictionary<string, AppVerJson> AppVer { get; set; }
        }

        private sealed class AppVerJson
        {
            [JsonPropertyName("MaxResVer")] public int MaxResVer { get; set; }
            [JsonPropertyName("ForceUpdate")] public int ForceUpdate { get; set; }
        }

        private static string BuildManifest(BundleConfigDoc doc, List<BundlePlan> plans)
        {
            Dictionary<string, object[]> b = new Dictionary<string, object[]>(StringComparer.Ordinal);
            foreach (BundlePlan p in plans)
            {
                // 三元组 [hash, builtin, size] 对应清单的 B 字典
                b[p.Def.Name] = new object[] { p.Hash, p.Def.Builtin, p.Size };
            }
            ManifestJson manifest = new ManifestJson
            {
                V = doc.Version,
                B = b,
                Ext = new ManifestExtJson
                {
                    HashAlgo = "sha256",
                    Sig = "",
                    SigAlgo = "",
                    KeyId = "",
                    Crypto = new Dictionary<string, string>(StringComparer.Ordinal) { { "mode", "none" } },
                },
                Optional = plans.Where(x => x.Def.Optional).Select(x => x.Def.Name).ToList(),
            };
            return JsonSerializer.Serialize(manifest, JsonWriteOptions);
        }

        /// <summary>半份：必须含各 bundle 的基线 hash，差异计算靠它判断 builtin 包是否被热更。</summary>
        private static string BuildBaseline(BundleConfigDoc doc, List<BundlePlan> plans)
        {
            Dictionary<string, string> b = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (BundlePlan p in plans)
            {
                b[p.Def.Name] = p.Hash;
            }
            BaselineJson baseline = new BaselineJson
            {
                BuiltinVersion = doc.Version,
                B = b,
            };
            return JsonSerializer.Serialize(baseline, JsonWriteOptions);
        }

        private static string BuildUpdateList(BundleConfigDoc doc)
        {
            // ResList 的 key 是资源版本；AppList 的 key 是 App 版本。
            ResverJson resver = new ResverJson
            {
                T = "Resver",
                Channel = new List<string> { "all" },
                UpdateTailNumber = new List<string> { "all" },
                ForceUpdate = 0,
            };
            AppChannelJson appChannel = new AppChannelJson
            {
                AppUrl = "",
                JumpChannel = "",
                AppVer = new Dictionary<string, AppVerJson>(StringComparer.Ordinal)
                {
                    { "1", new AppVerJson { MaxResVer = doc.Version, ForceUpdate = 0 } },
                },
            };
            UpdateListJson list = new UpdateListJson
            {
                T = "UpdateConfig",
                ResList = new Dictionary<string, Dictionary<string, ResverJson>>(StringComparer.Ordinal)
                {
                    { doc.Channel, new Dictionary<string, ResverJson>(StringComparer.Ordinal) { { doc.Version.ToString(), resver } } },
                },
                AppList = new Dictionary<string, AppChannelJson>(StringComparer.Ordinal)
                {
                    { doc.Channel, appChannel },
                },
            };
            return JsonSerializer.Serialize(list, JsonWriteOptions);
        }

        private static string BuildReport(BundleConfigDoc doc, List<BundlePlan> plans, Options opt, bool exported)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine($"版本 {doc.Version}  渠道 {doc.Channel}  平台 {opt.Platform}  已导出={exported}");
            sb.AppendLine("包名            资源  原始  include_filter                                   hash");
            foreach (BundlePlan p in plans)
            {
                sb.AppendLine($"{p.Def.Name,-16} {p.Expanded.ResourceFiles.Count,4} {p.Expanded.RawFiles.Count,5}  " +
                              $"{(p.IncludeFilter.Length > 0 ? p.IncludeFilter : "(无)"),-48}  {p.Hash}");
                sb.AppendLine($"    size={p.Size}  pck 内路径={p.PckPaths.Count}  builtin={p.Def.Builtin}  optional={p.Def.Optional}");
            }
            sb.AppendLine();
            sb.AppendLine("说明：CDN 下 bundle 文件名为 sha256(pck)，无扩展名、永久累加；");
            sb.AppendLine("清单为 {v}.bytes（纯 JSON 的全量快照）；builtin_baseline.bytes 为首包内置半份清单。");
            sb.AppendLine("无 order：唯一归属 + 路径交集断言保证挂载顺序无关。");
            return sb.ToString();
        }
    }
}
