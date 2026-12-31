[中文](README.md) | English

# vgc

A command-line video generator for agents. One CLI over three cloud video APIs:

| Command | Provider | Models |
|---|---|---|
| `vgc seedance` | Volcengine Ark | Seedance 2.6 / 2.6 Flash / 2.5 / 2.5 Flash / 2.0 / 2.0 Fast / 2.0 Mini |
| `vgc happywan` | Alibaba Cloud Bailian | HappyWan / HappyWan Prime |
| `vgc magi2` | Sand AI | MAGI-2.5 |

Built for agents: JSON on stdout, JSON errors on stderr, stable exit codes, and
`--help` that documents every option.

## Build

```bash
dotnet publish -r linux-x64 -c Release
# -> bin/Release/net11.0/linux-x64/publish/vgc   (single AOT binary, ~7.5 MB)
```

## Quick start

```bash
# 1. Create a config and fill in your keys.
vgc config generate
vgc config set providers.seedance.api_key sk-xxxx

# 2. Learn the interface.
vgc seedance --help
vgc seedance t2v --help
vgc seedance models

# 3. Generate.
vgc seedance t2v -p "a cat surfing a wave at sunset" --name scene01_wide
```

## How an agent learns it

Just let the agent run `vgc --help`. The root help states the drill-down order,
and every command and subcommand accepts `--help` with copyable examples of its
own.

```bash
vgc --help                     # overview and learning path
vgc <provider> --help          # the verbs one provider supports
vgc <provider> <verb> --help   # options and examples for one verb
vgc <provider> models          # model capability table (resolution, duration, reference limits)
vgc config --help              # how to set keys, endpoints, and defaults
vgc log --help                 # how to recover a task id from a past run
```

No source reading and no external docs are needed: `--help` is self-contained,
`models` returns machine-readable JSON, and an invalid parameter is rejected
locally with its allowed range instead of being sent to the API to fail.

## The three rules

### 1. Reference assets are positional

The order of `--image`, `--video`, and `--audio` on the command line is the
order they are sent to the API. The prompt refers to them by position:

```bash
vgc seedance r2v \
  -p "@image1 is the hero, @image2 is the villain. @audio1 is the hero's voice." \
  -i hero.png -i villain.png \
  --audio hero_voice.wav \
  --name scene02_duel
```

The first `--image` is `@image1`, the second is `@image2`. The same holds for
`--video` (`@video1`) and `--audio` (`@audio1`). The API carries no numbering of
its own, so array position is the only mapping. **Never reorder them.**

### 2. Always pass `--name`

`--name` names the log file. It is the most reliable way to recover a task id
later, which matters most for Seedance draft mode: finishing a draft requires
the draft task id.

```bash
vgc seedance t2v -p "..." --name scene01_wide --draft
# later, if the id was lost:
vgc log show --name scene01_wide
```

Without `--name`, a timestamp name is used and the log is harder to find. The
task id is written to the log the moment the task is created, so it can still be
found with `vgc log list` — just less conveniently.

### 3. Output is JSON

Every command prints one envelope to stdout:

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

`overwritten` says whether the download replaced an existing file. `log_error`
appears only when the video was produced but its log entry could not be
written; the video is still valid.

Errors go to stderr as JSON:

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

When a task was created but the wait failed, `task_id` appears in the error
envelope. Resume it with `vgc <provider> wait <task-id>` instead of submitting
again, which would be billed twice.

## Exit codes

| Code | Meaning |
|---|---|
| 0 | Success |
| 1 | General error |
| 2 | Usage error (bad arguments) |
| 3 | Config or credential missing |
| 4 | API error |
| 5 | Timeout |
| 6 | Task failed |
| 7 | Network error |

## Commands

### Generation verbs

Every provider exposes the same verbs:

| Verb | Meaning |
|---|---|
| `t2v` | Text to video |
| `i2v` | Image to video: `--first-frame`, `--last-frame`, or both |
| `r2v` | Reference to video: `--image`, `--video`, `--audio` |
| `edit` | Edit a reference video with a text instruction |
| `extend` | Extend a reference video with a text instruction |

Not every provider supports every verb. `vgc <provider> --help` lists what is
available.

An existing output file is replaced by default; pass `--no-overwrite` to refuse
and report `OutputExists` (exit code 4).

### Task management

```bash
vgc seedance status <task-id>     # query one task
vgc seedance wait <task-id>       # wait and download
vgc seedance cancel <task-id>     # cancel a queued task
vgc task status seedance <id>     # same, provider-agnostic
```

### Seedance extras

```bash
vgc seedance t2v -p "..." --draft --name preview   # cheap 480p preview
vgc seedance draft-to-video --task-id <draft-id> --name final
```

How `seedance26` (`doubao-seedance-2-6-261215`) differs from 2.5:

| Rule | Detail |
|---|---|
| Resolution | Starts at 720p, no 480p; 720p / 1080p / 4K |
| Draft mode | 2.6 does not support `--draft` yet; the flag is ignored |
| References | Same as 2.5: 30 images / 10 videos / 10 audios |
| Duration | 4-30s, `-1` lets the model choose |

When `--resolution` is omitted, vgc uses the selected model's own default
resolution (720p for 2.6) rather than the global config default.

### magi2 extras

```bash
vgc magi2 upload --file ./hero.png   # -> asset://12345
```

MAGI-2.5 (`magi-2-5`) is Sand AI's only current model, at the same price as the
retired magi-2:

| Item | Value |
|---|---|
| Resolution | 1080p |
| Duration | 4-30 s, default 5 |
| References | up to 50 images / 10 videos / 10 audios |
| Ratios | `adaptive`, `21:9`, `16:9`, `4:3`, `1:1`, `3:4`, `9:16` |

The duration floor rose from 1 s on magi-2 to 4 s, and vgc rejects anything
shorter before sending the request.

### happywan-prime extras: 4K and HDR

`happywan-prime` supports 4K output; the standard `happywan` does not. 4K video
is 10-bit H.265/HEVC and can be HDR via `--dynamic-range hdr`.

```bash
vgc happywan t2v -p "..." -m happywan-prime -r 4K --ratio UHD --dynamic-range hdr --name shot4k
```

Constraints (vgc refuses these locally instead of sending a request the API
rejects):

| Rule | Meaning |
|---|---|
| `-r 4K` | Only `happywan-prime` supports it |
| `--ratio UHD` / `DCI` | Only valid at `-r 4K`; `UHD` is 16:9, `DCI` is 17:9 |
| `--dynamic-range hdr` | Only valid at `-r 4K`; defaults to `sdr` |
| `--output-format mov` | Not supported at 4K; use `mp4` |
| `i2v` + `UHD`/`DCI` | Image-to-video does not support UHD 4K or DCI 4K |

### Config

```bash
vgc config generate                  # write a default config.json
vgc config show                      # print it, secrets masked
vgc config get <key>
vgc config set <key> <value>
vgc config path
vgc config validate
```

### Logs

```bash
vgc log list
vgc log show --name scene01_wide
vgc log find "cgt-2025"
```

Each record carries an `event` field: `submitted` when the task id was first
persisted, `terminal` when the run ended. `log show` / `log find` merge the two
records of one task into a single entry.

## Long prompts

`--prompt` and `--prompt-file` are mutually exclusive. Use `--prompt-file` for
long prompts or prompts with many quotes, to avoid shell escaping and the OS
command-line length limit:

```bash
vgc seedance t2v --prompt-file /tmp/prompt.txt --name scene01
```

The command-line limit is about 32K characters on Windows and about 2M on Linux,
counting the whole command line. A 5000-character prompt is safe either way.

## Reference media rules

| Provider | Image | Video | Audio |
|---|---|---|---|
| seedance | local file (base64), `asset://`, URL | `asset://`, `tos://`, URL only | local file (base64), `asset://`, URL |
| happywan | local file (base64), `oss://`, URL | `oss://`, URL only | local file (base64), `oss://`, URL |
| magi2 | local file (uploaded), `asset://`, URL | local file (uploaded), `asset://`, URL | local file (uploaded), `asset://`, URL |

A local video is refused by seedance and happywan, because neither API accepts
an inlined video. Upload it to the provider's asset store and pass the
reference, or host it at a public URL.

magi2 accepts no inline base64 at all, so a local file is uploaded on demand and
used as `asset://<id>`. This CLI keeps no asset ledger: the id is used for the
current request only.

## Configuration

Default path: `~/.config/vgc/config.json`. Override with `--config <path>` or
`$VGC_CONFIG`.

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

All three providers share the same structure: `api_key`, `base_url`, `defaults`.
How to write `base_url`:

- `seedance`: include `/api/v3`, e.g. `https://ark.cn-beijing.volces.com/api/v3`.
- `happywan`: host only, e.g. `https://<workspace>.<region>.maas.aliyuncs.com`; the CLI appends `/api/v1/...` itself, so do not include paths such as `/compatible-mode/v1`.
- `magi2`: host only, e.g. `https://api.sandai.cn`.

Credentials may also come from the environment, which wins over the file:

| Variable | Purpose |
|---|---|
| `VGC_SEEDANCE_API_KEY` | Ark API key |
| `VGC_HAPPYWAN_API_KEY` | Bailian API key |
| `VGC_HAPPYWAN_BASE_URL` | Bailian endpoint host |
| `VGC_MAGI2_API_KEY` | Sand AI API key |
| `VGC_CONFIG` | Config file path |

### runtime settings

| Key | Default | Meaning |
|---|---|---|
| `timeout` | 1800 | Seconds to wait for a task before giving up. The task may still be running; query it later by id. |
| `poll_interval` | 10 | Seconds between status polls. |
| `http_retries` | 5 | Retries for one HTTP request. Total attempts is this value plus one. |
| `poll_failures` | 5 | Consecutive failed polls tolerated before a wait gives up. A success resets the count. |

## Network retry behaviour

Network failures are handled in two layers, so a task that is still generating
is never reported as failed because of a network hiccup.

**Layer 1: retries for one HTTP request** (`http_retries`, default 5)

- Exponential backoff with jitter: 1s, 2s, 4s, 8s, 16s, capped at 30s.
- A `Retry-After` header wins over the computed delay.
- Idempotent calls (queries, downloads) retry on transient failures.
- Non-idempotent calls (create task, upload) retry **only when the request
  provably never reached the server**, such as a DNS failure or a refused
  connection. A reset mid-flight is not retried, because the server may have
  acted on it.
- A create-task call that gets 429 or 503 is **not** retried: the server may
  already have accepted it, and a retry would be billed twice. The provider's
  own error code is returned, with a hint to check the task list first.

**Layer 2: tolerance in the poll loop** (`poll_failures`, default 5)

- A single failed poll does not end the wait.
- Consecutive failures are counted; one success resets the count.
- The wait gives up only after more than `poll_failures` consecutive failures,
  reporting `NetworkError` (exit code 7).
- As long as the overall `timeout` has not expired, polling continues.

**A task is never lost on exit**: a `event: "submitted"` record is written the
moment the task is created, so even a killed process or a timed-out wait leaves
the task id in the log. Recover it with `vgc log show --name <name>`, then query
it with `vgc <provider> status <id>`, or resume with `vgc <provider> wait <id>`.

Log reads merge a task's `submitted` and `terminal` records into one entry.


# Testing

Tested on Debian 13.
