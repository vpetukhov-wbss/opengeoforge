#!/usr/bin/env python3
"""Loopback-only CI bridge to the disposable Gateway, without publishing service ports."""
import os
import subprocess
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

if not os.environ.get('COMPOSE_PROJECT_NAME', '').startswith('opengeoforge-ci-'):
    raise SystemExit('Disposable CI project required.')

class Handler(BaseHTTPRequestHandler):
    def log_message(self, *_):
        pass  # Never log bearer headers or query values.

    def do_GET(self):
        if not self.path.startswith(('/api/v1/', '/maps/wms?', '/openapi/v1.json')):
            self.send_error(404)
            return
        authorization = self.headers.get('Authorization', '')
        header = ('Authorization: ' + authorization + '\n') if authorization else ''
        try:
            result = subprocess.run(['docker','compose','--file','compose.yaml','--file','compose.ci.yaml',
                'exec','-T','geoserver','curl','--disable','--silent','--show-error','--include','--http1.0',
                '--max-time','15','--header','@-','http://gateway:8080'+self.path],
                input=header.encode(),capture_output=True,check=True,timeout=20)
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
        except (subprocess.SubprocessError, OSError):
            self.send_error(502)

ThreadingHTTPServer(('127.0.0.1',5080),Handler).serve_forever()
