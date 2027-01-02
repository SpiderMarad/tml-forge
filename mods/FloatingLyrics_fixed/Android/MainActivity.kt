package com.floatinglyrics.bridge

import android.app.Activity
import android.content.Intent
import android.os.Bundle
import android.provider.Settings
import android.widget.Button
import android.widget.LinearLayout
import android.widget.TextView

class MainActivity : Activity() {
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)

        val layout = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(48, 64, 48, 48)
        }

        val info = TextView(this).apply {
            text = "Floating Lyrics Android Bridge\n\n" +
                "1. Tap 'Grant Notification Access' and enable Floating Lyrics Bridge.\n" +
                "2. Play music in any app (Spotify, YouTube Music, Poweramp, local players).\n" +
                "3. Launch Terraria via tML-Pocket-Launcher with FloatingLyrics enabled.\n\n" +
                "Endpoint: http://127.0.0.1:41234/now-playing"
            textSize = 16f
        }

        val button = Button(this).apply {
            text = "Grant Notification Access"
            setOnClickListener {
                startActivity(Intent(Settings.ACTION_NOTIFICATION_LISTENER_SETTINGS))
            }
        }

        layout.addView(info)
        layout.addView(button)
        setContentView(layout)
    }
}
