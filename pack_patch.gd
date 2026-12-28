extends SceneTree

## Empacota apenas os arquivos alterados em um `patch.pck` nativo da Godot 4.
## Variáveis de ambiente:
##   PATCH_LIST_JSON : caminho para JSON array de caminhos relativos (ex: ["scripts/proto/Game.gd", "assets/models/map/sr_walk_grid.json"])
##   PATCH_OUT_PCK   : caminho de saída do patch.pck
##   PATCH_VERSION   : string da versão (gravada em res://patch_version.txt)

func _initialize() -> void:
	var list_path := OS.get_environment("PATCH_LIST_JSON")
	var out_pck := OS.get_environment("PATCH_OUT_PCK")
	var ver_str := OS.get_environment("PATCH_VERSION")
	if list_path == "" or out_pck == "":
		push_error("PATCH_LIST_JSON e PATCH_OUT_PCK obrigatorios")
		quit(1)
		return
	var parsed = JSON.parse_string(FileAccess.get_file_as_string(list_path))
	if not (parsed is Array):
		push_error("PATCH_LIST_JSON invalido")
		quit(1)
		return

	var tmp_dir := out_pck.get_base_dir().path_join("_pck_tmp")
	DirAccess.make_dir_recursive_absolute(tmp_dir)
	var packer := PCKPacker.new()
	var err := packer.pck_start(out_pck)
	if err != OK:
		push_error("pck_start falhou: %d" % err)
		quit(1)
		return

	var added: Dictionary = {}
	var count := 0

	# Grava res://patch_version.txt
	if ver_str != "":
		var vf_path := tmp_dir.path_join("patch_version.txt")
		var vf := FileAccess.open(vf_path, FileAccess.WRITE)
		vf.store_string(ver_str + "\n")
		vf.close()
		packer.add_file("res://patch_version.txt", vf_path)
		added["res://patch_version.txt"] = true
		count += 1

	# Inclui cache global de classes caso novos scripts/class_name tenham sido criados
	var gcache := ProjectSettings.globalize_path("res://.godot/global_script_class_cache.cfg")
	if FileAccess.file_exists(gcache):
		packer.add_file("res://.godot/global_script_class_cache.cfg", gcache)
		added["res://.godot/global_script_class_cache.cfg"] = true
		count += 1

	for item in parsed:
		var rel := String(item).replace("\\", "/").trim_prefix("/")
		var abs_src := ProjectSettings.globalize_path("res://" + rel)
		if not FileAccess.file_exists(abs_src):
			continue
		var res_p := "res://" + rel
		if not added.has(res_p):
			packer.add_file(res_p, abs_src)
			added[res_p] = true
			count += 1
		# Para .gd/.tscn/.tres: cria .remap apontando para o arquivo novo (sobrescreve .gdc/.scn/.res binários da base!)
		if rel.ends_with(".gd") or rel.ends_with(".tscn") or rel.ends_with(".tres"):
			var remap_res := res_p + ".remap"
			var remap_tmp := tmp_dir.path_join(rel.replace("/", "_") + ".remap")
			var rf := FileAccess.open(remap_tmp, FileAccess.WRITE)
			rf.store_string("[remap]\n\npath=\"%s\"\n" % res_p)
			rf.close()
			if not added.has(remap_res):
				packer.add_file(remap_res, remap_tmp)
				added[remap_res] = true
				count += 1
		# Para assets importados (.png/.glb/.wav/.ogg/.ttf): inclui .import + arquivos em .godot/imported/
		var imp_abs := abs_src + ".import"
		if FileAccess.file_exists(imp_abs):
			var imp_res := res_p + ".import"
			if not added.has(imp_res):
				packer.add_file(imp_res, imp_abs)
				added[imp_res] = true
				count += 1
			var cfg := ConfigFile.new()
			if cfg.load(imp_abs) == OK:
				var dests = cfg.get_value("deps", "dest_files", [])
				if dests is Array:
					for dp in dests:
						var dp_res := String(dp)
						var dp_abs := ProjectSettings.globalize_path(dp_res)
						if FileAccess.file_exists(dp_abs) and not added.has(dp_res):
							packer.add_file(dp_res, dp_abs)
							added[dp_res] = true
							count += 1

	var ferr := packer.flush(true)
	print("PACK_PATCH_OK files=%d flush=%d out=%s" % [count, ferr, out_pck])
	quit(0 if ferr == OK else 1)
