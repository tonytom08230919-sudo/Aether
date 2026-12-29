extends SceneTree

func _initialize():
    var args = OS.get_cmdline_user_args()
    var pack = PCKPacker.new()
    if pack.pck_start(args[0]) != OK:
        quit(2)
        return
    # Godot Mono export templates gate CLR startup on this export feature.
    var cfg = FileAccess.get_file_as_string("res://project.godot")
    cfg = cfg.replace("config_version=5", "config_version=5\n_custom_features=\"dotnet\"")
    if pack.add_file_from_buffer("res://project.godot", cfg.to_utf8_buffer()) != OK:
        quit(7)
        return
    if pack.add_file_from_buffer("res://.godot/global_script_class_cache.cfg", "list=Array[Dictionary]([])\n".to_utf8_buffer()) != OK:
        quit(8)
        return
    for entry in ["Main.tscn", "aether.svg"]:
        if pack.add_file("res://" + entry, "res://" + entry) != OK:
            quit(3)
            return
    # The compiled assembly owns the C# implementation. The path resolves the mapped type.
    if pack.add_file_from_buffer("res://Main.cs", "#pragma warning disable\n".to_utf8_buffer()) != OK:
        quit(4)
        return
    for entry in DirAccess.get_files_at("res://shaders"):
        if entry.ends_with(".gdshader") or entry.ends_with(".gdshaderinc"):
            var path = "res://shaders/" + entry
            if pack.add_file(path, path) != OK:
                quit(5)
                return
    if pack.flush() != OK:
        quit(6)
        return
    var licenses = args[0].get_base_dir().path_join("Notices")
    DirAccess.make_dir_recursive_absolute(licenses)
    var notice = FileAccess.open(licenses.path_join("Godot.txt"), FileAccess.WRITE)
    if notice == null:
        quit(12)
        return
    notice.store_string(Engine.get_license_text()+"\n\n")
    for item in Engine.get_copyright_info():
        notice.store_string(item["name"]+"\n")
        for part in item["parts"]:
            notice.store_string("  "+part["license"]+"\n")
            for line in part["copyright"]:
                notice.store_string("    "+line+"\n")
    var info = Engine.get_license_info()
    for id in info:
        notice.store_string("\n\n"+id+"\n"+info[id]+"\n")
    notice.close()
    var logo = Image.new()
    if logo.load_svg_from_string(FileAccess.get_file_as_string("res://aether.svg"), 2.0) == OK:
        logo.save_png(args[0].get_base_dir().path_join("../../artifacts/brand.png").simplify_path())
    print("Pack ready: ", args[0])
    quit(0)
