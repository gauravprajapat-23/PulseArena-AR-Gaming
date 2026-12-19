import threading
import unittest
from unittest.mock import patch
from urllib.error import HTTPError
from urllib.request import urlopen
from tools.serve_lab import LabHandler, ThreadingHTTPServer, FILES, LAB, main


class LabTest(unittest.TestCase):
    def test_local_server(self):
        with ThreadingHTTPServer(('127.0.0.1', 0), LabHandler) as server:
            root = 'http://127.0.0.1:' + str(server.server_port)
            thread = threading.Thread(target=server.serve_forever, daemon=True)
            thread.start()
            try:
                for name, mime in FILES.items():
                    with urlopen(root + '/' + (name if name != 'index.html' else '')) as response:
                        self.assertEqual(response.headers.get_content_type(), mime)
                        self.assertEqual(response.read(), (LAB/name).read_bytes())
                for path in ['/README.md','/../LICENSE.md','/.git/config','/%2e%2e/README.md']:
                    with self.assertRaises(HTTPError) as error:
                        urlopen(root + path)
                    self.assertEqual(error.exception.code,404)
            finally:
                server.shutdown()
                thread.join()

    @patch('tools.serve_lab.ThreadingHTTPServer')
    @patch('tools.serve_lab.subprocess.run')
    @patch('tools.serve_lab.subprocess.check_output', return_value='test-device\n')
    @patch('tools.serve_lab.shutil.which', return_value='adb')
    @patch('sys.argv', ['serve_lab.py', '--usb'])
    def test_usb_mock(self, which, output, run, server):
        main()
        prefix = ['adb', '-s', 'test-device', 'reverse']
        self.assertEqual(run.call_args_list[0].args[0], prefix + ['--no-rebind','tcp:8190','tcp:8190'])
        self.assertEqual(run.call_args_list[1].args[0], prefix + ['--remove','tcp:8190'])
