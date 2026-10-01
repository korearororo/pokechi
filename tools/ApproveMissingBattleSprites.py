"""Record the eight 2026-10-01 inline-reviewed battle-derived research GIFs.

Run only after inspecting all contact sheets. This approves research/prepared
integration, never app packaging or rights clearance.
"""
import argparse
import hashlib
import json
import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
RESEARCH = ROOT / 'research' / 'gen5-9-sprites'
NAMES = (
    'simisear', 'amoonguss', 'frillish-male', 'frillish-female',
    'shelmet', 'tornadus-therian', 'thundurus-therian', 'keldeo-resolute',
)
STATES = ('normal_idle', 'normal_walk', 'shiny_idle', 'shiny_walk')


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--confirm-reviewed', action='store_true', required=True)
    args = parser.parse_args()
    assert args.confirm_reviewed
    for name in NAMES:
        root = RESEARCH / 'authored' / 'gen5' / name
        draft = root / 'native-draft'
        approved = root / 'native-review'
        draft_manifest = json.loads((draft / 'manifest.json').read_text(encoding='utf-8'))
        approved.mkdir(parents=True, exist_ok=True)
        files = {}
        for state in STATES:
            source = draft / (state + '.gif')
            expected = draft_manifest['outputs'][state]['sha256']
            digest = hashlib.sha256(source.read_bytes()).hexdigest()
            if digest != expected:
                raise ValueError(f'{name}/{state}: draft hash changed')
            target = approved / source.name
            shutil.copyfile(source, target)
            files[state] = {
                'path': str(target.relative_to(RESEARCH)).replace('\\', '/'),
                'sha256': digest,
            }
        manifest = dict(draft_manifest)
        manifest['approved'] = True
        manifest['approvalScope'] = 'research prepared only; app packaging forbidden pending rights and in-app review'
        (approved / 'manifest.json').write_text(json.dumps(manifest, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
        acceptance = {
            'identifier': name,
            'status': 'accepted-for-generation-integration',
            'reviewer': 'Codex',
            'reviewedAt': '2026-10-01',
            'files': files,
            'checks': [
                'all 16 normal/shiny idle/walk frames inspected inline at 50px and enlarged nearest-neighbor scale',
                'source form and shiny palette compared against archived form-correct animated reference',
                'four states, distinct motion, binary transparency, common 50px canvas, bounds, timing and hashes checked without GUI',
            ],
            'scope': 'Research prepared integration only. Existing battle animation is pixel-sampled and stride/direction edited in code, not a wholly hand-drawn sprite. Redistribution rights and actual app playback remain unresolved.',
        }
        (approved / 'acceptance.json').write_text(json.dumps(acceptance, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
        review = (
            f'# {name} 연구용 스프라이트 검수\n\n'
            '- 정확한 모습의 일반/이로치 전투 애니메이션은 '
            '`authored/references/gen5-missing/sources.json`의 SHA-256과 URL로 고정했다.\n'
            '- `tools/DraftMissingBattleSprites.py`로 50px 최근접 픽셀화, 정수 픽셀 보폭, 필요한 모습의 좌우 반전을 적용했다. '
            '소스 원본과 초안은 보존했다. 이는 완전 수작업으로 새로 그린 자산이 아니다.\n'
            '- 일반/이로치 대기·이동 16프레임을 채팅 안에서 확인하고 '
            '`tools/VerifyReviewedSprite.py`로 구조·해시를 검증했다. 이동은 전투 포즈 기반의 걷기/부유 근사이며 '
            '일부 모습은 정면을 향한다. 앱에서 실제 재생하고 방향감·품질을 최종 승인해야 한다.\n'
            '- `native-review/acceptance.json`은 연구용 준비 목록에만 적용된다. '
            '원본 이미지의 재배포 권리는 확인되지 않았고 `productionReady=false`이며 설치 패키지에는 넣지 않는다.\n'
        )
        (root / 'REVIEW.md').write_text(review, encoding='utf-8')
        print(name)


if __name__ == '__main__':
    main()
