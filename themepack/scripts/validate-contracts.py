#!/usr/bin/env python3
"""Validate committed contract fixtures against JSON Schemas (draft 2020-12)."""
import json, sys
from pathlib import Path
try:
    import jsonschema
except Exception as e:
    print('jsonschema unavailable:', e); sys.exit(2)
ROOT = Path(__file__).resolve().parent.parent
CON = ROOT / 'contracts'
S = CON / 'schema'
def load(p): return json.loads(Path(p).read_text(encoding='utf-8'))
def check(instance, schema_rel, label):
    schema = load(S / schema_rel)
    v = jsonschema.Draft202012Validator(schema)
    errs = sorted(v.iter_errors(instance), key=lambda e: list(e.path))
    if errs:
        for e in errs[:8]:
            print(f'FAIL {label}: {list(e.path)}: {e.message}'); return False
        return False
    print(f'OK   {label}')
    return True
src = ROOT / 'samples' / 'aurora-mini'
ok = True
ok &= check(load(src/'theme.json'), 'source/theme-0.1.json', 'source/theme.json')
for rel in ['tokens/base.json','tokens/modes/dark.json','tokens/modes/light.json']:
    ok &= check(load(src/rel), 'source/tokens-0.1.json', 'source/'+rel)
ok &= check(load(src/'options.json'), 'source/options-0.1.json', 'source/options.json')
ok &= check(load(src/'assets.json'), 'source/assets-0.1.json', 'source/assets.json')
for p in sorted((src/'presets').glob('*.json')):
    ok &= check(load(p), 'source/preset-0.1.json', 'source/presets/'+p.name)
for p in sorted((src/'surfaces').glob('*/spec.json')):
    ok &= check(load(p), 'source/surface-spec-0.1.json', 'source/surfaces/'+p.parent.name+'/spec.json')
for p in sorted((src/'components').glob('*.json')):
    ok &= check(load(p), 'source/component-0.1.json', 'source/components/'+p.name)
pack = CON / 'fixtures' / 'golden-pack-aurora-mini'
ok &= check(load(pack/'manifest.json'), 'pack/manifest-1.json', 'pack/manifest.json')
ok &= check(load(pack/'plan.json'), 'pack/plan-1.json', 'pack/plan.json')
ok &= check(load(pack/'sourcemap.json'), 'pack/sourcemap-1.json', 'pack/sourcemap.json')
ok &= check(load(pack/'assets/index.json'), 'pack/assets-index-1.json', 'pack/assets/index.json')
ok &= check(load(pack/'integrity.json'), 'pack/integrity-1.json', 'pack/integrity.json')
ok &= check(load(CON/'fixtures/catalog-win-x64-26300.json'), 'capabilities/catalog-1.json', 'fixtures/catalog')
ok &= check(load(CON/'fixtures/profile.example.json'), 'state/profile-1.json', 'fixtures/profile.example.json')
ok &= check(load(CON/'fixtures/active.example.json'), 'state/active-1.json', 'fixtures/active.example.json')
for fname, schema in [
    ('active.1.json', 'state/active-1.json'),
    ('previous.1.json', 'state/previous-1.json'),
    ('baseline.json', 'state/baseline-1.json'),
    ('tx.pre.json', 'state/tx-pre-1.json'),
    ('tx.journal.json', 'state/tx-journal-1.json'),
    ('op.pre.json', 'state/op-pre-1.json'),
    ('op.journal.json', 'state/op-journal-1.json'),
]:
    ok &= check(load(CON/'fixtures/s0-state'/fname), schema, 's0-state/'+fname)
for p in sorted((CON/'fixtures/ipc').glob('*.json')):
    ok &= check(load(p), 'ipc/envelope-1.json', 'ipc/'+p.name)
_payload_defs = load(S/'ipc/payloads-1.json')['$defs']
for p in sorted((CON/'fixtures/ipc/payloads').glob('*.json')):
    _schema = {'$schema': 'https://json-schema.org/draft/2020-12/schema', '$defs': _payload_defs, '$ref': '#/$defs/' + p.stem}
    _errs = sorted(jsonschema.Draft202012Validator(_schema).iter_errors(load(p)), key=lambda e: list(e.path))
    if _errs:
        for e in _errs[:8]:
            print(f'FAIL ipc/payloads/{p.name}: {list(e.path)}: {e.message}')
        ok = False
    else:
        print(f'OK   ipc/payloads/{p.name}')
_ctrl_defs = load(S/'ipc/control-1.json')['$defs']
_ctrl_map = {'auth.json': 'auth', 'auth.ok.response.json': 'response', 'debug.ping.response.json': 'response',
             'error.response.json': 'response', 'applyParams.json': 'applyParams',
             'restoreBaselineParams.json': 'restoreBaselineParams', 'uninstallParams.json': 'uninstallParams',
             'profileApplyParams.json': 'profileApplyParams', 'optionChange.json': 'optionChange'}
for p in sorted((CON/'fixtures/ipc/control').glob('*.json')):
    _def = _ctrl_map.get(p.name) or ('request' if p.name.endswith('.request.json') else None)
    _schema = {'$schema': 'https://json-schema.org/draft/2020-12/schema', '$defs': _ctrl_defs, '$ref': '#/$defs/' + _def}
    _errs = sorted(jsonschema.Draft202012Validator(_schema).iter_errors(load(p)), key=lambda e: list(e.path))
    if _errs:
        for e in _errs[:8]:
            print(f'FAIL ipc/control/{p.name}: {list(e.path)}: {e.message}')
        ok = False
    else:
        print(f'OK   ipc/control/{p.name}')
_result_map = {'status': 'statusResult', 'debug.ping': 'debugPingResult', 'apply': 'applyResult',
               'rollback': 'rollbackResult', 'disable': 'disableResult', 'restore-baseline': 'restoreBaselineResult',
               'uninstall': 'uninstallResult', 'profile.apply': 'profileApplyResult', 'app.exit': 'appExitResult'}
for p in sorted((CON/'fixtures/ipc/control/results').glob('*.json')):
    _def = _result_map[p.stem]
    _schema = {'$schema': 'https://json-schema.org/draft/2020-12/schema', '$defs': _ctrl_defs, '$ref': '#/$defs/' + _def}
    _errs = sorted(jsonschema.Draft202012Validator(_schema).iter_errors(load(p)), key=lambda e: list(e.path))
    if _errs:
        for e in _errs[:8]:
            print(f'FAIL ipc/control/results/{p.name}: {list(e.path)}: {e.message}')
        ok = False
    else:
        print(f'OK   ipc/control/results/{p.name}')
print('CONTRACTS_OK' if ok else 'CONTRACTS_FAILED')
sys.exit(0 if ok else 1)
