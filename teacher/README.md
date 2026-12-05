# 教师喊人 / Teacher Caller

教师端发话工具，向 MQTT 服务器发送喊人消息，配合 [ClassIsland.MqttCaller](https://github.com/shenglihalisen/ClassIsland.MqttCaller) 插件使用。提供网页版和原生安卓版。

## 功能

- 输入喊话内容，一键发送到 MQTT
- 快捷模板：点击填入，长按编辑/删除，可新增
- 可指定是否朗读、朗读次数
- 消息记录：本地发送记录 + 从服务器 API 拉取历史，去重合并
- MQTT over WebSocket 连接，断线自动重连
- 设置页：服务器、WebSocket 端口、TLS、账号、密码、项目名、主题均可自定义
- 凭据只存本地（浏览器 localStorage / 安卓 SharedPreferences），不写死在代码里

## 消息格式

```json
{"content": "请张三到语文老师办公室", "speech": true, "repeat": 2}
```

完整 MQTT 主题按 `账号/项目名/主题` 拼接。

## 网页版

直接用浏览器打开 `web/index.html` 即可。MQTT.js 已本地化（`web/mqtt.min.js`），离线可用。

也可以把 `web/` 目录部署到任意静态服务器。

## 安卓版

`android/` 是 Kotlin 原生项目（Eclipse Paho MQTT，minSdk 26）。

编译：

```bash
export JAVA_HOME='D:\android-toolchain\jdk-17.0.2'
export ANDROID_HOME='D:\android-toolchain\sdk'
cd android
gradle assembleDebug --console=plain
```

产物：`android/app/build/outputs/apk/debug/app-debug.apk`

> `local.properties`（本机 SDK 路径）已 gitignore，克隆后需自行创建。

---

## Overview

Teacher-side announcement tool that publishes call messages to an MQTT broker, used together with the [ClassIsland.MqttCaller](https://github.com/shenglihalisen/ClassIsland.MqttCaller) plugin. Available as a web page and a native Android app.

## Features

- Type an announcement and send it to MQTT with one tap
- Quick templates: tap to fill, long-press to edit/delete, add your own
- Per-message speech on/off and repeat count
- Message history: local sends + server API history, deduplicated and merged
- MQTT over WebSocket with automatic reconnection
- Settings: broker, WebSocket port, TLS, credentials, project and topic are all configurable
- Credentials stay local (browser localStorage / Android SharedPreferences)

## Message format

```json
{"content": "Please ask Zhang San to the office", "speech": true, "repeat": 2}
```

The full MQTT topic is composed as `user/project/topic`.

## Web

Open `web/index.html` in a browser. MQTT.js is vendored locally (`web/mqtt.min.js`) for offline use. You can also host the `web/` folder on any static server.

## Android

`android/` is a native Kotlin project (Eclipse Paho MQTT, minSdk 26). Build with Gradle and assemble `app-debug.apk`. `local.properties` is gitignored — create it locally with your SDK path.
