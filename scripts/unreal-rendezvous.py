"""Ephemeral loopback-only one-shot admission broker for four local Unreal processes."""
from contextlib import contextmanager
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
import json
import secrets
import threading

class Rendezvous:
    def __init__(self):
        self.keys=tuple(secrets.token_hex(32) for _ in range(4))
        self._lock=threading.Lock()
        self._ready=set()
        self._pending=None
        self._claimed=set()
        self._cancelled=False

    def claim(self,key):
        if not isinstance(key,str) or len(key)!=64:
            return 403,None
        index=next((i for i,k in enumerate(self.keys) if secrets.compare_digest(k,key)),None)
        if index is None:
            return 403,None
        with self._lock:
            if self._cancelled or index in self._claimed:
                return 410,None
            self._ready.add(index)
            if self._pending is None:
                return 202,None
            payload=self._pending[index]
            self._pending[index]=None
            self._claimed.add(index)
            return 200,payload

    def ready(self):
        with self._lock:
            return not self._cancelled and len(self._ready)==4

    def ready_count(self):
        with self._lock:
            return 0 if self._cancelled else len(self._ready)

    def publish(self,payloads):
        with self._lock:
            if self._cancelled or len(self._ready)!=4 or self._pending is not None or len(payloads)!=4:
                raise RuntimeError("Invalid rendezvous publication")
            self._pending=[dict(p) for p in payloads]

    def cancel(self):
        with self._lock:
            self._cancelled=True
            self._pending=None
            self._ready.clear()

@contextmanager
def serve(state):
    class Handler(BaseHTTPRequestHandler):
        def setup(self):
            super().setup()
            self.connection.settimeout(3)

        def log_message(self,*args):
            pass

        def reply(self,status,payload=None):
            data=json.dumps(payload,separators=(",",":")).encode("utf-8") if payload is not None else b""
            self.send_response(status)
            self.send_header("Cache-Control","no-store")
            self.send_header("Content-Type","application/json")
            self.send_header("Content-Length",str(len(data)))
            self.send_header("Connection","close")
            self.end_headers()
            if data:
                self.wfile.write(data)

        def do_GET(self):
            self.reply(405)

        def do_POST(self):
            if self.path!="/ready" or self.headers.get("Content-Length","0")!="0" or self.headers.get("Transfer-Encoding"):
                self.reply(400)
                return
            auth=self.headers.get_all("Authorization",[])
            if len(auth)!=1 or not auth[0].startswith("Bearer "):
                self.reply(403)
                return
            status,payload=state.claim(auth[0][7:])
            self.reply(status,payload)

    class Server(ThreadingHTTPServer):
        daemon_threads=True
        request_queue_size=8
        def handle_error(self,request,address):
            pass

    with Server(("127.0.0.1",0),Handler) as server:
        thread=threading.Thread(target=server.serve_forever,daemon=True)
        thread.start()
        try:
            yield server.server_port
        finally:
            state.cancel()
            server.shutdown()
            thread.join(timeout=5)
