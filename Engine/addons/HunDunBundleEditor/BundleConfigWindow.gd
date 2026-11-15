@tool
extends Window

# 「Bundle 配置」窗口：编辑 / 校验 / 保存 bundles.json，生成构建预设命令，查看参数说明。
# 数据模型与本工程 Tools/BuildPack CLI 共用同一份 bundles.json（单一数据源）。

const CONFIG_RES := "res://BundleConfig/bundles.json"
const NAME_RE := "^[a-z][a-z0-9_]*$"
const INIT_SCENE := "res://AssetsPackage/Scenes/InitScene/Init.tscn"
const UPDATE_UI_FOLDER := "res://AssetsPackage/UI/UIUpdate"
const CODE_FOLDER := "res://AssetsPackage/Code/Hotfix"
const RAW_EXT := [".bytes", ".dll", ".pdb", ".json", ".cfg", ".txt", ".index", ".md"]
const IGNORED_EXT := [".import"]

var doc := {}
var selected := -1

var channel_edit: LineEdit
var bundle_list: ItemList
var name_edit: LineEdit
var builtin_check: CheckBox
var optional_check: CheckBox
var folder_list: ItemList
var folder_edit: LineEdit
var output: RichTextLabel


func _ready() -> void:
	_build_ui()
	_load_config()
	close_requested.connect(queue_free)


# ---------- UI ----------

func _build_ui() -> void:
	var root := VBoxContainer.new()
	root.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	root.add_theme_constant_override("separation", 6)
	add_child(root)

	var top := HBoxContainer.new()
	top.add_theme_constant_override("separation", 6)
	top.add_child(_label("渠道"))
	channel_edit = LineEdit.new()
	channel_edit.custom_minimum_size = Vector2(130, 0)
	top.add_child(channel_edit)

	var save_btn := Button.new()
	save_btn.text = "保存"
	save_btn.pressed.connect(_save_config)
	top.add_child(save_btn)
	var verify_btn := Button.new()
	verify_btn.text = "校验"
	verify_btn.pressed.connect(_run_verify)
	top.add_child(verify_btn)
	var preset_btn := Button.new()
	preset_btn.text = "生成预设命令"
	preset_btn.pressed.connect(_generate_preset_command)
	top.add_child(preset_btn)
	var help_btn := Button.new()
	help_btn.text = "?"
	help_btn.tooltip_text = "查看所有参数说明"
	help_btn.pressed.connect(_show_help)
	top.add_child(help_btn)
	root.add_child(top)

	var split := HSplitContainer.new()
	split.size_flags_vertical = Control.SIZE_EXPAND_FILL

	var left := VBoxContainer.new()
	left.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	left.add_child(_label("Bundle 列表（列表顺序仅为构建遍历顺序，无挂载语义）"))
	bundle_list = ItemList.new()
	bundle_list.size_flags_vertical = Control.SIZE_EXPAND_FILL
	bundle_list.custom_minimum_size = Vector2(190, 160)
	bundle_list.item_selected.connect(_on_bundle_selected)
	left.add_child(bundle_list)
	var left_btns := HBoxContainer.new()
	var add_bundle := Button.new()
	add_bundle.text = "新增"
	add_bundle.pressed.connect(_add_bundle)
	left_btns.add_child(add_bundle)
	var del_bundle := Button.new()
	del_bundle.text = "删除"
	del_bundle.pressed.connect(_delete_bundle)
	left_btns.add_child(del_bundle)
	left.add_child(left_btns)
	split.add_child(left)

	var right := VBoxContainer.new()
	right.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	right.add_theme_constant_override("separation", 6)
	var props := HBoxContainer.new()
	props.add_theme_constant_override("separation", 6)
	props.add_child(_label("名称"))
	name_edit = LineEdit.new()
	name_edit.custom_minimum_size = Vector2(130, 0)
	props.add_child(name_edit)
	builtin_check = CheckBox.new()
	builtin_check.text = "首包内置基线"
	props.add_child(builtin_check)
	optional_check = CheckBox.new()
	optional_check.text = "可选包"
	props.add_child(optional_check)
	right.add_child(props)

	right.add_child(_label("文件夹（res:// 路径，一行一个）"))
	folder_list = ItemList.new()
	folder_list.size_flags_vertical = Control.SIZE_EXPAND_FILL
	folder_list.custom_minimum_size = Vector2(360, 130)
	right.add_child(folder_list)
	var folder_btns := HBoxContainer.new()
	folder_btns.add_theme_constant_override("separation", 6)
	folder_edit = LineEdit.new()
	folder_edit.placeholder_text = "res://AssetsPackage/UI/UIUpdate"
	folder_edit.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	folder_btns.add_child(folder_edit)
	var add_folder := Button.new()
	add_folder.text = "添加"
	add_folder.pressed.connect(_add_folder)
	folder_btns.add_child(add_folder)
	var del_folder := Button.new()
	del_folder.text = "移除选中"
	del_folder.pressed.connect(_delete_folder)
	folder_btns.add_child(del_folder)
	right.add_child(folder_btns)
	var apply := Button.new()
	apply.text = "应用当前修改"
	apply.pressed.connect(_apply_current)
	right.add_child(apply)
	split.add_child(right)
	root.add_child(split)

	output = RichTextLabel.new()
	output.custom_minimum_size = Vector2(0, 150)
	output.size_flags_vertical = Control.SIZE_EXPAND_FILL
	output.scroll_following = true
	root.add_child(output)


func _label(t: String) -> Label:
	var l := Label.new()
	l.text = t
	return l


# ---------- 数据 ----------

func _load_config() -> void:
	if not FileAccess.file_exists(CONFIG_RES):
		doc = {"version": 1, "channel": "googleplay", "bundles": []}
		_write_output("未找到 " + CONFIG_RES + "，已载入空配置。")
	else:
		var f := FileAccess.open(CONFIG_RES, FileAccess.READ)
		var parsed = JSON.parse_string(f.get_as_text())
		f.close()
		if parsed == null or not parsed.has("bundles"):
			doc = {"version": 1, "channel": "googleplay", "bundles": []}
			_write_output("读取失败或格式错误: " + CONFIG_RES)
		else:
			doc = parsed
			if not doc.has("version"):
				doc["version"] = 1
			doc["version"] = int(doc["version"])
			if not doc.has("channel"):
				doc["channel"] = "googleplay"
			if not doc.has("bundles"):
				doc["bundles"] = []
			_write_output("已载入 " + CONFIG_RES)
	_refresh()


func _refresh() -> void:
	channel_edit.text = doc["channel"]
	bundle_list.clear()
	for b in doc["bundles"]:
		var tag := ("内置" if b["builtin"] else "远端") + ("·可选" if b["optional"] else "")
		bundle_list.add_item("%s  [%d] %s" % [b["name"], b["folders"].size(), tag])
	if doc["bundles"].size() == 0:
		selected = -1
		_clear_props()
		return
	if selected < 0 or selected >= doc["bundles"].size():
		selected = 0
	bundle_list.select(selected)
	_show_bundle(selected)


func _clear_props() -> void:
	name_edit.text = ""
	builtin_check.button_pressed = false
	optional_check.button_pressed = false
	folder_list.clear()


func _show_bundle(index: int) -> void:
	if index < 0 or index >= doc["bundles"].size():
		_clear_props()
		return
	var b: Dictionary = doc["bundles"][index]
	name_edit.text = b["name"]
	builtin_check.button_pressed = b["builtin"]
	optional_check.button_pressed = b["optional"]
	folder_list.clear()
	for f in b["folders"]:
		folder_list.add_item(f)


func _on_bundle_selected(index: int) -> void:
	_apply_current_silently()
	selected = index
	_show_bundle(selected)


func _add_bundle() -> void:
	_apply_current_silently()
	doc["bundles"].append({"name": "bundle_%d" % (doc["bundles"].size() + 1), "folders": [], "builtin": true, "optional": false})
	selected = doc["bundles"].size() - 1
	_refresh()


func _delete_bundle() -> void:
	_apply_current_silently()
	if selected < 0 or selected >= doc["bundles"].size():
		return
	doc["bundles"].remove_at(selected)
	selected = mini(selected, doc["bundles"].size() - 1)
	_refresh()


func _add_folder() -> void:
	var path: String = folder_edit.text.strip_edges()
	if path == "":
		return
	if not path.begins_with("res://"):
		path = "res://" + path
	if selected < 0 or selected >= doc["bundles"].size():
		return
	var b: Dictionary = doc["bundles"][selected]
	if not b["folders"].has(path):
		b["folders"].append(path)
	folder_edit.text = ""
	_show_bundle(selected)
	_write_output("已添加文件夹 %s → %s" % [path, b["name"]])


func _delete_folder() -> void:
	if selected < 0 or selected >= doc["bundles"].size():
		return
	var items := folder_list.get_selected_items()
	if items.is_empty():
		return
	var b: Dictionary = doc["bundles"][selected]
	items.sort()
	items.reverse()
	for i in items:
		if i >= 0 and i < b["folders"].size():
			b["folders"].remove_at(i)
	_show_bundle(selected)


func _apply_current_silently() -> void:
	if selected < 0 or selected >= doc["bundles"].size():
		return
	var b: Dictionary = doc["bundles"][selected]
	b["name"] = name_edit.text.strip_edges()
	b["builtin"] = builtin_check.button_pressed
	b["optional"] = optional_check.button_pressed
	doc["channel"] = channel_edit.text.strip_edges()


func _apply_current() -> void:
	_apply_current_silently()
	_refresh()
	_write_output("已应用当前修改（尚未写入磁盘，点「保存」生效）。")


func _save_config() -> void:
	_apply_current_silently()
	var dir: String = CONFIG_RES.get_base_dir()
	var abs_dir: String = ProjectSettings.globalize_path(dir)
	if not DirAccess.dir_exists_absolute(abs_dir):
		DirAccess.make_dir_absolute(abs_dir)
	var txt: String = JSON.stringify(doc, "  ")
	var f := FileAccess.open(CONFIG_RES, FileAccess.WRITE)
	if f == null:
		_write_output("保存失败：无法打开 " + CONFIG_RES)
		return
	f.store_string(txt)
	f.close()
	_write_output("已保存 " + CONFIG_RES)
	_run_verify()


# ---------- 校验 / 收集 ----------

func _run_verify() -> void:
	_apply_current_silently()
	var project_root: String = ProjectSettings.globalize_path("res://").rstrip("/")
	var issues: Array = _verify(project_root)
	var errors := 0
	for it in issues:
		if it["level"] == "error":
			errors += 1
	var sb := "校验：%d 个错误，%d 条提示\n" % [errors, issues.size() - errors]
	for it in issues:
		sb += ("[错误] " if it["level"] == "error" else "[提示] ") + it["message"] + "\n"
	sb += "\n展开摘要（pck 是全量内容，粒度决定每次重下量）：\n"
	sb += _build_summary(project_root)
	_write_output(sb)


func _generate_preset_command() -> void:
	_apply_current_silently()
	var project_root: String = ProjectSettings.globalize_path("res://").rstrip("/")
	var sb := "构建预设预览（由 Tools/BuildPack CLI 生成 cfg，面板不直接调用 godot）：\n"
	for b in doc["bundles"]:
		var ex: Dictionary = _expand(project_root, b["folders"])
		var filter: String = _build_include_filter(ex["raw"])
		sb += "  %s: keep=%d  raw=%d\n" % [b["name"], ex["resource"].size(), ex["raw"].size()]
		sb += "    include_filter=\"%s\"\n" % (filter if filter != "" else "(无)")
	var cmd := "dotnet run --project Tools/BuildPack/BuildPack.csproj -- " + \
		"--project Engine --config Engine/BundleConfig/bundles.json " + \
		"--version %d --channel %s --platform pc --godot \"<godot.exe 绝对路径>\"" % [doc["version"], doc["channel"]]
	sb += "\n已复制构建命令到剪贴板：\n" + cmd
	DisplayServer.clipboard_set(cmd)
	_write_output(sb)


func _verify(project_root: String) -> Array:
	var issues: Array = []
	var bundles: Array = doc["bundles"]
	if bundles.size() == 0:
		issues.append({"level": "error", "message": "至少需要一个 bundle"})
		return issues

	var names := {}
	var name_re := RegEx.new()
	name_re.compile(NAME_RE)
	for b in bundles:
		var nm: String = b["name"]
		if nm == "" or name_re.search(nm) == null:
			issues.append({"level": "error", "message": "bundle 名称非法（需小写字母/数字/下划线）: '%s'" % nm})
		elif names.has(nm):
			issues.append({"level": "error", "message": "bundle 名称重复: %s" % nm})
		else:
			names[nm] = true

	var expanded := {}
	var owner := {}
	for b in bundles:
		if b["folders"].size() == 0:
			issues.append({"level": "error", "message": "%s: 文件夹列表为空" % b["name"]})
		for folder in b["folders"]:
			var abs: String = _to_abs(project_root, folder)
			if not DirAccess.dir_exists_absolute(abs):
				issues.append({"level": "error", "message": "%s: 文件夹不存在 %s" % [b["name"], folder]})
		var ex: Dictionary = _expand(project_root, b["folders"])
		expanded[b["name"]] = ex
		if ex["count"] == 0:
			issues.append({"level": "error", "message": "%s: 展开后无文件" % b["name"]})
		for res in ex["resource"] + ex["raw"]:
			if owner.has(res):
				issues.append({"level": "error", "message": "路径归属冲突: %s 同时属于 %s 与 %s" % [res, owner[res], b["name"]]})
			else:
				owner[res] = b["name"]

	if owner.has(INIT_SCENE):
		issues.append({"level": "error", "message": "Init.tscn 不得出现在任何 bundle（当前: %s）" % owner[INIT_SCENE]})

	var update_owner: String = _find_owner(owner, UPDATE_UI_FOLDER)
	var code_owner: String = _find_owner(owner, CODE_FOLDER)
	if update_owner == "":
		issues.append({"level": "error", "message": "更新 UI 文件夹必须被某个 bundle 覆盖（当前无）"})
	else:
		var ui_bundle = _find_bundle(update_owner)
		if ui_bundle != null and not ui_bundle["builtin"]:
			issues.append({"level": "error", "message": "更新 UI 所在包 %s 必须 builtin=true（首包要有可运行基线）" % update_owner})
		if code_owner != "" and code_owner != update_owner:
			issues.append({"level": "warning", "message": "更新 UI(%s) 与 Code.dll(%s) 不同包，需标记原子更新组；建议配进同一个包" % [update_owner, code_owner]})
		if code_owner == "":
			issues.append({"level": "error", "message": "Code/Hotfix 必须被某个 builtin=true 的 bundle 覆盖"})

	_verify_config_names(project_root, issues)

	var deps := {}
	for res in owner.keys():
		var ext: String = res.get_extension().to_lower()
		if ext != "tscn" and ext != "tres":
			continue
		var abs: String = _to_abs(project_root, res)
		if not FileAccess.file_exists(abs):
			continue
		var fa := FileAccess.open(abs, FileAccess.READ)
		var content: String = fa.get_as_text()
		fa.close()
		for target in _ext_resource_targets(content):
			if not owner.has(target):
				if not target.contains("/Scripts/Mono/"):
					issues.append({"level": "warning", "message": "%s 引用了未归属资源: %s" % [res, target]})
				continue
			if owner[target] == owner[res]:
				continue
			if not deps.has(owner[res]):
				deps[owner[res]] = {}
			deps[owner[res]][owner[target]] = true

	for a in deps.keys():
		for to in deps[a].keys():
			var from_b = _find_bundle(a)
			var target_b = _find_bundle(to)
			if from_b != null and target_b != null and not from_b["optional"] and target_b["optional"]:
				issues.append({"level": "error", "message": "必下包 %s 依赖了可选包 %s" % [a, to]})
	for a in deps.keys():
		for b in deps[a].keys():
			if deps.has(b) and deps[b].has(a):
				issues.append({"level": "warning", "message": "存在互相依赖 %s ↔ %s，建议把共享资源下沉到同一包" % [a, b]})
	return issues


func _verify_config_names(project_root: String, issues: Array) -> void:
	var repo_root: String = project_root.get_base_dir()
	var lang_file: String = repo_root.path_join("Code").path_join("Module").path_join("Const").path_join("LangType.cs")
	var config_dir: String = project_root.path_join("AssetsPackage").path_join("Config")
	if not FileAccess.file_exists(lang_file) or not DirAccess.dir_exists_absolute(config_dir):
		return

	var expected := {}
	var lang_src: String = _read_text(lang_file)
	var body: String = _between_braces(lang_src)
	if body != "":
		for m in _enum_member_regex(body):
			expected[m] = true

	var gen_dir: String = repo_root.path_join("Code").path_join("Module").path_join("Generate").path_join("Config")
	if DirAccess.dir_exists_absolute(gen_dir):
		var da := DirAccess.open(gen_dir)
		da.list_dir_begin()
		var nm: String = da.get_next()
		while nm != "":
			if nm.ends_with(".cs"):
				var src: String = _read_text(gen_dir.path_join(nm))
				for m in _config_attr_regex(src):
					expected[m] = true
			nm = da.get_next()
		da.list_dir_end()

	var actual := {}
	var cda := DirAccess.open(config_dir)
	if cda != null:
		cda.list_dir_begin()
		var fn: String = cda.get_next()
		while fn != "":
			if fn.ends_with(".bytes"):
				actual[fn.get_basename()] = true
			fn = cda.get_next()
		cda.list_dir_end()

	for miss in actual.keys():
		if not expected.has(miss):
			issues.append({"level": "warning", "message": "Config/%s.bytes 没有对应的 LangType 枚举值或 [Config] 类" % miss})
	for miss in expected.keys():
		if not actual.has(miss):
			issues.append({"level": "warning", "message": "配置名单中的 %s 缺少 .bytes 文件（导表未跑？）" % miss})


func _expand(project_root: String, folders: Array) -> Dictionary:
	var resource_files := []
	var raw_files := []
	var total_bytes := 0
	var seen := {}
	for folder in folders:
		var abs: String = _to_abs(project_root, folder)
		if not DirAccess.dir_exists_absolute(abs):
			continue
		for file in _list_files_recursive(abs):
			var ext: String = file.get_extension().to_lower()
			if IGNORED_EXT.has(ext):
				continue
			var res: String = ProjectSettings.localize_path(file)
			if res == "" or seen.has(res):
				continue
			seen[res] = true
			if RAW_EXT.has(ext):
				raw_files.append(res)
			else:
				resource_files.append(res)
			var fa := FileAccess.open(file, FileAccess.READ)
			if fa != null:
				total_bytes += fa.get_length()
				fa.close()
	resource_files.sort()
	raw_files.sort()
	return {"resource": resource_files, "raw": raw_files, "bytes": total_bytes, "count": resource_files.size() + raw_files.size()}


func _build_include_filter(raw_res_paths: Array) -> String:
	var filters := {}
	for res in raw_res_paths:
		var p: String = res
		if p.begins_with("res://"):
			p = p.substr(6)
		var d: String = p.get_base_dir()
		var ext: String = p.get_extension()
		var f: String = (d + "/") + ("*" + ext) if d != "" else ("*" + ext)
		filters[f] = true
	var arr: Array = filters.keys()
	arr.sort()
	return ",".join(arr)


func _build_summary(project_root: String) -> String:
	var sb := ""
	for b in doc["bundles"]:
		var ex: Dictionary = _expand(project_root, b["folders"])
		sb += "%-16s 资源 %4d  原始 %4d  约 %9.1f KB\n" % [b["name"], ex["resource"].size(), ex["raw"].size(), ex["bytes"] / 1024.0]
	return sb


# ---------- 路径工具 ----------

func _to_abs(project_root: String, res_path: String) -> String:
	var p: String = res_path.replace("\\", "/")
	if p.begins_with("res://"):
		p = p.substr(6)
	return project_root.path_join(p)


func _list_files_recursive(abs: String) -> Array:
	var result := []
	var da := DirAccess.open(abs)
	if da == null:
		return result
	da.list_dir_begin()
	var name: String = da.get_next()
	while name != "":
		if name == "." or name == "..":
			name = da.get_next()
			continue
		var full: String = abs.path_join(name)
		if da.current_is_dir():
			result.append_array(_list_files_recursive(full))
		else:
			result.append(full)
		name = da.get_next()
	da.list_dir_end()
	return result


func _find_owner(owner: Dictionary, folder: String) -> String:
	for k in owner.keys():
		if k.begins_with(folder + "/"):
			return owner[k]
	return ""


func _find_bundle(name: String):
	for b in doc["bundles"]:
		if b["name"] == name:
			return b
	return null


func _ext_resource_targets(content: String) -> Array:
	var result := []
	var re := RegEx.new()
	re.compile("path=\"((res://[^\"]+))\")")
	for m in re.search_all(content):
		result.append(m.get_string(1).replace("\\", "/"))
	return result


func _enum_member_regex(body: String) -> Array:
	var result := []
	var re := RegEx.new()
	re.compile("(?m)^\\s*([A-Za-z_][A-Za-z0-9_]*)\\s*(?:=[^,]*)?[,]?\\s*$")
	for m in re.search_all(body):
		result.append(m.get_string(1))
	return result


func _config_attr_regex(src: String) -> Array:
	var result := []
	var re := RegEx.new()
	re.compile("\\[Config\\]\\s*(?:\\r?\\n|\\s)*public\\s+partial\\s+class\\s+([A-Za-z_][A-Za-z0-9_]*)")
	for m in re.search_all(src):
		result.append(m.get_string(1))
	return result


func _between_braces(s: String) -> String:
	var start: int = s.find("{")
	var end: int = s.rfind("}")
	if start >= 0 and end > start:
		return s.substr(start, end - start + 1)
	return ""


func _read_text(path: String) -> String:
	var f := FileAccess.open(path, FileAccess.READ)
	if f == null:
		return ""
	var t: String = f.get_as_text()
	f.close()
	return t


# ---------- 帮助 ----------

func _show_help() -> void:
	var help := Window.new()
	help.title = "Bundle 配置参数说明"
	var root := VBoxContainer.new()
	root.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	root.add_theme_constant_override("separation", 8)

	var sc := ScrollContainer.new()
	sc.size_flags_vertical = Control.SIZE_EXPAND_FILL
	sc.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	sc.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED

	var rt := RichTextLabel.new()
	rt.bbcode_enabled = true
	rt.fit_content = false
	rt.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	rt.size_flags_vertical = Control.SIZE_EXPAND_FILL
	rt.custom_minimum_size = Vector2(700, 0)
	rt.text = _help_bbcode()

	sc.add_child(rt)
	root.add_child(sc)

	var ok := Button.new()
	ok.text = "关闭"
	ok.size_flags_horizontal = Control.SIZE_SHRINK_CENTER
	ok.pressed.connect(help.queue_free)
	root.add_child(ok)

	help.close_requested.connect(help.queue_free)
	help.add_child(root)
	get_tree().root.add_child(help)
	help.popup_centered(Vector2i(760, 600))


func _help_bbcode() -> String:
	return """[b]版本 Version[/b]
每次发版递增的整数，写入 CDN 清单文件名的 {v}.bytes，也是运行时判断「是否有新版本」的基准。发版前必须 +1，否则客户端不会认为有更新。

[b]渠道 Channel[/b]
如 googleplay。映射到 CDN 目录 {channel}_{platform}/（例如 googleplay_pc/）与清单中的 channel 字段，需与 ServerConfig 下发的值保持一致。

[b]Bundle 名称 Name[/b]
小写字母 / 数字 / 下划线组成，全局唯一。作为 CDN 上 {hash}.pck 的逻辑名与 pck 标识。

[b]首包内置基线 builtin[/b]
勾选表示这些资源随[首包]（初始安装包）一起发布，作为可运行基线。后续若该 bundle 的 hash 变化，会生成同名补丁 pck 覆盖（内容寻址）。[color=red]Code.dll 与更新 UI 必须 builtin=true[/color]，否则首次启动没有可运行基线。

[b]可选包 optional[/b]
勾选表示「按需包」。启动时的强制更新流程会[color=red]跳过[/color]它——它的变更[color=red]不会[/color]触发强制重启，由游戏在真正需要时才按需下载（例如玩家进入某关卡时再下该关卡 bundle）。这样能降低首包体积与首启下载量。
约束：必下包（未勾选 optional）[color=red]不能[/color]依赖可选包，否则强制更新路径会缺依赖而报错（面板「校验」会拦）。所有可选包名会写入清单的 optional 数组。

[b]文件夹 folders[/b]
一个或多个 res:// 路径。一个 bundle = 这些文件夹内容的全集，导出为一个 pck。同一文件路径只能归属一个 bundle（不允许重叠，重叠会被「校验」报错）。

[b]列表顺序[/b]
仅构建遍历顺序，无挂载语义（已删除 order 概念，挂载顺序无关，实测正序/倒序结果一致）。

[b]Godot 路径[/b]
「开始打包」时调用的 godot 控制台可执行文件绝对路径。可直接在输入框填写，或设置环境变量 HUNDUN_GODOT 后自动带出。

[b]一般流程[/b]
修改规则 → 点「保存」写回 bundles.json → 点「校验」做 6 类静态检查（名称合法唯一 / 路径归属不冲突 / Init.tscn 不进包 / 更新 UI 与 Code.dll 同 builtin 包 / 配置名单一致 / 依赖图正确）→ 打开「打包设置」窗口填 Godot 路径并开始打包。"""


func _write_output(text: String) -> void:
	if output != null:
		output.text = text
