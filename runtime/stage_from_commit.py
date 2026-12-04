"""Stage a naval DLL and manifest from a committed source revision, without installing it.

The shared project's guarded installer accepts the resulting new-files.json:
    py -3 ../shcde-byzantine-mod/tools/abi/install_abi_migration.py \
        --game <game> --bundle <output> --receipt-dir <local-ignored-receipts>
That installer owns the lock, backup, whole-install ABI check and journal.
"""
import argparse
import hashlib
import io
import json
import re
import shutil
import subprocess
import tarfile
import tempfile
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]


def run(*args, **kwargs):
    result = subprocess.run(args, capture_output=True, text=True, **kwargs)
    if result.returncode:
        raise RuntimeError(f"{' '.join(map(str, args))} failed:\n{result.stdout[-3000:]}\n{result.stderr[-3000:]}")
    return result.stdout.strip()


def sha(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest().upper()


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--commit', required=True)
    ap.add_argument('--game', type=Path, required=True)
    ap.add_argument('--out', type=Path, required=True)
    ap.add_argument('--apishared-dll', type=Path,
                    help='APIShared.dll to compile against (0.2.11+ needs 0.85.0; default: the game\'s APIShared_Serp)')
    ap.add_argument('--expected-current-dll', required=True,
                    help='SHA-256 of the installed naval DLL, captured before staging')
    a = ap.parse_args()
    commit = run('git', '-C', str(ROOT), 'rev-parse', '--verify', a.commit + '^{commit}')
    game = a.game.resolve()
    installed = game / 'BepInEx/plugins/ByzantineNaval'
    current_dll = installed / 'ByzantineNaval.dll'
    if not current_dll.is_file() or sha(current_dll) != a.expected_current_dll.upper():
        raise RuntimeError('Installed naval DLL changed since the baseline capture; restage against its new hash')
    sdk = game / 'BepInEx/plugins/ByzantineSdk/ByzantineSdk.dll'
    se = game / 'BepInEx/plugins/000shcdese/SHCDESE.dll'
    if not sdk.is_file() or not se.is_file():
        raise RuntimeError('Installed ByzantineSdk or Script Extender is missing')
    out = a.out.resolve()
    if out.exists() and any(out.iterdir()):
        raise RuntimeError('Output folder is not empty; use a fresh staging folder')
    out.mkdir(parents=True, exist_ok=True)
    archive = subprocess.run(['git', '-C', str(ROOT), 'archive', commit, 'runtime'], capture_output=True)
    if archive.returncode:
        raise RuntimeError('Could not export committed runtime source')
    with tempfile.TemporaryDirectory(prefix='naval-commit-build-') as temp:
        with tarfile.open(fileobj=io.BytesIO(archive.stdout)) as tar:
            tar.extractall(temp, filter='data')
        source = Path(temp) / 'runtime'
        info = json.loads((source / 'info.json').read_text(encoding='utf-8'))
        project = (source / 'ByzantineNaval.csproj').read_text(encoding='utf-8')
        plugin = (source / 'src/NavalPlugin.cs').read_text(encoding='utf-8')
        versions = [info['Version'], re.search(r'<Version>([^<]+)</Version>', project).group(1),
                    re.search(r'public const string Version = "([^"]+)"', plugin).group(1)]
        if len(set(versions)) != 1:
            raise RuntimeError('Commit contains mismatched naval versions: ' + str(versions))
        build = run('dotnet', 'build', str(source / 'ByzantineNaval.csproj'), '-c', 'Release',
                    '--no-incremental', '-nologo', '-v', 'm', f'-p:GameDir={game}',
                    f'-p:SourceRevisionId={commit}', '-p:ContinuousIntegrationBuild=true',
                    *([f'-p:APISharedAssemblyPath={a.apishared_dll.resolve()}'] if a.apishared_dll else []),
                    f'-p:PathMap={temp}=/_/')
        if '0 Warning(s)' not in build or '0 Error(s)' not in build:
            raise RuntimeError('Build did not report zero warnings/errors:\n' + build)
        dll = source / 'bin/Release/net481/ByzantineNaval.dll'
        if not dll.is_file():
            raise RuntimeError('Committed-source build omitted ByzantineNaval.dll')
        shutil.copy2(dll, out / dll.name)
        shutil.copy2(source / 'info.json', out / 'info.json')
    manifest = []
    for name in ('ByzantineNaval.dll', 'info.json'):
        target = installed / name
        if not target.is_file():
            raise RuntimeError('Expected installed naval file is missing: ' + name)
        manifest.append({'target': 'BepInEx/plugins/ByzantineNaval/' + name,
                         'source': name, 'sha256': sha(out / name), 'replaces': sha(target),
                         'sourceCommit': commit, 'version': versions[0]})
    (out / 'new-files.json').write_text(json.dumps(manifest, indent=2) + '\n', encoding='utf-8')
    (out / 'staging.json').write_text(json.dumps({
        'sourceCommit': commit, 'version': versions[0],
        'installedNavalSha256': sha(current_dll), 'scriptExtenderSha256': sha(se),
        'byzantineSdkSha256': sha(sdk), 'checks': 'committed-source build; zero warnings/errors',
    }, indent=2) + '\n', encoding='utf-8')
    print(f"STAGED ByzantineNaval {versions[0]} from {commit[:12]}: {manifest[0]['sha256']}")
    print('No game file was changed. Bundle: ' + str(out))


if __name__ == '__main__':
    main()
