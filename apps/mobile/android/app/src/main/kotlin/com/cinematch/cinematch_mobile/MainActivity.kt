package com.cinematch.cinematch_mobile

import android.graphics.Bitmap
import android.graphics.BitmapFactory
import android.media.FaceDetector
import android.os.Handler
import android.os.Looper
import io.flutter.embedding.android.FlutterActivity
import io.flutter.embedding.engine.FlutterEngine
import io.flutter.plugin.common.MethodChannel
import java.util.concurrent.Executors

class MainActivity : FlutterActivity() {
    private val worker = Executors.newSingleThreadExecutor()

    override fun configureFlutterEngine(flutterEngine: FlutterEngine) {
        super.configureFlutterEngine(flutterEngine)
        val main = Handler(Looper.getMainLooper())
        MethodChannel(flutterEngine.dartExecutor.binaryMessenger, "cinematch/pictures").setMethodCallHandler { call, result ->
            val picture = call.arguments as? ByteArray
            if (call.method != "faces" || picture == null) {
                result.notImplemented()
            } else {
                worker.execute {
                    val found = runCatching { faces(picture) }.getOrDefault(emptyList())
                    main.post { result.success(found) }
                }
            }
        }
    }

    override fun onDestroy() {
        worker.shutdown()
        super.onDestroy()
    }

    /**
     * Left, width and height of each face in a film still, as shares of the picture, so the app can centre it on them
     * (`StillFocus` in Dart). Runs on the device only.
     */
    private fun faces(picture: ByteArray): List<Double> {
        val options = BitmapFactory.Options().apply { inPreferredConfig = Bitmap.Config.RGB_565 }
        val decoded = BitmapFactory.decodeByteArray(picture, 0, picture.size, options) ?: return emptyList()
        // The detector only takes RGB_565 pictures of an even width.
        val even = Bitmap.createBitmap(decoded, 0, 0, decoded.width and 1.inv(), decoded.height)
        val bitmap = if (even.config == Bitmap.Config.RGB_565) even else even.copy(Bitmap.Config.RGB_565, false)
        val found = arrayOfNulls<FaceDetector.Face>(8)
        FaceDetector(bitmap.width, bitmap.height, found.size).findFaces(bitmap, found)
        return found.filterNotNull().filter { it.confidence() > 0.5f }.flatMap { face ->
            val middle = android.graphics.PointF().also(face::getMidPoint)
            // It reports the distance between the eyes; a face is a little over twice as wide.
            val width = face.eyesDistance() * 2.2
            listOf((middle.x - width / 2) / bitmap.width, width / bitmap.width, width * 1.3 / bitmap.height)
        }
    }
}
