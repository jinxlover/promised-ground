# Runs inside the Unreal 5.9 editor (through MCP). Exports a generated clip to FBX two ways:
#  1. the generated section's own AnimSequence (what Kimodo + Unreal's motion correction produced), and
#  2. a bake of the level sequence onto a new AnimSequence (SequencerTools.export_anim_sequence), which also
#     carries any motion the plugin moved onto the actor instead of the root bone.
# run_route2.py replaces the CONFIG line.
CONFIG = {"clip": "rifle_run", "seq": "/Game/WinterLine/LS_rifle_run_1.LS_rifle_run_1", "out": "E:/WinterLine-data/motion/fbx/unreal", "frames": 120}

import os
log = []
clip, out_dir = CONFIG["clip"], CONFIG["out"]
os.makedirs(out_dir, exist_ok=True)
seq = unreal.load_asset(CONFIG["seq"])
section = None
binding = None
for b in seq.get_bindings():
    for t in b.get_tracks():
        for s in t.get_sections():
            if s.get_class().get_name() == 'AnimGenOfflineGeneratorSection':
                section, binding = s, b
section_anim = unreal.find_object(None, section.get_path_name() + '.AnimSequence_0')
log.append('section anim: %s' % (section_anim.get_path_name() if section_anim else None))


def export_fbx(anim, path):
    task = unreal.AssetExportTask()
    task.object = anim
    task.filename = path
    task.automated = True
    task.prompt = False
    task.replace_identical = True
    task.exporter = unreal.AnimSequenceExporterFBX()
    opts = unreal.FbxExportOption()
    opts.ascii = False
    opts.export_morph_targets = False
    opts.export_preview_mesh = False
    opts.level_of_detail = False
    task.options = opts
    return unreal.Exporter.run_asset_export_task(task)


if section_anim:
    ok = export_fbx(section_anim, os.path.join(out_dir, f'{clip}_section.fbx'))
    log.append('section fbx: %s frames=%s' % (ok, section_anim.get_editor_property('number_of_sampled_frames')
                                               if hasattr(section_anim, 'get_editor_property') else '?'))

# Bake through Sequencer onto a standalone AnimSequence asset.
mesh = unreal.load_asset('/Kimodo/Characters/Soma/soma_neutral.soma_neutral')
skel = mesh.get_editor_property('skeleton')
name = f'A_{clip}'
folder = '/Game/WinterLine/Baked'
n = 1
while unreal.EditorAssetLibrary.does_asset_exist(f'{folder}/{name}'):
    name, n = f'A_{clip}_{n}', n + 1
factory = unreal.AnimSequenceFactory()
factory.set_editor_property('target_skeleton', skel)
anim = unreal.AssetToolsHelpers.get_asset_tools().create_asset(name, folder, unreal.AnimSequence, factory)
unreal.LevelSequenceEditorBlueprintLibrary.open_level_sequence(seq)
await asyncio.sleep(1)
world = unreal.get_editor_subsystem(unreal.UnrealEditorSubsystem).get_editor_world()
opt = unreal.AnimSeqExportOption()
opt.set_editor_property('export_transforms', True)
# The plugin moves the actor (MovementSource = Generated Animation) and strips travel from the bones, so record in
# world space (actor at the origin) to get root motion back. Tested: local space and map_skeletal_motion_to_root lose it.
opt.set_editor_property('record_in_world_space', True)
opt.set_editor_property('use_custom_time_range', CONFIG.get('custom', True))       # default range bakes 2 rest-pose frames past the end
opt.set_editor_property('custom_display_rate', unreal.FrameRate(30, 1))
opt.set_editor_property('custom_start_frame', unreal.FrameNumber(0))
opt.set_editor_property('custom_end_frame', unreal.FrameNumber(CONFIG["frames"] - 1))  # bakes N real frames plus one repeated last frame; drop it when reading
ok = unreal.SequencerTools.export_anim_sequence(world, seq, anim, opt, binding, False)
log.append('baked %s ok=%s' % (anim.get_path_name(), ok))
await asyncio.sleep(1)
ok2 = export_fbx(anim, os.path.join(out_dir, f'{clip}.fbx'))
log.append('baked fbx: %s' % ok2)
unreal.EditorAssetLibrary.save_loaded_asset(anim)
'\n'.join(log)
