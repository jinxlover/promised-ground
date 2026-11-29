"""SlateInspector helpers over MCP: python slate.py TOOL '{json args}'  (e.g. Windows '{"action":"list"}')."""
import json
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import mcp_client  # noqa: E402

TS = "SlateInspectorToolset.SlateInspectorToolset"


def call(client, tool, args):
    return client.tool(TS, f"{TS}.{tool}", args)


if __name__ == "__main__":
    c = mcp_client.Client()
    if sys.argv[1] == "schema":
        print(c.call("describe_tools", {"tool_names": [f"{TS}.{t}" for t in sys.argv[2:]]})[1])
    else:
        err, text = call(c, sys.argv[1], json.loads(sys.argv[2]) if len(sys.argv) > 2 else {})
        print(("TOOL ERROR\n" if err else "") + text)
