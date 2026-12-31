中文 | [English](README_EN.md)

# vgc

面向智能体（agent）的命令行视频生成工具。一个 CLI 统一三个云端视频 API：

| 命令 | 服务商 | 模型 |
|---|---|---|
| `vgc seedance` | 火山方舟（Volcengine Ark） | Seedance 2.6 / 2.6 Flash / 2.5 / 2.5 Flash / 2.0 / 2.0 Fast / 2.0 Mini |
| `vgc happywan` | 阿里云百炼（Bailian） | HappyWan / HappyWan Prime |
| `vgc magi2` | Sand AI | MAGI-2.5 |

为智能体而设计：stdout 输出 JSON，stderr 输出 JSON 错误，退出码稳定，`--help` 完整说明每个选项。

## 编译

```bash
dotnet publish -r linux-x64 -c Release
# -> bin/Release/net11.0/linux-x64/publish/vgc   （AOT 单文件，约 7.5 MB）
```

## 快速开始

```bash
# 1. 生成配置并填入密钥
vgc config generate
vgc config set providers.seedance.api_key sk-xxxx

# 2. 学习接口
vgc seedance --help
vgc seedance t2v --help
vgc seedance models

# 3. 生成
vgc seedance t2v -p "一只猫在夕阳下的浪尖冲浪" --name scene01_wide
```

## 智能体如何学习

让智能体直接运行 `vgc --help` 即可。根帮助写明了逐层查阅的顺序，每个命令和
子命令都接受 `--help`，且各自带可复制的示例。

```bash
vgc --help                     # 总览与学习路径
vgc <provider> --help          # 该服务商支持的动词
vgc <provider> <verb> --help   # 某个动词的选项与示例
vgc <provider> models          # 模型能力表（分辨率、时长、参考数量上限）
vgc config --help              # 如何设置密钥、接入点与默认值
vgc log --help                 # 如何从历史运行中找回任务 ID
```

无需阅读源码或外部文档：`--help` 是自包含的，`models` 返回机器可读的 JSON，
参数非法时 vgc 会在本地拒绝并说明取值范围，而不是把请求发出去等 API 报错。

## 三条铁律

### 1. 参考素材按位置对应

`--image`、`--video`、`--audio` 在命令行上的顺序，就是发送给 API 的顺序。提示词按位置引用它们：

```bash
vgc seedance r2v \
  -p "@image1 是主角，@image2 是反派。@audio1 是主角的音色。" \
  -i hero.png -i villain.png \
  --audio hero_voice.wav \
  --name scene02_duel
```

第一个 `--image` 就是 `@image1`，第二个是 `@image2`。`--video`（`@video1`）和 `--audio`（`@audio1`）同理。API 本身没有编号字段，数组位置是唯一的对应关系。**切勿打乱顺序。**

### 2. 始终传 `--name`

`--name` 决定日志文件名。它是日后找回任务 ID 最可靠的途径，对 Seedance 的样片模式尤其重要：把样片转成成片必须提供样片任务 ID。

```bash
vgc seedance t2v -p "..." --name scene01_wide --draft
# 日后若忘了 ID：
vgc log show --name scene01_wide
```

不传 `--name` 时会用时间戳命名，日志更难查找。任务创建成功后 ID 会立即写入日志，
所以即使忘了 `--name` 也能从 `vgc log list` 里翻到，只是不如指定名字方便。

### 3. 输出是 JSON

每个命令向 stdout 输出一个信封：

```json
{
  "ok": true,
  "provider": "seedance",
  "mode": "t2v",
  "name": "scene01_wide",
  "task_id": "cgt-2025...",
  "status": "succeeded",
  "video_url": "https://...",
  "saved_to": "/path/output/scene01_wide.mp4",
  "seed": 12345,
  "resolution": "480p",
  "elapsed_sec": 87.3,
  "overwritten": false,
  "log_path": "/path/logs/scene01_wide.json"
}
```

`overwritten` 表示本次下载是否覆盖了已存在的同名文件。`log_error` 仅在
"视频已生成但日志写入失败"时出现，此时视频仍然有效。

错误以 JSON 输出到 stderr：

```json
{
  "ok": false,
  "task_id": "cgt-2025...",
  "error": {
    "code": "ModelNotOpen",
    "message": "...",
    "hint": "Open the model in the provider's console first.",
    "exit_code": 4
  }
}
```

任务创建成功后若等待失败，`task_id` 会出现在错误信封里，可直接用
`vgc <provider> wait <task-id>` 恢复，不必重新提交（避免重复计费）。

## 退出码

| 码 | 含义 |
|---|---|
| 0 | 成功 |
| 1 | 通用错误 |
| 2 | 参数错误 |
| 3 | 配置或凭据缺失 |
| 4 | API 错误 |
| 5 | 超时 |
| 6 | 任务失败 |
| 7 | 网络错误 |

## 命令

### 生成动词

每个服务商都提供同一套动词：

| 动词 | 含义 |
|---|---|
| `t2v` | 文生视频 |
| `i2v` | 图生视频：`--first-frame`、`--last-frame`，或两者都给 |
| `r2v` | 参考生视频：`--image`、`--video`、`--audio` |
| `edit` | 按提示词编辑参考视频 |
| `extend` | 按提示词延长参考视频 |

并非每个服务商都支持全部动词。`vgc <provider> --help` 会列出可用的。

默认会覆盖同名输出文件；加 `--no-overwrite` 则拒绝覆盖并返回 `OutputExists`（退出码 4）。

### 任务管理

```bash
vgc seedance status <task-id>     # 查询单个任务
vgc seedance wait <task-id>       # 等待并下载
vgc seedance cancel <task-id>     # 取消排队中的任务
vgc task status seedance <id>     # 同上，跨服务商统一写法
```

### Seedance 专有

```bash
vgc seedance t2v -p "..." --draft --name preview   # 便宜的 480p 样片
vgc seedance draft-to-video --task-id <draft-id> --name final
```

`seedance26`（`doubao-seedance-2-6-261215`）与 2.5 的差别：

| 规则 | 说明 |
|---|---|
| 分辨率 | 从 720p 起步，无 480p；支持 720p / 1080p / 4K |
| 样片模式 | 2.6 暂不支持 `--draft`，该选项会被忽略 |
| 参考素材 | 与 2.5 相同：30 张图 / 10 段视频 / 10 段音频 |
| 时长 | 4–30 秒，`-1` 由模型自选 |

未指定 `--resolution` 时，vgc 采用所选模型自己的默认分辨率（2.6 为 720p），
而不是配置里的全局默认值。

### magi2 专有

```bash
vgc magi2 upload --file ./hero.png   # -> asset://12345
```

MAGI-2.5（`magi-2-5`）是 Sand AI 当前的唯一模型，与已下线的 magi-2 同价：

| 项 | 值 |
|---|---|
| 分辨率 | 1080p |
| 时长 | 4–30 秒，默认 5 |
| 参考素材 | 最多 50 张图 / 10 段视频 / 10 段音频 |
| 比例 | `adaptive`、`21:9`、`16:9`、`4:3`、`1:1`、`3:4`、`9:16` |

时长下限从 magi-2 的 1 秒提高到 4 秒，vgc 会在本地拒绝更短的值。

### happywan-prime 专有：4K 与 HDR

`happywan-prime` 支持 4K 输出，标准版 `happywan` 不支持。4K 视频为 10bit
H.265/HEVC 编码，并可用 `--dynamic-range hdr` 输出 HDR。

```bash
vgc happywan t2v -p "..." -m happywan-prime -r 4K --ratio UHD --dynamic-range hdr --name shot4k
```

约束（vgc 会在本地拒绝，不会把请求发出去）：

| 规则 | 说明 |
|---|---|
| `-r 4K` | 仅 `happywan-prime` 支持 |
| `--ratio UHD` / `DCI` | 仅在 `-r 4K` 下有效；`UHD` 为 16:9，`DCI` 为 17:9 |
| `--dynamic-range hdr` | 仅在 `-r 4K` 下有效，默认 `sdr` |
| `--output-format mov` | 4K 下不支持，请用 `mp4` |
| `i2v` + `UHD`/`DCI` | 图生视频不支持 UHD 4K 与 DCI 4K |

### 配置

```bash
vgc config generate                  # 生成默认 config.json
vgc config show                      # 打印配置，密钥已脱敏
vgc config get <key>
vgc config set <key> <value>
vgc config path
vgc config validate
```

### 日志

```bash
vgc log list
vgc log show --name scene01_wide
vgc log find "cgt-2025"
```

每条记录带 `event` 字段：`submitted` 表示任务 ID 刚落盘，`terminal` 表示本次运行结束。
`log show` / `log find` 会把同一任务的这两条合并为一条呈现。

## 参考素材规则

| 服务商 | 图片 | 视频 | 音频 |
|---|---|---|---|
| seedance | 本地文件（base64）、`asset://`、URL | 仅 `asset://`、`tos://`、URL | 本地文件（base64）、`asset://`、URL |
| happywan | 本地文件（base64）、`oss://`、URL | 仅 `oss://`、URL | 本地文件（base64）、`oss://`、URL |
| magi2 | 本地文件（自动上传）、`asset://`、URL | 本地文件（自动上传）、`asset://`、URL | 本地文件（自动上传）、`asset://`、URL |

seedance 和 happywan 会拒绝本地视频，因为两者的 API 都不接受内联视频。请把片段上传到对应服务商的素材库后传引用，或放到公网 URL。

magi2 完全不接受内联 base64，所以本地文件会即时上传并作为 `asset://<id>` 使用。本 CLI 不维护素材账本：该 ID 仅用于当次请求。

## 长提示词

`--prompt` 与 `--prompt-file` 互斥。长提示词或含大量引号的提示词请用 `--prompt-file`，以避开 shell 转义和操作系统命令行长度限制：

```bash
vgc seedance t2v --prompt-file /tmp/prompt.txt --name scene01
```

命令行长度上限在 Windows 上约 32K 字符，在 Linux 上约 2M 字符，且统计的是整条命令行。5000 字的提示词在两者下都安全。

## 配置

默认路径：`~/.config/vgc/config.json`。可用 `--config <path>` 或 `$VGC_CONFIG` 覆盖。

```json
{
  "output_dir": "./output",
  "log_dir": "./logs",
  "runtime": {
    "timeout": 1800,
    "poll_interval": 10,
    "http_retries": 5,
    "poll_failures": 5
  },
  "providers": {
    "seedance": {
      "api_key": "",
      "base_url": "https://ark.cn-beijing.volces.com/api/v3",
      "defaults": { "model": "seedance25", "resolution": "480p", "ratio": "adaptive", "duration": 5 }
    },
    "happywan": {
      "api_key": "",
      "base_url": "https://<workspace>.<region>.maas.aliyuncs.com",
      "defaults": { "model": "happywan", "resolution": "480P", "ratio": "adaptive", "duration": 5, "dynamic_range": "sdr" }
    },
    "magi2": {
      "api_key": "",
      "base_url": "https://api.sandai.cn",
      "defaults": { "model": "magi-2-5", "resolution": "1080p", "ratio": "adaptive", "duration": 5 }
    }
  }
}
```

三个服务商的配置结构完全一致：`api_key`、`base_url`、`defaults`。`base_url` 的写法：

- `seedance`：填到 `/api/v3`，如 `https://ark.cn-beijing.volces.com/api/v3`。
- `happywan`：只填 host，如 `https://<workspace>.<region>.maas.aliyuncs.com`；`/api/v1/...` 由 CLI 拼接，不要带 `/compatible-mode/v1` 等路径。
- `magi2`：只填 host，如 `https://api.sandai.cn`。

### runtime 参数

| 参数 | 默认值 | 含义 |
|---|---|---|
| `timeout` | 1800 | 等待任务完成的总秒数。超时后任务可能仍在运行，可用任务 ID 稍后查询。 |
| `poll_interval` | 10 | 两次状态轮询之间的秒数。 |
| `http_retries` | 5 | 单个 HTTP 请求的重试次数。总尝试次数为该值加一。 |
| `poll_failures` | 5 | 轮询连续失败多少次后放弃等待。成功一次即清零。 |

### 环境变量

凭据也可来自环境变量，其优先级高于配置文件：

| 变量 | 用途 |
|---|---|
| `VGC_SEEDANCE_API_KEY` | 方舟 API Key |
| `VGC_HAPPYWAN_API_KEY` | 百炼 API Key |
| `VGC_HAPPYWAN_BASE_URL` | 百炼接入点地址 |
| `VGC_MAGI2_API_KEY` | Sand AI API Key |
| `VGC_CONFIG` | 配置文件路径 |

## 网络重试机制

网络失败分两层处理，确保一个正在生成的任务不会因为网络抖动被误判为失败。

**第一层：单个 HTTP 请求的重试**（`http_retries`，默认 5）

- 退避为指数加抖动：1s、2s、4s、8s、16s，上限 30s
- 若响应带 `Retry-After` 头，优先采用该值
- 幂等请求（查询、下载）在瞬时故障时重试
- 非幂等请求（创建任务、上传素材）**仅在请求确定未送达服务器时**才重试，例如 DNS 解析失败或连接被拒。连接中途断开不重试，因为服务器可能已经执行
- 创建任务收到 429 或 503 时**不重试**：服务端可能已经受理，重试会导致重复计费。此时返回服务商错误码，并在 `hint` 中提示先到控制台确认任务列表

**第二层：轮询循环的容错**（`poll_failures`，默认 5）

- 单次轮询失败不会终止整个等待
- 累计"连续失败次数"，成功一次即清零
- 连续失败超过 `poll_failures` 才放弃，报 `NetworkError`（退出码 7）
- 只要总超时（`timeout`）未到，就继续下一轮轮询

**退出时任务不会丢失**：任务创建成功后立即写入一条 `event: "submitted"` 记录，
即使进程随后被杀或等待超时，任务 ID 也已在日志里。可用 `vgc log show --name <name>`
找回，再用 `vgc <provider> status <id>` 查询，或直接 `vgc <provider> wait <id>` 续等。

日志读取时会把同一任务的 `submitted` 与 `terminal` 记录合并为一条呈现。

# 测试

已在 Debian 13 通过。
