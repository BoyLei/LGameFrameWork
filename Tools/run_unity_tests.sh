#!/usr/bin/env bash
# 用途：在已打开的 Unity Editor 内运行 EditMode 测试，不启动第二个实例，也不关闭 Editor。
# 仓库：Project3D（本地工具，不涉及远程仓库）
# 位置：Tools/run_unity_tests.sh，默认作用对象是脚本上一级目录的 Unity 工程。
# 用法：
#   Tools/run_unity_tests.sh [测试全名或过滤片段] [超时秒数]
#   默认测试：LGame.Game.Tests.MovementArbitration.MovementArbitrationScenarioTests
# 依赖：
#   - Unity Editor 已打开目标工程，并已编译 Assets/Game/Editor/MovementTestRunner/EditorTestRequestListener.cs
#   - python3（只用于解析结果 JSON）
# 行为：
#   - 写入 Temp/unity-test-request.json，Editor 内监听器调用 Test Runner API 执行测试；
#   - 结果写入 Temp/unity-test-result.json，本脚本轮询并输出，且只接受 id 与本次请求一致的结果；
#   - 使用 Temp/unity-test.lock 保证同一时间只有一个测试请求；
#   - 若 Temp/unity-test-request.running 存在，说明 Editor 内仍有测试在跑，直接拒绝新请求；
#   - 超时参数必须是正整数，避免算术比较失效导致脚本永不超时；
#   - 只操作 Temp 下的请求/结果/锁文件，不修改产品或测试代码。
# 退出码：0 全部通过；1 有失败；2 环境/监听器不可用；3 已有测试在跑；4 超时。
# 维护：监听器入口在 Assets/Game/Editor/MovementTestRunner/EditorTestRequestListener.cs。

set -euo pipefail

PROJECT_ROOT="$(cd "$(dirname "$0")/.." && pwd)"
FILTER="${1:-LGame.Game.Tests.MovementArbitration.MovementArbitrationScenarioTests}"
TIMEOUT="${2:-600}"

TEMP_DIR="$PROJECT_ROOT/Temp"
REQUEST="$TEMP_DIR/unity-test-request.json"
RUNNING="$TEMP_DIR/unity-test-request.running"
RESULT="$TEMP_DIR/unity-test-result.json"
READY="$TEMP_DIR/unity-test-listener.ready"
LOCK="$TEMP_DIR/unity-test.lock"

if ! [[ "$TIMEOUT" =~ ^[1-9][0-9]*$ ]]; then
    echo "超时秒数必须是正整数：$TIMEOUT" >&2
    exit 2
fi

if ! pgrep -f "Unity.*-projectpath $PROJECT_ROOT" >/dev/null 2>&1; then
    echo "Unity Editor 未打开：$PROJECT_ROOT" >&2
    exit 2
fi

if ! mkdir "$LOCK" 2>/dev/null; then
    echo "已有测试在运行：$LOCK" >&2
    exit 3
fi
echo "$$" > "$LOCK/pid"
cleanup() {
    rm -rf "$LOCK"
}
trap cleanup EXIT

# 等待 Editor 完成编译并注册监听器；首次添加监听器时需要一次编译。
for _ in $(seq 1 60); do
    if [ -f "$READY" ]; then
        break
    fi
    sleep 1
done
if [ ! -f "$READY" ]; then
    echo "测试监听器未就绪：请确认 Unity 已完成编译（$READY）" >&2
    exit 2
fi

if [ -e "$RUNNING" ]; then
    echo "Editor 内仍有测试在执行（${RUNNING}），请等待完成后重试" >&2
    exit 3
fi

rm -f "$REQUEST" "$RESULT"
ID="$(date +%s)-$$"
printf "{\"id\":\"%s\",\"filter\":\"%s\"}\n" "$ID" "$FILTER" > "$REQUEST.tmp"
mv "$REQUEST.tmp" "$REQUEST"

START="$(date +%s)"
while true; do
    if [ -f "$RESULT" ] && python3 - "$RESULT" "$ID" <<'PY'
import json
import sys

try:
    with open(sys.argv[1], encoding="utf-8") as handle:
        data = json.load(handle)
except (OSError, ValueError):
    sys.exit(1)
sys.exit(0 if data.get("id") == sys.argv[2] else 1)
PY
    then
        cat "$RESULT"
        python3 - "$RESULT" <<'PY'
import json
import sys

with open(sys.argv[1], encoding="utf-8") as handle:
    data = json.load(handle)
sys.exit(0 if data.get("success") else 1)
PY
        exit $?
    fi
    if [ $(( $(date +%s) - START )) -ge "$TIMEOUT" ]; then
        echo "测试超时（${TIMEOUT}s）" >&2
        exit 4
    fi
    sleep 1
done