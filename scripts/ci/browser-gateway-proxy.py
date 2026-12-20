#!/usr/bin/env python3
"""Loopback-only CI bridge to the disposable Gateway, without publishing service ports."""
import json
import os
import re
import subprocess
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

if not os.environ.get('COMPOSE_PROJECT_NAME', '').startswith('opengeoforge-ci-'):
    raise SystemExit('Disposable CI project required.')

class Handler(BaseHTTPRequestHandler):
    def log_message(self, *_):
        pass  # Never log bearer headers or query values.

    def proxy(self):
        if self.command == 'GET':
            allowed = self.path.startswith(('/api/v1/', '/maps/wms?', '/openapi/v1.json'))
        else:
            allowed = (os.environ.get('OGF_CONSOLE_TEST') == '1' and
                       re.fullmatch(r'/api/v1/admin/workspaces(?:/[a-zA-Z0-9-]+)*', self.path))
        if not allowed:
            self.send_error(404)
            return
        authorization = self.headers.get('Authorization', '')
        if authorization and not re.fullmatch(r'Bearer [a-zA-Z0-9._-]+', authorization):
            self.send_error(400)
            return
        # Feed credentials and any JSON through stdin, never process arguments.
        config = f'header = "Authorization: {authorization}"\n' if authorization else ''
        length = self.headers.get('Content-Length', '0')
        if not length.isdecimal() or len(length) > 5 or int(length) > 16384 or self.headers.get('Transfer-Encoding'):
            self.send_error(413)
            return
        if int(length):
            if self.command not in ('POST', 'PUT') or self.headers.get_content_type() != 'application/json':
                self.send_error(415)
                return
            try:
                body = self.rfile.read(int(length)).decode('utf-8')
                json.loads(body)
            except ValueError:
                self.send_error(400)
                return
            config += 'header = "Content-Type: application/json"\n'
            config += 'data-raw = ' + json.dumps(body, ensure_ascii=False) + '\n'
        elif self.command in ('POST', 'PUT'):
            config += 'header = "Content-Length: 0"\n'
        try:
            result = subprocess.run(['docker','compose','--file','compose.yaml','--file','compose.ci.yaml',
                'exec','-T','geoserver','curl','--disable','--silent','--show-error','--include','--http1.0',
                '--max-time','15','--globoff','--request',self.command,'--config','-','http://gateway:8080'+self.path],
                input=config.encode(),capture_output=True,check=True,timeout=20)
            head, _, body = result.stdout.partition(b'\r\n\r\n')
            lines = head.decode('latin1').splitlines()
            self.send_response(int(lines[0].split()[1]))
            for line in lines[1:]:
                name, separator, value = line.partition(':')
                if separator and name.lower() in ('content-type','cache-control','retry-after','www-authenticate'):
                    self.send_header(name,value.strip())
            self.send_header('Content-Length',str(len(body)))
            self.end_headers()
            self.wfile.write(body)
        except (BrokenPipeError, ConnectionResetError):
            return
        except (subprocess.SubprocessError, OSError):
            self.send_error(502)

    do_GET = do_POST = do_PUT = do_DELETE = proxy

ThreadingHTTPServer(('127.0.0.1',5080),Handler).serve_forever()
