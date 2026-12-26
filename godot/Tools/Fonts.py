"""Build two static OFL typefaces for the chapter from the installed Noto SC files."""
import json
import os
from pathlib import Path
from fontTools import subset
from fontTools.ttLib import TTFont
from fontTools.varLib.instancer import instantiateVariableFont

root = Path(__file__).resolve().parent.parent
files = sorted((root / 'UI').glob('*.cs')) + sorted((root / 'Core').glob('*.cs')) + [root / 'Data' / name for name in ['Chapter.json','English.json']]
for pack in ['ExampleMod','OriginalMod','PatrolMod','BeaconMod','TideMod','CinderMod']:
    files += sorted((root / 'Docs' / pack).rglob('*.json'))
def display_text(path):
    source = path.read_text(encoding='utf-8-sig')
    if path.name == 'TownConfig.json':
        # Godot draws a map sigil. The icon field is an Electron-only pictogram.
        towns = json.loads(source, object_hook=lambda row: {k: v for k, v in row.items() if k != 'icon'})
        return json.dumps(towns, ensure_ascii=False)
    return source

text = ''.join(display_text(p) for p in files)
glyphs = {ord(c) for c in text if ord(c) >= 32} | set(range(32, 127))
# Mods bring names and stories that were not in the build input. Both Noto SC
# faces support the entire shared CJK Unified Ideographs range through U+9FEF.
glyphs.update(range(0x4E00, 0x9FF0))
for face, weight in [('Serif', 800), ('Sans', 500)]:
    font = TTFont(Path(os.environ['WINDIR']) / 'Fonts' / ('Noto'+face+'SC-VF.ttf'), recalcTimestamp=False)
    if 'SIL Open Font License' not in font['name'].getDebugName(13):
        raise ValueError('Expected OFL Noto SC')
    missing = glyphs - set(font.getBestCmap())
    if missing:
        raise ValueError(f'{face} missing {sorted(chr(i) for i in missing)}')
    opts = subset.Options()
    opts.name_IDs += [13,14]
    opts.layout_features = ['kern','liga','locl']
    sub = subset.Subsetter(options=opts)
    sub.populate(unicodes=glyphs)
    sub.subset(font)
    instantiateVariableFont(font, {'wght':weight}, inplace=True)
    for nr in font['name'].names:
        if nr.nameID in (1,3,4,6,16):
            nr.string = ('Ridge'+face).encode(nr.getEncoding())
    out = root/'Art'/(face+'.ttf')
    font.save(out)
    print(f'{out.name}: {len(glyphs)} codepoints, {out.stat().st_size} bytes')
