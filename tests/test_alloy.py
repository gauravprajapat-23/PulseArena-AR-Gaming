"""Inspect exported geometry independently of the generator and Unity."""
import math
import struct
import unittest
import zlib
from tools.release_review import ALLOY, ROOT, ART_FILES, archive


class AlloyTests(unittest.TestCase):
    def test_uv_triangles_and_animated_envelopes(self):
        for name in sorted(ART_FILES):
            if not name.endswith('.obj'):
                continue
            path = ROOT / name
            with self.subTest(model=path.stem):
                vertices, uv, faces = [], [], []
                for line in path.read_text().splitlines():
                    op, *args = line.split()
                    if op == 'v':
                        vertices.append(tuple(map(float, args)))
                    elif op == 'vt':
                        uv.append(tuple(map(float, args)))
                    elif op == 'f':
                        faces.append([tuple(map(int, a.split('/'))) for a in args])
                self.assertTrue(0 < len(faces) <= 530)
                radius = {'Prism': .074, 'Reactor': .073, 'ReactorDock': .096}.get(
                    path.stem, .088 if path.stem.startswith('Guardian') else .052)
                scale = {'SentinelJaws': 1.065, 'GuardianCrown': 1.066}.get(path.stem, 1)
                self.assertLessEqual(max(math.hypot(*v) for v in vertices)*scale, radius)
                bounds = [(min(axis),max(axis)) for axis in zip(*vertices)]
                self.assertGreaterEqual(max(b-a for a,b in bounds), radius*.68)
                self.assertLess(math.hypot(*[(a+b)/2 for a,b in bounds]), radius*.3)
                for f in faces:
                    self.assertEqual(3, len(f))
                    self.assertTrue(all(1 <= i <= len(vertices) and 1 <= j <= len(uv) for i,j in f))
                    tile = {(int(u*4),int(v*4)) for i,j in f for u,v in [uv[j-1]]}
                    self.assertEqual(1,len(tile))
                    a,b,c = [vertices[i-1] for i,j in f]
                    x,y,z = [q-p for p,q in zip(a,b)]
                    u,v,w = [q-p for p,q in zip(a,c)]
                    self.assertGreater(math.hypot(y*w-z*v,z*u-x*w,x*v-y*u),1e-10)

    def test_atlas_pixels_and_crc(self):
        raw = (ROOT / ALLOY / 'AlloyAtlas.png').read_bytes()
        self.assertEqual(b'\x89PNG\r\n\x1a\n',raw[:8])
        self.assertEqual((256,256,8,2),struct.unpack('>IIBB',raw[16:26]))
        offset, pixels = 8, b''
        while offset < len(raw):
            n = int.from_bytes(raw[offset:offset+4],'big')
            block = raw[offset+4:offset+8+n]
            self.assertEqual(zlib.crc32(block),int.from_bytes(raw[offset+8+n:offset+12+n],'big'))
            if block[:4] == b'IDAT':
                pixels += block[4:]
            offset += n+12
        self.assertEqual((256*3+1)*256,len(zlib.decompress(pixels)))

    def test_archive_only_accepts_named_assets(self):
        for path in [ALLOY+'Other.obj', ALLOY+'Temp.png','unity/Prism.obj']:
            with self.assertRaises(ValueError):
                archive({path:b'bad'})
