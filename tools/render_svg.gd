# Renders SVG files to PNG with Godot's own SVG renderer (the same one the game uses).
# Usage: godot --headless --path . --script tools/render_svg.gd -- <out_dir> <size> <file.svg>...
# tools/make-icon.ps1 uses it to build Assets/Icon/icon.ico for the Windows executable.
extends SceneTree

func _init() -> void:
	var args := OS.get_cmdline_user_args()
	var out_dir: String = args[0]
	var size := int(args[1])
	for path in args.slice(2):
		var svg := FileAccess.get_file_as_string(path)
		var probe := Image.new()
		probe.load_svg_from_string(svg, 1.0)
		var image := Image.new()
		image.load_svg_from_string(svg, float(size) / probe.get_width())
		var out := out_dir.path_join(path.get_file().get_basename() + "_%d.png" % size)
		image.save_png(out)
		print("Rendered ", out)
	quit()
