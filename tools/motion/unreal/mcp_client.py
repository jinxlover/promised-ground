"""Tiny client for the Unreal 5.9 editor's MCP server (http://127.0.0.1:8000/mcp). Standard library only.

    python mcp_client.py py SCRIPT.py [CONFIG_JSON]   run a script in the editor (CONFIG line replaced)
    python mcp_client.py tool TOOLSET TOOL ARGS_JSON  call one toolset tool
    python mcp_client.py describe TOOLSET             list a toolset's tools
"""

import json
import re
import sys
import time
import urllib.error
import urllib.request

URL = "http://127.0.0.1:8000/mcp"


class Client:
    def __init__(self, url=URL):
        self.url, self.session, self.next_id = url, None, 1
        self._post({"jsonrpc": "2.0", "id": self._id(), "method": "initialize", "params": {
            "protocolVersion": "2025-06-18", "capabilities": {}, "clientInfo": {"name": "winterline", "version": "1"}}})
        self._post({"jsonrpc": "2.0", "method": "notifications/initialized"})

    def _id(self):
        self.next_id += 1
        return self.next_id

    def _post(self, body, timeout=600):
        headers = {"Content-Type": "application/json", "Accept": "application/json, text/event-stream"}
        if self.session:
            headers["Mcp-Session-Id"] = self.session
        req = urllib.request.Request(self.url, json.dumps(body).encode(), headers)
        with urllib.request.urlopen(req, timeout=timeout) as resp:
            self.session = resp.headers.get("Mcp-Session-Id") or self.session
            if "id" not in body:
                return None
            if "event-stream" in resp.headers.get("Content-Type", ""):
                for line in resp:
                    if line.startswith(b"data:"):
                        msg = json.loads(line[5:])
                        if msg.get("id") == body["id"]:
                            return msg
                return None
            return json.loads(resp.read())

    def call(self, name, arguments, retries=30):
        """Call an MCP tool; retries while the editor reports a slow task. Returns (is_error, text)."""
        for _ in range(retries):
            out = self._post({"jsonrpc": "2.0", "id": self._id(), "method": "tools/call",
                              "params": {"name": name, "arguments": arguments}})
            result = (out or {}).get("result", out) or {}
            texts = [c.get("text", "") for c in result.get("content", []) if c.get("type") == "text"]
            text = "\n".join(texts) if texts else json.dumps(result)
            if "running a slow task" in text:
                time.sleep(5)
                continue
            return bool(result.get("isError")), text
        return True, "gave up: editor stayed busy"

    def tool(self, toolset, tool, arguments):
        return self.call("call_tool", {"toolset_name": toolset, "tool_name": tool, "arguments": arguments})

    def python(self, code):
        return self.tool("editor_toolset.toolsets.python_scripting.PythonScriptingTools", "execute_python",
                         {"script": {"content": code, "language": "Python"}})


def script_with_config(path, config):
    code = open(path, encoding="utf-8").read()
    if config is not None:
        code, n = re.subn(r"^CONFIG = \{.*?\}\n", "CONFIG = " + repr(config).replace("\\", "\\\\") + "\n", code,
                          count=1, flags=re.S | re.M)
        if n != 1:
            raise SystemExit("no CONFIG line to replace in " + path)
    return code


if __name__ == "__main__":
    c = Client()
    if sys.argv[1] == "py":
        cfg = json.loads(sys.argv[3]) if len(sys.argv) > 3 else None
        err, text = c.python(script_with_config(sys.argv[2], cfg))
    elif sys.argv[1] == "tool":
        err, text = c.tool(sys.argv[2], sys.argv[3], json.loads(sys.argv[4]))
    elif sys.argv[1] == "describe":
        err, text = c.call("describe_toolsets", {"toolset_names": [sys.argv[2]]})
    else:
        raise SystemExit(__doc__)
    print(("TOOL ERROR\n" if err else "") + text)
