@tool
extends EditorPlugin

# GDScript 编辑器插件（Godot 原生加载）。
#
# Godot 4.7 的编辑器主菜单栏（位于 EditorTitleBar 内）是一个 MenuBar，
# 它的每个菜单都是一个【PopupMenu 子节点】，标题即该节点的 name
# （实测子节点：Scene/Project/Debug/Editor/Help）。
# 因此要新增顶级菜单，必须往里 add 一个 PopupMenu（与兄弟同类），
# 而不是 MenuButton —— 塞 MenuButton 会因类型不一致导致排版/位置错乱。
#
# 结构：顶级菜单「Tools」→ 子菜单「HunDun」→（Bundle 配置 / 打包设置）。
# 找不到主 MenuBar 时回退为「项目 > 工具 > HunDun」子菜单。

const CONFIG_WINDOW := preload("BundleConfigWindow.tscn")
const BUILD_WINDOW := preload("BundleBuildWindow.tscn")

var _tools_popup: PopupMenu = null
var _used_tool_submenu := false
var _config_win = null
var _build_win = null


func _enter_tree() -> void:
	call_deferred("_setup_top_menu")


func _setup_top_menu() -> void:
	var menu_bar := _find_main_menu_bar()
	if menu_bar != null:
		_tools_popup = PopupMenu.new()
		_tools_popup.name = "Tools"

		var hun_dun := PopupMenu.new()
		hun_dun.name = "HunDun"
		hun_dun.add_item("Bundle 配置", 0)
		hun_dun.add_item("打包设置", 1)
		hun_dun.id_pressed.connect(_on_menu_pressed)
		_tools_popup.add_child(hun_dun)
		_tools_popup.add_submenu_item("HunDun", "HunDun")

		# MenuBar 按 PopupMenu 子节点自动建菜单，追加即排在末尾（内置菜单之后）。
		menu_bar.add_child(_tools_popup)
	else:
		var popup := PopupMenu.new()
		popup.name = "HunDunSubmenu"
		popup.add_item("Bundle 配置", 0)
		popup.add_item("打包设置", 1)
		popup.id_pressed.connect(_on_menu_pressed)
		add_tool_submenu_item("HunDun", popup)
		_used_tool_submenu = true


# 找编辑器主菜单栏：其 PopupMenu 子节点 name 含 Project/Editor/Help（本地化不影响，node name 恒为英文）。
func _find_main_menu_bar() -> MenuBar:
	var base = EditorInterface.get_base_control()
	if base == null:
		return null
	var root_search: Node = base.get_parent() if base.get_parent() != null else base
	var candidates: Array = []
	_collect_menubars(root_search, candidates)
	for mb in candidates:
		if _is_main_menubar(mb):
			return mb
	# 兜底：PopupMenu 子节点最多的那个
	var best: MenuBar = null
	var best_count := -1
	for mb in candidates:
		var cnt := 0
		for i in mb.get_child_count():
			if mb.get_child(i) is PopupMenu:
				cnt += 1
		if cnt > best_count:
			best_count = cnt
			best = mb
	return best


func _collect_menubars(node: Node, out: Array) -> void:
	if node is MenuBar:
		out.append(node)
	for i in node.get_child_count():
		_collect_menubars(node.get_child(i), out)


func _is_main_menubar(mb: MenuBar) -> bool:
	var want := ["Project", "Editor", "Help"]
	var hit := 0
	for i in mb.get_child_count():
		var c = mb.get_child(i)
		if c is PopupMenu and String(c.name) in want:
			hit += 1
	return hit >= 2


func _on_menu_pressed(id: int) -> void:
	if id == 0:
		_open_config()
	elif id == 1:
		_open_build()


func _exit_tree() -> void:
	if _tools_popup != null and is_instance_valid(_tools_popup):
		var p = _tools_popup.get_parent()
		if p != null:
			p.remove_child(_tools_popup)
		_tools_popup.queue_free()
		_tools_popup = null
	if _used_tool_submenu:
		remove_tool_menu_item("HunDun")
		_used_tool_submenu = false
	if _config_win != null:
		_config_win.queue_free()
		_config_win = null
	if _build_win != null:
		_build_win.queue_free()
		_build_win = null


func _open_config() -> void:
	if _config_win == null or not is_instance_valid(_config_win):
		_config_win = CONFIG_WINDOW.instantiate()
		get_tree().root.add_child(_config_win)
	_config_win.popup_centered(Vector2i(840, 660))


func _open_build() -> void:
	if _build_win == null or not is_instance_valid(_build_win):
		_build_win = BUILD_WINDOW.instantiate()
		get_tree().root.add_child(_build_win)
	_build_win.popup_centered(Vector2i(760, 620))
