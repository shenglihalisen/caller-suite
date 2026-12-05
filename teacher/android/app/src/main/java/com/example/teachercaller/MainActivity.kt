package com.example.teachercaller

import android.content.Context
import android.graphics.Color
import android.graphics.Typeface
import android.os.Bundle
import android.os.Handler
import android.os.Looper
import android.text.InputType
import android.util.TypedValue
import android.view.Gravity
import android.view.View
import android.view.ViewGroup
import android.widget.*
import androidx.appcompat.app.AppCompatActivity
import org.eclipse.paho.client.mqttv3.*
import org.eclipse.paho.client.mqttv3.persist.MemoryPersistence
import org.json.JSONArray
import org.json.JSONObject
import java.io.BufferedReader
import java.io.InputStreamReader
import java.net.HttpURLConnection
import java.net.URL
import java.net.URLEncoder
import java.text.SimpleDateFormat
import java.util.Date
import java.util.Locale

class MainActivity : AppCompatActivity() {

    private lateinit var statusText: TextView
    private lateinit var contentInput: EditText
    private lateinit var speechCheck: CheckBox
    private lateinit var repeatInput: EditText
    private lateinit var templateBox: LinearLayout
    private lateinit var historyBox: LinearLayout
    private lateinit var sendBtn: Button

    private var client: MqttClient? = null
    private val handler = Handler(Looper.getMainLooper())

    private data class Settings(
        var broker: String = "",
        var port: Int = 8084,
        var tls: Boolean = true,
        var username: String = "",
        var password: String = "",
        var project: String = "",
        var topic: String = "call",
        var fullTopic: String = ""
    )
    private lateinit var settings: Settings
    private val templates = mutableListOf<String>()
    private data class Record(val text: String, val time: String, val server: Boolean = false, val status: String = "sent")
    private val history = mutableListOf<Record>()

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        loadData()
        setContentView(buildUI())
        renderTemplates()
        renderHistory()
        if (settings.broker.isNotBlank() && settings.username.isNotBlank()) connect()
        else setStatus("请先设置服务器", false)
    }

    // ---------- Persistence ----------
    private fun loadData() {
        val sp = getSharedPreferences("tc", Context.MODE_PRIVATE)
        settings = Settings(
            broker = sp.getString("broker", "") ?: "",
            port = sp.getInt("port", 8084),
            tls = sp.getBoolean("tls", true),
            username = sp.getString("username", "") ?: "",
            password = sp.getString("password", "") ?: "",
            project = sp.getString("project", "") ?: "",
            topic = sp.getString("topic", "call") ?: "call",
            fullTopic = sp.getString("fullTopic", "") ?: ""
        )
        val ts = sp.getString("templates", null)
        if (ts != null) templates.addAll(ts.split("\n").filter { it.isNotBlank() })
        else templates.addAll(listOf(
            "请张三到语文老师办公室",
            "请各班班长到教务处开会",
            "请值日生到操场集合",
            "请同学们回教室上课"
        ))
        val hs = sp.getString("history", null)
        if (hs != null) hs.split("\n").forEach {
            val parts = it.split("|", limit = 3)
            if (parts.size >= 2) {
                history.add(Record(parts[0], parts[1], false, parts.getOrNull(2) ?: "sent"))
            }
        }
    }

    private fun saveData() {
        getSharedPreferences("tc", Context.MODE_PRIVATE).edit().apply {
            putString("broker", settings.broker)
            putInt("port", settings.port)
            putBoolean("tls", settings.tls)
            putString("username", settings.username)
            putString("password", settings.password)
            putString("project", settings.project)
            putString("topic", settings.topic)
            putString("fullTopic", settings.fullTopic)
            putString("templates", templates.joinToString("\n"))
            putString("history", history.take(30).joinToString("\n") { "${it.text}|${it.time}|${it.status}" })
            apply()
        }
    }

    private fun fullTopic(): String {
        if (settings.fullTopic.isNotBlank()) return settings.fullTopic.trim()
        val u = settings.username.trim(); val p = settings.project.trim(); val t = settings.topic.trim()
        return if (u.isNotBlank() && p.isNotBlank()) "$u/$p/$t" else t
    }

    // ---------- UI ----------
    private fun dp(v: Int) = TypedValue.applyDimension(
        TypedValue.COMPLEX_UNIT_DIP, v.toFloat(), resources.displayMetrics).toInt()

    private fun buildUI(): View {
        val root = ScrollView(this).apply { setBackgroundColor(Color.parseColor("#F5F6F8")) }
        val container = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(dp(16), dp(16), dp(16), dp(32))
        }
        root.addView(container, ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.WRAP_CONTENT)

        // Header
        val header = LinearLayout(this).apply {
            orientation = LinearLayout.HORIZONTAL
            gravity = Gravity.CENTER_VERTICAL
            setPadding(0, dp(4), 0, dp(16))
        }
        val title = TextView(this).apply {
            text = "📢 教师喊人"
            setTextColor(Color.parseColor("#1A1C1E"))
            textSize = 20f; typeface = Typeface.DEFAULT_BOLD
            layoutParams = LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WRAP_CONTENT, 1f)
        }
        statusText = TextView(this).apply {
            text = "未连接"; textSize = 12f; typeface = Typeface.DEFAULT_BOLD
            setTextColor(Color.parseColor("#EF4444"))
            gravity = Gravity.CENTER
            setPadding(dp(12), dp(6), dp(12), dp(6))
            background = roundedBg("#FEE2E2", 999)
        }
        header.addView(title); header.addView(statusText)
        container.addView(header)

        // Send card
        val sendCard = card()
        sendCard.addView(sectionTitle("发送喊话"))
        contentInput = EditText(this).apply {
            hint = "输入要喊的内容，如：请张三到语文老师办公室"
            minLines = 3; gravity = Gravity.TOP
            setTextColor(Color.parseColor("#1A1C1E"))
            setHintTextColor(Color.parseColor("#9CA3AF"))
            textSize = 15f
            background = roundedBg("#FFFFFF", 10, "#E5E7EB")
            setPadding(dp(14), dp(12), dp(14), dp(12))
        }
        sendCard.addView(contentInput, LinearLayout.LayoutParams.MATCH_PARENT, dp(100))

        val hint = TextView(this).apply {
            text = "点击快捷模板快速填入"; textSize = 11f
            setTextColor(Color.parseColor("#6B7280"))
            setPadding(0, dp(8), 0, dp(8))
        }
        sendCard.addView(hint)
        templateBox = LinearLayout(this).apply { orientation = LinearLayout.HORIZONTAL }
        sendCard.addView(templateBox)

        val optRow = LinearLayout(this).apply {
            orientation = LinearLayout.HORIZONTAL; gravity = Gravity.CENTER_VERTICAL
            setPadding(0, dp(14), 0, dp(4))
        }
        speechCheck = CheckBox(this).apply {
            text = "朗读语音"; isChecked = true; textSize = 14f
            setTextColor(Color.parseColor("#1A1C1E"))
        }
        val spacer = View(this).apply {
            layoutParams = LinearLayout.LayoutParams(0, 1, 1f)
        }
        val repeatLabel = TextView(this).apply { text = "次数"; textSize = 13f; setTextColor(Color.parseColor("#6B7280")) }
        repeatInput = EditText(this).apply {
            inputType = InputType.TYPE_CLASS_NUMBER
            setText("2"); textSize = 14f; gravity = Gravity.CENTER
            background = roundedBg("#FFFFFF", 8, "#E5E7EB")
            setPadding(dp(8), dp(6), dp(8), dp(6))
            layoutParams = LinearLayout.LayoutParams(dp(60), ViewGroup.LayoutParams.WRAP_CONTENT)
        }
        optRow.addView(speechCheck); optRow.addView(spacer); optRow.addView(repeatLabel); optRow.addView(repeatInput)
        sendCard.addView(optRow)

        sendBtn = Button(this).apply {
            text = "立即发送"; textSize = 16f; typeface = Typeface.DEFAULT_BOLD
            setTextColor(Color.WHITE); background = roundedBg("#2563EB", 12)
            setPadding(0, dp(14), 0, dp(14))
            layoutParams = LinearLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.WRAP_CONTENT).apply {
                topMargin = dp(14)
            }
            setOnClickListener { doSend() }
        }
        sendCard.addView(sendBtn)
        container.addView(sendCard)

        // History card
        val histCard = card()
        val histHeader = LinearLayout(this).apply {
            orientation = LinearLayout.HORIZONTAL; gravity = Gravity.CENTER_VERTICAL
            setPadding(0, 0, 0, dp(12))
        }
        histHeader.addView(sectionTitle("消息记录").apply {
            layoutParams = LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WRAP_CONTENT, 1f)
            setPadding(0, 0, 0, 0)
        })
        val fetchBtn = Button(this).apply {
            text = "拉取服务器历史"; textSize = 11f
            setTextColor(Color.parseColor("#2563EB")); background = roundedBg("#FFFFFF", 12, "#2563EB")
            setPadding(dp(10), dp(6), dp(10), dp(6))
            setOnClickListener { fetchServerHistory() }
        }
        histHeader.addView(fetchBtn)
        histCard.addView(histHeader)
        historyBox = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL }
        histCard.addView(historyBox)
        container.addView(histCard)

        // Settings card (collapsible)
        val setCard = card()
        val setToggle = TextView(this).apply {
            text = "⚙ MQTT 服务器设置"; textSize = 14f; typeface = Typeface.DEFAULT_BOLD
            setTextColor(Color.parseColor("#2563EB")); setPadding(0, 0, 0, dp(12))
        }
        setCard.addView(setToggle)
        val setFields = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL; visibility = View.GONE }
        val etBroker = settingInput(setFields, "服务器地址", settings.broker, "如 mqtt.example.com")
        val etPort = settingInput(setFields, "WebSocket 端口", settings.port.toString(), "8084", InputType.TYPE_CLASS_NUMBER)
        val cbTls = CheckBox(this).apply { text = "使用 TLS 加密 (wss)"; isChecked = settings.tls; textSize = 14f }
        setFields.addView(cbTls)
        val etUser = settingInput(setFields, "用户名", settings.username, "账号")
        val etPass = settingInput(setFields, "密码 / 密钥", settings.password, "连接密钥", InputType.TYPE_CLASS_TEXT or InputType.TYPE_TEXT_VARIATION_PASSWORD)
        val etProject = settingInput(setFields, "项目名（可自定义）", settings.project, "自定义项目名")
        val etTopic = settingInput(setFields, "主题", settings.topic, "call")
        val etFull = settingInput(setFields, "完整主题（可选，直接指定）", settings.fullTopic, "留空则自动拼接")

        val saveBtn = Button(this).apply {
            text = "保存并连接"; textSize = 14f; typeface = Typeface.DEFAULT_BOLD
            setTextColor(Color.WHITE); background = roundedBg("#2563EB", 12)
            setPadding(0, dp(12), 0, dp(12))
            setOnClickListener {
                settings.broker = etBroker.text.toString().trim()
                settings.port = etPort.text.toString().toIntOrNull() ?: 8084
                settings.tls = cbTls.isChecked
                settings.username = etUser.text.toString().trim()
                settings.password = etPass.text.toString()
                settings.project = etProject.text.toString().trim()
                settings.topic = etTopic.text.toString().trim().ifBlank { "call" }
                settings.fullTopic = etFull.text.toString().trim()
                saveData(); toast("设置已保存"); connect()
            }
        }
        setFields.addView(saveBtn)
        val testBtn = Button(this).apply {
            text = "发送测试消息"; textSize = 14f
            setTextColor(Color.parseColor("#2563EB")); background = roundedBg("#FFFFFF", 12, "#2563EB")
            setOnClickListener { publish("这是一条测试消息", false, 1) }
        }
        setFields.addView(testBtn)
        val note = TextView(this).apply {
            text = "标准 MQTT over WebSocket 协议。\n完整主题自动拼接：用户名/项目名/主题。"
            textSize = 11f; setTextColor(Color.parseColor("#6B7280")); setPadding(0, dp(10), 0, 0)
        }
        setFields.addView(note)
        setCard.addView(setFields)
        setToggle.setOnClickListener {
            setFields.visibility = if (setFields.visibility == View.VISIBLE) View.GONE else View.VISIBLE
        }
        container.addView(setCard)
        return root
    }

    private fun card(): LinearLayout = LinearLayout(this).apply {
        orientation = LinearLayout.VERTICAL
        setBackgroundColor(Color.WHITE)
        setPadding(dp(18), dp(18), dp(18), dp(18))
        background = roundedBg("#FFFFFF", 16, "#E5E7EB")
        layoutParams = LinearLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.WRAP_CONTENT).apply {
            bottomMargin = dp(14)
        }
    }

    private fun sectionTitle(text: String) = TextView(this).apply {
        this.text = text; textSize = 15f; typeface = Typeface.DEFAULT_BOLD
        setTextColor(Color.parseColor("#1A1C1E")); setPadding(0, 0, 0, dp(12))
    }

    private fun settingInput(parent: LinearLayout, label: String, value: String, hint: String, inputType: Int = InputType.TYPE_CLASS_TEXT): EditText {
        val tv = TextView(this).apply {
            text = label; textSize = 12f; typeface = Typeface.DEFAULT_BOLD
            setTextColor(Color.parseColor("#6B7280")); setPadding(0, dp(10), 0, dp(5))
        }
        parent.addView(tv)
        val et = EditText(this).apply {
            setText(value); this.hint = hint; this.inputType = inputType
            textSize = 14f; setTextColor(Color.parseColor("#1A1C1E"))
            background = roundedBg("#FFFFFF", 10, "#E5E7EB")
            setPadding(dp(12), dp(10), dp(12), dp(10))
        }
        parent.addView(et)
        return et
    }

    private fun roundedBg(color: String, radius: Int, stroke: String? = null): android.graphics.drawable.GradientDrawable =
        android.graphics.drawable.GradientDrawable().apply {
            setColor(Color.parseColor(color))
            cornerRadius = dp(radius).toFloat()
            if (stroke != null) setStroke(dp(1), Color.parseColor(stroke))
        }

    // ---------- Templates & History ----------
    private fun renderTemplates() {
        templateBox.removeAllViews()
        templates.forEachIndexed { i, t ->
            val chip = TextView(this).apply {
                text = t; textSize = 12f; typeface = Typeface.DEFAULT_BOLD
                setTextColor(Color.parseColor("#2563EB"))
                background = roundedBg("#EFF6FF", 999, "#DBEAFE")
                setPadding(dp(12), dp(7), dp(12), dp(7))
                setOnClickListener { contentInput.setText(t) }
                setOnLongClickListener {
                    val et = EditText(this@MainActivity).apply { setText(t) }
                    android.app.AlertDialog.Builder(this@MainActivity)
                        .setTitle("编辑模板").setView(et)
                        .setPositiveButton("保存") { _, _ ->
                            templates[i] = et.text.toString(); saveData(); renderTemplates()
                        }
                        .setNegativeButton("删除") { _, _ ->
                            templates.removeAt(i); saveData(); renderTemplates()
                        }
                        .show()
                    true
                }
            }
            templateBox.addView(chip, LinearLayout.LayoutParams(ViewGroup.LayoutParams.WRAP_CONTENT, ViewGroup.LayoutParams.WRAP_CONTENT).apply { rightMargin = dp(8) })
        }
        val add = TextView(this).apply {
            text = "+ 添加"; textSize = 12f; setTextColor(Color.parseColor("#2563EB"))
            background = roundedBg("#FFFFFF", 999, "#2563EB")
            setPadding(dp(12), dp(7), dp(12), dp(7))
            setOnClickListener {
                val et = EditText(this@MainActivity)
                android.app.AlertDialog.Builder(this@MainActivity)
                    .setTitle("新模板内容").setView(et)
                    .setPositiveButton("添加") { _, _ ->
                        if (et.text.isNotBlank()) { templates.add(et.text.toString()); saveData(); renderTemplates() }
                    }.show()
            }
        }
        templateBox.addView(add)
    }

    private fun renderHistory() {
        historyBox.removeAllViews()
        if (history.isEmpty()) {
            historyBox.addView(TextView(this).apply {
                text = "暂无记录"; textSize = 13f
                setTextColor(Color.parseColor("#9CA3AF")); gravity = Gravity.CENTER
                setPadding(0, dp(20), 0, dp(20))
            })
            return
        }
        history.take(10).forEach { r ->
            val row = LinearLayout(this).apply {
                orientation = LinearLayout.HORIZONTAL; gravity = Gravity.CENTER_VERTICAL
                setPadding(0, dp(10), 0, dp(10))
            }
            val msg = TextView(this).apply {
                text = (if (r.server) "☁ " else "") + r.text
                textSize = 13f; setTextColor(Color.parseColor("#1A1C1E"))
                layoutParams = LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WRAP_CONTENT, 1f)
            }
            val right = LinearLayout(this).apply {
                orientation = LinearLayout.VERTICAL
                gravity = Gravity.END or Gravity.CENTER_VERTICAL
            }
            val time = TextView(this).apply {
                text = r.time; textSize = 10f; setTextColor(Color.parseColor("#9CA3AF"))
                gravity = Gravity.END
            }
            right.addView(time)

            val badgeText = when {
                r.server -> null
                r.status == "acked" -> "✓ 已送达"
                else -> "○ 待回执"
            }
            if (badgeText != null) {
                val acked = r.status == "acked"
                val badge = TextView(this).apply {
                    text = badgeText; textSize = 9f; typeface = Typeface.DEFAULT_BOLD
                    setTextColor(Color.parseColor(if (acked) "#059669" else "#9CA3AF"))
                    background = roundedBg(if (acked) "#D1FAE5" else "#F3F4F6", 999)
                    setPadding(dp(6), dp(2), dp(6), dp(2))
                    gravity = Gravity.CENTER
                    layoutParams = LinearLayout.LayoutParams(
                        ViewGroup.LayoutParams.WRAP_CONTENT, ViewGroup.LayoutParams.WRAP_CONTENT
                    ).apply { topMargin = dp(3) }
                }
                right.addView(badge)
            }

            row.addView(msg); row.addView(right)
            historyBox.addView(row)
        }
    }

    // ---------- Fetch server history (HTTP API) ----------
    private fun fetchServerHistory() {
        if (settings.broker.isBlank() || settings.username.isBlank() || settings.password.isBlank()) {
            toast("请先设置服务器、账号和密码"); return
        }
        toast("正在拉取历史…")
        Thread {
            var conn: HttpURLConnection? = null
            try {
                val q = StringBuilder()
                q.append("user=").append(URLEncoder.encode(settings.username, "UTF-8"))
                q.append("&password=").append(URLEncoder.encode(settings.password, "UTF-8"))
                if (settings.project.isNotBlank())
                    q.append("&project=").append(URLEncoder.encode(settings.project, "UTF-8"))
                q.append("&topic=").append(URLEncoder.encode(settings.topic, "UTF-8"))
                q.append("&num=30")
                val url = URL("https://${settings.broker}/api/v1/getData?$q")
                conn = url.openConnection() as HttpURLConnection
                conn.requestMethod = "GET"; conn.connectTimeout = 15000; conn.readTimeout = 15000
                val resp = BufferedReader(InputStreamReader(conn.inputStream, Charsets.UTF_8)).use { it.readText() }
                val root = JSONObject(resp)
                if (root.optString("status") != "success") throw Exception(root.optString("message", "接口返回异常"))
                val arr: JSONArray = root.optJSONArray("data") ?: JSONArray()
                if (arr.length() == 0) {
                    handler.post { toast("服务器暂无历史消息") }; return@Thread
                }
                val serverRecords = mutableListOf<Record>()
                for (i in 0 until arr.length()) {
                    val item = arr.getJSONObject(i)
                    val v = item.optJSONObject("值")
                    val content = v?.optString("content", "") ?: ""
                    if (content.isNotBlank())
                        serverRecords.add(Record(content, item.optString("时间", ""), true))
                }
                handler.post {
                    val key: (Record) -> String = { "${it.text}|${it.time}" }
                    val seen = HashSet<String>()
                    val merged = mutableListOf<Record>()
                    (serverRecords + history).forEach {
                        if (seen.add(key(it))) merged.add(it)
                    }
                    merged.sortByDescending { it.time }
                    history.clear(); history.addAll(merged.take(60))
                    saveData(); renderHistory()
                    toast("拉取到 ${serverRecords.size} 条记录")
                }
            } catch (e: Exception) {
                handler.post { toast("拉取失败：${e.message}") }
            } finally {
                conn?.disconnect()
            }
        }.start()
    }

    // ---------- MQTT ----------
    private fun setStatus(text: String, ok: Boolean) {
        handler.post {
            statusText.text = text
            statusText.setTextColor(Color.parseColor(if (ok) "#10B981" else "#EF4444"))
            statusText.background = roundedBg(if (ok) "#D1FAE5" else "#FEE2E2", 999)
        }
    }

    private fun connect() {
        try {
            client?.close(); client = null
            if (settings.broker.isBlank() || settings.username.isBlank()) return
            val proto = if (settings.tls) "wss" else "ws"
            val url = "$proto://${settings.broker}:${settings.port}/mqtt"
            setStatus("连接中…", false)
            val c = MqttClient(url, "tc_${System.currentTimeMillis()}", MemoryPersistence())
            val opts = MqttConnectOptions().apply {
                userName = settings.username
                password = settings.password.toCharArray()
                isCleanSession = true
                connectionTimeout = 10
                keepAliveInterval = 30
            }
            c.setCallback(object : MqttCallback {
                override fun connectionLost(cause: Throwable?) { setStatus("连接断开", false) }
                override fun messageArrived(topic: String?, message: MqttMessage?) {
                    val payload = message?.payload?.toString(Charsets.UTF_8) ?: return
                    if (topic != ackTopic()) return
                    handleAck(payload)
                }
                override fun deliveryComplete(token: IMqttDeliveryToken?) {}
            })
            c.connect(opts)
            client = c
            // Subscribe to receipts so this screen can show "已送达".
            try { c.subscribe(ackTopic(), 1) } catch (_: Exception) { }
            setStatus("已连接", true)
        } catch (e: Exception) {
            setStatus("连接失败", false)
            toast("连接失败：${e.message}")
        }
    }

    // ---------- Receipts ----------
    private fun ackTopic(): String = fullTopic() + "_ack"

    private fun handleAck(payload: String) {
        try {
            val j = JSONObject(payload)
            if (!j.optBoolean("ack")) return
            val content = j.optString("content", "")
            if (content.isBlank()) return
            handler.post {
                val rec = history.firstOrNull { it.text == content && it.status != "acked" }
                    ?: return@post
                val idx = history.indexOf(rec)
                if (idx >= 0) {
                    history[idx] = rec.copy(status = "acked")
                    saveData(); renderHistory()
                    toast("接收端已收到 ✓")
                }
            }
        } catch (_: Exception) { }
    }

    private fun doSend() {
        val text = contentInput.text.toString().trim()
        if (text.isBlank()) { toast("请输入喊话内容"); return }
        val repeat = repeatInput.text.toString().toIntOrNull()?.coerceIn(1, 10) ?: 1
        publish(text, speechCheck.isChecked, repeat)
    }

    private fun publish(text: String, speech: Boolean, repeat: Int) {
        val c = client
        if (c == null || !c.isConnected) { toast("未连接到服务器"); return }
        Thread {
            try {
                val json = JSONObject().apply {
                    put("content", text); put("speech", speech); put("repeat", repeat)
                }
                val msg = MqttMessage(json.toString().toByteArray(Charsets.UTF_8)).apply { qos = 1 }
                c.publish(fullTopic(), msg)
                handler.post {
                    toast("已发送，等待接收端回执…")
                    val time = SimpleDateFormat("yyyy/MM/dd HH:mm:ss", Locale.getDefault()).format(Date())
                    history.add(0, Record(text, time))
                    saveData(); renderHistory()
                }
            } catch (e: Exception) {
                handler.post { toast("发送失败：${e.message}") }
            }
        }.start()
    }

    private fun toast(msg: String) {
        handler.post { Toast.makeText(this, msg, Toast.LENGTH_SHORT).show() }
    }
}
