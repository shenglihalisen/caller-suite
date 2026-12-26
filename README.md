# Caller Suite · MQTT 喊人系统

把「请 XXX 到语文老师办公室」这类通知，从教师端一键发出去，接收端在 ClassIsland 浮窗（或独立窗口）上强提醒 + 语音播报。

A MQTT-based roll-call / paging system: a teacher sends a message, and the receiving desktop pops a strong reminder with TTS, either inside ClassIsland or as a standalone app.

---

## 组成 · Components

| 目录 | 项目 | 技术栈 | 作用 |
|---|---|---|---|
| `plugin/` | **ClassIsland.MqttCaller** | C# / ClassIsland 插件 SDK | 挂在 ClassIsland 上，浮窗下弹强提醒；圆角/不透明度/展示时长可调，支持多条堆叠（最多 5 条）、本地存档 |
| `standalone/` | **StandaloneCaller** | C# / Avalonia | 不依赖 ClassIsland 的独立版，内嵌 .NET 运行时，可开机自启 |
| `teacher/` | **TeacherCaller** | Web (mqtt.js) + Android (Kotlin) | 教师发话端：网页版与安卓 APK，可拉取历史消息、收接收端回执 |

三者共用同一套 MQTT 主题协议。

---

## 架构 · Architecture

```
教师端 (web / android)
      │  publish  {text, params}
      ▼
   MQTT Broker
      │  subscribe
      ▼
接收端 ──┬── ClassIsland 插件（浮窗下弹）
         └── 独立桌面应用（自绘窗口）
                 │  publish  ack（回执主题）
                 ▼
            教师端显示"已收到"
```

- 消息体支持参数：是否朗读、朗读次数、展示时长。
- 接收端收到后向回执主题发一条确认，教师端据此判断送达。
- 接收端本地存档（JSONL，保留 500 条），设置页可查看历史。

---

## 构建 · Build

### 插件（`plugin/`）
```bash
dotnet build ClassIsland.MqttCaller/ClassIsland.MqttCaller.csproj -c Release
# 打包为 .cipx 后装入 ClassIsland 插件目录
```

### 独立版（`standalone/`）
```bash
dotnet publish StandaloneCaller/StandaloneCaller.csproj -c Release -r win-x64 --self-contained true
```

### 教师端（`teacher/`）
```bash
# Web：直接用浏览器打开 web/index.html，或起一个静态服务器
# Android：
cd android && ./gradlew assembleDebug
```

---

## 配置 · Configuration

三个端都在各自的设置页填写 MQTT 连接信息（服务器地址、端口、账号、密钥、主题）。

**凭据不入库**：仓库内不含任何真实 MQTT 账号或密钥；安卓端把设置存进 `SharedPreferences`，桌面端存在用户配置目录。

Credentials are never committed. The Android client stores settings in `SharedPreferences`; desktop clients use per-user config directories.

---

## 已知限制 · Known limitations

- 局域网 MQTT 延迟实测在几十毫秒量级，跨网络取决于 broker 位置。
- 独立版内嵌 .NET 运行时，包体较大（约 200 MB 未压缩）。
- Web 端从 `file://` 打开时会自动切 `wss`（`file://` 是安全上下文，直接连 `ws` 会被浏览器拦）。

---

## 许可 · License

本项目统一采用 GPLNC-1.0（GPL-3.0 + No-Claude），见根目录 LICENSE 与 NOTICE；各子项目保留原有版权署名。

---

## 来源 · Provenance

三个子项目原为独立仓库，2026-12-05 用 `git subtree` 合并至此，**各自提交历史完整保留**。
