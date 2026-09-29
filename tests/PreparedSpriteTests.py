"""Protect the reviewed-artwork gate using isolated source fixtures."""
import importlib.util
import json
from pathlib import Path
import shutil
import tempfile
import unittest

REPO = Path(__file__).resolve().parents[1]
spec = importlib.util.spec_from_file_location('prepare', REPO / 'tools/PrepareGen5Sprites.py')
prepare = importlib.util.module_from_spec(spec)
spec.loader.exec_module(prepare)

class PreparedSpriteTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.root = Path(self.temp.name)
        prepare.ROOT = self.root
        prepare.OUT = self.root / 'prepared/gen5'
        prepare.DIAGNOSTICS = self.root / 'diagnostics'
        self.authored = self.root / 'authored/gen5/blitzle/native-review'
        shutil.copytree(REPO / 'research/gen5-9-sprites/authored/gen5/blitzle/native-review', self.authored)
        for filename, value in {
            'gen5-form-plan.json': {'entries': [{'identifier': 'blitzle', 'number': 522}]},
            'gen5-collected-forms.json': {'variants': [{'identifier': 'blitzle', 'variant': v, 'animations': {'Idle': {'status': 'missing'}, 'Walk': {'status': 'missing'}}} for v in ['normal', 'shiny']]},
            'gen5-direction-overrides.json': {'walkRows': {}}
        }.items():
            (self.root / filename).write_text(json.dumps(value), encoding='utf-8')

    def tearDown(self):
        self.temp.cleanup()

    def test_approved_files_are_copied_exactly(self):
        prepare.main()
        result = json.loads((self.root / 'gen5-prepared-manifest.json').read_text())
        self.assertEqual((result['exported'], result['authoredApproved'], result['incomplete']), (1, 1, 0))
        for source in self.authored.glob('*.gif'):
            self.assertEqual(source.read_bytes(), (prepare.OUT / 'blitzle' / source.name).read_bytes())

    def test_changed_artwork_invalidates_approval(self):
        path = self.authored / 'normal_idle.gif'
        path.write_bytes(path.read_bytes() + b'changed-after-review')
        with self.assertRaisesRegex(AssertionError, 'Stale authored approval'):
            prepare.main()

    def test_missing_approval_does_not_complete_an_appearance(self):
        (self.authored / 'acceptance.json').unlink()
        prepare.main()
        result = json.loads((self.root / 'gen5-prepared-manifest.json').read_text())
        self.assertEqual((result['exported'], result['incomplete']), (0, 1))

    def test_incomplete_approval_is_rejected(self):
        path = self.authored / 'acceptance.json'
        approval = json.loads(path.read_text())
        del approval['files']['shiny_walk']
        path.write_text(json.dumps(approval))
        with self.assertRaisesRegex(AssertionError, 'Incomplete authored approval'):
            prepare.main()

if __name__ == '__main__':
    unittest.main()
