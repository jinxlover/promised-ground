# Runs inside the Unreal 5.9 editor (through the MCP python tool, see run_route2.py). Builds one level sequence
# with a SOMA character and a Kimodo "Generated Animation" section configured like route 1.
# run_route2.py replaces the CONFIG line below before sending the script.
CONFIG = {"clip": "rifle_run", "prompt": "a person runs", "seed": 1, "frames": 120, "steps": 100,
          "cfg_text": 2.0, "cfg_constraint": 2.0, "contact": 0.5, "root_margin": 0.04, "x": 0.0}

log = []
clip = CONFIG["clip"]
mesh = unreal.load_asset('/Kimodo/Characters/Soma/soma_neutral.soma_neutral')
actors = unreal.get_editor_subsystem(unreal.EditorActorSubsystem)
label = 'WL_' + clip
actor = next((a for a in actors.get_all_level_actors() if a.get_actor_label() == label), None)
if not actor:
    actor = actors.spawn_actor_from_object(mesh, unreal.Vector(0, 0, 0))
    actor.set_actor_label(label)

folder = '/Game/WinterLine'
unreal.LevelSequenceEditorBlueprintLibrary.close_level_sequence()
name, n = f'LS_{clip}', 1
while unreal.EditorAssetLibrary.does_asset_exist(f'{folder}/{name}'):
    name, n = f'LS_{clip}_{n}', n + 1  # never delete: earlier takes stay for comparison
seq = unreal.AssetToolsHelpers.get_asset_tools().create_asset(name, folder, unreal.LevelSequence,
                                                              unreal.LevelSequenceFactoryNew())
log.append('SEQPATH=' + seq.get_path_name())
seq.set_display_rate(unreal.FrameRate(30, 1))
seq.set_playback_start(0)
seq.set_playback_end(CONFIG["frames"])
unreal.LevelSequenceEditorBlueprintLibrary.open_level_sequence(seq)
await asyncio.sleep(1)

binding = seq.add_possessable(actor)
track = binding.add_track(unreal.MovieSceneAnimationMixerTrack)
gen_class = unreal.load_class(None, '/Script/Kimodo.KimodoPoseGenerator')
result = unreal.AnimGenOfflineMixerExtensions.add_generated_animation_section_async(
    track, track.get_layer_count(), 0, gen_class)
for _ in range(150):
    if result.is_complete:
        break
    await asyncio.sleep(0.2)
log.append('add section complete=%s error=%r' % (result.is_complete, result.error))
await asyncio.sleep(0.5)

for section in track.get_sections():
    section.set_range(0, CONFIG["frames"])
    pg = section.get_editor_property('pose_generator')
    pg.modify()

    def setp(name, value):
        try:
            pg.set_editor_property(name, value)
        except Exception:
            snake = ''.join('_' + ch.lower() if ch.isupper() else ch for ch in name.lstrip('b')).lstrip('_')
            pg.set_editor_property(snake, value)

    def getp(name):
        try:
            return pg.get_editor_property(name)
        except Exception:
            snake = ''.join('_' + ch.lower() if ch.isupper() else ch for ch in name.lstrip('b')).lstrip('_')
            return pg.get_editor_property(snake)

    setp('AnimDescriptionOverride', CONFIG["prompt"])
    setp('RandomSeed', CONFIG["seed"])
    setp('NumVariations', 1)
    # QualityMode's enum is not exposed to Python; run_route2.py sets it to Override through ObjectToolset.
    setp('DiffusionSteps', CONFIG["steps"])
    setp('bEnableCfg', True)
    setp('CfgTextWeight', CONFIG["cfg_text"])
    setp('CfgConstraintWeight', CONFIG["cfg_constraint"])
    setp('bPostProcessing', True)
    setp('RootMargin', CONFIG["root_margin"])
    setp('FootContactThreshold', CONFIG["contact"])
    setp('MovementSource', unreal.AnimGenOfflineMovementSource.GENERATED_ANIMATION)
    log.append('PGPATH=' + pg.get_path_name())
    log.append('SECTIONPATH=' + section.get_path_name())
    log.append('section %s range %s-%s; generator %s; prompt %r seed %d steps %d post %s movement %s' % (
        section.get_class().get_name(), section.get_start_frame(), section.get_end_frame(),
        pg.get_class().get_name(), getp('AnimDescriptionOverride'),
        getp('RandomSeed'), getp('DiffusionSteps'),
        getp('bPostProcessing'), getp('MovementSource')))
unreal.EditorAssetLibrary.save_loaded_asset(seq)
'\n'.join(log)
