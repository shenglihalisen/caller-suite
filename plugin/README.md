# MQTT 喊人 / MQTT Caller

## 简介

通过 MQTT 接收喊人消息，在 ClassIsland 主浮窗下方弹出一个同风格通知窗，并按参数朗读语音。适用于校园广播找人、教师通知等场景。

## 功能

- 从主浮窗下方弹出通知，不遮挡全屏
- 使用 Windows SAPI 语音朗读，支持按消息参数指定朗读次数
- 消息可指定是否朗读、朗读几次
- ClassIsland 风格倒计时条，读完/倒计时结束自动消失
- 设置页可调：不透明度、圆角、展示时长、长文本滚动
- 支持标准 MQTT broker，断线自动重连
- 凭据只存在插件配置目录，不写死在插件包内

## 消息格式

推荐 JSON：

```json
{
  "content": "请张三到语文老师办公室",
  "speech": true,
  "repeat": 2
}
```

| 字段 | 类型 | 默认 | 说明 |
|---|---|---|---|
| `content` | string | 必填 | 显示与朗读的文本 |
| `speech` | bool | true | 是否朗读 |
| `repeat` | int | 1 | 朗读次数（1–10） |

也兼容纯文本消息（整句显示并朗读 1 次）。

## 配置

打开【应用设置】→【MQTT 喊人】，填写服务器、端口、账号、密码、项目名、主题，以及外观参数。点击【保存并重连】生效。

完整 MQTT 主题按 `账号/项目名/主题` 自动拼接。

---

## Overview

Receives "call someone" messages over MQTT, shows a styled notification popup right below ClassIsland's floating window, and speaks the text aloud. Designed for school announcements and staff notifications.

## Features

- Popup anchored below the main floating window — no full-screen overlay
- Speech via Windows SAPI, with per-message repeat count
- Per-message control over speech on/off and repeat count
- ClassIsland-style countdown bar; auto-closes after speech or countdown
- Settings page: opacity, corner radius, display duration, long-text marquee
- Works with standard MQTT brokers; automatic reconnection
- Credentials are stored only in the plugin config folder, never baked in

## Message format

Recommended JSON:

```json
{
  "content": "Please ask Zhang San to go to the Chinese teacher's office",
  "speech": true,
  "repeat": 2
}
```

| Field | Type | Default | Description |
|---|---|---|---|
| `content` | string | required | Text to display and speak |
| `speech` | bool | true | Whether to speak |
| `repeat` | int | 1 | Speech repetitions (1–10) |

Plain-text payloads are also supported (displayed and spoken once).

## Configuration

Open [App Settings] → [MQTT Caller], fill in broker, port, credentials, project and topic, plus appearance options. Click [Save & Reconnect] to apply.

The full MQTT topic is composed as `user/project/topic`.
