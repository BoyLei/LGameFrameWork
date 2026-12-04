#!/usr/bin/env python3
"""从 Assets/Game/Config/ResourceQuality.json 生成启动资源配置。

仓库：https://github.com/BoyLei/LGameFrameWork
用法：python3 Tools/generate_resource_config.py [--input PATH] [--output PATH] [--check]
默认输入、输出相对脚本所属仓库，可用参数覆盖。
依赖 Python 3.8+ 标准库，不联网，不改 Unity 设置。恢复及维护见 Docs/ResourceSystem/resource-config.md。
"""

import argparse
import json
import math
import os
from pathlib import Path
import tempfile

ROOT = Path(__file__).resolve().parents[1]
DEFAULT_INPUT = ROOT / "Assets" / "Game" / "Config" / "ResourceQuality.json"
DEFAULT_OUTPUT = ROOT / "Assets" / "Game" / "Runtime" / "Settings" / "ResConfig.cs"
LEVELS = ("Low", "Medium", "High")
PROFILE_FIELDS = {
    "prefabIdleSeconds": "seconds",
    "assetIdleSeconds": "seconds",
    "defaultPoolInstanceIdleSeconds": "seconds",
    "defaultPoolCapacity": "count",
    "scanBudget": "budget",
    "destroyBudget": "budget",
    "entryBudget": "budget",
}
POOL_FIELDS = ("capacity", "prewarmCount", "idleSeconds")
FLOAT_MAX = 3.4028234663852886e38


def unique_object(pairs):
    result = {}
    for key, value in pairs:
        if key in result:
            raise ValueError(f"JSON 键重复：{key}")
        result[key] = value
    return result


def require_keys(value, context, required=(), optional=()):
    if not isinstance(value, dict):
        raise ValueError(f"{context} 必须是对象")

    missing = set(required) - value.keys()
    unknown = value.keys() - set(required) - set(optional)
    if missing or unknown:
        raise ValueError(f"{context} 字段无效，缺少 {sorted(missing)}，未知 {sorted(unknown)}")


def integer(value, context, minimum=0):
    if type(value) is not int or not minimum <= value <= 2147483647:
        raise ValueError(f"{context} 必须是 {minimum} 至 2147483647 的整数")
    return str(value)


def seconds(value, context):
    if type(value) not in (int, float) or not 0 <= value <= FLOAT_MAX or not math.isfinite(value):
        raise ValueError(f"{context} 必须是非负且可用 C# float 表示的秒数")
    return f"{float(value)!r}f"


def pool_literals(values, context):
    capacity = integer(values["capacity"], context + ".capacity")
    prewarm = integer(values["prewarmCount"], context + ".prewarmCount")
    if values["prewarmCount"] > values["capacity"]:
        raise ValueError(f"{context}.prewarmCount 不得大于 capacity")

    idle_seconds = values["idleSeconds"]
    ttl = "-1f" if idle_seconds is None else seconds(idle_seconds, context + ".idleSeconds")
    return capacity, prewarm, ttl


def generate(data):
    require_keys(data, "配置根", ("profiles", "pools"))
    require_keys(data["profiles"], "profiles", LEVELS)
    if not isinstance(data["pools"], dict):
        raise ValueError("pools 必须是对象")
    arguments = {level: [] for level in LEVELS}

    for level in LEVELS:
        profile = data["profiles"][level]
        context = f"profiles.{level}"
        require_keys(profile, context, PROFILE_FIELDS)
        for field, kind in PROFILE_FIELDS.items():
            if kind == "seconds":
                value = seconds(profile[field], f"{context}.{field}")
            else:
                value = integer(profile[field], f"{context}.{field}", minimum=1 if kind == "budget" else 0)
            arguments[level].append(f"{field}: {value}")

    for address, pool in sorted(data["pools"].items()):
        if not address.strip():
            raise ValueError("池地址必须包含非空白字符")
        context = f"pools[{address!r}]"
        require_keys(pool, context, ("default",), ("overrides",))
        require_keys(pool["default"], context + ".default", POOL_FIELDS)
        pool_literals(pool["default"], context + ".default")
        overrides = pool.get("overrides", {})
        require_keys(overrides, context + ".overrides", optional=LEVELS)

        for level in LEVELS:
            override = overrides.get(level, {})
            profile_context = f"{context}.{level}"
            require_keys(override, profile_context, optional=POOL_FIELDS)
            effective = {**pool["default"], **override}
            capacity, prewarm, ttl = pool_literals(effective, profile_context)
            address_literal = json.dumps(address, ensure_ascii=True)
            arguments[level].append(f"new ResourceConfiguration.Pool({address_literal}, {capacity}, {prewarm}, {ttl})")

    lines = [
        "// 由 Tools/generate_resource_config.py 生成，默认源为 Assets/Game/Config/ResourceQuality.json。",
        "// 来源 https://github.com/BoyLei/LGameFrameWork",
        "using System;",
        "using AddressableResources;",
        "",
        "namespace LGame.Game.Settings",
        "{",
        "    /// <summary>按品质档位提供启动所需的资源及对象池参数。</summary>",
        "    public static class ResConfig",
        "    {",
    ]
    for level in LEVELS:
        lines.extend([
            f"        private static readonly ResourceConfiguration {level.lower()} = new ResourceConfiguration(",
            ",\n".join(f"            {argument}" for argument in arguments[level]) + ");",
            "",
        ])
    lines.extend([
        "        /// <summary>返回指定档位共享的只读资源配置，非法档位会被拒绝。</summary>",
        "        public static ResourceConfiguration Get(GameQualityLevel level)",
        "        {",
        "            switch (level)",
        "            {",
    ])
    for level in LEVELS:
        lines.extend([
            f"                case GameQualityLevel.{level}:",
            f"                    return {level.lower()};",
        ])
    lines.extend([
        "                default:",
        "                    throw new ArgumentOutOfRangeException(nameof(level));",
        "            }",
        "        }",
        "    }",
        "}",
        "",
    ])
    return "\n".join(lines).encode("utf-8")


def write_atomic(path, data):
    temporary_path = None
    try:
        with tempfile.NamedTemporaryFile(dir=path.parent, delete=False) as temporary:
            temporary_path = Path(temporary.name)
            temporary.write(data)
        if path.exists():
            temporary_path.chmod(path.stat().st_mode)
        os.replace(temporary_path, path)
    finally:
        if temporary_path is not None:
            temporary_path.unlink(missing_ok=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--input", type=Path, default=DEFAULT_INPUT, help="源 JSON 路径")
    parser.add_argument("--output", type=Path, default=DEFAULT_OUTPUT, help="输出 C# 路径，父目录必须已存在")
    parser.add_argument("--check", action="store_true", help="仅检查生成结果是否一致")
    args = parser.parse_args()
    source = args.input.resolve()
    output = args.output.resolve()
    print(f"来源：{source}\n目标：{output}", flush=True)
    stage = "读取配置"
    try:
        if source == output:
            raise ValueError("输入和输出必须使用不同文件")
        data = json.loads(source.read_text(encoding="utf-8"), object_pairs_hook=unique_object)
        stage = "验证并生成配置"
        generated = generate(data)
        stage = "检查输出"
        if output.exists() and output.read_bytes() == generated:
            print("生成结果一致")
            return

        if args.check:
            raise ValueError("输出缺失或不一致，请重新运行生成工具")

        stage = "写入输出"
        write_atomic(output, generated)
        print("已更新生成文件")
    except (OSError, ValueError) as error:
        parser.exit(1, f"{stage}失败：{error}\n")


if __name__ == "__main__":
    main()
