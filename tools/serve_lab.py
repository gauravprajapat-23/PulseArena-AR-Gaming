"""Serve the local Target Lab. Optionally forward it to one phone via ADB."""
import argparse
import shutil
import subprocess
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from urllib.parse import urlsplit

LAB = Path(__file__).resolve().parents[1] / 'prototype' / 'target-lab'
FILES = {'index.html': 'text/html', 'style.css': 'text/css',
         **{name + '.mjs': 'text/javascript' for name in ('app', 'render', 'rules')}}
PORT = 8190


class LabHandler(BaseHTTPRequestHandler):
    def do_GET(self):
        path = urlsplit(self.path).path
        name = 'index.html' if path == '/' else path[1:]
        if name not in FILES or path[0:1] != '/':
            self.send_error(404)
            return
        data = (LAB / name).read_bytes()
        self.send_response(200)
        self.send_header('Content-Type', FILES[name] + '; charset=utf-8')
        self.send_header('Content-Length', str(len(data)))
        self.send_header('Cache-Control', 'no-store')
        self.send_header('X-Content-Type-Options', 'nosniff')
        self.send_header('Content-Security-Policy',
                         "default-src 'self'; connect-src 'none'; img-src data:; "
                         "frame-ancestors 'none'; object-src 'none'; base-uri 'none'")
        self.end_headers()
        self.wfile.write(data)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--usb', action='store_true', help='Use a single authorized Android device')
    args = parser.parse_args()
    adb = shutil.which('adb') if args.usb else None
    if args.usb and not adb:
        parser.error('Add Android SDK platform-tools to PATH, then reconnect the phone.')
    reverse = None
    with ThreadingHTTPServer(('127.0.0.1', PORT), LabHandler) as server:
        try:
            if adb:
                serial = subprocess.check_output([adb, 'get-serialno'], text=True).strip()
                port = f'tcp:{PORT}'
                command = [adb, '-s', serial, 'reverse']
                subprocess.run(command + ['--no-rebind', port, port], check=True)
                reverse = command + ['--remove', port]
            print(f'Open http://localhost:{PORT} in Chrome. Press Ctrl+C here to stop.', flush=True)
            server.serve_forever()
        except KeyboardInterrupt:
            pass
        except subprocess.CalledProcessError:
            parser.error('Check that exactly one phone is authorized and its port 8190 is free.')
        finally:
            if reverse:
                subprocess.run(reverse, check=False)


if __name__ == '__main__':
    main()
