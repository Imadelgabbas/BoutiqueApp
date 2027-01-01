"""Save actionable SAST evidence without matched snippets or environment values."""
import json
import sys
from collections import Counter
from pathlib import Path

raw = json.loads(Path(sys.argv[1]).read_text(encoding='utf-8'))
results = raw.get('results', [])
errors = raw.get('errors', [])
counts = dict(Counter(item['extra']['severity'] for item in results))
summary = {
    'tool': 'Semgrep CE', 'version': raw.get('version'),
    'rulesets': ['p/csharp', 'p/owasp-top-ten'],
    'targets_scanned': len(raw.get('paths', {}).get('scanned', [])),
    'counts': counts, 'scan_errors': len(errors),
    'findings': [dict(rule=x['check_id'], path=x['path'], line=x['start']['line'],
                      severity=x['extra']['severity']) for x in results],
}
Path(sys.argv[2]).write_text(json.dumps(summary, ensure_ascii=False, indent=2)+'\n', encoding='utf-8')
print(f"Semgrep: {summary['targets_scanned']} targets; {counts}; {len(errors)} scan errors")
if errors or counts.get('ERROR', 0) or counts.get('CRITICAL', 0):
    raise SystemExit(1)
