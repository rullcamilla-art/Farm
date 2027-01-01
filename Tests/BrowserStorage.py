"""Exercise the actual JavaScript storage functions in Chrome with a mock Unity memory bridge."""
from pathlib import Path
import http.server
import os
import shutil
import subprocess
import tempfile
import threading

root = Path(__file__).resolve().parents[1]
plugin = (root / "Assets/Plugins/WebGL/FarmStorage.jslib").read_text("utf-8")
html = """<!doctype html><body>pending<script>
var LibraryManager={library:{}},mergeInto=Object.assign;
var UTF8ToString=x=>x,lengthBytesUTF8=x=>new TextEncoder().encode(x).length;
var _malloc=size=>({size}), stringToUTF8=(x,p,s)=>{ if(s<=lengthBytesUTF8(x))throw Error("size");p.str=x; };
""" + plugin + """
var {FarmRead,FarmCommit}=LibraryManager.library;
const k="com.maxim.farm/farm.json",old='{"version":5,"test":"морковь"}',fresh='{"version":6,"coins":321}';
function assert(ok){if(!ok)throw Error('assertion failed');}
function read(key){return FarmRead(key).str;}
if(location.search==='?restart') {
  assert(read(k)==='+'+fresh && read(k+'.bak')==='+'+old);
  assert(FarmCommit(k,old,old,0)===0);
  localStorage.setItem(k,"{");
  assert(FarmCommit(k,fresh,old,1)===1);
  assert(read(k+'.bak')==='+'+old);
  assert(FarmCommit(k,"x".repeat(12*1024*1024),fresh,0)===0);
  assert(read(k)==='+'+fresh);
  document.body.textContent='PASS restart conflict quota';
} else if (!sessionStorage.getItem('saved')) {
  assert(read(k)==='-');
  assert(FarmCommit(k,old,null,0)===1);
  assert(FarmCommit(k,fresh,old,0)===1);
  sessionStorage.setItem('saved','1');
  location.reload();
} else {
  assert(read(k)==='+'+fresh && read(k+'.bak')==='+'+old);
  document.body.textContent='PASS reload primary backup';
}
</script>"""

class Handler(http.server.BaseHTTPRequestHandler):
    def do_GET(self):
        body = html.encode()
        self.send_response(200)
        self.send_header('Content-Type','text/html; charset=utf-8')
        self.send_header('Content-Length', str(len(body)))
        self.end_headers()
        self.wfile.write(body)

def run():
    chrome = os.getenv("CHROME") or shutil.which("google-chrome") or shutil.which("chromium")
    if not chrome:
        chrome = str(Path(os.getenv("ProgramFiles", "C:/Program Files")) / "Google/Chrome/Application/chrome.exe")
    work = root / ".work"
    work.mkdir(exist_ok=True)
    with http.server.HTTPServer(("127.0.0.1", 0), Handler) as server, tempfile.TemporaryDirectory(dir=work) as profile:
        threading.Thread(target=server.serve_forever, daemon=True).start()
        try:
            for query, expected in [("", "reload"), ("?restart", "restart")]:
                result = subprocess.run([
                    chrome, "--headless", "--disable-gpu", "--disable-background-networking",
                    "--no-first-run", "--disable-extensions", "--user-data-dir=" + profile,
                    "--virtual-time-budget=3000", "--dump-dom",
                    f"http://127.0.0.1:{server.server_port}/{query}"
                ], capture_output=True, timeout=60, check=True)
                if f"<body>PASS {expected}".encode() not in result.stdout:
                    raise AssertionError(result.stdout[:200])
                print("PASS", expected)
        finally:
            server.shutdown()


if __name__ == "__main__":
    run()
