"""Reconcile a guarded install receipt with the naval plugin's tracked inventory.

Only the DLL and info.json may change. All older art/credit files must still
match their recorded hashes; the game and dependencies must match the staged
committed-source build. This script never writes to the game.
"""
import argparse
import hashlib
import json
import os
from pathlib import Path


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest().upper()


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--game', type=Path, required=True)
    ap.add_argument('--receipt', type=Path, required=True)
    ap.add_argument('--staging', type=Path, required=True)
    ap.add_argument('--se-currency', type=Path, required=True)
    ap.add_argument('--output', type=Path, default=Path(__file__).with_name('installed.json'))
    a = ap.parse_args()
    game = a.game.resolve()
    old = json.loads(a.output.read_text(encoding='utf-8'))
    receipt = json.loads(a.receipt.read_text(encoding='utf-8'))
    stage = json.loads(a.staging.read_text(encoding='utf-8'))
    currency = json.loads(a.se_currency.read_text(encoding='utf-8'))
    if Path(receipt['game']).resolve() != game or receipt['abicheckAfterExit'] != 0:
        raise RuntimeError('Guarded receipt does not describe this game and a passing ABI check')
    if receipt['gameStarted'] or receipt.get('items'):
        raise RuntimeError('Unexpected game launch or migrated plugin in this two-file naval upgrade')
    source_commit, version = stage['sourceCommit'], stage['version']
    if old['sourceCommit'] == source_commit or old['version'] == version:
        raise RuntimeError('Install source commit/version was not advanced')
    if sha(game / 'BepInEx/plugins/000shcdese/SHCDESE.dll') != stage['scriptExtenderSha256']:
        raise RuntimeError('Script Extender changed after staging')
    if (not currency.get('current') or currency.get('installedSha256') != stage['scriptExtenderSha256']
            or currency.get('installedVersion') != currency.get('latestVersion')):
        raise RuntimeError('Fresh official Script Extender currency receipt does not match staging')
    if sha(game / 'BepInEx/plugins/ByzantineSdk/ByzantineSdk.dll') != stage['byzantineSdkSha256']:
        raise RuntimeError('ByzantineSdk changed after staging')
    base = game / 'BepInEx/plugins/ByzantineNaval'
    replacements = {Path(row['target']).name: row for row in receipt['newFiles']}
    if set(replacements) != {'ByzantineNaval.dll', 'info.json'}:
        raise RuntimeError('Guarded receipt changed more than the naval DLL and info.json')
    files = []
    for item in old['files']:
        path = base / item['path'].replace('\\', '/')
        if not path.is_file():
            raise RuntimeError('Recorded installed file is missing: ' + item['path'])
        actual = sha(path)
        row = replacements.get(Path(item['path']).name)
        if row:
            if row['sha256'] != actual or row['sourceCommit'] != source_commit or row['version'] != version:
                raise RuntimeError('Installed replacement differs from guarded receipt: ' + item['path'])
        elif item['sha256'] != actual:
            raise RuntimeError('Unowned naval asset changed: ' + item['path'])
        files.append({'path': item['path'], 'sha256': actual, 'bytes': path.stat().st_size})
    if len([f for f in files if Path(f['path']).name in replacements]) != 2:
        raise RuntimeError('Previous inventory omitted one of the replaced files')
    updated = dict(old)
    updated.update({
        'version': version,
        'installedAt': receipt['installedAt'],
        'game': game.name,
        'scriptExtender': currency['installedVersion'],
        'scriptExtenderSha256': stage['scriptExtenderSha256'],
        'byzantineSdkSha256': stage['byzantineSdkSha256'],
        'sourceCommit': source_commit,
        'pluginFolder': 'BepInEx/plugins/ByzantineNaval',
        'files': files,
        'replacedEarlierInstall': True,
        'earlierInstallMovedTo': receipt['backup'],
        'validation': {'build': 'committed-source, zero warnings/errors',
                       'otherFilesPreserved': receipt['otherFilesPreserved'],
                       'abiCheck': receipt['abicheckAfter']},
        'gameStarted': False,
        'liveAcceptance': 'pending author in-game review',
    })
    tmp = a.output.with_suffix('.json.new')
    tmp.write_text(json.dumps(updated, indent=2, ensure_ascii=False) + '\n', encoding='utf-8')
    os.replace(tmp, a.output)
    print(f"RECORDED ByzantineNaval {version} from {source_commit[:12]}; {len(files)} installed files verified")


if __name__ == '__main__':
    main()
