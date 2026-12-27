"""把 Menu.hlsl 编译成 menu.bundle，不需要 Unity 编辑器。

    python build.py

依赖 UnityPy、lz4 和 Windows SDK 里的 fxc.exe。顶点阶段和资源包格式直接取自游戏自带的文件，
因此游戏升级 Unity 后要重新运行一次。
"""
import copy, glob, hashlib, pathlib, re, struct, subprocess, sys, tempfile
import lz4.block
import UnityPy

HERE = pathlib.Path(__file__).parent
GAME = pathlib.Path(r'C:\Program Files (x86)\Steam\steamapps\common\Cinderia\Cinderia_Data')
FXC = sorted(glob.glob(r'C:\Program Files (x86)\Windows Kits\10\bin\*\x64\fxc.exe'))[-1]
SOURCE = HERE / 'Menu.hlsl'
NAME = 'Hidden/CinderiaMenu'

# 顺序与 MenuPass 枚举一致。前两个直接覆盖目标，其余按预乘透明度混合。
PASSES = ['bake', 'blur', 'glass', 'bezel', 'shade', 'rimlight', 'cover', 'iron', 'fluid', 'tile', 'portrait', 'burst',
          'target', 'plate']
OPAQUE = {'bake', 'blur'}

VERSION = 202012090  # Unity 6000.3 的着色器程序格式
PIXEL = 17           # D3D11 像素着色器 4.0


def engine_shader():
    """引擎自带的 GUI 着色器，借用它的顶点程序和参数表。"""
    files = next(iter(UnityPy.load(str(GAME / 'data.unity3d')).files.values())).files
    for obj in files['Resources/unity_builtin_extra'].objects.values():
        if obj.type.name == 'Shader':
            tree = obj.read_typetree()
            if tree['m_ParsedForm']['m_Name'] == 'Hidden/Internal-GUITextureClip':
                return tree
    sys.exit('没有找到 Hidden/Internal-GUITextureClip')


def text_field(value):
    raw = value.encode()
    return struct.pack('<i', len(raw)) + raw + b'\0' * (-len(raw) % 4)


def compile_pixel(entry):
    with tempfile.TemporaryDirectory() as folder:
        code, listing = pathlib.Path(folder) / 'code', pathlib.Path(folder) / 'listing'
        run = subprocess.run([FXC, '/nologo', '/T', 'ps_4_0', '/E', entry, '/O3', '/Fc', str(listing), '/Fo', str(code), str(SOURCE)],
                             capture_output=True, text=True, errors='replace')
        if run.returncode or 'warning' in run.stderr:
            sys.exit(run.stdout + run.stderr)
        text = listing.read_text(errors='replace')
        subprocess.run([FXC, '/nologo', '/dumpbin', '/Qstrip_reflect', '/Qstrip_debug', '/Fo', str(code), str(code)], capture_output=True, check=True)
        data = code.read_bytes()

    size, vectors = 0, []
    block = re.search(r'cbuffer \$Globals\s*//\s*\{(.*?)//\s*\}', text, re.S)
    if block:
        for name, offset, unused in re.findall(r'float4 (\w+);\s*//\s*Offset:\s*(\d+)\s*Size:\s*16(\s*\[unused\])?', block[1]):
            size = max(size, int(offset) + 16)
            if not unused:
                vectors.append((name, int(offset)))
    textures = [(name, int(slot)) for name, slot in re.findall(r'//\s*(\w+)\s+texture\s+\w+\s+2d\s+t?(\d+)', text)]
    count = int(re.search(r'Approximately (\d+) instruction', text)[1])
    # 与顶点阶段的常量块大小相同时，引擎会把两者当成同一块内存。
    assert size != 144
    return data, textures, vectors, size, count


def build_shader(shader):
    raw = lz4.block.decompress(bytes(shader['compressedBlob']), uncompressed_size=shader['decompressedLengths'][0][0])
    # 前两段是顶点阶段的参数表和程序，所有通道共用。
    entries = [raw[start:start + size] for start, size, _ in (struct.unpack_from('<iii', raw, 4 + 12 * k) for k in range(2))]
    form = shader['m_ParsedForm']
    form['m_Name'] = NAME
    del form['m_SubShaders'][1:]
    template = form['m_SubShaders'][0]['m_Passes'][0]
    passes = form['m_SubShaders'][0]['m_Passes'] = []

    for order, entry in enumerate(PASSES):
        code, textures, vectors, size, count = compile_pixel(entry)
        item = copy.deepcopy(template)
        names = dict(item['m_NameIndices'])
        for name in [name for name, _ in textures + vectors]:
            names.setdefault(name, max(names.values()) + 1)
        item['m_NameIndices'] = sorted(names.items())

        state = item['m_State']
        state['m_Name'] = entry
        state['gpuProgramID'] += order
        for key in ('srcBlend', 'srcBlendAlpha'):
            state['rtBlend0'][key]['val'] = 1.0
        for key in ('destBlend', 'destBlendAlpha'):
            state['rtBlend0'][key]['val'] = 0.0 if entry in OPAQUE else 10.0

        globals_block = text_field('$Globals') + struct.pack('<iii', size, 0, 0) if size else b''
        parameters = struct.pack('<6i', VERSION, 2 if size else 1, 0, 0, 0, 0) + globals_block + struct.pack('<i', 0)
        header = bytes([2, len(textures), 1 if size else 0, len(textures)]) + bytes(34)
        program = struct.pack('<8i', VERSION, PIXEL, count, len(textures), 0, 4, 0, len(header) + len(code)) + header + code
        program += b'\0' * (-len(program) % 4) + struct.pack('<ii', 0, 0)

        fragment = item['progFragment']
        fragment['m_ParameterBlobIndices'][3] = [len(entries)]
        fragment['m_PlayerSubPrograms'][3][0]['m_BlobIndex'] = len(entries) + 1
        entries += [parameters, program]
        common = fragment['m_CommonParameters']
        common['m_TextureParams'] = [
            {'m_NameIndex': names[name], 'm_Index': slot, 'm_SamplerIndex': slot, 'm_MultiSampled': False, 'm_Dim': 2} for name, slot in textures]
        common['m_ConstantBuffers'] = [{
            'm_NameIndex': names['$Globals'], 'm_MatrixParams': [], 'm_StructParams': [], 'm_Size': size, 'm_IsPartialCB': True,
            'm_VectorParams': [{'m_NameIndex': names[name], 'm_Index': offset, 'm_ArraySize': 0, 'm_Type': 0, 'm_Dim': 4} for name, offset in vectors],
        }] if size else []
        common['m_ConstantBufferBindings'] = [{'m_NameIndex': names['$Globals'], 'm_Index': 0, 'm_ArraySize': 1}] if size else []
        passes.append(item)
        print(f'{entry:10}{count:5} 条指令，贴图 {[name for name, _ in textures]}')

    table, body, start = struct.pack('<i', len(entries)), b'', 4 + 12 * len(entries)
    for entry in entries:
        table += struct.pack('<iii', start + len(body), len(entry), 0)
        body += entry
    raw = table + body
    packed = lz4.block.compress(raw, store_size=False, mode='high_compression')
    shader['offsets'], shader['compressedLengths'], shader['decompressedLengths'] = [[0]], [[len(packed)]], [[len(raw)]]
    shader['compressedBlob'] = packed
    return shader


def main():
    # 用游戏附带的小资源包作容器，它带有完整的类型信息。
    container = next(iter(UnityPy.load(glob.glob(str(GAME / 'StreamingAssets/aa/StandaloneWindows64/*unitybuiltinassets*.bundle'))[0]).files.values()))
    file = next(item for name, item in container.files.items() if not name.endswith('.resS'))
    slot = next(obj for obj in file.objects.values() if obj.type.name == 'Shader')
    info = next(obj for obj in file.objects.values() if obj.type.name == 'AssetBundle')
    for key in [key for key, obj in file.objects.items() if obj is not slot and obj is not info]:
        del file.objects[key]
    slot.save_typetree(build_shader(engine_shader()))

    reference = {'m_FileID': 0, 'm_PathID': slot.path_id}
    tree = info.read_typetree()
    tree.update(m_Name='cinderia-menu', m_AssetBundleName='cinderia-menu', m_PreloadTable=[reference],
                m_Container=[('menu', {'preloadIndex': 0, 'preloadSize': 1, 'asset': reference})])
    info.save_typetree(tree)

    # 内部文件名必须唯一，否则会和游戏已经加载的资源包冲突。
    for name in list(container.files):
        del container.files[name]
    file.name = 'CAB-' + hashlib.md5(NAME.encode()).hexdigest()
    container.files[file.name] = file
    data = container.save(packer='lz4')
    (HERE / 'menu.bundle').write_bytes(data)
    print(f'menu.bundle {len(data)} 字节')


if __name__ == '__main__':
    sys.stdout.reconfigure(encoding='utf-8')
    main()
