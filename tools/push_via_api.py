"""通过 GitHub REST API 提交（绕过 git 的 TLS 代理证书问题）。

用 curl 做 HTTP（走系统证书库），token 从 git credential 取，不落屏。
"""
import base64
import json
import subprocess
import sys

OWNER, REPO = "wee0123", "wasteland-watchtower"
API = f"https://api.github.com/repos/{OWNER}/{REPO}"


def token() -> str:
    out = subprocess.run(
        ["git", "credential", "fill"],
        input="protocol=https\nhost=github.com\n\n",
        capture_output=True, text=True, check=True).stdout
    for line in out.splitlines():
        if line.startswith("password="):
            return line.split("=", 1)[1].strip()
    raise SystemExit("拿不到 token")


TOKEN = token()


def call(method: str, url: str, payload=None) -> dict:
    args = ["curl", "-sS", "-X", method, url,
            "-H", f"Authorization: Bearer {TOKEN}",
            "-H", "Accept: application/vnd.github+json",
            "-H", "Content-Type: application/json"]
    if payload is not None:
        args += ["--data-binary", "@-"]
    p = subprocess.run(args, input=json.dumps(payload) if payload is not None else None,
                       capture_output=True, text=True)
    if p.returncode != 0:
        raise SystemExit(f"curl 失败：{p.stderr[:300]}")
    try:
        return json.loads(p.stdout)
    except json.JSONDecodeError:
        raise SystemExit(f"非 JSON 响应：{p.stdout[:300]}")


ref = call("GET", f"{API}/git/ref/heads/main")
head = ref["object"]["sha"]
base_tree = call("GET", f"{API}/git/commits/{head}")["tree"]["sha"]
print(f"远端 HEAD {head[:8]}  tree {base_tree[:8]}")

files = subprocess.run(["git", "diff", "--name-only", "origin/main", "HEAD"],
                       capture_output=True, text=True, check=True).stdout.split()
if not files:
    raise SystemExit("与 origin/main 没有差异")
print("待推送：", files)
entries = []
for path in files:
    with open(path, "rb") as f:
        raw = f.read()
    blob = call("POST", f"{API}/git/blobs",
                {"content": base64.b64encode(raw).decode(), "encoding": "base64"})
    if "sha" not in blob:
        raise SystemExit(f"建 blob 失败：{blob}")
    entries.append({"path": path, "mode": "100644", "type": "blob", "sha": blob["sha"]})
    print(f"  blob {path} {blob['sha'][:8]} ({len(raw)} bytes)")

tree = call("POST", f"{API}/git/trees", {"base_tree": base_tree, "tree": entries})
if "sha" not in tree:
    raise SystemExit(f"建 tree 失败：{tree}")

msg = subprocess.run(["git", "log", "-1", "--pretty=%B"],
                     capture_output=True, text=True, check=True).stdout.strip()
commit = call("POST", f"{API}/git/commits",
              {"message": msg, "tree": tree["sha"], "parents": [head]})
if "sha" not in commit:
    raise SystemExit(f"建 commit 失败：{commit}")

upd = call("PATCH", f"{API}/git/refs/heads/main", {"sha": commit["sha"], "force": False})
if upd.get("object", {}).get("sha") != commit["sha"]:
    raise SystemExit(f"更新分支失败：{upd}")

print(f"已提交 {commit['sha'][:8]}  文件 {len(files)} 个")
