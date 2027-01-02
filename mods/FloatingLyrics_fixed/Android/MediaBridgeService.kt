package com.floatinglyrics.bridge

import android.content.ComponentName
import android.content.Context
import android.media.MediaMetadata
import android.media.session.MediaController
import android.media.session.MediaSessionManager
import android.media.session.PlaybackState
import android.os.SystemClock
import android.service.notification.NotificationListenerService
import org.json.JSONObject
import java.io.BufferedReader
import java.io.InputStreamReader
import java.net.InetAddress
import java.net.ServerSocket
import java.net.Socket
import java.util.concurrent.Executors
import java.util.concurrent.atomic.AtomicBoolean

/**
 * Reads ALL active Android music sessions (Spotify, YouTube Music, Poweramp,
 * Musicolet, Samsung Music, browsers, local players) and serves them to
 * tModLoader / tML-Pocket-Launcher at http://127.0.0.1:41234/now-playing
 */
class MediaBridgeService : NotificationListenerService() {

    companion object {
        const val PORT = 41234
    }

    private val running = AtomicBoolean(false)
    private var serverSocket: ServerSocket? = null
    private val executor = Executors.newCachedThreadPool()

    override fun onListenerConnected() {
        super.onListenerConnected()
        startHttpServer()
    }

    override fun onListenerDisconnected() {
        stopHttpServer()
        super.onListenerDisconnected()
    }

    override fun onDestroy() {
        stopHttpServer()
        executor.shutdownNow()
        super.onDestroy()
    }

    private fun startHttpServer() {
        if (!running.compareAndSet(false, true)) return
        executor.execute {
            try {
                val server = ServerSocket(PORT, 16, InetAddress.getByName("127.0.0.1"))
                serverSocket = server
                while (running.get()) {
                    val client = server.accept()
                    executor.execute { handleClient(client) }
                }
            } catch (_: Exception) {
                running.set(false)
            }
        }
    }

    private fun stopHttpServer() {
        running.set(false)
        runCatching { serverSocket?.close() }
        serverSocket = null
    }

    private fun handleClient(socket: Socket) {
        socket.use { s ->
            runCatching {
                s.soTimeout = 1500
                val reader = BufferedReader(InputStreamReader(s.getInputStream()))
                reader.readLine()

                val jsonBytes = buildNowPlayingJson().toByteArray(Charsets.UTF_8)
                val headers = buildString {
                    append("HTTP/1.1 200 OK\r\n")
                    append("Content-Type: application/json; charset=utf-8\r\n")
                    append("Content-Length: ").append(jsonBytes.size).append("\r\n")
                    append("Connection: close\r\n\r\n")
                }.toByteArray(Charsets.US_ASCII)

                val out = s.getOutputStream()
                out.write(headers)
                out.write(jsonBytes)
                out.flush()
            }
        }
    }

    private fun buildNowPlayingJson(): String {
        val manager = getSystemService(Context.MEDIA_SESSION_SERVICE) as? MediaSessionManager
        val component = ComponentName(this, MediaBridgeService::class.java)
        val controllers = runCatching { manager?.getActiveSessions(component) }.getOrNull().orEmpty()

        val active: MediaController? = controllers.firstOrNull {
            it.playbackState?.state == PlaybackState.STATE_PLAYING
        } ?: controllers.firstOrNull {
            it.metadata != null
        }

        val json = JSONObject()
        val nowMs = System.currentTimeMillis()

        if (active == null) {
            return json
                .put("title", "")
                .put("artist", "")
                .put("album", "")
                .put("sourceApp", "")
                .put("durationSec", 0.0)
                .put("positionSec", 0.0)
                .put("isPlaying", false)
                .put("playbackRate", 1.0)
                .put("positionUpdatedUnixMs", nowMs)
                .toString()
        }

        val meta = active.metadata
        val pb = active.playbackState

        val title = meta?.getString(MediaMetadata.METADATA_KEY_TITLE)
            ?: meta?.getString(MediaMetadata.METADATA_KEY_DISPLAY_TITLE)
            ?: ""
        val artist = meta?.getString(MediaMetadata.METADATA_KEY_ARTIST)
            ?: meta?.getString(MediaMetadata.METADATA_KEY_ALBUM_ARTIST)
            ?: ""
        val album = meta?.getString(MediaMetadata.METADATA_KEY_ALBUM) ?: ""
        val durationMs = meta?.getLong(MediaMetadata.METADATA_KEY_DURATION) ?: 0L

        val isPlaying = pb?.state == PlaybackState.STATE_PLAYING
        val speed = pb?.playbackSpeed?.toDouble()?.takeIf { it > 0.05 } ?: 1.0

        var positionMs = pb?.position ?: 0L
        if (isPlaying && pb != null && pb.lastPositionUpdateTime > 0L) {
            val deltaMs = (SystemClock.elapsedRealtime() - pb.lastPositionUpdateTime).coerceAtLeast(0L)
            positionMs += (deltaMs * speed).toLong()
        }

        return json
            .put("title", title)
            .put("artist", artist)
            .put("album", album)
            .put("sourceApp", active.packageName ?: "")
            .put("durationSec", (durationMs.coerceAtLeast(0L)) / 1000.0)
            .put("positionSec", (positionMs.coerceAtLeast(0L)) / 1000.0)
            .put("isPlaying", isPlaying)
            .put("playbackRate", speed)
            .put("positionUpdatedUnixMs", nowMs)
            .toString()
    }
}
