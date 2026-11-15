@tool
extends Window

# 「打包设置」窗口：读取 bundles.json 的 version/channel，配置 Godot 路径，一键调用 BuildPack CLI。
# Godot 4 的 OS 已无 read_stdout，故将构建输出重定向到日志文件，Timer 轮询该文件实现实时日志。
# 停止按钮尽力 kill 进程。

const CONFIG_RES := "res://BundleConfig/bundles.json"

var doc := {}
var godot_edit: LineEdit
var version_edit: LineEdit
var channel_edit: LineEdit
var full_check: CheckBox
var build_btn: Button
var stop_btn: Button
var output: RichTextLabel
var tpl_label: Label
var tpl_info := {"ok": false, "version": "", "dir": "", "exe": ""}

var log_timer: Timer
var build_pid := -1
var log_buf := ""
var build_running := false
var log_path := ""


func _ready() -> void:
	_build_ui()
	_load_config()
	close_requested.connect(queue_free)
	tree_exiting.connect(_stop_build)


func _build_ui() -> void:
	var root := VBoxContainer.new()
	root.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	root.add_theme_constant_override("separation", 6)
	add_child(root)

	var godot_row := HBoxContainer.new()
	godot_row.add_theme_constant_override("separation", 6)
	godot_row.add_child(_label("Godot"))
	godot_edit = LineEdit.new()
	godot_edit.placeholder_text = "默认自动使用当前编辑器 Godot；可改填其它版本，或设置环境变量 HUNDUN_GODOT"
	godot_edit.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	godot_edit.text = _auto_godot_path()
	godot_row.add_child(godot_edit)
	root.add_child(godot_row)

	var ver_row := HBoxContainer.new()
	ver_row.add_theme_constant_override("separation", 6)
	ver_row.add_child(_label("版本"))
	version_edit = LineEdit.new()
	version_edit.custom_minimum_size = Vector2(160, 0)
	ver_row.add_child(version_edit)
	ver_row.add_child(_label("渠道"))
	channel_edit = LineEdit.new()
	channel_edit.custom_minimum_size = Vector2(130, 0)
	ver_row.add_child(channel_edit)
	root.add_child(ver_row)

	# 导出模板状态行：「打整包」出 exe 依赖它，缺失时这里直接红字告警，
	# 避免勾了打整包跑完一轮才发现 exe 没出来。
	var tpl_row := HBoxContainer.new()
	tpl_row.add_theme_constant_override("separation", 6)
	tpl_row.add_child(_label("导出模板"))
	tpl_label = Label.new()
	tpl_label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	tpl_label.clip_text = true
	tpl_row.add_child(tpl_label)
	var tpl_open_btn := Button.new()
	tpl_open_btn.text = "打开目录"
	tpl_open_btn.tooltip_text = "打开 Godot 的 export_templates 目录，便于确认/放置模板"
	tpl_open_btn.pressed.connect(_on_open_template_dir)
	tpl_row.add_child(tpl_open_btn)
	var tpl_scan_btn := Button.new()
	tpl_scan_btn.text = "重新检测"
	tpl_scan_btn.tooltip_text = "重新扫描导出模板（装完模板后点这里刷新，无需重启编辑器）"
	tpl_scan_btn.pressed.connect(_refresh_template_status)
	tpl_row.add_child(tpl_scan_btn)
	root.add_child(tpl_row)

	var btn_row := HBoxContainer.new()
	btn_row.add_theme_constant_override("separation", 6)
	full_check = CheckBox.new()
	full_check.text = "打整包"
	full_check.button_pressed = false
	full_check.tooltip_text = "勾选：按现有逻辑导出 CDN 资源包后，额外导出完整游戏 exe（需先安装导出模板）；\n不勾选：仅打包 CDN 资源，不出 exe。"
	full_check.toggled.connect(_on_full_toggled)
	btn_row.add_child(full_check)
	build_btn = Button.new()
	build_btn.text = "开始打包"
	build_btn.pressed.connect(_start_build)
	btn_row.add_child(build_btn)
	stop_btn = Button.new()
	stop_btn.text = "停止"
	stop_btn.pressed.connect(_stop_build)
	stop_btn.disabled = true
	btn_row.add_child(stop_btn)
	root.add_child(btn_row)

	output = RichTextLabel.new()
	output.custom_minimum_size = Vector2(0, 220)
	output.size_flags_vertical = Control.SIZE_EXPAND_FILL
	output.scroll_following = true
	root.add_child(output)

	log_timer = Timer.new()
	log_timer.wait_time = 0.2
	log_timer.one_shot = false
	log_timer.autostart = false
	log_timer.timeout.connect(_refresh_log)
	add_child(log_timer)


func _label(t: String) -> Label:
	var l := Label.new()
	l.text = t
	return l


# 自动解析 Godot 可执行文件：优先当前编辑器自身的二进制（版本必然一致），
# Windows 上若存在 _console.exe 变体则优先它（标准输出重定向到日志更稳）；
# 都没有时回退环境变量 HUNDUN_GODOT。
func _auto_godot_path() -> String:
	var exe: String = OS.get_executable_path()
	if exe != "":
		if exe.ends_with(".exe") and not exe.ends_with("_console.exe"):
			var console_variant: String = exe.substr(0, exe.length() - 4) + "_console.exe"
			if FileAccess.file_exists(console_variant):
				return console_variant
		if FileAccess.file_exists(exe):
			return exe
	return OS.get_environment("HUNDUN_GODOT")


func _on_full_toggled(pressed: bool) -> void:
	if pressed:
		_write_output("[选项] 打整包：是 → 导出 CDN 资源包 + 完整游戏 exe")
		_refresh_template_status()
		if not tpl_info["ok"]:
			_write_output("[模板] 警告：未检测到 Godot 导出模板，完整包(exe)无法生成。")
			_write_output("[模板] 解决：编辑器菜单「编辑器 > 管理导出模板…」安装 %s 版本；" % _godot_version_hint())
			_write_output("[模板]       或把官方 tpz 解压后的文件放进：%s" % _export_templates_dir())
	else:
		_write_output("[选项] 打整包：否 → 仅导出 CDN 资源包，不出 exe")


# 与 BuildPack 的 C# 侧判定保持一致：Windows 取 %APPDATA%/Godot/export_templates；
# 其它平台回退到 user:// 上两级（user:// = <Godot 数据目录>/app_userdata/<项目名>）。
func _export_templates_dir() -> String:
	var appdata := OS.get_environment("APPDATA").replace("\\", "/")
	if appdata != "":
		return appdata.path_join("Godot").path_join("export_templates")
	var user_root := ProjectSettings.globalize_path("user://").rstrip("/")
	return user_root.get_base_dir().get_base_dir().path_join("export_templates")


# 扫描模板目录：每个一级子目录对应一个版本，命中含 windows_release_x86_64 文件即视为可用。
# 递归查找与 C# 侧 SearchOption.AllDirectories 对齐（模板偶尔会被多套一层目录）。
func _detect_templates() -> Dictionary:
	var root := _export_templates_dir()
	var res := {"ok": false, "version": "", "dir": root, "exe": ""}
	if not DirAccess.dir_exists_absolute(root):
		return res
	for sub in DirAccess.get_directories_at(root):
		var dir := root.path_join(sub)
		var exe := _find_windows_exe(dir, 3)
		if exe != "":
			res["ok"] = true
			res["version"] = sub
			res["exe"] = exe
			return res
	return res


func _find_windows_exe(dir: String, depth: int) -> String:
	if depth < 0 or not DirAccess.dir_exists_absolute(dir):
		return ""
	for f in DirAccess.get_files_at(dir):
		if f.begins_with("windows_release_x86_64"):
			return dir.path_join(f)
	for sub in DirAccess.get_directories_at(dir):
		var hit := _find_windows_exe(dir.path_join(sub), depth - 1)
		if hit != "":
			return hit
	return ""


func _refresh_template_status() -> void:
	tpl_info = _detect_templates()
	if tpl_label == null:
		return
	tpl_label.remove_theme_color_override("font_color")
	if tpl_info["ok"]:
		tpl_label.text = "已安装 %s" % tpl_info["version"]
		tpl_label.tooltip_text = tpl_info["exe"]
		tpl_label.add_theme_color_override("font_color", Color(0.5, 0.82, 0.5))
	else:
		tpl_label.text = "未检测到 → 无法生成 exe（%s）" % tpl_info["dir"]
		tpl_label.tooltip_text = "打整包需要导出模板；点「打开目录」确认，或从编辑器菜单「管理导出模板…」安装"
		tpl_label.add_theme_color_override("font_color", Color(1.0, 0.45, 0.4))


func _on_open_template_dir() -> void:
	var dir := _export_templates_dir()
	if not DirAccess.dir_exists_absolute(dir):
		DirAccess.make_dir_recursive_absolute(dir)
	_write_output("[模板] 模板目录：%s" % dir)
	OS.shell_open(dir)


# 模板目录名形如 4.7.2.stable.mono；本工程是 C#/.NET 版，故固定带 .mono 后缀。
func _godot_version_hint() -> String:
	var v: Dictionary = Engine.get_version_info()
	return "%d.%d.%d.%s.mono" % [
		int(v.get("major", 0)), int(v.get("minor", 0)),
		int(v.get("patch", 0)), str(v.get("status", "stable"))
	]


func _load_config() -> void:
	if FileAccess.file_exists(CONFIG_RES):
		var f := FileAccess.open(CONFIG_RES, FileAccess.READ)
		var parsed = JSON.parse_string(f.get_as_text())
		f.close()
		if parsed != null and parsed.has("bundles"):
			doc = parsed
	if not doc.has("version"):
		doc["version"] = 1
	doc["version"] = int(doc["version"])
	if not doc.has("channel"):
		doc["channel"] = "googleplay"
	channel_edit.text = doc["channel"]
	# 打开界面时版本默认设为当前时间戳（Unix 秒），开始打包前可按需修改
	version_edit.text = str(int(Time.get_unix_time_from_system()))
	_write_output("已载入 %s（渠道 %s）。版本号已默认设为当前时间戳（%s），开始打包前可按需修改。" % [CONFIG_RES, doc["channel"], version_edit.text])
	_write_output("「打整包」默认不勾选：仅打包 CDN 资源、不出 exe；需要出完整游戏 exe 时勾选（需先安装 Godot 导出模板）。")
	_write_output("Godot 路径已自动填入当前编辑器：%s（可改填其它版本）" % ("（空）" if godot_edit.text == "" else godot_edit.text))
	_refresh_template_status()
	if tpl_info["ok"]:
		_write_output("[模板] 已安装 %s → 勾选「打整包」可导出 exe" % tpl_info["version"])
	else:
		_write_output("[模板] 未检测到导出模板 → 勾选「打整包」无法出 exe（需要 %s）" % _godot_version_hint())
		_write_output("[模板]        安装：编辑器菜单「编辑器 > 管理导出模板…」，或把 tpz 解压进 %s" % _export_templates_dir())


func _apply_version_channel() -> void:
	if version_edit.text.is_valid_int():
		doc["version"] = version_edit.text.to_int()
	doc["channel"] = channel_edit.text.strip_edges()
	var dir: String = CONFIG_RES.get_base_dir()
	var abs_dir: String = ProjectSettings.globalize_path(dir)
	if not DirAccess.dir_exists_absolute(abs_dir):
		DirAccess.make_dir_absolute(abs_dir)
	var txt: String = JSON.stringify(doc, "  ")
	var f := FileAccess.open(CONFIG_RES, FileAccess.WRITE)
	if f != null:
		f.store_string(txt)
		f.close()


func _start_build() -> void:
	if build_running:
		return
	_apply_version_channel()

	# 打整包前置校验：没有导出模板就别启动，否则 CDN 跑完才在 exe 阶段失败，白等一轮。
	if full_check.button_pressed:
		_refresh_template_status()
		if not tpl_info["ok"]:
			_warn_missing_template()
			return

	var godot: String = godot_edit.text.strip_edges()
	if godot == "":
		godot = _auto_godot_path()
		godot_edit.text = godot
	if godot == "" or not FileAccess.file_exists(godot):
		_write_output("未找到 Godot 可执行文件：输入框默认自动取当前编辑器 Godot；也可手填绝对路径或设置环境变量 HUNDUN_GODOT。")
		return

	var project_root: String = ProjectSettings.globalize_path("res://").rstrip("/")
	var repo_root: String = project_root.get_base_dir()
	var csproj: String = repo_root.path_join("Tools").path_join("BuildPack").path_join("BuildPack.csproj")

	log_path = ProjectSettings.globalize_path("user://bundle_build.log")
	var clear_f := FileAccess.open(log_path, FileAccess.WRITE)
	if clear_f != null:
		clear_f.store_string("")
		clear_f.close()

	var dotnet_args := PackedStringArray()
	dotnet_args.append("run")
	dotnet_args.append("--project")
	dotnet_args.append(csproj)
	dotnet_args.append("--")
	dotnet_args.append("--godot"); dotnet_args.append(godot)
	dotnet_args.append("--version"); dotnet_args.append(str(doc["version"]))
	dotnet_args.append("--channel"); dotnet_args.append(doc["channel"])
	dotnet_args.append("--platform"); dotnet_args.append("pc")
	if full_check.button_pressed:
		dotnet_args.append("--full")
	dotnet_args.append("--repo"); dotnet_args.append(repo_root)

	var inner: String = _build_shell_command("dotnet", dotnet_args) + " > \"%s\" 2>&1" % log_path

	var pid := -1
	if OS.get_name() == "Windows":
		pid = OS.create_process("cmd", PackedStringArray(["/c", inner]), false)
	else:
		pid = OS.create_process("sh", PackedStringArray(["-c", inner]), false)

	if pid <= 0:
		_write_output("启动构建失败（dotnet/cmd 未找到？）")
		return
	build_pid = pid
	build_running = true
	build_btn.disabled = true
	stop_btn.disabled = false
	log_timer.start()
	_append_log("[构建] 启动构建（日志写入 %s）" % log_path)


func _warn_missing_template() -> void:
	_write_output("[模板] 已阻止打包：勾选了「打整包」但未检测到导出模板。")
	_write_output("[模板] 需要版本：%s" % _godot_version_hint())
	_write_output("[模板] 安装位置：%s" % _export_templates_dir())
	_write_output("[模板] 方式一：编辑器菜单「编辑器 > 管理导出模板…」在线安装（推荐）")
	_write_output("[模板] 方式二：把官方 export_templates.tpz 解压后的文件放进上面的目录")
	_write_output("[模板] 只想先出 CDN 资源包：取消勾选「打整包」再点开始打包。")

	var dlg := AcceptDialog.new()
	dlg.title = "缺少导出模板"
	dlg.ok_button_text = "知道了"
	dlg.dialog_text = ("勾选了「打整包」，但本机没有 Godot 导出模板，无法生成 exe。\n\n"
		+ "需要版本：%s\n" % _godot_version_hint()
		+ "安装位置：%s\n\n" % _export_templates_dir()
		+ "方式一：编辑器菜单「编辑器 > 管理导出模板…」在线安装（推荐）\n"
		+ "方式二：把官方 export_templates.tpz 解压后的文件放进上面的目录\n\n"
		+ "只想先出 CDN 资源包：取消勾选「打整包」再点开始打包。")
	add_child(dlg)
	dlg.popup_centered()
	dlg.confirmed.connect(dlg.queue_free)
	dlg.canceled.connect(dlg.queue_free)


func _stop_build() -> void:
	if build_pid <= 0:
		return
	if OS.has_method("kill"):
		OS.kill(build_pid)
	_append_log("[构建] 已请求停止")
	build_running = false
	build_btn.disabled = false
	stop_btn.disabled = true
	log_timer.stop()
	_refresh_log()


func _refresh_log() -> void:
	if build_pid > 0:
		output.text = log_buf + _read_log_file()
		if not OS.is_process_running(build_pid):
			_on_build_exited()


func _on_build_exited() -> void:
	build_running = false
	build_btn.disabled = false
	stop_btn.disabled = true
	log_timer.stop()
	if build_pid > 0:
		output.text = log_buf + _read_log_file()
	if full_check.button_pressed:
		_append_log("[构建] 结束（CDN 资源：Release/CDN/%s_pc/；完整包：Release/Full/%s_pc/）" % [doc["channel"], doc["channel"]])
	else:
		_append_log("[构建] 结束（仅 CDN 资源：Release/CDN/%s_pc/，未导出 exe）" % doc["channel"])
	build_pid = -1


func _read_log_file() -> String:
	if log_path == "":
		return ""
	var f := FileAccess.open(log_path, FileAccess.READ)
	if f == null:
		return ""
	var t: String = f.get_as_text()
	f.close()
	return t


func _build_shell_command(exe: String, args: PackedStringArray) -> String:
	var parts := [exe]
	for a in args:
		parts.append("\"" + a.replace("\"", "\\\"") + "\"")
	return " ".join(parts)


func _append_log(line: String) -> void:
	log_buf += line + "\n"
	output.text = log_buf


func _write_output(text: String) -> void:
	log_buf += text + "\n"
	output.text = log_buf
