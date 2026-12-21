import http.server, threading, subprocess, sys, struct, zlib
def chunk(t,b): return struct.pack(">I",len(b))+t+b+struct.pack(">I",zlib.crc32(t+b)&0xffffffff)
png=b"\x89PNG\r\n\x1a\n"+chunk(b"IHDR",struct.pack(">IIBBBBB",32,32,8,2,0,0,0))+chunk(b"IDAT",zlib.compress((b"\x00"+bytes([43,80,74])*32)*32))+chunk(b"IEND",b"")
responses={
 '/state':b'{"valid":true,"IAS, km/h":300,"H, m":800,"Ny":1.2}',
 '/indicators':b'{"valid":true,"army":"air","type":"test-plane"}',
 '/map_info.json':b'{"valid":true,"map_generation":42}',
 '/map_obj.json':b'[{"icon":"Player","x":0.25,"y":0.45},{"icon":"Enemy","x":0.9,"y":0.1}]',
 '/mission.json':b'{"status":"running","objectives":null}',
 '/map.img':png}
class Handler(http.server.BaseHTTPRequestHandler):
 def do_GET(self):
  b=responses.get(self.path.split("?")[0])
  if b is None: self.send_error(404);return
  self.send_response(200);self.send_header('Content-Length',str(len(b)));self.end_headers();self.wfile.write(b)
server=http.server.HTTPServer(('127.0.0.1',0),Handler)
threading.Thread(target=server.serve_forever,daemon=True).start()
try:
 r=subprocess.run([sys.argv[1],'--flight-http-test',f'http://127.0.0.1:{server.server_port}/'],timeout=10)
 print('HTTP test:',r.returncode);raise SystemExit(r.returncode)
finally:
 server.shutdown();server.server_close()