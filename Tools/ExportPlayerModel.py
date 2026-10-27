import bpy
import hashlib
import json
import struct
from pathlib import Path

project = Path(__file__).resolve().parents[1]
source = project.parent.parent / 'Art/CharacterModels/red-haired-adventurer-thigh-corrected.blend'
glb = source.with_suffix('.glb')
output = project / 'Assets/_Project/Art/Player/RedHairedAdventurer'
output.mkdir(parents=True, exist_ok=True)
collection = bpy.data.collections.get('Character - editable blockout')
rig = bpy.data.objects.get('Adventurer - basic deform rig')
if collection is None or rig is None:
    raise RuntimeError('Expected final character collection and rig are missing')
if not {'Idle', 'Walk_InPlace'}.issubset(bpy.data.actions.keys()):
    raise RuntimeError('Expected idle and walk actions are missing')
if rig.animation_data:
    rig.animation_data.action = None
for bone in rig.pose.bones:
    bone.rotation_mode = 'XYZ'
    bone.rotation_euler = (0, 0, 0)
    bone.location = (0, 0, 0)
bpy.context.scene.frame_set(1)
bpy.ops.object.select_all(action='DESELECT')
objects = [o for o in collection.all_objects if o.type in {'MESH', 'ARMATURE'}]
if rig not in objects:
    objects.append(rig)
for obj in objects:
    obj.hide_set(False)
    obj.select_set(True)
bpy.context.view_layer.objects.active = rig
bpy.ops.export_scene.fbx(
    filepath=str(output / 'RedHairedAdventurer.fbx'),
    use_selection=True, object_types={'MESH', 'ARMATURE'},
    axis_forward='-Z', axis_up='Y', global_scale=1,
    add_leaf_bones=False, use_armature_deform_only=True,
    bake_anim=True, bake_anim_use_all_actions=True,
    bake_anim_use_nla_strips=False, bake_anim_simplify_factor=0,
    path_mode='STRIP', embed_textures=False,
)

# Preserve the final GLB's material values and embedded normal maps for URP.
data = glb.read_bytes()
length = struct.unpack_from('<I', data, 12)[0]
document = json.loads(data[20:20 + length])
binary_start = 20 + length + 8
textures = output / 'Textures'
textures.mkdir(exist_ok=True)
image_paths = []
for image in document.get('images', []):
    view = document['bufferViews'][image['bufferView']]
    start = binary_start + view.get('byteOffset', 0)
    name = image['name'] + '.png'
    (textures / name).write_bytes(data[start:start + view['byteLength']])
    image_paths.append(name)
materials = []
for mat in document['materials']:
    pbr = mat.get('pbrMetallicRoughness', {})
    normal = mat.get('normalTexture')
    normal_path = '' if normal is None else image_paths[document['textures'][normal['index']]['source']]
    materials.append(dict(name=mat['name'], color=pbr.get('baseColorFactor', [1, 1, 1, 1]),
                          metallic=pbr.get('metallicFactor', 0), roughness=pbr.get('roughnessFactor', 1),
                          normalTexture=normal_path, normalScale=1 if normal is None else normal.get('scale', 1)))
(output / 'SourceMaterials.json').write_text(json.dumps({'materials': materials}, indent=2), encoding='utf-8')
report = dict(source=str(source), sourceSha256=hashlib.sha256(source.read_bytes()).hexdigest(),
              glbSha256=hashlib.sha256(data).hexdigest(), selectedObjects=len(objects),
              bones=len(rig.data.bones), actions=list(bpy.data.actions.keys()),
              materialCount=len(materials), fbx=str(output / 'RedHairedAdventurer.fbx'))
(output / 'ExportInfo.json').write_text(json.dumps(report, indent=2), encoding='utf-8')
print('PLAYER_EXPORT_OK ' + json.dumps(report))

