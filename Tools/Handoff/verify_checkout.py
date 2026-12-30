#!/usr/bin/env python3
"""Read-only checks for a complete Rokid prototype checkout. Python standard library only."""
import argparse
import hashlib
import json
from pathlib import Path
import re
import sys


def verify(root):
    errors = []
    required = [
        'Assets/_Game/Scenes/START.unity',
        'Assets/_Game/Scenes/PlayableLevels/Level_4.unity',
        'Assets/_Game/Data/Level4OriginalBalance/Level.asset',
        'Assets/_Game/Editor/XR/RokidProjectSetup.cs',
        'ProjectSettings/ProjectVersion.txt',
        'Packages/manifest.json',
        'Packages/packages-lock.json',
    ]
    for name in required:
        if not (root / name).is_file():
            errors.append('Missing required file: ' + name)
    if errors:
        return errors
    version = (root / 'ProjectSettings/ProjectVersion.txt').read_text()
    if 'm_EditorVersion: 6000.6.0f1\n' not in version:
        errors.append('Expected Unity 6000.6.0f1; do not upgrade the validated project automatically.')
    dependencies = json.loads((root / 'Packages/manifest.json').read_text())['dependencies']
    expected = {
        'com.rokid.openxr': 'file:../ThirdParty/Rokid/com.rokid.openxr-3.0.3.tgz',
        'com.unity.xr.openxr': '1.18.0',
        'com.unity.xr.arfoundation': '6.6.2',
        'com.unity.xr.hands': '1.9.0',
        'com.unity.xr.interaction.toolkit': '3.6.0',
        'com.unity.inputsystem': '1.20.0',
    }
    for name, value in expected.items():
        if dependencies.get(name) != value:
            errors.append(f'Unexpected package pin: {name} (expected {value})')
    if 'com.bytedance.pico.mcp-extensions' in dependencies:
        errors.append('Optional PICO MCP extension must not be required for a normal checkout.')
    for name in ['com.bytedance.pico.xr', 'com.bytedance.pico.spatialadapter',
                 'com.plattar.unitygltf', 'com.unity.formats.usd']:
        package = root / 'Packages' / name / 'package.json'
        if not package.is_file():
            errors.append('Missing embedded package: ' + name)
        elif json.loads(package.read_text()).get('name') != name:
            errors.append('Embedded package identity mismatch: ' + name)
    for name, value in dependencies.items():
        if value.startswith('file:') and not (root / 'Packages' / value[5:]).resolve().exists():
            errors.append(f'Local dependency does not resolve: {name} -> {value}')
        if value.startswith(('git@', 'ssh:')):
            errors.append('Required SSH dependency prevents a normal clone: ' + name)
    pointers = []
    for folder in ['Assets', 'Packages', 'ThirdParty']:
        for path in (root / folder).rglob('*'):
            if path.is_file() and not path.is_symlink():
                with path.open('rb') as stream:
                    if stream.read(128).startswith(b'version https://git-lfs.github.com/spec/v1'):
                        pointers.append(str(path.relative_to(root)))
    if pointers:
        errors.append(f'{len(pointers)} Git LFS pointer(s) are not downloaded. Run git lfs pull. First: {pointers[0]}')
    archive = root / 'ThirdParty/Rokid/com.rokid.openxr-3.0.3.tgz'
    if archive.is_file() and hashlib.sha256(archive.read_bytes()).hexdigest() != '5841c51aeef94385471e38bd7f15dd247062b8d48591c39ba5a8f05c01718294':
        errors.append('Official Rokid 3.0.3 archive checksum mismatch; restore it with Git LFS.')
    loader = root / 'Packages/com.bytedance.pico.xr/Runtime/Scripts/PXR_Loader.cs'
    if not loader.is_file() or '#if UNITY_ANDROID && !UNITY_EDITOR && !USE_ROKID_OPENXR' not in loader.read_text():
        errors.append('Required Rokid isolation patch is missing from the embedded PICO loader.')
    settings = (root / 'ProjectSettings/ProjectSettings.asset').read_text()
    block = settings.split('  scriptingDefineSymbols:', 1)[-1].split('  additionalCompilerArguments:', 1)[0]
    match = re.search(r'^    Android: (.*)$', block, re.M)
    symbols = match.group(1).split(';') if match else []
    if 'USE_ROKID_OPENXR' not in symbols or any(s in symbols for s in ['ENABLE_PICO_XR_SDK', 'ENABLE_PICO_INTERACTION_PACK']):
        errors.append('Android compile symbols do not match the validated Rokid configuration.')
    scene = root / 'Assets/_Game/Scenes/PlayableLevels/Level_4.unity'
    meta = root / 'Assets/_Game/Data/Level4OriginalBalance/Level.asset.meta'
    if not meta.is_file():
        errors.append('Prototype LevelDefinition .meta is missing.')
    else:
        guid = re.search(r'^guid: (\w+)', meta.read_text(), re.M)
        if not guid or guid.group(1) not in scene.read_text():
            errors.append('Level_4 does not reference the dedicated prototype LevelDefinition.')
    return errors


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--root', type=Path, default=Path(__file__).resolve().parents[2])
    args = parser.parse_args()
    try:
        errors = verify(args.root.resolve())
    except (OSError, ValueError, KeyError) as error:
        errors = ['Cannot inspect checkout: ' + str(error)]
    for error in errors:
        print('FAIL:', error)
    if errors:
        return 1
    print('PASS: complete source/LFS payload, pinned packages, prototype binding and Rokid isolation patch.')
    print('Next: Unity import/compile, RokidProjectSetup.Verify, and device testing. This check does not run Unity.')
    return 0


if __name__ == '__main__':
    sys.exit(main())
