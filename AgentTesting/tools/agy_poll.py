import json
import os
import sys

sys.stdout.reconfigure(encoding="utf-8")

LOG = os.path.expandvars(
    r"%USERPROFILE%\.gemini\antigravity\brain\83424d9b-9e03-4c43-91a3-de877b524747\.system_generated\logs\transcript.jsonl"
)

after = int(sys.argv[1]) if len(sys.argv) > 1 else 0
for raw in open(LOG, encoding="utf-8"):
    if not raw.strip():
        continue
    row = json.loads(raw)
    step = row.get("step_index", -1)
    if step < after:
        continue
    typ = row.get("type")
    if typ == "USER_INPUT":
        print(f"\nUSER [{step}]\n{row.get('content', '')[:1600]}")
    elif typ == "PLANNER_RESPONSE":
        text = row.get("content")
        calls = row.get("tool_calls") or []
        if text:
            print(f"\nGEMINI [{step}]\n{text[:5000]}")
        if calls:
            names = []
            for call in calls:
                args = call.get("args", {})
                if isinstance(args, dict):
                    name = args.get("ToolName") or args.get("Path") or call.get("name")
                else:
                    name = call.get("name")
                names.append(str(name))
            print(f"TOOLCALLS [{step}] " + ", ".join(names))
