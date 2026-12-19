/*
 * Zalith Launcher 2
 * Copyright (C) 2025-2026 MovTery <movtery228@qq.com> and contributors
 *
 * This program is free software: you can redistribute it and/or modify
 * it under the terms of the GNU General Public License as published by
 * the Free Software Foundation, either version 3 of the License, or
 * (at your option) any later version.
 *
 * This program is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.
 * See the GNU General Public License for more details.
 *
 * You should have received a copy of the GNU General Public License
 * along with this program.  If not, see <https://www.gnu.org/licenses/gpl-3.0.txt>.
 */

package com.movtery.zalithlauncher.ui.screens.content.elements

import android.content.Context
import android.graphics.BitmapFactory
import androidx.annotation.DrawableRes
import androidx.compose.ui.graphics.ImageBitmap
import androidx.compose.ui.graphics.asImageBitmap
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext
import java.util.concurrent.ConcurrentHashMap

/**
 * fork.19：内置学园壁纸与看板娘的异步解码缓存。
 *
 * 之前直接用 painterResource 在组合期同步解码 2047×1152 的壁纸，
 * 每次切换页面 / 切换壁纸都会在主线程卡一下；
 * 这里统一在后台按屏幕尺寸降采样解码（约 1024×576），只解一次并常驻内存，
 * 启动时还会按「当前壁纸 → 看板娘 → 其余壁纸」的顺序预热，使进入界面时零解码开销。
 */
object BuiltinAssets {
    const val WALLPAPER_MAX_SIZE = 1280
    const val MASCOT_MAX_SIZE = 720

    private val cache = ConcurrentHashMap<Int, ImageBitmap>()
    private val decodeLock = Any()
    private val scope = CoroutineScope(SupervisorJob() + Dispatchers.IO)

    /** 已解码的位图（未完成时为 null），可在组合期同步调用 */
    fun peek(@DrawableRes resId: Int): ImageBitmap? = cache[resId]

    /**
     * 异步加载位图：命中缓存直接返回，否则在 IO 线程降采样解码。
     * 同一时刻只允许一个解码任务，避免多张图同时解码抢 CPU。
     */
    suspend fun load(
        context: Context,
        @DrawableRes resId: Int,
        maxSize: Int = WALLPAPER_MAX_SIZE
    ): ImageBitmap? {
        cache[resId]?.let { return it }
        val appContext = context.applicationContext
        return withContext(Dispatchers.IO) {
            synchronized(decodeLock) {
                cache[resId] ?: decode(appContext, resId, maxSize)?.also {
                    cache[resId] = it
                }
            }
        }
    }

    /**
     * 后台按顺序预热一组图片，每张之间让出一点时间，避免启动时一口气占满 IO。
     * @param ordered 元素为（资源 id, 最大边长）
     */
    fun preload(
        context: Context,
        ordered: List<Pair<Int, Int>>
    ) {
        val appContext = context.applicationContext
        scope.launch {
            ordered.forEach { (resId, maxSize) ->
                if (cache[resId] == null) {
                    synchronized(decodeLock) {
                        if (cache[resId] == null) {
                            decode(appContext, resId, maxSize)?.let { cache[resId] = it }
                        }
                    }
                }
                delay(8)
            }
        }
    }

    private fun decode(context: Context, @DrawableRes resId: Int, maxSize: Int): ImageBitmap? {
        val res = context.resources
        // 优先走 decodeResource + 降采样；部分 ROM（如 ColorOS 14）异常时兜底走 openRawResource + decodeStream
        val primary = runCatching {
            val bounds = BitmapFactory.Options().apply { inJustDecodeBounds = true }
            BitmapFactory.decodeResource(res, resId, bounds)
            var sample = 1
            if (bounds.outWidth > 0 && bounds.outHeight > 0) {
                while (bounds.outWidth / sample > maxSize || bounds.outHeight / sample > maxSize) {
                    sample *= 2
                }
            }
            val options = BitmapFactory.Options().apply {
                inSampleSize = sample
                inPreferredConfig = android.graphics.Bitmap.Config.ARGB_8888
                inScaled = false
            }
            BitmapFactory.decodeResource(res, resId, options)?.asImageBitmap()
        }.onFailure {
            com.movtery.zalithlauncher.utils.logging.Logger.warning(
                "BuiltinAssets",
                "decodeResource failed for resId=$resId",
                it
            )
        }.getOrNull()
        if (primary != null) return primary

        val streamFallback = runCatching {
            res.openRawResource(resId).use { input ->
                val options = BitmapFactory.Options().apply {
                    inPreferredConfig = android.graphics.Bitmap.Config.ARGB_8888
                    inScaled = false
                }
                BitmapFactory.decodeStream(input, null, options)?.asImageBitmap()
            }
        }.onFailure {
            com.movtery.zalithlauncher.utils.logging.Logger.warning(
                "BuiltinAssets",
                "decodeStream ARGB_8888 fallback failed for resId=$resId",
                it
            )
        }.getOrNull()
        if (streamFallback != null) return streamFallback

        return runCatching {
            res.openRawResource(resId).use { input ->
                val options = BitmapFactory.Options().apply {
                    inSampleSize = 2
                    inPreferredConfig = android.graphics.Bitmap.Config.RGB_565
                    inScaled = false
                }
                BitmapFactory.decodeStream(input, null, options)?.asImageBitmap()
            }
        }.onFailure {
            com.movtery.zalithlauncher.utils.logging.Logger.warning(
                "BuiltinAssets",
                "decodeStream RGB_565 fallback failed for resId=$resId",
                it
            )
        }.getOrNull()
    }
}
